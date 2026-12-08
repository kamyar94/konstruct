using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // Procedural meshes for the training room, in metres
    public static class RoomMeshes
    {
        public static List<Vector2> RoundedRect(float halfA, float halfB, float radius, int segments)
        {
            segments = Mathf.Max(1, segments);
            radius = Mathf.Clamp(radius, 0f, Mathf.Min(halfA, halfB));
            var centres = new[]
            {
                new Vector2(halfA - radius, halfB - radius), new Vector2(-halfA + radius, halfB - radius),
                new Vector2(-halfA + radius, -halfB + radius), new Vector2(halfA - radius, -halfB + radius),
            };
            var pts = new List<Vector2>(4 * (segments + 1));
            for (int c = 0; c < 4; c++)
                for (int i = 0; i <= segments; i++)
                {
                    float a = (c * 90f + 90f * i / segments) * Mathf.Deg2Rad;
                    pts.Add(centres[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
                }
            return pts;
        }

        // A sole outline for a footprint on the floor, counter-clockwise seen from above
        public static List<Vector3> Footprint(float length, float width, bool leftFoot, float inset = 0f, int segments = 48)
        {
            const float n = 2.6f;
            var pts = new List<Vector3>(segments);
            float halfLength = Mathf.Max(0.001f, length / 2f - inset);
            for (int i = 0; i < segments; i++)
            {
                float phi = 2f * Mathf.PI * i / segments;
                float c = Mathf.Cos(phi), s = Mathf.Sin(phi);
                float zr = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 2f / n), xr = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2f / n);
                float z = length / 2f + halfLength * zr;
                bool arch = leftFoot ? c > 0f : c < 0f;
                float half = Mathf.Max(0.001f, width / 2f * SoleWidth(z / length, arch) - inset);
                pts.Add(new Vector3(half * xr, 0f, z));
            }
            return pts;
        }

        // Share of the widest part of the sole along its length
        static float SoleWidth(float t, bool arch)
        {
            float[] at = { 0f, 0.22f, 0.42f, 0.70f, 0.88f, 1f };
            float[] w = { 0.74f, 0.76f, arch ? 0.56f : 0.70f, 1f, 0.95f, 0.85f };
            t = Mathf.Clamp01(t);
            for (int i = 1; i < at.Length; i++)
                if (t <= at[i]) return Mathf.Lerp(w[i - 1], w[i], Mathf.SmoothStep(0f, 1f, (t - at[i - 1]) / (at[i] - at[i - 1])));
            return w[w.Length - 1];
        }

        public static Mesh RoundedRectBand(float halfX, float halfZ, float radius, float[] offsets, float[] alphas, float y, int segments = 6)
        {
            var rings = new List<List<Vector2>>();
            foreach (float d in offsets) rings.Add(RoundedRect(halfX + d, halfZ + d, Mathf.Max(0f, radius + d), segments));
            var mesh = new Mesh { name = "Rounded Band" };
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var uvs = new List<Vector2>();
            int n = rings[0].Count;
            for (int r = 0; r < rings.Count; r++)
                for (int i = 0; i < n; i++)
                {
                    verts.Add(new Vector3(rings[r][i].x, y, rings[r][i].y));
                    colors.Add(new Color(1f, 1f, 1f, alphas != null && r < alphas.Length ? alphas[r] : 1f));
                    uvs.Add(new Vector2(i / (float)n, r / Mathf.Max(1f, rings.Count - 1f)));
                }
            var tris = new List<int>();
            for (int r = 0; r < rings.Count - 1; r++)
                for (int i = 0; i < n; i++)
                    Quad(tris, r * n + i, r * n + (i + 1) % n, (r + 1) * n + i, (r + 1) * n + (i + 1) % n, false);
            return Finish(mesh, verts, tris, colors, uvs, Vector3.up);
        }

        public static Mesh RingBand(IList<Vector3> inner, IList<Vector3> outer, float y)
        {
            int n = inner.Count;
            var verts = new List<Vector3>(2 * n);
            foreach (var p in inner) verts.Add(Lift(p, y));
            foreach (var p in outer) verts.Add(Lift(p, y));
            var tris = new List<int>();
            for (int i = 0; i < n; i++) Quad(tris, i, (i + 1) % n, n + i, n + (i + 1) % n, false);
            return Finish(new Mesh { name = "Ring Band" }, verts, tris, null, null, Vector3.up);
        }

        // Tape along a closed floor polygon, from `inner` to `outer` metres outside its edges
        public static Mesh PolygonBand(IList<Vector3> poly, float inner, float outer, float y)
        {
            int n = poly.Count;
            bool ccw = RealRoom.SignedArea(poly) >= 0f;
            var verts = new List<Vector3>();
            foreach (float d in new[] { inner, outer })
                for (int i = 0; i < n; i++) verts.Add(Offset(poly, i, d, ccw, y));
            var tris = new List<int>();
            for (int i = 0; i < n; i++) Quad(tris, i, (i + 1) % n, n + i, n + (i + 1) % n, !ccw);
            return Finish(new Mesh { name = "Polygon Band" }, verts, tris, null, null, Vector3.up);
        }

        // L-shaped corner brackets of tape on a closed floor polygon
        public static Mesh CornerBrackets(IList<Vector3> poly, float width, float arm, float y)
        {
            int n = poly.Count;
            bool ccw = RealRoom.SignedArea(poly) >= 0f;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < n; i++)
            {
                Vector3 p = Lift(poly[i], y), prev = Lift(poly[(i + n - 1) % n], y), next = Lift(poly[(i + 1) % n], y);
                Vector3 corner = Offset(poly, i, width, ccw, y);
                Vector3 dOut = next - p, dIn = p - prev;
                float aOut = Mathf.Min(arm, dOut.magnitude * 0.45f), aIn = Mathf.Min(arm, dIn.magnitude * 0.45f);
                Vector3 nOut = EdgeNormal(p, next, ccw) * width, nIn = EdgeNormal(prev, p, ccw) * width;
                Vector3 endOut = p + dOut.normalized * aOut, startIn = p - dIn.normalized * aIn;
                int b = verts.Count;
                verts.AddRange(new[] { p, endOut, corner, endOut + nOut });
                Quad(tris, b, b + 1, b + 2, b + 3, !ccw);
                b = verts.Count;
                verts.AddRange(new[] { startIn, p, startIn + nIn, corner });
                Quad(tris, b, b + 1, b + 2, b + 3, !ccw);
            }
            return Finish(new Mesh { name = "Corner Brackets" }, verts, tris, null, null, Vector3.up);
        }

        // A filled flat polygon, fanned from its centre
        public static Mesh FlatFill(IList<Vector3> poly, float y)
        {
            bool ccw = RealRoom.SignedArea(poly) >= 0f;
            var verts = new List<Vector3>();
            Vector3 c = Vector3.zero;
            foreach (var p in poly) c += p;
            c /= poly.Count;
            verts.Add(Lift(c, y));
            foreach (var p in poly) verts.Add(Lift(p, y));
            var tris = new List<int>();
            for (int i = 0; i < poly.Count; i++)
            {
                int a = 1 + i, b = 1 + (i + 1) % poly.Count;
                if (ccw) tris.AddRange(new[] { 0, b, a });
                else tris.AddRange(new[] { 0, a, b });
            }
            return Finish(new Mesh { name = "Flat Fill" }, verts, tris, null, null, Vector3.up);
        }

        // A rounded slab
        public static Mesh RoundedSlab(float width, float height, float depth, float radius, int segments = 6)
        {
            List<Vector2> ring = RoundedRect(width / 2f, height / 2f, radius, segments);
            int n = ring.Count;
            float h = depth / 2f;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            foreach (float z in new[] { -h, h })
            {
                int c = verts.Count;
                verts.Add(new Vector3(0f, 0f, z));
                normals.Add(new Vector3(0f, 0f, Mathf.Sign(z)));
                foreach (var p in ring)
                {
                    verts.Add(new Vector3(p.x, p.y, z));
                    normals.Add(new Vector3(0f, 0f, Mathf.Sign(z)));
                }
                for (int i = 0; i < n; i++)
                {
                    int a = c + 1 + i, b = c + 1 + (i + 1) % n;
                    if (z < 0f) tris.AddRange(new[] { c, b, a });
                    else tris.AddRange(new[] { c, a, b });
                }
            }
            int s = verts.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 prev = ring[(i + n - 1) % n], next = ring[(i + 1) % n];
                Vector2 e0 = (ring[i] - prev).normalized, e1 = (next - ring[i]).normalized;
                Vector2 nrm = (new Vector2(e0.y, -e0.x) + new Vector2(e1.y, -e1.x)).normalized;
                foreach (float z in new[] { -h, h })
                {
                    verts.Add(new Vector3(ring[i].x, ring[i].y, z));
                    normals.Add(new Vector3(nrm.x, nrm.y, 0f));
                }
            }
            for (int i = 0; i < n; i++)
            {
                int fi = s + 2 * i, bi = fi + 1, fj = s + 2 * ((i + 1) % n), bj = fj + 1;
                tris.AddRange(new[] { fi, fj, bj, fi, bj, bi });
            }
            var mesh = new Mesh { name = "Rounded Slab" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        // An upright cylinder of the given radius and height, centred on the origin
        public static Mesh Cylinder(float radius, float height, int segments = 16)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            float h = height / 2f;
            for (int i = 0; i <= segments; i++)
            {
                float a = 2f * Mathf.PI * i / segments;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts.Add(d * radius + Vector3.down * h);
                verts.Add(d * radius + Vector3.up * h);
                normals.Add(d);
                normals.Add(d);
            }
            for (int i = 0; i < segments; i++)
            {
                int a = 2 * i, b = a + 1, c = a + 2, d = a + 3;
                tris.AddRange(new[] { a, b, d, a, d, c });
            }
            foreach (float y in new[] { -h, h })
            {
                int c = verts.Count;
                verts.Add(new Vector3(0f, y, 0f));
                normals.Add(new Vector3(0f, Mathf.Sign(y), 0f));
                for (int i = 0; i <= segments; i++)
                {
                    float a = 2f * Mathf.PI * i / segments;
                    verts.Add(new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius));
                    normals.Add(new Vector3(0f, Mathf.Sign(y), 0f));
                }
                for (int i = 0; i < segments; i++)
                {
                    if (y > 0f) tris.AddRange(new[] { c, c + 2 + i, c + 1 + i });
                    else tris.AddRange(new[] { c, c + 1 + i, c + 2 + i });
                }
            }
            var mesh = new Mesh { name = "Cylinder" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // A capsule lying along x, `length` from tip to tip, centred on the origin
        public static Mesh Capsule(float length, float radius, int segments = 20, int rings = 6)
        {
            radius = Mathf.Max(1e-4f, radius);
            float half = Mathf.Max(0f, length / 2f - radius);
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            int rows = 2 * (rings + 1);
            for (int row = 0; row < rows; row++)
            {
                bool right = row > rings;
                int k = right ? row - rings - 1 : row;
                float phi = (right ? 0.5f * Mathf.PI : 0f) + 0.5f * Mathf.PI * k / rings;
                float along = -Mathf.Cos(phi), round = Mathf.Sin(phi);
                float x = (right ? half : -half) + radius * along;
                for (int j = 0; j <= segments; j++)
                {
                    float a = 2f * Mathf.PI * j / segments;
                    var dir = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
                    var nrm = new Vector3(along, 0f, 0f) + dir * round;
                    verts.Add(new Vector3(x, 0f, 0f) + dir * (radius * round));
                    normals.Add(nrm.normalized);
                }
            }
            int stride = segments + 1;
            for (int row = 0; row < rows - 1; row++)
                for (int j = 0; j < segments; j++)
                {
                    int a = row * stride + j, b = a + 1, c = a + stride, d = c + 1;
                    tris.AddRange(new[] { a, b, c, b, d, c });
                }
            var mesh = new Mesh { name = "Capsule" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // A ribbed metal sheet
        public static Mesh Ribbed(float width, float height, float pitch, float depth)
        {
            int ribs = Mathf.Max(1, Mathf.RoundToInt(height / pitch));
            var profile = new List<Vector2>();
            for (int i = 0; i < ribs; i++)
            {
                float y0 = height * i / ribs, y1 = height * (i + 1) / ribs;
                profile.Add(new Vector2(y0, 0f));
                profile.Add(new Vector2(Mathf.Lerp(y0, y1, 0.2f), -depth));
                profile.Add(new Vector2(Mathf.Lerp(y0, y1, 0.8f), -depth));
            }
            profile.Add(new Vector2(height, 0f));
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < profile.Count - 1; i++)
            {
                Vector2 a = profile[i], b = profile[i + 1];
                Vector2 t = (b - a).normalized;
                var nrm = new Vector3(0f, t.y, -t.x);
                if (nrm.z > 0f) nrm = -nrm;
                int v = verts.Count;
                verts.Add(new Vector3(-width / 2f, a.x, a.y));
                verts.Add(new Vector3(width / 2f, a.x, a.y));
                verts.Add(new Vector3(-width / 2f, b.x, b.y));
                verts.Add(new Vector3(width / 2f, b.x, b.y));
                for (int k = 0; k < 4; k++) normals.Add(nrm);
                tris.AddRange(new[] { v, v + 2, v + 1, v + 1, v + 2, v + 3 });
            }
            var mesh = new Mesh { name = "Ribbed Sheet" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // Places a transform holding a unit-height Cylinder so it runs from a to b
        public static void Span(Transform t, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            t.localPosition = (a + b) / 2f;
            t.localRotation = d.sqrMagnitude < 1e-8f ? Quaternion.identity : Quaternion.FromToRotation(Vector3.up, d.normalized);
            t.localScale = new Vector3(1f, d.magnitude, 1f);
        }

        static Vector3 Lift(Vector3 p, float y) => new Vector3(p.x, y, p.z);

        // Outward normal on the floor of the edge from a to b
        static Vector3 EdgeNormal(Vector3 a, Vector3 b, bool ccw)
        {
            var d = new Vector2(b.x - a.x, b.z - a.z).normalized;
            var nrm = new Vector3(d.y, 0f, -d.x);
            return ccw ? nrm : -nrm;
        }

        static Vector3 Offset(IList<Vector3> poly, int i, float d, bool ccw, float y)
        {
            int n = poly.Count;
            Vector3 p = Lift(poly[i], y);
            Vector3 n0 = EdgeNormal(poly[(i + n - 1) % n], poly[i], ccw), n1 = EdgeNormal(poly[i], poly[(i + 1) % n], ccw);
            Vector3 m = (n0 + n1).normalized;
            if (m.sqrMagnitude < 1e-6f) m = n1;
            float scale = 1f / Mathf.Max(0.25f, Vector3.Dot(m, n1));
            return p + m * d * scale;
        }

        // Two triangles facing up for the quad a, b, c, d along a counter-clockwise outline
        static void Quad(List<int> tris, int a, int b, int c, int d, bool flip)
        {
            if (!flip) tris.AddRange(new[] { a, b, c, b, d, c });
            else tris.AddRange(new[] { a, c, b, b, c, d });
        }

        static Mesh Finish(Mesh mesh, List<Vector3> verts, List<int> tris, List<Color> colors, List<Vector2> uvs, Vector3 normal)
        {
            mesh.SetVertices(verts);
            var normals = new List<Vector3>(verts.Count);
            for (int i = 0; i < verts.Count; i++) normals.Add(normal);
            mesh.SetNormals(normals);
            if (colors != null) mesh.SetColors(colors);
            if (uvs == null)
            {
                uvs = new List<Vector2>(verts.Count);
                foreach (var v in verts) uvs.Add(new Vector2(v.x, v.z));
            }
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
