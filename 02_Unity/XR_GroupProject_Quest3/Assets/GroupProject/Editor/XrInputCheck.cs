using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;

namespace XRE.GroupProject.EditorTools
{
    [InitializeOnLoad]
    public static class XrInputCheck
    {
        const string Key = "XRE.XrInputCheck.Start";
        static double nextLog;

        static XrInputCheck()
        {
            if (SessionState.GetFloat(Key, -1f) >= 0f) EditorApplication.update += Tick;
        }

        [MenuItem("ITE/Setup/Check Controllers (20 s)")]
        public static void Run()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/GroupProject/Scenes/ITE_Final_VR.unity");
            SessionState.SetFloat(Key, (float)EditorApplication.timeSinceStartup);
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            double now = EditorApplication.timeSinceStartup;
            if (now < nextLog) return;
            nextLog = now + 1.0;
            var sb = new StringBuilder($"[XRE] XR check t={Time.realtimeSinceStartup:0.0}s headset running={DesktopView.HeadsetRunning}\n");
            sb.AppendLine("  Input System devices: " + string.Join(", ", InputSystem.devices.Select(d => d.layout)));
            var xrDevices = new System.Collections.Generic.List<UnityEngine.XR.InputDevice>();
            UnityEngine.XR.InputDevices.GetDevices(xrDevices);
            foreach (var x in xrDevices)
            {
                x.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked, out bool tracked);
                x.TryGetFeatureValue(UnityEngine.XR.CommonUsages.devicePosition, out Vector3 p);
                sb.AppendLine($"  XR input device '{x.name}' [{x.characteristics}] tracked={tracked} pos={p}");
            }
            foreach (var d in InputSystem.devices.Where(d => d is XRHMD || d is XRController || d is TrackedDevice))
            {
                var t = d as TrackedDevice;
                sb.Append($"  {d.layout} '{d.displayName}' usages[{string.Join(",", d.usages)}] enabled={d.enabled}");
                if (t != null) sb.Append($" tracked={t.isTracked.ReadValue()} state={t.trackingState.ReadValue()} pos={t.devicePosition.ReadValue()}");
                sb.AppendLine();
            }
            foreach (var name in new[] { "Left Controller", "Right Controller", "Vive Controller Left", "Vive Controller Right" })
            {
                var go = Resources.FindObjectsOfTypeAll<Transform>().FirstOrDefault(x => x.name == name && x.gameObject.scene.IsValid());
                if (go != null) sb.AppendLine($"  object '{name}' active={go.gameObject.activeInHierarchy} localPos={go.localPosition}");
            }
            Debug.Log(sb.ToString());
            float start = SessionState.GetFloat(Key, -1f);
            if (start >= 0f && now - start > 35.0)
            {
                SessionState.EraseFloat(Key);
                EditorApplication.isPlaying = false;
                EditorApplication.Exit(0);
            }
        }
    }
}
