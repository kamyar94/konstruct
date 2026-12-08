using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace XRE.GroupProject
{
    public enum TrainingMode { None, Teach, Learn }
    public enum TrainingState { Menu, Demonstration, Practice, Feedback, Retry }

    // The Teach and Learn flow
    public sealed partial class TrainingFlowManager : MonoBehaviour
    {
        public const int TrialsPerSession = 3;

        [SerializeField] SkeletonView learner;
        [SerializeField] SkeletonView demonstrator;
        [SerializeField] SkeletonView ghost;
        [SerializeField] TutorialEditor editor;
        [SerializeField] BodyDiagram monitor;
        [SerializeField] bool keyboardShortcuts = true;

        readonly List<TrialStats> results = new List<TrialStats>();
        readonly StepRecorder trialRecorder = new StepRecorder();
        string[] sessionSensors = new string[0];
        readonly PracticeCoach coach = new PracticeCoach();
        readonly BodyFit fit = new BodyFit();
        List<Tutorial> library = new List<Tutorial> { TutorialStore.BuiltIn() };
        int libraryIndex;
        PacedPlayback guide;
        PaceMode pace = PaceMode.FollowMyPace;
        float fitCheckAt;
        float fittedSpan = -1f;

        public TrainingState State { get; private set; } = TrainingState.Menu;
        public TrainingMode Mode { get; private set; } = TrainingMode.None;
        // The try at the current step
        public int Trial { get; private set; }
        public int Step { get; private set; }
        public IReadOnlyList<Tutorial> Library => library;
        public int TaskIndex => libraryIndex;
        public Tutorial Task => library[Mathf.Clamp(libraryIndex, 0, library.Count - 1)];
        public TutorialStep CurrentStep => Task.steps[Mathf.Clamp(Step, 0, Task.steps.Count - 1)];
        public TrialStats Current { get; private set; } = new TrialStats();
        public IReadOnlyList<TrialStats> Results => results;
        public SkeletonView Learner => learner;
        public SkeletonView Demonstrator => demonstrator;
        public SkeletonView Ghost => ghost;
        public TutorialEditor Editor => editor;
        public string PersonName { get; set; } = "";
        public bool CanRetry => false;
        public string LastSessionFolder { get; private set; }
        public event Action<TrainingState> StateChanged;

        public PaceMode Pace
        {
            get => pace;
            set
            {
                pace = value;
                if (guide != null) guide.Mode = value;
            }
        }

        public PacedPlayback GuidePlayback => guide;
        public BodyFit Fit => fit;

        void Awake() => LoadLastTrainee();

        void Start()
        {
            foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (canvas.renderMode == RenderMode.WorldSpace && canvas.worldCamera == null) canvas.worldCamera = Camera.main;
            if (learner != null) learner.FrameArrived += MeasureTrainee;
            RefreshLibrary(null);
            AttachCues();
            Apply();
            var phrases = new List<string>(PracticeCoach.Cues);
            for (int i = 1; i <= TrialsPerSession; i++) phrases.Add(TrialLine(i));
            Narrator.Prepare(phrases);
        }

        public static string TrialLine(int n) => $"Try {n}. Follow the guide.";

        void UpdateYouCaption()
        {
            if (learner == null || learnerReplaying || learner.Source == SkeletonView.SourceKind.Playback || learner.Title != YouCaption) return;
            string line = FigurePlatforms.GuideOnYou ? YouWithGuideLine : YouLine;
            if (learner.Subtitle != line) learner.Subtitle = line;
        }

        void Update()
        {
            UpdateYouCaption();
            bool trying = Mode == TrainingMode.Learn && State == TrainingState.Practice && !Restarting;
            if (trying && learner != null && learner.HasBody)
            {
                Current.Add(learner.Angles, Time.deltaTime);
                if (ghost != null && ghost.HasBody) Current.AddDeviation(learner.Angles, ghost.Angles, Time.deltaTime);
                var objects = TrainingObjects.Instance;
                if (objects != null && objects.TryReach(out float reach, out float guideReach) && reach >= 0f && guideReach >= 0f)
                    Current.AddReach(reach, guideReach, Time.deltaTime);
            }
            if (trying && learner != null)
            {
                string hint = coach.Update(Time.unscaledTimeAsDouble, learner.HasBody, learner.Angles, ghost != null && ghost.HasBody ? ghost.Angles : null);
                if (hint != null) Narrator.SayAfterSentence(hint);
            }
            TickRestart();
            if (Time.unscaledTime >= fitCheckAt) FitFigures();
            TickWatching();
            TickCues();
            if (monitor != null) monitor.ShowProgress(Mode == TrainingMode.Learn && State == TrainingState.Practice ? guide : null);
            if (keyboardShortcuts && !Typing()) ReadKeys();
        }

        void OnDestroy()
        {
            if (learner != null)
            {
                learner.FrameArrived -= MeasureTrainee;
                learner.FrameArrived -= ObserveTrainee;
                learner.FrameArrived -= RecordTrialFrame;
            }
        }

        void MeasureTrainee(BodySample s, double now)
        {
            if (learner.Source == SkeletonView.SourceKind.Kinect && s.HasBody) fit.Add(s.Positions, s.States);
        }

        // Each of the trainee's frames moves the guide on
        void ObserveTrainee(BodySample s, double now) => guide?.Observe(s, now);

        void FitFigures()
        {
            fitCheckAt = Time.unscaledTime + 1f;
            if (!fit.Ready) return;
            float span = BodyFit.Span(fit.Lengths);
            if (span <= 0f || (fittedSpan > 0f && Mathf.Abs(span - fittedSpan) < 0.02f * fittedSpan)) return;
            bool done = false;
            foreach (var view in new[] { learner, ghost })
                if (view != null && view.Avatar != null && view.Avatar.Ready) done |= view.Avatar.FitTo(span);
            if (done) fittedSpan = span;
        }

        // True while a text field takes the keyboard, so typing does not trigger the shortcuts
        public static bool Typing()
        {
            if (VirtualKeyboard.Typing || SpatialTyping.KeyboardOpen) return true;
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            var field = selected != null ? selected.GetComponent<TMP_InputField>() : null;
            return field != null && field.isFocused;
        }

        void ReadKeys()
        {
            var k = Keyboard.current;
            if (k == null) return;
            if (k.tKey.wasPressedThisFrame) StartTeach();
            if (k.lKey.wasPressedThisFrame) StartLearn();
            if (k.spaceKey.wasPressedThisFrame || k.nKey.wasPressedThisFrame) Next();
            if (k.mKey.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame) BackToMenu();
            if (k.hKey.wasPressedThisFrame) ViveControllerModel.HelpOn = !ViveControllerModel.HelpOn;
            if (k.leftArrowKey.wasPressedThisFrame) ReviewStep(-1);
            if (k.rightArrowKey.wasPressedThisFrame) ReviewStep(1);
            if (k.dKey.wasPressedThisFrame && learner != null)
                learner.SetSource(learner.Source == SkeletonView.SourceKind.Kinect ? SkeletonView.SourceKind.Demo : SkeletonView.SourceKind.Kinect);
        }

        public void RefreshLibrary(string selectId)
        {
            string keep = selectId ?? Task.id;
            library = TutorialStore.All();
            libraryIndex = Mathf.Max(0, library.FindIndex(t => t.id == keep));
        }

        public void SelectTask(int index)
        {
            if (State == TrainingState.Menu && index >= 0 && index < library.Count) libraryIndex = index;
        }

        public void StartTeach()
        {
            if (State != TrainingState.Menu) return;
            StopWatching();
            Mode = TrainingMode.Teach;
            if (editor != null) editor.New(PersonName);
            Go(TrainingState.Demonstration);
        }

        public void StartLearn()
        {
            if (State != TrainingState.Menu) return;
            Mode = TrainingMode.Learn;
            Trial = 1;
            Step = 0;
            results.Clear();
            sessionSensors = new string[0];
            Current = new TrialStats();
            BeginSession();
            PlayStepStart();
            Go(TrainingState.Demonstration);
            SayStepStart();
        }

        // The page's main action
        public void Next()
        {
            if (Mode != TrainingMode.Learn) return;
            switch (State)
            {
                case TrainingState.Demonstration: BeginTrial(Trial); break;
                case TrainingState.Practice:
                    if (Restarting) CallOffRestart();
                    else FinishTrial();
                    break;
                case TrainingState.Feedback: NextStep(); break;
                case TrainingState.Retry: BeginTrial(Trial); break;
            }
        }

        public void Retry() => Next();

        public void BackToMenu()
        {
            if (Mode == TrainingMode.Teach && editor != null && !editor.Close()) return;
            if (Mode == TrainingMode.Learn) FinishSession();
            Mode = TrainingMode.None;
            RestoreCues();
            Go(TrainingState.Menu);
        }

        // Another step's start, from a step start
        public void ReviewStep(int delta)
        {
            if (Mode != TrainingMode.Learn || State != TrainingState.Demonstration) return;
            Step = Mathf.Clamp(Step + delta, 0, Mathf.Max(0, Task.steps.Count - 1));
            PlayStepStart();
            StateChanged?.Invoke(State);
            SayStepStart();
        }

        // Reads the step that is being demonstrated
        void SayStep()
        {
            string body = string.IsNullOrWhiteSpace(CurrentStep.description) ? Task.description : CurrentStep.description;
            Narrator.SayStep(CurrentStep.title, body);
        }

        // The ghost plays the step being tried, at the trainee's pace or in real time
        void PlayGhost(bool hold = false)
        {
            if (ghost == null) return;
            var frames = CorrectFrames(Step);
            if (frames.Count > 0)
            {
                guide = new PacedPlayback(frames, new[] { 0 }, new[] { CurrentStep.title }, fit, hold ? PaceMode.FollowMyPace : pace);
                ghost.SetPlayback(guide);
                RecordingPlayback.Raise(ghost, Task, Task.BuiltIn ? null : new StepClockAt(guide, Step));
            }
            else
            {
                guide = null;
                ghost.SetSource(SkeletonView.SourceKind.Demo);
                RecordingPlayback.Raise(ghost, Task, null);
            }
            ShowCorrectAtGuide(frames);
        }

        void ShowCorrectAtGuide(List<RecordedFrame> frames)
        {
            if (demonstrator == null) return;
            demonstrator.Title = CorrectCaption;
            demonstrator.Subtitle = ShowsStepLine(CurrentStep != null ? CurrentStep.title : "", Step);
            var paced = guide;
            if (paced == null || frames.Count == 0)
            {
                demonstrator.SetSource(SkeletonView.SourceKind.Demo);
                RecordingPlayback.Raise(demonstrator, Task, null);
                return;
            }
            var atGuide = new ReplaySource(frames, new ReplayClock(paced.Duration), _ => paced.Index) { StepIndex = Step };
            demonstrator.SetPlayback(atGuide);
            RecordingPlayback.Raise(demonstrator, Task, Task.BuiltIn ? null : atGuide);
        }

        // A try at the current step
        void BeginTrial(int n)
        {
            Trial = n;
            Current = new TrialStats();
            var load = LoadOfStep(Task, Step);
            Current.LoadKg = load.Kg;
            Current.LoadShock = load.Shock;
            BeginTry();
            PlayGhost();
            trialRecorder.Start();
            sessionSensors = RecordingInfo.Union(sessionSensors, RecordingInfo.Sensors());
            if (learner != null)
            {
                learner.FrameArrived += RecordTrialFrame;
                learner.FrameArrived += ObserveTrainee;
            }
            coach.Reset();
            Go(TrainingState.Practice);
            Narrator.Say(TrialLine(n), true);
        }

        void RecordTrialFrame(BodySample s, double now) => trialRecorder.Add(s, now, false, Pose.identity, Pose.identity, Pose.identity);

        void FinishTrial()
        {
            if (learner != null)
            {
                learner.FrameArrived -= RecordTrialFrame;
                learner.FrameArrived -= ObserveTrainee;
            }
            Current.Pace = pace;
            Current.Reached = guide != null ? guide.Progress : -1f;
            Current.GuideSeconds = guide != null ? guide.Duration : 0f;
            var frames = trialRecorder.Stop();
            var objects = TrainingObjects.Instance?.EndAttempt(frames.Count > 0);
            results.Add(Current);
            // Tries are kept for the live body only
            ShowStepEnd(MakeTry(frames, objects));
            Go(TrainingState.Feedback);
            Narrator.Say(Current.Advice(), true);
        }

        void Go(TrainingState next)
        {
            if (State == TrainingState.Practice && next != TrainingState.Practice)
            {
                if (learner != null)
                {
                    learner.FrameArrived -= RecordTrialFrame;
                    learner.FrameArrived -= ObserveTrainee;
                }
                if (TrainingObjects.Instance != null && TrainingObjects.Instance.Attempting) TrainingObjects.Instance.EndAttempt(false);
                restartAt = double.NaN;
            }
            bool stepPage = next == TrainingState.Demonstration || next == TrainingState.Feedback;
            if (!stepPage) EndStepReplay();
            State = next;
            Apply();
            StateChanged?.Invoke(next);
        }

        public static bool DemonstratorShown(TrainingMode mode, TrainingState state, bool watching) =>
            watching || (mode == TrainingMode.Learn && state != TrainingState.Menu);

        void Apply()
        {
            if (demonstrator != null && Mode != TrainingMode.Teach) demonstrator.gameObject.SetActive(DemonstratorShown(Mode, State, watching != null));
            if (ghost != null) ghost.gameObject.SetActive(Mode == TrainingMode.Learn && (State == TrainingState.Practice || State == TrainingState.Retry));
            if (monitor != null) monitor.Reference = State == TrainingState.Demonstration || State == TrainingState.Feedback ? demonstrator : ghost;
            ViveControllerModel.ShowGuide = State != TrainingState.Practice;
        }

        // The figures of the last try
        public string FeedbackText() => Current.Summary() + "\n\n" + Current.Advice();
    }

    // Trunk and knee statistics for one trial, and the difference from the reference when a ghost is shown
    public sealed class TrialStats
    {
        public PaceMode Pace = PaceMode.FollowMyPace;
        public float Reached = -1f;
        public float LoadKg = -1f;
        public float ReachSeconds, ReachSum, GuideReachSum;
        public bool LoadShock;
        // REBA's load or force score for the task's object
        public int LoadScore => TaskLoad.RebaScore(new TaskLoad.Load { Kg = LoadKg, Shock = LoadShock });
        public float GuideSeconds;           // the recorded task's own length
        public float Seconds;
        public float TrackedSeconds;
        public float PeakTrunk = float.NaN;
        public float PeakKnee = float.NaN;
        public readonly float[] TrunkBandSeconds = new float[4];   // indexed by Band
        public float DeviationSeconds, TrunkDeviationSum, KneeDeviationSum;

        public void Add(BodyAngles a, float dt)
        {
            Seconds += dt;
            if (!a.TrunkFlexion.Valid) return;
            TrackedSeconds += dt;
            float trunk = a.TrunkFlexion.Value;
            if (float.IsNaN(PeakTrunk) || trunk > PeakTrunk) PeakTrunk = trunk;
            TrunkBandSeconds[(int)JointAngles.TrunkFlexionBand(trunk)] += dt;
            float knee = a.PeakKnee();
            if (!float.IsNaN(knee) && (float.IsNaN(PeakKnee) || knee > PeakKnee)) PeakKnee = knee;
        }

        public void AddDeviation(BodyAngles learner, BodyAngles reference, float dt)
        {
            if (!learner.TrunkFlexion.Valid || !reference.TrunkFlexion.Valid) return;
            DeviationSeconds += dt;
            TrunkDeviationSum += Mathf.Abs(learner.TrunkFlexion.Value - reference.TrunkFlexion.Value) * dt;
            float lk = learner.PeakKnee(), rk = reference.PeakKnee();
            if (!float.IsNaN(lk) && !float.IsNaN(rk)) KneeDeviationSum += Mathf.Abs(lk - rk) * dt;
        }

        public float MeanTrunkDeviation => DeviationSeconds > 0f ? TrunkDeviationSum / DeviationSeconds : float.NaN;
        public float MeanKneeDeviation => DeviationSeconds > 0f ? KneeDeviationSum / DeviationSeconds : float.NaN;

        // Share of tracked time with the trunk flexed beyond 20 degrees
        public float ShareTrunkAbove20 =>
            TrackedSeconds > 0f ? (TrunkBandSeconds[(int)Band.Warn] + TrunkBandSeconds[(int)Band.Bad]) / TrackedSeconds : 0f;

        public string Summary()
        {
            if (TrackedSeconds <= 0f) return "No body was tracked during this trial.";
            string knee = float.IsNaN(PeakKnee) ? "not visible" : $"{PeakKnee:0}°";
            string dev = float.IsNaN(MeanTrunkDeviation) ? "" : $"\nAway from the reference: trunk {MeanTrunkDeviation:0}°, knees {MeanKneeDeviation:0}° on average.";
            return $"Peak trunk flexion {PeakTrunk:0}°\nTrunk beyond 20° for {ShareTrunkAbove20 * 100f:0}% of the time\nPeak knee flexion {knee}{dev}{PaceLine()}{LoadLine()}{ReachLine()}";
        }

        public void AddReach(float trainee, float guide, float dt)
        {
            ReachSeconds += dt;
            ReachSum += trainee * dt;
            GuideReachSum += guide * dt;
        }

        public float MeanReach => ReachSeconds > 0f ? ReachSum / ReachSeconds : float.NaN;
        public float MeanGuideReach => ReachSeconds > 0f ? GuideReachSum / ReachSeconds : float.NaN;

        public string ReachLine() =>
            ReachSeconds < 0.5f ? "" : $"\nThe load was held {MeanReach * 100f:0} cm from your body on average; the guide held it at {MeanGuideReach * 100f:0} cm.";

        // The object's weight and its REBA load score, when the task has an object with a weight
        public string LoadLine() =>
            LoadKg < 0f ? "" : $"\nLoad {LoadKg:0.#} kg{(LoadShock ? " with a sudden pull" : "")}: REBA load score {LoadScore}.";

        // How far through the task the trainee got at their own pace, against the recording's length
        public string PaceLine()
        {
            if (Reached < 0f || Pace != PaceMode.FollowMyPace) return "";
            return $"\nTask reached {Reached * 100f:0}% in {Seconds:0} s (the guide's recording takes {GuideSeconds:0} s).";
        }

        public string Short() =>
            TrackedSeconds <= 0f ? "no data" : $"trunk peak {PeakTrunk:0}°, beyond 20° for {ShareTrunkAbove20 * 100f:0}%" +
                                              (float.IsNaN(MeanTrunkDeviation) ? "" : $", {MeanTrunkDeviation:0}° from the reference") +
                                              (Reached >= 0f && Pace == PaceMode.FollowMyPace ? $", {Reached * 100f:0}% of the task" : "");

        public const string AdviceNoBody = "Stand where the cameras can see all of you.",
            AdviceTooFar = "Your back bent too far. Bend your knees more. Keep the box close to your body.",
            AdviceKneesStraight = "Your knees stayed almost straight. The lift came from your back. Squat deeper.",
            AdviceALittle = "Your back bent a little. Keep it straighter.",
            AdviceWellDone = "Your back stayed straight. Well done.";
        public static readonly string[] AdviceLines = { AdviceNoBody, AdviceTooFar, AdviceKneesStraight, AdviceALittle, AdviceWellDone };

        public string Advice()
        {
            if (TrackedSeconds <= 0f) return AdviceNoBody;
            if (PeakTrunk > 60f) return AdviceTooFar;
            if (PeakTrunk > 20f && (float.IsNaN(PeakKnee) || PeakKnee < 30f)) return AdviceKneesStraight;
            if (PeakTrunk > 20f) return AdviceALittle;
            return AdviceWellDone;
        }
    }
}
