using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class UiShapes : MaskableGraphic
    {
        enum Kind { Stroke, Disc, Triangle }

        struct Shape
        {
            public Kind Kind;
            public int First, Count;
            public float Width;
            public Color32 Color;
        }

        readonly List<Shape> shapes = new List<Shape>();
        readonly List<Vector2> points = new List<Vector2>();

        public Vector2 Design;
        // Width of the soft edge in canvas units
        public float Feather = 1f;

        public int Count => shapes.Count;

        public void Clear()
        {
            shapes.Clear();
            points.Clear();
        }

        public void Commit() => SetVerticesDirty();

        public void Line(Vector2 a, Vector2 b, float width, Color color, bool roundEnds = true)
        {
            Add(Kind.Stroke, width, color, a, b);
            if (!roundEnds) return;
            Disc(a, width / 2f, color);
            Disc(b, width / 2f, color);
        }

        public void Polyline(IList<Vector2> pts, float width, Color color)
        {
            if (pts.Count < 2) return;
            var s = new Shape { Kind = Kind.Stroke, First = points.Count, Count = pts.Count, Width = width, Color = color };
            points.AddRange(pts);
            shapes.Add(s);
        }

        public void Arc(Vector2 centre, float radius, float fromDeg, float toDeg, float width, Color color)
        {
            if (Mathf.Approximately(fromDeg, toDeg)) return;
            int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(toDeg - fromDeg) / 4f), 2, 90);
            var s = new Shape { Kind = Kind.Stroke, First = points.Count, Count = n + 1, Width = width, Color = color };
            for (int i = 0; i <= n; i++) points.Add(OnCircle(centre, radius, Mathf.Lerp(fromDeg, toDeg, i / (float)n)));
            shapes.Add(s);
        }

        public void Ring(Vector2 centre, float radius, float width, Color color)
        {
            const int n = 48;
            var s = new Shape { Kind = Kind.Stroke, First = points.Count, Count = n + 2, Width = width, Color = color };
            for (int i = 0; i <= n + 1; i++) points.Add(OnCircle(centre, radius, i * 360f / n));
            shapes.Add(s);
        }

        public void Disc(Vector2 centre, float radius, Color color) => Add(Kind.Disc, radius, color, centre);

        public void Triangle(Vector2 a, Vector2 b, Vector2 c, Color color) => Add(Kind.Triangle, 0f, color, a, b, c);

        public static Vector2 OnCircle(Vector2 centre, float radius, float deg)
        {
            float r = deg * Mathf.Deg2Rad;
            return centre + new Vector2(Mathf.Cos(r), Mathf.Sin(r)) * radius;
        }

        // One, two and three points without an array, so a graphic drawn often makes no garbage
        void Add(Kind kind, float width, Color color, Vector2 a)
        {
            shapes.Add(new Shape { Kind = kind, First = points.Count, Count = 1, Width = width, Color = color });
            points.Add(a);
        }

        void Add(Kind kind, float width, Color color, Vector2 a, Vector2 b)
        {
            shapes.Add(new Shape { Kind = kind, First = points.Count, Count = 2, Width = width, Color = color });
            points.Add(a);
            points.Add(b);
        }

        void Add(Kind kind, float width, Color color, Vector2 a, Vector2 b, Vector2 c)
        {
            shapes.Add(new Shape { Kind = kind, First = points.Count, Count = 3, Width = width, Color = color });
            points.Add(a);
            points.Add(b);
            points.Add(c);
        }

        // Maps the design box to a rectangle: scale and corner, y turned upwards
        readonly struct Mapping
        {
            readonly float x0, y0, sx, sy;

            public Mapping(Rect r, float scaleX, float scaleY)
            {
                x0 = r.xMin;
                y0 = r.yMax;
                sx = scaleX;
                sy = scaleY;
            }

            public Vector2 To(Vector2 p) => new Vector2(x0 + p.x * sx, y0 - p.y * sy);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            Vector2 design = Design.x > 0f && Design.y > 0f ? Design : r.size;
            float sx = r.width / design.x, sy = r.height / design.y, scale = Mathf.Min(sx, sy);
            var map = new Mapping(r, sx, sy);
            Color tint = color;
            bool tinted = tint != Color.white;
            for (int n = 0; n < shapes.Count; n++)
            {
                var s = shapes[n];
                if (tinted) s.Color = (Color)s.Color * tint;
                switch (s.Kind)
                {
                    case Kind.Stroke: StrokeMesh(vh, s, map, s.Width * scale); break;
                    case Kind.Disc: DiscMesh(vh, map.To(points[s.First]), s.Width * scale, s.Color); break;
                    case Kind.Triangle:
                        int i = vh.currentVertCount;
                        for (int k = 0; k < 3; k++) vh.AddVert(map.To(points[s.First + k]), s.Color, Vector2.zero);
                        vh.AddTriangle(i, i + 1, i + 2);
                        break;
                }
            }
        }

        // A thick polyline
        void StrokeMesh(VertexHelper vh, Shape s, in Mapping to, float width)
        {
            float half = width / 2f, f = Feather;
            Color32 clear = s.Color;
            clear.a = 0;
            int start = vh.currentVertCount;
            for (int k = 0; k < s.Count; k++)
            {
                Vector2 p = to.To(points[s.First + k]);
                Vector2 prev = to.To(points[s.First + Mathf.Max(0, k - 1)]), next = to.To(points[s.First + Mathf.Min(s.Count - 1, k + 1)]);
                Vector2 d = (next - prev).normalized;
                if (d.sqrMagnitude < 1e-8f) d = Vector2.right;
                Vector2 n = new Vector2(-d.y, d.x);
                vh.AddVert(p + n * (half + f), clear, Vector2.zero);
                vh.AddVert(p + n * half, s.Color, Vector2.zero);
                vh.AddVert(p - n * half, s.Color, Vector2.zero);
                vh.AddVert(p - n * (half + f), clear, Vector2.zero);
            }
            for (int k = 0; k < s.Count - 1; k++)
            {
                int a = start + k * 4, b = a + 4;
                for (int j = 0; j < 3; j++)
                {
                    vh.AddTriangle(a + j, b + j, b + j + 1);
                    vh.AddTriangle(a + j, b + j + 1, a + j + 1);
                }
            }
        }

        void DiscMesh(VertexHelper vh, Vector2 c, float radius, Color32 color)
        {
            int sides = Mathf.Clamp(Mathf.CeilToInt(radius * 1.5f), 12, 64);
            Color32 clear = color;
            clear.a = 0;
            int centre = vh.currentVertCount;
            vh.AddVert(c, color, Vector2.zero);
            for (int k = 0; k < sides; k++)
            {
                float a = k * Mathf.PI * 2f / sides;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                vh.AddVert(c + dir * radius, color, Vector2.zero);
                vh.AddVert(c + dir * (radius + Feather), clear, Vector2.zero);
            }
            for (int k = 0; k < sides; k++)
            {
                int i = centre + 1 + k * 2, j = centre + 1 + ((k + 1) % sides) * 2;
                vh.AddTriangle(centre, i, j);
                vh.AddTriangle(i, i + 1, j + 1);
                vh.AddTriangle(i, j + 1, j);
            }
        }
    }
}
