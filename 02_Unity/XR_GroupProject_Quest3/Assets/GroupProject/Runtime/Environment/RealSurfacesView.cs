using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The real room's surfaces while a figure's platform is carried in the AR mode
    public sealed class RealSurfacesView : MonoBehaviour
    {
        public const float FadeSeconds = 0.3f, DashedAlpha = 0.8f, FillAlpha = 0.06f, TargetFillAlpha = 0.18f;
        public const float DashedWidth = 0.004f, SolidWidth = 0.006f, StemWidth = 0.006f, Raise = 0.004f;
        public const float LabelHeight = 92f, LabelWords = 56f, LabelPad = 56f, LabelUp = 0.06f;
        // The layer all of it is drawn on
        public const int Layer = 25;

        sealed class Drawn
        {
            public RealSurfaces.Surface Surface;
            public GameObject Root;
            public MeshRenderer Fill;
            public LineRenderer Edge;
        }

        readonly List<Drawn> drawn = new List<Drawn>();
        Transform root;
        LineRenderer ring, stem;
        RectTransform label;
        Image labelPill;
        TMP_Text labelText;
        CanvasGroup labelGroup;
        int builtVersion = -1;
        float alpha;
        static Material plain, dashed, dotted;
        MaterialPropertyBlock block;

        public float Alpha => alpha;
        public bool Showing => alpha > 0.001f;
        public string LabelText => label != null && label.gameObject.activeSelf ? labelText.text : "";
        // The label's letters in distance-independent millimetres from the eye
        public float LabelDmm(Vector3 eye)
        {
            if (label == null || !label.gameObject.activeSelf) return 0f;
            float d = Vector3.Distance(eye, label.position);
            return d > 1e-3f ? LabelWords * label.lossyScale.y / d * 1000f : 0f;
        }
        public bool RingShown => ring != null && ring.gameObject.activeSelf;
        public int SurfacesDrawn => drawn.Count;

        void LateUpdate()
        {
            float target = RealSurfaces.Placing && RealSurfaces.Enabled ? 1f : 0f;
            alpha = target > alpha ? 1f : Mathf.MoveTowards(alpha, 0f, Time.unscaledDeltaTime / FadeSeconds);
            if (alpha <= 0.001f)
            {
                if (root != null && root.gameObject.activeSelf) root.gameObject.SetActive(false);
                return;
            }
            Build();
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            Paint();
        }

        void OnDestroy()
        {
            if (root != null) Destroy(root.gameObject);
        }

        void Build()
        {
            if (root == null)
            {
                root = new GameObject("Real Surfaces View").transform;
                block = new MaterialPropertyBlock();
                ring = Line("Landing Ring", Dashed(), DashedWidth);
                ring.loop = true;
                stem = Line("Landing Stem", Dotted(), StemWidth);
                var lg = new GameObject("Surface Label", typeof(RectTransform));
                lg.transform.SetParent(root, false);
                var canvas = lg.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.sortingOrder = FigurePlatform.PlateSortingOrder;
                labelGroup = lg.AddComponent<CanvasGroup>();
                labelGroup.blocksRaycasts = false;
                labelGroup.interactable = false;
                label = (RectTransform)lg.transform;
                label.pivot = new Vector2(0.5f, 0f);
                label.sizeDelta = new Vector2(600f, LabelHeight);
                labelPill = UiKit.Block(label, "Pill", Vector2.zero, new Vector2(600f, LabelHeight), UiKit.Surface, LabelHeight / 2f);
                labelText = UiKit.OneLine(labelPill.transform, "Text", "", Vector2.zero, new Vector2(600f, LabelHeight), LabelWords, UiKit.Accent, true,
                    TextAlignmentOptions.Center);
                UiKit.Fill(labelText.rectTransform);
                FigurePlatform.Edge(labelPill, LabelHeight / 2f);
                foreach (var g in lg.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
                FigurePlatform.DrawOverEverything(lg.transform);
                lg.SetActive(false);
            }
            if (builtVersion == RealSurfaces.Version) return;
            builtVersion = RealSurfaces.Version;
            try { BuildSurfaces(); }
            finally { foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer; }
        }

        void BuildSurfaces()
        {
            foreach (var d in drawn) if (d.Root != null) Destroy(d.Root);
            drawn.Clear();
            foreach (var s in RealSurfaces.All)
            {
                if (s == null || s.Outline == null || s.Outline.Length < 3) continue;
                var go = new GameObject("Surface " + s.Name);
                go.transform.SetParent(root, false);
                var v = new Vector3[s.Outline.Length];
                for (int i = 0; i < v.Length; i++) v[i] = s.Outline[i] + Vector3.up * Raise;
                var tris = new List<int>();
                for (int i = 1; i + 1 < v.Length; i++) { tris.Add(0); tris.Add(i); tris.Add(i + 1); tris.Add(0); tris.Add(i + 1); tris.Add(i); }
                var mesh = new Mesh { name = "Surface Fill" };
                mesh.vertices = v;
                mesh.SetTriangles(tris, 0);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var fill = go.AddComponent<MeshRenderer>();
                fill.sharedMaterial = Plain();
                var edge = go.AddComponent<LineRenderer>();
                edge.useWorldSpace = true;
                edge.loop = true;
                edge.textureMode = LineTextureMode.Tile;
                edge.numCornerVertices = 2;
                edge.positionCount = v.Length;
                edge.SetPositions(v);
                drawn.Add(new Drawn { Surface = s, Root = go, Fill = fill, Edge = edge });
            }
        }

        void Paint()
        {
            Color c = UiKit.Accent;
            var target = RealSurfaces.Target;
            foreach (var d in drawn)
            {
                bool on = d.Surface == target;
                d.Edge.sharedMaterial = on ? Plain() : Dashed();
                d.Edge.widthMultiplier = on ? SolidWidth : DashedWidth;
                var ec = new Color(c.r, c.g, c.b, (on ? 1f : DashedAlpha) * alpha);
                d.Edge.startColor = d.Edge.endColor = ec;
                block.SetColor("_Color", new Color(c.r, c.g, c.b, (on ? TargetFillAlpha : FillAlpha) * alpha));
                d.Fill.SetPropertyBlock(block);
            }
            var cam = Camera.main;
            Vector3 eye = cam != null ? cam.transform.position : Vector3.up * 1.6f;
            bool showLabel = target != null && RealSurfaces.Placing;
            if (label.gameObject.activeSelf != showLabel) label.gameObject.SetActive(showLabel);
            if (showLabel)
            {
                Vector3 near = NearCorner(target.Outline, eye, RealSurfaces.Landing, RealSurfaces.LandingAt,
                                          RealSurfaces.ControlsKnown, RealSurfaces.ControlsAt, cam);
                Vector3 inward = (target.Centre - near);
                inward.y = 0f;
                Vector3 at = near + inward.normalized * Mathf.Min(0.08f, inward.magnitude * 0.3f) + Vector3.up * LabelUp;
                if (labelText.text != target.Tag)
                {
                    labelText.text = target.Tag;
                    float w = labelText.GetPreferredValues(target.Tag).x + LabelPad;
                    label.sizeDelta = new Vector2(w, LabelHeight);
                    labelPill.rectTransform.sizeDelta = new Vector2(w, LabelHeight);
                }
                Vector3 look = at - eye;
                float d = look.magnitude;
                label.SetPositionAndRotation(at, d > 1e-4f ? Quaternion.LookRotation(look / d, Vector3.up) : Quaternion.identity);
                label.localScale = Vector3.one * (Mathf.Clamp(d / FigurePlatform.PlateDistance, FigurePlatform.PlateScaleMin, FigurePlatform.PlateScaleMax) * 0.001f);
                labelGroup.alpha = alpha;
                FigurePlatform.DrawOverEverything(label);
            }
            bool landing = RealSurfaces.Landing && RealSurfaces.Placing;
            if (ring.gameObject.activeSelf != landing) ring.gameObject.SetActive(landing);
            if (stem.gameObject.activeSelf != landing) stem.gameObject.SetActive(landing);
            if (!landing) return;
            const int n = 48;
            if (ring.positionCount != n) ring.positionCount = n;
            Vector3 centre = RealSurfaces.LandingAt + Vector3.up * Raise;
            float r = Mathf.Max(0.05f, RealSurfaces.LandingRadius);
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                ring.SetPosition(i, centre + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
            }
            ring.startColor = ring.endColor = new Color(c.r, c.g, c.b, alpha);
            stem.positionCount = 2;
            stem.SetPosition(0, centre);
            stem.SetPosition(1, RealSurfaces.CarriedAt);
            stem.startColor = stem.endColor = new Color(c.r, c.g, c.b, 0.8f * alpha);
        }

        // The corner for the label
        public static Vector3 NearCorner(Vector3[] outline, Vector3 eye, bool ring, Vector3 ringAt, bool controls = false, Vector3 controlsAt = default,
                                         Camera cam = null)
        {
            int nearest = 0;
            for (int i = 1; i < outline.Length; i++)
                if ((outline[i] - eye).sqrMagnitude < (outline[nearest] - eye).sqrMagnitude) nearest = i;
            if (!ring && !controls) return outline[nearest];
            Vector2 P(Vector3 v)
            {
                if (cam != null) { var q = cam.WorldToViewportPoint(v); return new Vector2(q.x * cam.aspect, q.y); }
                return new Vector2(v.x, v.z);
            }
            float Clear(Vector3 c)
            {
                float d = float.MaxValue;
                if (ring) d = Mathf.Min(d, (P(c) - P(ringAt)).magnitude);
                if (controls) d = Mathf.Min(d, (P(c) - P(controlsAt)).magnitude);
                return d;
            }
            int best = nearest;
            float bestClear = Clear(outline[nearest]);
            for (int i = 0; i < outline.Length; i++)
            {
                if (cam != null && cam.WorldToViewportPoint(outline[i]).z <= 0f) continue;    // behind the eye
                float c = Clear(outline[i]);
                if (c > bestClear * 1.05f) { best = i; bestClear = c; }
            }
            return outline[best];
        }

        // drawn for the headset's eyes only

        // The surfaces are the real room's, seen in the headset
        void OnEnable()
        {
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += BeforeCamera;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += AfterCamera;
        }

        void OnDisable()
        {
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= AfterCamera;
        }

        bool hiddenForCamera;
        readonly List<Renderer> renderers = new List<Renderer>();
        readonly List<CanvasRenderer> canvasRenderers = new List<CanvasRenderer>();

        public static bool ForEyes(Camera cam) => cam != null && cam.stereoTargetEye != StereoTargetEyeMask.None;

        void BeforeCamera(UnityEngine.Rendering.ScriptableRenderContext context, Camera cam)
        {
            if (root == null || !root.gameObject.activeInHierarchy || ForEyes(cam)) return;
            root.GetComponentsInChildren(false, renderers);
            foreach (var r in renderers) r.forceRenderingOff = true;
            root.GetComponentsInChildren(false, canvasRenderers);
            foreach (var c in canvasRenderers) c.cull = true;
            hiddenForCamera = true;
        }

        void AfterCamera(UnityEngine.Rendering.ScriptableRenderContext context, Camera cam)
        {
            if (!hiddenForCamera) return;
            hiddenForCamera = false;
            foreach (var r in renderers) if (r != null) r.forceRenderingOff = false;
            foreach (var c in canvasRenderers) if (c != null) c.cull = false;
        }

        LineRenderer Line(string name, Material m, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var l = go.AddComponent<LineRenderer>();
            l.useWorldSpace = true;
            l.sharedMaterial = m;
            l.widthMultiplier = width;
            l.textureMode = LineTextureMode.Tile;
            l.positionCount = 0;
            go.SetActive(false);
            return l;
        }

        static Material Plain()
        {
            if (plain == null) plain = new Material(Shader.Find("Sprites/Default")) { name = "Real Surfaces" };
            return plain;
        }

        // Dashes along a line
        static Material Dashed()
        {
            if (dashed == null) dashed = new Material(Shader.Find("Sprites/Default")) { name = "Real Surfaces Dashed", mainTexture = Dashes(20, 15), mainTextureScale = new Vector2(1f / 0.035f, 1f) };
            return dashed;
        }

        static Material Dotted()
        {
            if (dotted == null) dotted = new Material(Shader.Find("Sprites/Default")) { name = "Real Surfaces Dotted", mainTexture = Dashes(5, 10), mainTextureScale = new Vector2(1f / 0.015f, 1f) };
            return dotted;
        }

        static Texture2D Dashes(int on, int off)
        {
            var t = new Texture2D(on + off, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            for (int i = 0; i < on + off; i++) t.SetPixel(i, 0, i < on ? Color.white : new Color(1f, 1f, 1f, 0f));
            t.Apply();
            return t;
        }
    }
}
