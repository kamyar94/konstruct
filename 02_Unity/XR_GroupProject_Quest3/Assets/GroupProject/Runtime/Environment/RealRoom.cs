using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace XRE.GroupProject
{
    // Defines the real testing space: tracking-space and scene-frame conventions and room measurements
    public static class RealRoom
    {
        // The STAND spot in tracking space, and the room's forward there
        public static readonly Vector3 StandInTracking = new Vector3(-0.272f, 0f, -0.127f);
        public static readonly Vector3 ForwardInTracking = new Vector3(0.9990f, 0f, 0.0438f);

        public static readonly Vector3[] BoundaryTracking =
        {
            new Vector3(1.380f, 0f, 0.800f), new Vector3(-1.387f, 0f, 0.843f), new Vector3(-1.253f, 0f, -0.831f), new Vector3(-0.299f, 0f, -0.975f),
            new Vector3(-0.094f, 0f, -0.833f), new Vector3(1.085f, 0f, -0.901f), new Vector3(1.362f, 0f, -0.756f),
        };

        // The Kinect's depth camera in tracking space
        public static readonly Vector3 KinectTracking = new Vector3(1.703f, 1.416f, 0.118f);
        public const float KinectTiltDegrees = 16.2f;

        // The two phone cameras on tripods behind the trainee
        public static readonly (string name, Vector3 foot, float height)[] Tripods =
        {
            ("Camera Tripod Right", new Vector3(-1.953f, 0f, -1.410f), 1.762f),
            ("Camera Tripod Left", new Vector3(-2.257f, 0f, 0.462f), 1.885f),
        };

        public static readonly Vector3[] BoardTracking =
        {
            new Vector3(0.423f, 0f, 0.384f), new Vector3(0.466f, 0f, -0.163f), new Vector3(-0.299f, 0f, -0.224f), new Vector3(-0.343f, 0f, 0.323f),
        };

        // Scene to tracking
        static Quaternion Turn => Quaternion.LookRotation(ForwardInTracking.normalized, Vector3.up);

        public static Vector3 TrackingToScene(Vector3 p) => Quaternion.Inverse(Turn) * (p - StandInTracking);
        public static Vector3 SceneToTracking(Vector3 p) => Turn * p + StandInTracking;

        public static Vector3 OriginInScene => TrackingToScene(Vector3.zero);
        public static Quaternion OriginRotationInScene => Quaternion.Inverse(Turn);

        public static List<Vector3> BoundaryScene()
        {
            var list = new List<Vector3>();
            foreach (var p in BoundaryTracking) list.Add(TrackingToScene(p));
            return list;
        }

        public static List<Vector3> TripodsScene()
        {
            var list = new List<Vector3>();
            foreach (var t in Tripods) list.Add(TrackingToScene(t.foot));
            return list;
        }

        public static float SignedArea(IList<Vector3> poly)
        {
            double a = 0;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector3 p = poly[i], q = poly[(i + 1) % poly.Count];
                a += (double)p.x * q.z - (double)q.x * p.z;
            }
            return (float)(a / 2);
        }

        public static bool Contains(IList<Vector3> poly, Vector3 p)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                Vector3 a = poly[i], b = poly[j];
                if ((a.z > p.z) != (b.z > p.z) && p.x < (b.x - a.x) * (p.z - a.z) / (b.z - a.z) + a.x) inside = !inside;
            }
            return inside;
        }

        public static float DistanceToEdge(IList<Vector3> poly, Vector3 p)
        {
            float best = float.PositiveInfinity;
            for (int i = 0; i < poly.Count; i++)
                best = Mathf.Min(best, PointToSegment(Flat(p), Flat(poly[i]), Flat(poly[(i + 1) % poly.Count])));
            return best;
        }

        public static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);

        public static float PointToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            float t = d.sqrMagnitude < 1e-12f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude);
            return (p - (a + d * t)).magnitude;
        }

        public static bool SegmentsCross(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            float Cross(Vector2 u, Vector2 v) => u.x * v.y - u.y * v.x;
            float d1 = Cross(b - a, c - a), d2 = Cross(b - a, d - a), d3 = Cross(d - c, a - c), d4 = Cross(d - c, b - c);
            return ((d1 > 0f && d2 < 0f) || (d1 < 0f && d2 > 0f)) && ((d3 > 0f && d4 < 0f) || (d3 < 0f && d4 > 0f));
        }

        public static string FindChaperoneFile()
        {
            var candidates = new List<string>();
            try
            {
                string paths = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "openvr", "openvrpaths.vrpath");
                if (File.Exists(paths) && MiniJson.Parse(File.ReadAllText(paths)) is Dictionary<string, object> d &&
                    d.TryGetValue("config", out object config) && config is List<object> dirs)
                    foreach (object dir in dirs)
                        if (dir is string s) candidates.Add(Path.Combine(s, "chaperone_info.vrchap"));
            }
            catch (Exception) { }
            candidates.Add(@"C:\Program Files (x86)\Steam\config\chaperone_info.vrchap");
            candidates.Add(@"D:\Program Files (x86)\Steam\config\chaperone_info.vrchap");
            foreach (string c in candidates)
                try { if (File.Exists(c)) return c; }
                catch (Exception) { }
            return null;
        }

        // Reads the floor corners of the boundary from the room setup file, in tracking space
        public static List<Vector3> ReadBoundaryFile(string file)
        {
            try { return file != null && File.Exists(file) ? ParseBoundary(File.ReadAllText(file)) : null; }
            catch (Exception) { return null; }
        }

        // The boundary of the newest room setup in the text of chaperone_info.vrchap
        public static List<Vector3> ParseBoundary(string json)
        {
            if (!(MiniJson.Parse(json) is Dictionary<string, object> root) || !root.TryGetValue("universes", out object u) || !(u is List<object> universes))
                return null;
            Dictionary<string, object> newest = null;
            DateTime newestTime = DateTime.MinValue;
            foreach (object o in universes)
            {
                if (!(o is Dictionary<string, object> universe) || !universe.ContainsKey("collision_bounds")) continue;
                DateTime t = universe.TryGetValue("time", out object time) && time is string s ? ParseTime(s) : DateTime.MinValue;
                if (newest == null || t >= newestTime)
                {
                    newest = universe;
                    newestTime = t;
                }
            }
            if (newest == null || !(newest["collision_bounds"] is List<object> walls)) return null;
            var outline = new List<Vector3>();
            foreach (object w in walls)
            {
                if (!(w is List<object> corners)) continue;
                foreach (object c in corners)
                {
                    if (!(c is List<object> xyz) || xyz.Count < 3 || !(xyz[0] is double x) || !(xyz[1] is double y) || !(xyz[2] is double z)) continue;
                    if (Math.Abs(y) > 0.05) continue;   // a top corner
                    var p = new Vector3((float)x, 0f, (float)-z);
                    if (outline.Count == 0 || (Flat(outline[outline.Count - 1]) - Flat(p)).sqrMagnitude > 1e-6f) outline.Add(p);
                    break;                              // the wall's first floor corner
                }
            }
            if (outline.Count > 3 && (Flat(outline[0]) - Flat(outline[outline.Count - 1])).sqrMagnitude < 1e-6f) outline.RemoveAt(outline.Count - 1);
            float area = Mathf.Abs(SignedArea(outline));
            return outline.Count >= 3 && area > 0.5f && area < 400f ? outline : null;
        }

        public static DateTime ParseTime(string s)
        {
            string clean = string.Join(" ", s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            return DateTime.TryParseExact(clean, "ddd MMM d HH:mm:ss yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime t)
                ? t : DateTime.MinValue;
        }
    }
}
