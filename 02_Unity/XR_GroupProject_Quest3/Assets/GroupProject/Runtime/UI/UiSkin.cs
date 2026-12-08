using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // How a button looks in its variant and state, eased over 80 ms
    [DisallowMultipleComponent]
    public sealed class UiSkin : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        public struct Look
        {
            public Color Fill, Border, Label;
            public float BorderWidth;
            public float Alpha;

            public Look(Color fill, Color border, Color label, float width, float alpha = 1f)
            {
                Fill = fill;
                Border = border;
                Label = label;
                BorderWidth = width;
                Alpha = alpha;
            }

            public static Look Lerp(Look a, Look b, float t) => new Look(Color.Lerp(a.Fill, b.Fill, t), Color.Lerp(a.Border, b.Border, t),
                Color.Lerp(a.Label, b.Label, t), Mathf.Lerp(a.BorderWidth, b.BorderWidth, t), Mathf.Lerp(a.Alpha, b.Alpha, t));
        }

        public const float EaseSeconds = 0.08f, DisabledAlpha = 0.4f;
        static readonly Color Clear = new Color(0f, 0f, 0f, 0f), LinkOff = UiKit.Hex("#5D6B7A");

        UiVariant variant;
        Image outer, fill;
        TMP_Text label;
        float radius;
        Selectable selectable;
        CanvasGroup group;
        bool hover, down, ready, lastDisabled;
        float blend = 1f;
        Look from, to, shown;

        public Color Backing = UiKit.Surface;
        // Icons drawn in the label's colour
        public readonly List<Graphic> Tinted = new List<Graphic>();

        public UiVariant Variant
        {
            get => variant;
            set
            {
                if (variant == value) return;
                variant = value;
                Refresh(true);
            }
        }

        public bool Hovered => hover;
        public TMP_Text Text => label;
        public Look Shown => shown;

        public void Init(UiVariant v, Image outerImage, Image fillImage, TMP_Text labelText, float cornerRadius)
        {
            variant = v;
            outer = outerImage;
            fill = fillImage;
            label = labelText;
            radius = cornerRadius;
            selectable = GetComponent<Selectable>();
            ready = true;
            Refresh(true);
        }

        // The look of a variant in a state
        public static Look LookOf(UiVariant v, bool hover, bool pressed, bool disabled, Color backing)
        {
            var c = UiKit.Accent;
            switch (v)
            {
                case UiVariant.Primary:
                    if (disabled) return new Look(UiKit.Surface3, UiKit.Surface3, UiKit.Faint, 0f);
                    c = pressed ? UiKit.AccentPressed : hover ? UiKit.AccentHover : UiKit.Accent;
                    return new Look(c, c, UiKit.AccentInk, 0f);
                case UiVariant.Quiet:
                    return Dim(pressed ? new Look(UiKit.Inset, UiKit.LineStrong, UiKit.Text, 2f)
                        : hover ? new Look(UiKit.Surface3, UiKit.LineStrong, UiKit.Text, 2f)
                        : new Look(backing, UiKit.LineStrong, UiKit.Muted, 2f), disabled);
                case UiVariant.QuietDanger:
                    return Dim(pressed ? new Look(UiKit.Inset, UiKit.HighBorder, UiKit.High, 2f)
                        : hover ? new Look(UiKit.HighFill, UiKit.HighBorder, UiKit.High, 2f)
                        : new Look(backing, UiKit.HighBorder, UiKit.High, 2f), disabled);
                case UiVariant.Chosen:
                    return Dim(pressed ? new Look(UiKit.Inset, UiKit.Accent, UiKit.Text, 2f)
                        : hover ? new Look(UiKit.SurfaceHover, UiKit.Accent, UiKit.Text, 2f)
                        : new Look(UiKit.AccentSoft, UiKit.Accent, UiKit.Text, 2f), disabled);
                case UiVariant.ChosenOff:
                    return new Look(UiKit.Surface3, UiKit.Surface3, UiKit.Muted, 0f);
                case UiVariant.Row:
                    return Dim(pressed ? new Look(UiKit.Inset, UiKit.Accent, UiKit.Text, 2f)
                        : hover ? new Look(UiKit.Surface2, UiKit.Accent, UiKit.Text, 2f)
                        : new Look(UiKit.Surface2, UiKit.Surface2, UiKit.Text, 0f), disabled);
                case UiVariant.Tile:
                    return Dim(pressed ? new Look(UiKit.Inset, UiKit.Accent, UiKit.Text, 3f)
                        : hover ? new Look(UiKit.SurfaceHover, UiKit.Accent, UiKit.Text, 3f)
                        : new Look(UiKit.Surface2, UiKit.Line, UiKit.Text, 2f), disabled);
                case UiVariant.Segment:
                    return Dim(pressed ? new Look(UiKit.Surface3, UiKit.Surface3, UiKit.Text, 0f)
                        : hover ? new Look(UiKit.SurfaceHover, UiKit.SurfaceHover, UiKit.Text, 0f)
                        : new Look(UiKit.Inset, UiKit.Inset, UiKit.Muted, 0f), disabled);
                case UiVariant.Switch:
                    return Dim(pressed ? new Look(UiKit.Surface3, UiKit.Surface3, UiKit.Text, 0f)
                        : hover ? new Look(UiKit.SurfaceHover, UiKit.SurfaceHover, UiKit.Text, 0f)
                        : new Look(UiKit.Surface2, UiKit.Surface2, UiKit.Muted, 0f), disabled);
                case UiVariant.SwitchOn:
                    return Dim(pressed ? new Look(UiKit.Inset, UiKit.LineStrong, UiKit.Text, 1f)
                        : new Look(UiKit.Surface3, UiKit.LineStrong, UiKit.Text, 1f), disabled);
                case UiVariant.MenuSecondary:
                    return Dim(pressed ? new Look(UiKit.Inset, UiKit.LineStrong, UiKit.Text, 1f)
                        : hover ? new Look(UiKit.SurfaceHover, UiKit.LineStrong, UiKit.Text, 1f)
                        : new Look(UiKit.Surface3, UiKit.LineStrong, UiKit.Text, 1f), disabled);
                case UiVariant.Link:
                    if (disabled) return new Look(Clear, Clear, LinkOff, 0f);
                    return Dim(pressed ? new Look(Clear, Clear, UiKit.Accent, 0f)
                        : hover ? new Look(Clear, Clear, UiKit.Text, 0f)
                        : new Look(Clear, Clear, UiKit.AccentHover, 0f), disabled);
                case UiVariant.LinkDanger:
                    if (disabled) return new Look(Clear, Clear, LinkOff, 0f);
                    return pressed ? new Look(UiKit.HighFill, UiKit.HighFill, UiKit.High, 0f)
                        : hover ? new Look(UiKit.HighFill, UiKit.HighFill, UiKit.High, 0f)
                        : new Look(Clear, Clear, UiKit.High, 0f);
                case UiVariant.Picked:
                    return Dim(pressed ? new Look(UiKit.Inset, UiKit.Accent, UiKit.Text, 1f)
                        : new Look(UiKit.AccentSoft, UiKit.Accent, UiKit.Text, 1f), disabled);
                default:
                    return Dim(pressed ? new Look(UiKit.Inset, UiKit.Inset, UiKit.Text, 0f)
                        : hover ? new Look(UiKit.SurfaceHover, UiKit.Accent, UiKit.Text, 2f)
                        : new Look(UiKit.Surface3, UiKit.Surface3, UiKit.Text, 0f), disabled);
            }
        }

        static Look Dim(Look l, bool disabled)
        {
            if (disabled) l.Alpha = DisabledAlpha;
            return l;
        }

        bool Disabled => selectable != null && !selectable.IsInteractable();

        void OnEnable()
        {
            hover = down = false;
            if (ready) Refresh(true);
        }

        void OnDisable()
        {
            hover = down = false;
        }

        void Update()
        {
            if (!ready) return;
            bool disabled = Disabled;
            if (disabled != lastDisabled)
            {
                if (disabled) hover = down = false;
                Refresh(false);
            }
            if (blend >= 1f) return;
            blend = UiFade.Motion ? Mathf.Min(1f, blend + Time.unscaledDeltaTime / EaseSeconds) : 1f;
            Apply(blend >= 1f ? to : Look.Lerp(from, to, blend));
        }

        public void Refresh(bool instant)
        {
            if (!ready) return;
            lastDisabled = Disabled;
            to = LookOf(variant, hover, down, lastDisabled, Backing);
            from = shown;
            Ink(variant == UiVariant.Primary && !lastDisabled);
            blend = instant || !UiFade.Motion ? 1f : 0f;
            Apply(blend >= 1f ? to : from);
        }

        void Ink(bool on)
        {
            if (label == null || label.font == null) return;
            var want = on ? UiKit.InkMaterial : null;
            if (want == null) want = label.font.material;
            if (want != null && label.fontSharedMaterial != want) label.fontSharedMaterial = want;
        }

        void Apply(Look l)
        {
            shown = l;
            outer.color = l.BorderWidth > 0f ? l.Border : l.Fill;
            fill.color = l.Fill;
            var rt = fill.rectTransform;
            float w = l.BorderWidth;
            if (rt.offsetMin.x != w)
            {
                rt.offsetMin = new Vector2(w, w);
                rt.offsetMax = new Vector2(-w, -w);
                fill.pixelsPerUnitMultiplier = UiSprites.MultiplierFor(Mathf.Max(1f, radius - w));
            }
            if (label != null) label.color = l.Label;
            foreach (var g in Tinted) if (g != null) g.color = l.Label;
            if (l.Alpha < 0.999f && group == null) group = gameObject.AddComponent<CanvasGroup>();
            if (group != null) group.alpha = l.Alpha;
        }

        public void OnPointerEnter(PointerEventData e)
        {
            if (Disabled) return;
            hover = true;
            Refresh(false);
            UiSound.Hover(e);
        }

        public void OnPointerExit(PointerEventData e)
        {
            hover = down = false;
            Refresh(false);
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (Disabled) return;
            down = true;
            Refresh(false);
        }

        public void OnPointerUp(PointerEventData e)
        {
            down = false;
            Refresh(false);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (!Disabled) UiSound.Click(e);
        }
    }

    // A text field's border
    [DisallowMultipleComponent]
    public sealed class UiFieldSkin : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        TMP_InputField field;
        Image outer, fill;
        bool hover;
        float width = -1f;

        public bool Focused { get; set; }

        public void Init(TMP_InputField f, Image outerImage, Image fillImage)
        {
            field = f;
            outer = outerImage;
            fill = fillImage;
            Apply();
        }

        public void OnPointerEnter(PointerEventData e) { hover = true; Apply(); }

        public void OnPointerExit(PointerEventData e) { hover = false; Apply(); }

        void OnDisable() { hover = false; Focused = false; }

        void Update() => Apply();

        void Apply()
        {
            if (outer == null) return;
            bool focus = Focused || (field != null && field.isFocused);
            outer.color = focus || hover ? UiKit.Accent : UiKit.LineStrong;
            float w = focus ? 3f : UiKit.BorderWidth;
            if (Mathf.Approximately(w, width)) return;
            width = w;
            fill.rectTransform.offsetMin = new Vector2(w, w);
            fill.rectTransform.offsetMax = new Vector2(-w, -w);
            fill.pixelsPerUnitMultiplier = UiSprites.MultiplierFor(UiKit.RadiusField - w);
        }
    }

    // Page changes fade in over 120 ms
    [DisallowMultipleComponent]
    public sealed class UiFade : MonoBehaviour
    {
        public const float Seconds = 0.12f;
        public static bool Instant;
        public static bool Motion => !Application.isBatchMode && !Instant;

        CanvasGroup group;
        float started = -1f;

        public void Play()
        {
            if (group == null) group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            if (!Motion)
            {
                group.alpha = 1f;
                started = -1f;
                return;
            }
            started = Time.unscaledTime;
            group.alpha = 0f;
        }

        void Update()
        {
            if (started < 0f || group == null) return;
            float t = (Time.unscaledTime - started) / Seconds;
            group.alpha = Mathf.Clamp01(t);
            if (t >= 1f) started = -1f;
        }
    }
}
