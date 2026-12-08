using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Management;

namespace XRE.GroupProject
{
    // Runs the scene in a normal window when no headset is running, or when the player is started with -desktop
    public sealed class DesktopView : MonoBehaviour
    {
        [SerializeField] float eyeHeight = 1.6f;
        [SerializeField] float lookSpeed = 0.12f;
        [SerializeField] float startPitch = 8f;

        Transform cam;
        float yaw, pitch;

        public bool Active { get; private set; }

        public static bool DesktopRequested => Array.IndexOf(Environment.GetCommandLineArgs(), "-desktop") >= 0;

        public static bool XrRunning
        {
            get
            {
                var settings = XRGeneralSettings.Instance;
                return settings != null && settings.Manager != null && settings.Manager.activeLoader != null;
            }
        }

        // The headset runs and is the person's view
        public static bool HeadsetRunning => XrRunning && IteScene.Current != IteScene.Kind.Desktop;

#if UNITY_EDITOR
        // In the editor XR is kept from starting at all
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void SkipXrWhenRequested()
        {
            if (DesktopRequested && XRGeneralSettings.Instance != null) XRGeneralSettings.Instance.InitManagerOnStart = false;
        }
#endif

        void Start()
        {
            if (DesktopRequested) StopXr();
            if (HeadsetRunning) return;
            Camera c = Camera.main;
            if (c == null) return;
            cam = c.transform;
            foreach (var b in c.GetComponents<Behaviour>())
                if (b.GetType().Name == "TrackedPoseDriver") b.enabled = false;
            cam.position = transform.position + Vector3.up * eyeHeight;
            pitch = startPitch;
            yaw = 0f;
            Look();
            Active = true;
            PcInputRig.Ensure(c, false, false);
        }

        static void StopXr()
        {
            var settings = XRGeneralSettings.Instance;
            if (settings == null || settings.Manager == null || settings.Manager.activeLoader == null) return;
            settings.Manager.StopSubsystems();
            settings.Manager.DeinitializeLoader();
        }

        void Look() => cam.rotation = transform.rotation * Quaternion.Euler(pitch, yaw, 0f);

        void Update()
        {
            if (!Active) return;
            var mouse = Mouse.current;
            if (mouse == null || !mouse.rightButton.isPressed) return;
            Vector2 d = mouse.delta.ReadValue();
            yaw += d.x * lookSpeed;
            pitch = Mathf.Clamp(pitch - d.y * lookSpeed, -80f, 80f);
            Look();
        }
    }
}
