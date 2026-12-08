using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace XRE.GroupProject.Quest3
{
    // Bare hands move the figure platforms in the AR mode
    public sealed class HandPlatformPointers
    {
        public bool Enabled { get; set; }
        readonly Hand[] hands = { new Hand(false), new Hand(true) };
        bool registered;
        float nextFind;

        public IReadOnlyList<IPlatformPointer> Pointers => hands;

        public void Register()
        {
            if (registered) return;
            foreach (var h in hands) PlatformPointers.Register(h);
            registered = true;
        }

        public void Unregister()
        {
            if (!registered) return;
            foreach (var h in hands) PlatformPointers.Unregister(h);
            registered = false;
        }

        public void Tick()
        {
            if (Time.unscaledTime >= nextFind)
            {
                nextFind = Time.unscaledTime + 2f;
                foreach (var ray in Object.FindObjectsByType<XRRayInteractor>(FindObjectsSortMode.None))
                {
                    if (ray.name == "Left Hand Ray") hands[1].PanelRay = ray;
                    else if (ray.name == "Right Hand Ray") hands[0].PanelRay = ray;
                }
            }
            foreach (var h in hands) h.Tick(Enabled);
        }

        sealed class Hand : IPlatformPointer
        {
            readonly bool left;
            bool pinched, hasRay;
            Ray ray;
            public XRRayInteractor PanelRay;

            public Hand(bool left) { this.left = left; }

            public string Name => left ? "left hand" : "right hand";
            public bool Pressed => hasRay && pinched;

            public bool TryGetRay(out Ray r)
            {
                r = ray;
                return hasRay;
            }

            public void Tick(bool enabled)
            {
                hasRay = false;
                var q = QuestHands.Instance;
                if (!enabled || q == null || !q.Tracked(left) || QuestHands.ControllerTracked(left)) { pinched = false; return; }
                var panel = QuestPanelHands.Instance;
                if (panel != null && (!panel.HandsAllowed || panel.CarryingHand == (left ? 1 : 0))) { pinched = false; return; }
                if (!q.JointInScene(left, XRHandJointID.IndexProximal, out Vector3 knuckle) || !q.JointInScene(left, XRHandJointID.IndexTip, out Vector3 tip)
                    || !HandGestures.IndexRay(knuckle, tip, out Vector3 from, out Vector3 dir)) { pinched = false; return; }
                float gap = q.JointInScene(left, XRHandJointID.ThumbTip, out Vector3 thumb) ? Vector3.Distance(thumb, tip) : -1f;
                bool wasPinched = pinched;
                pinched = HeadsetMenuPanel.PinchState(pinched, 0f, false, gap);
                if (!wasPinched && PanelRay != null && PanelRay.isActiveAndEnabled && PanelRay.TryGetCurrentUIRaycastResult(out _)) { pinched = false; return; }
                ray = new Ray(from, dir);
                hasRay = true;
            }
        }
    }
}
