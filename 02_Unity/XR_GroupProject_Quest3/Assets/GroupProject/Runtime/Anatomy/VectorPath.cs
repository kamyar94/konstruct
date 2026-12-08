using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace XRE.GroupProject.Anatomy
{
    // Builds outlines from SVG path data, ellipses, arcs and rounded rectangles
    public static class VectorPath
    {
        public sealed class SubPath
        {
            public readonly List<Vector2> Points = new List<Vector2>();
            public bool Closed;
        }

        public const float MaxPiece = 2.5f;

        public static List<SubPath> Parse(string d)
        {
            var result = new List<SubPath>();
            if (string.IsNullOrWhiteSpace(d)) return result;
            int i = 0;
            char cmd = 'M';
            Vector2 p = Vector2.zero, start = Vector2.zero, lastControl = Vector2.zero;
            bool hasLastControl = false;
            SubPath cur = null;

            void Begin(Vector2 at)
            {
                if (cur != null && cur.Points.Count > 1) result.Add(cur);
                cur = new SubPath();
                cur.Points.Add(at);
            }

            void Add(Vector2 at)
            {
                if (cur == null) Begin(p);
                if ((cur.Points[cur.Points.Count - 1] - at).sqrMagnitude > 1e-8f) cur.Points.Add(at);
            }

            while (true)
            {
                SkipSeparators(d, ref i);
                if (i >= d.Length) break;
                char c = d[i];
                if (char.IsLetter(c))
                {
                    cmd = c;
                    i++;
                    if (cmd == 'Z' || cmd == 'z')
                    {
                        if (cur != null)
                        {
                            cur.Closed = true;
                            if (cur.Points.Count > 1 && (cur.Points[cur.Points.Count - 1] - cur.Points[0]).sqrMagnitude < 1e-8f)
                                cur.Points.RemoveAt(cur.Points.Count - 1);
                            if (cur.Points.Count > 1) result.Add(cur);
                            cur = null;
                        }
                        p = start;
                        hasLastControl = false;
                        continue;
                    }
                }
                else if (cmd == 'Z' || cmd == 'z')
                    throw new FormatException($"Number after a closing Z at {i} in \"{d}\"");

                bool rel = char.IsLower(cmd);
                Vector2 o = rel ? p : Vector2.zero;
                switch (char.ToUpperInvariant(cmd))
                {
                    case 'M':
                    {
                        p = o + new Vector2(Num(d, ref i), Num(d, ref i));
                        start = p;
                        Begin(p);
                        cmd = rel ? 'l' : 'L';   // further pairs are lines
                        hasLastControl = false;
                        break;
                    }
                    case 'L':
                        p = o + new Vector2(Num(d, ref i), Num(d, ref i));
                        Add(p);
                        hasLastControl = false;
                        break;
                    case 'H':
                        p = new Vector2((rel ? p.x : 0f) + Num(d, ref i), p.y);
                        Add(p);
                        hasLastControl = false;
                        break;
                    case 'V':
                        p = new Vector2(p.x, (rel ? p.y : 0f) + Num(d, ref i));
                        Add(p);
                        hasLastControl = false;
                        break;
                    case 'C':
                    case 'S':
                    {
                        Vector2 c1;
                        if (char.ToUpperInvariant(cmd) == 'C') c1 = o + new Vector2(Num(d, ref i), Num(d, ref i));
                        else c1 = hasLastControl ? 2f * p - lastControl : p;
                        Vector2 c2 = o + new Vector2(Num(d, ref i), Num(d, ref i));
                        Vector2 e = o + new Vector2(Num(d, ref i), Num(d, ref i));
                        if (cur == null) Begin(p);
                        Cubic(cur.Points, p, c1, c2, e);
                        p = e;
                        lastControl = c2;
                        hasLastControl = true;
                        break;
                    }
                    case 'Q':
                    {
                        Vector2 q = o + new Vector2(Num(d, ref i), Num(d, ref i));
                        Vector2 e = o + new Vector2(Num(d, ref i), Num(d, ref i));
                        if (cur == null) Begin(p);
                        Cubic(cur.Points, p, p + 2f / 3f * (q - p), e + 2f / 3f * (q - e), e);
                        p = e;
                        hasLastControl = false;
                        break;
                    }
                    default:
                        throw new FormatException($"Unknown path command '{cmd}' in \"{d}\"");
                }
            }
            if (cur != null && cur.Points.Count > 1) result.Add(cur);
            return result;
        }

        public static void Cubic(List<Vector2> into, Vector2 a, Vector2 c1, Vector2 c2, Vector2 b)
        {
            float length = Vector2.Distance(a, c1) + Vector2.Distance(c1, c2) + Vector2.Distance(c2, b);
            int n = Mathf.Clamp(Mathf.CeilToInt(length / MaxPiece), 3, 32);
            for (int k = 1; k <= n; k++)
            {
                float t = k / (float)n, u = 1f - t;
                Vector2 q = u * u * u * a + 3f * u * u * t * c1 + 3f * u * t * t * c2 + t * t * t * b;
                if ((into[into.Count - 1] - q).sqrMagnitude > 1e-8f) into.Add(q);
            }
        }

        public static List<Vector2> Ellipse(Vector2 centre, Vector2 radii, int segments = 0) =>
            Ellipse(new List<Vector2>(), centre, radii, segments);

        // Ellipse points written into a list the caller keeps, so redrawing allocates nothing
        public static List<Vector2> Ellipse(List<Vector2> into, Vector2 centre, Vector2 radii, int segments = 0)
        {
            if (segments <= 0) segments = Mathf.Clamp(Mathf.CeilToInt(Mathf.PI * (radii.x + radii.y) / MaxPiece), 12, 48);
            into.Clear();
            for (int k = 0; k < segments; k++)
            {
                float a = k * Mathf.PI * 2f / segments;
                into.Add(centre + new Vector2(Mathf.Cos(a) * radii.x, Mathf.Sin(a) * radii.y));
            }
            return into;
        }

        // Points on a circle from one angle to another, in degrees measured from +x toward +y
        public static List<Vector2> Arc(Vector2 centre, float radius, float fromDeg, float toDeg, int segments = 0) =>
            Arc(new List<Vector2>(), centre, radius, fromDeg, toDeg, segments);

        public static List<Vector2> Arc(List<Vector2> into, Vector2 centre, float radius, float fromDeg, float toDeg, int segments = 0)
        {
            if (segments <= 0) segments = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(toDeg - fromDeg) * Mathf.Deg2Rad * radius / MaxPiece), 2, 64);
            into.Clear();
            for (int k = 0; k <= segments; k++)
            {
                float a = Mathf.Lerp(fromDeg, toDeg, k / (float)segments) * Mathf.Deg2Rad;
                into.Add(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
            }
            return into;
        }

        public static List<Vector2> RoundedRect(float x, float y, float w, float h, float radius, int cornerSegments = 8)
        {
            radius = Mathf.Clamp(radius, 0f, Mathf.Min(w, h) / 2f);
            var pts = new List<Vector2>();
            if (radius <= 0.01f)
            {
                pts.Add(new Vector2(x, y));
                pts.Add(new Vector2(x + w, y));
                pts.Add(new Vector2(x + w, y + h));
                pts.Add(new Vector2(x, y + h));
                return pts;
            }
            var corners = new[]
            {
                (new Vector2(x + w - radius, y + radius), -90f), (new Vector2(x + w - radius, y + h - radius), 0f),
                (new Vector2(x + radius, y + h - radius), 90f), (new Vector2(x + radius, y + radius), 180f),
            };
            foreach (var (c, a0) in corners)
                for (int k = 0; k <= cornerSegments; k++)
                {
                    float a = (a0 + 90f * k / cornerSegments) * Mathf.Deg2Rad;
                    var q = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                    if (pts.Count == 0 || (pts[pts.Count - 1] - q).sqrMagnitude > 1e-6f) pts.Add(q);
                }
            if ((pts[pts.Count - 1] - pts[0]).sqrMagnitude < 1e-6f) pts.RemoveAt(pts.Count - 1);
            return pts;
        }

        // Positive for a counter-clockwise outline when y points up
        public static float SignedArea(IReadOnlyList<Vector2> p)
        {
            double a = 0;
            for (int i = 0, n = p.Count; i < n; i++)
            {
                Vector2 u = p[i], v = p[(i + 1) % n];
                a += (double)u.x * v.y - (double)v.x * u.y;
            }
            return (float)(a * 0.5);
        }

        static void SkipSeparators(string d, ref int i)
        {
            while (i < d.Length && (char.IsWhiteSpace(d[i]) || d[i] == ',')) i++;
        }

        static float Num(string d, ref int i)
        {
            SkipSeparators(d, ref i);
            int s = i;
            if (i < d.Length && (d[i] == '-' || d[i] == '+')) i++;
            bool dot = false;
            while (i < d.Length && (char.IsDigit(d[i]) || (d[i] == '.' && !dot)))
            {
                if (d[i] == '.') dot = true;
                i++;
            }
            if (i < d.Length && (d[i] == 'e' || d[i] == 'E'))
            {
                int save = i;
                i++;
                if (i < d.Length && (d[i] == '-' || d[i] == '+')) i++;
                if (i < d.Length && char.IsDigit(d[i])) { while (i < d.Length && char.IsDigit(d[i])) i++; }
                else i = save;
            }
            if (i == s) throw new FormatException($"Number expected at {s} in \"{d}\"");
            return float.Parse(d.Substring(s, i - s), NumberStyles.Float, CultureInfo.InvariantCulture);
        }
    }
}
