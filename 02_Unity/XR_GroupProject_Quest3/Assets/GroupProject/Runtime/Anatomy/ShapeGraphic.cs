using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject.Anatomy
{
    // A rounded rectangle with soft edges and an optional border, filling its rectangle
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ShapeGraphic : MaskableGraphic
    {
        [SerializeField] float radius = 16f;
        [SerializeField] float border;
        [SerializeField] Color borderColor = Color.clear;
        [SerializeField] bool pill;

        readonly VectorMesh mesh = new VectorMesh { Feather = 1.2f };

        public float Radius { get => radius; set { radius = value; SetVerticesDirty(); } }
        public float Border { get => border; set { border = value; SetVerticesDirty(); } }
        public Color BorderColor { get => borderColor; set { borderColor = value; SetVerticesDirty(); } }
        public bool Pill { get => pill; set { pill = value; SetVerticesDirty(); } }

        public void Set(Color fill, float cornerRadius, float borderWidth = 0f, Color? borderColour = null)
        {
            color = fill;
            radius = cornerRadius;
            border = borderWidth;
            borderColor = borderColour ?? Color.clear;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            if (r.width <= 0f || r.height <= 0f) return;
            float rad = pill ? Mathf.Min(r.width, r.height) / 2f : radius;
            int segs = Mathf.Clamp(Mathf.CeilToInt(rad / 2.5f), 3, 16);
            mesh.Clear();
            bool hasBorder = border > 0f && borderColor.a > 0f;
            if (hasBorder)
            {
                mesh.Tag = 1;
                mesh.Fill(VectorPath.RoundedRect(r.xMin, r.yMin, r.width, r.height, rad, segs));
                mesh.Tag = 0;
                if (color.a > 0f)
                    mesh.Fill(VectorPath.RoundedRect(r.xMin + border, r.yMin + border, r.width - 2f * border, r.height - 2f * border,
                        Mathf.Max(0f, rad - border), segs));
            }
            else
            {
                mesh.Tag = 0;
                mesh.Fill(VectorPath.RoundedRect(r.xMin, r.yMin, r.width, r.height, rad, segs));
            }
            var v = UIVertex.simpleVert;
            for (int i = 0; i < mesh.VertexCount; i++)
            {
                Color c = mesh.Tags[i] == 1 ? borderColor : color;
                c.a *= mesh.Cover[i];
                v.position = mesh.Points[i];
                v.color = c;
                vh.AddVert(v);
            }
            for (int i = 0; i < mesh.Triangles.Count; i += 3) vh.AddTriangle(mesh.Triangles[i], mesh.Triangles[i + 1], mesh.Triangles[i + 2]);
        }
    }
}
