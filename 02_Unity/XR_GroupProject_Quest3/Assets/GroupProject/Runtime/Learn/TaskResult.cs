using System;
using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // One step of a completed task, for the end page's row
    public sealed class StepResult
    {
        public string Title = "";
        public int Tries;
        public StepTry Last;
        public string Difference = "";
        public UiTone Tone = UiTone.Resting;
        public int DonePercent;
    }

    // A Learn task at its end
    public sealed class TaskResult
    {
        public string Title = "";
        public int Score = -1;
        public int Green = -1;
        public float Done;
        // Every step done
        public bool AllDone;
        public int Tries;
        public readonly List<StepResult> Steps = new List<StepResult>();

        public int StepsTried
        {
            get
            {
                int n = 0;
                foreach (var s in Steps) if (s.Tries > 0) n++;
                return n;
            }
        }

        public static TaskResult Of(Tutorial task, IReadOnlyList<StepTry> tries)
        {
            var r = new TaskResult { Title = task != null && task.title != null ? task.title.Trim() : "" };
            if (task == null || task.steps == null) return r;
            var lasts = new List<BandSeconds>();
            var done = new float[task.steps.Count];
            for (int i = 0; i < task.steps.Count; i++)
            {
                var s = new StepResult { Title = string.IsNullOrWhiteSpace(task.steps[i].title) ? $"Step {i + 1}" : task.steps[i].title.Trim() };
                if (tries != null)
                    foreach (var t in tries)
                        if (t != null && t.Step == i)
                        {
                            s.Tries++;
                            s.Last = t;
                        }
                (s.Difference, s.Tone) = s.Last != null ? DifferenceOf(s.Last.Comparison) : ("Not tried", UiTone.Resting);
                if (s.Last != null && s.Last.Record != null) lasts.Add(s.Last.Record.backAndKnees);
                done[i] = s.Last == null ? 0f : DoneOf(s.Last.Record != null ? s.Last.Record.reached : s.Last.Stats != null ? s.Last.Stats.Reached : -1f);
                s.DonePercent = PercentDown(done[i]);
                if (s.Last != null && done[i] < 1f) (s.Difference, s.Tone) = (StepDoneWords(s.DonePercent), UiTone.Resting);
                r.Tries += s.Tries;
                r.Steps.Add(s);
            }
            r.Done = DoneOfTask(done, task.steps.ConvertAll(st => st != null ? st.seconds : 0f));
            r.AllDone = done.Length > 0 && System.Array.TrueForAll(done, d => d >= 1f);
            r.Green = ScoreOf(lasts);
            r.Score = ScoreFrom(r.DonePercent, r.Green);
            return r;
        }

        public const float DoneReached = 0.9f;

        // How much of a step its last try did, 0 to 1
        public static float DoneOf(float reached) => reached < 0f ? 1f : Mathf.Clamp01(reached / DoneReached);

        // A step done, as the score counts it
        public static bool StepDone(float reached) => DoneOf(reached) >= 1f;

        public static float DoneOfTask(IReadOnlyList<float> stepsDone, IReadOnlyList<float> stepSeconds)
        {
            if (stepsDone == null || stepsDone.Count == 0) return 0f;
            bool lengths = stepSeconds != null && stepSeconds.Count == stepsDone.Count;
            if (lengths) for (int i = 0; i < stepSeconds.Count; i++) if (!(stepSeconds[i] > 0f)) lengths = false;
            double sum = 0, weights = 0;
            for (int i = 0; i < stepsDone.Count; i++)
            {
                double w = lengths ? stepSeconds[i] : 1.0;
                sum += w * Mathf.Clamp01(stepsDone[i]);
                weights += w;
            }
            return weights > 0 ? (float)(sum / weights) : 0f;
        }

        // The task done as a whole per cent, rounded down
        public int DonePercent => AllDone ? 100 : Mathf.Min(PercentDown(Done), 99);

        // A share as a whole per cent, rounded down
        public static int PercentDown(float share) => share >= 1f ? 100 : Mathf.Clamp(Mathf.FloorToInt(share * 100f + 1e-4f), 0, 99);

        // A step's row when its last try did not finish it
        public static string StepDoneWords(int percent) => $"{percent}% done";

        // The heading beside the ring
        public const string ScoreHeading = "Score";
        public static string HeadingOf(bool allDone) => allDone ? TrainerTablet.SafePostureHeading : ScoreHeading;

        // The score from the two numbers shown
        public static int ScoreFrom(int donePercent, int green)
        {
            if (donePercent <= 0) return 0;
            if (green < 0) return -1;
            return Mathf.Clamp((int)Math.Round(donePercent * green / 100.0, MidpointRounding.AwayFromZero), 0, 100);
        }

        public static int ScoreOf(IEnumerable<BandSeconds> backAndKnees, float done = 1f)
        {
            double green = 0, all = 0;
            if (backAndKnees != null)
                foreach (var b in backAndKnees)
                {
                    if (b == null) continue;
                    green += b.safe;
                    all += b.safe + b.caution + b.high;
                }
            if (all <= 0) return -1;
            double percent = Math.Round(green * 100.0 / all * Mathf.Clamp01(done), 6);
            return Mathf.Clamp((int)Math.Round(percent, MidpointRounding.AwayFromZero), 0, 100);
        }

        // A step's last try against the guide
        public static (string words, UiTone tone) DifferenceOf(StepComparison c)
        {
            if (c == null || !c.Tracked) return ("Not tracked", UiTone.Resting);
            var d = c[c.Picked];
            if (c.Noticeable && d.HasCorrect)
                return ($"{StepCompare.NameOf(c.Picked)} {UiCopy.Degrees(d.Value)} (guide {UiCopy.Degrees(d.Correct)})", c.Tone);
            var back = c[CompareJoint.Back];
            if (back.HasCorrect && !float.IsNaN(back.Beyond))
                return ($"Back within {UiCopy.Degrees(Mathf.Max(1f, back.Beyond))} of the guide", UiTone.Safe);
            if (back.Has) return ($"Back bend {UiCopy.Degrees(back.Value)}", UiKit.ToneOf(JointAngles.TrunkFlexionBand(back.Value)));
            return d.Has ? ($"{StepCompare.NameOf(c.Picked)} {UiCopy.Degrees(d.Value)}", UiTone.Resting) : ("Not tracked", UiTone.Resting);
        }

        public static string CompletedLine(string title) => CompletedLine(title, true);

        public static string CompletedLine(string title, bool allDone)
        {
            string name = string.IsNullOrWhiteSpace(title) ? "the task" : title.Trim().TrimEnd('.');
            return allDone ? $"You have completed {name}." : $"You reached the last step of {name}.";
        }

        // The end page's title
        public const string EndOfTaskTitle = "End of the task";
        public static string TitleOf(bool allDone) => allDone ? TrainerTablet.TaskCompleteTitle : EndOfTaskTitle;

        public static string ScoreWords(int score) => score < 0 ? "–" : score + "%";

        public static string ScoreSentence(int score) => ScoreSentence(score, 100, score);

        public static string ScoreSentence(int score, int donePercent, int green)
        {
            if (donePercent <= 0) return "You did none of the task.";
            if (green < 0)
                return donePercent >= 100 ? "Your back and knees were not seen during the task." : $"You did {donePercent}% of the task. Your back and knees were not seen during it.";
            if (donePercent >= 100) return $"Your back and knees stayed in the green for {green}% of the task.";
            return $"You did {donePercent}% of the task. Your back and knees stayed in the green for {green}% of that.";
        }

        // "2 of 2 steps · 3 tries"
        public static string CountsLine(int tried, int steps, int tries) =>
            $"{tried} of {UiCopy.Plural(steps, "step")} · {UiCopy.Plural(tries, "try", "tries")}";
    }
}
