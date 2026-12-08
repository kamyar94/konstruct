using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace XRE.GroupProject
{
    // Live guidance for placing an object, as move and turn sentences from the placement answer
    public static class PlaceGuide
    {
        public const float NameDegrees = 30f, OnMetres = 0.10f, OnDegrees = 20f;

        public struct Landmark
        {
            public string Name;
            public Vector2 MapXY;
            public Landmark(string name, Vector2 at) { Name = name; MapXY = at; }
        }

        public struct Advice
        {
            public string Headline, Line, First, Second;
            public bool OnSpot, Seen;
            public string SeenChip, SpotChip, FrontChip, FrontRow;
            public UiTone SeenTone, SpotTone, FrontTone;
        }

        // A camera's name in a sentence
        public static string Named(string camera)
        {
            string n = UiCopy.DeviceName(camera ?? "");
            if (n.ToLowerInvariant().StartsWith("kinect")) return "the Kinect";
            return n == "STAND" ? n : "the " + n;
        }

        public static List<Landmark> Landmarks(BoxPlacementView v, Vector2? stand)
        {
            var list = new List<Landmark>();
            if (v != null) foreach (var c in v.Cameras) list.Add(new Landmark(Named(c.Name), c.MapXY));
            if (stand.HasValue) list.Add(new Landmark("STAND", stand.Value));
            return list;
        }

        // The landmark whose bearing from a point is nearest a direction, within NameDegrees
        public static string Nearest(Vector2 from, Vector2 direction, IList<Landmark> landmarks, float withinDegrees = -1f)
        {
            if (direction.sqrMagnitude < 1e-8f) return null;
            string best = null;
            float bestAngle = (withinDegrees > 0f ? withinDegrees : NameDegrees) + 1e-3f;
            foreach (var l in landmarks)
            {
                Vector2 to = l.MapXY - from;
                if (to.sqrMagnitude < 1e-6f) continue;
                float a = Vector2.Angle(direction, to);
                if (a < bestAngle)
                {
                    bestAngle = a;
                    best = l.Name;
                }
            }
            return best;
        }

        // The direction on the map of a yaw
        public static Vector2 FrontOf(float yawDeg)
        {
            float b = (yawDeg + 180f) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(b), Mathf.Cos(b));
        }

        public static string Cm(float metres) => Mathf.RoundToInt(metres * 100f).ToString(CultureInfo.InvariantCulture) + " cm";

        public static Advice Advise(BoxPlacementView v, Vector2? stand, int cameraCount)
        {
            var a = new Advice();
            int total = Mathf.Max(cameraCount, v != null ? v.Cameras.Count : 0);
            bool seen = v != null && v.Now.Known && v.Now.Cameras > 0;
            a.Seen = seen;
            var marks = Landmarks(v, stand);
            Vector2 now = v != null ? v.Now.MapXY : Vector2.zero, best = v != null ? v.Best.MapXY : Vector2.zero;
            float dist = v != null && v.Now.ToBestM >= 0f ? v.Now.ToBestM : (best - now).magnitude;
            float turn = v != null ? Mathf.Abs(v.Now.TurnDeg) : 0f;
            string facing = v != null ? Nearest(best, FrontOf(v.Best.YawDeg), marks) ?? Nearest(best, FrontOf(v.Best.YawDeg), marks, 180f) : null;
            a.FrontRow = "Front faces " + (facing ?? "the outline");
            a.SeenChip = $"{(seen ? v.Now.Cameras : 0)} of {total} cameras";
            a.SeenTone = seen && v.Now.Cameras >= total && total > 0 ? UiTone.Safe : UiTone.Caution;
            a.OnSpot = seen && dist <= OnMetres && turn <= OnDegrees;
            a.SpotChip = seen && dist <= OnMetres ? "Within 10 cm" : seen ? Cm(dist) + " away" : "Not in view";
            a.SpotTone = seen && dist <= OnMetres ? UiTone.Safe : UiTone.Caution;
            a.FrontChip = seen && turn <= OnDegrees ? "Within 20°" : seen ? Mathf.RoundToInt(turn) + "° off" : "Not in view";
            a.FrontTone = seen && turn <= OnDegrees ? UiTone.Safe : UiTone.Caution;
            if (!seen)
            {
                a.Headline = "Not seen yet";
                a.First = "Bring the Box into the cameras' view.";
                a.Second = "The spot is drawn on every picture.";
            }
            else if (a.OnSpot)
            {
                a.Headline = v.Now.Cameras == 1 ? "Seen by 1 camera" : $"Seen by {v.Now.Cameras} cameras";
                a.First = "On the spot.";
                a.Second = "Keep it here.";
            }
            else
            {
                a.Headline = v.Now.Cameras == 1 ? "Seen by 1 camera" : $"Seen by {v.Now.Cameras} cameras";
                if (dist > OnMetres)
                {
                    string toward = Nearest(now, best - now, marks);
                    a.First = toward != null ? $"Move it {Cm(dist)} toward {toward}." : $"Move it {Cm(dist)} along the line on the map.";
                }
                else a.First = "It is on the spot.";
                a.Second = turn > OnDegrees ? (facing != null ? $"Then turn it until its front faces {facing}." : "Then turn it until it lines up with the outline.")
                    : "Its turn is right.";
            }
            int read = v != null ? v.Now.ReadCount : 0, bestReads = v != null ? v.Best.Reads : 0;
            a.Line = !seen ? $"On the spot the cameras read {bestReads} markers."
                : a.OnSpot ? $"{Math.Max(read, bestReads)} markers read in all."
                : $"{read} marker{(read == 1 ? "" : "s")} read in all. On the spot: {bestReads}, and larger.";
            return a;
        }

        // The sides of an object a camera reads, from the faces of the markers it sees
        public static string Sides(ObjectSpec spec, IEnumerable<int> codes)
        {
            if (spec == null || codes == null) return "Not in view";
            var faces = new List<string>();
            foreach (int code in codes)
                foreach (var m in spec.markers)
                    if (m.id == code && !string.IsNullOrEmpty(m.face) && !faces.Contains(m.face)) faces.Add(m.face);
            if (faces.Count == 0) return "Not in view";
            var words = new List<string>();
            foreach (var f in faces) words.Add(f == "top" || f == "bottom" ? "the " + f : "the " + f + " side");
            return "Sees " + (words.Count == 1 ? words[0] : string.Join(", ", words.GetRange(0, words.Count - 1)) + " and " + words[words.Count - 1]);
        }

        public static int MarkersOf(ObjectSpec spec, IEnumerable<int> cameraMarkers)
        {
            if (spec == null || cameraMarkers == null) return 0;
            int n = 0;
            foreach (int code in cameraMarkers)
                foreach (var m in spec.markers)
                    if (m.id == code) { n++; break; }
            return n;
        }

        public static (bool shown, string chip, UiTone tone, string footer, int[] codes) Tile(BoxPlacementView v, int index, ObjectSpec spec)
        {
            if (v == null || !v.Now.PerCamera || index <= 0) return (false, "", UiTone.Resting, "", new int[0]);
            var codes = v.Now.SeenBy.TryGetValue(index, out var c) && c != null ? c : new int[0];
            var (chip, tone) = MarkersChip(codes.Length);
            string footer = "";
            if (codes.Length > 0)
            {
                footer = Sides(spec, codes);
                if (footer == "Not in view") footer = "Reads " + (codes.Length == 1 ? codes[0].ToString() : string.Join(", ", codes.Take(codes.Length - 1)) + " and " + codes[codes.Length - 1]);
            }
            return (true, chip, tone, footer, codes);
        }

        public static (string word, UiTone tone) MarkersChip(int n) =>
            n >= 2 ? ($"{n} markers", UiTone.Safe) : n == 1 ? ("1 marker", UiTone.Caution) : ("Not in view", UiTone.Resting);
    }
}
