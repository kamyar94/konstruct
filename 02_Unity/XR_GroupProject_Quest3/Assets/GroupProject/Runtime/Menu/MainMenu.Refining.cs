using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The Refining screen, over every page of the main menu while a run from the Refine tab refines
    public sealed partial class MainMenu
    {
        public const float RefCardW = 720f, RefCardH = 640f, RefPad = 40f, RefStagesTop = 228f, RefPausedTop = 452f, RefPitch = 34f, RefMark = 20f;
        public const float RefFailH = 270f, RefBarH = 36f, RefBarTop = 64f, RefBarTrackW = 220f;
        public const string StartRefiningWords = "Refining…", HideLabel = "Hide", ShowLabel = "Show";
        const int RefRows = 8;

        RectTransform refOverlay, refCard, refShadow, refRun, refFail, refTop;
        Image refDim, refFill, refTopFill;
        UiShapes refIcon, refFailIcon, refSpinner;
        TMP_Text refTitle, refSub, refPercent, refLeft, refStarted, refSilent, refFailLine, refTopWords;
        MiniChip refChip;
        RectTransform refPaused;
        Button refCancel;
        readonly List<(UiShapes mark, TMP_Text words, TMP_Text now)> refStages = new List<(UiShapes, TMP_Text, TMP_Text)>();
        float refFillAt;
        bool refStartBlocked;
        RefineRun refSeen;

        // For the tests
        public bool RefiningShown => refOverlay != null && refOverlay.gameObject.activeSelf;
        public bool RefiningBarShown => refTop != null && refTop.gameObject.activeSelf;
        public string RefiningCardKind => !RefiningShown ? "" : refRun.gameObject.activeSelf ? "run" : "failed";
        public string RefiningBarWords => refTopWords != null ? refTopWords.text : "";
        public string StartButtonWords => startButton != null ? startButton.GetComponent<UiSkin>().Text.text : "";
        public bool StartButtonUsable => startButton != null && startButton.interactable;
        public RectTransform RefiningCard => refCard;
        public string RefiningCancelWords => refCancel != null ? refCancel.GetComponent<UiSkin>().Text.text : "";

        void BuildRefining(RectTransform rt)
        {
            refOverlay = UiKit.Rect(rt, "Refining", Vector2.zero, Vector2.zero);
            UiKit.Fill(refOverlay);
            var dim = UiKit.Backdrop;
            dim.a = 0.7f;
            refDim = refOverlay.gameObject.AddComponent<Image>();
            refDim.color = dim;
            refDim.raycastTarget = true;
            refShadow = UiKit.Block(refOverlay, "Shadow", Vector2.zero, new Vector2(RefCardW + 24f, RefCardH + 24f), new Color(0f, 0f, 0f, 0.35f), 32f).rectTransform;
            refCard = UiKit.Card(refOverlay, "Card", Vector2.zero, new Vector2(RefCardW, RefCardH), UiKit.Surface, 20f, UiKit.Line, 1f).rectTransform;
            foreach (var r in new[] { refShadow, refCard }) r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            refRun = Group("Run");
            refFail = Group("Failed");
            BuildRefRun();
            BuildRefFail();
            refOverlay.gameObject.SetActive(false);

            refTop = UiKit.Card(root, "Refining Bar", new Vector2(BodyLeft, RefBarTop), new Vector2(BodyWidth, RefBarH), UiKit.Surface2, RefBarH / 2f, UiKit.LineStrong, 1f).rectTransform;
            var mark = UiKit.Shapes(refTop, "Mark", new Vector2(14f, 8f), new Vector2(20f, 20f));
            mark.raycastTarget = false;
            DrawRefineIcon(mark, 20f);
            refTopWords = UiKit.OneLine(refTop, "Words", "", new Vector2(44f, 0f), new Vector2(BodyWidth - 44f - RefBarTrackW - 120f, RefBarH), 14f, UiKit.Text, true);
            float trackX = BodyWidth - 100f - RefBarTrackW;
            UiKit.Block(refTop, "Track", new Vector2(trackX, RefBarH / 2f - 2f), new Vector2(RefBarTrackW, 4f), UiKit.Inset, 2f);
            refTopFill = UiKit.Block(refTop, "Track Fill", new Vector2(trackX, RefBarH / 2f - 2f), new Vector2(0f, 4f), UiKit.Accent, 2f);
            UiKit.Button(refTop, "Show", ShowLabel, new Vector2(BodyWidth - 84f, 4f), new Vector2(72f, 28f), UiVariant.Link, () => RefineService.Instance.HideRun(false), 14f, 8f);
            refTop.gameObject.SetActive(false);
            RefineService.RunEnded += OnRunEnded;
        }

        RectTransform Group(string name)
        {
            var g = UiKit.Rect(refCard, name, Vector2.zero, new Vector2(RefCardW, RefCardH));
            g.gameObject.SetActive(false);
            return g;
        }

        void BuildRefRun()
        {
            var g = refRun;
            UiKit.Circle(g, "Icon Disc", new Vector2(RefPad, 36f), 56f, UiKit.AccentSoft);
            refIcon = UiKit.Shapes(g, "Icon", new Vector2(RefPad + 12f, 48f), new Vector2(32f, 32f));
            DrawRefineIcon(refIcon, 32f);
            refTitle = UiKit.OneLine(g, "Title", "", new Vector2(112f, 38f), new Vector2(430f, 32f), 24f, UiKit.Text, true);
            refSub = UiKit.OneLine(g, "Subtitle", "", new Vector2(112f, 72f), new Vector2(430f, 20f), 14f, Text2);
            refChip = new MiniChip(g, "Steps", RefCardW - RefPad, 76f, true, 12f);
            UiKit.Button(g, "Hide", HideLabel, new Vector2(RefCardW - 16f - 64f, 12f), new Vector2(64f, 28f), UiVariant.Link, () => RefineService.Instance.HideRun(true), 13f, 8f);
            refPercent = UiKit.OneLine(g, "Percent", "", new Vector2(RefPad, 108f), new Vector2(160f, 72f), 56f, UiKit.Text, true);
            refLeft = UiKit.OneLine(g, "Time Left", "", new Vector2(208f, 118f), new Vector2(472f, 28f), 20f, UiKit.Text, true);
            refStarted = UiKit.OneLine(g, "Started", "", new Vector2(208f, 148f), new Vector2(472f, 20f), 14f, UiKit.Muted);
            UiKit.Block(g, "Bar Track", new Vector2(RefPad, 196f), new Vector2(RefCardW - 2f * RefPad, 12f), UiKit.Inset, 6f);
            refFill = UiKit.Block(g, "Bar", new Vector2(RefPad, 196f), new Vector2(0f, 12f), UiKit.Accent, 6f);
            for (int i = 0; i < RefRows; i++)
            {
                var mark = UiKit.Shapes(g, "Stage Mark " + i, Vector2.zero, new Vector2(RefMark, RefMark));
                mark.raycastTarget = false;
                var words = UiKit.OneLine(g, "Stage " + i, "", Vector2.zero, new Vector2(520f, 26f), 15f, UiKit.Muted);
                var now = UiKit.OneLine(g, "Stage Now " + i, "now", Vector2.zero, new Vector2(80f, 26f), 15f, UiKit.Accent, true, TextAlignmentOptions.MidlineRight);
                refStages.Add((mark, words, now));
            }
            refSilent = UiKit.OneLine(g, "Not Answering", "", new Vector2(RefPad, RefPausedTop - 30f), new Vector2(RefCardW - 2f * RefPad, 24f), 14f, UiKit.Caution, true);
            refPaused = UiKit.Card(g, "Paused", new Vector2(RefPad, RefPausedTop), new Vector2(RefCardW - 2f * RefPad, 84f), UiKit.Surface2, 12f, UiKit.CautionBorder, 1f).rectTransform;
            UiKit.Circle(refPaused, "Pause Disc", new Vector2(16f, 26f), 32f, UiKit.CautionFill);
            UiKit.Block(refPaused, "Pause Left", new Vector2(27f, 35f), new Vector2(4f, 14f), UiKit.Caution, 1.5f);
            UiKit.Block(refPaused, "Pause Right", new Vector2(33f, 35f), new Vector2(4f, 14f), UiKit.Caution, 1.5f);
            UiKit.OneLine(refPaused, "Paused Title", RefineService.PausedTitle, new Vector2(62f, 12f), new Vector2(RefCardW - 2f * RefPad - 78f, 22f), 15f, UiKit.Text, true);
            var line = UiKit.Paragraph(refPaused, "Paused Line", RefineService.PausedLine, new Vector2(62f, 36f), new Vector2(RefCardW - 2f * RefPad - 78f, 40f), 14f, Text2);
            line.lineSpacing = 0f;
            refCancel = UiKit.Button(g, "Cancel Refining", RefineService.CancelLabel, new Vector2(RefPad, 568f), new Vector2(260f, 44f), UiVariant.MenuSecondary,
                () => RefineService.Instance.CancelRun(), 14f, 10f);
            FitButton(refCancel, 220f);
            refSpinner = UiKit.Shapes(refCancel.transform, "Spinner", new Vector2(14f, 14f), new Vector2(16f, 16f));
            refSpinner.raycastTarget = false;
            refSpinner.gameObject.SetActive(false);
            UiKit.OneLine(g, "Say Cancel", RefineService.SayCancelLine, new Vector2(360f, 568f), new Vector2(RefCardW - RefPad - 360f, 44f), 13f, UiKit.Muted, false,
                TextAlignmentOptions.MidlineRight);
        }

        void BuildRefFail()
        {
            var g = refFail;
            UiKit.Circle(g, "Warning Disc", new Vector2(RefPad, 36f), 56f, UiKit.CautionFill);
            refFailIcon = UiKit.Shapes(g, "Warning", new Vector2(RefPad + 13f, 49f), new Vector2(30f, 30f));
            DrawWarning(refFailIcon, 30f);
            UiKit.OneLine(g, "Title", RefineService.StoppedWords.TrimEnd('.'), new Vector2(112f, 38f), new Vector2(RefCardW - 112f - RefPad, 32f), 24f, UiKit.Text, true);
            UiKit.OneLine(g, "Back On", RefineService.BackOnWords, new Vector2(112f, 72f), new Vector2(400f, 20f), 14f, UiKit.Safe, true);
            refFailLine = UiKit.Paragraph(g, "Reason", "", new Vector2(RefPad, 120f), new Vector2(RefCardW - 2f * RefPad, 48f), 15f, UiKit.Caution);
            refFailLine.lineSpacing = 0f;
            var size = new Vector2(200f, 44f);
            UiKit.Button(g, "Try Again", RefineService.TryAgainLabel, new Vector2(RefPad, 190f), size, UiVariant.MenuSecondary, RefTryAgain, 14f, 10f);
            UiKit.Button(g, "Close", "Close", new Vector2(RefCardW - RefPad - 200f, 190f), size, UiVariant.Primary, () => RefineService.Instance.CloseRun(), 14f, 10f);
        }

        // every frame

        void LateUpdate()
        {
            if (refOverlay == null) return;
            var service = RefineService.Instance;
            if (refineEditor != null && service.Editor != refineEditor) service.Editor = refineEditor;
            service.Tick(RefineService.TickClock);
            var run = service.Run;
            bool block = service.Refining;
            if (block || refStartBlocked)
            {
                refStartBlocked = block;
                if (startButton != null)
                {
                    UiKit.SetLabel(startButton, block ? StartRefiningWords : "Start VR");
                    if (block && UiKit.VariantOf(startButton) != UiVariant.MenuSecondary) UiKit.SetVariant(startButton, UiVariant.MenuSecondary);
                    var t = startButton.GetComponent<UiSkin>()?.Text;
                    if (t != null && block) t.color = UiKit.Muted;
                    startButton.interactable = !block;
                }
                if (startGo != null) startGo.interactable = !block;
                if (startGoVr != null) startGoVr.interactable = !block;
            }
            if (run != null && !run.Ended && !run.Hidden && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) service.HideRun(true);
            bool hidden = run != null && run.Hidden && !run.Ended && Visible;
            bool overlay = run != null && (run.Ended ? run.DoneCount == 0 : !hidden);
            bool bar = hidden;
            if (refOverlay.gameObject.activeSelf != overlay) refOverlay.gameObject.SetActive(overlay);
            if (refTop.gameObject.activeSelf != bar) refTop.gameObject.SetActive(bar);
            if (titleLine != null && titleLine.gameObject.activeSelf == bar) titleLine.gameObject.SetActive(!bar);
            if (bar && titleLine != null) LayRefBar(Mathf.Max(360f, titleLine.rectTransform.sizeDelta.x));
            if (overlay) refOverlay.SetAsLastSibling();
            if (bar) refTop.SetAsLastSibling();
            if (run != null) refSeen = run;
            if ((!overlay && !bar) || Time.unscaledTime < refFillAt) return;
            refFillAt = Time.unscaledTime + 0.1f;
            FillRefiningCard(run);
        }

        // A run's end with steps refined
        void OnRunEnded(RefineRun run)
        {
            if (run != null && run.DoneCount > 0) CheckAfterRun(run);
        }

        void FillRefiningCard(RefineRun run)
        {
            var service = RefineService.Instance;
            var item = run.Current;
            var s = service.StateOf(run, item);
            bool running = s != null && s.refine_state == "running";
            float p = running ? Mathf.Clamp01(s.refine_progress) : 0f;
            double left = s != null && s.refine_minutes_left >= 0f ? s.refine_minutes_left : -1;
            double started = running ? s.refine_started_unix : 0, now = CameraVideo.UnixNow;
            if (run.Hidden && !run.Ended && Visible)
            {
                string w = $"Refining {RefineService.PercentWords(p)} · {RefineService.ScreenTimeLeft(left)}";
                SetText(refTopWords, w);
                float tw = Mathf.Round(RefBarTrackW * p);
                refTopFill.rectTransform.sizeDelta = new Vector2(tw, 4f);
                if (refTopFill.gameObject.activeSelf != tw >= 4f) refTopFill.gameObject.SetActive(tw >= 4f);
                return;
            }
            bool failed = run.Ended;
            SetGroup(refRun, !failed);
            SetGroup(refFail, failed);
            float h = RefCardH;
            if (!failed)
            {
                SetText(refTitle, RefineService.RunTitle(item.Title));
                SetText(refSub, RefineService.RunSubtitle(item.Step, item.StepCount, item.TutorialTitle));
                refChip.Set(run.Total > 1 ? RefineService.RunChip(run.CurrentIndex + 1, run.Total) : "", UiTone.Resting);
                SetText(refPercent, RefineService.PercentWords(p));
                SetText(refLeft, RefineService.ScreenTimeLeft(left));
                SetText(refStarted, RefineService.StartedDoneWords(started, left, now));
                float w = Mathf.Round((RefCardW - 2f * RefPad) * p);
                refFill.rectTransform.sizeDelta = new Vector2(w, 12f);
                if (refFill.gameObject.activeSelf != w >= 12f) refFill.gameObject.SetActive(w >= 12f);
                float y = FillRefStages(RefineService.Stages(s)) + 10f;
                string silent = service.NotAnsweringLine;
                SetText(refSilent, silent);
                if (refSilent.gameObject.activeSelf != silent.Length > 0) refSilent.gameObject.SetActive(silent.Length > 0);
                if (silent.Length > 0)
                {
                    refSilent.rectTransform.anchoredPosition = new Vector2(RefPad, -y);
                    y += 32f;
                }
                if (refPaused.gameObject.activeSelf != run.TrackingPaused) refPaused.gameObject.SetActive(run.TrackingPaused);
                if (run.TrackingPaused)
                {
                    refPaused.anchoredPosition = new Vector2(RefPad, -y);
                    y += refPaused.sizeDelta.y + 22f;
                }
                else y += 12f;
                foreach (var name in new[] { "Cancel Refining", "Say Cancel" })
                {
                    var r = refRun.Find(name) as RectTransform;
                    if (r != null) r.anchoredPosition = new Vector2(r.anchoredPosition.x, -y);
                }
                h = y + 44f + 30f;
                UiKit.SetLabel(refCancel, run.Cancelling ? RefineService.ResumingLabel : RefineService.CancelLabel);
                refCancel.interactable = !run.Cancelling;
                if (refSpinner.gameObject.activeSelf != run.Cancelling) refSpinner.gameObject.SetActive(run.Cancelling);
                if (run.Cancelling) DrawSpinner(refSpinner, 16f, Time.unscaledTime);
            }
            else
            {
                var f = run.Items.Find(i => i.End == RefineRun.Outcome.Failed || i.End == RefineRun.Outcome.Gone) ?? run.Items[0];
                SetText(refFailLine, RefineService.RunFailedLine(f.Title, f.Message));
                h = RefFailH;
            }
            refCard.sizeDelta = new Vector2(RefCardW, h);
            refShadow.sizeDelta = new Vector2(RefCardW + 24f, h + 24f);
            refShadow.anchoredPosition = new Vector2(0f, -6f);
            refRun.sizeDelta = refFail.sizeDelta = new Vector2(RefCardW, h);
        }

        void LayRefBar(float width)
        {
            if (Mathf.Abs(refTop.sizeDelta.x - width) < 0.5f) return;
            refTop.sizeDelta = new Vector2(width, RefBarH);
            float trackX = width - 100f - RefBarTrackW;
            refTopWords.rectTransform.sizeDelta = new Vector2(Mathf.Max(120f, trackX - 56f), RefBarH);
            foreach (var name in new[] { "Track", "Track Fill" })
            {
                var r = refTop.Find(name) as RectTransform;
                if (r != null) r.anchoredPosition = new Vector2(trackX, r.anchoredPosition.y);
            }
            var show = refTop.Find("Show") as RectTransform;
            if (show != null) show.anchoredPosition = new Vector2(width - 84f, show.anchoredPosition.y);
        }

        static void SetGroup(RectTransform g, bool on)
        {
            if (g.gameObject.activeSelf != on) g.gameObject.SetActive(on);
        }

        static void SetText(TMP_Text t, string text)
        {
            if (t != null && t.text != text) t.text = text;
        }

        // The stages' rows, 34 apart
        float FillRefStages(List<(string words, RefineService.StageMark mark)> stages)
        {
            float pitch = RefPitch;
            for (int i = 0; i < refStages.Count; i++)
            {
                var (mark, words, nowWord) = refStages[i];
                bool on = i < stages.Count;
                if (mark.gameObject.activeSelf != on) mark.gameObject.SetActive(on);
                if (words.gameObject.activeSelf != on) words.gameObject.SetActive(on);
                bool isNow = on && stages[i].mark == RefineService.StageMark.Now;
                if (nowWord.gameObject.activeSelf != isNow) nowWord.gameObject.SetActive(isNow);
                if (!on) continue;
                float y = RefStagesTop + i * pitch;
                ((RectTransform)mark.transform).anchoredPosition = new Vector2(RefPad, -(y + 3f));
                words.rectTransform.anchoredPosition = new Vector2(RefPad + 30f, -y);
                nowWord.rectTransform.anchoredPosition = new Vector2(RefCardW - RefPad - 80f, -y);
                SetText(words, stages[i].words);
                var m = stages[i].mark;
                words.color = m == RefineService.StageMark.Now ? UiKit.Text : m == RefineService.StageMark.Done ? Text2 : UiKit.Muted;
                words.fontStyle = m == RefineService.StageMark.Now ? FontStyles.Bold : FontStyles.Normal;
                TrainerTablet.DrawStageMark(mark, RefMark, m);
            }
            return RefStagesTop + stages.Count * pitch;
        }

        void RefTryAgain()
        {
            var service = RefineService.Instance;
            var run = service.Run;
            if (run == null) return;
            var steps = new List<(string, int)>();
            foreach (var i in run.Items) if (i.End != RefineRun.Outcome.Done) steps.Add((i.TutorialId, i.Step));
            service.CloseRun();
            if (LaunchSteps(steps)) Narrator.Announce(RefineService.StartedWords);
        }

        // The refine mark
        public static void DrawRefineIcon(UiShapes g, float size)
        {
            g.Clear();
            g.Feather = 0.6f;
            var c = new Vector2(size / 2f, size / 2f);
            g.Disc(c, size * 0.17f, UiKit.Accent);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                g.Line(c + d * size * 0.3f, c + d * size * 0.44f, size * 0.07f, UiKit.Accent);
            }
            g.Commit();
        }

        public static void DrawWarning(UiShapes g, float size)
        {
            g.Clear();
            g.Feather = 0.6f;
            float w = size * 0.08f;
            var top = new Vector2(size * 0.5f, size * 0.1f);
            var left = new Vector2(size * 0.08f, size * 0.86f);
            var right = new Vector2(size * 0.92f, size * 0.86f);
            g.Line(top, left, w, UiKit.Caution);
            g.Line(left, right, w, UiKit.Caution);
            g.Line(right, top, w, UiKit.Caution);
            g.Line(new Vector2(size * 0.5f, size * 0.38f), new Vector2(size * 0.5f, size * 0.6f), w, UiKit.Caution);
            g.Disc(new Vector2(size * 0.5f, size * 0.72f), w * 0.7f, UiKit.Caution);
            g.Commit();
        }

        // A small turning arc
        static void DrawSpinner(UiShapes g, float size, float time)
        {
            g.Clear();
            g.Feather = 0.6f;
            float start = (time * 360f) % 360f;
            g.Arc(new Vector2(size / 2f, size / 2f), size / 2f - 2f, start, start + 270f, 2.5f, UiKit.Muted);
            g.Commit();
        }
    }
}
