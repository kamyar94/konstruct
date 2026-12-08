using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Threading;
using UnityEngine;

namespace XRE.GroupProject
{
    // SteamVR's standing space: metres, y up, right-handed, z backward
    public static class SteamVrSpace
    {
        // A tracked device as the reader gives it
        public struct Device
        {
            public Vector3 P;
            public float[] R;
        }

        public static Vector3 ToTracking(Vector3 steamvr) => new Vector3(steamvr.x, steamvr.y, -steamvr.z);
        public static Vector3 FromTracking(Vector3 tracking) => new Vector3(tracking.x, tracking.y, -tracking.z);

        public static Vector3 Rotate(float[] r, Vector3 v) =>
            new Vector3(r[0] * v.x + r[1] * v.y + r[2] * v.z, r[3] * v.x + r[4] * v.y + r[5] * v.z, r[6] * v.x + r[7] * v.y + r[8] * v.z);

        public static Vector3 RotateBack(float[] r, Vector3 v) =>
            new Vector3(r[0] * v.x + r[3] * v.y + r[6] * v.z, r[1] * v.x + r[4] * v.y + r[7] * v.z, r[2] * v.x + r[5] * v.y + r[8] * v.z);

        public static Vector3 PointOn(Device d, Vector3 local) => d.P + Rotate(d.R, local);

        public static Pose ToTrackingPose(Device d) => CameraPlaces.BaseStationPose(new[] { d.P.x, d.P.y, d.P.z }, d.R);

        // The angle between two device rotations, in degrees
        public static float AngleBetween(float[] a, float[] b)
        {
            double trace = 0;
            for (int i = 0; i < 3; i++)
                for (int k = 0; k < 3; k++) trace += a[k * 3 + i] * b[k * 3 + i];
            return (float)(Math.Acos(Math.Max(-1.0, Math.Min(1.0, (trace - 1.0) / 2.0))) * 180.0 / Math.PI);
        }

        // /devices
        public static Dictionary<string, Device> ParseDevices(string json, out double time)
        {
            time = 0;
            if (!(MiniJson.Parse(json) is Dictionary<string, object> root) || !root.TryGetValue("devices", out object dv) || !(dv is Dictionary<string, object> devices))
                return null;
            if (root.TryGetValue("t", out object t) && t is double seconds) time = seconds;
            var all = new Dictionary<string, Device>();
            foreach (var kv in devices)
            {
                if (!(kv.Value is Dictionary<string, object> d)) continue;
                if (d.TryGetValue("valid", out object v) && v is bool ok && !ok) continue;
                float[] p = Numbers(d, "p");
                float[] r = Rows(d, "R");
                if (p == null || p.Length < 3 || r == null) continue;
                all[kv.Key] = new Device { P = new Vector3(p[0], p[1], p[2]), R = r };
            }
            return all;
        }

        // /devices' "headset" block
        public static void ParseHeadset(string json, out string state, out string message)
        {
            state = message = "";
            if (!(MiniJson.Parse(json) is Dictionary<string, object> root) || !root.TryGetValue("headset", out object h) || !(h is Dictionary<string, object> headset))
                return;
            if (headset.TryGetValue("state", out object s) && s is string st) state = st;
            if (headset.TryGetValue("message", out object m) && m is string ms) message = ms;
        }

        // /bounds
        public static List<Vector3> ParseBounds(string json, out string setup)
        {
            setup = "";
            if (!(MiniJson.Parse(json) is Dictionary<string, object> root)) return null;
            if (root.TryGetValue("time", out object t) && t is string s) setup = s;
            if (!root.TryGetValue("outline", out object o) || !(o is List<object> outline)) return null;
            var corners = new List<Vector3>();
            foreach (var c in outline)
                if (c is List<object> xz && xz.Count >= 2 && xz[0] is double x && xz[1] is double z)
                    corners.Add(ToTracking(new Vector3((float)x, 0f, (float)z)));
            return corners.Count >= 3 ? corners : null;
        }

        static float[] Numbers(Dictionary<string, object> d, string key)
        {
            if (!d.TryGetValue(key, out object v) || !(v is List<object> list)) return null;
            var n = new float[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                if (!(list[i] is double x)) return null;
                n[i] = (float)x;
            }
            return n;
        }

        static float[] Rows(Dictionary<string, object> d, string key)
        {
            if (!d.TryGetValue(key, out object v) || !(v is List<object> rows) || rows.Count != 3) return null;
            var r = new float[9];
            for (int i = 0; i < 3; i++)
            {
                if (!(rows[i] is List<object> row) || row.Count != 3) return null;
                for (int k = 0; k < 3; k++)
                {
                    if (!(row[k] is double x)) return null;
                    r[i * 3 + k] = (float)x;
                }
            }
            return r;
        }
    }

    // Reads the headset reader on a thread of its own
    public sealed class SteamVrReader : MonoBehaviour
    {
        public struct Reading
        {
            public double Time;   // the reader's time, Unix seconds
            public Dictionary<string, SteamVrSpace.Device> Devices;
            public string HeadsetState, HeadsetMessage;
        }

        public const double KeepSeconds = 30.0, BoundsSeconds = 5.0;

        public static SteamVrReader Active { get; private set; }

        readonly object gate = new object();
        readonly List<Reading> readings = new List<Reading>();
        volatile bool running, boundsNow;
        volatile float rate = 2f;
        string devicesUrl = "http://127.0.0.1:8453/devices", boundsUrl = "http://127.0.0.1:8453/bounds";
        List<Vector3> bounds;
        string boundsSetup = "";
        int boundsVersion;

        readonly Dictionary<object, float> wants = new Dictionary<object, float>();

        // Readings per second
        public float Rate => rate;

        public void Want(object who, float perSecond)
        {
            lock (gate)
            {
                if (perSecond > 0f) wants[who] = perSecond;
                else wants.Remove(who);
                float most = 2f;
                foreach (var w in wants.Values) most = Mathf.Max(most, w);
                rate = Mathf.Min(most, 90f);
            }
        }
        public bool Answering { get; private set; }
        public int BoundsVersion { get { lock (gate) return boundsVersion; } }
        public string BoundsSetup { get { lock (gate) return boundsSetup; } }

        public static double Now => (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;

        public static SteamVrReader Ensure(GameObject host)
        {
            if (Active != null) return Active;
            var r = host.GetComponent<SteamVrReader>();
            return r != null ? r : host.AddComponent<SteamVrReader>();
        }

        void Awake() => Active = this;

        void Start()
        {
            TrackingSettings.FindRoot();
            var part = TrackingSettings.Load(TrackingSettings.DefaultPath).Part("devices");
            if (part != null && !string.IsNullOrEmpty(part.check))
            {
                devicesUrl = part.check;
                boundsUrl = part.check.EndsWith("/devices", StringComparison.Ordinal) ? part.check.Substring(0, part.check.Length - 8) + "/bounds" : boundsUrl;
            }
            running = true;
            new Thread(Run) { IsBackground = true, Name = "SteamVR reader" }.Start();
        }

        void OnDestroy()
        {
            running = false;
            if (Active == this) Active = null;
        }

        public void ReadBoundsNow() => boundsNow = true;

        // The room's boundary in tracking space as last read, or null
        public List<Vector3> Bounds()
        {
            lock (gate) return bounds != null ? new List<Vector3>(bounds) : null;
        }

        public bool Latest(out Reading reading)
        {
            lock (gate)
            {
                reading = readings.Count > 0 ? readings[readings.Count - 1] : default;
                return readings.Count > 0;
            }
        }

        // The readings between two times, oldest first
        public List<Reading> Between(double from, double to)
        {
            var list = new List<Reading>();
            lock (gate)
                foreach (var r in readings)
                    if (r.Time >= from && r.Time <= to) list.Add(r);
            return list;
        }

        void Run()
        {
            double nextBounds = 0;
            while (running)
            {
                double started = Now;
                string text = Get(devicesUrl, 800);
                double t = 0;
                var devices = text != null ? SteamVrSpace.ParseDevices(text, out t) : null;
                Answering = devices != null;
                if (devices != null)
                {
                    if (t <= 0) t = started;
                    SteamVrSpace.ParseHeadset(text, out string headsetState, out string headsetMessage);
                    lock (gate)
                    {
                        if (readings.Count == 0 || t > readings[readings.Count - 1].Time)
                            readings.Add(new Reading { Time = t, Devices = devices, HeadsetState = headsetState, HeadsetMessage = headsetMessage });
                        while (readings.Count > 0 && readings[readings.Count - 1].Time - readings[0].Time > KeepSeconds) readings.RemoveAt(0);
                    }
                }
                if (boundsNow || Now >= nextBounds)
                {
                    boundsNow = false;
                    nextBounds = Now + BoundsSeconds;
                    string b = Get(boundsUrl, 1500);
                    string setup = "";
                    var corners = b != null ? SteamVrSpace.ParseBounds(b, out setup) : null;
                    if (corners != null)
                        lock (gate)
                        {
                            if (bounds == null || !SameCorners(bounds, corners))
                            {
                                bounds = corners;
                                boundsSetup = setup;
                                boundsVersion++;
                            }
                        }
                }
                double wait = 1.0 / rate - (Now - started);
                if (wait > 0) Thread.Sleep((int)(wait * 1000));
            }
        }

        static bool SameCorners(List<Vector3> a, List<Vector3> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if ((a[i] - b[i]).sqrMagnitude > 1e-6f) return false;
            return true;
        }

        static string Get(string address, int timeoutMs)
        {
            try
            {
                var request = (HttpWebRequest)WebRequest.Create(address);
                request.Timeout = timeoutMs;
                request.ReadWriteTimeout = timeoutMs;
                request.Proxy = null;
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream()))
                    return response.StatusCode == HttpStatusCode.OK ? reader.ReadToEnd() : null;
            }
            catch (Exception) { return null; }
        }
    }
}
