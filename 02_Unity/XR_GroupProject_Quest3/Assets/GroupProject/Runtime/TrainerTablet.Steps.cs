using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // A Learn step's start, its try and its end on the tablet
    public sealed partial class TrainerTablet
    {
        public const string FirstTryChip = "Your first try at this step", WatchBothLine = "Watch both, then start when ready.";
        public const string StepTimelineLabel = "This step, on the demonstrator", TryTimelineLabel = "Your try beside the correct way";
        // The start count on the tablet
        public const float CountDiscSize = 176f, CountTextSize = 112f;
        // The count on a solid card over the dials
        public const float CountCardWidth = 520f, CountCardRadius = 24f, CountCardCentre = 470f, CountCardPad = 16f;
        public const float CountCardEnding = 300f, CountCardStart = 224f, CountCardStill = 60f;
        // The step start's parts from the chip down
        public const float StepTitleTop = 184f, StepBodyTop = 236f, StepBodyHeight = 160f, StepHintTop = 356f, StepTimelineTop = 404f;
        public const float WholeTaskTop = 544f, WholeTaskWidth = 300f, WholeTaskHeight = 72f;
        // The try's bottom row
        public const float TryRowTop = 632f, TryRowHeight = 84f, ResetWidth = 288f, StopWidth = 600f;
        public const float TryTimelineTop = 192f, AdviceTop = 336f, AdviceHeight = 176f, EndRowTop = 636f, EndRowHeight = 80f;

        TMP_Text demoHeader, demoStepTitle, demoBody, demoHint, demoNote;
        RectTransform demoBodyView;
        UnityEngine.UI.ScrollRect demoBodyScroll;

        // The description's field
        void LayDemoBody(bool hint)
        {
            float view = hint ? StepHintTop - StepBodyTop - 6f : StepBodyHeight;
            demoBodyView.sizeDelta = new Vector2(904f, view);
            float need = Mathf.Ceil(demoBody.GetPreferredValues(demoBody.text, 904f, 0f).y) + 2f;
            var r = demoBody.rectTransform;
            r.sizeDelta = new Vector2(904f, Mathf.Max(view, need));
            r.anchoredPosition = new Vector2(r.anchoredPosition.x, 0f);
            if (demoBodyScroll != null) demoBodyScroll.verticalNormalizedPosition = 1f;
        }
        UiChip demoChip;
        Button demoWatch;
        PlaybackTimeline demoTimeline;
        TMP_Text feedbackHeader, adviceText;
        UiChip feedbackChip;
        Button feedbackNext, feedbackAgain;
        Image adviceCard;
        PlaybackTimeline feedbackTimeline;
        string feedbackText = "", feedbackSpoken = "";
        readonly Dictionary<Page, (Image disc, TMP_Text word)> countDiscs = new Dictionary<Page, (Image, TMP_Text)>();
        readonly Dictionary<Page, Image> countCards = new Dictionary<Page, Image>();
        // While a try's end count runs
        readonly Dictionary<Page, TMP_Text> countLines = new Dictionary<Page, TMP_Text>(), countTitles = new Dictionary<Page, TMP_Text>();
        readonly Dictionary<Page, UiShapes> countRings = new Dictionary<Page, UiShapes>();
        public const float CountRingWidth = 6f, CountRingGap = 8f;

        public static string StepStartTitle(int step, int count) => $"Step {step + 1} of {Mathf.Max(1, count)}";

        public static string StepEndTitle(int step) => $"Step {step + 1} done";

        public static string TryChip(int attempt) => $"Try {attempt}";

        public static string PracticeTitle(int step, int count, int attempt) =>
            count > 1 ? $"Step {step + 1} of {count}, try {attempt}" : TryChip(attempt);

        void BuildDemo()
        {
            var rt = NewPage(Page.Demo, "", "Home", () => flow.BackToMenu(), out demoHeader);
            demoChip = new UiChip(rt, "Step", new Vector2(48f, 124f), 48f);
            demoStepTitle = UiKit.Title(rt, "Step Title", "", new Vector2(48f, StepTitleTop), new Vector2(904f - SpeakerButton.Size - 16f, 44f), UiKit.SizeBody);
            SpeakerButton.Build(rt, "Read", new Vector2(952f - SpeakerButton.Size, StepBodyTop - SpeakerButton.Size),
                () => StepCompare.ForSpeech(demoStepTitle.text + ". " + demoBody.text + (demoHint.gameObject.activeSelf ? " " + demoHint.text : "")));
            demoBodyView = UiKit.Rect(rt, "Body View", new Vector2(48f, StepBodyTop), new Vector2(904f, StepBodyHeight));
            demoBodyView.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var hit = demoBodyView.gameObject.AddComponent<UnityEngine.UI.Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            demoBody = UiKit.Paragraph(demoBodyView, "Body", "", Vector2.zero, new Vector2(904f, StepBodyHeight), UiKit.SizeBody, UiKit.Muted);
            demoBodyScroll = demoBodyView.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            demoBodyScroll.viewport = demoBodyView;
            demoBodyScroll.content = demoBody.rectTransform;
            demoBodyScroll.horizontal = false;
            demoBodyScroll.vertical = true;
            demoBodyScroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
            demoBodyScroll.scrollSensitivity = 24f;
            demoHint = UiKit.OneLine(rt, "Hint", WatchBothLine, new Vector2(48f, StepHintTop), new Vector2(904f, 40f), UiKit.SizeBody, UiKit.Muted);
            demoTimeline = PlaybackTimeline.Build(rt, "Timeline", new Vector2(48f, StepTimelineTop), StepTimelineLabel,
                () => flow != null ? flow.Replay : null, () => flow != null && flow.PreviousTry != null ? flow.PreviousTry.Comparison : null);
            demoWatch = LearnGlyphs.Button(rt, "Whole Task", WatchLabel, new Vector2(48f, WholeTaskTop), new Vector2(WholeTaskWidth, WholeTaskHeight),
                UiVariant.Secondary, ToggleWatch, LearnGlyphs.Kind.Play);
            demoNote = UiKit.OneLine(rt, "Object Note", "", new Vector2(48f + WholeTaskWidth + 16f, WholeTaskTop), new Vector2(904f - WholeTaskWidth - 16f, WholeTaskHeight),
                UiKit.SizeCaption, UiKit.Muted);
            Primary(rt, "Start", "Start", () => flow.Next());
            BuildCount(Page.Demo, rt);
        }

        // The start count's card, over the page's middle
        void BuildCount(Page p, RectTransform page)
        {
            var card = UiKit.Card(page, "Count Card", new Vector2(500f - CountCardWidth / 2f, CountCardCentre - CountCardEnding / 2f), new Vector2(CountCardWidth, CountCardEnding),
                UiKit.Surface2, CountCardRadius, UiKit.LineStrong, 1f);
            card.raycastTarget = false;
            card.gameObject.SetActive(false);
            countCards[p] = card;
            var inside = card.transform;
            float ringBox = CountDiscSize + 2f * CountRingGap;
            var ring = UiKit.Shapes(inside, "Count Ring", new Vector2(CountCardWidth / 2f - ringBox / 2f, CountCardPad), new Vector2(ringBox, ringBox));
            ring.raycastTarget = false;
            ring.gameObject.SetActive(false);
            countRings[p] = ring;
            var disc = UiKit.Circle(inside, "Count Disc", new Vector2(CountCardWidth / 2f - CountDiscSize / 2f, CountCardPad + CountRingGap), CountDiscSize, UiKit.Inset);
            disc.raycastTarget = false;
            var word = UiKit.OneLine(disc.transform, "Count", "", Vector2.zero, new Vector2(CountDiscSize, CountDiscSize), CountTextSize, UiKit.Text, true, TextAlignmentOptions.Center);
            word.raycastTarget = false;
            countDiscs[p] = (disc, word);
            var title = UiKit.OneLine(inside, "Count Title", HandsFreeRecording.EndTitle, new Vector2(CountCardPad, CountCardPad + ringBox + 8f),
                new Vector2(CountCardWidth - 2f * CountCardPad, 40f), UiKit.SizeBody, UiKit.Text, true, TextAlignmentOptions.Center);
            title.raycastTarget = false;
            title.gameObject.SetActive(false);
            countTitles[p] = title;
            var line = UiKit.OneLine(inside, "Count Line", HandsFreeRecording.KeepGoingLine, new Vector2(CountCardPad, CountLineTop),
                new Vector2(CountCardWidth - 2f * CountCardPad, 28f), UiKit.SizeCaption, MainMenu.Text2, false, TextAlignmentOptions.Center);
            line.raycastTarget = false;
            line.gameObject.SetActive(false);
            countLines[p] = line;
        }

        // The end count's line on its card
        const float CountLineTop = CountCardPad + CountDiscSize + 2f * CountRingGap + 8f + 40f;

        public string LearnCountWord
        {
            get
            {
                var hands = HandsFreeRecording.Instance;
                if (hands != null && (hands.CountingForLearn || hands.EndingTry)) return hands.CountWord;
                return flow != null ? flow.RestartWord : "";
            }
        }

        // Every frame on the step start and the try page
        void UpdateCount()
        {
            if (!countDiscs.TryGetValue(page, out var c) || !countCards.TryGetValue(page, out var card)) return;
            string word = LearnCountWord;
            bool on = word.Length > 0;
            var hands = HandsFreeRecording.Instance;
            bool ending = on && hands != null && hands.EndingTry, still = !on && hands != null && hands.StillGoing;
            bool shown = on || still;
            if (card.gameObject.activeSelf != shown) card.gameObject.SetActive(shown);
            if (c.disc.gameObject.activeSelf != on) c.disc.gameObject.SetActive(on);
            if (!shown) return;
            if (on && c.word.text != word) c.word.text = word;
            if (c.word.color != UiKit.Text) c.word.color = UiKit.Text;
            if (countRings.TryGetValue(page, out var ring))
            {
                if (ring.gameObject.activeSelf != ending) ring.gameObject.SetActive(ending);
                if (ending) DrawCountRing(ring, CountDiscSize + 2f * CountRingGap, hands.EndSecondLeft);
            }
            if (countTitles.TryGetValue(page, out var title) && title.gameObject.activeSelf != ending) title.gameObject.SetActive(ending);
            if (countLines.TryGetValue(page, out var line))
            {
                bool show = ending || still;
                if (line.gameObject.activeSelf != show) line.gameObject.SetActive(show);
                string text = ending ? HandsFreeRecording.KeepGoingLine : HandsFreeRecording.StillGoingLine;
                if (show && line.text != text) line.text = text;
                float top = still ? CountCardPad : CountLineTop;
                if (show && Mathf.Abs(-line.rectTransform.anchoredPosition.y - top) > 0.5f)
                    UiKit.Place(line.rectTransform, new Vector2(CountCardPad, top), new Vector2(CountCardWidth - 2f * CountCardPad, 28f));
            }
            float height = ending ? CountCardEnding : on ? CountCardStart : CountCardStill;
            if (Mathf.Abs(card.rectTransform.sizeDelta.y - height) > 0.5f)
                UiKit.Place(card.rectTransform, new Vector2(500f - CountCardWidth / 2f, CountCardCentre - height / 2f), new Vector2(CountCardWidth, height));
        }

        public static void DrawCountRing(UiShapes g, float box, float left)
        {
            g.Clear();
            g.Feather = 0.75f;
            float r = box / 2f - CountRingWidth / 2f;
            var c = new Vector2(box / 2f, box / 2f);
            g.Ring(c, r, CountRingWidth, new Color(UiKit.Line.r, UiKit.Line.g, UiKit.Line.b, 0.6f));
            if (left > 0.005f) g.Arc(c, r, -90f, -90f + 360f * Mathf.Clamp01(left), CountRingWidth, UiKit.Accent);
            g.Commit();
        }

        void FillStepStart()
        {
            var task = flow.Task;
            demoHeader.text = StepStartTitle(flow.Step, task.steps.Count);
            bool first = flow.PreviousTry == null;
            demoChip.Set(first ? FirstTryChip : TryChip(flow.Trial), UiTone.Accent);
            demoStepTitle.text = string.IsNullOrWhiteSpace(flow.CurrentStep.title) ? $"Step {flow.Step + 1}" : flow.CurrentStep.title;
            if (first)
            {
                demoBody.text = string.IsNullOrWhiteSpace(flow.CurrentStep.description) ? task.description : flow.CurrentStep.description;
                demoBody.color = UiKit.Muted;
            }
            else
            {
                demoBody.text = flow.StepStartSentence;
                demoBody.color = UiKit.Text;
            }
            demoHint.gameObject.SetActive(!first);
            LayDemoBody(!first);
            demoTimeline.Fill();
        }

        void UpdateStepStart()
        {
            RefreshWatch(demoWatch);
            SetNote(demoNote, flow.Step);
        }

        void BuildFeedback()
        {
            var rt = NewPage(Page.Feedback, "", "Home", () => flow.BackToMenu(), out feedbackHeader);
            feedbackChip = new UiChip(rt, "Try", new Vector2(48f, 124f), 48f);
            SpeakerButton.Build(rt, "Read", new Vector2(952f - SpeakerButton.Size, 116f), () => feedbackSpoken);
            feedbackTimeline = PlaybackTimeline.Build(rt, "Timeline", new Vector2(48f, TryTimelineTop), TryTimelineLabel,
                () => flow != null ? flow.Replay : null, () => flow != null ? flow.StepEnd : null);
            adviceCard = UiKit.VerdictCard(rt, "Advice", new Vector2(48f, AdviceTop), new Vector2(904f, AdviceHeight), UiKit.Resting, out var adviceArea);
            adviceText = UiKit.Paragraph(adviceArea, "Text", "", Vector2.zero, new Vector2(874f, AdviceHeight), UiKit.SizeBody, UiKit.Text, TextAlignmentOptions.MidlineLeft);
            UiKit.Fill(adviceText.rectTransform);
            adviceText.margin = new Vector4(28f, 14f, 28f, 14f);
            feedbackAgain = LearnGlyphs.Button(rt, "Again", "Again", new Vector2(48f, EndRowTop), new Vector2(444f, EndRowHeight), UiVariant.Secondary,
                () => flow.TryStepAgain(), LearnGlyphs.Kind.Restart);
            feedbackNext = UiKit.Button(rt, "Finish", "Finish", new Vector2(508f, EndRowTop), new Vector2(444f, EndRowHeight), UiVariant.Primary, () => flow.Next());
            if (flow != null) flow.Problem += text => Notice(text);
        }

        void FillStepEnd()
        {
            var c = flow.StepEnd;
            feedbackHeader.text = StepEndTitle(flow.Step);
            feedbackChip.Set(TryChip(flow.Trial), UiTone.Accent);
            feedbackText = flow.FeedbackText();
            string first = c != null && c.Sentence.Length > 0 ? c.Sentence : flow.Current.Advice();
            string second = c?.Second;
            string spoken = JointCorrectionRule.Summary(flow.LastTry?.Corrections);
            adviceText.text = (string.IsNullOrEmpty(second) ? first : first + "\n" + (c.SecondGood ? UiKit.Tinted(second, UiKit.Safe) : second)) +
                              (spoken.Length > 0 ? "\n" + UiKit.Tinted($"<size=26>{spoken}</size>", UiKit.Muted) : "");
            var bar = UiKit.VerdictBar(adviceCard);
            if (bar != null) bar.color = UiKit.ToneColor(c != null ? c.Tone : UiTone.Resting);
            UiKit.SetLabel(feedbackNext, flow.LastStep ? "Finish" : "Next");
            feedbackSpoken = StepCompare.ForSpeech((string.IsNullOrEmpty(second) ? first : first + " " + second) + (spoken.Length > 0 ? " " + spoken : ""));
            feedbackTimeline.Fill();
        }

        // The page's timeline follows the playback every frame
        void UpdateTimeline()
        {
            if (page == Page.Demo) demoTimeline?.Tick();
            else if (page == Page.Feedback) feedbackTimeline?.Tick();
        }
    }

    // A small target with no fill of its own
    [DisallowMultipleComponent]
    public sealed class UiLink : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        Graphic target;
        Color normal, hover;

        public System.Action Entered;

        public static UiLink Attach(GameObject go, Graphic target, Color normal, Color hover)
        {
            var l = go.GetComponent<UiLink>();
            if (l == null) l = go.AddComponent<UiLink>();
            l.target = target;
            l.normal = normal;
            l.hover = hover;
            if (target != null) target.color = normal;
            return l;
        }

        public void OnPointerEnter(PointerEventData e)
        {
            if (target != null) target.color = hover;
            UiSound.Hover(e);
            Entered?.Invoke();
        }

        public void OnPointerExit(PointerEventData e)
        {
            if (target != null) target.color = normal;
        }

        public void OnPointerClick(PointerEventData e) => UiSound.Click(e);

        void OnDisable()
        {
            if (target != null) target.color = normal;
        }
    }
}
