using System;
using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // The clock a replay's figures share
    public sealed class ReplayClock
    {
        public const float EndSlack = 0.05f;

        double startAt = double.NaN;
        float held = -1f;

        public float Duration { get; }
        public bool Held => held >= 0f;

        public ReplayClock(float duration) => Duration = Mathf.Max(0f, duration);

        public float At(double now)
        {
            if (held >= 0f) return held;
            if (double.IsNaN(startAt)) startAt = now;
            return Mathf.Clamp((float)(now - startAt), 0f, Duration);
        }

        public bool Ended(double now) => held < 0f && !double.IsNaN(startAt) && now - startAt >= Duration;

        public void Restart()
        {
            startAt = double.NaN;
            held = -1f;
        }

        public void Seek(float seconds, bool play, double now)
        {
            float t = Mathf.Clamp(seconds, 0f, Duration);
            if (play)
            {
                startAt = now - t;
                held = -1f;
            }
            else held = t;
        }

        public bool Playing(double now) => held < 0f && !Ended(now);

        public void Play(double now) => Seek(PlayFrom(At(now), Duration), true, now);

        public void Pause(double now) => Seek(At(now), false, now);

        // Where Play goes on from
        public static float PlayFrom(float at, float duration) => duration <= 0f || at >= duration - EndSlack ? 0f : Mathf.Max(0f, at);
    }

    // Plays a recording on a figure at the frame a shared clock asks for
    public sealed class ReplaySource : IBodySource, IStepClock
    {
        readonly List<RecordedFrame> frames;
        readonly ReplayClock clock;
        readonly Func<float, float> indexAt;
        double lastSent = double.NegativeInfinity;
        float shown = -1f;

        public ReplaySource(List<RecordedFrame> frames, ReplayClock clock, Func<float, float> indexAt)
        {
            this.frames = frames ?? new List<RecordedFrame>();
            this.clock = clock;
            this.indexAt = indexAt;
        }

        public bool IsSynthetic => true;
        public string Status => frames.Count > 0 ? "Recorded motion" : "No recording";
        public float FramesPerSecond => 30f;
        public float Index { get; private set; }
        public int StepIndex { get; set; }
        public float StepTime => StepCompare.TimeAtIndex(frames, Index);
        public IReadOnlyList<RecordedFrame> Frames => frames;

        public bool Poll(BodySample sample, double now)
        {
            if (frames.Count == 0 || clock == null) return false;
            float index = Mathf.Clamp(indexAt != null ? indexAt(clock.At(now)) : 0f, 0f, frames.Count - 1);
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
                sample.Positions[k] = Vector3.Lerp(a.Joints[k], b.Joints[k], f);
                sample.States[k] = f < 0.5f ? a.States[k] : b.States[k];
            }
            sample.Floor = a.Floor;
            sample.BodyId = 7;
            sample.HasBody = true;
            return true;
        }

        public void Dispose() { }
    }

    // A clock of a playback over one step's frames that says the tutorial's own step
    public sealed class StepClockAt : IStepClock
    {
        readonly IStepClock inner;

        public StepClockAt(IStepClock inner, int step)
        {
            this.inner = inner;
            StepIndex = step;
        }

        public int StepIndex { get; }
        public float StepTime => inner != null ? inner.StepTime : 0f;
    }

    // The step's playback on the stage
    public sealed class StepReplay
    {
        ReplayClock clock;
        ReplaySource you, correct;
        SkeletonView youFigure;

        public bool Active => clock != null;
        public bool Pair => you != null;
        public float Duration => clock != null ? clock.Duration : 0f;
        public float Seconds => clock != null ? clock.At(Time.unscaledTimeAsDouble) : 0f;
        public float Progress => Duration > 0f ? Mathf.Clamp01(Seconds / Duration) : 0f;
        public bool Held => clock != null && clock.Held;
        public bool Ended => clock != null && clock.Ended(Time.unscaledTimeAsDouble);
        public bool Playing => clock != null && clock.Playing(Time.unscaledTimeAsDouble);
        public ReplaySource You => you;
        public ReplaySource Correct => correct;

        public bool Shows(SkeletonView figure) =>
            figure != null && figure.Playback != null && (ReferenceEquals(figure.Playback, you) || ReferenceEquals(figure.Playback, correct));

        public void PlayCorrect(SkeletonView figure, List<RecordedFrame> frames, Tutorial task, int step)
        {
            Stop();
            if (figure == null || frames == null || frames.Count == 0) return;
            var times = StepCompare.TimesOf(frames);
            clock = new ReplayClock(times[times.Length - 1]);
            correct = new ReplaySource(frames, clock, t => StepCompare.IndexAtTime(times, t)) { StepIndex = step };
            figure.SetPlayback(correct);
            RecordingPlayback.Raise(figure, task, task != null && !task.BuiltIn ? correct : null);
        }

        public void PlayPair(SkeletonView youView, List<RecordedFrame> tryFrames, StepObjects objects, SkeletonView correctView,
            List<RecordedFrame> correctFrames, float[] align, Tutorial task, int step, bool withObjects = true)
        {
            Stop();
            if (youView == null || tryFrames == null || tryFrames.Count == 0) return;
            var times = StepCompare.TimesOf(tryFrames);
            clock = new ReplayClock(times[times.Length - 1]);
            you = new ReplaySource(tryFrames, clock, t => StepCompare.IndexAtTime(times, t)) { StepIndex = step };
            youFigure = youView;
            youView.SetPlayback(you);
            TrainingObjects.Instance?.Play(youView, withObjects ? objects : null, withObjects && objects != null ? you : null);
            if (correctView == null || correctFrames == null || correctFrames.Count == 0) return;
            correct = new ReplaySource(correctFrames, clock, t => StepCompare.AlignedIndex(align, StepCompare.IndexAtTime(times, t))) { StepIndex = step };
            correctView.SetPlayback(correct);
            bool recorded = withObjects && task != null && !task.BuiltIn;
            RecordingPlayback.Raise(correctView, recorded ? task : null, recorded ? correct : null);
        }

        public void Restart() => clock?.Restart();

        // The timeline's Play and Pause, on both figures
        public void Play() => clock?.Play(Time.unscaledTimeAsDouble);

        public void Pause() => clock?.Pause(Time.unscaledTimeAsDouble);

        // Jumps both figures to a time into the try, held there or playing on
        public void Seek(float seconds, bool play = false) => clock?.Seek(seconds, play, Time.unscaledTimeAsDouble);

        // Ends the replay
        public void Stop()
        {
            if (youFigure != null && TrainingObjects.Instance != null) TrainingObjects.Instance.Play(youFigure, null, null);
            clock = null;
            you = correct = null;
            youFigure = null;
        }
    }
}
