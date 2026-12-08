using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace XRE.GroupProject
{
    [DisallowMultipleComponent]
    public sealed class UiKnob : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        public const float Design = 120f, SweepFrom = 135f, Sweep = 270f, DegreesPerStep = 30f, ButtonSize = 56f, Gap = 8f;

        UiShapes dial;
        TMP_Text valueText, captionText;
        Button minus, plus;
        Func<int> get;
        Action<int> step;
        int min, max, drawn = int.MinValue;
        string unit = "°";
        bool interactable = true, drawnInteractable, hovered, drawnHover;
        XRBaseInputInteractor hoverHand;
        float dragAngle = float.NaN, dragTurn, padAngle = float.NaN, padTurn;
        XRBaseInputInteractor tickTo;
        float tickAt = -1f;
        static InputAction[] pads;

        // The whole knob with its buttons, its width
        public static float WidthFor(float dialSize, float buttonSize = ButtonSize) => 2f * (buttonSize + Gap) + dialSize;

        public RectTransform Root { get; private set; }
        public int Value => get != null ? get() : 0;
        public TMP_Text ValueText => valueText;

        // A knob at a place with a dial of dialSize
        public static UiKnob Build(Transform parent, string name, Vector2 at, float dialSize, string caption, int min, int max, Func<int> get, Action<int> step,
            float buttonSize = ButtonSize, UiVariant buttons = UiVariant.Secondary, float valueSize = 0f, string unit = "°")
        {
            float h = Mathf.Max(dialSize, buttonSize);
            bool small = buttonSize < ButtonSize;
            float glyph = small ? Mathf.Round(buttonSize * 0.5f) : UiKit.SizeButton, radius = small ? Mathf.Round(buttonSize * 0.28f) : UiKit.RadiusButton;
            var root = UiKit.Rect(parent, name, at, new Vector2(WidthFor(dialSize, buttonSize), h));
            var minusButton = UiKit.Button(root, "Minus", "–", new Vector2(0f, (h - buttonSize) / 2f), new Vector2(buttonSize, buttonSize), buttons, null, glyph, radius);
            var face = UiKit.Rect(root, "Dial", new Vector2(buttonSize + Gap, (h - dialSize) / 2f), new Vector2(dialSize, dialSize));
            var hit = face.gameObject.AddComponent<Image>();
            hit.sprite = UiSprites.Circle;
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = true;
            var knob = face.gameObject.AddComponent<UiKnob>();
            knob.Root = root;
            knob.get = get;
            knob.step = step;
            knob.min = min;
            knob.max = max;
            knob.unit = unit ?? "";
            knob.dial = UiKit.Shapes(face, "Face", Vector2.zero, new Vector2(dialSize, dialSize));
            knob.dial.Design = new Vector2(Design, Design);
            float k = dialSize / Design;
            bool withCaption = !string.IsNullOrEmpty(caption);
            if (valueSize <= 0f) valueSize = Mathf.Max(UiKit.MinTextSize, 30f * k);
            knob.valueText = UiKit.OneLine(face, "Value", "", new Vector2(0f, withCaption ? 34f * k : 0f), new Vector2(dialSize, withCaption ? 40f * k : dialSize),
                valueSize, UiKit.Text, true, TextAlignmentOptions.Center);
            if (withCaption)
                knob.captionText = UiKit.OneLine(root, "Caption", caption, new Vector2(buttonSize + Gap - 20f, h + 4f), new Vector2(dialSize + 40f, 28f),
                    UiKit.SizeCaption, UiKit.Muted, false, TextAlignmentOptions.Center);
            var plusButton = UiKit.Button(root, "Plus", "+", new Vector2(buttonSize + Gap + dialSize + Gap, (h - buttonSize) / 2f), new Vector2(buttonSize, buttonSize), buttons, null, glyph, radius);
            if (small)
                foreach (var b in new[] { minusButton, plusButton }) b.GetComponent<UiSkin>().Text.margin = Vector4.zero;
            minusButton.gameObject.AddComponent<UiKnobStep>().Init(knob, -1);
            plusButton.gameObject.AddComponent<UiKnobStep>().Init(knob, 1);
            knob.minus = minusButton;
            knob.plus = plusButton;
            knob.Refresh();
            return knob;
        }

        public bool Interactable
        {
            get => interactable;
            set
            {
                if (interactable == value) return;
                interactable = value;
                if (minus != null) minus.interactable = value;
                if (plus != null) plus.interactable = value;
                Refresh();
            }
        }

        public void Refresh()
        {
            int v = Value;
            if (v == drawn && interactable == drawnInteractable && hovered == drawnHover) return;
            drawn = v;
            drawnInteractable = interactable;
            drawnHover = hovered;
            var c = new Vector2(Design / 2f, Design / 2f);
            float f = max > min ? Mathf.Clamp01((v - min) / (float)(max - min)) : 0f;
            dial.Clear();
            dial.Disc(c, Design / 2f - 1f, UiKit.Surface2);
            dial.Ring(c, Design / 2f - 2f, 4f, hovered && interactable ? UiKit.Accent : UiKit.LineStrong);
            dial.Arc(c, Design / 2f - 14f, SweepFrom, SweepFrom + Sweep, 8f, UiKit.Surface3);
            if (f > 0.001f) dial.Arc(c, Design / 2f - 14f, SweepFrom, SweepFrom + Sweep * f, 8f, interactable ? UiKit.Accent : UiKit.Faint);
            dial.Commit();
            valueText.text = v + unit;
            valueText.color = interactable ? UiKit.Text : UiKit.Muted;
            if (captionText != null) captionText.color = interactable ? UiKit.Muted : UiKit.Faint;
        }

        // A turn by one step from the knob itself
        void Turn(int steps, XRBaseInputInteractor hand) => StepBy(steps, hand, true);

        // A step from the "–" or "+" button, which gives its own click
        public void StepFromButton(int steps, PointerEventData e) => StepBy(steps, SnapTick.HandOf(e), false);

        void StepBy(int steps, XRBaseInputInteractor hand, bool tick)
        {
            if (!interactable || steps == 0 || step == null) return;
            int before = Value;
            step(steps);
            int after = Value;
            if (after == before) return;
            if (tick)
            {
                UiSound.Click(null);
                SnapTick.Pulse(hand, UiSound.HoverPulse, UiSound.HoverPulseSeconds);
            }
            if (after == min || after == max)
            {
                SnapTick.Pulse(hand, SnapTick.Amplitude, SnapTick.Seconds);
                tickTo = hand;
                tickAt = Time.unscaledTime + SnapTick.Gap;
            }
            Refresh();
        }

        public void OnPointerEnter(PointerEventData e)
        {
            hovered = true;
            hoverHand = SnapTick.HandOf(e);
            if (interactable) UiSound.Hover(e);
            Refresh();
        }

        public void OnPointerExit(PointerEventData e)
        {
            hovered = false;
            hoverHand = null;
            padAngle = float.NaN;
            padTurn = 0f;
            Refresh();
        }

        public void OnBeginDrag(PointerEventData e)
        {
            dragAngle = AngleAt(e);
            dragTurn = 0f;
        }

        public void OnDrag(PointerEventData e)
        {
            float a = AngleAt(e);
            if (float.IsNaN(a)) return;
            if (!float.IsNaN(dragAngle)) dragTurn += -Mathf.DeltaAngle(dragAngle, a);
            dragAngle = a;
            dragTurn = Spend(dragTurn, SnapTick.HandOf(e));
        }

        public void OnEndDrag(PointerEventData e)
        {
            dragAngle = float.NaN;
            dragTurn = 0f;
        }

        public void OnScroll(PointerEventData e)
        {
            float d = e.scrollDelta.y;
            if (Mathf.Abs(d) > 0.01f) Turn(d > 0f ? 1 : -1, SnapTick.HandOf(e));
        }

        // Whole steps out of a turn in degrees
        float Spend(float turn, XRBaseInputInteractor hand)
        {
            while (turn >= DegreesPerStep)
            {
                Turn(1, hand);
                turn -= DegreesPerStep;
            }
            while (turn <= -DegreesPerStep)
            {
                Turn(-1, hand);
                turn += DegreesPerStep;
            }
            return turn;
        }

        float AngleAt(PointerEventData e)
        {
            var rt = (RectTransform)transform;
            var cam = e.pressEventCamera != null ? e.pressEventCamera : e.enterEventCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, cam, out var local)) return float.NaN;
            Vector2 d = local - rt.rect.center;
            if (d.magnitude < rt.rect.width * 0.08f) return float.NaN;
            return Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        }

        void Update()
        {
            if (tickAt >= 0f && Time.unscaledTime >= tickAt)
            {
                SnapTick.Pulse(tickTo, SnapTick.Amplitude, SnapTick.Seconds);
                tickAt = -1f;
            }
            if (get != null && Value != drawn) Refresh();
            Swipe();
        }

        void Swipe()
        {
            if (!hovered || hoverHand == null || !interactable)
            {
                padAngle = float.NaN;
                return;
            }
            var pad = Pad(hoverHand.handedness == InteractorHandedness.Left ? 0 : 1);
            Vector2 v = pad != null ? pad.ReadValue<Vector2>() : Vector2.zero;
            if (v.magnitude < 0.3f)
            {
                padAngle = float.NaN;
                padTurn = 0f;
                return;
            }
            float a = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
            if (!float.IsNaN(padAngle)) padTurn += -Mathf.DeltaAngle(padAngle, a);
            padAngle = a;
            padTurn = Spend(padTurn, hoverHand);
        }

        static InputAction Pad(int hand)
        {
            if (pads == null)
            {
                pads = new InputAction[2];
                for (int i = 0; i < 2; i++)
                {
                    pads[i] = new InputAction(binding: $"<XRController>{(i == 0 ? "{LeftHand}" : "{RightHand}")}/{{Primary2DAxis}}");
                    pads[i].Enable();
                }
            }
            return pads[hand];
        }

        void OnDisable()
        {
            hovered = false;
            hoverHand = null;
            dragAngle = padAngle = float.NaN;
        }
    }

    // A "–" or "+" button of a knob
    [DisallowMultipleComponent]
    public sealed class UiKnobStep : MonoBehaviour, IPointerClickHandler
    {
        UiKnob knob;
        int steps;

        public void Init(UiKnob k, int s)
        {
            knob = k;
            steps = s;
        }

        public void OnPointerClick(PointerEventData e)
        {
            var b = GetComponent<Button>();
            if (knob != null && (b == null || b.interactable)) knob.StepFromButton(steps, e);
        }
    }

    [DisallowMultipleComponent]
    public sealed class SnapTick : MonoBehaviour, IPointerClickHandler
    {
        public const float Amplitude = 0.25f, Seconds = 0.025f, Gap = 0.07f;

        XRBaseInputInteractor second;
        float secondAt = -1f;

        public void OnPointerClick(PointerEventData e)
        {
            var b = GetComponent<Button>();
            if (b != null && !b.interactable) return;
            var hand = HandOf(e);
            Pulse(hand, Amplitude, Seconds);
            second = hand;
            secondAt = Time.unscaledTime + Gap;
        }

        void Update()
        {
            if (secondAt < 0f || Time.unscaledTime < secondAt) return;
            Pulse(second, Amplitude, Seconds);
            secondAt = -1f;
        }

        public static XRBaseInputInteractor HandOf(PointerEventData e) =>
            e is TrackedDeviceEventData t ? t.interactor as XRBaseInputInteractor : null;

        public static void Pulse(XRBaseInputInteractor hand, float amplitude, float seconds)
        {
            if (hand != null) hand.SendHapticImpulse(amplitude, seconds);
        }
    }
}
