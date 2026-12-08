using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // A notice over whatever page shows
    public sealed partial class TrainerTablet
    {
        RectTransform noticeRoot;
        TMP_Text noticeText;
        Button noticeYes, noticeNo;
        string noticeYesWord = "", noticeNoWord = "";
        public const string AddItWord = "add it", NoBoxWord = "no box", RecordWithoutWord = "record without", NoBoxLabel = "No box";
        public static readonly string[] AddItWords = { AddItWord, "add the box", "add", "yes" },
                                        NoBoxWords = { NoBoxWord, RecordWithoutWord, "without", "no" };
        public const string SayAddItLine = "Say “add it”, or “no box”.";
        // The trim's notice
        public const string KeepCutLabel = "Keep the cut", KeepAllLabel = "Keep it all";
        public static readonly string[] KeepCutWords = { "keep the cut", "yes" }, KeepAllWords = { "keep it all", "no" };
        // The trim's modal
        public const string CheckCutTitle = "Check the cut";
        public const float TimelineTop = 392f, TimelineHeight = 16f, PlayLeft = 128f, PlaySize = 64f, BarLeft = 208f, BarWidth = 664f, PlayheadSize = 26f;
        UiShapes noticeTimeline, noticePlayhead;
        TMP_Text noticeTimeStart, noticeTimeEnd, noticeTitle, noticeCutStart, noticeCutEnd;
        Button noticePlay;
        TutorialEditor.Trimmed asked;
        bool trimAsked;
        public bool TrimShown => trimAsked && NoticeShown;
        public float PlayheadX => noticePlayhead != null ? ((RectTransform)noticePlayhead.transform).anchoredPosition.x : 0f;

        public bool NoticeShown => noticeRoot != null && noticeRoot.gameObject.activeSelf;
        public string NoticeText => noticeText != null ? noticeText.text : "";
        public Button NoticeYes => noticeYes;
        public Button NoticeNo => noticeNo;

        void BuildNotice()
        {
            noticeRoot = UiKit.Rect(area, "Notice", Vector2.zero, new Vector2(W, H));
            UiKit.Fill(noticeRoot);
            UiKit.Card(noticeRoot, "Shade", Vector2.zero, new Vector2(W, H), new Color(UiKit.Backdrop.r, UiKit.Backdrop.g, UiKit.Backdrop.b, 0.9f), UiKit.RadiusPanel);
            UiKit.Card(noticeRoot, "Card", new Vector2(80f, 170f), new Vector2(840f, 420f), UiKit.Surface2, UiKit.RadiusCard);
            noticeText = UiKit.Paragraph(noticeRoot, "Text", "", new Vector2(128f, 210f), new Vector2(744f, 230f), UiKit.SizeBody, UiKit.Text);
            noticeYes = UiKit.Button(noticeRoot, "Notice Yes", "OK", new Vector2(128f, 468f), new Vector2(744f, 88f), UiVariant.Primary, null);
            noticeNo = UiKit.Button(noticeRoot, "Notice No", "", new Vector2(508f, 468f), new Vector2(364f, 88f), UiVariant.Secondary, null);
            noticeTitle = UiKit.OneLine(noticeRoot, "Title", CheckCutTitle, new Vector2(128f, 200f), new Vector2(744f, 48f), 36f, UiKit.Text, true);
            noticeTimeline = UiKit.Shapes(noticeRoot, "Timeline", new Vector2(BarLeft, TimelineTop), new Vector2(BarWidth, TimelineHeight));
            noticeTimeline.raycastTarget = false;
            noticePlayhead = UiKit.Shapes(noticeRoot, "Playhead", new Vector2(BarLeft, TimelineTop + TimelineHeight / 2f - PlayheadSize / 2f), new Vector2(PlayheadSize, PlayheadSize));
            noticePlayhead.raycastTarget = false;
            noticePlay = LearnGlyphs.Button(noticeRoot, "Notice Play", "", new Vector2(PlayLeft, TimelineTop + TimelineHeight / 2f - PlaySize / 2f), new Vector2(PlaySize, PlaySize),
                UiVariant.Secondary, PlayKept, LearnGlyphs.Kind.Play);
            noticeCutStart = UiKit.OneLine(noticeRoot, "Cut Start", "", new Vector2(BarLeft, TimelineTop - 30f), new Vector2(200f, 26f), UiKit.SizeCaption, UiKit.Muted);
            noticeCutEnd = UiKit.OneLine(noticeRoot, "Cut End", "", new Vector2(BarLeft + BarWidth - 200f, TimelineTop - 30f), new Vector2(200f, 26f), UiKit.SizeCaption, UiKit.Muted,
                false, TextAlignmentOptions.MidlineRight);
            noticeTimeStart = UiKit.OneLine(noticeRoot, "Timeline Start", "0 s", new Vector2(BarLeft, TimelineTop + TimelineHeight + 6f), new Vector2(200f, 28f), UiKit.SizeCaption, UiKit.Muted);
            noticeTimeEnd = UiKit.OneLine(noticeRoot, "Timeline End", "", new Vector2(BarLeft + BarWidth - 200f, TimelineTop + TimelineHeight + 6f), new Vector2(200f, 28f), UiKit.SizeCaption, UiKit.Muted,
                false, TextAlignmentOptions.MidlineRight);
            ShowTimeline(false);
            noticeRoot.gameObject.SetActive(false);
            VoiceWords.AddOverlay(noticeRoot);
            VoiceWords.Add(noticeYes, () => noticeYesWord);
            VoiceWords.Add(noticeNo, () => noticeNoWord);
            if (flow != null && flow.Editor != null)
            {
                flow.Editor.Problem += text => Notice(text);
                flow.Editor.LeaveAsked += AskLeave;
            }
        }

        // A message that stays until OK is pressed
        public void Notice(string text, Action ok = null) => ShowNotice(text, "OK", ok, null, null);

        // A choice
        public void Confirm(string text, string yes, Action onYes, string no, Action onNo, string[] yesWords = null, string[] noWords = null) =>
            ShowNotice(text, yes, onYes, no, onNo, yesWords, noWords);

        void ShowNotice(string text, string yes, Action onYes, string no, Action onNo, string[] yesWords = null, string[] noWords = null)
        {
            if (noticeRoot == null) return;
            ShowTimeline(false);
            noticeYesWord = yesWords != null && yesWords.Length > 0 ? yesWords[0] : "";
            noticeNoWord = noWords != null && noWords.Length > 0 ? noWords[0] : "";
            VoiceWords.Also(noticeYes, yesWords != null && yesWords.Length > 1 ? yesWords[1..] : null);
            VoiceWords.Also(noticeNo, noWords != null && noWords.Length > 1 ? noWords[1..] : null);
            noticeText.text = text;
            Wire(noticeYes, yes, onYes);
            bool two = no != null;
            noticeNo.gameObject.SetActive(two);
            if (two) Wire(noticeNo, no, onNo);
            UiKit.Place((RectTransform)noticeYes.transform, new Vector2(128f, 468f), new Vector2(two ? 364f : 744f, 88f));
            noticeRoot.SetAsLastSibling();
            noticeRoot.gameObject.SetActive(true);
            Narrator.Announce(text);
        }

        public void AskTrim(TutorialEditor.Trimmed t)
        {
            var ed = flow != null ? flow.Editor : null;
            if (ed == null || !t.Any) return;
            ShowNotice(TrimWords(t.CutStart, t.CutEnd), KeepCutLabel, () => { trimAsked = false; ed.KeepTheCut(); }, KeepAllLabel, () => { trimAsked = false; ed.KeepItAll(); },
                KeepCutWords, KeepAllWords);
            asked = t;
            trimAsked = true;
            ShowTimeline(true);
            noticeTimeEnd.text = $"{t.Seconds:0.0} s";
            noticeCutStart.text = t.CutStart >= 0.05f ? $"{t.CutStart:0.0} s cut" : "";
            noticeCutEnd.text = t.CutEnd >= 0.05f ? $"{t.CutEnd:0.0} s cut" : "";
            DrawTimeline(noticeTimeline, BarWidth, TimelineHeight, t.CutStart / Mathf.Max(0.01f, t.Seconds), t.CutEnd / Mathf.Max(0.01f, t.Seconds));
            DrawPlayhead();
            TickTrim();
        }

        void PlayKept()
        {
            if (flow != null && flow.Editor != null) flow.Editor.PlayStep();
        }

        void DrawPlayhead()
        {
            var g = noticePlayhead;
            g.Clear();
            g.Feather = 0.75f;
            g.Disc(new Vector2(PlayheadSize / 2f, PlayheadSize / 2f), PlayheadSize / 2f, UiKit.Text);
            g.Disc(new Vector2(PlayheadSize / 2f, PlayheadSize / 2f), PlayheadSize / 2f - 3f, UiKit.Accent);
            g.Commit();
        }

        // Each frame while the trim's notice shows
        void TickTrim()
        {
            if (!trimAsked || noticePlayhead == null) return;
            if (!NoticeShown)
            {
                trimAsked = false;
                return;
            }
            float a = asked.CutStart / Mathf.Max(0.01f, asked.Seconds), b = 1f - asked.CutEnd / Mathf.Max(0.01f, asked.Seconds);
            var demo = flow != null ? flow.Demonstrator : null;
            float p = demo != null && demo.Playback is RecordingBodySource r ? Mathf.Clamp01(r.Progress) : 0f;
            float x = BarLeft + (a + (b - a) * p) * BarWidth - PlayheadSize / 2f;
            ((RectTransform)noticePlayhead.transform).anchoredPosition = new Vector2(x, -(TimelineTop + TimelineHeight / 2f - PlayheadSize / 2f));
        }

        public static string TrimWords(float cutStart, float cutEnd)
        {
            bool a = cutStart >= 0.05f, b = cutEnd >= 0.05f;
            string s = a ? $"{cutStart:0.0} s of standing still at the start" : "", e = b ? $"{cutEnd:0.0} s at the end" : "";
            if (a && b) return $"Cut {s} and {e}.";
            if (a) return $"Cut {s}.";
            return b ? $"Cut {cutEnd:0.0} s of standing still at the end." : "";
        }

        void ShowTimeline(bool on)
        {
            if (noticeTimeline == null) return;
            foreach (var c in new Component[] { noticeTimeline, noticeTimeStart, noticeTimeEnd, noticeTitle, noticePlayhead, noticePlay, noticeCutStart, noticeCutEnd })
                if (c != null && c.gameObject.activeSelf != on) c.gameObject.SetActive(on);
            // The title above the line, and the text gives the timeline its room
            UiKit.Place(noticeText.rectTransform, new Vector2(128f, on ? 256f : 210f), new Vector2(744f, on ? TimelineTop - 256f - 40f : 230f));
            if (!on) trimAsked = false;
        }

        public static void DrawTimeline(UiShapes g, float w, float h, float cutStartShare, float cutEndShare)
        {
            g.Clear();
            g.Feather = 0.5f;
            float a = Mathf.Clamp01(cutStartShare) * w, b = w - Mathf.Clamp01(cutEndShare) * w;
            void Box(float x0, float x1, Color c)
            {
                if (x1 - x0 < 0.5f) return;
                g.Triangle(new Vector2(x0, 0f), new Vector2(x1, 0f), new Vector2(x1, h), c);
                g.Triangle(new Vector2(x0, 0f), new Vector2(x1, h), new Vector2(x0, h), c);
            }
            void Hatch(float x0, float x1)
            {
                Box(x0, x1, UiKit.Inset);
                for (float x = x0 - h; x < x1; x += 8f)
                {
                    float sx = Mathf.Max(x0, x), ex = Mathf.Min(x1, x + h);
                    if (ex - sx < 0.5f) continue;
                    g.Line(new Vector2(sx, h - (sx - x)), new Vector2(ex, h - (ex - x)), 1.5f, UiKit.Muted, false);
                }
            }
            Hatch(0f, a);
            Box(a, b, UiKit.Accent);
            Hatch(b, w);
            g.Commit();
        }

        void Wire(Button button, string label, Action action)
        {
            UiKit.SetLabel(button, label);
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() =>
            {
                noticeRoot.gameObject.SetActive(false);
                action?.Invoke();
            });
        }

        // Leaving Teach with unsaved recordings
        void AskLeave()
        {
            var ed = flow.Editor;
            Confirm("This tutorial is not saved yet. Keep it, or discard its recordings?",
                "Keep", () => { if (ed.Save()) flow.BackToMenu(); },
                "Discard", () => { ed.Discard(); flow.BackToMenu(); });
        }

        void OfferDraft()
        {
            var ed = flow != null ? flow.Editor : null;
            var draft = ed != null ? ed.PendingDraft : null;
            if (draft == null || ed.HasUnsavedRecordings || NoticeShown) return;
            string title = string.IsNullOrWhiteSpace(draft.Tutorial.title) ? "" : $", “{draft.Tutorial.title}”";
            Confirm($"A recording from {draft.Saved.ToString("d MMM HH:mm", System.Globalization.CultureInfo.InvariantCulture)}{title} was not saved, " +
                    $"with {UiCopy.Plural(draft.RecordedSteps, "step")} recorded. Open it again?",
                "Open", () => { ed.OpenDraft(draft); Show(Page.TeachTutorial); },
                "Discard", () => ed.DropPendingDraft());
        }
    }
}
