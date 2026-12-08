using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace XRE.GroupProject
{
    // The heads-up display's "Posture" view
    [DisallowMultipleComponent]
    public sealed class HudPostureCopy : MonoBehaviour
    {
        public static readonly Vector3 Stage = new Vector3(0f, -3000f, 0f);
        public const int Width = 512, Height = 320;
        public static readonly Rect Figures = new Rect(126f, 170f, 626f, 746f);

        public static Rect FiguresUv => new Rect(Figures.x / BodyDiagram.DesignWidth, 1f - Figures.yMax / BodyDiagram.DesignHeight,
            Figures.width / BodyDiagram.DesignWidth, Figures.height / BodyDiagram.DesignHeight);
        // One display unit a millimetre
        const float UnitMetres = 0.001f, CameraBack = 1f;

        RectTransform display;
        BodyDiagram copy, stageDisplay;
        Camera cam;
        RenderTexture target;
        bool styled, stageSearched;
        int layered = -1;

        public RenderTexture Target => target;
        public Camera View => cam;
        public BodyDiagram Copy => copy;
        public bool Ready => styled;

        public static HudPostureCopy Create(TrainingFlowManager flow)
        {
            var go = new GameObject("Heads-Up Display Posture");
            go.transform.SetPositionAndRotation(Stage, Quaternion.identity);
            var p = go.AddComponent<HudPostureCopy>();
            p.Init(flow);
            return p;
        }

        void Init(TrainingFlowManager flow)
        {
            target = new RenderTexture(Width, Height, 24) { name = "Heads-Up Display Posture", antiAliasing = 4 };
            var eye = new GameObject("Camera");
            eye.transform.SetParent(transform, false);
            eye.transform.localPosition = new Vector3(0f, 0f, -CameraBack);
            cam = eye.AddComponent<Camera>();
            cam.targetTexture = target;
            cam.orthographic = true;
            cam.orthographicSize = BodyDiagram.DesignHeight * UnitMetres * 0.5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = UiKit.Surface;
            cam.cullingMask = 1 << HudLayers.Panel;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = CameraBack * 3f;
            cam.stereoTargetEye = StereoTargetEyeMask.None;
            cam.useOcclusionCulling = false;
            cam.allowHDR = false;
            cam.allowMSAA = true;
            cam.depth = -50f;
            cam.enabled = false;

            var go = new GameObject("Posture Display", typeof(RectTransform)) { layer = HudLayers.Panel };
            go.transform.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = cam;
            canvas.vertexColorAlwaysGammaSpace = true;
            display = (RectTransform)go.transform;
            display.pivot = new Vector2(0.5f, 0.5f);
            display.localPosition = Vector3.zero;
            display.localRotation = Quaternion.identity;
            display.sizeDelta = new Vector2(BodyDiagram.DesignWidth, BodyDiagram.DesignHeight);
            display.localScale = Vector3.one * UnitMetres;
            go.AddComponent<GraphicRaycaster>().enabled = false;
            go.AddComponent<TrackedDeviceGraphicRaycaster>().enabled = false;
            copy = go.AddComponent<BodyDiagram>();
            copy.Setup(display, flow != null ? flow.Learner : null, ReferenceOf(flow));
            go.SetActive(false);
        }

        void OnDestroy()
        {
            if (target == null) return;
            if (cam != null) cam.targetTexture = null;
            target.Release();
            Destroy(target);
        }

        // The copy runs and is drawn, following the flow's learner and the stage display's guide
        public void Show(TrainingFlowManager flow)
        {
            if (!display.gameObject.activeSelf) display.gameObject.SetActive(true);
            if (!cam.enabled) cam.enabled = true;
            if (flow != null)
            {
                copy.Reference = ReferenceOf(flow);
                copy.ShowProgress(flow.Mode == TrainingMode.Learn && flow.State == TrainingState.Practice ? flow.GuidePlayback : null);
            }
            if (copy.Built && !styled)
            {
                styled = true;
                ShowBoth(copy);
                copy.Angles = false;
            }
            int count = transform.hierarchyCount;
            if (count != layered)
            {
                layered = count;
                OnLayer(display, HudLayers.Panel);
            }
        }

        // The copy stops and nothing draws it
        public void Hide()
        {
            if (cam != null && cam.enabled) cam.enabled = false;
            if (display != null && display.gameObject.activeSelf) display.gameObject.SetActive(false);
        }

        // The guide the stage's display compares with
        SkeletonView ReferenceOf(TrainingFlowManager flow)
        {
            if (!stageSearched)
            {
                stageSearched = true;
                foreach (var d in FindObjectsByType<BodyDiagram>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (d != copy && d.transform.root != transform)
                    {
                        stageDisplay = d;
                        break;
                    }
            }
            if (stageDisplay != null) return stageDisplay.Reference;
            if (flow == null) return null;
            return flow.State == TrainingState.Demonstration || flow.State == TrainingState.Feedback ? flow.Demonstrator : flow.Ghost;
        }

        static void ShowBoth(BodyDiagram d)
        {
            bool had = false;
            int was = 0;
            try
            {
                had = PlayerPrefs.HasKey(BodyDiagram.ModePref);
                was = PlayerPrefs.GetInt(BodyDiagram.ModePref, 0);
            }
            catch (Exception) { }
            d.Mode = BodyDiagram.View.Both;
            try
            {
                if (had) PlayerPrefs.SetInt(BodyDiagram.ModePref, was);
                else PlayerPrefs.DeleteKey(BodyDiagram.ModePref);
            }
            catch (Exception) { }
        }

        static void OnLayer(Transform t, int layer)
        {
            if (t.gameObject.layer != layer) t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) OnLayer(t.GetChild(i), layer);
        }
    }
}
