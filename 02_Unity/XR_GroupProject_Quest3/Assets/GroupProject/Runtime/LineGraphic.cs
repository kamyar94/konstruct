using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class LineGraphic : MaskableGraphic
    {
        struct Seg { public Vector2 A, B; public float Width; public Color32 Color; }
        struct Dot { public Vector2 P; public float Radius; public Color32 Color; }

        readonly List<Seg> segs = new List<Seg>();
        readonly List<Dot> dots = new List<Dot>();
        const int DotSides = 16;

        // Width of the soft edge in canvas units
        public float Feather = 1f;

        public int Lines => segs.Count;
        public int Dots => dots.Count;

        public void Clear()
        {
            segs.Clear();
            dots.Clear();
        }

        public void Line(Vector2 a, Vector2 b, float width, Color c) => segs.Add(new Seg { A = a, B = b, Width = width, Color = c });

        public void Point(Vector2 p, float radius, Color c) => dots.Add(new Dot { P = p, Radius = radius, Color = c });

        public void Commit() => SetVerticesDirty();

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            var o = new Vector2(r.xMin, r.yMin);
            float f = Mathf.Max(0f, Feather);
            foreach (var s in segs)
            {
                Vector2 d = s.B - s.A;
                if (d.sqrMagnitude < 1e-6f) continue;
                Vector2 n = new Vector2(-d.y, d.x).normalized;
                Vector2 h = n * (s.Width * 0.5f), e = n * (s.Width * 0.5f + f);
                Color32 clear = s.Color;
                clear.a = 0;
                int i = vh.currentVertCount;
                Vector2 a = o + s.A, b = o + s.B;
                vh.AddVert(a + e, clear, Vector2.zero);
                vh.AddVert(a + h, s.Color, Vector2.zero);
                vh.AddVert(a - h, s.Color, Vector2.zero);
                vh.AddVert(a - e, clear, Vector2.zero);
                vh.AddVert(b + e, clear, Vector2.zero);
                vh.AddVert(b + h, s.Color, Vector2.zero);
                vh.AddVert(b - h, s.Color, Vector2.zero);
                vh.AddVert(b - e, clear, Vector2.zero);
                for (int j = 0; j < 3; j++)
                {
                    vh.AddTriangle(i + j, i + 4 + j, i + 5 + j);
                    vh.AddTriangle(i + j, i + 5 + j, i + 1 + j);
                }
            }
            foreach (var d in dots)
            {
                Color32 clear = d.Color;
                clear.a = 0;
                int c = vh.currentVertCount;
                vh.AddVert(o + d.P, d.Color, Vector2.zero);
                for (int k = 0; k < DotSides; k++)
                {
                    float a = k * Mathf.PI * 2f / DotSides;
                    var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    vh.AddVert(o + d.P + dir * d.Radius, d.Color, Vector2.zero);
                    vh.AddVert(o + d.P + dir * (d.Radius + f), clear, Vector2.zero);
                }
                for (int k = 0; k < DotSides; k++)
                {
                    int i = c + 1 + k * 2, j = c + 1 + ((k + 1) % DotSides) * 2;
                    vh.AddTriangle(c, i, j);
                    vh.AddTriangle(i, i + 1, j + 1);
                    vh.AddTriangle(i, j + 1, j);
                }
            }
        }
    }

    // Reports drags over a UI element, for turning the body views by hand
    public sealed class DragArea : MonoBehaviour, IBeginDragHandler, IDragHandler
    {
        public Action<Vector2> Dragged;

        public void OnBeginDrag(PointerEventData e) { }

        public void OnDrag(PointerEventData e) => Dragged?.Invoke(e.delta);
    }

    // Where a body's joints land in a view
    public static class BodyProjection
    {
        public static readonly Color KinectColor = Hex(0x3fcf8e), CamerasColor = Hex(0x4fd6ff), HeadsetColor = Hex(0xc77dff),
            CombinedColor = Hex(0xf5b942), BoneColor = new Color(0.78f, 0.82f, 0.88f), FloorColor = new Color(0.34f, 0.38f, 0.48f, 0.55f);

        public static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        // The colour of a joint by where it came from
        public static Color SourceColor(int source) => source == 1 ? KinectColor : source == 2 ? HeadsetColor : CamerasColor;

        // A level frame
        public readonly struct Frame
        {
            readonly Ground ground;
            readonly Vector3 right, forward, origin;

            public Frame(Vector4 floor, Vector3[] points, Vector3 centre)
            {
                ground = new Ground(floor, points);
                forward = Vec.Norm(Vec.Reject(Vector3.forward, ground.Up));
                right = Vec.Norm(Vec.Reject(Vec.Reject(Vector3.right, ground.Up), forward));
                origin = centre;
            }

            public Vector3 Up => ground.Up;

            public Vector3 Level(Vector3 p)
            {
                Vector3 q = p - origin;
                return new Vector3(Vector3.Dot(q, right), ground.Height(p), Vector3.Dot(q, forward));
            }
        }

        public static Vector2 Orbit(Vector3 level, float yawDeg, float pitchDeg)
        {
            float y = yawDeg * Mathf.Deg2Rad, p = pitchDeg * Mathf.Deg2Rad;
            float cy = Mathf.Cos(y), sy = Mathf.Sin(y);
            var right = new Vector3(-cy, 0f, sy);
            var look = new Vector3(sy, 0f, cy);
            Vector3 up = Vector3.up * Mathf.Cos(p) + look * Mathf.Sin(p);
            return new Vector2(Vector3.Dot(level, right), Vector3.Dot(level, up));
        }

        public static Vector2 OnPicture(float u, float v, Vector2 size) => new Vector2(u * size.x, (1f - v) * size.y);

        // The largest size of the given width-to-height shape inside a box
        public static Vector2 Fit(Vector2 box, float aspect)
        {
            if (aspect <= 0f) return box;
            return box.x / box.y > aspect ? new Vector2(box.y * aspect, box.y) : new Vector2(box.x, box.x / aspect);
        }
    }
}
