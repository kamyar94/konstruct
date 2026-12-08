using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;

namespace XRE.GroupProject
{
    // Lets the wands' rays drag, turn and stretch a figure platform
    public sealed class PlatformInteractable : XRBaseInteractable
    {
        public FigurePlatform Platform;

        public const float KeyTurnSpeed = 90f;
        // The mouse wheel with Shift
        public const float WheelSizeStep = 1.1f, StickSizePerSecond = 1.6f;
        public const float SnapPulse = 0.25f, SnapPulseSeconds = 0.025f, SnapPulseGap = 0.07f;

        readonly List<XRBaseInputInteractor> triggerHolders = new List<XRBaseInputInteractor>();
        readonly List<IXRInteractor> holders = new List<IXRInteractor>();
        int seenTicks;
        bool stretching;
        float secondPulseAt = -1f;
        readonly List<IXRInteractor> secondPulseTo = new List<IXRInteractor>();

        protected override void Awake()
        {
            base.Awake();
            selectMode = InteractableSelectMode.Multiple;
        }

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            if (Platform == null || !TryRay(args.interactorObject, out var ray)) return;
            if (Platform.Press(args.interactorObject, ray)) Pulse(args.interactorObject, UiSound.ClickPulse, UiSound.ClickPulseSeconds);
        }

        protected override void OnSelectExited(SelectExitEventArgs args)
        {
            base.OnSelectExited(args);
            if (Platform != null) Platform.Release(args.interactorObject);
        }

        public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase updatePhase)
        {
            base.ProcessInteractable(updatePhase);
            if (updatePhase != XRInteractionUpdateOrder.UpdatePhase.Dynamic || Platform == null) return;
            foreach (var who in interactorsHovering)
            {
                if (!TryRay(who, out var ray)) continue;
                Platform.Hover(Platform.Hit(ray, out var part, out _) ? part : Platform.TabShown ? PlatformPart.GuideTab : PlatformPart.Disc);
                var screen = PcInput.For(who);
                if (screen != null)
                {
                    float wheel = screen.Turn;
                    if (screen.Kind == PointerKind.Mouse && ShiftHeld)
                    {
                        if (Mathf.Abs(wheel) > 0.01f) Platform.SizeBy(Mathf.Pow(WheelSizeStep, -wheel / PcInputRig.WheelDegrees));
                        wheel = 0f;
                    }
                    if (screen.Kind == PointerKind.Gamepad)
                    {
                        float stick = StickSize();
                        if (Mathf.Abs(stick) > 0.2f) Platform.SizeBy(Mathf.Pow(StickSizePerSecond, stick * Time.unscaledDeltaTime));
                    }
                    float turn = wheel + PcInput.Turn * KeyTurnSpeed * Time.unscaledDeltaTime;
                    if (Mathf.Abs(turn) > 0.01f) Platform.TurnBy(turn);
                    if (PcInput.ResetPressed) Platform.ResetToHome();
                    continue;
                }
                if (who is XRBaseInputInteractor input && !input.hasSelection && !triggerHolders.Contains(input) &&
                    input.activateInput != null && input.activateInput.ReadWasPerformedThisFrame() &&
                    (Platform.Press(input, ray) || interactorsSelecting.Count > 0 || triggerHolders.Count > 0))
                {
                    triggerHolders.Add(input);
                    Pulse(input, UiSound.ClickPulse, UiSound.ClickPulseSeconds);
                }
            }
            for (int i = triggerHolders.Count - 1; i >= 0; i--)
            {
                var input = triggerHolders[i];
                bool held = input != null && input.isActiveAndEnabled && input.activateInput != null && input.activateInput.ReadIsPerformed();
                if (held) continue;
                triggerHolders.RemoveAt(i);
                Platform.Release(input);
            }
            holders.Clear();
            foreach (var who in interactorsSelecting) if (!holders.Contains(who)) holders.Add(who);
            foreach (var input in triggerHolders) if (!holders.Contains(input)) holders.Add(input);
            if (stretching && holders.Count < 2)
            {
                stretching = false;
                Platform.EndStretch();
            }
            if (!stretching && holders.Count >= 2 && Platform.BeginStretch(holders[0], holders[1], Hand(holders[0]), Hand(holders[1])))
                stretching = true;
            if (stretching) Platform.Stretch(Hand(holders[0]), Hand(holders[1]));
            else
                foreach (var who in holders)
                    if (TryRay(who, out var ray)) Platform.Drag(who, ray);
            PulseTicks();
        }

        void PulseTicks()
        {
            if (secondPulseAt >= 0f && Time.unscaledTime >= secondPulseAt)
            {
                foreach (var who in secondPulseTo) Pulse(who, SnapPulse, SnapPulseSeconds);
                secondPulseTo.Clear();
                secondPulseAt = -1f;
            }
            if (Platform.SizeTicks == seenTicks) return;
            seenTicks = Platform.SizeTicks;
            bool snap = Platform.LastTickSnapped;
            foreach (var who in holders)
            {
                if (snap) Pulse(who, SnapPulse, SnapPulseSeconds);
                else Pulse(who, UiSound.HoverPulse, UiSound.HoverPulseSeconds);
            }
            if (!snap || holders.Count == 0) return;
            secondPulseTo.Clear();
            secondPulseTo.AddRange(holders);
            secondPulseAt = Time.unscaledTime + SnapPulseGap;
        }

        // Where a hand is
        static Vector3 Hand(IXRInteractor who) => who != null && who.transform != null ? who.transform.position : Vector3.zero;

        static bool ShiftHeld
        {
            get
            {
                var k = Keyboard.current;
                return k != null && k.shiftKey.isPressed;
            }
        }

        static float StickSize()
        {
            var g = Gamepad.current;
            return g != null ? g.rightStick.ReadValue().y : 0f;
        }

        protected override void OnDisable()
        {
            foreach (var input in triggerHolders) if (Platform != null) Platform.Release(input);
            triggerHolders.Clear();
            if (stretching && Platform != null) Platform.EndStretch();
            stretching = false;
            base.OnDisable();
        }

        public static bool TryRay(IXRInteractor who, out Ray ray)
        {
            ray = default;
            if (who == null) return false;
            if (who is ICurveInteractionDataProvider curve && curve.curveOrigin != null)
            {
                ray = new Ray(curve.curveOrigin.position, curve.curveOrigin.forward);
                return true;
            }
            var t = who.transform;
            if (t == null) return false;
            ray = new Ray(t.position, t.forward);
            return true;
        }

        static void Pulse(object who, float amplitude, float seconds)
        {
            if (who is XRBaseInputInteractor input) input.SendHapticImpulse(amplitude, seconds);
        }
    }
}
