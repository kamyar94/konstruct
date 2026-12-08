using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // The meshes of a figure platform, made in code and shared by every platform
    public static class PlatformMeshes
    {
        const int Segments = 96;
        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

        static Mesh Cached(string key, System.Func<Mesh> make)
        {
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = make();
            m.name = "Platform " + key;
            m.hideFlags = HideFlags.DontSave;
            cache[key] = m;
            return m;
        }

        // A low solid disc from y0 to y1
        public static Mesh Disc(float radius, float y0, float y1) => Cached($"disc {radius} {y0} {y1}", () =>
        {
            var b = new Builder();
            int c = b.Vertex(new Vector3(0f, y1, 0f), Vector3.up);
            for (int i = 0; i < Segments; i++)
            {
                Vector3 p = Rim(radius, i), q = Rim(radius, i + 1);
                int a = b.Vertex(new Vector3(p.x, y1, p.z), Vector3.up), d = b.Vertex(new Vector3(q.x, y1, q.z), Vector3.up);
                b.Triangle(c, d, a);
                Side(b, p, q, y0, y1, true);
            }
            return b.Mesh();
        });

        // A solid ring from y0 to y1
        public static Mesh Ring(float inner, float outer, float y0, float y1) => Cached($"ring {inner} {outer} {y0} {y1}", () =>
        {
            var b = new Builder();
            for (int i = 0; i < Segments; i++)
            {
                Vector3 pi = Rim(inner, i), qi = Rim(inner, i + 1), po = Rim(outer, i), qo = Rim(outer, i + 1);
                b.Quad(new Vector3(pi.x, y1, pi.z), new Vector3(qi.x, y1, qi.z), new Vector3(qo.x, y1, qo.z), new Vector3(po.x, y1, po.z), Vector3.up);
                Side(b, po, qo, y0, y1, true);
                Side(b, pi, qi, y0, y1, false);
            }
            return b.Mesh();
        });

        // A flat ring at one height
        public static Mesh FlatRing(float inner, float outer, float y) => Cached($"flat {inner} {outer} {y}", () =>
        {
            var b = new Builder();
            for (int i = 0; i < Segments; i++)
            {
                Vector3 pi = Rim(inner, i), qi = Rim(inner, i + 1), po = Rim(outer, i), qo = Rim(outer, i + 1);
                b.Quad(new Vector3(pi.x, y, pi.z), new Vector3(qi.x, y, qi.z), new Vector3(qo.x, y, qo.z), new Vector3(po.x, y, po.z), Vector3.up);
            }
            return b.Mesh();
        });

        // Short marks across a ring every `step` degrees, lying at height y
        public static Mesh Ticks(float inner, float outer, float y, float step, float width, float frontInner) =>
            Cached($"ticks {inner} {outer} {y} {step} {width} {frontInner}", () =>
            {
                var b = new Builder();
                int n = Mathf.Max(1, Mathf.RoundToInt(360f / step));
                for (int k = 0; k < n; k++)
                {
                    float heading = 180f + k * step;   // heading 180 is -z, the front
                    float r0 = k == 0 ? frontInner : inner;
                    Bar(b, heading, r0, outer, width, y);
                }
                return b.Mesh();
            });

        // A ring of dashes lying at height y
        public static Mesh DashedRing(float radius, float width, float y, int dashes, float duty) => Cached($"dashed {radius} {width} {y} {dashes} {duty}", () =>
        {
            var b = new Builder();
            float span = 360f / dashes;
            for (int k = 0; k < dashes; k++)
            {
                float a0 = k * span, a1 = a0 + span * duty;
                const int steps = 4;
                for (int s = 0; s < steps; s++)
                {
                    float u0 = Mathf.Lerp(a0, a1, s / (float)steps), u1 = Mathf.Lerp(a0, a1, (s + 1) / (float)steps);
                    Vector3 pi = At(radius - width / 2f, u0), qi = At(radius - width / 2f, u1), po = At(radius + width / 2f, u0), qo = At(radius + width / 2f, u1);
                    pi.y = qi.y = po.y = qo.y = y;
                    b.Quad(pi, qi, qo, po, Vector3.up);
                }
            }
            // The home turn
            Bar(b, 180f, radius - 0.10f, radius - width, width, y);
            return b.Mesh();
        });

        // The guide's tab
        public static Mesh Tab(float start, float length, float width, float y0, float y1) => Cached($"tab {start} {length} {width} {y0} {y1}", () =>
        {
            var b = new Builder();
            var outline = new List<Vector3>();
            float half = width / 2f, end = start + length - half;
            outline.Add(new Vector3(-half, 0f, start));
            outline.Add(new Vector3(-half, 0f, end));
            const int arc = 16;
            for (int i = 1; i < arc; i++)
            {
                float a = Mathf.PI - Mathf.PI * i / arc;
                outline.Add(new Vector3(Mathf.Cos(a) * half, 0f, end + Mathf.Sin(a) * half));
            }
            outline.Add(new Vector3(half, 0f, end));
            outline.Add(new Vector3(half, 0f, start));
            int centre = b.Vertex(new Vector3(0f, y1, start + length * 0.45f), Vector3.up);
            for (int i = 0; i < outline.Count; i++)
            {
                Vector3 p = outline[i], q = outline[(i + 1) % outline.Count];
                int a = b.Vertex(new Vector3(p.x, y1, p.z), Vector3.up), c = b.Vertex(new Vector3(q.x, y1, q.z), Vector3.up);
                b.Triangle(centre, c, a);
                Vector3 n = Vector3.Cross(Vector3.up, q - p).normalized;
                if (n.sqrMagnitude < 0.5f) continue;
                b.Quad(new Vector3(p.x, y0, p.z), new Vector3(q.x, y0, q.z), new Vector3(q.x, y1, q.z), new Vector3(p.x, y1, p.z), -n);
            }
            return b.Mesh();
        });

        // Three short bars across the tab
        public static Mesh Grip(float centreAlong, float length, float gap, float width, float y) => Cached($"grip {centreAlong} {length} {gap} {width} {y}", () =>
        {
            var b = new Builder();
            for (int k = -1; k <= 1; k++)
            {
                float z = centreAlong + k * gap;
                b.Quad(new Vector3(-length / 2f, y, z - width / 2f), new Vector3(-length / 2f, y, z + width / 2f),
                       new Vector3(length / 2f, y, z + width / 2f), new Vector3(length / 2f, y, z - width / 2f), Vector3.up);
            }
            return b.Mesh();
        });

        static Vector3 Rim(float r, int i) => At(r, 360f * i / Segments);

        // A point on the floor at a radius and a heading
        static Vector3 At(float r, float heading)
        {
            float a = heading * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
        }

        static void Side(Builder b, Vector3 p, Vector3 q, float y0, float y1, bool outward)
        {
            Vector3 n = new Vector3(p.x + q.x, 0f, p.z + q.z).normalized * (outward ? 1f : -1f);
            var a = new Vector3(p.x, y0, p.z);
            var c = new Vector3(q.x, y0, q.z);
            var d = new Vector3(q.x, y1, q.z);
            var e = new Vector3(p.x, y1, p.z);
            if (outward) b.Quad(a, e, d, c, n);
            else b.Quad(a, c, d, e, n);
        }

        static void Bar(Builder b, float heading, float r0, float r1, float width, float y)
        {
            Vector3 dir = At(1f, heading), across = new Vector3(dir.z, 0f, -dir.x) * (width / 2f);
            Vector3 p0 = dir * r0, p1 = dir * r1;
            p0.y = p1.y = y;
            b.Quad(p0 - across, p1 - across, p1 + across, p0 + across, Vector3.up);
        }

        sealed class Builder
        {
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector3> n = new List<Vector3>();
            readonly List<int> t = new List<int>();

            public int Vertex(Vector3 p, Vector3 normal)
            {
                v.Add(p);
                n.Add(normal);
                return v.Count - 1;
            }

            // A triangle wound so its front faces the side its normals point to
            public void Triangle(int a, int b, int c)
            {
                Vector3 face = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                if (Vector3.Dot(face, n[a]) < 0f) { t.Add(a); t.Add(c); t.Add(b); }
                else { t.Add(a); t.Add(b); t.Add(c); }
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
            {
                int i = Vertex(a, normal), j = Vertex(b, normal), k = Vertex(c, normal), l = Vertex(d, normal);
                Triangle(i, j, k);
                Triangle(i, k, l);
            }

            public Mesh Mesh()
            {
                var m = new Mesh();
                if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(v);
                m.SetNormals(n);
                m.SetTriangles(t, 0);
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
