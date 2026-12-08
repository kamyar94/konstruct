using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject.Anatomy
{
    // Flat 2D drawing as triangles, with soft edges
    public sealed class VectorMesh
    {
        public readonly List<Vector2> Points = new List<Vector2>();
        public readonly List<float> Cover = new List<float>();
        public readonly List<int> Tags = new List<int>();
        public readonly List<int> Triangles = new List<int>();

        // Tag of the geometry added next
        public int Tag;
        // Width of the soft band at an edge, in the drawing's units
        public float Feather = 1f;

        public int VertexCount => Points.Count;

        readonly List<Vector2> clean = new List<Vector2>();
        readonly List<Vector2> normals = new List<Vector2>();
        readonly List<Vector2> edges = new List<Vector2>();
        readonly List<int> scratchTris = new List<int>();
        [System.ThreadStatic] static List<int> earIndex;

        public void Clear()
        {
            Points.Clear();
            Cover.Clear();
            Tags.Clear();
            Triangles.Clear();
        }

        int V(Vector2 p, float cover)
        {
            Points.Add(p);
            Cover.Add(cover);
            Tags.Add(Tag);
            return Points.Count - 1;
        }

        void T(int a, int b, int c)
        {
            Triangles.Add(a);
            Triangles.Add(b);
            Triangles.Add(c);
        }

        // A filled outline
        public bool Fill(IReadOnlyList<Vector2> outline, bool soft = true)
        {
            var pts = Clean(outline, true, clean);
            if (pts.Count < 3) return false;
            if (VectorPath.SignedArea(pts) < 0f) pts.Reverse();
            var tris = scratchTris;
            tris.Clear();
            if (!Triangulate(pts, tris)) return false;
            int n = pts.Count;
            if (!soft || Feather <= 0f)
            {
                int b0 = Points.Count;
                foreach (var p in pts) V(p, 1f);
                for (int k = 0; k < tris.Count; k += 3) T(b0 + tris[k], b0 + tris[k + 1], b0 + tris[k + 2]);
                return true;
            }
            var normals = Normals(pts, true, this.normals, edges);
            float h = Feather * 0.5f;
            int inner = Points.Count;
            for (int i = 0; i < n; i++) V(pts[i] - normals[i] * h, 1f);
            int outer = Points.Count;
            for (int i = 0; i < n; i++) V(pts[i] + normals[i] * h, 0f);
            for (int k = 0; k < tris.Count; k += 3) T(inner + tris[k], inner + tris[k + 1], inner + tris[k + 2]);
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                T(inner + i, outer + i, outer + j);
                T(inner + i, outer + j, inner + j);
            }
            return true;
        }

        // A line of the given width along the points
        public void Stroke(IReadOnlyList<Vector2> line, bool closed, float width, bool roundEnds = true)
        {
            var pts = Clean(line, closed, clean);
            if (pts.Count < 2) return;
            if (closed && pts.Count < 3) closed = false;
            int n = pts.Count;
            var normals = Normals(pts, closed, this.normals, edges);
            float h = Feather * 0.5f;
            float core = Mathf.Max(0f, width * 0.5f - h);
            float edge = width * 0.5f + h;
            float peak = Mathf.Clamp01(width / Mathf.Max(Feather, 1e-4f));
            int b0 = Points.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 p = pts[i], m = normals[i];
                V(p + m * edge, 0f);
                V(p + m * core, peak);
                V(p - m * core, peak);
                V(p - m * edge, 0f);
            }
            int segs = closed ? n : n - 1;
            for (int i = 0; i < segs; i++)
            {
                int a = b0 + 4 * i, b = b0 + 4 * ((i + 1) % n);
                for (int k = 0; k < 3; k++)
                {
                    T(a + k, b + k, b + k + 1);
                    T(a + k, b + k + 1, a + k + 1);
                }
            }
            if (!closed && roundEnds)
            {
                Cap(pts[0], pts[0] - pts[1], width, peak);
                Cap(pts[n - 1], pts[n - 1] - pts[n - 2], width, peak);
            }
        }

        // Half a disc closing the end of a line, bulging toward dir
        void Cap(Vector2 p, Vector2 dir, float width, float peak)
        {
            dir = dir.sqrMagnitude > 1e-10f ? dir.normalized : Vector2.right;
            Vector2 side = new Vector2(-dir.y, dir.x);
            float h = Feather * 0.5f, core = Mathf.Max(0f, width * 0.5f - h), edge = width * 0.5f + h;
            const int K = 8;
            int c = V(p, peak);
            int first = Points.Count;
            for (int k = 0; k <= K; k++)
            {
                float a = Mathf.PI * k / K;
                Vector2 u = side * Mathf.Cos(a) + dir * Mathf.Sin(a);
                V(p + u * core, peak);
                V(p + u * edge, 0f);
            }
            for (int k = 0; k < K; k++)
            {
                int i0 = first + 2 * k, i1 = first + 2 * (k + 1);
                T(c, i0, i1);
                T(i0, i0 + 1, i1 + 1);
                T(i0, i1 + 1, i1);
            }
        }

        // A soft glow
        public void Glow(Vector2 centre, Vector2 radii)
        {
            const int K = 28, Rings = 4;
            int c = V(centre, 1f);
            int first = Points.Count;
            for (int r = 1; r <= Rings; r++)
            {
                float t = r / (float)Rings, cover = (1f - t) * (1f - t);
                for (int k = 0; k < K; k++)
                {
                    float a = k * Mathf.PI * 2f / K;
                    V(centre + new Vector2(Mathf.Cos(a) * radii.x, Mathf.Sin(a) * radii.y) * t, cover);
                }
            }
            for (int k = 0; k < K; k++) T(c, first + k, first + (k + 1) % K);
            for (int r = 1; r < Rings; r++)
            {
                int a0 = first + (r - 1) * K, b0 = first + r * K;
                for (int k = 0; k < K; k++)
                {
                    int k1 = (k + 1) % K;
                    T(a0 + k, b0 + k, b0 + k1);
                    T(a0 + k, b0 + k1, a0 + k1);
                }
            }
        }

        // Without repeated points, the closing point and straight-through points
        static List<Vector2> Clean(IReadOnlyList<Vector2> src, bool closed, List<Vector2> pts)
        {
            pts.Clear();
            foreach (var p in src)
                if (pts.Count == 0 || (pts[pts.Count - 1] - p).sqrMagnitude > 1e-6f) pts.Add(p);
            if (closed && pts.Count > 1 && (pts[0] - pts[pts.Count - 1]).sqrMagnitude <= 1e-6f) pts.RemoveAt(pts.Count - 1);
            if (closed)
            {
                for (int i = 0; pts.Count > 3 && i < pts.Count;)
                {
                    Vector2 a = pts[(i + pts.Count - 1) % pts.Count], b = pts[i], c = pts[(i + 1) % pts.Count];
                    if (Mathf.Abs(Cross(b - a, c - b)) < 1e-7f && Vector2.Dot(b - a, c - b) > 0f) pts.RemoveAt(i);
                    else i++;
                }
            }
            return pts;
        }

        // Unit-free offsets that move each point outward by one unit along the edges' normals
        static List<Vector2> Normals(List<Vector2> pts, bool closed, List<Vector2> result, List<Vector2> edge)
        {
            int n = pts.Count;
            edge.Clear();
            for (int i = 0; i < n; i++)
            {
                Vector2 d = pts[(i + 1) % n] - pts[i];
                edge.Add(d.sqrMagnitude > 1e-12f ? new Vector2(d.y, -d.x).normalized : Vector2.zero);
            }
            if (!closed) edge[n - 1] = edge[n - 2];
            result.Clear();
            for (int i = 0; i < n; i++)
            {
                Vector2 a = closed ? edge[(i + n - 1) % n] : edge[Mathf.Max(0, i - 1)], b = edge[i];
                Vector2 m = a + b;
                if (m.sqrMagnitude < 1e-8f) m = b;
                m.Normalize();
                float cos = Vector2.Dot(m, b);
                result.Add(m / Mathf.Max(cos, 0.5f));
            }
            return result;
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        // Ear clipping of a simple counter-clockwise outline into triangles
        public static bool Triangulate(IReadOnlyList<Vector2> pts, List<int> tris)
        {
            int n = pts.Count;
            if (n < 3) return false;
            var idx = earIndex ??= new List<int>(64);
            idx.Clear();
            for (int i = 0; i < n; i++) idx.Add(i);
            int guard = 0, limit = 4 * n * n + 16;
            while (idx.Count > 3 && guard++ < limit)
            {
                bool clipped = false;
                int m = idx.Count;
                for (int k = 0; k < m; k++)
                {
                    int a = idx[(k + m - 1) % m], b = idx[k], c = idx[(k + 1) % m];
                    Vector2 pa = pts[a], pb = pts[b], pc = pts[c];
                    if (Cross(pb - pa, pc - pb) <= 1e-9f) continue;   // reflex or flat corner
                    bool blocked = false;
                    for (int q = 0; q < m && !blocked; q++)
                    {
                        int r = idx[q];
                        if (r == a || r == b || r == c) continue;
                        Vector2 pr = pts[r];
                        if ((pr - pa).sqrMagnitude < 1e-10f || (pr - pb).sqrMagnitude < 1e-10f || (pr - pc).sqrMagnitude < 1e-10f) continue;
                        blocked = Inside(pr, pa, pb, pc);
                    }
                    if (blocked) continue;
                    tris.Add(a);
                    tris.Add(b);
                    tris.Add(c);
                    idx.RemoveAt(k);
                    clipped = true;
                    break;
                }
                if (clipped) continue;
                int flat = -1, best = -1;
                float bestCross = float.NegativeInfinity;
                for (int k = 0; k < m; k++)
                {
                    Vector2 pa = pts[idx[(k + m - 1) % m]], pb = pts[idx[k]], pc = pts[idx[(k + 1) % m]];
                    float cr = Cross(pb - pa, pc - pb);
                    if (Mathf.Abs(cr) <= 1e-9f) { flat = k; break; }
                    if (cr > bestCross) { bestCross = cr; best = k; }
                }
                if (flat >= 0) { idx.RemoveAt(flat); continue; }
                if (best < 0) return false;
                tris.Add(idx[(best + m - 1) % m]);
                tris.Add(idx[best]);
                tris.Add(idx[(best + 1) % m]);
                idx.RemoveAt(best);
            }
            if (idx.Count == 3)
            {
                tris.Add(idx[0]);
                tris.Add(idx[1]);
                tris.Add(idx[2]);
            }
            return true;
        }

        static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c) =>
            Cross(b - a, p - a) >= 0f && Cross(c - b, p - b) >= 0f && Cross(a - c, p - c) >= 0f;

        // Sum of the areas of the triangles, for checks
        public static float TriangleArea(IReadOnlyList<Vector2> pts, List<int> tris)
        {
            float a = 0f;
            for (int k = 0; k < tris.Count; k += 3)
                a += Mathf.Abs(Cross(pts[tris[k + 1]] - pts[tris[k]], pts[tris[k + 2]] - pts[tris[k]])) * 0.5f;
            return a;
        }
    }
}
