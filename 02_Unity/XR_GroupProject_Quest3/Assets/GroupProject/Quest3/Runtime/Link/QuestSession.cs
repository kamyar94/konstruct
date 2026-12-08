using System;
using UnityEngine;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;

namespace XRE.GroupProject.Quest3
{
    // Tells whether the link may ask for the headset camera: the OpenXR session has been focused
    public static class QuestSession
    {
        public const float SettleSeconds = 1.0f;
        static float focusedSince = -1f;
        static bool ready;
        static int checkedFrame = -1;

        public static Func<bool> FocusedOverride;

        public static bool Ready
        {
            get
            {
                Check();
                return ready;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void NewPlay()
        {
            focusedSince = -1f;
            ready = false;
            checkedFrame = -1;
        }

        // Back to "not ready"
        public static void Reset() => NewPlay();

        public static void Check(float now)
        {
            if (ready) return;
            bool focused = FocusedOverride != null ? FocusedOverride() : SessionFocused();
            if (!focused)
            {
                focusedSince = -1f;
                return;
            }
            if (focusedSince < 0f) focusedSince = now;
            if (now - focusedSince >= SettleSeconds)
            {
                ready = true;
                Debug.Log("[XRE] Headset link: the headset's session is focused, so the headset camera can start.");
            }
        }

        static void Check()
        {
            if (ready || checkedFrame == Time.frameCount) return;
            checkedFrame = Time.frameCount;
            Check(Time.unscaledTime);
        }

        public static bool FocusedNow => FocusedOverride != null ? FocusedOverride() : SessionFocused();

        // Focused, or no headset at all
        static bool SessionFocused()
        {
            var manager = XRGeneralSettings.Instance != null ? XRGeneralSettings.Instance.Manager : null;
            if (manager == null || manager.activeLoader == null) return true;
            try { return OpenXRUtility.IsSessionFocused; }
            catch (Exception) { return false; }
        }
    }
}
