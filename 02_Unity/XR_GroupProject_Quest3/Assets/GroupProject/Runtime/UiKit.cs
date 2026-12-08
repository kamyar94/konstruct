using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The tones of the one risk and status scale, and the accent
    public enum UiTone { Resting, Safe, Caution, High, Accent }

    // Button looks
    public enum UiVariant { Primary, Secondary, Quiet, QuietDanger, Chosen, Row, Tile, Segment, Switch, SwitchOn, MenuSecondary, Link, LinkDanger, Picked, ChosenOff }

    // The trainer's design system and builders of world-space UI, in canvas units, y downwards
    public static class UiKit
    {
        public static Color Hex(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return Color.magenta;
            string h = hex[0] == '#' ? hex.Substring(1) : hex;
            if (h.Length != 6 && h.Length != 8) return Color.magenta;
            float Part(int i) => System.Convert.ToInt32(h.Substring(i, 2), 16) / 255f;
            try { return new Color(Part(0), Part(2), Part(4), h.Length == 8 ? Part(6) : 1f); }
            catch (System.FormatException) { return Color.magenta; }
        }

        // colour tokens

        public static readonly Color Backdrop = Hex("#0B1016"), Surface = Hex("#121921"), Surface2 = Hex("#19222C"),
            Surface3 = Hex("#212C38"), SurfaceHover = Hex("#283545"), Inset = Hex("#0E141B"), Line = Hex("#263240"),
            LineStrong = Hex("#344354"), Text = Hex("#E5ECF2"), Muted = Hex("#9AA9BA"), Faint = Hex("#66768A"),
            Accent = Hex("#4FD6FF"), AccentHover = Hex("#7AE1FF"), AccentPressed = Hex("#33BCE6"), AccentInk = Hex("#04202B"),
            AccentSoft = Hex("#223F4E"), Reference = Hex("#DFF4FF");

        // The risk heat scale, also the status colours
        public static readonly Color Resting = Hex("#3B4A63"), Safe = Hex("#3FCF8E"), Caution = Hex("#F5B942"), High = Hex("#FF6B6B");

        // Chip fills and borders
        public static readonly Color RestingFill = Hex("#1E2834"), SafeFill = Hex("#1E3A3A"), SafeBorder = Hex("#2A7058"),
            CautionFill = Hex("#38372F"), CautionBorder = Hex("#7C6636"), HighFill = Hex("#392C35"), HighBorder = Hex("#804348");

        // Anatomy art, the guide and the recording light
        public static readonly Color BodyBase = Hex("#262F3B"), Separation = Surface, Bone = Hex("#D5DCE5"), BoneShade = Hex("#9AA6B4"),
            Record = High, RecordIdle = Hex("#7A2F35");

        // Source colours of the tracking pages
        public static readonly Color SourceKinect = Hex("#3FCF8E"), SourceCameras = Hex("#4FD6FF"), SourceHeadset = Hex("#C77DFF"),
            SourceCombined = Hex("#F5B942"), SourceHeld = Hex("#C9B8FF");

        // Room colours
        public static readonly Color Hivis = Hex("#F2C230"), TapeWhite = Hex("#EEF1F4"), SignFace = Surface, SignText = Text;

        public static readonly Color Field = Inset, ButtonGrey = Surface3, Green = Accent, Red = High, Amber = Caution;

        public static Color ToneColor(UiTone t) =>
            t == UiTone.Safe ? Safe : t == UiTone.Caution ? Caution : t == UiTone.High ? High : t == UiTone.Accent ? Accent : Resting;

        // The text colour of a tone
        public static Color ToneText(UiTone t) => t == UiTone.Resting ? Muted : ToneColor(t);

        public static Color ToneFill(UiTone t) =>
            t == UiTone.Safe ? SafeFill : t == UiTone.Caution ? CautionFill : t == UiTone.High ? HighFill : t == UiTone.Accent ? AccentSoft : RestingFill;

        public static Color ToneBorder(UiTone t) =>
            t == UiTone.Safe ? SafeBorder : t == UiTone.Caution ? CautionBorder : t == UiTone.High ? HighBorder : t == UiTone.Accent ? Accent : LineStrong;

        public static UiTone ToneOf(Band b) => b == Band.Good ? UiTone.Safe : b == Band.Warn ? UiTone.Caution : b == Band.Bad ? UiTone.High : UiTone.Resting;

        public static string HexOf(Color c)
        {
            string Part(float v) => Mathf.RoundToInt(Mathf.Clamp01(v) * 255f).ToString("X2");
            return "#" + Part(c.r) + Part(c.g) + Part(c.b);
        }

        public static string Tinted(string text, Color c) => $"<color={HexOf(c)}>{text}</color>";

        // type, spacing, corners

        public const float SizeDisplay = 96f, SizeTitle = 44f, SizeHeading = 34f, SizeBody = 30f, SizeButton = 28f, SizeLabel = 26f,
            SizeCaption = 22f, MinTextSize = 22f;

        public const float RadiusPanel = 32f, RadiusCard = 20f, RadiusButton = 16f, RadiusField = 14f, RadiusSegment = 12f;

        public const float BorderWidth = 2f, MinTarget = 56f, ButtonHeight = 72f, PrimaryHeight = 88f;

        static TMP_FontAsset font;
        static bool fontFailed;

        public static TMP_FontAsset Font
        {
            get
            {
                if (font != null || fontFailed) return font;
                font = Resources.Load<TMP_FontAsset>("UI/Inter SDF");
                if (font == null)
                {
                    var ttf = Resources.Load<Font>("UI/Inter-Regular");
                    if (ttf != null)
                    {
                        try
                        {
                            font = TMP_FontAsset.CreateFontAsset(ttf, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                            if (font != null)
                            {
                                font.name = "Inter SDF";
                                var fallback = TMP_Settings.defaultFontAsset;
                                if (fallback != null) font.fallbackFontAssetTable = new List<TMP_FontAsset> { fallback };
                            }
                        }
                        catch (System.Exception e)
                        {
                            Debug.LogWarning("[XRE] Inter font not made: " + e.Message);
                            font = null;
                        }
                    }
                }
                fontFailed = font == null;
                if (font != null)
                {
                    Weights(font);
                    InterWeights(font);
                }
                return font;
            }
        }

        // Without Inter Bold, bold is TextMesh Pro's bold style on Inter Regular
        public const float BoldStyle = 0.55f, BoldSpacing = 1f;

        static void Weights(TMP_FontAsset f)
        {
            f.boldStyle = BoldStyle;
            f.boldSpacing = BoldSpacing;
            if (f.material != null) f.material.SetFloat(ShaderUtilities.ID_WeightBold, BoldStyle);
        }

        // Inter's own Medium, SemiBold and Bold
        public static bool HasInterWeights { get; private set; }

        static void InterWeights(TMP_FontAsset f)
        {
            var w = Resources.Load<UiFontWeights>("UI/Inter Weights");
            var table = f.fontWeightTable;
            if (w == null || table == null || table.Length <= (int)FontWeight.Bold / 100) return;
            bool Fill(FontWeight weight, TMP_FontAsset asset)
            {
                int i = (int)weight / 100;
                if (table[i].regularTypeface == null) table[i].regularTypeface = asset;
                return table[i].regularTypeface != null;
            }
            bool medium = Fill(FontWeight.Medium, w.Medium), semi = Fill(FontWeight.SemiBold, w.SemiBold), bold = Fill(FontWeight.Bold, w.Bold);
            HasInterWeights = medium && semi && bold;
        }

        public static void SemiBold(TMP_Text t)
        {
            if (t != null) t.fontWeight = FontWeight.SemiBold;
        }

        public static void Medium(TMP_Text t)
        {
            if (t != null) t.fontWeight = FontWeight.Medium;
        }

        public const float CaptionSize = 12.5f;

        public static void DesignWeights(Transform root, Transform skip = null)
        {
            if (root == null) return;
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
                if (skip == null || !t.transform.IsChildOf(skip)) DesignWeight(t);
        }

        public static void DesignWeight(TMP_Text t)
        {
            if (t == null || (t.fontStyle & FontStyles.Bold) != 0 || t.fontWeight != FontWeight.Regular) return;
            t.fontWeight = t.fontSize <= CaptionSize ? FontWeight.SemiBold : FontWeight.Medium;
        }

        static Material ink;

        public const float InkDilate = 0.1f;

        public static Material InkMaterial
        {
            get
            {
                if (ink != null) return ink;
                var f = Font;
                if (f == null || f.material == null) return null;
                ink = new Material(f.material) { name = "Inter SDF Ink" };
                if (ink.HasProperty(ShaderUtilities.ID_FaceDilate)) ink.SetFloat(ShaderUtilities.ID_FaceDilate, InkDilate);
                ShaderUtilities.UpdateShaderRatios(ink);
                return ink;
            }
        }

        public static TextAlignmentOptions OnLineBox(TextAlignmentOptions align)
        {
            int a = (int)align;
            const int geometry = (int)VerticalAlignmentOptions.Geometry, middle = (int)VerticalAlignmentOptions.Middle;
            return (a & geometry) != 0 ? (TextAlignmentOptions)((a & ~geometry) | middle) : align;
        }

        // The same as a number, for code that does not reference TextMesh Pro
        public static int AlignmentOnLineBox(int align) => (int)OnLineBox((TextAlignmentOptions)align);

        // An optional sprite for plain rounded panels
        public static Sprite Rounded;

        static Image Panel(GameObject go, Color color, float radius = RadiusButton)
        {
            var img = go.AddComponent<Image>();
            img.color = color;
            UiSprites.Round(img, radius);
            return img;
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 topLeft, Vector2 size)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(topLeft.x, -topLeft.y);
            rt.sizeDelta = size;
            return rt;
        }

        public static void Place(RectTransform rt, Vector2 topLeft, Vector2 size)
        {
            rt.anchoredPosition = new Vector2(topLeft.x, -topLeft.y);
            rt.sizeDelta = size;
        }

        public static void Fill(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        // Fills the parent less an inset on every side
        public static void InsetIn(RectTransform rt, float inset)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        public static TextMeshProUGUI Label(Transform parent, string name, string text, Vector2 topLeft, Vector2 size, float fontSize,
            TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
        {
            var t = Rect(parent, name, topLeft, size).gameObject.AddComponent<TextMeshProUGUI>();
            var f = Font;
            if (f != null) t.font = f;
            t.text = text;
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = Text;
            t.raycastTarget = false;
            t.richText = true;
            t.textWrappingMode = TextWrappingModes.Normal;
            return t;
        }

        // One line with an ellipsis
        public static TextMeshProUGUI OneLine(Transform parent, string name, string text, Vector2 topLeft, Vector2 size, float fontSize,
            Color color, bool bold = false, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
        {
            var t = Label(parent, name, text, topLeft, size, fontSize, OnLineBox(align));
            t.color = color;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            RoomForLine(t, size.y);
            return t;
        }

        public const float LineHeight = 1.25f;

        public static void RoomForLine(TMP_Text t, float boxHeight)
        {
            float extra = Mathf.Ceil(t.fontSize * LineHeight) - boxHeight;
            if (extra <= 0f) return;
            var m = t.margin;
            switch (t.verticalAlignment)
            {
                case VerticalAlignmentOptions.Top: m.w -= extra; break;
                case VerticalAlignmentOptions.Bottom: m.y -= extra; break;
                default: m.y -= extra / 2f; m.w -= extra / 2f; break;
            }
            t.margin = m;
        }

        public static TextMeshProUGUI Paragraph(Transform parent, string name, string text, Vector2 topLeft, Vector2 size, float fontSize,
            Color color, TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
        {
            var t = Label(parent, name, text, topLeft, size, fontSize, align);
            t.color = color;
            t.lineSpacing = 8f;
            t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }

        public static TextMeshProUGUI Title(Transform parent, string name, string text, Vector2 topLeft, Vector2 size, float fontSize = SizeTitle)
        {
            var t = OneLine(parent, name, text, topLeft, size, fontSize, Text, true);
            t.characterSpacing = -1f;
            return t;
        }

        public static float TextWidth(string text, float fontSize, bool bold)
        {
            var f = Font;
            if (f == null || string.IsNullOrEmpty(text)) return (text ?? "").Length * fontSize * 0.55f;
            var go = new GameObject("Measure", typeof(RectTransform));
            try
            {
                var t = go.AddComponent<TextMeshProUGUI>();
                t.font = f;
                t.fontSize = fontSize;
                t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
                t.textWrappingMode = TextWrappingModes.NoWrap;
                return t.GetPreferredValues(text).x;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        public static Image Block(Transform parent, string name, Vector2 topLeft, Vector2 size, Color color, float radius)
        {
            var img = Rect(parent, name, topLeft, size).gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            UiSprites.Round(img, radius);
            return img;
        }

        // A rounded rectangle with a border
        public static Image Card(Transform parent, string name, Vector2 topLeft, Vector2 size, Color fill, float radius = RadiusCard,
            Color? border = null, float borderWidth = BorderWidth)
        {
            var outer = Block(parent, name, topLeft, size, border ?? fill, radius);
            if (border.HasValue && borderWidth > 0f)
            {
                var inner = Rect(outer.transform, "Fill", Vector2.zero, size).gameObject.AddComponent<Image>();
                inner.color = fill;
                inner.raycastTarget = false;
                UiSprites.Round(inner, Mathf.Max(1f, radius - borderWidth));
                InsetIn(inner.rectTransform, borderWidth);
            }
            return outer;
        }

        // A card that carries a verdict
        public static Image VerdictCard(Transform parent, string name, Vector2 topLeft, Vector2 size, Color tone, out RectTransform content)
        {
            var outer = Block(parent, name, topLeft, size, Surface2, RadiusCard);
            var bar = Rect(outer.transform, "Bar", Vector2.zero, new Vector2(6f, size.y)).gameObject.AddComponent<Image>();
            bar.color = tone;
            bar.raycastTarget = false;
            UiSprites.Round(bar, 3f);
            var brt = bar.rectTransform;
            brt.anchorMin = new Vector2(0f, 0f);
            brt.anchorMax = new Vector2(0f, 1f);
            brt.pivot = new Vector2(0f, 0.5f);
            brt.offsetMin = new Vector2(20f, 24f);
            brt.offsetMax = new Vector2(26f, -24f);
            content = Rect(outer.transform, "Content", Vector2.zero, size);
            Fill(content);
            content.offsetMin = new Vector2(30f, 0f);
            return outer;
        }

        // The verdict card's bar, to set its tone
        public static Image VerdictBar(Image card)
        {
            var t = card != null ? card.transform.Find("Bar") : null;
            return t != null ? t.GetComponent<Image>() : null;
        }

        public static Image Divider(Transform parent, Vector2 topLeft, float width)
        {
            var img = Rect(parent, "Divider", topLeft, new Vector2(width, BorderWidth)).gameObject.AddComponent<Image>();
            img.color = Line;
            img.raycastTarget = false;
            return img;
        }

        public static Image Circle(Transform parent, string name, Vector2 topLeft, float size, Color color, Sprite circle = null)
        {
            var img = Rect(parent, name, topLeft, new Vector2(size, size)).gameObject.AddComponent<Image>();
            img.sprite = UiSprites.Circle;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static UiShapes Shapes(Transform parent, string name, Vector2 topLeft, Vector2 size)
        {
            var g = Rect(parent, name, topLeft, size).gameObject.AddComponent<UiShapes>();
            g.raycastTarget = false;
            return g;
        }

        // A button in one of the variants
        public static Button Button(Transform parent, string name, string label, Vector2 topLeft, Vector2 size, UiVariant variant, UnityAction onClick,
            float fontSize = 0f, float radius = RadiusButton)
        {
            var rt = Rect(parent, name, topLeft, size);
            var outer = Panel(rt.gameObject, Surface3, radius);
            outer.raycastTarget = true;
            var fill = Rect(rt, "Fill", Vector2.zero, size).gameObject.AddComponent<Image>();
            fill.raycastTarget = false;
            UiSprites.Round(fill, Mathf.Max(1f, radius - BorderWidth));
            InsetIn(fill.rectTransform, BorderWidth);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = outer;
            b.transition = Selectable.Transition.None;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null) b.onClick.AddListener(onClick);
            if (fontSize <= 0f) fontSize = variant == UiVariant.Quiet || variant == UiVariant.QuietDanger ? SizeLabel : SizeButton;
            var t = Label(rt, "Label", label, Vector2.zero, size, fontSize, TextAlignmentOptions.Center);
            Fill(t.rectTransform);
            t.margin = new Vector4(16f, 0f, 16f, 0f);
            t.fontStyle = FontStyles.Bold;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            var skin = rt.gameObject.AddComponent<UiSkin>();
            skin.Init(variant, outer, fill, t, radius);
            return b;
        }

        public static Button Button(Transform parent, string name, string label, Vector2 topLeft, Vector2 size, Color color, UnityAction onClick, float fontSize = 28f)
        {
            var variant = color == Accent || color == Green ? UiVariant.Primary : color == High || color == Red ? UiVariant.QuietDanger : UiVariant.Secondary;
            return Button(parent, name, label, topLeft, size, variant, onClick, fontSize);
        }

        public static void SetLabel(Button b, string text)
        {
            var t = b.GetComponentInChildren<TMP_Text>(true);
            if (t != null && t.text != text) t.text = text;
        }

        public static void SetVariant(Button b, UiVariant v)
        {
            var skin = b.GetComponent<UiSkin>();
            if (skin != null) skin.Variant = v;
        }

        public static UiVariant VariantOf(Button b)
        {
            var skin = b.GetComponent<UiSkin>();
            return skin != null ? skin.Variant : UiVariant.Secondary;
        }

        public static TMP_InputField Input(Transform parent, string name, string placeholder, Vector2 topLeft, Vector2 size, float fontSize, bool multiline)
        {
            var rt = Rect(parent, name, topLeft, size);
            var outer = Panel(rt.gameObject, LineStrong, RadiusField);
            outer.raycastTarget = true;
            var fill = Rect(rt, "Fill", Vector2.zero, size).gameObject.AddComponent<Image>();
            fill.color = Inset;
            fill.raycastTarget = false;
            UiSprites.Round(fill, RadiusField - BorderWidth);
            InsetIn(fill.rectTransform, BorderWidth);
            var field = rt.gameObject.AddComponent<TMP_InputField>();
            field.targetGraphic = outer;
            field.transition = Selectable.Transition.None;
            field.navigation = new Navigation { mode = Navigation.Mode.None };
            var area = Rect(rt, "Text Area", Vector2.zero, size);
            Fill(area);
            area.offsetMin = new Vector2(20f, multiline ? 12f : 8f);
            area.offsetMax = new Vector2(-20f, multiline ? -12f : -8f);
            area.gameObject.AddComponent<RectMask2D>();
            var align = multiline ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.MidlineLeft;
            var hint = Label(area, "Placeholder", placeholder, Vector2.zero, size, fontSize, align);
            Fill(hint.rectTransform);
            hint.color = Faint;
            hint.fontStyle = FontStyles.Normal;
            hint.textWrappingMode = multiline ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            hint.overflowMode = TextOverflowModes.Ellipsis;
            var text = Label(area, "Text", "", Vector2.zero, size, fontSize, align);
            Fill(text.rectTransform);
            text.textWrappingMode = multiline ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            field.textViewport = area;
            field.textComponent = text;
            field.placeholder = hint;
            field.fontAsset = text.font;
            field.pointSize = fontSize;
            field.customCaretColor = true;
            field.caretColor = Accent;
            field.caretWidth = 3;
            field.caretBlinkRate = 1f;
            field.selectionColor = new Color(Accent.r, Accent.g, Accent.b, 0.3f);
            field.lineType = multiline ? TMP_InputField.LineType.MultiLineNewline : TMP_InputField.LineType.SingleLine;
            field.characterLimit = multiline ? 400 : 60;
            rt.gameObject.AddComponent<UiFieldSkin>().Init(field, outer, fill);
            return field;
        }

        // A label above a field
        public static TextMeshProUGUI FieldLabel(Transform parent, string text, Vector2 topLeft, float width) =>
            OneLine(parent, text + " Label", text, topLeft, new Vector2(width, 32f), 24f, Muted, false, TextAlignmentOptions.BottomLeft);

        // A step badge
        public static Image Badge(Transform parent, string text, Vector2 topLeft, float size = 40f)
        {
            var c = Circle(parent, "Badge", topLeft, size, AccentSoft);
            var t = Label(c.transform, "Digit", text, Vector2.zero, new Vector2(size, size), 24f, TextAlignmentOptions.Center);
            Fill(t.rectTransform);
            t.color = Accent;
            t.fontStyle = FontStyles.Bold;
            return c;
        }

        public static Image Frame(RectTransform panel, float width, float radius, Color surface)
        {
            var frame = Rect(panel, "Frame", Vector2.zero, panel.rect.size).gameObject.AddComponent<Image>();
            frame.color = Backdrop;
            frame.raycastTarget = false;
            UiSprites.Round(frame, radius + width);
            Fill(frame.rectTransform);
            frame.rectTransform.offsetMin = new Vector2(-width, -width);
            frame.rectTransform.offsetMax = new Vector2(width, width);
            var face = Rect(panel, "Surface", Vector2.zero, panel.rect.size).gameObject.AddComponent<Image>();
            face.color = surface;
            face.raycastTarget = true;
            UiSprites.Round(face, radius);
            Fill(face.rectTransform);
            face.transform.SetAsFirstSibling();
            frame.transform.SetAsFirstSibling();
            return face;
        }

        // Keeps the vertex colours of every canvas under root in gamma space
        public static void GammaVertexColours(Component root)
        {
            if (root == null) return;
            foreach (var c in root.GetComponentsInChildren<Canvas>(true))
                if (!c.vertexColorAlwaysGammaSpace) c.vertexColorAlwaysGammaSpace = true;
        }

        public static GameObject BackPlate(RectTransform canvas, Material like, float depthMetres = 0.012f)
        {
            var size = canvas.rect.size;
            float unit = Mathf.Max(1e-6f, canvas.lossyScale.x);
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "Back Plate";
            var collider = plate.GetComponent<Collider>();
            if (collider != null)
            {
                if (Application.isPlaying) Object.Destroy(collider);
                else Object.DestroyImmediate(collider);
            }
            plate.transform.SetParent(canvas, false);
            float depth = depthMetres / unit;
            plate.transform.localPosition = new Vector3((0.5f - canvas.pivot.x) * size.x, (0.5f - canvas.pivot.y) * size.y, depth / 2f + 1f);
            plate.transform.localRotation = Quaternion.identity;
            plate.transform.localScale = new Vector3(size.x - 4f, size.y - 4f, depth);
            var r = plate.GetComponent<Renderer>();
            if (like != null)
            {
                var m = new Material(like) { name = "Panel Back" };
                m.color = Backdrop;
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.4f);
                r.sharedMaterial = m;
            }
            else r.material.color = Backdrop;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return plate;
        }
    }
}
