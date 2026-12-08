using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.XR;

namespace XRE.GroupProject.Quest3
{
    public sealed class TrainingArea : MonoBehaviour
    {
        public const float CheckSeconds = 10f;

        DateTime verticalsTime = DateTime.MinValue, areaTime = DateTime.MinValue;
        float nextCheck;
        bool running;
        int toolBoundaryKey = int.MinValue;
        Vector2[] area = new Vector2[0];
        string why = "";
        int boundaryKey;

        static string Verticals => Path.Combine(ProjectPaths.Data, "InstantHMR_Test", "verticals_2026-11-08.json");
        static string AreaFile => Path.Combine(LinkFiles.Calibration, "training_area.json");
        static string Tool => Path.Combine(LinkFiles.Tools, "quest_training_area.py");

        void Update()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + CheckSeconds;
            var boundary = HeadsetBoundary(out int key);
            DateTime v = Stamp(Verticals);
            if ((v != verticalsTime || key != toolBoundaryKey) && !running)
            {
                verticalsTime = v;
                toolBoundaryKey = key;
                running = true;
                string args = "--write" + (boundary.Length >= 3 ? " \"--boundary=" + Joined(boundary) + "\"" : "");
                LinkFiles.RunTool(Tool, args, (r, _) => { running = false; areaTime = DateTime.MinValue; });
            }
            DateTime a = Stamp(AreaFile);
            if (a != areaTime)
            {
                areaTime = a;
                area = ReadArea(AreaFile, out why);
                boundaryKey = -1;
            }
            var clipped = Clip(area, boundary);
            if (key != boundaryKey || clipped.Length != QuestSetup.TrainingArea.Length)
            {
                boundaryKey = key;
                QuestSetup.SetTrainingArea(ToCameraOffset(clipped));
                QuestSetup.SetTrainingAreaWhy(clipped.Length >= 3 ? "" : area.Length >= 3
                    ? "The cameras' area lies outside the headset's boundary: move the boundary or the cameras." : why);
            }
        }

        // "x,z;x,z;..." with a point as the decimal mark, whatever the computer's own
        static string Joined(Vector2[] pts)
        {
            var parts = new List<string>();
            foreach (var p in pts)
                parts.Add(p.x.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + "," + p.y.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
            return string.Join(";", parts);
        }

        static DateTime Stamp(string path)
        {
            try { return File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue; }
            catch (Exception) { return DateTime.MinValue; }
        }

        // The board room's in the Camera Offset's own axes, and back
        public static Vector2[] ToCameraOffset(Vector2[] room)
        {
            var o = new Vector2[room.Length];
            for (int i = 0; i < room.Length; i++) o[i] = new Vector2(room[i].x, -room[i].y);
            return o;
        }

        public static Vector2[] ReadArea(string path) => ReadArea(path, out _);

        // The outline in the board room, and the tool's reason when it has none
        public static Vector2[] ReadArea(string path, out string why)
        {
            why = "";
            try
            {
                if (!File.Exists(path) || !(MiniJson.Parse(File.ReadAllText(path)) is Dictionary<string, object> d)) return new Vector2[0];
                if (!LinkFiles.B(d, "ok"))
                {
                    why = LinkFiles.S(d, "message");
                    return new Vector2[0];
                }
                if (!((d.TryGetValue("rectangle", out var o) || d.TryGetValue("outline", out o)) && o is List<object> list)) return new Vector2[0];
                var pts = new List<Vector2>();
                foreach (var e in list)
                    if (e is List<object> xz && xz.Count >= 2 && xz[0] is double x && xz[1] is double z) pts.Add(new Vector2((float)x, (float)z));
                return pts.ToArray();
            }
            catch (Exception) { return new Vector2[0]; }
        }

        static readonly List<XRInputSubsystem> inputs = new List<XRInputSubsystem>();
        static readonly List<Vector3> points = new List<Vector3>();

        // The headset's own boundary in the board room, through the link
        static Vector2[] HeadsetBoundary(out int key)
        {
            key = 0;
            var link = QuestRoomLink.Instance;
            if (link == null || !link.HasApplied) return new Vector2[0];
            SubsystemManager.GetSubsystems(inputs);
            foreach (var s in inputs)
            {
                if (!s.running || !s.TryGetBoundaryPoints(points) || points.Count < 3) continue;
                var outPts = new Vector2[points.Count];
                for (int i = 0; i < points.Count; i++)
                {
                    var room = link.AppliedRigid.Apply(new double[] { points[i].x, points[i].y, -points[i].z });
                    outPts[i] = new Vector2((float)room[0], (float)room[2]);
                    key = (key * 31 + Mathf.RoundToInt(outPts[i].x * 20f)) * 31 + Mathf.RoundToInt(outPts[i].y * 20f);
                }
                return outPts;
            }
            return new Vector2[0];
        }

        // The area kept inside the boundary
        public static Vector2[] Clip(Vector2[] subject, Vector2[] boundary)
        {
            if (subject == null || subject.Length < 3) return new Vector2[0];
            if (boundary == null || boundary.Length < 3) return subject;
            var clip = Hull(boundary);
            var output = new List<Vector2>(subject);
            for (int i = 0; i < clip.Count && output.Count > 0; i++)
            {
                Vector2 a = clip[i], b = clip[(i + 1) % clip.Count];
                var input = output;
                output = new List<Vector2>();
                for (int j = 0; j < input.Count; j++)
                {
                    Vector2 p = input[j], q = input[(j + 1) % input.Count];
                    bool pin = Cross(b - a, p - a) >= 0f, qin = Cross(b - a, q - a) >= 0f;
                    if (pin) output.Add(p);
                    if (pin != qin) output.Add(Cut(a, b, p, q));
                }
            }
            return output.Count >= 3 ? output.ToArray() : new Vector2[0];
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        static Vector2 Cut(Vector2 a, Vector2 b, Vector2 p, Vector2 q)
        {
            Vector2 r = q - p, s = b - a;
            float d = Cross(r, s);
            if (Mathf.Abs(d) < 1e-9f) return p;
            float t = Cross(a - p, s) / d;
            return p + t * r;
        }

        // The convex hull, counter-clockwise
        public static List<Vector2> Hull(Vector2[] pts)
        {
            var p = new List<Vector2>(pts);
            p.Sort((u, v) => u.x != v.x ? u.x.CompareTo(v.x) : u.y.CompareTo(v.y));
            var h = new List<Vector2>();
            for (int pass = 0; pass < 2; pass++)
            {
                int start = h.Count;
                foreach (var q in p)
                {
                    while (h.Count >= start + 2 && Cross(h[h.Count - 1] - h[h.Count - 2], q - h[h.Count - 2]) <= 0f) h.RemoveAt(h.Count - 1);
                    h.Add(q);
                }
                h.RemoveAt(h.Count - 1);
                p.Reverse();
            }
            return h;
        }
    }
}
