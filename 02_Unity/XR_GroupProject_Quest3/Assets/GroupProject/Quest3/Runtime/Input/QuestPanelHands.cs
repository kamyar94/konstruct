using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace XRE.GroupProject.Quest3
{
    // Bare hands on the training panel, the Quest way
    [DefaultExecutionOrder(-25)]
    public sealed class QuestPanelHands : MonoBehaviour
    {
        public const float PinchPress = 0.8f, PinchRelease = 0.6f, RayLength = 3f, FindSeconds = 2f;

        [SerializeField] Transform room;

        public static QuestPanelHands Instance { get; private set; }

        readonly XRRayInteractor[] rays = new XRRayInteractor[2];          // [0] right, [1] left
        readonly XRPokeInteractor[] pokes = new XRPokeInteractor[2];
        readonly PointerLook[] looks = new PointerLook[2];
        readonly bool[] closingNow = new bool[2], onUiWas = new bool[2];
        readonly float[] progressNow = new float[2];
        readonly bool[] pinched = new bool[2];
        InputAction[] aimPos, aimRot, pinch, indexPinch, aimTracked;
        TrainingFlowManager flow;
        float findAt;

        public bool HandsAllowed { get; private set; }

        public void Setup(Transform questRoom) => room = questRoom;

        void Awake()
        {
            Instance = this;
            aimPos = Pair("devicePosition");
            aimRot = Pair("deviceRotation");
            pinch = Pair("pinchStrengthIndex");
            indexPinch = Pair("indexPressed", InputActionType.Button);
            aimTracked = Pair("isTracked", InputActionType.Button);
        }

        static InputAction[] Pair(string control, InputActionType type = InputActionType.Value)
        {
            var a = new InputAction[2];
            for (int i = 0; i < 2; i++)
            {
                a[i] = new InputAction(type: type, binding: $"<MetaAimHand>{(i == 0 ? "{RightHand}" : "{LeftHand}")}/{control}");
                a[i].Enable();
            }
            return a;
        }

        void Start()
        {
            for (int i = 0; i < 2; i++)
            {
                rays[i] = MakeRay(i == 0 ? "Right Hand Ray" : "Left Hand Ray");
                pokes[i] = MakePoke(i == 0 ? "Right Fingertip" : "Left Fingertip");
                looks[i] ??= new PointerLook(Space, Space.gameObject.layer, i == 0 ? "Right Hand" : "Left Hand", false);
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            PadHitAreas(false, null);
            foreach (var set in new[] { aimPos, aimRot, pinch, indexPinch, aimTracked })
                if (set != null) foreach (var a in set) a?.Dispose();
            for (int i = 0; i < 2; i++)
            {
                if (rays[i] != null) Destroy(rays[i].gameObject);
                if (pokes[i] != null) Destroy(pokes[i].gameObject);
                looks[i]?.Destroy();
            }
        }

        Transform Space => room != null ? room : transform;

        XRRayInteractor MakeRay(string name)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            go.transform.SetParent(Space, false);
            var ray = go.AddComponent<XRRayInteractor>();
            ray.interactionLayers = 0;                               // the panel's UI only, never a box
            ray.enableUIInteraction = true;
            ray.maxRaycastDistance = RayLength;
            ray.selectInput.inputSourceMode = XRInputButtonReader.InputSourceMode.Unused;
            ray.activateInput.inputSourceMode = XRInputButtonReader.InputSourceMode.Unused;
            ray.uiPressInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
            ray.uiScrollInput.inputSourceMode = XRInputValueReader.InputSourceMode.ManualValue;
            return ray;
        }

        XRPokeInteractor MakePoke(string name)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            go.transform.SetParent(Space, false);
            var poke = go.AddComponent<XRPokeInteractor>();
            poke.interactionLayers = 0;                              // the panel's UI only, never a box
            poke.enableUIInteraction = true;
            return poke;
        }

        // Outside teaching and trials, as look to select
        bool OutsideTry()
        {
            if (Time.unscaledTime >= findAt)
            {
                findAt = Time.unscaledTime + FindSeconds;
                flow = FindFirstObjectByType<TrainingFlowManager>();
            }
            var hf = HandsFreeRecording.Instance;
            bool recording = flow != null && flow.Editor != null && flow.Editor.Recording;
            return LookSelect.Allowed(flow, recording, hf != null ? hf.Now : HandsFreeRecording.Phase.Idle);
        }

        readonly OneEuro[] rayFrom = { new OneEuro(0.8f, 0.8f), new OneEuro(0.8f, 0.8f) }, rayDir = { new OneEuro(0.35f, 0.6f), new OneEuro(0.35f, 0.6f) };
        readonly PinchRayHold[] holds = { new PinchRayHold(), new PinchRayHold() };
        readonly bool[] twoFingers = new bool[2];
        readonly Plane[] twoPlane = new Plane[2];
        readonly Vector3[] twoLast = new Vector3[2];
        readonly float[] twoScale = new float[2];

        public bool TwoFingers(bool left) => twoFingers[left ? 1 : 0];

        void Update()
        {
            var hands = QuestHands.Instance;
            HandsAllowed = !HeadsetMenuPanel.Shown && OutsideTry();
            float dt = Mathf.Max(1e-3f, Time.unscaledDeltaTime);
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 1;
                closingNow[side] = false;
                progressNow[side] = 0f;
                if (!HandsAllowed || hands == null || !hands.Tracked(left)) continue;
                float g = -1f, strength = pinch[side].ReadValue<float>();
                if (hands.JointInScene(left, XRHandJointID.ThumbTip, out Vector3 th) && hands.JointInScene(left, XRHandJointID.IndexTip, out Vector3 ix)) g = Vector3.Distance(th, ix);
                progressNow[side] = PointerLook.PinchProgress(strength, g);
                closingNow[side] = PinchRayHold.Closing(indexPinch[side].ReadValue<float>() > 0.5f, strength, g);
            }
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 1;
                bool counts = HandsAllowed && hands != null && hands.Tracked(left);
                var poke = pokes[side];
                var ray = rays[side];
                Vector3 tipAt = default, middle = default;
                bool tip = counts && hands.JointInScene(left, XRHandJointID.IndexTip, out tipAt);
                bool mid = tip && hands.JointInScene(left, XRHandJointID.MiddleTip, out middle);

                if (mid && !twoFingers[side] && poke != null && poke.gameObject.activeSelf && poke.TryGetUIModel(out var model)
                    && model.currentRaycast.isValid && model.currentRaycast.gameObject != null)
                {
                    var hit = model.currentRaycast;
                    var plane = new Plane(hit.worldNormal, hit.worldPosition);
                    if (HeadsetMenuPanel.TwoFingers(Mathf.Abs(plane.GetDistanceToPoint(tipAt)), Mathf.Abs(plane.GetDistanceToPoint(middle)), Vector3.Distance(tipAt, middle)))
                    {
                        twoFingers[side] = true;
                        twoPlane[side] = plane;
                        twoLast[side] = (tipAt + middle) * 0.5f;
                        var canvas = hit.gameObject.GetComponentInParent<Canvas>();
                        twoScale[side] = canvas != null ? Mathf.Max(1e-5f, canvas.transform.lossyScale.y) : 0.001f;
                        Debug.Log($"[PanelHands] The {(left ? "left" : "right")} hand: two fingers scroll.");
                    }
                }
                if (twoFingers[side])
                {
                    var plane = twoPlane[side];
                    bool still = mid && Mathf.Abs(plane.GetDistanceToPoint(middle)) < 0.03f && Vector3.Distance(tipAt, middle) < 0.05f;
                    if (!still)
                    {
                        twoFingers[side] = false;
                        if (ray != null) ray.uiScrollInput.manualValue = Vector2.zero;
                    }
                    else
                    {
                        if (poke != null && poke.gameObject.activeSelf) poke.gameObject.SetActive(false);   // no press
                        Vector3 at = (tipAt + middle) * 0.5f;
                        Vector3 n = plane.normal * Mathf.Sign(plane.GetDistanceToPoint(at) == 0f ? 1f : plane.GetDistanceToPoint(at));
                        Vector3 up = Vector3.ProjectOnPlane(Vector3.up, n).normalized;
                        float moved = Vector3.Dot(at - twoLast[side], up);
                        twoLast[side] = at;
                        if (ray != null)
                        {
                            ray.transform.SetPositionAndRotation(at + n * 0.08f, Quaternion.LookRotation(-n, up));
                            ray.uiPressInput.QueueManualState(false, 0f);
                            pinched[side] = false;
                            ray.uiScrollInput.manualValue = new Vector2(0f, -moved / twoScale[side]);
                            if (!ray.gameObject.activeSelf) ray.gameObject.SetActive(true);
                        }
                        looks[side]?.Frame(false, default, default, false, default, default, default, 0f, false, dt);
                        continue;
                    }
                }

                if (poke != null)
                {
                    if (tip) poke.transform.position = tipAt;
                    if (poke.gameObject.activeSelf != tip) poke.gameObject.SetActive(tip);
                }
                if (ray == null) continue;
                ray.uiScrollInput.manualValue = Vector2.zero;
                Vector3 from = default, dir = default;
                bool aimOk = counts && Pointer(hands, left, out from, out dir);
                if (!aimOk && counts && aimTracked[side].ReadValue<float>() > 0.5f)
                {
                    var space = Space;
                    dir = space.rotation * aimRot[side].ReadValue<Quaternion>() * Vector3.forward;
                    if (!hands.JointInScene(left, XRHandJointID.Palm, out from)) from = space.TransformPoint(aimPos[side].ReadValue<Vector3>());
                    aimOk = true;
                }
                float p = 0f, gap = -1f;
                bool runtime = false;
                if (counts)
                {
                    p = pinch[side].ReadValue<float>();
                    runtime = indexPinch[side].ReadValue<float>() > 0.5f;
                    if (hands.JointInScene(left, XRHandJointID.ThumbTip, out Vector3 thumb) && hands.JointInScene(left, XRHandJointID.IndexTip, out Vector3 index))
                    {
                        gap = Vector3.Distance(thumb, index);
                        pinchAt[side] = (thumb + index) * 0.5f;
                        pinchKnown[side] = true;
                    }
                    else pinchKnown[side] = false;
                }
                else pinchKnown[side] = false;
                wasPinched[side] = pinched[side];
                bool nowPinched = counts && HeadsetMenuPanel.PinchState(pinched[side], p, runtime, gap);
                Vector3 live = default;
                float progress = progressNow[side];
                if (aimOk)
                {
                    if (!hands.JointInScene(left, XRHandJointID.Palm, out Vector3 palmAt)) palmAt = from;
                    from = rayFrom[side].Next(from, dt);
                    dir = rayDir[side].Next(dir, dt).normalized;
                    live = from;
                    int o = 1 - side;
                    bool otherLocks = onUiWas[side] && !onUiWas[o] && carriedBy != o && closingNow[o];
                    if (otherLocks) progress = Mathf.Max(progress, progressNow[o]);
                    holds[side].Next(Time.unscaledTime, ref from, ref dir, palmAt, pinched[side] || closingNow[side] || otherLocks);
                    ray.transform.SetPositionAndRotation(from, Quaternion.LookRotation(dir, Vector3.up));
                    rayFromNow[side] = from;
                    rayDirNow[side] = dir;
                }
                else
                {
                    rayFrom[side].Reset();
                    rayDir[side].Reset();
                    holds[side].Reset();
                }
                if (nowPinched && !pinched[side]) Debug.Log($"[PanelHands] The {(left ? "left" : "right")} hand pinched.");
                pinched[side] = nowPinched;
                rayOk[side] = aimOk;
                if (ray.gameObject.activeSelf != aimOk) ray.gameObject.SetActive(aimOk);
                var look = looks[side];
                if (look != null)
                {
                    bool showing = aimOk && carriedBy != side;
                    bool onTarget = showing && ray.TryGetCurrentUIRaycastResult(out UnityEngine.EventSystems.RaycastResult r) && r.gameObject != null;
                    Vector3 hitAt = default, normal = default;
                    if (onTarget && ray.TryGetCurrentUIRaycastResult(out UnityEngine.EventSystems.RaycastResult hit))
                    {
                        var eyeNow = Camera.main;
                        float ring = PointerLook.CursorRadius(eyeNow != null ? Vector3.Distance(eyeNow.transform.position, hit.worldPosition) : 1f);
                        hitAt = NearestInside(hit.gameObject.transform as RectTransform, hit.worldPosition, ring);
                        normal = hit.worldNormal;
                    }
                    var eye = Camera.main;
                    look.Frame(showing, live, dir, onTarget, hitAt, normal, eye != null ? eye.transform.position : live, progress, holds[side].Held, dt);
                }
            }
            ClicksAndCarry();
        }

        public PointerLook Look(int side) => looks[side];

        // Where the cursor goes for a hit on a UI element
        public static Vector3 NearestInside(RectTransform rt, Vector3 at, float ringRadius = 0f)
        {
            if (rt == null) return at;
            Vector3 local = rt.InverseTransformPoint(at);
            float unit = Mathf.Max(1e-6f, rt.lossyScale.x);
            Vector2 p = PointerLook.SnapInside(new Vector2(local.x, local.y), rt.rect, ringRadius / unit);
            return rt.TransformPoint(new Vector3(p.x, p.y, local.z));
        }

        // The hand's pointer
        bool Pointer(QuestHands hands, bool left, out Vector3 from, out Vector3 dir)
        {
            from = dir = default;
            var eye = Camera.main;
            return eye != null && hands.JointInScene(left, XRHandJointID.IndexProximal, out Vector3 knuckle)
                   && hands.JointInScene(left, XRHandJointID.IndexTip, out Vector3 fingerTip)
                   && HandGestures.ShoulderRay(HandGestures.Shoulder(eye.transform.position, eye.transform.forward, left), knuckle, fingerTip, out from, out dir);
        }

        // the two-hand click and carrying a panel

        public const float FindPanelsSeconds = 1f, TurnSeconds = 0.15f;

        readonly bool[] wasPinched = new bool[2], pinchKnown = new bool[2], rayOk = new bool[2], pressDown = new bool[2];
        readonly Vector3[] pinchAt = new Vector3[2], rayFromNow = new Vector3[2], rayDirNow = new Vector3[2];
        PanelHandle[] panels = new PanelHandle[0];
        float findPanelsAt;
        PanelHandle carried;
        int carriedBy = -1;
        bool carriedByHand;
        Vector3 carryGrabLocal, carryPointStart, carryFollowStart;
        float carryReach;

        // One frame of carrying a panel
        public static Pose CarryStep(Pose bar, Vector3 grabLocal, Vector3 target, Quaternion facing, float dt)
        {
            float k = 1f - Mathf.Exp(-Mathf.Clamp(dt, 0f, 0.1f) / TurnSeconds);
            Quaternion turn = Quaternion.Slerp(bar.rotation, facing, k);
            return new Pose(target - turn * grabLocal, turn);
        }

        public int CarryingHand => carriedBy;
        public int ClickedByOther { get; private set; } = -1;

        bool OnUi(int side)
        {
            var ray = rays[side];
            if (ray == null || !rayOk[side] || !ray.gameObject.activeSelf) return false;
            return ray.TryGetCurrentUIRaycastResult(out UnityEngine.EventSystems.RaycastResult hit) && hit.gameObject != null;
        }

        // A panel's face
        static bool Face(PanelHandle h, out Vector3 centre, out Vector3 right, out Vector3 up, out Vector2 half)
        {
            centre = right = up = default;
            half = default;
            var canvas = h != null ? h.GetComponentInChildren<Canvas>() : null;
            if (canvas == null || !(canvas.transform is RectTransform rt) || !canvas.gameObject.activeInHierarchy) return false;
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            centre = (corners[0] + corners[2]) * 0.5f;
            Vector3 across = corners[3] - corners[0], tall = corners[1] - corners[0];
            if (across.sqrMagnitude < 1e-6f || tall.sqrMagnitude < 1e-6f) return false;
            right = across.normalized;
            up = tall.normalized;
            half = new Vector2(across.magnitude, tall.magnitude) * 0.5f;
            return true;
        }

        PanelHandle EdgeUnder(int side, out bool byHand, out float reach)
        {
            byHand = false;
            reach = 0f;
            foreach (var h in panels)
            {
                if (h == null || !Face(h, out Vector3 c, out Vector3 r, out Vector3 u, out Vector2 half)) continue;
                if (pinchKnown[side] && HandGestures.InEdgeBand(pinchAt[side], c, r, u, half)) { byHand = true; return h; }
                if (rayOk[side] && HandGestures.RayOnEdge(rayFromNow[side], rayDirNow[side], c, r, u, half, out reach)) return h;
            }
            return null;
        }

        bool CarryPoint(int side, out Vector3 at)
        {
            at = default;
            if (carriedByHand)
            {
                at = pinchAt[side];
                return pinchKnown[side];
            }
            var hands = QuestHands.Instance;
            if (hands == null || !Pointer(hands, side == 1, out Vector3 from, out Vector3 dir)) return false;
            at = from + dir * carryReach;
            return true;
        }

        // Hand mode's larger hit areas
        public const float HitDegrees = 0.8f;
        readonly Dictionary<Graphic, Vector4> padded = new Dictionary<Graphic, Vector4>();
        bool padOn;

        // Grows or restores the hit areas of the buttons on these panels
        public void PadHitAreas(bool on, IEnumerable<PanelHandle> panelsNow)
        {
            if (!on)
            {
                foreach (var kv in padded) if (kv.Key != null) kv.Key.raycastPadding = kv.Value;
                padded.Clear();
                return;
            }
            var eye = Camera.main;
            foreach (var h in panelsNow)
            {
                if (h == null || !Face(h, out Vector3 centre, out _, out _, out _)) continue;
                float reach = (eye != null ? Vector3.Distance(eye.transform.position, centre) : 1f) * Mathf.Tan(HitDegrees * Mathf.Deg2Rad);
                foreach (var s in h.GetComponentsInChildren<Selectable>(true))
                {
                    var g = s.targetGraphic;
                    if (g == null) continue;
                    if (!padded.TryGetValue(g, out Vector4 own)) padded[g] = own = g.raycastPadding;
                    float unit = g.canvas != null ? Mathf.Max(1e-6f, g.canvas.transform.lossyScale.x) : 0.001f;
                    float pad = reach / unit;
                    g.raycastPadding = own - new Vector4(pad, pad, pad, pad);     // negative padding
                }
            }
        }

        void ClicksAndCarry()
        {
            bool found = false;
            if (Time.unscaledTime >= findPanelsAt)
            {
                findPanelsAt = Time.unscaledTime + FindPanelsSeconds;
                panels = FindObjectsByType<PanelHandle>(FindObjectsSortMode.None);
                found = true;
            }
            bool pad = HandsAllowed && (rayOk[0] || rayOk[1]);
            if (pad != padOn || pad && found) PadHitAreas(pad, panels);
            padOn = pad;
            if (carriedBy >= 0)
            {
                if (!pinched[carriedBy] || carried == null)
                {
                    if (carried != null) carried.LetGo();
                    Debug.Log("[PanelHands] The panel is let go.");
                    carried = null;
                    carriedBy = -1;
                }
                else if (CarryPoint(carriedBy, out Vector3 at))
                {
                    var t = carried.transform;
                    var eye = Camera.main;
                    Quaternion facing = eye != null ? carried.FacingNow(eye.transform.position, eye.transform.forward) : t.rotation;
                    var p = CarryStep(new Pose(t.position, t.rotation), carryGrabLocal, carryPointStart + (at - carryFollowStart), facing, Time.unscaledDeltaTime);
                    t.SetPositionAndRotation(p.position, p.rotation);
                }
            }
            for (int side = 0; side < 2 && carriedBy < 0; side++)
            {
                if (!pinched[side] || wasPinched[side]) continue;
                var h = EdgeUnder(side, out bool byHand, out float reach);
                if (h == null) continue;
                carried = h;
                carriedBy = side;
                carriedByHand = byHand;
                carryReach = reach;
                carryPointStart = byHand ? pinchAt[side] : rayFromNow[side] + rayDirNow[side] * reach;
                carryGrabLocal = Quaternion.Inverse(h.transform.rotation) * (carryPointStart - h.transform.position);
                if (!CarryPoint(side, out carryFollowStart)) carryFollowStart = carryPointStart;
                Debug.Log($"[PanelHands] The {(side == 1 ? "left" : "right")} {(byHand ? "hand" : "hand's ray")} moves the panel by its edge.");
            }
            ClickedByOther = -1;
            bool[] onUi = { OnUi(0), OnUi(1) };
            onUiWas[0] = onUi[0];
            onUiWas[1] = onUi[1];
            for (int side = 0; side < 2; side++)
            {
                var ray = rays[side];
                if (ray == null) continue;
                int o = 1 - side;
                bool carrying = carriedBy == side;
                bool own = pinched[side] && !carrying;
                bool byOther = !own && HandGestures.OtherHandClicks(onUi[side], pinched[o], wasPinched[o], pressDown[side], onUi[o], carriedBy == o || (pinchKnown[o] && EdgeOf(o)));
                bool press = (own || byOther) && rayOk[side];
                if (byOther)
                {
                    ClickedByOther = side;
                    if (!pressDown[side]) Debug.Log($"[PanelHands] The {(side == 1 ? "left" : "right")} hand's ray is clicked by the other hand's pinch.");
                }
                if (press && !pressDown[side]) looks[side]?.Pulse();
                pressDown[side] = press;
                ray.uiPressInput.QueueManualState(press, press ? 1f : 0f);
            }
        }

        bool EdgeOf(int side)
        {
            foreach (var h in panels)
                if (h != null && Face(h, out Vector3 c, out Vector3 r, out Vector3 u, out Vector2 half) && HandGestures.InEdgeBand(pinchAt[side], c, r, u, half)) return true;
            return false;
        }
    }
}
