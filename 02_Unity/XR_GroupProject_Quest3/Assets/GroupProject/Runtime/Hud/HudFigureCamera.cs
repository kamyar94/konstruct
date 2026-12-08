using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace XRE.GroupProject
{
    // The heads-up display's "My avatar" picture
    [DisallowMultipleComponent]
    public sealed class HudFigureCamera : MonoBehaviour
    {
        public const int Width = 240, Height = 290;
        const float GatherSeconds = 0.5f;
        const float LightPitch = 35f, LightYaw = -35f, LightIntensity = 1.1f;

        Camera cam;
        Light key;
        RenderTexture target;
        SkeletonView figure, guide, gatheredFigure, gatheredGuide;
        float gatheredAt = float.NegativeInfinity;
        readonly List<Renderer> figureParts = new List<Renderer>(), guideParts = new List<Renderer>();
        readonly List<(Renderer renderer, int layer, bool off)> moved = new List<(Renderer, int, bool)>();
        static readonly List<Renderer> found = new List<Renderer>();

        public RenderTexture Target => target;
        public Camera View => cam;
        public SkeletonView Figure => figure;
        public SkeletonView Guide => guide;
        // How many renderers the picture draws
        public int Parts => figureParts.Count + guideParts.Count;

        public static HudFigureCamera Create()
        {
            var go = new GameObject("Heads-Up Display Figure Camera");
            var c = go.AddComponent<HudFigureCamera>();
            c.Init();
            return c;
        }

        void Init()
        {
            target = new RenderTexture(Width, Height, 24) { name = "Heads-Up Display Figure", antiAliasing = 4 };
            cam = gameObject.AddComponent<Camera>();
            cam.targetTexture = target;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = UiKit.Inset;
            cam.cullingMask = 1 << HudLayers.Figures;
            cam.fieldOfView = HudMath.FigureFov;
            cam.nearClipPlane = HudMath.FigureNear;
            cam.farClipPlane = HudMath.FigureFar;
            cam.stereoTargetEye = StereoTargetEyeMask.None;
            cam.useOcclusionCulling = false;
            cam.allowHDR = false;
            cam.allowMSAA = true;
            cam.depth = -50f;
            cam.enabled = false;
            var light = new GameObject("Heads-Up Display Figure Light") { layer = HudLayers.Figures };
            light.transform.SetParent(transform, false);
            light.transform.localRotation = Quaternion.Euler(LightPitch, LightYaw, 0f);
            key = light.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = Color.white;
            key.intensity = LightIntensity;
            key.shadows = LightShadows.None;
            key.cullingMask = 1 << HudLayers.Figures;
            key.enabled = false;
        }

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += Begin;
            RenderPipelineManager.endCameraRendering += End;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Begin;
            RenderPipelineManager.endCameraRendering -= End;
            PutBack();
        }

        void OnDestroy()
        {
            PutBack();
            if (target == null) return;
            if (cam != null) cam.targetTexture = null;
            target.Release();
            Destroy(target);
        }

        // Draws the figure, with the guide over it when one is given, from this frame on
        public void Show(SkeletonView subject, SkeletonView overGuide)
        {
            PutBack();
            if (subject == null)
            {
                Hide();
                return;
            }
            figure = subject;
            guide = overGuide != subject ? overGuide : null;
            Frame(subject.transform);
            Gather();
            if (!cam.enabled) cam.enabled = true;
        }

        // Draws nothing
        public void Hide()
        {
            PutBack();
            figure = guide = null;
            if (cam != null && cam.enabled) cam.enabled = false;
        }

        void Frame(Transform t)
        {
            float size = Mathf.Abs(t.lossyScale.y);
            var pose = HudMath.FigureCamera(t.position, t.rotation, size);
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            float s = HudMath.SizeOrLife(size);
            cam.nearClipPlane = HudMath.FigureNear * s;
            cam.farClipPlane = HudMath.FigureFar * s;
        }

        void Gather()
        {
            if (figure == gatheredFigure && guide == gatheredGuide && Time.unscaledTime - gatheredAt < GatherSeconds) return;
            gatheredFigure = figure;
            gatheredGuide = guide;
            gatheredAt = Time.unscaledTime;
            Collect(figure, figureParts);
            Collect(guide, guideParts);
        }

        // A figure's own renderers
        static void Collect(SkeletonView view, List<Renderer> into)
        {
            into.Clear();
            if (view == null) return;
            Add(view.transform, into);
            var avatar = view.Avatar;
            if (avatar != null && !avatar.transform.IsChildOf(view.transform)) Add(avatar.transform, into);
        }

        static void Add(Transform root, List<Renderer> into)
        {
            found.Clear();
            root.GetComponentsInChildren(true, found);
            foreach (var r in found)
                if ((r is SkinnedMeshRenderer || r is MeshRenderer) && !r.TryGetComponent<TMP_Text>(out _)) into.Add(r);
        }

        void Begin(ScriptableRenderContext context, Camera c)
        {
            if (cam == null || c != cam || figure == null) return;
            PutBack();
            Move(figureParts, true);
            Move(guideParts, false);
            if (key != null) key.enabled = true;
        }

        void End(ScriptableRenderContext context, Camera c)
        {
            if (cam != null && c == cam) PutBack();
        }

        // The renderers onto the figures layer, each one's layer and switch kept
        void Move(List<Renderer> parts, bool shown)
        {
            foreach (var r in parts)
            {
                if (r == null) continue;
                var go = r.gameObject;
                moved.Add((r, go.layer, r.forceRenderingOff));
                go.layer = HudLayers.Figures;
                if (shown && r.forceRenderingOff) r.forceRenderingOff = false;
            }
        }

        // Every renderer back on its own layer with its own switch, and the light off
        void PutBack()
        {
            for (int i = moved.Count - 1; i >= 0; i--)
            {
                var (r, layer, off) = moved[i];
                if (r == null) continue;
                r.gameObject.layer = layer;
                r.forceRenderingOff = off;
            }
            moved.Clear();
            if (key != null && key.enabled) key.enabled = false;
        }
    }
}
