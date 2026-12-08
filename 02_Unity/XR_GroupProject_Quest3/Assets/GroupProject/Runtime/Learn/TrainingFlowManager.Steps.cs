using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace XRE.GroupProject
{
    // Learn session flow step by step, with per-try recording, comparison and the trainee's profile
    public sealed partial class TrainingFlowManager
    {
        public const string CorrectCaption = "The correct way", LastTryCaption = "Your last try", ThisTryCaption = "This try";
        // Each figure's caption says what it is for
        public const string YouCaption = "You", YouLine = "Moves as you move", YouWithGuideLine = "Moves as you move · the outline is the guide";
        public static string ShowsStepLine(string stepTitle, int step) =>
            string.IsNullOrWhiteSpace(stepTitle) ? $"Shows step {step + 1}" : "Shows the step: " + stepTitle.Trim();
        public const float WatchGapSeconds = 0.8f;

        readonly List<StepTry> tries = new List<StepTry>();
        readonly StepReplay replay = new StepReplay();
        readonly CueSettings looseCues = new CueSettings();
        readonly Dictionary<int, List<RecordedFrame>> correctFrames = new Dictionary<int, List<RecordedFrame>>();
        string correctOf;
        ProfileSession session;
        StepTry previousTry;
        StepComparison stepEnd;
        double restartAt = double.NaN;
        DateTime tryStarted;
        bool tryLive;
        CueSettings tryShown;
        bool learnerReplaying;
        SkeletonView.SourceKind learnerKind = SkeletonView.SourceKind.Kinect;
        string learnerTitle, learnerSubtitle;
        ProfileSession watching;
        readonly List<(TryRecord record, List<RecordedFrame> frames, StepObjects objects)> watchList = new List<(TryRecord, List<RecordedFrame>, StepObjects)>();
        Tutorial watchTask;
        int watchIndex = -1;
        double watchNextAt = double.NaN;

        public TraineeProfile Trainee { get; private set; }
        public CueSettings Cues => Trainee != null ? Trainee.Cues : looseCues;
        public IReadOnlyList<StepTry> Tries => tries;
        // At a step start from the second try
        public StepTry PreviousTry => previousTry;
        // At a step end
        public StepComparison StepEnd => stepEnd;
        public StepTry LastTry => LastTryAt(Step);
        public bool FirstTryAtStep => TriesAt(Step) == 0;
        public bool LastStep => Step >= Task.steps.Count - 1;
        public string StepStartSentence => previousTry?.Comparison?.StartSentence ?? "";
        public StepReplay Replay => replay;
        public ProfileSession Session => session;
        public ProfileSession Watching => watching;
        // A problem the person must see
        public event Action<string> Problem;
        // The task's end after the last step's Finish
        public event Action<TaskResult> TaskCompleted;
        public TaskResult Completed { get; private set; }

        public int TriesAt(int step) => tries.Count(t => t.Step == step);

        StepTry LastTryAt(int step)
        {
            for (int i = tries.Count - 1; i >= 0; i--)
                if (tries[i].Step == step) return tries[i];
            return null;
        }

        public void ChooseTrainee(TraineeProfile p)
        {
            if (p == null || string.IsNullOrWhiteSpace(p.name)) return;
            try { ProfileStore.MarkTrained(p, DateTime.Now); }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] Profile not written: " + e.Message);
                Problem?.Invoke("The profile could not be written: " + UiCopy.Clean(e.Message));
            }
            Trainee = p;
            PersonName = p.name;
        }

        public void ChooseTrainee(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            ChooseTrainee(ProfileStore.Find(name) ?? new TraineeProfile { name = name.Trim() });
        }

        public void ForgetTrainee(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            if (Trainee != null && ProfileStore.SameName(Trainee.name, name)) Trainee = null;
            if (ProfileStore.SameName(PersonName, name)) PersonName = "";
        }

        public void SaveCues()
        {
            if (Trainee == null || !Trainee.OnDisk) return;
            try { ProfileStore.Save(Trainee); }
            catch (Exception e) { Debug.LogWarning("[XRE] Show settings not kept: " + e.Message); }
        }

        void LoadLastTrainee()
        {
            try
            {
                var last = ProfileStore.Last(ProfileStore.All());
                if (last == null) return;
                if (string.IsNullOrEmpty(PersonName)) PersonName = last.name;
                if (last.OnDisk && ProfileStore.SameName(last.name, PersonName)) Trainee = last;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] Profiles not read: " + e.Message);
            }
        }

        void BeginSession()
        {
            StopWatching();
            tries.Clear();
            correctFrames.Clear();
            correctOf = Task.id;
            previousTry = null;
            stepEnd = null;
            if (!string.IsNullOrWhiteSpace(PersonName) && (Trainee == null || !ProfileStore.SameName(Trainee.name, PersonName)))
                Trainee = ProfileStore.Find(PersonName);
            session = ProfileStore.NewSession(Trainee != null ? Trainee.name : PersonName, Task, DateTime.Now);
            ApplyCues();
        }

        void FinishSession()
        {
            if (session == null) return;
            session.ended = ProfileText.StampOf(DateTime.Now);
            try { ProfileStore.SaveSession(session); }
            catch (Exception e) { Debug.LogWarning("[XRE] Session not finished on disk: " + e.Message); }
            session = null;
        }

        // The correct way of a step
        List<RecordedFrame> CorrectFrames(int step)
        {
            if (correctOf != Task.id)
            {
                correctFrames.Clear();
                correctOf = Task.id;
            }
            if (!correctFrames.TryGetValue(step, out var f)) correctFrames[step] = f = CorrectFramesOf(Task, step);
            return f;
        }

        static List<RecordedFrame> CorrectFramesOf(Tutorial task, int step)
        {
            if (task == null) return new List<RecordedFrame>();
            if (task.BuiltIn) return DemoBodySource.Cycle();
            try { return TutorialStore.LoadFrames(task, step) ?? new List<RecordedFrame>(); }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] The step's recording not read: " + e.Message);
                return new List<RecordedFrame>();
            }
        }

        // The weight handled in the current step, for the try's REBA load score
        static TaskLoad.Load LoadOfStep(Tutorial task, int step)
        {
            if (TaskLoad.ForStep == null || task == null) return TaskLoad.None;
            try { return TaskLoad.ForStep(task, step); }
            catch (Exception) { return TaskLoad.None; }
        }

        // A step's start
        void PlayStepStart()
        {
            Trial = TriesAt(Step) + 1;
            previousTry = LastTryAt(Step);
            stepEnd = null;
            var correct = CorrectFrames(Step);
            if (previousTry != null && previousTry.HasFrames && learner != null)
            {
                ShowPair(previousTry, correct, LastTryCaption, "");
                return;
            }
            EndLearnerReplay();
            replay.Stop();
            if (demonstrator == null) return;
            demonstrator.Title = CorrectCaption;
            demonstrator.Subtitle = ShowsStepLine(CurrentStep.title, Step);
            if (correct.Count > 0) replay.PlayCorrect(demonstrator, correct, Task, Step);
            else
            {
                demonstrator.SetSource(SkeletonView.SourceKind.Demo);
                RecordingPlayback.Raise(demonstrator, Task, null);
            }
        }

        // What a step's start says by itself
        void SayStepStart()
        {
            if (previousTry == null) SayStep();
        }

        // A step's end
        void ShowStepEnd(StepTry t)
        {
            if (t != null && t.HasFrames && learner != null)
            {
                ShowPair(t, CorrectFrames(t.Step), ThisTryCaption, "");
                return;
            }
            EndLearnerReplay();
            var correct = CorrectFrames(Step);
            if (demonstrator != null && correct.Count > 0)
            {
                demonstrator.Title = CorrectCaption;
                demonstrator.Subtitle = ShowsStepLine(CurrentStep != null ? CurrentStep.title : "", Step);
                replay.PlayCorrect(demonstrator, correct, Task, Step);
            }
        }

        void ShowPair(StepTry t, List<RecordedFrame> correct, string youCaption, string youSubtitle)
        {
            BeginLearnerReplay(youCaption, youSubtitle);
            if (demonstrator != null)
            {
                demonstrator.Title = CorrectCaption;
                demonstrator.Subtitle = ShowsStepLine(CurrentStep != null ? CurrentStep.title : "", Step);
                if (correct.Count == 0)
                {
                    demonstrator.SetSource(SkeletonView.SourceKind.Demo);
                    RecordingPlayback.Raise(demonstrator, Task, null);
                }
            }
            replay.PlayPair(learner, t.Frames, t.Objects, demonstrator, correct, t.Align, Task, t.Step);
        }

        // The trainee's own figure plays a recording
        void BeginLearnerReplay(string title, string subtitle)
        {
            if (learner == null) return;
            if (!learnerReplaying)
            {
                learnerKind = learner.Source == SkeletonView.SourceKind.Playback ? SkeletonView.SourceKind.Demo : learner.Source;
                learnerTitle = learner.Title;
                learnerSubtitle = learner.Subtitle;
                learnerReplaying = true;
            }
            learner.Title = title;
            learner.Subtitle = subtitle;
        }

        void EndLearnerReplay()
        {
            if (!learnerReplaying || learner == null)
            {
                learnerReplaying = false;
                return;
            }
            learnerReplaying = false;
            bool ours = replay.Shows(learner);
            replay.Stop();
            if (ours) learner.SetSource(learnerKind);
            learner.Title = learnerTitle ?? YouCaption;
            learner.Subtitle = learnerSubtitle ?? "";
        }

        void EndStepReplay()
        {
            EndLearnerReplay();
            replay.Stop();
        }

        // Step end
        public void TryStepAgain()
        {
            if (Mode != TrainingMode.Learn || State != TrainingState.Feedback) return;
            PlayStepStart();
            Go(TrainingState.Demonstration);
            SayStepStart();
        }

        // Step end
        public void NextStep()
        {
            if (Mode != TrainingMode.Learn || State != TrainingState.Feedback) return;
            if (LastStep)
            {
                CompleteTask();
                return;
            }
            Step++;
            PlayStepStart();
            Go(TrainingState.Demonstration);
            SayStepStart();
        }

        // The task's end
        void CompleteTask()
        {
            Completed = TaskResult.Of(Task, tries);
            if (session != null) session.score = Completed.Score;
            TaskCompleted?.Invoke(Completed);
            BackToMenu();
        }

        // During a try
        public void ResetTry()
        {
            if (Mode != TrainingMode.Learn || State != TrainingState.Practice) return;
            DropTry();
            restartAt = Time.unscaledTimeAsDouble + HandsFreeRecording.CountdownSeconds;
            PlayGhost(true);
            HandsFreeRecording.Instance?.RequestRestart(restartAt);
        }

        // The start count after a Reset runs
        public bool Restarting => !double.IsNaN(restartAt);

        // The count's word while it runs, "" otherwise
        public string RestartWord => Restarting ? Mathf.Max(1, Mathf.CeilToInt((float)(restartAt - Time.unscaledTimeAsDouble))).ToString() : "";

        // The count's end
        public void BeginAgain()
        {
            if (!Restarting || Mode != TrainingMode.Learn || State != TrainingState.Practice) return;
            restartAt = double.NaN;
            BeginTrial(Trial);
        }

        // Without the hands-free count, the try begins at the count's end all the same
        void TickRestart()
        {
            if (!Restarting || Time.unscaledTimeAsDouble < restartAt) return;
            var hands = HandsFreeRecording.Instance;
            if (hands == null || !hands.CountingRestart) BeginAgain();
        }

        // Stop during the count
        void CallOffRestart()
        {
            restartAt = double.NaN;
            PlayStepStart();
            Go(TrainingState.Demonstration);
        }

        // The try under way let go
        void DropTry()
        {
            if (learner != null)
            {
                learner.FrameArrived -= RecordTrialFrame;
                learner.FrameArrived -= ObserveTrainee;
            }
            trialRecorder.Stop();
            if (TrainingObjects.Instance != null && TrainingObjects.Instance.Attempting) TrainingObjects.Instance.EndAttempt(false);
            JointCorrections.Of(this)?.TakeSpoken();
            Current = new TrialStats();
            tryShown = null;
        }

        public void WatchAgain()
        {
            if (watching != null)
            {
                replay.Restart();
                watchNextAt = double.NaN;
                return;
            }
            if (Mode != TrainingMode.Learn) return;
            if (State == TrainingState.Demonstration) PlayStepStart();
            else if (State == TrainingState.Feedback) ShowStepEnd(LastTryAt(Step));
        }

        // Jumps both figures to a moment of the try and holds them there
        public void SeekReplay(float seconds) => replay.Seek(seconds, false);

        void BeginTry()
        {
            EndStepReplay();
            tryStarted = DateTime.Now;
            tryLive = learner != null && learner.Source == SkeletonView.SourceKind.Kinect;
            tryShown = Cues.Copy();
            TrainingObjects.Instance?.BeginAttempt(Step, () => trialRecorder.Seconds);
            JointCorrections.Of(this)?.BeginTry(Time.unscaledTimeAsDouble, Step);
        }

        // The try just made
        StepTry MakeTry(List<RecordedFrame> frames, StepObjects objects)
        {
            var correct = CorrectFrames(Step);
            var last = LastTryAt(Step);
            var t = new StepTry
            {
                Step = Step, Attempt = Trial, Frames = frames ?? new List<RecordedFrame>(), Objects = objects, Stats = Current,
                Started = tryStarted, Ended = DateTime.Now, Live = tryLive, Shown = tryShown ?? Cues.Copy(),
                Corrections = JointCorrections.Of(this)?.TakeSpoken() ?? new List<SpokenCorrection>(),
            };
            t.Align = StepCompare.Align(t.Frames, correct);
            t.Comparison = StepCompare.Compare(AngleSeries.Of(t.Frames), AngleSeries.Of(correct), t.Align, last?.Comparison);
            t.Record = StepTry.RecordOf(t, CurrentStep.title);
            tries.Add(t);
            stepEnd = t.Comparison;
            SaveTry(t);
            return t;
        }

        void SaveTry(StepTry t)
        {
            if (!t.Live || !t.HasFrames || session == null) return;
            try
            {
                if (Trainee == null || !Trainee.OnDisk)
                    Trainee = ProfileStore.Create(Trainee != null ? Trainee.name : string.IsNullOrWhiteSpace(PersonName) ? "Trainee" : PersonName);
                session.sensors = RecordingInfo.Union(sessionSensors, RecordingInfo.Sensors());
                ProfileStore.SaveTry(Trainee, session, t.Record, t.Frames, t.Objects);
                LastSessionFolder = session.Folder;
                Debug.Log("[XRE] Try saved to " + session.Folder);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] Try not saved: " + e.Message);
                Problem?.Invoke("This try could not be saved in the profile: " + UiCopy.Clean(e.Message));
            }
        }

        public bool WatchSession(ProfileSession s)
        {
            if (s == null || learner == null || State != TrainingState.Menu) return false;
            StopWatching();
            foreach (var r in s.tries)
            {
                var frames = ProfileStore.LoadFrames(s, r);
                if (frames.Count > 0) watchList.Add((r, frames, s.Earlier ? null : ProfileStore.LoadObjects(s, r)));
            }
            if (watchList.Count == 0) return false;
            watching = s;
            watchTask = library.Find(t => t.id == s.taskId);
            if (watchTask == null && s.taskId == TutorialStore.BuiltInId) watchTask = TutorialStore.BuiltIn();
            if (watchTask == null)
            {
                try { watchTask = TutorialStore.All().Find(t => t.id == s.taskId); }
                catch (Exception) { watchTask = null; }
            }
            PlayWatched(0);
            return true;
        }

        void PlayWatched(int i)
        {
            watchIndex = i;
            watchNextAt = double.NaN;
            var (record, frames, objects) = watchList[i];
            var correct = watching.Earlier
                ? (watchTask != null ? TaskFrames.Whole(watchTask, out _, out _) : new List<RecordedFrame>())
                : CorrectFramesOf(watchTask, record.step);
            BeginLearnerReplay(ThisTryCaption, watching.Earlier ? $"Trial {record.attempt}" : $"Step {record.step + 1}, try {record.attempt}");
            if (demonstrator != null)
            {
                demonstrator.Title = CorrectCaption;
                demonstrator.Subtitle = ShowsStepLine(CurrentStep != null ? CurrentStep.title : "", Step);
                demonstrator.gameObject.SetActive(correct.Count > 0);
            }
            replay.PlayPair(learner, frames, objects, demonstrator, correct, StepCompare.Align(frames, correct), watchTask, record.step, !watching.Earlier);
        }

        void TickWatching()
        {
            if (watching == null || !replay.Active || !replay.Ended) return;
            double now = Time.unscaledTimeAsDouble;
            if (double.IsNaN(watchNextAt)) watchNextAt = now + WatchGapSeconds;
            else if (now >= watchNextAt && watchIndex + 1 < watchList.Count) PlayWatched(watchIndex + 1);
        }

        public void StopWatching()
        {
            if (watching == null) return;
            watching = null;
            watchList.Clear();
            watchTask = null;
            watchIndex = -1;
            EndLearnerReplay();
            replay.Stop();
            if (demonstrator != null && Mode == TrainingMode.None) demonstrator.gameObject.SetActive(false);
        }
    }
}
