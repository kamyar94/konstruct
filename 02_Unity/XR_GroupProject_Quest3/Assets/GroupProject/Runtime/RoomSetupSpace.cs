using System;
using UnityEngine;
using UnityEngine.XR.OpenXR;

namespace XRE.GroupProject
{
    // Keeps tracking space equal to SteamVR's room setup by turning recentering off before XR starts
    public static class RoomSetupSpace
    {
        public static bool Asked { get; private set; }
        public static string Problem { get; private set; } = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void UseRoomSetup()
        {
            try
            {
                OpenXRSettings.SetAllowRecentering(false);
                Asked = true;
                Problem = "";
            }
            catch (Exception e)
            {
                Asked = false;
                Problem = e.GetType().Name;
            }
        }

        public static bool RecenteringOff
        {
            get
            {
                try { return !OpenXRSettings.AllowRecentering; }
                catch (Exception) { return false; }
            }
        }

        public static void Enforce()
        {
            try
            {
                if (!OpenXRSettings.AllowRecentering) return;
                OpenXRSettings.SetAllowRecentering(false);
                OpenXRSettings.RefreshRecenterSpace();
                Debug.Log("[XRE] Recentering was on: turned off, so the tracking space is SteamVR's room setup.");
            }
            catch (Exception) { }
        }
    }
}
