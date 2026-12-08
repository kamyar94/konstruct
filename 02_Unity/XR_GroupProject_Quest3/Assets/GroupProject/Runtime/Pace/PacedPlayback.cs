using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // How the guide plays a recorded task during practice
    public enum PaceMode
    {
        FollowMyPace,
        RealTime,
    }

    // The guide's playback during practice
    public sealed class PacedPlayback : IBodySource, IStepClock
    {
        public const float LoopHold = 0.5f;

        readonly List<RecordedFrame> frames;
        readonly int[] stepStarts;
        readonly string[] stepTitles;
        readonly PaceTracker tracker;
        readonly float[] recordedLengths;
        readonly BodyFit fit;
        readonly float[] features = new float[PoseFeatures.Count];
        readonly bool[] valid = new bool[PoseFeatures.Count];
        readonly Vector3[] blended = new Vector3[KJ.Count];
        double start = double.NaN, lastObserved = double.NaN, lastSent = double.NegativeInfinity;
        float shown = -1f;
        PaceMode mode;

        public PacedPlayback(List<RecordedFrame> frames, int[] stepStarts = null, string[] stepTitles = null, BodyFit fit = null, PaceMode mode = PaceMode.FollowMyPace)
        {
            this.frames = frames ?? new List<RecordedFrame>();
            this.stepStarts = stepStarts != null && stepStarts.Length > 0 ? stepStarts : new[] { 0 };
            this.stepTitles = stepTitles ?? new string[0];
            this.fit = fit;
            this.mode = mode;
            tracker = new PaceTracker(this.frames, FramesPerSecondOf(this.frames));
            recordedLengths = BodyFit.RecordedLengths(this.frames);
        }

        public bool IsSynthetic => true;
        public string Status => frames.Count > 0 ? "Recorded motion" : "No recording";
        public float FramesPerSecond => 30f;
        public float Duration => frames.Count > 0 ? frames[frames.Count - 1].t : 0f;
        public PaceTracker Tracker => tracker;
        public bool Fitted => fit != null && fit.Ready;

        public PaceMode Mode
        {
            get => mode;
            set
            {
                if (value == mode) return;
                if (value == PaceMode.RealTime) start = double.NaN;
                mode = value;
                shown = -1f;
            }
        }

        public float Index { get; private set; }
        public float Progress => frames.Count > 1 ? Mathf.Clamp01(Index / (frames.Count - 1)) : 0f;
        public int StepCount => stepStarts.Length;
        public int Step
        {
            get
            {
                int s = 0;
                while (s + 1 < stepStarts.Length && Index >= stepStarts[s + 1]) s++;
                return s;
            }
        }
        public string StepTitle => Step < stepTitles.Length ? stepTitles[Step] : "";
        public float StepProgress
        {
            get
            {
                int s = Step, first = stepStarts[s], last = s + 1 < stepStarts.Length ? stepStarts[s + 1] - 1 : frames.Count - 1;
                return last > first ? Mathf.Clamp01((Index - first) / (last - first)) : 1f;
            }
        }
        public bool Finished => Progress >= 0.999f;

        // IStepClock
        public int StepIndex => Step;
        public float StepTime => frames.Count == 0 ? 0f : Mathf.Max(0f, TimeAt(Index) - frames[Mathf.Clamp(stepStarts[Step], 0, frames.Count - 1)].t);

        // Each of the trainee's frames, for the progress and the fit
        public void Observe(BodySample s, double now)
        {
            if (!s.HasBody) return;
            fit?.Add(s.Positions, s.States);
            float dt = double.IsNaN(lastObserved) ? 1f / 30f : (float)System.Math.Min(0.5, now - lastObserved);
            lastObserved = now;
            if (mode != PaceMode.FollowMyPace) return;
            PoseFeatures.Compute(s.Positions, s.States, s.Floor, features, valid);
            tracker.Update(features, valid, dt);
        }

        public bool Poll(BodySample sample, double now)
        {
            if (frames.Count == 0) return false;
            float index;
            if (mode == PaceMode.RealTime)
            {
                if (double.IsNaN(start)) start = now - TimeAt(Index);
                float duration = Mathf.Max(Duration, 0.001f);
                float t = (float)((now - start) % (duration + LoopHold));
                index = IndexAt(t);
            }
            else index = Mathf.Min(tracker.Index, frames.Count - 1);
            Index = index;
            if (Mathf.Abs(index - shown) < 0.02f && now - lastSent < 0.2) return false;
            shown = index;
            lastSent = now;
            int i = Mathf.Clamp(Mathf.FloorToInt(index), 0, frames.Count - 1), j = Mathf.Min(i + 1, frames.Count - 1);
            float f = index - i;
            var a = frames[i];
            var b = frames[j];
            for (int k = 0; k < KJ.Count; k++)
            {
                blended[k] = Vector3.Lerp(a.Joints[k], b.Joints[k], f);
                sample.States[k] = f < 0.5f ? a.States[k] : b.States[k];
            }
            sample.Floor = a.Floor;
            if (fit != null && fit.Ready) BodyFit.Retarget(blended, a.Floor, recordedLengths, fit.Lengths, sample.Positions);
            else System.Array.Copy(blended, sample.Positions, KJ.Count);
            sample.BodyId = 7;
            sample.HasBody = true;
            return true;
        }

        float TimeAt(float index)
        {
            int i = Mathf.Clamp(Mathf.FloorToInt(index), 0, frames.Count - 1), j = Mathf.Min(i + 1, frames.Count - 1);
            return Mathf.Lerp(frames[i].t, frames[j].t, index - i);
        }

        float IndexAt(float t)
        {
            int i = 0;
            while (i + 1 < frames.Count && frames[i + 1].t <= t) i++;
            if (i + 1 >= frames.Count) return frames.Count - 1;
            float span = frames[i + 1].t - frames[i].t;
            return i + (span > 1e-5f ? Mathf.Clamp01((t - frames[i].t) / span) : 0f);
        }

        static float FramesPerSecondOf(List<RecordedFrame> frames)
        {
            if (frames.Count < 2) return 30f;
            float span = frames[frames.Count - 1].t - frames[0].t;
            return span > 0.1f ? (frames.Count - 1) / span : 30f;
        }

        public void Dispose() { }
    }
}
