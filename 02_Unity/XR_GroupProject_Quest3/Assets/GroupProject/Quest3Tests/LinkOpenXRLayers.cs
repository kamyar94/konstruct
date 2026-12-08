using System;
using UnityEngine;

namespace XRE.GroupProject.Quest3Tests
{
    // For playing the Quest 3 project over Link on this PC
    static class LinkOpenXRLayers
    {
        static readonly string[] OffSwitches =
        {
            "DISABLE_XR_APILAYER_VIVE_HAND_TRACKING_1",
            "DISABLE_XR_APILAYER_VIVE_FACIAL_TRACKING_1",
            "DISABLE_XR_APILAYER_VIVE_SRWORKS_1",
            "DISABLE_XR_APILAYER_VIVE_XRTRACKER_1",
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void TurnOffViveLayersBeforeXRStarts()
        {
            if (Application.isMobilePlatform) return;
            foreach (var name in OffSwitches) Environment.SetEnvironmentVariable(name, "1");
            Debug.Log("[LinkOpenXRLayers] VIVE's four OpenXR layers are off for this Unity process.");
        }
    }
}
