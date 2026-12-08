using TMPro;
using UnityEngine;

namespace XRE.GroupProject
{
    // The trainee's progress through the task, as a dashboard card
    public sealed class PaceProgressView
    {
        public readonly RectTransform Root;
        readonly UiShapes ring;
        readonly TMP_Text percent, step, mode;
        readonly float ringSize, stroke;
        float drawn = -1f;
        bool drawnDone;

        public PaceProgressView(Transform parent, string name, Vector2 at, Vector2 size, float scale = 1f)
        {
            var card = UiKit.Card(parent, name, at, size, UiKit.Surface2);
            Root = card.rectTransform;
            float pad = 12f * scale;
            ringSize = size.y - 2f * pad;
            stroke = 9f * scale;
            ring = UiKit.Shapes(card.transform, "Ring", new Vector2(pad, pad), new Vector2(ringSize, ringSize));
            ring.gameObject.AddComponent<Canvas>();
            percent = UiKit.OneLine(card.transform, "Percent", "", new Vector2(pad, pad), new Vector2(ringSize, ringSize),
                Mathf.Round(ringSize * 0.3f), UiKit.Text, true, TextAlignmentOptions.Center);
            float x = pad + ringSize + 18f * scale, w = size.x - x - pad;
            step = UiKit.OneLine(card.transform, "Step", "", new Vector2(x, pad), new Vector2(w, ringSize * 0.55f), UiKit.SizeLabel * scale, UiKit.Text, true);
            step.enableAutoSizing = true;
            step.fontSizeMin = UiKit.MinTextSize * Mathf.Min(1f, scale);
            step.fontSizeMax = UiKit.SizeLabel * scale;
            mode = UiKit.OneLine(card.transform, "Mode", "", new Vector2(x, pad + ringSize * 0.55f), new Vector2(w, ringSize * 0.45f), UiKit.SizeCaption * scale, UiKit.Muted);
            Set(0f, "", "", false);
        }

        public float Shown => drawn;

        public void Set(float progress, string stepLine, string modeLine, bool done)
        {
            float p = Mathf.Clamp01(progress);
            if (Mathf.Abs(p - drawn) > 0.004f || done != drawnDone)
            {
                drawn = p;
                drawnDone = done;
                Vector2 c = new Vector2(ringSize / 2f, ringSize / 2f);
                float r = ringSize / 2f - stroke / 2f - 1f;
                ring.Clear();
                ring.Ring(c, r, stroke, UiKit.Surface3);
                if (p > 0.001f) ring.Arc(c, r, -90f, -90f + 360f * p, stroke, done ? UiKit.Safe : UiKit.Accent);
                ring.Commit();
            }
            percent.text = $"{p * 100f:0}%";
            step.text = stepLine;
            mode.text = modeLine;
        }

        // The texts for a guide's playback
        public static (string step, string mode) Lines(PacedPlayback guide)
        {
            if (guide == null) return ("", "");
            string title = string.IsNullOrWhiteSpace(guide.StepTitle) ? "Task" : guide.StepTitle;
            string step = guide.StepCount > 1 ? $"Step {guide.Step + 1} of {guide.StepCount}: {title} · {guide.StepProgress * 100f:0}%" : title;
            string mode = guide.Mode == PaceMode.FollowMyPace ? (guide.Finished ? "Task complete" : "The guide waits for you") : "The guide plays at its recorded speed";
            return (step, mode);
        }
    }
}
