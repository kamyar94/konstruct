using System;
using UnityEditor;
using UnityEngine;

namespace XRE.GroupProject.EditorTools
{
    public sealed class IteSceneDesktop : IteSceneVariant
    {
        public override string SceneName => "ITE_Final_Desktop";
        public override IteScene.Kind Kind => IteScene.Kind.Desktop;

        // The TV's camera
        public static readonly Vector3 TvCameraAt = new Vector3(-0.075f, 1.35f, 0f);

        public override void Build(IteBuildContext ctx)
        {
            var window = ctx.Root.GetComponent<DesktopView>();
            if (window != null) UnityEngine.Object.DestroyImmediate(window);

            if (ctx.Camera != null) ctx.Camera.gameObject.tag = "Untagged";

            var stageGo = new GameObject("Desktop Stage");
            var camGo = new GameObject("TV Camera", typeof(Camera));
            camGo.transform.SetParent(stageGo.transform, false);
            camGo.transform.SetPositionAndRotation(TvCameraAt, Quaternion.identity);
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.fieldOfView = 40f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 60f;
            cam.depth = 10f;
            cam.clearFlags = CameraClearFlags.Skybox;
            NotForXr(cam);

            var stage = stageGo.AddComponent<DesktopStage>();
            ctx.Set(stage, "tvCamera", cam);
            ctx.Set(stage, "xrCamera", ctx.Camera);
            ctx.Set(stage, "flow", ctx.Flow);
            ctx.Set(stage, "tablet", ctx.Tablet);
            ctx.Set(stage, "monitor", ctx.Monitor);
            ctx.Set(stage, "trackingSpace", ctx.TrackingSpace);

            foreach (var canvas in ctx.Root.GetComponentsInChildren<Canvas>(true))
                if (canvas.renderMode == RenderMode.WorldSpace && canvas.isRootCanvas) canvas.worldCamera = cam;
            Debug.Log("[XRE] Desktop scene: TV camera, stage layout and PC input added; the headset's window view left out.");
        }

        // URP renders a camera into the headset unless its additional data says otherwise
        static void NotForXr(Camera cam)
        {
            var type = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (type == null) return;
            var data = cam.GetComponent(type) ?? cam.gameObject.AddComponent(type);
            var so = new SerializedObject(data);
            var p = so.FindProperty("m_AllowXRRendering");
            if (p != null)
            {
                p.boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            else Debug.LogWarning("[XRE] The TV camera's XR rendering switch was not found.");
        }
    }
}
