using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace XRE.GroupProject
{
    // Teach mode logic
    public sealed class TutorialEditor : MonoBehaviour
    {
        public const int MaxSteps = 6;

        [SerializeField] SkeletonView learner;
        [SerializeField] SkeletonView demonstrator;
        [SerializeField] TrainingFlowManager flow;

        readonly Dictionary<int, List<RecordedFrame>> frames = new Dictionary<int, List<RecordedFrame>>();
        readonly Dictionary<int, List<RecordedFrame>> live = new Dictionary<int, List<RecordedFrame>>();
        readonly StepRecorder recorder = new StepRecorder();
        readonly PoseHistory poses = new PoseHistory();
        int recordingStep = -1;

        public Tutorial Current { get; private set; }
        public SkeletonView Learner => learner;
        public TutorialDrafts.Draft PendingDraft { get; private set; }
        public bool HasUnsavedRecordings => Dirty && frames.Count > 0;

        public event System.Action<string> Problem;
        public event System.Action LeaveAsked;

        public static string AutoTitle(System.DateTime when) => "Task " + when.ToString("d MMM HH:mm", System.Globalization.CultureInfo.InvariantCulture);

        void Report(string text)
        {
            Status = text;
            Problem?.Invoke(text);
        }
        public int Selected { get; private set; }
        public bool Dirty { get; private set; }
        public string Status { get; private set; } = "";
        public StepRecorder.Mode RecorderState => recorder.State;
        public float RecordedSeconds => recorder.Seconds;
        // The recording's clock at a moment on Unity's clock
        public float RecordedClockAt(double at) => recorder.ClockAt(at);
        public bool Recording => recorder.State != StepRecorder.Mode.Idle;
        public bool HasFrames(int step) => frames.TryGetValue(step, out var f) && f.Count > 0;
        public float StepSeconds(int step) => HasFrames(step) ? frames[step][frames[step].Count - 1].t : 0f;

        public void New(string author)
        {
            if (Recording) StopRecording();
            Current = new Tutorial { author = author ?? "" };
            Current.steps.Add(new TutorialStep { title = "Step 1" });
            frames.Clear();
            live.Clear();
            Selected = 0;
            Dirty = false;
            Status = "Give the tutorial a title, then open a step and record it.";
            PendingDraft = TutorialDrafts.Newest();
        }

        public void OpenDraft(TutorialDrafts.Draft draft)
        {
            if (draft == null || Recording) return;
            PendingDraft = null;
            Current = draft.Tutorial;
            if (Current.steps.Count == 0) Current.steps.Add(new TutorialStep { title = "Step 1" });
            frames.Clear();
            foreach (var kv in draft.Frames) frames[kv.Key] = kv.Value;
            live.Clear();
            foreach (var kv in draft.Live) if (frames.ContainsKey(kv.Key)) live[kv.Key] = kv.Value;
            Selected = 0;
            Dirty = true;
            Status = $"The unsaved recording is open again: {UiCopy.Plural(frames.Count, "step")} recorded. Save it when it is ready.";
        }

        // Opens a saved tutorial to change it
        public bool Open(Tutorial saved)
        {
            if (saved == null || saved.BuiltIn || string.IsNullOrEmpty(saved.id) || Recording) return false;
            PendingDraft = null;
            Current = JsonUtility.FromJson<Tutorial>(JsonUtility.ToJson(saved));
            Current.steps ??= new List<TutorialStep>();
            if (Current.steps.Count == 0) Current.steps.Add(new TutorialStep { title = "Step 1" });
            frames.Clear();
            live.Clear();
            for (int i = 0; i < Current.steps.Count; i++)
            {
                try
                {
                    var f = TutorialStore.LoadFrames(Current, i);
                    if (f != null && f.Count > 0) frames[i] = f;
                    var l = f != null && f.Count > 0 ? TutorialStore.LoadLiveFrames(Current, i) : null;
                    if (l != null && l.Count > 0) live[i] = l;
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning($"[XRE] Step {i + 1} of {Current.title} was not read: {e.Message}");
                }
            }
            Selected = 0;
            Dirty = false;
            Status = "Open a step to play it or record it again, then Save.";
            return true;
        }

        public void DropPendingDraft()
        {
            if (PendingDraft != null) TutorialDrafts.Delete(PendingDraft.Tutorial.id);
            PendingDraft = null;
        }

        void OnDisable()
        {
            if (Recording) StopRecording();
        }

        public void SetTitle(string v) { if (Current != null) { Current.title = v; Dirty = true; } }
        public void SetDescription(string v) { if (Current != null) { Current.description = v; Dirty = true; } }
        public void SetStepTitle(string v) { if (Current != null) { Current.steps[Selected].title = v; Dirty = true; } }
        public void SetStepDescription(string v) { if (Current != null) { Current.steps[Selected].description = v; Dirty = true; } }

        public void Select(int index)
        {
            if (Recording || Current == null || index < 0 || index >= Current.steps.Count) return;
            Selected = index;
            Status = HasFrames(index) ? "Recorded. Play it back, or record it again." : "Press the red button and perform this step.";
        }

        public bool AddStep()
        {
            if (Recording || Current == null || Current.steps.Count >= MaxSteps) return false;
            Current.steps.Add(new TutorialStep { title = $"Step {Current.steps.Count + 1}" });
            Selected = Current.steps.Count - 1;
            Dirty = true;
            Status = "Press the red button and perform this step.";
            return true;
        }

        public event System.Action<int> RecordingStarted;
        public event System.Action<int, bool> RecordingStopped;
        // "Keep it all" after a trim
        public event System.Action<int, float> TrimUndone;
        public event System.Action<int> StepDeleted;
        public event System.Action<string> Saved;
        // A step's recording is kept
        public event System.Action<int> RecordingKept;

        public void DeleteStep()
        {
            if (Recording || Current == null || Current.steps.Count <= 1) return;
            int deleted = Selected;
            Current.steps.RemoveAt(Selected);
            var shifted = frames.Where(kv => kv.Key != Selected).ToDictionary(kv => kv.Key > Selected ? kv.Key - 1 : kv.Key, kv => kv.Value);
            frames.Clear();
            foreach (var kv in shifted) frames[kv.Key] = kv.Value;
            var shiftedLive = live.Where(kv => kv.Key != Selected).ToDictionary(kv => kv.Key > Selected ? kv.Key - 1 : kv.Key, kv => kv.Value);
            live.Clear();
            foreach (var kv in shiftedLive) live[kv.Key] = kv.Value;
            Selected = Mathf.Min(Selected, Current.steps.Count - 1);
            Dirty = true;
            StepDeleted?.Invoke(deleted);
        }

        public void StartRecording()
        {
            if (Recording || learner == null || Current == null) return;
            KeepAllUnlessChosen();
            if (learner.Source != SkeletonView.SourceKind.Kinect)
            {
                Report("Recording needs your live body, and it is not tracked right now.");
                return;
            }
            recordingStep = Selected;
            recordStarted = RecordingInfo.Now();
            takeId = StartCameraVideo();
            takeStartedUnix = CameraVideo.UnixNow;
            recordSensors = RecordingInfo.Sensors();
            unixOffset = takeStartedUnix - Time.unscaledTimeAsDouble;
            recorder.Start(unixOffset);
            poses.Clear();
            poses.Add(Time.unscaledTimeAsDouble, ReadPoses());
            learner.FrameArrived += OnFrame;
            RecordingStarted?.Invoke(recordingStep);
            Status = learner.HasBody ? "Recording. Perform the step, then press Stop." : "Recording starts as soon as your body is tracked.";
        }

        public void TogglePause()
        {
            if (recorder.State == StepRecorder.Mode.Recording) { recorder.Pause(); Status = "Paused. Resume continues the same step."; }
            else if (recorder.State == StepRecorder.Mode.Paused) { recorder.Resume(); Status = "Recording."; }
        }

        public void StopRecording() => StopRecording(StepTrim.Margin);

        public struct Trimmed
        {
            public int Step;
            public float CutStart, CutEnd, Seconds;
            public List<RecordedFrame> All, Kept;
            public float Shift;
            public bool Any => Step >= 0 && CutStart + CutEnd >= MinCutToAsk;
        }
        // A cut shorter than this is kept without asking
        public const float MinCutToAsk = 0.3f;
        public Trimmed LastTrim { get; private set; } = new Trimmed { Step = -1 };

        // The cut seconds put back
        public bool KeepItAll()
        {
            var t = LastTrim;
            LastTrim = new Trimmed { Step = -1 };
            if (t.Step < 0 || t.All == null || !frames.TryGetValue(t.Step, out var now) || now != t.Kept) return false;
            foreach (var f in t.Kept) f.t += t.Shift;
            frames[t.Step] = t.All;
            var kept = Current != null && t.Step < Current.steps.Count ? Current.steps[t.Step] : null;
            if (kept != null && kept.started_unix > 0)
            {
                kept.kept_from_unix = StepRecorder.RowsStartUnix(t.All, kept.started_unix, t.All.Count > 0 ? t.All[0].t : 0f);
                kept.kept_to_unix = kept.kept_from_unix + t.Seconds;
                if (!string.IsNullOrEmpty(kept.take)) CameraVideo.Stop(kept.take, kept.kept_from_unix, kept.kept_to_unix);
            }
            Dirty = true;
            Status = $"Recorded {t.Seconds:0.0} s, kept whole. Play it back, or record it again.";
            WriteDraft();
            Debug.Log($"[XRE] The step's recording kept whole: {t.CutStart + t.CutEnd:0.0} s put back.");
            TrimUndone?.Invoke(t.Step, t.CutStart);
            RecordingKept?.Invoke(t.Step);
            return true;
        }

        // The cut as it is
        public void KeepTheCut()
        {
            var t = LastTrim;
            LastTrim = new Trimmed { Step = -1 };
            var s = Current != null && t.Step >= 0 && t.Step < Current.steps.Count ? Current.steps[t.Step] : null;
            if (s != null && !string.IsNullOrEmpty(s.take) && s.kept_to_unix > s.kept_from_unix) CameraVideo.Stop(s.take, s.kept_from_unix, s.kept_to_unix);
            if (t.Step >= 0 && frames.TryGetValue(t.Step, out var now) && now == t.Kept) RecordingKept?.Invoke(t.Step);
        }

        // Leaving the trim's question without a choice keeps it all
        public void KeepAllUnlessChosen()
        {
            if (LastTrim.Any) KeepItAll();
            else LastTrim = new Trimmed { Step = -1 };
        }

        public void StopRecording(float endMargin)
        {
            if (!Recording) return;
            learner.FrameArrived -= OnFrame;
            double stoppedUnix = CameraVideo.UnixNow;
            videoStarted = "";
            var all = recorder.Stop();
            float boxFirst = float.NaN, boxLast = float.NaN;
            var objects = TrainingObjects.Instance;
            if (objects != null) objects.RecordingBoxMoves(out boxFirst, out boxLast);
            float t0 = all.Count > 0 ? all[0].t : 0f, whole = all.Count > 0 ? all[all.Count - 1].t - t0 : 0f;
            double allFrom = StepRecorder.RowsStartUnix(all, takeStartedUnix, t0);
            var everything = new List<RecordedFrame>(all);
            var result = StepTrim.Trim(all, out float cutStart, out float cutEnd, endMargin, boxFirst, boxLast);
            LastCutStart = cutStart;
            LastTrim = result.Count > 0 && cutStart + cutEnd > 0f
                ? new Trimmed { Step = recordingStep, CutStart = cutStart, CutEnd = cutEnd, Seconds = whole, All = everything, Kept = result, Shift = t0 + cutStart }
                : new Trimmed { Step = -1 };
            if (result.Count > 0)
            {
                if (cutStart + cutEnd > 0f) Debug.Log($"[XRE] The step's recording trimmed: {cutStart:0.00} s cut at its start and {cutEnd:0.00} s at its end, of {whole:0.0} s.");
                frames[recordingStep] = result;
                var step = Current.steps[recordingStep];
                step.ForgetRefine();
                live.Remove(recordingStep);
                string take = CameraVideo.UsedId(takeId);
                if (!string.IsNullOrEmpty(step.take) && step.take != take) CameraVideo.Discard(step.take);
                takeId = take;
                step.take = take;
                step.started_unix = takeStartedUnix;
                step.stopped_unix = stoppedUnix;
                step.kept_from_unix = StepRecorder.RowsStartUnix(result, takeStartedUnix, t0 + cutStart);
                step.kept_to_unix = step.kept_from_unix + (result[result.Count - 1].t - result[0].t);
                CameraVideo.Stop(takeId, allFrom, allFrom + whole);
                step.recorded = recordStarted;
                step.computer = RecordingInfo.Computer;
                step.sensors = RecordingInfo.Union(recordSensors, RecordingInfo.Sensors());
                Dirty = true;
                float cut = cutStart + cutEnd;
                Status = cut >= 0.05f ? $"Recorded {result[result.Count - 1].t:0.0} s, {cut:0.0} s of standing still cut. Play it back, or record it again."
                    : $"Recorded {result[result.Count - 1].t:0.0} s. Play it back, or record it again.";
                WriteDraft();
            }
            else
            {
                Report("Nothing was recorded: your body was not tracked.");
                CameraVideo.Discard(CameraVideo.UsedId(takeId));
                CameraVideo.Forget(takeId);
            }
            int stopped = recordingStep;
            recordingStep = -1;
            RecordingStopped?.Invoke(stopped, result.Count > 0);
            if (result.Count > 0 && LastTrim.Step >= 0 && !LastTrim.Any) KeepTheCut();
            else if (result.Count > 0 && LastTrim.Step < 0) RecordingKept?.Invoke(stopped);
        }

        // What the last trim left out at the recording's start
        public float LastCutStart { get; private set; }

        string recordStarted = "", takeId = "", videoStarted = "";

        void TakesAsUsed()
        {
            if (Current == null) return;
            for (int i = 0; i < Current.steps.Count; i++)
            {
                var s = Current.steps[i];
                if (string.IsNullOrEmpty(s.take) || s.take != CameraVideo.RecordingId(Current.id, i)) continue;
                string used = CameraVideo.UsedId(s.take);
                if (used != s.take) s.take = used;
            }
        }

        // The cameras' recording of the selected step started on the camera service
        public string StartCameraVideo()
        {
            if (Current == null) return "";
            if (string.IsNullOrEmpty(Current.id)) Current.id = TutorialStore.NewId(Current.title);
            string id = CameraVideo.RecordingId(Current.id, Selected);
            if (videoStarted != id)
            {
                videoStarted = id;
                CameraVideo.Start(Current.id, Selected, (string.IsNullOrWhiteSpace(Current.title) ? "Lesson" : Current.title) + " · Step " + (Selected + 1));
            }
            return id;
        }
        double takeStartedUnix;
        string[] recordSensors = new string[0];

        void OnFrame(BodySample s, double now)
        {
            if (recorder.State != StepRecorder.Mode.Recording) return;
            double at = StepRecorder.MomentOf(s, now);
            recorder.Add(s, now, RecordedPoses.AtMoment(poses.At(at), at + unixOffset));
        }

        double unixOffset;

        // Read after each frame's XR input while recording
        void LateUpdate()
        {
            if (recorder.State == StepRecorder.Mode.Recording) poses.Add(Time.unscaledTimeAsDouble, ReadPoses());
        }

        // The head as the main camera's place in the rig, the controllers and hands from XR input
        static TrackedPoses ReadPoses()
        {
            var cam = Camera.main;
            bool xr = DesktopView.HeadsetRunning && cam != null;
            return RecordedPoses.Read(xr, xr ? new Pose(cam.transform.localPosition, cam.transform.localRotation) : Pose.identity);
        }

        public void PlayStep()
        {
            if (frames.TryGetValue(Selected, out var f)) Play(f);
        }

        // Plays frames of the selected step on the demonstrator
        public void Play(List<RecordedFrame> f)
        {
            if (f == null || f.Count == 0 || demonstrator == null || Current == null) return;
            demonstrator.gameObject.SetActive(true);
            demonstrator.Title = Current.steps[Selected].title;
            var playback = new RecordingBodySource(f) { StepIndex = Selected };
            demonstrator.SetPlayback(playback);
            RecordingPlayback.Raise(demonstrator, Current, playback);
            string note = TrainingObjects.Instance != null ? TrainingObjects.Instance.PlaybackNote(Current, Selected) : "";
            Status = "Playing on the demonstrator." + (note.Length > 0 ? " " + note : "");
        }

        public List<RecordedFrame> FramesOf(int step) => frames.TryGetValue(step, out var f) ? f : null;
        public List<RecordedFrame> RecordedFramesOf(int step) => live.TryGetValue(step, out var l) ? l : FramesOf(step);
        public bool UsesRefined(int step) => live.ContainsKey(step);

        public bool UseRefined(int step, string refinedCsv)
        {
            if (Recording || Current == null || step < 0 || step >= Current.steps.Count || !frames.ContainsKey(step)) return false;
            List<RecordedFrame> refined;
            try { refined = System.IO.File.Exists(refinedCsv) ? TutorialStore.ReadFrames(refinedCsv) : null; }
            catch (System.Exception e)
            {
                Report("The refined motion could not be read: " + e.Message);
                return false;
            }
            if (refined == null || refined.Count == 0) return false;
            if (!live.ContainsKey(step)) live[step] = frames[step];
            frames[step] = refined;
            Current.steps[step].refine_choice = "used";
            Status = "This step plays its refined motion now. Its recording is kept.";
            KeepOnDisk();
            return true;
        }

        public bool UseRecorded(int step)
        {
            if (Recording || Current == null || step < 0 || step >= Current.steps.Count || !live.TryGetValue(step, out var recorded)) return false;
            frames[step] = recorded;
            live.Remove(step);
            Current.steps[step].refine_choice = "kept";
            Status = "This step plays its recording again.";
            KeepOnDisk();
            return true;
        }

        public void KeepRecorded(int step)
        {
            if (Current == null || step < 0 || step >= Current.steps.Count) return;
            if (live.ContainsKey(step))
            {
                UseRecorded(step);
                return;
            }
            Current.steps[step].refine_choice = "kept";
            KeepOnDisk();
        }

        void KeepOnDisk()
        {
            if (Dirty)
            {
                WriteDraft();
                return;
            }
            try { TutorialStore.Save(Current, frames, null, live); }
            catch (System.Exception e)
            {
                Report("The tutorial could not be saved: " + e.Message);
                return;
            }
            if (flow != null) flow.RefreshLibrary(Current.id);
        }

        // Keeps every recorded step on disk as a draft until the tutorial is saved
        void WriteDraft()
        {
            TakesAsUsed();
            try { TutorialDrafts.Write(Current, frames, live); }
            catch (System.Exception e) { Report("The recording could not be kept on disk: " + e.Message); }
        }

        public bool Save()
        {
            if (Recording) StopRecording();
            KeepAllUnlessChosen();
            TakesAsUsed();
            if (Current == null) return false;
            if (frames.Count == 0) { Report("There is nothing to save yet: record at least one step first."); return false; }
            if (string.IsNullOrWhiteSpace(Current.author))
                Current.author = flow != null && !string.IsNullOrWhiteSpace(flow.PersonName) ? flow.PersonName.Trim() : "Trainer";
            bool named = !string.IsNullOrWhiteSpace(Current.title);
            if (!named) Current.title = AutoTitle(System.DateTime.Now);
            string dir;
            try { dir = TutorialStore.Save(Current, frames, null, live); }
            catch (System.Exception e)
            {
                Report("The tutorial could not be saved: " + e.Message + " Its recordings are kept as a draft.");
                return false;
            }
            TutorialDrafts.Delete(Current.id);
            Profiles.Load().Add(Current.author);
            Dirty = false;
            int missing = Current.steps.Count - frames.Count;
            Status = (named ? "Saved." : $"Saved as \u201c{Current.title}\u201d; rename it any time.") + " It is now in the Learn list." +
                     (missing > 0 ? $" {UiCopy.Plural(missing, "step")} {(missing == 1 ? "has" : "have")} no recording yet." : "");
            Debug.Log("[XRE] Tutorial saved to " + dir);
            Saved?.Invoke(dir);
            if (flow != null) flow.RefreshLibrary(Current.id);
            return true;
        }

        public bool Close()
        {
            if (Recording) StopRecording();
            KeepAllUnlessChosen();
            if (HasUnsavedRecordings)
            {
                Status = "This tutorial is not saved yet.";
                LeaveAsked?.Invoke();
                return false;
            }
            if (demonstrator != null) demonstrator.gameObject.SetActive(false);
            return true;
        }

        // Drops the unsaved recordings
        public void Discard()
        {
            if (Recording) StopRecording();
            if (Current != null) foreach (var s in Current.steps) if (!string.IsNullOrEmpty(s.take)) CameraVideo.Discard(s.take);
            if (Current != null) TutorialDrafts.Delete(Current.id);
            frames.Clear();
            live.Clear();
            Dirty = false;
            Status = "Discarded.";
        }
    }
}
