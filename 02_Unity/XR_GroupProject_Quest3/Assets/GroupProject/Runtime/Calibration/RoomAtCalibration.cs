using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace XRE.GroupProject
{
    [Serializable]
    public sealed class RoomAtCalibration
    {
        [Serializable]
        public sealed class Station
        {
            public string name = "";
            public float[] p = new float[3];

            public Vector3 P => p != null && p.Length >= 3 ? new Vector3(p[0], p[1], p[2]) : Vector3.zero;
        }

        public string saved = "";
        public string setup = "";
        public float[] boundary = new float[0];
        public List<Station> stations = new List<Station>();

        public const string Words = "SteamVR's Room Setup changed since the last calibration: this calibration replaces the old one.";

        public const float JumpMetres = 0.25f, KeptApartMetres = 0.1f, CornerMetres = 0.1f;

        public const double SameCalibrationSeconds = 300;

        public static string OverridePath;
        public static string DefaultPath => OverridePath ?? Path.Combine(TutorialStore.DataRoot, "Calibration", "room_at_calibration.json");

        public int Corners => boundary != null ? boundary.Length / 2 : 0;
        public Vector3 Corner(int i) => new Vector3(boundary[2 * i], 0f, boundary[2 * i + 1]);

        public static RoomAtCalibration Take(IReadOnlyList<SteamVrReader.Reading> readings, IReadOnlyList<Vector3> boundsTracking, string setup, DateTime when)
        {
            var room = new RoomAtCalibration { saved = when.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), setup = setup ?? "" };
            var sums = new SortedDictionary<string, (Vector3 sum, int n)>(StringComparer.Ordinal);
            if (readings != null)
                foreach (var r in readings)
                {
                    if (r.Devices == null) continue;
                    foreach (var kv in r.Devices)
                    {
                        if (!kv.Key.StartsWith("base", StringComparison.Ordinal)) continue;
                        sums.TryGetValue(kv.Key, out var s);
                        sums[kv.Key] = (s.sum + kv.Value.P, s.n + 1);
                    }
                }
            foreach (var kv in sums)
            {
                Vector3 p = kv.Value.sum / kv.Value.n;
                room.stations.Add(new Station { name = kv.Key, p = new[] { p.x, p.y, p.z } });
            }
            if (boundsTracking != null && boundsTracking.Count >= 3)
            {
                room.boundary = new float[boundsTracking.Count * 2];
                for (int i = 0; i < boundsTracking.Count; i++)
                {
                    Vector3 c = SteamVrSpace.FromTracking(boundsTracking[i]);
                    room.boundary[2 * i] = c.x;
                    room.boundary[2 * i + 1] = c.z;
                }
            }
            return room;
        }

        public bool ChangedSince(RoomAtCalibration now, out string why)
        {
            var told = new List<string>();
            if (now != null && StationsJumped(now, out string stations)) told.Add(stations);
            if (now != null && BoundaryRedrawn(now, out string boundary)) told.Add(boundary);
            why = string.Join("; ", told);
            return told.Count > 0;
        }

        bool StationsJumped(RoomAtCalibration now, out string why)
        {
            why = "";
            var was = new List<Station>();
            var then = new List<Station>();
            if (stations != null)
                foreach (var s in stations)
                {
                    var n = now.stations != null ? now.stations.Find(x => x.name == s.name) : null;
                    if (n == null) continue;
                    was.Add(s);
                    then.Add(n);
                }
            if (was.Count < 2) return false;
            var moved = new List<string>();
            for (int i = 0; i < was.Count; i++)
            {
                float metres = (then[i].P - was[i].P).magnitude;
                if (metres <= JumpMetres) return false;
                moved.Add($"{was[i].name} {Metres(metres)} m");
            }
            var apart = new List<string>();
            for (int i = 0; i < was.Count; i++)
                for (int k = i + 1; k < was.Count; k++)
                {
                    float before = (was[k].P - was[i].P).magnitude, after = (then[k].P - then[i].P).magnitude;
                    if (Mathf.Abs(after - before) > KeptApartMetres) return false;
                    apart.Add($"{Metres(before)} m apart, now {Metres(after)} m");
                }
            why = "the base stations moved together (" + string.Join(", ", moved) + "; " + string.Join(", ", apart) + ")";
            return true;
        }

        // Another number of corners, or a corner moved
        bool BoundaryRedrawn(RoomAtCalibration now, out string why)
        {
            why = "";
            if (Corners < 3 || now.Corners < 3) return false;
            float most = 0f;
            if (Corners == now.Corners)
            {
                for (int i = 0; i < Corners; i++) most = Mathf.Max(most, (now.Corner(i) - Corner(i)).magnitude);
                if (most <= CornerMetres) return false;
            }
            why = $"the boundary had {Corners} corners and {Metres(Area())} m², now {now.Corners} and {Metres(now.Area())} m²"
                + (Corners == now.Corners ? $", a corner {Metres(most)} m away" : "");
            return true;
        }

        public float Area()
        {
            double sum = 0;
            for (int i = 0, n = Corners; i < n; i++)
            {
                Vector3 a = Corner(i), b = Corner((i + 1) % n);
                sum += (double)a.x * b.z - (double)b.x * a.z;
            }
            return Mathf.Abs((float)(sum / 2));
        }

        public bool Of(string serviceSaved)
        {
            if (!ParseSaved(serviceSaved, out DateTime service)) return true;
            return ParseSaved(saved, out DateTime mine) && Math.Abs((mine - service).TotalSeconds) <= SameCalibrationSeconds;
        }

        public static bool SetUpAfter(string setup, string saved)
        {
            string s = string.Join(" ", (setup ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            return DateTime.TryParseExact(s, "ddd MMM d HH:mm:ss yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime set)
                && ParseSaved(saved, out DateTime calibrated) && set > calibrated;
        }

        static bool ParseSaved(string s, out DateTime t) =>
            DateTime.TryParseExact(s ?? "", "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out t);

        static string Metres(float m) => m.ToString("0.00", CultureInfo.InvariantCulture);

        public static RoomAtCalibration Load(string path = null)
        {
            try
            {
                path ??= DefaultPath;
                if (!File.Exists(path)) return null;
                var room = JsonUtility.FromJson<RoomAtCalibration>(File.ReadAllText(path));
                if (room == null) return null;
                room.stations ??= new List<Station>();
                room.boundary ??= new float[0];
                return room;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] The room kept at the last calibration could not be read: " + e.Message);
                return null;
            }
        }

        public void Save(string path = null)
        {
            try
            {
                path ??= DefaultPath;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(this, true));
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] The room at this calibration could not be kept: " + e.Message);
            }
        }
    }
}
