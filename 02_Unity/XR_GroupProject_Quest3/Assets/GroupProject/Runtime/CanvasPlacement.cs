using System;
using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // Where Stay in view puts the floating tablet, and the way there, as pure rules
    public static class CanvasPlacement
    {
        public const float DeadZoneDegrees = 30f, DeadZoneMetres = 0.5f, OutsideSeconds = 0.8f, HeadingSeconds = 0.5f;
        public const float MinDistance = 0.6f, MaxDistance = 1.3f, DegreesPerSecond = 40f, MinGlide = 0.8f, MaxGlide = 2.5f;
        public const float SampleMetres = 0.1f, RetryDegrees = 15f, RetryMetres = 0.3f, PauseAfterSeconds = 0.5f;
        static readonly float[] Sides = { 10f, -10f, 20f, -20f, 30f, -30f };
        const float Step = 0.15f;

        public struct Spot
        {
            public float Turn, Distance, Height;
            public Spot(float turn, float distance, float height) { Turn = turn; Distance = distance; Height = height; }
            public override string ToString() => $"{Turn:0}°, {Distance:0.00} m, {Height:0.00} m up";
        }

        // A direction's yaw
        public static float Yaw(Vector3 forward) => Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;

        static Vector3 Along(float yaw) => new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));

        public static float SmoothHeading(float heading, float yaw, float dt) =>
            heading + Mathf.DeltaAngle(heading, yaw) * (1f - Mathf.Exp(-dt / HeadingSeconds));

        public static Spot SpotOf(Vector3 head, float heading, Vector3 centre)
        {
            Vector3 d = new Vector3(centre.x - head.x, 0f, centre.z - head.z);
            return new Spot(Mathf.DeltaAngle(heading, Yaw(d)), Mathf.Clamp(d.magnitude, MinDistance, MaxDistance), centre.y);
        }

        public static Vector3 Place(Vector3 head, float heading, Spot s)
        {
            Vector3 p = head + Along(heading + s.Turn) * s.Distance;
            p.y = s.Height;
            return p;
        }

        // Within the dead zone
        public static bool InDeadZone(Vector3 head, float heading, Spot s, Vector3 centre)
        {
            Vector3 d = new Vector3(centre.x - head.x, 0f, centre.z - head.z);
            float off = Mathf.Abs(Mathf.DeltaAngle(heading + s.Turn, Yaw(d)));
            return off <= DeadZoneDegrees && Mathf.Abs(d.magnitude - s.Distance) <= DeadZoneMetres;
        }

        // The spot, then the nearest others in the order tried
        public static IEnumerable<Spot> Candidates(Spot s)
        {
            yield return s;
            var singles = new List<Spot>();
            foreach (float a in Sides) singles.Add(new Spot(s.Turn + a, s.Distance, s.Height));
            singles.Add(new Spot(s.Turn, Mathf.Max(MinDistance, s.Distance - Step), s.Height));
            singles.Add(new Spot(s.Turn, Mathf.Min(MaxDistance, s.Distance + Step), s.Height));
            singles.Add(new Spot(s.Turn, s.Distance, s.Height + Step));
            singles.Add(new Spot(s.Turn, s.Distance, s.Height - Step));
            foreach (var c in singles) yield return c;
            foreach (float a in Sides)
                foreach (var (dd, dh) in new[] { (-Step, 0f), (Step, 0f), (0f, Step), (0f, -Step) })
                    yield return new Spot(s.Turn + a, Mathf.Clamp(s.Distance + dd, MinDistance, MaxDistance), s.Height + dh);
        }

        public static Vector3 OnArc(Vector3 head, Vector3 from, Vector3 to, float k)
        {
            Vector3 a = new Vector3(from.x - head.x, 0f, from.z - head.z), b = new Vector3(to.x - head.x, 0f, to.z - head.z);
            float ya = Yaw(a), yb = Yaw(b);
            float yaw = ya + Mathf.DeltaAngle(ya, yb) * k;
            float d = Mathf.Lerp(a.magnitude, b.magnitude, k);
            Vector3 p = head + Along(yaw) * d;
            p.y = Mathf.Lerp(from.y, to.y, k);
            return p;
        }

        // The turn the arc makes about the head, in degrees
        public static float ArcDegrees(Vector3 head, Vector3 from, Vector3 to) =>
            Mathf.Abs(Mathf.DeltaAngle(Yaw(new Vector3(from.x - head.x, 0f, from.z - head.z)), Yaw(new Vector3(to.x - head.x, 0f, to.z - head.z))));

        // The arc sampled every SampleMetres
        public static List<Vector3> Arc(Vector3 head, Vector3 from, Vector3 to)
        {
            Vector3 a = new Vector3(from.x - head.x, 0f, from.z - head.z), b = new Vector3(to.x - head.x, 0f, to.z - head.z);
            float length = ArcDegrees(head, from, to) * Mathf.Deg2Rad * Mathf.Max(a.magnitude, b.magnitude)
                           + Mathf.Abs(a.magnitude - b.magnitude) + Mathf.Abs(from.y - to.y);
            int n = Mathf.Max(1, Mathf.CeilToInt(length / SampleMetres));
            var list = new List<Vector3>(n + 1);
            for (int i = 0; i <= n; i++) list.Add(OnArc(head, from, to, i / (float)n));
            return list;
        }

        // The glide's length for its turn about the head
        public static float GlideSeconds(float degrees) => Mathf.Clamp(Mathf.Abs(degrees) / DegreesPerSecond, MinGlide, MaxGlide);

        // Eased in and out
        public static float Ease(float k)
        {
            k = Mathf.Clamp01(k);
            return k * k * (3f - 2f * k);
        }

        // Where to glide
        public static bool Plan(Vector3 head, float heading, Spot spot, Vector3 current, Func<Vector3, bool> clear, out Vector3 target, out List<Vector3> path) =>
            Plan(head, heading, spot, current, clear, out target, out path, out _);

        public static bool Plan(Vector3 head, float heading, Spot spot, Vector3 current, Func<Vector3, bool> clear, out Vector3 target, out List<Vector3> path, out Spot chosen)
        {
            chosen = spot;
            foreach (var c in Candidates(spot))
            {
                Vector3 at = Place(head, heading, c);
                if (!clear(at)) continue;
                var arc = Arc(head, current, at);
                bool way = true;
                for (int i = 1; i < arc.Count && way; i++) way = clear(arc[i]);
                if (!way) continue;
                target = at;
                path = arc;
                chosen = c;
                return true;
            }
            target = current;
            path = null;
            return false;
        }

        // Its spot at the nearest distance
        public static Spot Nearest(Spot s) => new Spot(s.Turn, MinDistance, s.Height);

        public static Vector3 Fallback(Vector3 head, float heading, Spot spot, Func<Vector3, bool> clear, Func<Vector3, bool> looser, out Spot chosen)
        {
            var tried = new List<Spot>(Candidates(spot)) { Nearest(spot) };
            foreach (var test in new[] { clear, looser })
            {
                if (test == null) continue;
                foreach (var c in tried)
                {
                    Vector3 at = Place(head, heading, c);
                    if (!test(at)) continue;
                    chosen = c;
                    return at;
                }
            }
            chosen = Nearest(spot);
            return Place(head, heading, chosen);
        }

        // A candidate in words, against its spot
        public static string Describe(Spot spot, Spot chosen)
        {
            var parts = new List<string>();
            float turn = Mathf.DeltaAngle(spot.Turn, chosen.Turn), d = chosen.Distance - spot.Distance, h = chosen.Height - spot.Height;
            if (Mathf.Abs(turn) > 0.5f) parts.Add($"{Mathf.Abs(turn):0}° to the {(turn > 0f ? "right" : "left")}");
            if (Mathf.Abs(d) > 0.005f) parts.Add($"{Mathf.Abs(d):0.00} m {(d < 0f ? "nearer" : "further")}");
            if (Mathf.Abs(h) > 0.005f) parts.Add($"{Mathf.Abs(h):0.00} m {(h > 0f ? "up" : "down")}");
            return parts.Count == 0 ? "its spot" : string.Join(", ", parts);
        }

        // The side of the tablet the docked heads-up wing goes on
        public static int WingSide(Vector3 head, float heading, Vector3 centre)
        {
            Vector3 d = new Vector3(centre.x - head.x, 0f, centre.z - head.z);
            return Mathf.DeltaAngle(heading, Yaw(d)) >= 0f ? -1 : 1;
        }
    }
}
