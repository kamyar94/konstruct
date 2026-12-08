using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The trial's switches on the practice page, under the progress card
    public sealed partial class TrainerTablet
    {
        // The try's cues in two labelled rows
        public const float ChipLabelTop = 220f, ChipLabelH = 24f, ChipTop = 244f, ChipLeft = 48f, ChipsWidth = 904f, ChipHeight = 56f, ChipGap = 8f, ChipFont = 22f, ChipPad = 20f, ChipMin = 80f;
        public const float ChipRowGap = 8f, KnobDial = 56f, DialTop = 404f, DialHeight = 146f, ChipMinPad = 10f;
        public const float PracticeStatusTop = 556f, PracticeAgainTop = 592f, PracticeButtonsH = 72f, PracticeStopTop = 672f;
        public static readonly Cue[] ShowCues = { Cue.Guide, Cue.You, Cue.Demonstrator, Cue.OnBody };
        public static readonly Cue[] HelpCues = { Cue.HeadsUp, Cue.VoiceGuide, Cue.Corrections, Cue.ColoursOnYou };
        public const string ThresholdCaption = "Threshold";

        readonly List<(Cue cue, Button button)> cueChips = new List<(Cue, Button)>();
        Button chipReset;
        UiKnob practiceKnob;

        // The chips flow in rows of the full width, then, from the second row, beside the knob
        void BuildPracticeCues(RectTransform page)
        {
            float y = ChipTop;
            void Row(string word, Cue[] cues)
            {
                var label = UiKit.OneLine(page, word + " Label", word, new Vector2(48f, y - ChipLabelH), new Vector2(300f, ChipLabelH), ChipFont, UiKit.Muted);
                UiKit.SemiBold(label);
                var made = new List<Button>();
                var words = new List<float>();
                foreach (var cue in cues)
                {
                    var c = cue;
                    var b = Chip(page, "Chip " + cue, CueSwitches.Label(cue), () =>
                    {
                        flow.ToggleCue(c);
                        UpdatePracticeCues();
                    }, UiVariant.Secondary, out _);
                    var chipText = b.GetComponent<UiSkin>().Text;
                    UiKit.SemiBold(chipText);
                    cueChips.Add((cue, b));
                    made.Add(b);
                    words.Add(WordWidth(chipText, CueSwitches.Label(cue)));
                }
                var laid = LayChips(words, out float pad, out int lines);
                for (int i = 0; i < made.Count; i++)
                {
                    made[i].GetComponent<UiSkin>().Text.margin = new Vector4(pad, 0f, pad, 0f);
                    UiKit.Place((RectTransform)made[i].transform, new Vector2(ChipLeft + laid[i].x, y + laid[i].line * (ChipHeight + ChipGap)), new Vector2(laid[i].w, ChipHeight));
                }
                y += (lines - 1) * (ChipHeight + ChipGap);
            }
            Row("Show", ShowCues);
            float showY = y;
            y += ChipHeight + ChipRowGap + ChipLabelH;
            Row("Help", HelpCues);
            chipReset = Chip(page, "Reset Figures Chip", "Reset figures", () => flow.ResetFigures(), UiVariant.Quiet, out float rw);
            chipReset.gameObject.AddComponent<SnapTick>();
            UiKit.Place((RectTransform)chipReset.transform, new Vector2(952f - rw, PracticeStatusTop - 14f), new Vector2(rw, ChipHeight));
            chipReset.gameObject.SetActive(false);
            practiceKnob = UiKnob.Build(page, "Threshold Knob", new Vector2(ChipLeft + ChipsWidth - UiKnob.WidthFor(KnobDial), showY),
                KnobDial, ThresholdCaption, JointCorrectionRule.MinThreshold, JointCorrectionRule.MaxThreshold,
                () => flow != null ? flow.CorrectionThreshold : JointCorrectionRule.DefaultThreshold, s => { if (flow != null) flow.StepCorrectionThreshold(s); });
            practiceKnob.Root.gameObject.SetActive(false);
        }

        // A word's width as drawn in its text
        static float WordWidth(TMP_Text t, string word)
        {
            var keep = t.margin;
            t.margin = Vector4.zero;
            t.ForceMeshUpdate();
            float w = t.GetPreferredValues(word).x;
            t.margin = keep;
            if (!(w > 0f)) w = UiKit.TextWidth(word, t.fontSize, true);
            return Mathf.Ceil(w) + 2f;
        }

        // A row of chips in the content's width
        public static (float x, int line, float w)[] LayChips(IReadOnlyList<float> words, out float pad, out int lines,
            float width = ChipsWidth, float gap = ChipGap)
        {
            int n = words.Count;
            float Total(float p)
            {
                float t = gap * Mathf.Max(0, n - 1);
                for (int i = 0; i < n; i++) t += Mathf.Max(ChipMin, words[i] + 2f * p);
                return t;
            }
            pad = ChipPad;
            while (pad > ChipMinPad && Total(pad) > width + 0.01f) pad = Mathf.Max(ChipMinPad, pad - 0.5f);
            var laid = new (float x, int line, float w)[n];
            float x = 0f;
            int line = 0;
            for (int i = 0; i < n; i++)
            {
                float w = Mathf.Max(ChipMin, words[i] + 2f * pad);
                if (i > 0 && x + w > width + 0.01f)
                {
                    line++;
                    x = 0f;
                }
                laid[i] = (x, line, w);
                x += w + gap;
            }
            lines = n > 0 ? line + 1 : 0;
            return laid;
        }

        // A chip
        Button Chip(RectTransform page, string name, string label, UnityAction click, UiVariant variant, out float width)
        {
            var b = UiKit.Button(page, name, label, Vector2.zero, new Vector2(ChipMin, ChipHeight), variant, click, ChipFont, ChipHeight / 2f);
            var text = b.GetComponent<UiSkin>().Text;
            text.margin = new Vector4(ChipPad, 0f, ChipPad, 0f);
            float w = text.GetPreferredValues(label).x;
            if (!(w > 0f)) w = label.Length * 12.5f;
            width = Mathf.Max(ChipMin, Mathf.Ceil(w) + 2f * ChipPad + 4f);
            return b;
        }

        // The chips, the knob and Reset figures as things stand
        void UpdatePracticeCues()
        {
            if (flow == null || cueChips.Count == 0) return;
            var cues = flow.Cues;
            foreach (var (cue, b) in cueChips)
            {
                var v = CueSwitches.Get(cues, cue) ? UiVariant.Chosen : UiVariant.Secondary;
                if (UiKit.VariantOf(b) != v) UiKit.SetVariant(b, v);
                bool usable = CueSwitches.Usable(cues, cue);
                if (b.interactable != usable) b.interactable = usable;
            }
            bool away = FigurePlatforms.AnyAway;
            if (chipReset.gameObject.activeSelf != away) chipReset.gameObject.SetActive(away);
            bool knob = cues.corrections;
            if (practiceKnob.Root.gameObject.activeSelf != knob) practiceKnob.Root.gameObject.SetActive(knob);
            practiceKnob.Interactable = cues.voiceGuide;
            practiceKnob.Refresh();
        }

        // the home page and Settings

        // The home page's controls
        public const float HomeTitleSize = 40f, HomeTitleWidth = 448f;
        public static readonly Rect HomeGear = new Rect(888f, 32f, 64f, 64f),
            HomeTrainee = new Rect(48f, 112f, 904f, 72f), HomeName = HomeTrainee,
            HomeTeach = new Rect(48f, 200f, 444f, 160f), HomeLearn = new Rect(508f, 200f, 444f, 160f),
            HomeSystemCheck = new Rect(48f, 380f, 444f, 72f), HomeResetFigures = new Rect(508f, 380f, 444f, 72f),
            HomeRecycleBin = new Rect(48f, 468f, 444f, 72f), HomeBackToSetup = new Rect(508f, 468f, 444f, 72f),
            HomeCalibrate = new Rect(48f, 556f, 444f, 72f), HomeTracking = new Rect(508f, 556f, 444f, 72f),
            HomeStatus = new Rect(48f, 668f, 904f, 72f);
        public static readonly Vector2 HomeListeningTopRight = new Vector2(HomeGear.x - VoiceUi.IconGap, HomeGear.y);
        public static readonly float HomeBodyChipRight = HomeGear.x - VoiceUi.IconGap - VoiceUi.IconSize - VoiceUi.IconGap;

        // Every control of the home page as laid out, with the main menu or without
        public static Rect[] HomeControls(bool hosted)
        {
            var list = new List<Rect> { HomeGear, HomeTrainee, HomeTeach, HomeLearn, HomeSystemCheck, HomeResetFigures, HomeRecycleBin };
            if (hosted) list.Add(HomeBackToSetup);
            else list.AddRange(new[] { HomeCalibrate, HomeTracking });
            list.Add(HomeStatus);
            return list.ToArray();
        }

        public const float GroupLabelHeight = 24f, GroupLabelGap = 8f, HudPad = 16f, HudChoiceWidth = 684f;
        public static readonly Rect SettingsVoice = new Rect(48f, 144f, 444f, 64f), SettingsVoiceControl = new Rect(508f, 144f, 444f, 64f),
            SettingsHelp = new Rect(48f, 256f, 444f, 64f), SettingsLookSelect = new Rect(508f, 256f, 444f, 64f),
            SettingsHud = new Rect(48f, 368f, 904f, 172f),
            SettingsHudPicture = new Rect(64f, 384f, 64f, 64f), SettingsHeadsUp = new Rect(144f, 384f, 792f, 64f),
            SettingsShows = new Rect(168f, 460f, 72f, 64f), SettingsHeadsUpView = new Rect(936f - HudChoiceWidth, 460f, HudChoiceWidth, 64f),
            SettingsSystemCheck = new Rect(48f, 588f, 444f, 64f), SettingsResetFigures = new Rect(508f, 588f, 444f, 64f);

        // Every control of Settings as laid out
        public static Rect[] SettingsControls() => new[]
        {
            SettingsVoice, SettingsVoiceControl, SettingsHelp, SettingsLookSelect, SettingsHud, SettingsSystemCheck, SettingsResetFigures,
        };

        public static readonly string[] HeadsUpViewNames = { "My Avatar", "Posture" };
        public const string HeadsUpWords = "In the corner of your view", ShowsWords = "Shows";
        UiSwitchRow headsUpRow;
        UiSegments headsUpView;

        // The heads-up display's switch and its view choice, inside its group on Settings
        void BuildHeadsUpControls(RectTransform page)
        {
            headsUpRow = new UiSwitchRow(page, "Heads Up", HeadsUpWords, SettingsHeadsUp.position, SettingsHeadsUp.size, () =>
            {
                if (flow != null) flow.SetHeadsUp(!flow.Cues.headsUp);
                UpdateHeadsUpControls();
            }, false);
            var shows = UiKit.OneLine(page, "Shows", ShowsWords, SettingsShows.position, SettingsShows.size, UiKit.MinTextSize, UiKit.Muted);
            UiKit.SemiBold(shows);
            headsUpView = new UiSegments(page, "Heads Up View", SettingsHeadsUpView.position, SettingsHeadsUpView.size, HudContent.ViewLabels, HeadsUpViewNames, i =>
            {
                if (flow != null) flow.SetHeadsUpView(i == 1 ? HudView.Posture : HudView.Avatar);
                UpdateHeadsUpControls();
            });
            UpdateHeadsUpControls();
        }

        // The switch and the view choice as the trainee's settings stand
        void UpdateHeadsUpControls()
        {
            if (headsUpRow == null) return;
            var cues = flow != null ? flow.Cues : null;
            bool on = cues == null || cues.headsUp;
            headsUpRow.Set(on);
            int chosen = CueSwitches.View(cues) == HudView.Posture ? 1 : 0;
            headsUpView.Select(chosen);
            for (int i = 0; i < headsUpView.Buttons.Count; i++)
            {
                var b = headsUpView.Buttons[i];
                if (b.interactable != on) b.interactable = on;
                var look = HeadsUpViewLook(i == chosen, on);
                if (UiKit.VariantOf(b) != look) UiKit.SetVariant(b, look);
            }
        }

        // A side of the heads-up display's view choice
        public static UiVariant HeadsUpViewLook(bool chosen, bool on) => !chosen ? UiVariant.Segment : on ? UiVariant.Chosen : UiVariant.ChosenOff;

        // A tile in its compact form
        static void CompactTile(Button tile)
        {
            if (tile == null) return;
            var size = ((RectTransform)tile.transform).sizeDelta;
            float top = (size.y - 140f) / 2f;
            var skin = tile.GetComponent<UiSkin>();
            if (skin != null && skin.Text != null) UiKit.Place(skin.Text.rectTransform, new Vector2(104f, top + 24f), new Vector2(size.x - 128f, 56f));
            if (tile.transform.Find("Subtitle") is RectTransform sub) UiKit.Place(sub, new Vector2(104f, top + 84f), new Vector2(size.x - 128f, 34f));
            if (tile.transform.Find("Icon") is RectTransform icon) UiKit.Place(icon, new Vector2(28f, (size.y - 56f) / 2f), new Vector2(56f, 56f));
        }
    }
}
