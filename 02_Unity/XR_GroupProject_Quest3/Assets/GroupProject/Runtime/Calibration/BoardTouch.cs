using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using UnityEngine;

namespace XRE.GroupProject
{
    // Fits the floor board's rectangle to four wand-touched corners for its pose and fit error
    public static class BoardTouch
    {
        public static float Width => CameraPlaces.BoardSize.x;   // along x, 5 squares
        public static float Length => CameraPlaces.BoardSize.y;  // along y, 7 squares

        // The corners in the order they are touched, in the board frame
        public static Vector3[] Corners => new[]
        {
            new Vector3(0f, 0f, 0f), new Vector3(Width, 0f, 0f), new Vector3(Width, Length, 0f), new Vector3(0f, Length, 0f),
        };

        public static readonly string[] CornerNames =
        {
            "the top-left corner as printed, beside code 0", "the top-right corner", "the bottom-right corner", "the bottom-left corner",
        };

        // On the board drawn as printed, 5 squares across and 7 down
        public static Vector2 CornerOnDrawing(int i) => i switch
        {
            0 => new Vector2(0f, 1f),
            1 => new Vector2(1f, 1f),
            2 => new Vector2(1f, 0f),
            _ => new Vector2(0f, 0f),
        };

        public static bool Fit(IReadOnlyList<Vector3> touched, out Quaternion rotation, out Vector3 origin, out float rms)
        {
            rotation = Quaternion.identity;
            origin = Vector3.zero;
            rms = float.NaN;
            if (touched == null || touched.Count != 4) return false;
            return RigidFit.Solve(Corners, touched, out rotation, out origin, out rms);
        }

        public static float[] Misses(IReadOnlyList<Vector3> touched, Quaternion rotation, Vector3 origin)
        {
            var c = Corners;
            var m = new float[c.Length];
            for (int i = 0; i < c.Length && i < touched.Count; i++) m[i] = (rotation * c[i] + origin - touched[i]).magnitude;
            return m;
        }

        // The corner furthest from the fitted board, and how far
        public static int WorstCorner(IReadOnlyList<Vector3> touched, Quaternion rotation, Vector3 origin, out float miss)
        {
            var m = Misses(touched, rotation, origin);
            int worst = 0;
            for (int i = 1; i < m.Length; i++) if (m[i] > m[worst]) worst = i;
            miss = m[worst];
            return worst;
        }

        // Whether the touches are too far off the board's rectangle to place anything from
        public static bool Refused(IReadOnlyList<Vector3> touched, Quaternion rotation, Vector3 origin)
        {
            WorstCorner(touched, rotation, origin, out float miss);
            return miss > VrCalibration.BoardFitLimit;
        }

        public static bool StillPoint(IReadOnlyList<Vector3> points, out Vector3 mean, out float spread)
        {
            mean = Vector3.zero;
            spread = float.PositiveInfinity;
            if (points == null || points.Count < 3) return false;
            foreach (var p in points) mean += p;
            mean /= points.Count;
            spread = 0f;
            foreach (var p in points) spread = Mathf.Max(spread, (p - mean).magnitude);
            return true;
        }

        // The message for the skeleton service
        public static string Json(IReadOnlyList<Vector3> touched, Quaternion rotation, Vector3 origin, float rms, float tipResidual, DateTime when)
        {
            var c = CultureInfo.InvariantCulture;
            string V(Vector3 v) => string.Format(c, "[{0:0.#####},{1:0.#####},{2:0.#####}]", v.x, v.y, v.z);
            var sb = new StringBuilder("{\"corners\":[");
            for (int i = 0; i < touched.Count; i++) sb.Append(i > 0 ? "," : "").Append(V(touched[i]));
            sb.Append("],\"board_origin\":").Append(V(origin));
            sb.Append(",\"board_R\":[").Append(V(rotation * Vector3.right)).Append(',').Append(V(rotation * Vector3.up)).Append(',').Append(V(rotation * Vector3.forward)).Append(']');
            sb.Append(string.Format(c, ",\"fit_rms_m\":{0:0.#####},\"tip_residual_m\":{1:0.#####},\"tip_residual_mm\":{2:0.##}", rms, tipResidual, tipResidual * 1000f));
            sb.Append(",\"square_m\":").Append(CameraPlaces.BoardSquare.ToString("0.#####", c));
            sb.Append(",\"time\":\"").Append(when.ToString("yyyy-MM-dd HH:mm:ss", c)).Append("\"}");
            return sb.ToString();
        }

        // The service's answer
        public static bool ParseAnswer(string json, out string message, out float rmsMetres) => ParseAnswer(json, out message, out rmsMetres, out _);

        public static bool ParseAnswer(string json, out string message, out float rmsMetres, out bool pending)
        {
            message = "";
            rmsMetres = float.NaN;
            pending = false;
            if (!(MiniJson.Parse(json) is Dictionary<string, object> root)) return false;
            if (root.TryGetValue("message", out object m) && m is string s) message = s;
            if (root.TryGetValue("rms_m", out object r) && r is double d) rmsMetres = (float)d;
            if (root.TryGetValue("pending", out object p) && p is bool waiting) pending = waiting;
            return root.TryGetValue("ok", out object ok) && ok is bool yes && yes;
        }

        // Posts the message
        public static string Post(string address, string body, out string error)
        {
            error = "";
            try
            {
                var request = (HttpWebRequest)WebRequest.Create(address);
                request.Method = "POST";
                request.ContentType = "application/json";
                request.Timeout = 8000;
                request.ReadWriteTimeout = 8000;
                request.Proxy = null;
                byte[] bytes = Encoding.UTF8.GetBytes(body);
                request.ContentLength = bytes.Length;
                using (var s = request.GetRequestStream()) s.Write(bytes, 0, bytes.Length);
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream()))
                    return reader.ReadToEnd();
            }
            catch (WebException e) when (e.Response is HttpWebResponse r)
            {
                using (var reader = new StreamReader(r.GetResponseStream())) return reader.ReadToEnd();
            }
            catch (Exception e)
            {
                error = e.Message;
                return null;
            }
        }
    }
}
