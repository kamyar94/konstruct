using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The guide "Controls" in the Quest version
    public sealed partial class TrainerTablet
    {
        public const string ControlsTitle = "Controls", ControllersWords = "With a controller", HandsWords = "With your hands", GotItWords = "Got it", ShowGuideWords = "Show the guide";
        public const string ControlsTryLine = "During a try your hands lift: look at a button or say its word.";

        // The controller's four, two by two
        public static readonly string[,] ControlsButtons =
        {
            { "Trigger", "Press" },
            { "Grip, hold", "Move the panel" },
            { "B or Y", "Back" },
            { QuestControllerHelp.MenuSign, "The menu" },
        };

        // The five hand gestures
        public static readonly string[,] ControlsHands =
        {
            { "Point with your index", "A ray from your fingertip" },
            { "Pinch with either hand", "Press where you point" },
            { "Poke", "Press within reach" },
            { "Index and middle together", "Scroll: move up or down" },
            { "Pinch a panel’s edge", "Move the panel" },
        };

        public const float HandsTop = 350f, HandRow = 56f, HandStep = 64f, TryLineTop = 680f;
        public const float ControlsWidth = 880f, ControlsHeight = 748f, ControlsGap = 32f, ControlsPad = 36f, ControlsRow = 62f, ControlsStep = 72f,
            ControlsText = 26f, ControlsHandWordsAt = 400f;
        public static readonly Rect SettingsShowGuide = new Rect(952f - 260f, 220f, 260f, 32f);
        const string ControlsDayKey = "xre_quest_controls_day";

        RectTransform controlsCard;
        Button gotIt, showGuide;

        public RectTransform ControlsCard => controlsCard;
        public bool ControlsShown => controlsCard != null && controlsCard.gameObject.activeSelf;
        public Button GotItButton => gotIt;
        public Button ShowGuideButton => showGuide;

        // The guide, beside the panel
        public void ShowControls()
        {
            if (area == null) return;
            if (controlsCard == null) BuildControls();
            bool right = wing != null && wing.Shown && wing.Side < 0;
            controlsCard.anchoredPosition = new Vector2(right ? TabletWidth + ControlsGap : -(ControlsWidth + ControlsGap), 0f);
            controlsCard.gameObject.SetActive(true);
            Debug.Log("[XRE] Controls guide shown.");
        }

        public void HideControls()
        {
            if (controlsCard != null) controlsCard.gameObject.SetActive(false);
        }

        // At the first Start VR of the day, in the Quest version only
        public void ShowControlsOncePerDay()
        {
            if (!HeadsetLinkStatus.Active) return;
            string today = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            try
            {
                if (PlayerPrefs.GetString(ControlsDayKey, "") == today) return;
                PlayerPrefs.SetString(ControlsDayKey, today);
                PlayerPrefs.Save();
            }
            catch (Exception) { }
            ShowControls();
        }

        void BuildControls()
        {
            controlsCard = UiKit.Rect(area, "Controls Guide", Vector2.zero, new Vector2(ControlsWidth, ControlsHeight));
            UiKit.Card(controlsCard, "Back", Vector2.zero, new Vector2(ControlsWidth, ControlsHeight), UiKit.Surface, UiKit.RadiusPanel, UiKit.Line, UiKit.BorderWidth);
            float inner = ControlsWidth - 2f * ControlsPad;
            UiKit.OneLine(controlsCard, "Title", ControlsTitle, new Vector2(ControlsPad, 26f), new Vector2(inner - 200f, 48f), 34f, UiKit.Text, true);
            gotIt = UiKit.Button(controlsCard, "Got It", GotItWords, new Vector2(ControlsWidth - ControlsPad - 170f, 22f), new Vector2(170f, 56f), UiVariant.Secondary, HideControls, ControlsText);
            UiKit.OneLine(controlsCard, "Controllers Group", ControllersWords, new Vector2(ControlsPad, 92f), new Vector2(inner, 28f), UiKit.MinTextSize, UiKit.Muted, true);
            float cellW = (inner - 16f) / 2f, y = 128f;
            for (int i = 0; i < ControlsButtons.GetLength(0); i++)
            {
                string name = ControlsButtons[i, 0], words = ControlsButtons[i, 1];
                bool sign = name == QuestControllerHelp.MenuSign;
                var cell = UiKit.Block(controlsCard, "Button " + i, new Vector2(ControlsPad + (i % 2) * (cellW + 16f), y + (i / 2) * ControlsStep), new Vector2(cellW, ControlsRow),
                    UiKit.Surface2, 12f).rectTransform;
                if (sign) QuestControllerHelp.MenuGlyph(cell, new Vector2(20f, (ControlsRow - 26f) / 2f), 26f, UiKit.Accent);
                else UiKit.OneLine(cell, "Name", name, new Vector2(20f, 0f), new Vector2(150f, ControlsRow), ControlsText, UiKit.Accent, true);
                UiKit.OneLine(cell, "Words", words, new Vector2(176f, 0f), new Vector2(cellW - 190f, ControlsRow), ControlsText, UiKit.Text);
            }
            UiKit.OneLine(controlsCard, "Hands Group", HandsWords, new Vector2(ControlsPad, HandsTop - 36f), new Vector2(inner, 28f), UiKit.MinTextSize, UiKit.Muted, true);
            for (int i = 0; i < ControlsHands.GetLength(0); i++)
            {
                var row = UiKit.Block(controlsCard, "Gesture " + i, new Vector2(ControlsPad, HandsTop + i * HandStep), new Vector2(inner, HandRow), UiKit.Surface2, 12f).rectTransform;
                UiKit.OneLine(row, "Name", ControlsHands[i, 0], new Vector2(20f, 0f), new Vector2(ControlsHandWordsAt - 30f, HandRow), ControlsText, UiKit.Accent, true);
                UiKit.OneLine(row, "Words", ControlsHands[i, 1], new Vector2(ControlsHandWordsAt, 0f), new Vector2(inner - ControlsHandWordsAt - 16f, HandRow), ControlsText, UiKit.Text);
            }
            UiKit.OneLine(controlsCard, "During A Try", ControlsTryLine, new Vector2(ControlsPad, TryLineTop), new Vector2(inner, 32f), 24f, UiKit.Text);
            VoiceWords.Add(gotIt);
            controlsCard.gameObject.SetActive(false);
        }

        // Settings' "Show the guide", by the Controls group
        void BuildShowGuide(RectTransform settings)
        {
            showGuide = UiKit.Button(settings, "Show Guide", ShowGuideWords, SettingsShowGuide.position, SettingsShowGuide.size, UiVariant.Link, ShowControls, UiKit.MinTextSize, 0f);
            var words = showGuide.GetComponent<UiSkin>().Text;
            words.alignment = TextAlignmentOptions.MidlineRight;
            words.margin = Vector4.zero;
            words.color = UiKit.Accent;
            showGuide.gameObject.SetActive(HeadsetLinkStatus.Active);
        }

        void UpdateShowGuide()
        {
            if (showGuide != null && showGuide.gameObject.activeSelf != HeadsetLinkStatus.Active) showGuide.gameObject.SetActive(HeadsetLinkStatus.Active);
        }
    }
}
