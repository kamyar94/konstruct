using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace XRE.GroupProject
{
    // The part of a figure's platform that a pointer is on
    public enum PlatformPart { None, Disc, Rim, GuideTab, SizeHandle }

    // Where a platform stands on the floor, which way it faces and how large it is
    [System.Serializable]
    public struct PlatformPose
    {
        public Vector2 Position;
        public float Yaw;
        public float Scale;

        public PlatformPose(Vector2 position, float yaw, float scale = 1f)
        {
            Position = position;
            Yaw = yaw;
            Scale = scale;
        }

        public PlatformPose(float x, float z, float yaw, float scale = 1f) : this(new Vector2(x, z), yaw, scale) { }

        // The size against life size
        public float Size => Scale > 0f ? Scale : 1f;

        public PlatformPose WithSize(float size) => new PlatformPose(Position, Yaw, size);

        public Vector3 Point(float height = 0f) => new Vector3(Position.x, height, Position.y);
        public Quaternion Rotation => Quaternion.Euler(0f, Yaw, 0f);

        public override string ToString() => $"({Position.x:0.000}, {Position.y:0.000}) {Yaw:0.0}° x{Size:0.00}";
    }

    // The geometry of the figure platforms, kept apart from Unity objects so it can be tested on its own
    public static class PlatformMath
    {
        // Sizes in metres
        public const float DiscRadius = 0.42f, RimRadius = 0.50f, Height = 0.010f, RimHeight = 0.012f;
        // The guide's tab
        public const float TabLength = 0.17f, TabWidth = 0.22f;
        public const float RimSlack = 0.04f;
        public const float SnapMetres = 0.05f, SnapDegrees = 4f;
        public const float DockMetres = 0.30f;
        public const float MaxRayMetres = 12f;
        public const float DoublePressSeconds = 0.45f;
        public const float AwayMetres = 0.01f, AwayDegrees = 1f, AwaySize = 0.01f;

        // Sizes against life size
        public const float MinSize = 0.2f, MaxSize = 2.4f, SizeSnap = 0.05f, HandleMetres = 0.5f;
        public static readonly float[] SizeTicks = { 0.25f, 0.5f, 2f };
        // The presets on the controls
        public const float SmallSize = 0.25f, LifeSize = 1f, LargeSize = 2f;
        public const float PlinthChest = 1.1f, ChestShare = 0.72f, FigureMetres = 1.85f, PlinthFrom = 0.5f, PlinthFull = 0.4f;

        // Where a ray meets the horizontal plane at a height, as x and z, and how far along the ray
        public static bool OnPlane(Ray ray, float height, out Vector2 xz, out float distance)
        {
            xz = default;
            distance = 0f;
            float dy = ray.direction.y;
            if (dy > -1e-4f) return false;
            distance = (height - ray.origin.y) / dy;
            if (distance <= 0f || distance > MaxRayMetres) return false;
            Vector3 p = ray.origin + ray.direction * distance;
            xz = new Vector2(p.x, p.z);
            return true;
        }

        public static PlatformPart PartAt(Vector2 offset, bool discShown, Vector2 tabDirection)
        {
            float r = offset.magnitude;
            if (discShown)
            {
                if (r <= DiscRadius) return PlatformPart.Disc;
                if (r <= RimRadius + RimSlack) return PlatformPart.Rim;
            }
            if (tabDirection.sqrMagnitude > 0.5f && OnTab(offset, tabDirection)) return PlatformPart.GuideTab;
            return PlatformPart.None;
        }

        // Whether a point lies on the tab
        public static bool OnTab(Vector2 offset, Vector2 tabDirection)
        {
            Vector2 d = tabDirection.normalized;
            float along = Vector2.Dot(offset, d);
            float across = Mathf.Abs(offset.x * d.y - offset.y * d.x);
            return along >= RimRadius - 0.03f && along <= RimRadius + TabLength && across <= TabWidth / 2f;
        }

        // The tab's centre, from the platform's centre
        public static Vector2 TabCentre(Vector2 centre, Vector2 tabDirection) =>
            centre + tabDirection.normalized * (RimRadius + TabLength / 2f - 0.015f);

        // The heading of a direction on the floor in degrees, in Unity's convention
        public static float Heading(Vector2 d) => Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;

        // The unit direction on the floor of a heading
        public static Vector2 Direction(float heading)
        {
            float a = heading * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(a), Mathf.Cos(a));
        }

        // The figures at a step's start
        public static List<PlatformPose> Arc(Vector2 trainee, float facing, IList<float> radii, IList<(Vector2 at, float radius)> kept,
                                             Rect floor, float distance, float spacingDeg, float clear, float nearest = 0.8f)
        {
            var poses = new List<PlatformPose>();
            int n = radii == null ? 0 : radii.Count;
            if (n == 0) return poses;
            var turns = new float[n];
            float total = 0f;
            for (int i = 1; i < n; i++)
            {
                float need = Mathf.Min(1f, (radii[i - 1] + radii[i] + clear) / (2f * Mathf.Max(0.1f, distance)));
                total += Mathf.Max(spacingDeg, 2f * Mathf.Asin(need) * Mathf.Rad2Deg);
                turns[i] = total;
            }
            List<PlatformPose> Try(float shift, float d)
            {
                var list = new List<PlatformPose>();
                for (int i = 0; i < n; i++)
                {
                    float a = Wrap(facing + shift - total / 2f + turns[i] * (distance / Mathf.Max(0.1f, d)));
                    Vector2 at = Clamp(trainee + Direction(a) * d, floor, radii[i]);
                    list.Add(new PlatformPose(at, Heading(at - trainee)));
                }
                return list;
            }
            bool Clear(List<PlatformPose> list)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if ((list[i].Position - trainee).magnitude - radii[i] < nearest) return false;
                    for (int j = i + 1; j < list.Count; j++)
                        if ((list[i].Position - list[j].Position).magnitude < radii[i] + radii[j] + clear) return false;
                    if (kept != null)
                        foreach (var k in kept)
                            if ((list[i].Position - k.at).magnitude < radii[i] + k.radius + clear) return false;
                }
                return true;
            }
            foreach (float d in new[] { distance, distance + 0.4f, distance + 0.8f })
                for (int step = 0; step <= 6; step++)
                    foreach (float sign in step == 0 ? new[] { 1f } : new[] { 1f, -1f })
                    {
                        var list = Try(sign * step * 15f, d);
                        if (Clear(list)) return list;
                    }
            return Try(0f, distance);
        }

        // How far to turn a figure so the body it plays faces the way a body facing the sensor does
        public static float BodyFacingTurn(float bodyHeading, float front, float minDeg)
        {
            if (float.IsNaN(bodyHeading) || float.IsNaN(front)) return 0f;
            float off = Mathf.DeltaAngle(front, bodyHeading);
            return Mathf.Abs(off) < minDeg ? 0f : -off;
        }

        public static Vector2 Moved(Vector2 grabOffset, Vector2 hit) => hit + grabOffset;

        public static float Turned(float startYaw, Vector2 centre, Vector2 startHit, Vector2 hit)
        {
            Vector2 a = startHit - centre, b = hit - centre;
            if (a.sqrMagnitude < 1e-6f || b.sqrMagnitude < 1e-6f) return startYaw;
            return Wrap(startYaw + Mathf.DeltaAngle(Heading(a), Heading(b)));
        }

        // An angle in (-180, 180]
        public static float Wrap(float degrees)
        {
            float a = Mathf.Repeat(degrees + 180f, 360f) - 180f;
            return a <= -180f ? a + 360f : a;
        }

        // Keeps the whole platform inside the room's floor, the rim included
        public static Vector2 Clamp(Vector2 centre, Rect floor, float radius = RimRadius)
        {
            float x0 = floor.xMin + radius, x1 = floor.xMax - radius, z0 = floor.yMin + radius, z1 = floor.yMax - radius;
            return new Vector2(x0 <= x1 ? Mathf.Clamp(centre.x, x0, x1) : floor.center.x, z0 <= z1 ? Mathf.Clamp(centre.y, z0, z1) : floor.center.y);
        }

        public static PlatformPose SnapHome(PlatformPose pose, PlatformPose home)
        {
            if ((pose.Position - home.Position).magnitude <= SnapMetres) pose.Position = home.Position;
            if (Mathf.Abs(Mathf.DeltaAngle(pose.Yaw, home.Yaw)) <= SnapDegrees) pose.Yaw = home.Yaw;
            if (Mathf.Abs(pose.Size / home.Size - 1f) <= SizeSnap) pose.Scale = home.Size;
            return pose;
        }

        public static bool Away(PlatformPose pose, PlatformPose home) =>
            (pose.Position - home.Position).magnitude > AwayMetres || Mathf.Abs(Mathf.DeltaAngle(pose.Yaw, home.Yaw)) > AwayDegrees
            || Mathf.Abs(pose.Size / home.Size - 1f) > AwaySize;

        public static float ClampSize(float size) => Mathf.Clamp(float.IsNaN(size) ? 1f : size, MinSize, MaxSize);

        // Life size within SizeSnap settles on life size exactly
        public static float SnapSize(float size) => Mathf.Abs(size - LifeSize) <= SizeSnap ? LifeSize : size;

        // Two hands pulling apart or together
        public static float Stretched(float startSize, float startSpan, float span) =>
            startSpan > 0.05f && span > 0f ? ClampSize(startSize * span / startSpan) : ClampSize(startSize);

        public static float Handled(float startSize, float rise) => ClampSize(startSize * Mathf.Exp(rise / HandleMetres));

        // Two hands twisting
        public static float Twisted(float startYaw, Vector2 startLine, Vector2 line)
        {
            if (startLine.sqrMagnitude < 1e-4f || line.sqrMagnitude < 1e-4f) return startYaw;
            return Wrap(startYaw + Mathf.DeltaAngle(Heading(startLine), Heading(line)));
        }

        // The plinth under a small figure
        public static float PlinthHeight(float size)
        {
            float lift = Mathf.Max(0f, PlinthChest - ChestShare * FigureMetres * size);
            return lift * Mathf.Clamp01((PlinthFrom - size) / (PlinthFrom - PlinthFull));
        }

        // The tick size crossed going from one size to another, NaN when none
        public static float TickCrossed(float from, float to)
        {
            if (Mathf.Approximately(from, to)) return float.NaN;
            foreach (float t in SizeTicks)
                if ((from < t && to >= t) || (from > t && to <= t)) return t;
            return float.NaN;
        }

        public static bool Docks(Vector2 guideCentre, Vector2 youCentre) => (guideCentre - youCentre).magnitude <= DockMetres;

        // The pose part of the way from one pose to another, eased at both ends
        public static PlatformPose Ease(PlatformPose from, PlatformPose to, float t)
        {
            float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            float size = Mathf.Exp(Mathf.Lerp(Mathf.Log(from.Size), Mathf.Log(to.Size), s));
            return new PlatformPose(Vector2.Lerp(from.Position, to.Position, s), Wrap(Mathf.LerpAngle(from.Yaw, to.Yaw, s)), size);
        }

        // A direction on the floor from a platform's centre
        public static Vector2 FromFront(Vector2 centre, Vector2 viewer, float toTheRight)
        {
            Vector2 toViewer = viewer - centre;
            if (toViewer.sqrMagnitude < 1e-6f) toViewer = Vector2.down;
            return Direction(Heading(toViewer) - toTheRight);
        }

        public const float FigureHalfWidth = 0.35f, OnPlatform = RimRadius + 0.05f;

        // The side for a platform's controls, `reach` from its centre
        public static Vector2 ControlsSide(Vector2 centre, Vector2 viewer, float angle, float reach, IReadOnlyList<Vector2> others)
        {
            Vector2 right = FromFront(centre, viewer, angle);
            if (others == null || others.Count == 0) return right;
            if (Clear(centre + right * reach, viewer, others)) return right;
            Vector2 left = FromFront(centre, viewer, -angle);
            if (Clear(centre + left * reach, viewer, others)) return left;
            Vector2 front = FromFront(centre, viewer, 0f);
            return Clear(centre + front * reach, viewer, others) ? front : right;
        }

        // Whether a spot on the floor is free of the other platforms and in view past their figures
        public static bool Clear(Vector2 spot, Vector2 viewer, IReadOnlyList<Vector2> others)
        {
            Vector2 sight = spot - viewer;
            float length = sight.magnitude;
            Vector2 d = length > 1e-4f ? sight / length : Vector2.zero;
            foreach (var c in others)
            {
                if ((spot - c).magnitude < OnPlatform) return false;
                if (length <= 1e-4f) continue;
                float along = Vector2.Dot(c - viewer, d);
                if (along <= 0f || along >= length) continue;
                float across = Mathf.Abs(d.x * (c.y - viewer.y) - d.y * (c.x - viewer.x));
                if (across < FigureHalfWidth) return false;
            }
            return true;
        }

        // A remembered layout
        public static string Save(PlatformPose pose, bool docked) =>
            string.Format(CultureInfo.InvariantCulture, "{0:0.####} {1:0.####} {2:0.##} {3} {4:0.###}", pose.Position.x, pose.Position.y, pose.Yaw, docked ? 1 : 0, pose.Size);

        // The real surface a platform stands on, after the layout
        public static string SaveSurface(float height, string label) =>
            height > 0.005f ? string.Format(CultureInfo.InvariantCulture, " {0:0.###} {1}", height, string.IsNullOrEmpty(label) ? "surface" : label.Replace(' ', '_')) : "";

        public static bool TryLoadSurface(string text, out float height, out string label)
        {
            height = 0f;
            label = "";
            if (string.IsNullOrWhiteSpace(text)) return false;
            var parts = text.Trim().Split(' ');
            if (parts.Length < 7 || !float.TryParse(parts[5], NumberStyles.Float, CultureInfo.InvariantCulture, out height)
                || float.IsNaN(height) || float.IsInfinity(height) || height <= 0f) { height = 0f; return false; }
            label = parts[6].Replace('_', ' ');
            return true;
        }

        public static bool TryLoad(string text, out PlatformPose pose, out bool docked)
        {
            pose = default;
            docked = false;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var parts = text.Trim().Split(' ');
            if (parts.Length < 3) return false;
            if (!float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x) ||
                !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float z) ||
                !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float yaw)) return false;
            if (float.IsNaN(x) || float.IsNaN(z) || float.IsNaN(yaw) || float.IsInfinity(x) || float.IsInfinity(z)) return false;
            float size = 1f;
            if (parts.Length > 4 && float.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float sz) && !float.IsNaN(sz) && !float.IsInfinity(sz))
                size = ClampSize(sz);
            pose = new PlatformPose(x, z, Wrap(yaw), size);
            docked = parts.Length > 3 && parts[3] == "1";
            return true;
        }
    }
}
