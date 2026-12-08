using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // Settings behind Home's gear
    public sealed partial class TrainerTablet
    {
        // The count pill is the Objects button's
        public const float GlyphSize = 26f, GlyphGap = 10f, StatusDotSize = 14f, GearGlyph = 34f;
        public const string RecycleBinWords = "Recycle bin";
        // The heads-up display's frame
        public static readonly Color HudFrameBorder = new Color(79f / 255f, 214f / 255f, 1f, 0.35f);

        readonly List<Image> statusDots = new List<Image>();
        TMP_Text homeTitle;
        Button recycleBin;
        UiShapes recycleGlyph;
        Image recyclePill;
        TMP_Text recycleCount;
        int recycleShown = int.MinValue;

        public Button RecycleBinButton => recycleBin;

        void BuildSettings()
        {
            var rt = NewPage(Page.Settings, "Settings", "Back", () => Show(Page.Home), out _);
            GroupLabel(rt, "Voice", SettingsVoice.y);
            voiceRow = new UiSwitchRow(rt, "Voice", "Voice guide", SettingsVoice.position, SettingsVoice.size, () => Narrator.VoiceOn = !Narrator.VoiceOn, false);
            GroupLabel(rt, "Controls", SettingsHelp.y);
            helpRow = new UiSwitchRow(rt, "Help", "Controller help", SettingsHelp.position, SettingsHelp.size, () => ViveControllerModel.HelpOn = !ViveControllerModel.HelpOn, false);
            BuildShowGuide(rt);
            // Voice control in the Voice group, Look to select in Controls
            BuildHandsFreeRows(rt);
            GroupLabel(rt, "Heads-up display", SettingsHud.y);
            UiKit.Card(rt, "Heads-up Display", SettingsHud.position, SettingsHud.size, UiKit.Surface2, 18f, HudFrameBorder, UiKit.BorderWidth);
            var picture = UiKit.Block(rt, "Heads-up Picture", SettingsHudPicture.position, SettingsHudPicture.size, UiKit.Inset, 14f);
            DrawHudPicture(UiKit.Shapes(picture.transform, "Picture", Vector2.zero, SettingsHudPicture.size));
            BuildHeadsUpControls(rt);
            GroupLabel(rt, "System", SettingsSystemCheck.y);
            SystemCheckButton(rt, SettingsSystemCheck);
            ResetFiguresButton(rt, SettingsResetFigures);
        }

        // A group's label, 22 bold muted, just above its first row
        static void GroupLabel(RectTransform page, string words, float rowsTop) =>
            UiKit.OneLine(page, words + " Group", words, new Vector2(48f, rowsTop - GroupLabelGap - GroupLabelHeight), new Vector2(904f, GroupLabelHeight),
                UiKit.MinTextSize, UiKit.Muted, true);

        // Settings as the trainee's settings stand, and System check's dot
        void UpdateSettings()
        {
            helpRow.Set(ViveControllerModel.HelpOn);
            UpdateShowGuide();
            voiceRow.Set(Narrator.VoiceOn);
            UpdateHeadsUpControls();
            UpdateHandsFreeRows();
            RefreshStatusRow();
        }

        void Gear(RectTransform home)
        {
            var b = UiKit.Button(home, "Settings", "", HomeGear.position, HomeGear.size, UiVariant.Secondary, () => Show(Page.Settings), 0f, UiKit.RadiusButton);
            float at = (HomeGear.width - GearGlyph) / 2f;
            var g = UiKit.Shapes(b.transform, "Gear", new Vector2(at, at), new Vector2(GearGlyph, GearGlyph));
            DrawGear(g, GearGlyph, Color.white);
            Tint(b, g);
        }

        // Home's header from the right
        void UpdateHomeHeader()
        {
            listeningChips.TryGetValue(Page.Home, out var listening);
            float shownLeft = listening != null && listening.Look != ListenLook.Hidden ? listening.Left : HomeGear.x;
            float chipLeft = HomeChipRight(shownLeft) - bodyChip.Width;
            var r = bodyChip.Root;
            if (Mathf.Abs(r.anchoredPosition.x - chipLeft) > 0.25f) r.anchoredPosition = new Vector2(chipLeft, r.anchoredPosition.y);
            if (homeTitle == null) return;
            var tr = homeTitle.rectTransform;
            float w = HomeTitleRoom(chipLeft);
            if (Mathf.Abs(tr.sizeDelta.x - w) > 0.25f) tr.sizeDelta = new Vector2(w, tr.sizeDelta.y);
            if (homeTitle.fontSize != HomeTitleSize) homeTitle.fontSize = HomeTitleSize;
        }

        // The tracking chip's right edge
        public static float HomeChipRight(float shownLeft) => shownLeft - VoiceUi.IconGap;

        // The title's width
        public static float HomeTitleRoom(float chipLeft) => Mathf.Clamp(chipLeft - VoiceUi.TitleGap - 48f, 0f, HomeTitleWidth);

        Button SystemCheckButton(RectTransform page, Rect at)
        {
            var b = UiKit.Button(page, "System Check", "System check", at.position, at.size, UiVariant.Secondary, () => { if (menu == null) Show(Page.SystemCheck); });
            var dot = UiKit.Circle(b.transform, "Dot", Vector2.zero, StatusDotSize, StatusDotColour(homeStatus.Tone));
            statusDots.Add(dot);
            LayMarked(b, dot.rectTransform, StatusDotSize);
            return b;
        }

        void ShowStatusDots(UiTone tone)
        {
            var c = StatusDotColour(tone);
            foreach (var dot in statusDots) if (dot != null && dot.color != c) dot.color = c;
        }

        // The dot's colour
        public static Color StatusDotColour(UiTone tone) => tone == UiTone.Resting ? UiKit.Resting : UiKit.ToneColor(tone);

        Button ResetFiguresButton(RectTransform page, Rect at)
        {
            var b = UiKit.Button(page, "Reset Figures", "Reset figures", at.position, at.size, UiVariant.Secondary, () => flow?.ResetFigures());
            b.gameObject.AddComponent<SnapTick>();
            var g = UiKit.Shapes(b.transform, "Restart", Vector2.zero, new Vector2(GlyphSize, GlyphSize));
            DrawRestart(g, GlyphSize, Color.white);
            Tint(b, g);
            LayMarked(b, g.rectTransform, GlyphSize);
            return b;
        }

        void BuildRecycleBinButton(RectTransform home)
        {
            recycleBin = UiKit.Button(home, "Recycle Bin", RecycleBinWords, HomeRecycleBin.position, HomeRecycleBin.size, UiVariant.Secondary, () => Show(Page.RecycleBin));
            recycleGlyph = UiKit.Shapes(recycleBin.transform, "Bin", Vector2.zero, new Vector2(GlyphSize, GlyphSize));
            DrawBin(recycleGlyph, GlyphSize, Color.white);
            Tint(recycleBin, recycleGlyph);
            recyclePill = UiKit.Block(recycleBin.transform, "Count", Vector2.zero, new Vector2(CountPillHeight, CountPillHeight), UiKit.Inset, CountPillHeight / 2f);
            recycleCount = UiKit.OneLine(recyclePill.transform, "Number", "", Vector2.zero, new Vector2(CountPillHeight, CountPillHeight), UiKit.SizeCaption, UiKit.AccentHover, true,
                TextAlignmentOptions.Center);
            UiKit.Fill(recycleCount.rectTransform);
            UpdateRecycleBin();
        }

        void UpdateRecycleBin()
        {
            if (recycleBin == null) return;
            int n = RecycleBin.Count;
            if (n == recycleShown) return;
            recycleShown = n;
            var (pressable, count) = RecycleBinLook(n);
            recycleBin.interactable = pressable;
            bool pill = count.Length > 0;
            recyclePill.gameObject.SetActive(pill);
            float pillWidth = 0f;
            if (pill)
            {
                recycleCount.text = count;
                pillWidth = CountPillWidth(count);
                recyclePill.rectTransform.sizeDelta = new Vector2(pillWidth, CountPillHeight);
            }
            LayMarked(recycleBin, recycleGlyph.rectTransform, GlyphSize, pill ? recyclePill.rectTransform : null, pillWidth);
        }

        // The recycle bin's button for a count
        public static (bool pressable, string count) RecycleBinLook(int count) => count > 0 ? (true, count.ToString()) : (false, "");

        static void LayMarked(Button b, RectTransform mark, float markWidth, RectTransform pill = null, float pillWidth = 0f)
        {
            var size = ((RectTransform)b.transform).sizeDelta;
            var label = b.GetComponent<UiSkin>().Text;
            label.margin = Vector4.zero;
            float words = Mathf.Ceil(label.GetPreferredValues(label.text).x) + 4f;
            float group = markWidth + GlyphGap + words + (pill != null ? GlyphGap + pillWidth : 0f);
            float x = Mathf.Max(16f, (size.x - group) / 2f);
            var lr = label.rectTransform;
            lr.anchorMin = lr.anchorMax = lr.pivot = new Vector2(0f, 1f);
            UiKit.Place(mark, new Vector2(x, (size.y - mark.sizeDelta.y) / 2f), mark.sizeDelta);
            UiKit.Place(lr, new Vector2(x + markWidth + GlyphGap, 0f), new Vector2(words, size.y));
            if (pill != null) UiKit.Place(pill, new Vector2(x + markWidth + GlyphGap + words + GlyphGap, (size.y - pill.sizeDelta.y) / 2f), pill.sizeDelta);
        }

        // A glyph drawn in white takes the button's word colour
        static void Tint(Button b, Graphic g)
        {
            var skin = b.GetComponent<UiSkin>();
            if (skin == null) return;
            skin.Tinted.Add(g);
            skin.Refresh(true);
        }

        // A gear in a size-by-size box
        public static void DrawGear(UiShapes g, float size, Color colour)
        {
            float m = size;
            var c = new Vector2(m * 0.5f, m * 0.5f);
            g.Clear();
            for (int i = 0; i < 8; i++)
                g.Line(UiShapes.OnCircle(c, m * 0.3f, i * 45f), UiShapes.OnCircle(c, m * 0.46f, i * 45f), m * 0.15f, colour, false);
            g.Ring(c, m * 0.3f, m * 0.13f, colour);
            g.Commit();
        }

        // The restart glyph in a size-by-size box
        public static void DrawRestart(UiShapes g, float size, Color colour)
        {
            g.Clear();
            DrawTurnArrow(g, new Vector2(size * 0.5f, size * 0.5f), size * 0.34f, size * 0.1f, colour);
            g.Commit();
        }

        // A bin in a size-by-size box
        public static void DrawBin(UiShapes g, float size, Color colour)
        {
            float m = size, w = m * 0.09f;
            Vector2 P(float x, float y) => new Vector2(m * x, m * y);
            g.Clear();
            g.Line(P(0.4f, 0.1f), P(0.6f, 0.1f), w, colour);
            g.Line(P(0.14f, 0.24f), P(0.86f, 0.24f), w, colour);
            g.Line(P(0.24f, 0.34f), P(0.3f, 0.9f), w, colour);
            g.Line(P(0.3f, 0.9f), P(0.7f, 0.9f), w, colour);
            g.Line(P(0.7f, 0.9f), P(0.76f, 0.34f), w, colour);
            g.Line(P(0.43f, 0.44f), P(0.44f, 0.78f), w, colour);
            g.Line(P(0.57f, 0.44f), P(0.56f, 0.78f), w, colour);
            g.Commit();
        }

        // The heads-up display's picture in its 64 square
        static void DrawHudPicture(UiShapes g)
        {
            const float l = 14f, t = 18f, r = 50f, b = 46f, w = 3f;
            g.Clear();
            g.Line(new Vector2(l, t), new Vector2(r, t), w, UiKit.Text);
            g.Line(new Vector2(r, t), new Vector2(r, b), w, UiKit.Text);
            g.Line(new Vector2(r, b), new Vector2(l, b), w, UiKit.Text);
            g.Line(new Vector2(l, b), new Vector2(l, t), w, UiKit.Text);
            g.Line(new Vector2(33f, 38f), new Vector2(44f, 38f), 8f, UiKit.AccentHover, false);
            g.Commit();
        }
    }
}
