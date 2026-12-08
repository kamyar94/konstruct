using UnityEngine;

namespace XRE.GroupProject
{
    // The worker avatar on the person's own body in the headset
    public sealed class BodyOverlay : MonoBehaviour
    {
        public static BodyOverlay Active { get; private set; }

        // The self-avatar's layer
        public const int SelfLayer = 26;

        Transform[] parts = new Transform[0];
        int[] partLayers = new int[0];
        bool? inHeadsetShown;

        public bool InHeadset
        {
            get
            {
                if (flow == null) flow = FindFirstObjectByType<TrainingFlowManager>();
                var cues = flow != null ? flow.Cues : null;
                return cues != null && cues.onBody;
            }
        }

        // Its own layers while the wearer sees it, SelfLayer otherwise
        void LayerForHeadset()
        {
            bool on = InHeadset;
            if (inHeadsetShown == on) return;
            inHeadsetShown = on;
            for (int i = 0; i < parts.Length; i++)
                if (parts[i] != null) parts[i].gameObject.layer = on ? partLayers[i] : SelfLayer;
        }

        public const float ShowWithin = 0.25f, HideBeyond = 0.35f, AwayBeyond = 0.60f, ShowHoldSeconds = 1f, HideHoldSeconds = 1f;

        SkeletonView learner;
        AvatarDriver avatar;
        AvatarHeatmap heat;
        Transform head, headset;
        System.Func<KinectCalibration> calibration;
        readonly Vector3[] tracking = new Vector3[KJ.Count];
        readonly JointQuality[] quality = new JointQuality[KJ.Count];
        double lastFrame = double.NegativeInfinity;
        bool fresh;
        Gate gate;
        TrainingFlowManager flow;
        readonly OneEuroPoint[] handFilters =
        {
            new OneEuroPoint(HandHoldRule.MinCutoffHz, HandHoldRule.BetaPerMs, HandHoldRule.DerivativeCutoffHz),
            new OneEuroPoint(HandHoldRule.MinCutoffHz, HandHoldRule.BetaPerMs, HandHoldRule.DerivativeCutoffHz),
        };
        readonly Vector3[] handRaw = new Vector3[2], handSmooth = new Vector3[2];
        readonly Vector3[] ahead = new Vector3[KJ.Count];
        readonly OneEuroPoint[] aheadFilters = new OneEuroPoint[KJ.Count];
        readonly bool[] handSeen = new bool[2];
        readonly HandJumps jumps = new HandJumps();
        Transform[] plainHands;

        public bool Showing { get; private set; }
        public bool SwitchedOff { get; private set; }
        public bool PlainHandsShown => plainHands != null && plainHands[0].gameObject.activeSelf;
        // The hands are drawn ahead
        public bool Predicting { get; private set; }
        // How far the body's head is from the headset's head centre, in metres
        public float HeadGap { get; private set; } = float.NaN;
        public AvatarHeatmap Heatmap => heat;

        public static BodyOverlay Create(SkeletonView learner, Transform trackingSpace, System.Func<KinectCalibration> calibration, Transform headset)
        {
            if (learner == null || learner.Avatar == null || trackingSpace == null) return null;
            var root = new GameObject("Your Body");
            root.transform.SetParent(trackingSpace, false);
            var copy = Instantiate(learner.Avatar.gameObject, root.transform, false);
            copy.name = "Worker On Body";
            copy.transform.localPosition = Vector3.zero;
            copy.transform.localRotation = Quaternion.identity;
            copy.SetActive(false);
            var overlay = root.AddComponent<BodyOverlay>();
            overlay.parts = copy.GetComponentsInChildren<Transform>(true);
            overlay.partLayers = new int[overlay.parts.Length];
            for (int i = 0; i < overlay.parts.Length; i++) overlay.partLayers[i] = overlay.parts[i].gameObject.layer;
            overlay.learner = learner;
            overlay.avatar = copy.GetComponent<AvatarDriver>();
            overlay.calibration = calibration;
            overlay.headset = headset;
            overlay.heat = AvatarHeatmap.Attach(copy, learner, false, AvatarHeatmap.Role.Overlay);
            learner.FrameArrived += overlay.OnFrame;
            Active = overlay;
            return overlay;
        }

        void OnDestroy()
        {
            if (learner != null) learner.FrameArrived -= OnFrame;
            if (Active == this) Active = null;
        }

        public bool AvatarWanted
        {
            get
            {
                if (flow == null) flow = FindFirstObjectByType<TrainingFlowManager>();
                return true;
            }
        }

        public bool Hand(bool left, out Vector3 world)
        {
            int i = left ? 0 : 1;
            world = transform.TransformPoint(handSmooth[i]);
            return gate.Shown && handSeen[i] && Time.unscaledTimeAsDouble - lastFrame < 0.5;
        }

        // The hand point of a body
        static int HandJoint(bool left, JointQuality[] q)
        {
            int hand = left ? KJ.HandLeft : KJ.HandRight, wrist = left ? KJ.WristLeft : KJ.WristRight;
            return q[hand] == JointQuality.Ok || q[wrist] != JointQuality.Ok ? hand : wrist;
        }

        void OnFrame(BodySample s, double now)
        {
            var cal = calibration?.Invoke();
            if (cal == null || learner.Source != SkeletonView.SourceKind.Kinect) return;
            Predicting = HandsOnlyMode.Active && MenuSettings.Current.predict_hands && s.HasAhead;
            for (int k = 0; k < KJ.Count; k++)
            {
                Vector3 steady = learner.SteadyPosition(k);
                tracking[k] = cal.ToTracking(steady);
                ahead[k] = Predicting ? AheadOf(k, cal.ToTracking(steady + (s.Ahead[k] - s.Positions[k])) - tracking[k], now) : Vector3.zero;
                if (!Predicting) aheadFilters[k]?.Reset();
                quality[k] = learner.JointState(k);
            }
            var hands = new HandHoldRule.Hand[2];
            for (int i = 0; i < 2; i++)
            {
                int j = HandJoint(i == 0, quality);
                handRaw[i] = tracking[j];
                handSeen[i] = quality[j] != JointQuality.Lost;
                hands[i] = handSeen[i] ? new HandHoldRule.Hand(handRaw[i]) : HandHoldRule.Hand.Lost;
            }
            jumps.Next(ref hands[0], ref hands[1]);
            for (int i = 0; i < 2; i++)
                if (hands[i].Seen) handSmooth[i] = handFilters[i].Next(hands[i].P, now);
            if (HandsOnlyMode.Active)
                for (int i = 0; i < 2; i++)
                {
                    Vector3 shift = handSmooth[i] - handRaw[i];
                    foreach (int k in i == 0 ? LeftHandPoints : RightHandPoints) tracking[k] += shift + ahead[k];
                }
            lastFrame = now;
            fresh = true;
        }

        // A hand point's push ahead, smoothed by the hands' filter
        Vector3 AheadOf(int k, Vector3 offset, double now)
        {
            aheadFilters[k] ??= new OneEuroPoint(HandHoldRule.MinCutoffHz, HandHoldRule.BetaPerMs, HandHoldRule.DerivativeCutoffHz);
            return aheadFilters[k].Next(offset, now);
        }

        static readonly int[] LeftHandPoints = { KJ.WristLeft, KJ.HandLeft, KJ.HandTipLeft, KJ.ThumbLeft };
        static readonly int[] RightHandPoints = { KJ.WristRight, KJ.HandRight, KJ.HandTipRight, KJ.ThumbRight };

        // Whether the body shows, as one step from the last
        public struct Gate
        {
            public bool Shown;
            public float NearFor, FarFor;
        }

        public static Gate Next(Gate last, bool ready, bool worn, float headGap, float dt)
        {
            if (!ready || !worn || float.IsNaN(headGap) || headGap > AwayBeyond) return default;
            if (last.Shown)
            {
                if (headGap <= HideBeyond) return new Gate { Shown = true };
                float far = last.FarFor + dt;
                return far >= HideHoldSeconds ? default : new Gate { Shown = true, FarFor = far };
            }
            if (headGap > ShowWithin) return default;
            float near = last.NearFor + dt;
            return new Gate { Shown = near >= ShowHoldSeconds, NearFor = near };
        }

        // The headset's proximity sensor through OpenXR
        public static bool HeadsetWorn()
        {
            var hmd = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.Head);
            return !hmd.isValid || !hmd.TryGetFeatureValue(UnityEngine.XR.CommonUsages.userPresence, out bool present) || present;
        }

        // The body's head against the middle of the wearer's head, a little behind the headset
        float HeadToHeadset()
        {
            if (headset == null) return float.NaN;
            Vector3 centre = transform.InverseTransformPoint(headset.position)
                             - transform.InverseTransformDirection(headset.forward) * RoomAligner.HeadsetToHeadCentre;
            return (tracking[KJ.Head] - centre).magnitude;
        }

        void LateUpdate()
        {
            bool ready = avatar != null && DesktopView.HeadsetRunning && calibration?.Invoke() != null
                         && learner != null && learner.Source == SkeletonView.SourceKind.Kinect && learner.HasBody
                         && Time.unscaledTimeAsDouble - lastFrame < 1.0;
            bool worn = ready && HeadsetWorn();
            HeadGap = ready ? HeadToHeadset() : float.NaN;
            gate = Next(gate, ready, worn, HeadGap, Time.unscaledDeltaTime);
            LayerForHeadset();
            bool onBody = gate.Shown, wanted = AvatarWanted;
            bool show = onBody && wanted;
            ShowPlainHands(onBody && !wanted && HandsOnlyMode.Active);
            if (show != Showing && (show || ready))
                Debug.Log(show ? "[XRE] Your body shows on you: its head is at the headset."
                    : !worn ? "[XRE] Your body is hidden: the headset is not worn."
                    : $"[XRE] Your body is hidden: its head is {HeadGap * 100f:0} cm from the headset.");
            if (avatar != null && avatar.gameObject.activeSelf != show) avatar.gameObject.SetActive(show);
            Showing = show;
            SwitchedOff = onBody && !wanted;
            if (!show || !fresh) return;
            fresh = false;
            if (!avatar.Ready)
            {
                avatar.Init(transform);
                var animator = avatar.GetComponent<Animator>();
                head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            }
            avatar.Apply(tracking, quality, false, Time.unscaledDeltaTime);
            if (head != null) head.localScale = Vector3.one * 0.0001f;
        }

        // Two plain hands at the smoothed hands, for hands only while the avatar is switched off
        void ShowPlainHands(bool on)
        {
            if (!on)
            {
                if (plainHands != null) foreach (var h in plainHands) h.gameObject.SetActive(false);
                return;
            }
            if (plainHands == null)
            {
                plainHands = new Transform[2];
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                var look = new Material(shader) { color = UiKit.Hex("#D8C3A5") };
                for (int i = 0; i < 2; i++)
                {
                    var hand = new GameObject(i == 0 ? "Plain Hand Left" : "Plain Hand Right").transform;
                    hand.SetParent(transform, false);
                    MakePart(hand, "Palm", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.085f, 0.03f, 0.09f), Quaternion.identity, look);
                    MakePart(hand, "Fingers", PrimitiveType.Capsule, new Vector3(0f, 0f, 0.07f), new Vector3(0.07f, 0.04f, 0.022f), Quaternion.Euler(90f, 0f, 0f), look);
                    plainHands[i] = hand;
                }
            }
            for (int i = 0; i < 2; i++)
            {
                bool seen = handSeen[i] && Time.unscaledTimeAsDouble - lastFrame < 0.5;
                var h = plainHands[i];
                if (h.gameObject.activeSelf != seen) h.gameObject.SetActive(seen);
                if (!seen) continue;
                int wrist = i == 0 ? KJ.WristLeft : KJ.WristRight, tip = i == 0 ? KJ.HandTipLeft : KJ.HandTipRight;
                Vector3 along = tracking[tip] - tracking[wrist];
                if (along.sqrMagnitude < 1e-6f) along = Vector3.forward;
                along.Normalize();
                h.localPosition = handSmooth[i] + ahead[HandJoint(i == 0, quality)];
                h.localRotation = Quaternion.LookRotation(along, Mathf.Abs(Vector3.Dot(along, Vector3.up)) > 0.95f ? Vector3.forward : Vector3.up);
            }
        }

        static void MakePart(Transform hand, string name, PrimitiveType shape, Vector3 at, Vector3 scale, Quaternion turn, Material look)
        {
            var part = GameObject.CreatePrimitive(shape);
            part.name = name;
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(hand, false);
            part.transform.localPosition = at;
            part.transform.localRotation = turn;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = look;
        }
    }
}
