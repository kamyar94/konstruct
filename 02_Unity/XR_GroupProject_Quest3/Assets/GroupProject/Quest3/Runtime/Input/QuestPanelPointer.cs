using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.OpenXR.Input;

namespace XRE.GroupProject.Quest3
{
    // The panel with a Quest controller
    [DefaultExecutionOrder(-30)]
    public sealed class QuestPanelPointer : MonoBehaviour
    {
        [SerializeField] Transform leftController, rightController;
        [Tooltip("The side whose ray is on at the start.")]
        [SerializeField] bool startRight = true;

        public static QuestPanelPointer Instance { get; private set; }
        // B or Y pressed
        public static event Action BackPressed;

        // The side whose ray is on
        public bool RightActive { get; private set; }

        public bool Paused
        {
            get => paused;
            set { paused = value; Use(RightActive); }
        }
        bool paused;

        InputAction leftTrigger, rightTrigger, leftBack, rightBack, leftHaptic, rightHaptic, leftStick, rightStick, leftPull, rightPull;
        // The controllers' cursors on the training panels
        readonly PointerLook[] cursors = new PointerLook[2];             // [0] right, [1] left
        readonly List<MonoBehaviour> leftRays = new List<MonoBehaviour>(), rightRays = new List<MonoBehaviour>();

        public void Setup(Transform left, Transform right)
        {
            leftController = left;
            rightController = right;
        }

        void Awake()
        {
            Instance = this;
            leftTrigger = Button("<XRController>{LeftHand}/triggerPressed");
            rightTrigger = Button("<XRController>{RightHand}/triggerPressed");
            leftBack = Button("<XRController>{LeftHand}/secondaryButton");
            rightBack = Button("<XRController>{RightHand}/secondaryButton");
            leftHaptic = new InputAction(type: InputActionType.PassThrough, binding: "<XRController>{LeftHand}/{Haptic}");
            rightHaptic = new InputAction(type: InputActionType.PassThrough, binding: "<XRController>{RightHand}/{Haptic}");
            leftHaptic.Enable();
            rightHaptic.Enable();
            leftStick = new InputAction(type: InputActionType.Value, binding: "<XRController>{LeftHand}/{Primary2DAxis}");
            rightStick = new InputAction(type: InputActionType.Value, binding: "<XRController>{RightHand}/{Primary2DAxis}");
            leftStick.Enable();
            rightStick.Enable();
            leftPull = new InputAction(type: InputActionType.Value, binding: "<XRController>{LeftHand}/trigger");
            rightPull = new InputAction(type: InputActionType.Value, binding: "<XRController>{RightHand}/trigger");
            leftPull.Enable();
            rightPull.Enable();
        }

        static InputAction Button(string binding)
        {
            var a = new InputAction(type: InputActionType.Button, binding: binding);
            a.Enable();
            return a;
        }

        void Start()
        {
            FindRays();
            Use(startRight);
            for (int i = 0; i < 2; i++)
                cursors[i] ??= new PointerLook(transform, gameObject.layer, i == 0 ? "Right Controller Cursor" : "Left Controller Cursor", true, false);
        }

        // Finds each controller's pointing interactors and gives their UI scroll to the thumbstick
        public void FindRays()
        {
            Collect(leftController, leftRays);
            Collect(rightController, rightRays);
            foreach (var r in leftRays) ScrollByHand(r);
            foreach (var r in rightRays) ScrollByHand(r);
        }

        public const float StickDeadZone = 0.2f;

        // The scroll from a thumbstick's up-down
        public static float StickScroll(float y)
        {
            float a = Mathf.Abs(y);
            return a <= StickDeadZone ? 0f : Mathf.Sign(y) * Mathf.Min(1f, (a - StickDeadZone) / (1f - StickDeadZone));
        }

        static XRInputValueReader<Vector2> ScrollOf(MonoBehaviour r) =>
            r is XRRayInteractor ray ? ray.uiScrollInput : r is NearFarInteractor nf ? nf.uiScrollInput : null;

        static void ScrollByHand(MonoBehaviour r)
        {
            var scroll = ScrollOf(r);
            if (scroll == null) return;
            scroll.inputSourceMode = XRInputValueReader.InputSourceMode.ManualValue;
            scroll.manualValue = Vector2.zero;
        }

        // Each controller's stick to its own rays' UI scroll
        public void Scroll(Vector2 leftStickNow, Vector2 rightStickNow)
        {
            var left = new Vector2(0f, StickScroll(leftStickNow.y));
            var right = new Vector2(0f, StickScroll(rightStickNow.y));
            foreach (var r in leftRays) { var s = ScrollOf(r); if (s != null) s.manualValue = left; }
            foreach (var r in rightRays) { var s = ScrollOf(r); if (s != null) s.manualValue = right; }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (var a in new[] { leftTrigger, rightTrigger, leftBack, rightBack, leftHaptic, rightHaptic, leftStick, rightStick, leftPull, rightPull }) a?.Dispose();
            foreach (var c in cursors) c?.Destroy();
        }

        // The controller's pointing interactors
        static void Collect(Transform controller, List<MonoBehaviour> into)
        {
            into.Clear();
            if (controller == null) return;
            foreach (var i in controller.GetComponentsInChildren<NearFarInteractor>(true)) into.Add(i);
            foreach (var r in controller.GetComponentsInChildren<XRRayInteractor>(true))
                if (!r.gameObject.name.Contains("Teleport")) into.Add(r);
        }

        // Puts the ray on one side and off on the other
        public void Use(bool right)
        {
            RightActive = right;
            foreach (var r in leftRays) if (r != null) r.enabled = !paused && !right;
            foreach (var r in rightRays) if (r != null) r.enabled = !paused && right;
        }

        public const float BuzzAmplitude = 0.4f, BuzzSeconds = 0.03f;

        void Buzz(bool right)
        {
            try { OpenXRInput.SendHapticImpulse(right ? rightHaptic : leftHaptic, BuzzAmplitude, BuzzSeconds); }
            catch (Exception) { }
        }

        // Each controller's cursor where its ray lands on a panel, on the control's own shape
        void Cursors()
        {
            var eye = Camera.main;
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < 2; i++)
            {
                var c = cursors[i];
                if (c == null) continue;
                bool right = i == 0;
                var controller = right ? rightController : leftController;
                bool on = !paused && RightActive == right && controller != null && Landing(right ? rightRays : leftRays, out RaycastResult hit);
                if (!on || eye == null)
                {
                    c.Frame(false, default, default, false, default, default, default, 0f, false, dt);
                    continue;
                }
                Landing(right ? rightRays : leftRays, out hit);
                Vector3 at = QuestPanelHands.NearestInside(hit.gameObject.transform as RectTransform, hit.worldPosition,
                    PointerLook.CursorRadius(Vector3.Distance(eye.transform.position, hit.worldPosition)));
                float pull = (right ? rightPull : leftPull).ReadValue<float>();
                c.Frame(true, controller.position, controller.forward, true, at, hit.worldNormal, eye.transform.position,
                        pull / HeadsetMenuPanel.TriggerPress, false, dt);
            }
        }

        // Where the first of these rays that is on lands on a panel's UI
        static bool Landing(List<MonoBehaviour> rays, out RaycastResult hit)
        {
            hit = default;
            foreach (var r in rays)
            {
                if (r == null || !r.enabled) continue;
                bool got = r is XRRayInteractor ray ? ray.TryGetCurrentUIRaycastResult(out hit)
                    : r is NearFarInteractor nf && nf.TryGetCurrentUIRaycastResult(out hit);
                if (got && hit.gameObject != null) return true;
            }
            return false;
        }

        static bool OnPanel(List<MonoBehaviour> rays)
        {
            foreach (var r in rays)
            {
                if (r == null || !r.enabled) continue;
                RaycastResult hit = default;
                bool got = r is XRRayInteractor ray ? ray.TryGetCurrentUIRaycastResult(out hit)
                    : r is NearFarInteractor nf && nf.TryGetCurrentUIRaycastResult(out hit);
                if (got && hit.gameObject != null && hit.gameObject.GetComponentInParent<UnityEngine.UI.Selectable>() != null) return true;
            }
            return false;
        }

        void Update()
        {
            if (paused) { }
            else if (rightTrigger.WasPressedThisFrame() && !RightActive) Use(true);
            else if (leftTrigger.WasPressedThisFrame() && RightActive) Use(false);
            else if ((RightActive ? rightTrigger : leftTrigger).WasPressedThisFrame() && OnPanel(RightActive ? rightRays : leftRays))
            {
                Buzz(RightActive);
                cursors[RightActive ? 0 : 1]?.Pulse();
            }
            Cursors();
            Scroll(paused ? Vector2.zero : leftStick.ReadValue<Vector2>(), paused ? Vector2.zero : rightStick.ReadValue<Vector2>());
            if (leftBack.WasPressedThisFrame() || rightBack.WasPressedThisFrame())
            {
                QuestSetup.AskBack();
                BackPressed?.Invoke();
            }
        }
    }
}
