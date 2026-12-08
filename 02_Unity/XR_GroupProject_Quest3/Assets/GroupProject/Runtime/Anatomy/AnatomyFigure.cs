using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject.Anatomy
{
    // One layer of one anatomy figure as a UI graphic
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class AnatomyFigure : MaskableGraphic
    {
        public enum Layer { Skeleton, Muscles, Focus }

        public const float TrunkSeparationWidth = 2.4f, LimbSeparationWidth = 1.6f;
        // The soft edge of the base shapes
        public const float SoftEdge = 0.9f;
        // The focus outline
        public const float FocusWidth = 2.4f;
        public const float HighlightGain = 1.32f;

        public static float SeparationWidthOf(MuscleGroup g)
        {
            switch (g)
            {
                case MuscleGroup.Biceps: case MuscleGroup.Triceps: case MuscleGroup.Forearms: case MuscleGroup.Quadriceps:
                case MuscleGroup.Hamstrings: case MuscleGroup.Adductors: case MuscleGroup.Calves: case MuscleGroup.Shins:
                    return LimbSeparationWidth;
                default:
                    return TrunkSeparationWidth;
            }
        }

        // A colour made k times lighter with its hue kept
        public static Color Lit(Color c, float k)
        {
            float r = c.r * k, g = c.g * k, b = c.b * k;
            float top = Mathf.Max(1f, Mathf.Max(r, Mathf.Max(g, b)));
            return new Color(r / top, g / top, b / top, c.a);
        }

        [SerializeField] FigureView view;
        [SerializeField] Layer layer;

        VectorMesh mesh;
        float[] shade;
        Color[] slots;

        public FigureView View => view;
        public Layer Kind => layer;
        public int VertexCount => Mesh.VertexCount;
        public VectorMesh Mesh => mesh ??= Build(view, layer, out shade);

        public void Init(FigureView v, Layer l)
        {
            view = v;
            layer = l;
            mesh = null;
            raycastTarget = false;
            SetVerticesDirty();
        }

        // Colours by slot
        public void SetColours(Color[] slotColours)
        {
            slots = slotColours;
            SetVerticesDirty();
        }

        // Where a point of the drawing's box lands in this graphic's rectangle
        public Vector2 BoxToLocal(Vector2 box)
        {
            Rect r = rectTransform.rect;
            float s = Mathf.Min(r.width / AnatomyArt.BoxWidth, r.height / AnatomyArt.BoxHeight);
            return new Vector2(r.center.x + (box.x - AnatomyArt.BoxWidth / 2f) * s, r.center.y - (box.y - AnatomyArt.BoxHeight / 2f) * s);
        }

        public static VectorMesh Build(FigureView view, Layer layer, out float[] shade)
        {
            var mesh = new VectorMesh { Feather = SoftEdge };
            var light = new List<float>();
            if (layer == Layer.Focus)
            {
                foreach (var s in AnatomyArt.Shapes)
                {
                    if (!s.On(view) || s.Layer != ArtLayer.Muscle || !MuscleModel.TryParseArtName(s.Paint, out var g)) continue;
                    for (int side = 0; side < (s.Half ? 2 : 1); side++)
                    {
                        mesh.Tag = AnatomySlots.Outline(g, s.Half ? side : 2);
                        int first = mesh.VertexCount;
                        AnatomyArt.Outline(s, side == 1, mesh, FocusWidth);
                        Light(mesh, light, first, 1f);
                    }
                }
                shade = light.ToArray();
                return mesh;
            }
            bool skeleton = layer == Layer.Skeleton;
            for (int pass = 0; pass < 2; pass++)
                foreach (var s in AnatomyArt.Shapes)
                {
                    if (!s.On(view)) continue;
                    bool isSkeleton = s.Layer == ArtLayer.Bone || s.Layer == ArtLayer.Glow;
                    if (isSkeleton != skeleton) continue;
                    if (skeleton && (s.Layer == ArtLayer.Glow) != (pass == 0)) continue;
                    if (!skeleton && pass == 1) continue;
                    for (int side = 0; side < (s.Half ? 2 : 1); side++)
                    {
                        int slot = AnatomySlots.Resolve(s.Paint, s.Half ? side : 2);
                        if (slot < 0) continue;
                        mesh.Tag = slot;
                        int first = mesh.VertexCount;
                        AnatomyArt.Draw(s, side == 1, mesh);
                        if (s.Layer == ArtLayer.Muscle) Shaded(mesh, light, first);
                        else Light(mesh, light, first, s.Layer == ArtLayer.Highlight ? HighlightGain : 1f);
                        if (s.Layer == ArtLayer.Muscle && MuscleModel.TryParseArtName(s.Paint, out var group))
                        {
                            mesh.Tag = AnatomySlots.Separation;
                            first = mesh.VertexCount;
                            AnatomyArt.Outline(s, side == 1, mesh, SeparationWidthOf(group));
                            Light(mesh, light, first, 1f);
                        }
                    }
                }
            shade = light.ToArray();
            return mesh;
        }

        static void Light(VectorMesh mesh, List<float> light, int first, float k)
        {
            for (int i = first; i < mesh.VertexCount; i++) light.Add(k);
        }

        static void Shaded(VectorMesh mesh, List<float> light, int first)
        {
            float top = float.MaxValue, bottom = float.MinValue;
            for (int i = first; i < mesh.VertexCount; i++)
            {
                top = Mathf.Min(top, mesh.Points[i].y);
                bottom = Mathf.Max(bottom, mesh.Points[i].y);
            }
            float span = Mathf.Max(1e-3f, bottom - top);
            for (int i = first; i < mesh.VertexCount; i++) light.Add(1.06f - 0.16f * (mesh.Points[i].y - top) / span);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var m = Mesh;
            Rect r = rectTransform.rect;
            float s = Mathf.Min(r.width / AnatomyArt.BoxWidth, r.height / AnatomyArt.BoxHeight);
            if (s <= 0f) return;
            Vector2 o = new Vector2(r.center.x - AnatomyArt.BoxWidth / 2f * s, r.center.y + AnatomyArt.BoxHeight / 2f * s);
            Color tint = color;
            var v = UIVertex.simpleVert;
            for (int i = 0; i < m.VertexCount; i++)
            {
                Vector2 p = m.Points[i];
                Color c = slots != null && m.Tags[i] >= 0 && m.Tags[i] < slots.Length ? slots[m.Tags[i]] : Color.white;
                Color l = Lit(c, shade[i]);
                c = new Color(l.r * tint.r, l.g * tint.g, l.b * tint.b, c.a * tint.a * m.Cover[i]);
                v.position = new Vector3(o.x + p.x * s, o.y - p.y * s, 0f);
                v.color = c;
                vh.AddVert(v);
            }
            var t = m.Triangles;
            for (int i = 0; i < t.Count; i += 3) vh.AddTriangle(t[i], t[i + 1], t[i + 2]);
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            SetVerticesDirty();
        }
    }
}
