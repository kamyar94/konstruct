using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace XRE.GroupProject
{
    // The skeleton service's placement of SteamVR's room in the Kinect's space, as a Kinect calibration
    public sealed class HeadsetPlacement
    {
        public readonly float[] R = new float[9];   // row by row
        public Vector3 T;
        public float RmsMetres;
        public string Saved = "";
        public string Path = "";
        public DateTime FileTime;
        public bool SetAside;
        public string Why = "";
        // How the skeleton service placed it
        public string PlacedBy = "";
        // The skeleton service's reason when it found the placement out of date
        public string Stale = "";

        // Whether the placement can be used as the room's current calibration
        public static bool Holds(HeadsetPlacement p) => p != null && !p.SetAside && string.IsNullOrEmpty(p.Stale);

        static readonly Regex Number = new Regex(@"-?\d+(?:\.\d+)?(?:[eE][-+]?\d+)?");

        // Reads a placement file
        public static HeadsetPlacement Read(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
                var p = Parse(File.ReadAllText(path));
                if (p == null) return null;
                p.Path = path;
                p.FileTime = File.GetLastWriteTimeUtc(path);
                return p;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static HeadsetPlacement Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            float[] r = Numbers(json, "\"R\"", 9), t = Numbers(json, "\"t\"", 3), rms = Numbers(json, "\"rms_m\"", 1);
            if (r == null || t == null) return null;
            var p = new HeadsetPlacement { T = new Vector3(t[0], t[1], t[2]), RmsMetres = rms != null ? rms[0] : -1f };
            Array.Copy(r, p.R, 9);
            var saved = Regex.Match(json, "\"saved\"\\s*:\\s*\"([^\"]*)\"");
            if (saved.Success) p.Saved = saved.Groups[1].Value;
            var by = Regex.Match(json, "\"placed_by\"\\s*:\\s*\"([^\"]*)\"");
            if (by.Success) p.PlacedBy = by.Groups[1].Value;
            var stale = Regex.Match(json, "\"stale\"\\s*:\\s*\"([^\"]*)\"");
            if (stale.Success) p.Stale = stale.Groups[1].Value;
            float det = r[0] * (r[4] * r[8] - r[5] * r[7]) - r[1] * (r[3] * r[8] - r[5] * r[6]) + r[2] * (r[3] * r[7] - r[4] * r[6]);
            return Mathf.Abs(det - 1f) < 0.05f ? p : null;
        }

        // The first count numbers after a key, or null
        static float[] Numbers(string json, string key, int count)
        {
            int at = json.IndexOf(key, StringComparison.Ordinal);
            if (at < 0) return null;
            int colon = json.IndexOf(':', at + key.Length);
            if (colon < 0) return null;
            var values = new float[count];
            int n = 0;
            for (var m = Number.Match(json, colon + 1); m.Success && n < count; m = m.NextMatch())
            {
                if (json.IndexOf('"', colon + 1, m.Index - colon - 1) >= 0 && n == 0) return null;
                values[n++] = float.Parse(m.Value, NumberStyles.Float, CultureInfo.InvariantCulture);
            }
            return n == count ? values : null;
        }

        // The trainer's calibration
        public KinectCalibration ToCalibration()
        {
            float[] f = { 1f, 1f, -1f }, g = { -1f, 1f, 1f };
            var m = Matrix4x4.identity;
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                    m[i, j] = f[i] * R[j * 3 + i] * g[j];
            var tr = new Vector3();
            for (int i = 0; i < 3; i++)
            {
                float s = 0f;
                for (int j = 0; j < 3; j++) s += R[j * 3 + i] * T[j];
                tr[i] = -f[i] * s;
            }
            Quaternion rotation = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1));
            return new KinectCalibration
            {
                rotation = rotation,
                translation = tr,
                rmsMetres = RmsMetres,
                samples = 0,
                date = string.IsNullOrEmpty(Saved) ? FileTime.ToLocalTime().ToString("yyyy-MM-dd HH:mm") : Saved,
            };
        }

        // The newest placement among the given files
        public static HeadsetPlacement Newest(string[] paths)
        {
            HeadsetPlacement best = null, marker = null;
            foreach (var path in paths)
            {
                string file = TrackingSettings.Resolve(path);
                var p = Read(file);
                if (p != null)
                {
                    if (best == null || p.FileTime > best.FileTime) best = p;
                    continue;
                }
                var m = ReadMarker(file);
                if (m != null && (marker == null || m.FileTime > marker.FileTime)) marker = m;
            }
            return marker != null && (best == null || marker.FileTime > best.FileTime) ? marker : best;
        }

        // A set-aside marker
        public static HeadsetPlacement ReadMarker(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
                var m = ParseMarker(File.ReadAllText(path));
                if (m == null) return null;
                m.Path = path;
                m.FileTime = File.GetLastWriteTimeUtc(path);
                return m;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static HeadsetPlacement ParseMarker(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            var forgotten = Regex.Match(json, "\"forgotten\"\\s*:\\s*\"([^\"]*)\"");
            if (!forgotten.Success) return null;
            var why = Regex.Match(json, "\"why\"\\s*:\\s*\"([^\"]*)\"");
            return new HeadsetPlacement { SetAside = true, Saved = forgotten.Groups[1].Value, Why = why.Success ? why.Groups[1].Value : "" };
        }
    }
}
