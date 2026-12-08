using System;
using UnityEngine;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Meta;
using UnityEngine.XR.OpenXR.NativeTypes;

namespace XRE.GroupProject.Quest3
{
    // The headset's own boundary
    public sealed class QuestBoundary : MonoBehaviour
    {
        public const float AskSeconds = 2f;

        public bool? Asked { get; private set; }
        public string Answer { get; private set; } = "";

        float nextAsk;
        bool refusedSaid;

        void Update()
        {
            if (Time.unscaledTime < nextAsk) return;
            nextAsk = Time.unscaledTime + AskSeconds;
            bool real = QuestPassthrough.Instance != null && QuestPassthrough.Instance.On;
            if (Asked == real && (!real || Answer == "success")) return;
            BoundaryVisibilityFeature feature = null;
            try { feature = OpenXRSettings.Instance != null ? OpenXRSettings.Instance.GetFeature<BoundaryVisibilityFeature>() : null; }
            catch (Exception) { }
            if (feature == null || !feature.enabled) return;
            XrResult result;
            try { result = feature.TryRequestBoundaryVisibility(real ? XrBoundaryVisibility.VisibilitySuppressed : XrBoundaryVisibility.VisibilityNotSuppressed); }
            catch (Exception e)
            {
                Answer = e.Message;
                return;
            }
            Asked = real;
            Answer = (int)result == 0 ? "success" : (int)result == BoundaryVisibilityFeature.XR_BOUNDARY_VISIBILITY_SUPPRESSION_NOT_ALLOWED_META ? "not allowed" : result.ToString();
            if (Answer == "success" || Answer == "not allowed") QuestSetup.SetHeadsetBoundary(true);
            if (Answer == "success") Debug.Log(real ? "[XRE] Boundary: hidden while the real room shows." : "[XRE] Boundary: shown in the virtual hall.");
            else if (!refusedSaid)
            {
                refusedSaid = true;
                Debug.Log($"[XRE] Boundary: the headset keeps its boundary over the real room ({Answer}).");
            }
        }
    }
}
