using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // End-of-task page of a Learn task: score card, step rows and navigation
    public sealed partial class TrainerTablet
    {
        public const string TaskCompleteTitle = "Task complete", SafePostureHeading = "Safe posture";
        public const float CompleteLineTop = 100f, ScoreCardTop = 144f, ScoreCardHeight = 236f, ScoreRingSize = 200f, ScoreRingWidth = 18f;
        public const float CompleteRowsTop = 396f, CompleteRowsBottom = 628f, CompleteRowHeight = 72f, CompleteRowGap = 8f, CompleteButtonsTop = 644f;

        sealed class StepRow
        {
            public Image Row, Dot;
            public TMP_Text Title, Tries, Difference;
        }

        TMP_Text completeTitle, completeLine, scoreHeading, scoreValue, scoreSentence, scoreCounts;
        UiShapes scoreRing;
        readonly List<StepRow> completeRows = new List<StepRow>();

        void BuildTaskComplete()
        {
            var rt = NewPage(Page.TaskComplete, TaskCompleteTitle, null, null, out completeTitle);
            completeLine = UiKit.OneLine(rt, "Completed", "", new Vector2(48f, CompleteLineTop), new Vector2(904f, 36f), UiKit.SizeLabel, UiKit.Text);

            var card = UiKit.Card(rt, "Score", new Vector2(48f, ScoreCardTop), new Vector2(904f, ScoreCardHeight), UiKit.Surface2).rectTransform;
            scoreRing = UiKit.Shapes(card, "Ring", new Vector2(24f, (ScoreCardHeight - ScoreRingSize) / 2f), new Vector2(ScoreRingSize, ScoreRingSize));
            scoreValue = UiKit.OneLine(scoreRing.transform, "Score", "", Vector2.zero, new Vector2(ScoreRingSize, ScoreRingSize), 52f, UiKit.Text, true, TextAlignmentOptions.Center);
            float x = 24f + ScoreRingSize + 32f, w = 904f - x - 24f;
            scoreHeading = UiKit.OneLine(card, "Heading", SafePostureHeading, new Vector2(x, 36f), new Vector2(w, 40f), 30f, UiKit.Text, true);
            scoreSentence = UiKit.Paragraph(card, "Sentence", "", new Vector2(x, 84f), new Vector2(w, 72f), 24f, UiKit.Muted);
            scoreSentence.lineSpacing = 0f;
            scoreSentence.maxVisibleLines = 2;
            scoreCounts = UiKit.OneLine(card, "Counts", "", new Vector2(x, 164f), new Vector2(w, 36f), 24f, UiKit.Text);

            for (int i = 0; i < TutorialEditor.MaxSteps; i++)
            {
                var r = new StepRow { Row = UiKit.Block(rt, "Step Result " + i, new Vector2(48f, CompleteRowsTop), new Vector2(904f, CompleteRowHeight), UiKit.Surface2, 16f) };
                r.Dot = UiKit.Circle(r.Row.transform, "Dot", new Vector2(24f, (CompleteRowHeight - 14f) / 2f), 14f, UiKit.Resting);
                r.Title = UiKit.OneLine(r.Row.transform, "Title", "", new Vector2(56f, 0f), new Vector2(300f, CompleteRowHeight), UiKit.SizeLabel, UiKit.Text, true);
                r.Tries = UiKit.OneLine(r.Row.transform, "Tries", "", new Vector2(372f, 0f), new Vector2(120f, CompleteRowHeight), 24f, UiKit.Muted);
                r.Difference = UiKit.OneLine(r.Row.transform, "Difference", "", new Vector2(500f, 0f), new Vector2(380f, CompleteRowHeight), 24f, UiKit.Muted, false,
                    TextAlignmentOptions.MidlineRight);
                r.Row.gameObject.SetActive(false);
                completeRows.Add(r);
            }

            LearnGlyphs.Button(rt, "Tasks", "Tasks", new Vector2(48f, CompleteButtonsTop), new Vector2(444f, EndRowHeight), UiVariant.Secondary,
                () => Show(Page.Tasks), LearnGlyphs.Kind.List);
            LearnGlyphs.Button(rt, "Home", "Home", new Vector2(508f, CompleteButtonsTop), new Vector2(444f, EndRowHeight), UiVariant.Primary,
                () => Show(Page.Home), LearnGlyphs.Kind.Home);
            if (flow != null) flow.TaskCompleted += _ => Show(Page.TaskComplete);
        }

        TaskResult previewResult;
        public void PreviewTaskComplete(TaskResult result)
        {
            previewResult = result;
            Show(Page.TaskComplete);
            FillTaskComplete();
        }

        void FillTaskComplete()
        {
            var r = previewResult ?? (flow != null ? flow.Completed : null);
            bool allDone = r == null || r.AllDone;
            if (completeTitle != null) completeTitle.text = TaskResult.TitleOf(allDone);
            if (scoreHeading != null) scoreHeading.text = TaskResult.HeadingOf(allDone);
            completeLine.text = TaskResult.CompletedLine(r != null ? r.Title : flow != null && flow.Task != null ? flow.Task.title : "", allDone);
            int score = r != null ? r.Score : -1;
            DrawScoreRing(score);
            scoreValue.text = TaskResult.ScoreWords(score);
            scoreValue.color = score < 0 ? UiKit.Muted : UiKit.Text;
            scoreSentence.text = r != null ? TaskResult.ScoreSentence(score, r.DonePercent, r.Green) : TaskResult.ScoreSentence(score);
            scoreCounts.text = r != null ? TaskResult.CountsLine(r.StepsTried, r.Steps.Count, r.Tries) : "";
            int n = r != null ? Mathf.Min(r.Steps.Count, completeRows.Count) : 0;
            float pitch = n > 0 ? Mathf.Min(CompleteRowHeight + CompleteRowGap, (CompleteRowsBottom - CompleteRowsTop + CompleteRowGap) / n) : 0f;
            float h = pitch - CompleteRowGap;
            for (int i = 0; i < completeRows.Count; i++)
            {
                var row = completeRows[i];
                bool show = i < n;
                if (row.Row.gameObject.activeSelf != show) row.Row.gameObject.SetActive(show);
                if (!show) continue;
                var s = r.Steps[i];
                UiKit.Place(row.Row.rectTransform, new Vector2(48f, CompleteRowsTop + i * pitch), new Vector2(904f, h));
                UiKit.Place(row.Dot.rectTransform, new Vector2(24f, (h - 14f) / 2f), new Vector2(14f, 14f));
                foreach (var t in new[] { row.Title, row.Tries, row.Difference })
                {
                    var tr = t.rectTransform;
                    tr.sizeDelta = new Vector2(tr.sizeDelta.x, h);
                    t.margin = Vector4.zero;
                    UiKit.RoomForLine(t, h);
                }
                row.Dot.color = UiKit.ToneColor(s.Tone);
                row.Title.text = s.Title;
                row.Tries.text = s.Tries > 0 ? UiCopy.Plural(s.Tries, "try", "tries") : "";
                row.Difference.text = s.Difference;
                row.Difference.color = UiKit.ToneText(s.Tone);
            }
        }

        void DrawScoreRing(int score)
        {
            var g = scoreRing;
            g.Clear();
            var c = new Vector2(ScoreRingSize / 2f, ScoreRingSize / 2f);
            float r = ScoreRingSize / 2f - ScoreRingWidth / 2f - 2f;
            g.Ring(c, r, ScoreRingWidth, UiKit.Inset);
            if (score > 0) g.Arc(c, r, -90f, -90f + 3.6f * Mathf.Clamp(score, 0, 100), ScoreRingWidth, UiKit.Safe);
            g.Commit();
        }
    }
}
