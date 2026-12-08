using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace XRE.GroupProject
{
    // Place object with several objects
    public static class PlaceList
    {
        public const string RuleWords = "Each spot keeps 30 cm from the others, the yellow line and STAND.";
        // How far inside the training area's line a spot keeps, metres
        public const float LineClearM = 0.30f;
        public const string AllKeptWords = "Every object is kept.", ReadyWords = "Start VR when you are ready.";

        public static string Title(int objects) => objects > 1 ? "Place the objects" : "Place the object";

        public static string Line(int objects, string name) =>
            objects > 1 ? "Put each one where the cameras see it best, then start." : $"Put the {name} where the cameras see it best, then start.";

        // One object's chip
        public static (string word, UiTone tone) Row(KeptPlace kept, string objectId, DateTime? calibrated, bool seen, Vector2 nowXY, float nowYaw, bool nearLine = false)
        {
            if (kept == null || !kept.Holds(objectId, calibrated)) return seen ? ("To do", UiTone.Caution) : ("Not seen", UiTone.Resting);
            if (nearLine) return ("To do", UiTone.Caution);
            if (!seen || kept.SameAs(nowXY, nowYaw)) return ("Kept " + kept.Clock, UiTone.Safe);
            return ("Moved", UiTone.Caution);
        }

        // The live card without /placement's answer, from /objects alone
        public const string SpotComingWords = "The best spot comes with the object service's next answer.";
        public static (string headline, string line) WithoutSpot(bool seen, int roomCameras, string problem)
        {
            string why = string.IsNullOrEmpty(problem) ? SpotComingWords : problem;
            if (!seen || roomCameras <= 0) return ("Not seen yet", why);
            return (roomCameras == 1 ? "Seen by 1 camera" : $"Seen by {roomCameras} cameras", why);
        }

        public static bool SeenNow(bool hasAnswer, bool answerSees, bool objectsSee) => hasAnswer ? answerSees : objectsSee;

        // Why /placement gave nothing
        public static string NoAnswerWords(bool objectsAnswering, int responseCode) =>
            responseCode == 404 || objectsAnswering ? "The object service cannot work out the best spot yet." : "The object service is not answering.";

        // Place object's map with nothing to draw
        public const string MapComingWords = "The map comes with the object service's next answer.";
        public static string MapEmptyWords(bool camerasPlaced) => camerasPlaced ? MapComingWords : "Calibrate to place the cameras.";

        // How far a point lies inside a closed outline, for the line's 30 cm
        public static float InsideBy(IList<Vector2> outline, Vector2 p)
        {
            if (outline == null || outline.Count < 3) return float.PositiveInfinity;
            bool inside = false;
            float best = float.PositiveInfinity;
            for (int i = 0, j = outline.Count - 1; i < outline.Count; j = i++)
            {
                Vector2 a = outline[j], b = outline[i];
                if ((b.y > p.y) != (a.y > p.y) && p.x < (a.x - b.x) * (p.y - b.y) / (a.y - b.y) + b.x) inside = !inside;
                Vector2 ab = b - a;
                float t = ab.sqrMagnitude > 1e-9f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                best = Mathf.Min(best, (a + ab * t - p).magnitude);
            }
            return inside ? best : -best;
        }

        public static bool IsKept(string word) => word != null && word.StartsWith("Kept", StringComparison.Ordinal);

        public static bool Left(string word) => word == "To do" || word == "Not seen" || word == "Moved";

        // The sidebar's chip over every object
        public static (string word, UiTone tone) Step(IList<string> rows)
        {
            if (rows == null || rows.Count == 0) return ("", UiTone.Resting);
            if (rows.Any(w => w == "Moved")) return ("Moved", UiTone.Caution);
            if (rows.All(IsKept)) return ("Kept", UiTone.Safe);
            return ("To do", UiTone.Caution);
        }

        // The sidebar chip's line, also Start VR's list
        public static string StepLine(IList<string> names, IList<string> rows)
        {
            if (names == null || rows == null || names.Count == 0 || names.Count != rows.Count) return "";
            if (names.Count == 1)
            {
                string w = rows[0], n = names[0];
                return w == "Moved" ? $"The {n} moved since it was kept: place it again." : IsKept(w) ? $"The {n} is kept where the cameras see it." : $"Place the {n} where the cameras see it best.";
            }
            if (rows.All(IsKept)) return "Every object is kept where the cameras see it.";
            var lines = new List<string>();
            for (int i = 0; i < names.Count; i++)
                if (rows[i] == "Moved") lines.Add($"{names[i]} moved since it was kept: place it again.");
                else if (Left(rows[i])) lines.Add($"Place {names[i]}.");
            return string.Join("\n", lines);
        }

        // "1 of 3 kept"
        public static string KeptLine(IList<string> rows) => rows == null || rows.Count == 0 ? "" : $"{rows.Count(IsKept)} of {rows.Count} kept";

        // Place next
        public static int Next(IList<string> rows)
        {
            if (rows != null) for (int i = 0; i < rows.Count; i++) if (Left(rows[i])) return i;
            return -1;
        }

        // A camera's short name for a narrow tile and the map
        public static string ShortName(string full)
        {
            string s = (full ?? "").Trim();
            if (s.StartsWith("Kinect", StringComparison.OrdinalIgnoreCase)) return "Kinect";
            foreach (var maker in new[] { "Samsung ", "Galaxy ", "Google ", "Apple " })
                if (s.StartsWith(maker, StringComparison.OrdinalIgnoreCase) && s.Length > maker.Length) s = s.Substring(maker.Length).TrimStart();
            int space = s.IndexOf(' ');
            return space > 0 ? s.Substring(0, space) : s;
        }

        // A tile's footer
        public static string Reads(int[] codes)
        {
            if (codes == null || codes.Length == 0) return "";
            if (codes.Length == 1) return "Reads " + codes[0];
            return "Reads " + string.Join(", ", codes.Take(codes.Length - 1)) + " and " + codes[codes.Length - 1];
        }

        // Placement answers for several objects, with shared cameras and map frame merged in
        public sealed class Joint
        {
            public readonly Dictionary<string, BoxPlacementView> Views = new Dictionary<string, BoxPlacementView>();
            public readonly List<string> Order = new List<string>();
            public bool Apart = true;
            public string Message = "";
        }

        public static Joint ParseJoint(string json)
        {
            if (!(MiniJson.Parse(json ?? "") is Dictionary<string, object> root) || !root.TryGetValue("objects", out object o) || !(o is List<object> entries)) return null;
            var j = new Joint
            {
                Apart = !(root.TryGetValue("apart", out object a) && a is bool apart) || apart,
                Message = root.TryGetValue("message", out object m) && m is string said ? said : "",
            };
            root.TryGetValue("cameras", out object cameras);
            var frame = root.TryGetValue("map", out object mp) ? mp as Dictionary<string, object> : null;
            foreach (var e in entries)
            {
                if (!(e is Dictionary<string, object> entry) || !(entry.TryGetValue("id", out object idObj) && idObj is string id) || id.Length == 0) continue;
                var merged = new Dictionary<string, object>(entry);
                if (!merged.ContainsKey("cameras") && cameras != null) merged["cameras"] = cameras;
                if (frame != null)
                {
                    var map = new Dictionary<string, object>(frame);
                    if (entry.TryGetValue("map", out object own) && own is Dictionary<string, object> ownMap)
                        foreach (var kv in ownMap) map[kv.Key] = kv.Value;
                    merged["map"] = map;
                }
                var v = BoxPlacementView.FromRoot(merged);
                if (v != null) j.Views[id] = v;
            }
            if (root.TryGetValue("order", out object ord) && ord is List<object> order)
                foreach (var x in order) if (x is string s && s.Length > 0) j.Order.Add(s);
            return j;
        }
    }
}
