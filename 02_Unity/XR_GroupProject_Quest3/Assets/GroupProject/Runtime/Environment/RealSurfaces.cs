using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // The real room's horizontal surfaces in the scene, for standing a figure on a table in the real room
    public static class RealSurfaces
    {
        public sealed class Surface
        {
            public string Label = "";
            public Vector3[] Outline = new Vector3[0];
            public Vector3 Centre;                          // world
            public float Height;                            // world y of the surface
            public Vector2 Size;                            // its rectangle's sides
            public float Above;                             // its height above the room's floor
            public string Name => Label == "table" ? "Table" : Label == "shelf" ? "Shelf" : Label == "couch" ? "Couch" : Label == "bed" ? "Bed" : "Surface";
            // "Table \u00B7 74 cm"
            public string Tag => $"{Name} \u00B7 {Mathf.RoundToInt(Above * 100f)} cm";
        }

        public enum ScanState { Unknown, Loading, NoScan, NoSurfaces, Ready, Unavailable }

        public const float MinSideM = 0.30f;                // smaller surfaces are left out
        public const float MaxTiltDeg = 10f;
        public const float LowestM = 0.10f, HighestM = 2.0f;// above the floor
        public const float TableLowM = 0.55f, TableHighM = 1.10f, TableMinSideM = 0.40f;

        // The label to show for a surface
        public static string LabelFor(string label, float above, float sideA, float sideB)
        {
            label = string.IsNullOrEmpty(label) ? "surface" : label;
            if (label != "surface") return label;
            return above >= TableLowM && above <= TableHighM && Mathf.Min(sideA, sideB) >= TableMinSideM ? "table" : label;
        }

        public const string HoverHint = "Pinch and move: onto the floor or a table";
        public const string OnlyFloorCarrying = "Only the floor: the headset has no room scan";
        public const string OnlyFloorNoSurface = "Only the floor: the room scan has no table";
        public const string OnlyFloorTitle = "Only the floor";
        public const string NoScanSteps = "For the table too, in the headset: Settings \u2192 Physical space \u2192 Space setup. Scan the room with the table in it.";
        public const string AllowSpatialData = "Allow spatial data for the trainer: on the computer, in the Meta Quest Link app, Settings \u2192 Developer \u2192 Spatial data over Meta Quest Link. Then come back.";
        public const string NoScanLine = "No room scan. " + NoScanSteps;
        public const string NoSurfacesLine = "The room scan has no table. In the headset: Settings \u2192 Physical space \u2192 Space setup, and add the table.";
        public const string RoomScanDot = "Room scan", NoRoomScanDot = "No room scan";
        public const string RoomScanDotLine = "For tables in the real room: Settings \u2192 Physical space \u2192 Space setup, in the headset.";
        public const string RoomScanNotAnsweringLine = "The headset hasn't sent its room scan yet: check that it's awake. Asking again.";
        public const string GoneBack = " isn't where it was: back on the floor.";

        // "Let go to put it on the table"
        public static string LetGoLine(Surface s) => "Let go to put it on the " + (s == null ? "floor" : s.Name.ToLowerInvariant());
        // "On the table \u00B7 74 cm"
        public static string OnLine(Surface s) => s == null ? "" : $"On the {s.Name.ToLowerInvariant()} \u00B7 {Mathf.RoundToInt(s.Above * 100f)} cm";
        public static string GoneLine(string label) => "The " + (string.IsNullOrEmpty(label) ? "surface" : label) + GoneBack;

        // While a platform is carried
        public static Surface Target { get; set; }
        public static bool Landing { get; set; }
        public static Vector3 LandingAt { get; set; }
        public static float LandingRadius { get; set; }
        public static Vector3 CarriedAt { get; set; }
        // Where the carried platform's words and buttons stand, while they show
        public static bool ControlsKnown { get; set; }
        public static Vector3 ControlsAt { get; set; }
        // The room's floor height in the world, set with the surfaces
        public static float FloorY { get; set; }
        // Hands and controllers leave the platforms alone
        public static bool Frozen { get; set; }
        public static bool Refused { get; set; }
        public static bool NotAnswering { get; set; }
        public static int Tries { get; set; }
        // Surfaces to offer
        public static bool Offered => all.Count > 0;
        public static string OnlyFloorLine => State == ScanState.NoSurfaces ? OnlyFloorNoSurface : OnlyFloorCarrying;
        // The words after letting go with no surface offered
        public static string NoSurfaceSteps => Refused ? AllowSpatialData : NoScanSteps;

        static List<Surface> all = new List<Surface>();
        public static IReadOnlyList<Surface> All => all;
        public static int Version { get; private set; }
        public static bool Enabled { get; set; }
        public static bool Placing { get; set; }
        public static ScanState State { get; private set; } = ScanState.Unknown;
        public static string Source { get; private set; } = "";     // "room scan" or "planes"

        // The line to show for the scan's state
        public static string Line => State == ScanState.NoScan ? NoScanLine : State == ScanState.NoSurfaces ? NoSurfacesLine : "";

        public static void Set(List<Surface> surfaces, ScanState state, string source)
        {
            all = surfaces ?? new List<Surface>();
            State = state;
            Source = source ?? "";
            Version++;
        }

        public static void SetState(ScanState state)
        {
            if (state == State) return;
            State = state;
            Version++;
        }

        public static void Reset()
        {
            all = new List<Surface>();
            State = ScanState.Unknown;
            Source = "";
            Enabled = false;
            Placing = false;
            Target = null;
            Landing = false;
            ControlsKnown = false;
            Frozen = false;
            Refused = false;
            NotAnswering = false;
            Tries = 0;
            FloorY = 0f;
            Version++;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void NewPlay() => Reset();

        // Where the ray first meets a surface within maxDistance, inside its outline
        public static bool TryHit(Ray ray, float maxDistance, out Vector3 point, out Surface surface)
        {
            point = default;
            surface = null;
            float best = maxDistance;
            foreach (var s in all)
            {
                if (s == null || s.Outline == null || s.Outline.Length < 3) continue;
                if (!OnHeight(ray, s.Height, out float t, out Vector3 p) || t > best) continue;
                if (ray.origin.y < s.Height) continue;
                if (!Inside(s.Outline, p.x, p.z)) continue;
                best = t;
                point = p;
                surface = s;
            }
            return surface != null;
        }

        // Where the ray meets the horizontal plane at height
        public static bool OnHeight(Ray ray, float height, out float t, out Vector3 point)
        {
            t = 0f;
            point = default;
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return false;
            t = (height - ray.origin.y) / ray.direction.y;
            if (t <= 0f) return false;
            point = ray.origin + ray.direction * t;
            return true;
        }

        // Whether the point x, z lies inside the outline
        public static bool Inside(Vector3[] outline, float x, float z)
        {
            bool inside = false;
            for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++)
            {
                Vector3 a = outline[i], b = outline[j];
                if ((a.z > z) != (b.z > z) && x < (b.x - a.x) * (z - a.z) / (b.z - a.z) + a.x) inside = !inside;
            }
            return inside;
        }

        // The surface under a world point within tolerance of a height above the floor, or null
        public static Surface Under(Vector3 point, float above, float tolerance = 0.05f)
        {
            foreach (var s in all)
                if (s != null && Mathf.Abs(s.Above - above) <= tolerance && Inside(s.Outline, point.x, point.z)) return s;
            return null;
        }

        // Where a disc of this radius lands on the surface for a point on it
        public static Vector3 KeepInside(Surface s, Vector3 point, float radius)
        {
            if (s == null || s.Outline == null || s.Outline.Length < 4) return point;
            Vector3 o = s.Outline[0], ex = s.Outline[1] - o, ez = s.Outline[s.Outline.Length - 1] - o;
            ex.y = ez.y = 0f;
            float w = ex.magnitude, d = ez.magnitude;
            if (w < 1e-4f || d < 1e-4f) return point;
            Vector3 ux = ex / w, uz = ez / d;
            Vector3 rel = point - o;
            rel.y = 0f;
            float u = Vector3.Dot(rel, ux), v = Vector3.Dot(rel, uz);
            u = w <= 2f * radius ? w / 2f : Mathf.Clamp(u, radius, w - radius);
            v = d <= 2f * radius ? d / 2f : Mathf.Clamp(v, radius, d - radius);
            var at = o + ux * u + uz * v;
            at.y = s.Height;
            return at;
        }

        // A surface from its four corners and its label
        public static Surface FromCorners(Vector3[] corners, string label, float floorY)
        {
            if (corners == null || corners.Length < 3) return null;
            Vector3 n = Vector3.Cross(corners[1] - corners[0], corners[corners.Length - 1] - corners[0]);
            if (n.sqrMagnitude < 1e-8f || Vector3.Angle(n.y >= 0f ? n : -n, Vector3.up) > MaxTiltDeg) return null;
            float w = Vector3.Distance(corners[0], corners[1]);
            float d = Vector3.Distance(corners[0], corners[corners.Length - 1]);
            if (Mathf.Min(w, d) < MinSideM) return null;
            Vector3 c = Vector3.zero;
            foreach (var p in corners) c += p;
            c /= corners.Length;
            float above = c.y - floorY;
            if (above < LowestM || above > HighestM) return null;
            var flat = new Vector3[corners.Length];
            for (int i = 0; i < corners.Length; i++) flat[i] = new Vector3(corners[i].x, c.y, corners[i].z);
            return new Surface { Label = LabelFor(label, above, w, d), Outline = flat, Centre = c, Height = c.y, Size = new Vector2(w, d), Above = above };
        }
    }
}
