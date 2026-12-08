using System;
using System.Collections.Generic;

namespace XRE.GroupProject
{
    // One try at one step of a Learn session: recording, objects, statistics, comparison and record
    public sealed class StepTry
    {
        public int Step;
        public int Attempt;
        public List<RecordedFrame> Frames = new List<RecordedFrame>();
        public StepObjects Objects;
        public TrialStats Stats;
        public float[] Align = new float[0];
        public StepComparison Comparison;
        public TryRecord Record;
        public DateTime Started, Ended;
        public bool Live;
        public CueSettings Shown;
        public List<SpokenCorrection> Corrections = new List<SpokenCorrection>();

        public bool HasFrames => Frames != null && Frames.Count > 0;
        public float Seconds => HasFrames ? Frames[Frames.Count - 1].t : 0f;

        // The record of a try
        public static TryRecord RecordOf(StepTry t, string stepTitle)
        {
            var r = new TryRecord
            {
                step = t.Step,
                attempt = t.Attempt,
                stepTitle = stepTitle ?? "",
                start = ProfileText.StampOf(t.Started),
                end = ProfileText.StampOf(t.Ended),
                seconds = (float)Math.Round(t.Seconds, 2),
                trackedSeconds = t.Stats != null ? (float)Math.Round(t.Stats.TrackedSeconds, 2) : 0f,
                reached = t.Stats != null ? t.Stats.Reached : -1f,
                pace = t.Stats != null ? (t.Stats.Pace == PaceMode.FollowMyPace ? "follow my pace" : "real time") : "",
                peaks = TryAnalysis.Peaks(t.Comparison),
                shown = (t.Shown ?? new CueSettings()).Copy(),
            };
            var series = AngleSeries.Of(t.Frames);
            TryAnalysis.Bands(series, r.back, r.knees, r.backAndKnees);
            r.muscles = TryAnalysis.Muscles(t.Frames);
            if (t.Comparison != null) r.notes.AddRange(t.Comparison.Sentences);
            if (t.Corrections != null) r.corrections.AddRange(t.Corrections);
            return r;
        }
    }
}
