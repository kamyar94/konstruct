using System;
using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // "Watch the task"
    public sealed class TaskPreview : MonoBehaviour
    {
        public const float EndHoldSeconds = 0.35f;

        public static event Action<bool> Changed;

        TrainingFlowManager flow;
        PacedPlayback playback;
        SkeletonView guide;
        IBodySource before;
        SkeletonView.SourceKind beforeSource;
        bool beforeShown;
        TrainingState startedIn;
        double startedAt;

        public bool Playing => playback != null;
        // The share of the task played, 0 to 1
        public float Progress => playback != null ? playback.Progress : 0f;
        public string StepTitle => playback != null ? playback.StepTitle : "";
        public int Step => playback != null ? playback.Step : 0;
        public int StepCount => playback != null ? playback.StepCount : 0;
        // The task's recorded length, in seconds
        public float Seconds => playback != null ? playback.Duration : 0f;

        // The preview of a trainer
        public static TaskPreview Of(TrainingFlowManager flow)
        {
            if (flow == null) return null;
            var p = flow.GetComponent<TaskPreview>();
            if (p == null) p = flow.gameObject.AddComponent<TaskPreview>();
            p.flow = flow;
            return p;
        }

        public bool CanPlay => flow != null && flow.Ghost != null && flow.Mode == TrainingMode.Learn
                               && (flow.State == TrainingState.Demonstration || flow.State == TrainingState.Retry);

        public void Toggle()
        {
            if (Playing) Stop();
            else Play();
        }

        // Starts the preview from the beginning
        public bool Play()
        {
            if (!CanPlay) return false;
            var frames = TaskFrames.Whole(flow.Task, out var starts, out var titles);
            if (frames.Count == 0) return false;
            if (!Playing)
            {
                guide = flow.Ghost;
                before = guide.Playback;
                beforeSource = guide.Source;
                beforeShown = guide.gameObject.activeSelf;
                flow.StateChanged += OnStateChanged;
            }
            startedIn = flow.State;
            playback = new PacedPlayback(frames, starts, titles, flow.Fit, PaceMode.RealTime);
            guide.gameObject.SetActive(true);
            guide.SetPlayback(playback);
            RecordingPlayback.Raise(guide, flow.Task, flow.Task.BuiltIn ? null : playback);
            startedAt = Time.unscaledTimeAsDouble;
            Changed?.Invoke(true);
            return true;
        }

        // Ends the preview and gives the guide back its playback and visibility
        public void Stop() => End(true);

        void End(bool restore)
        {
            if (!Playing) return;
            if (flow != null) flow.StateChanged -= OnStateChanged;
            playback = null;
            if (restore && guide != null)
            {
                if (before != null)
                {
                    guide.SetPlayback(before);
                    RecordingPlayback.Raise(guide, flow != null ? flow.Task : null, before as IStepClock);
                }
                else
                {
                    guide.SetSource(beforeSource == SkeletonView.SourceKind.Playback ? SkeletonView.SourceKind.Demo : beforeSource);
                    RecordingPlayback.Raise(guide, flow != null ? flow.Task : null, null);
                }
                guide.gameObject.SetActive(beforeShown);
            }
            guide = null;
            before = null;
            Changed?.Invoke(false);
        }

        // A step review keeps the state
        void OnStateChanged(TrainingState next) => End(next == startedIn);

        void Update()
        {
            if (!Playing) return;
            if (guide == null || flow == null)
            {
                End(false);
                return;
            }
            if (Time.unscaledTimeAsDouble - startedAt >= playback.Duration + EndHoldSeconds) Stop();
        }

        void OnDisable() => End(false);
    }

    // A tutorial's recordings, every step one after another, with the first frame and the title of each step
    public static class TaskFrames
    {
        public const float StepGapSeconds = 0.5f;

        public static List<RecordedFrame> Whole(Tutorial task, out int[] starts, out string[] titles)
        {
            var all = new List<RecordedFrame>();
            var s = new List<int>();
            var names = new List<string>();
            float offset = 0f;
            if (task != null)
            {
                for (int i = 0; i < task.steps.Count; i++)
                {
                    var f = task.BuiltIn ? DemoBodySource.Cycle() : TutorialStore.LoadFrames(task, i);
                    if (f == null || f.Count == 0) continue;
                    s.Add(all.Count);
                    names.Add(task.steps[i].title);
                    foreach (var frame in f)
                    {
                        var copy = RecordedFrame.From(new BodySample(), frame.t + offset);
                        Array.Copy(frame.Joints, copy.Joints, KJ.Count);
                        Array.Copy(frame.States, copy.States, KJ.Count);
                        copy.Floor = frame.Floor;
                        all.Add(copy);
                    }
                    offset += f[f.Count - 1].t + StepGapSeconds;
                }
            }
            starts = s.ToArray();
            titles = names.ToArray();
            return all;
        }
    }
}
