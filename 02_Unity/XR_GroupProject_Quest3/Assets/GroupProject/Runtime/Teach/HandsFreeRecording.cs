using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace XRE.GroupProject
{
    // Recording a Teach step without pointing at the tablet or turning to it
    public sealed class HandsFreeRecording : MonoBehaviour
    {
        public enum Phase { Idle, Countdown, Recording, Ending }

        public const float CountdownSeconds = 3f, EndSeconds = 3f, StillBeforeEnd = 1f, ResultSeconds = 5f, GoShowSeconds = 0.8f;
        public const float KeepStill = 0.5f;
        public const string StartPhrase = VoiceCommands.StartRecording, StopPhrase = VoiceCommands.StopRecording, KeepGoingPhrase = VoiceCommands.KeepGoing;
        // Degrees from vertical within which the trunk counts as upright
        public const float UprightDegrees = 25f;
        public const string EndTitle = "Ending the try", KeepGoingLine = "Move, or say “keep going”, to continue", StillGoingLine = "Still going.";
        public const float StillGoingSeconds = 1f;
        const string GoLine = "Go.", StoppedLine = "Recording stopped.", SavedLine = "Step saved.", DoneLine = "Done.";
        const float SmoothShare = 0.35f;

        [SerializeField] TutorialEditor editor;
        [SerializeField] SkeletonView learner;
        [SerializeField] TrainerTablet tablet;

        public static HandsFreeRecording Instance { get; private set; }
        public bool Armed { get; private set; }
        public Phase Now { get; private set; } = Phase.Idle;
        public bool VoiceReady => VoiceCommands.Instance != null && VoiceCommands.Instance.Ready;
        public bool OnStepPage => tablet != null && tablet.Current == TrainerTablet.Page.TeachStep && editor != null && editor.Current != null;
        // Hands-free on, or hands only
        public bool Auto => Armed || HandsOnlyMode.Active;
        public bool EndsByStillness => true;
        bool AtLearnStart => flow != null && flow.Mode == TrainingMode.Learn
                             && (flow.State == TrainingState.Demonstration || flow.State == TrainingState.Retry);
        bool LearnStart => HandsOnlyMode.Active && AtLearnStart;
        bool LearnTry => flow != null && flow.Mode == TrainingMode.Learn && flow.State == TrainingState.Practice;
        public RealMove Mover => mover;

        readonly MarkWatch startWatch = new MarkWatch { Hold = 1.2f };
        readonly RealMove mover = new RealMove();
        readonly Vector3[] smooth = new Vector3[KJ.Count];
        bool leftMark = true, everMoved, smoothStarted, countingForLearn, restarting;
        int lastCount;
        double countdownEnds, endEnds, goAt = double.NegativeInfinity, stoppedAt = double.NegativeInfinity;
        TrainingFlowManager flow;
        RoomAligner aligner;
        InputAction[] click, pad;

        static double Clock => Time.unscaledTimeAsDouble;

        void Awake()
        {
            Instance = this;
            if (editor == null) editor = GetComponent<TutorialEditor>();
            click = new InputAction[2];
            pad = new InputAction[2];
            for (int i = 0; i < 2; i++)
            {
                string hand = i == 0 ? "{LeftHand}" : "{RightHand}";
                click[i] = new InputAction(binding: $"<XRController>{hand}/{{Primary2DAxisClick}}");
                pad[i] = new InputAction(binding: $"<XRController>{hand}/{{Primary2DAxis}}");
                click[i].Enable();
                pad[i].Enable();
            }
        }

        void Start()
        {
            if (tablet == null) tablet = FindFirstObjectByType<TrainerTablet>();
            if (learner == null && editor != null) learner = editor.Learner;
            if (learner != null) learner.FrameArrived += OnFrame;
            flow = FindFirstObjectByType<TrainingFlowManager>();
            aligner = FindFirstObjectByType<RoomAligner>();
            VoiceCommands.Ensure().PhraseHeard += OnPhrase;
            Narrator.Prepare(new[] { GoLine, StoppedLine, SavedLine, DoneLine });
        }

        // The step page's spoken phrases
        void OnPhrase(string phrase)
        {
            if (phrase == KeepGoingPhrase)
            {
                if (Now == Phase.Ending) KeepGoing();
                return;
            }
            if (!OnStepPage || editor == null) return;
            if (phrase == StartPhrase && !editor.Recording && Now == Phase.Idle) StartStep();
            else if (phrase == StopPhrase && editor.Recording) StopNow(false);
        }

        public Vector3 MarkInKinect() => aligner != null && aligner.StandInKinect(out Vector3 k) ? k : StandSpot.InKinect;

        // Start from the laptop, a spoken word or a look
        public bool RequestStart()
        {
            if (Now != Phase.Idle) return false;
            if (OnStepPage && editor != null && !editor.Recording) BeginCountdown(false);
            else if (AtLearnStart) BeginCountdown(true);
            return Now == Phase.Countdown;
        }

        // Start from the laptop
        public void RequestStartAsked()
        {
            if (Now != Phase.Idle) return;
            if (OnStepPage && editor != null && !editor.Recording) StartStep();
            else RequestStart();
        }

        // Reset during a Learn try
        public bool RequestRestart(double ends)
        {
            if (!LearnTry) return false;
            countingForLearn = true;
            restarting = true;
            Now = Phase.Countdown;
            countdownEnds = ends;
            lastCount = 0;
            return true;
        }

        // A Learn try's start count runs
        public bool CountingForLearn => Now == Phase.Countdown && countingForLearn;
        // The count after a Reset runs
        public bool CountingRestart => Now == Phase.Countdown && restarting;

        public bool RequestStop()
        {
            if (Now == Phase.Countdown)
            {
                Now = Phase.Idle;
                if (restarting)
                {
                    restarting = false;
                    if (LearnTry) flow.Next();
                }
                return true;
            }
            if (editor != null && editor.Recording)
            {
                StopNow(false);
                return true;
            }
            if (LearnTry)
            {
                countingForLearn = true;
                StopNow(false);
                return true;
            }
            return false;
        }

        public bool CanStart => Now == Phase.Idle && ((OnStepPage && editor != null && !editor.Recording) || AtLearnStart);
        public bool CanStop => Now == Phase.Countdown || (editor != null && editor.Recording) || LearnTry;

        void OnDestroy()
        {
            if (learner != null) learner.FrameArrived -= OnFrame;
            if (click != null) foreach (var a in click) a?.Dispose();
            if (pad != null) foreach (var a in pad) a?.Dispose();
            if (VoiceCommands.Instance != null) VoiceCommands.Instance.PhraseHeard -= OnPhrase;
            if (Instance == this) Instance = null;
        }

        public void SetArmed(bool on)
        {
            Armed = on;
            startWatch.Clear();
            leftMark = true;
            if (!on && Now == Phase.Countdown && !HandsOnlyMode.Active) Now = Phase.Idle;
        }

        public void Toggle()
        {
            if (editor == null) return;
            if (editor.Recording) StopNow(false);
            else if (Now == Phase.Countdown) Now = Phase.Idle;
            else BeginCountdown(false);
        }

        // A Teach step's start by a spoken phrase or by standing on the STAND mark
        void StartStep()
        {
            if (tablet != null) tablet.StartRecordingAsked();
            else BeginCountdown(false);
        }

        void BeginCountdown(bool forLearn)
        {
            if (forLearn ? !AtLearnStart : (editor == null || editor.Recording || !OnStepPage)) return;
            countingForLearn = forLearn;
            restarting = false;
            Now = Phase.Countdown;
            countdownEnds = Clock + CountdownSeconds;
            lastCount = 0;
            if (!forLearn) pendingVideo = editor.StartCameraVideo();
        }

        string pendingVideo;

        void StartNow()
        {
            Beep.End();
            if (MenuSettings.Current.spoken_go) Narrator.Announce(GoLine);
            goAt = Clock;
            mover.Clear();
            mover.Cm = MenuSettings.RealMoveCm;
            everMoved = false;
            if (countingForLearn)
            {
                if (restarting)
                {
                    restarting = false;
                    flow.BeginAgain();
                }
                else if (AtLearnStart) flow.Next();
                Now = LearnTry ? Phase.Recording : Phase.Idle;
                return;
            }
            editor.StartRecording();
            Now = editor.Recording ? Phase.Recording : Phase.Idle;
            if (editor.Recording) pendingVideo = null;
        }

        void StopNow(bool byStillness)
        {
            if (countingForLearn && LearnTry)
            {
                flow.Next();
                Narrator.Announce(DoneLine);
            }
            else if (editor != null && editor.Recording)
            {
                editor.StopRecording(byStillness ? KeepStill : StepTrim.Margin);
                Narrator.Announce(byStillness ? SavedLine : StoppedLine);
            }
            Now = Phase.Idle;
            countingForLearn = false;
            leftMark = false;
            startWatch.Clear();
            stoppedAt = Clock;
        }

        void OnFrame(BodySample s, double now)
        {
            Vector3 spine = s.Positions[KJ.SpineBase], mark = MarkInKinect();
            bool on = MarkWatch.OnMark(spine, mark, startWatch.Radius);
            if (!on) leftMark = true;
            if (Now == Phase.Idle && Auto && leftMark && (OnStepPage || LearnStart) && startWatch.Add(now, spine, mark))
            {
                if (OnStepPage) StartStep();
                else BeginCountdown(true);
            }
            if ((Now != Phase.Recording && Now != Phase.Ending) || !EndsByStillness || learner == null || previewing) return;
            for (int k = 0; k < KJ.Count; k++)
            {
                Vector3 p = learner.SteadyPosition(k);
                smooth[k] = smoothStarted ? smooth[k] + (p - smooth[k]) * SmoothShare : p;
            }
            smoothStarted = true;
            Vector4 floor = s.Floor;
            Vector3 up = new Vector3(floor.x, floor.y, floor.z);
            Vector3 upDir = up.sqrMagnitude > 1e-6f ? up.normalized : Vector3.up;
            if (mover.Add(now, smooth, upDir)) everMoved = true;
            bool hasBox = false, boxDown = true, upright = true, done = true;
            float reached = -1f;
            if (countingForLearn)
            {
                var objects = TrainingObjects.Instance;
                if (objects != null) boxDown = objects.AttemptSetDown(out hasBox);
                upright = Upright(smooth[KJ.SpineBase], smooth[KJ.SpineShoulder], upDir);
                reached = flow != null && flow.GuidePlayback != null ? flow.GuidePlayback.Progress : -1f;
                done = TaskResult.StepDone(reached);
            }
            if (Now == Phase.Recording && TryEnds(everMoved, mover.StillFor(now), upright, done, hasBox, boxDown))
            {
                Now = Phase.Ending;
                endEnds = Clock + EndSeconds;
                lastCount = 0;
                if (countingForLearn)
                    Debug.Log($"[XRE] The try's end count started: still and upright, {(reached < 0f ? "no guide to follow" : $"{reached * 100f:0}% of the step reached")}{(hasBox ? ", the box lifted and set down" : "")}.");
            }
            else if (Now == Phase.Ending && (mover.Moving || (hasBox && !boxDown)))
            {
                Now = Phase.Recording;
                if (countingForLearn) stillGoingUntil = Clock + StillGoingSeconds;
            }
        }

        // An end count called off
        public void KeepGoing()
        {
            if (Now != Phase.Ending) return;
            Now = Phase.Recording;
            everMoved = false;
            stillGoingUntil = Clock + StillGoingSeconds;
            Debug.Log("[XRE] Heard “keep going”: the end count is called off.");
        }

        // For the tests' pictures
        public void PreviewEndCount(bool forTry, bool on)
        {
            previewing = on;
            if (on)
            {
                countingForLearn = forTry;
                Now = Phase.Ending;
                endEnds = Clock + EndSeconds;
                lastCount = 0;
            }
            else if (Now == Phase.Ending) Now = Phase.Recording;
        }

        bool previewing;

        // Whether a try ends, from movement, stillness, posture and box state
        public static bool TryEnds(bool everMoved, double stillFor, bool upright, bool stepDone, bool hasBox, bool boxDown) =>
            everMoved && stillFor >= StillBeforeEnd && upright && stepDone && (!hasBox || boxDown);

        // The trunk within UprightDegrees of the floor's up
        public static bool Upright(Vector3 spineBase, Vector3 spineShoulder, Vector3 up) =>
            Vector3.Angle(spineShoulder - spineBase, up) <= UprightDegrees;

        static int CountAt(double ends) => Math.Max(1, (int)Math.Ceiling(ends - Clock));

        void Update()
        {
            bool page = OnStepPage;
            for (int i = 0; i < 2; i++)
                if (page && click[i].WasPressedThisFrame() && CentrePress(pad[i].ReadValue<Vector2>())) Toggle();
            if (Now == Phase.Countdown)
            {
                bool still = countingForLearn ? (restarting ? LearnTry : AtLearnStart) : page;
                if (!still)
                {
                    Now = Phase.Idle;
                    restarting = false;
                }
                else if (Clock >= countdownEnds) StartNow();
                else Tick(countdownEnds);
            }
            else if (Now == Phase.Ending)
            {
                if (previewing) { if (Clock >= endEnds) endEnds = Clock + EndSeconds; }
                else if (Clock >= endEnds) StopNow(true);
                else Tick(endEnds);
            }
            if (pendingVideo != null && Now != Phase.Countdown && (editor == null || !editor.Recording))
            {
                CameraVideo.Discard(CameraVideo.UsedId(pendingVideo));
                pendingVideo = null;
            }
            if ((Now == Phase.Recording || Now == Phase.Ending) && (countingForLearn ? !LearnTry : editor != null && !editor.Recording))
            {
                Now = Phase.Idle;
                countingForLearn = false;
            }
            bool teachOn = editor != null && editor.Recording && page, tryOn = LearnTry;
            if (Now == Phase.Idle && (teachOn || tryOn))
            {
                Now = Phase.Recording;
                countingForLearn = tryOn && !teachOn;
                mover.Clear();
                mover.Cm = MenuSettings.RealMoveCm;
                everMoved = false;
            }
        }

        void Tick(double ends)
        {
            int n = CountAt(ends);
            if (n == lastCount) return;
            lastCount = n;
            Beep.Count();
        }

        // A press of the trackpad's middle, not of its edges
        public static bool CentrePress(Vector2 axis) => axis.magnitude < 0.5f;

        public string CountWord
        {
            get
            {
                if (Now == Phase.Countdown) return CountAt(countdownEnds).ToString();
                if (Now == Phase.Ending) return CountAt(endEnds).ToString();
                if (Now == Phase.Recording && Clock - goAt < GoShowSeconds) return "Go";
                return "";
            }
        }

        public bool Ending => Now == Phase.Ending;
        // A try's end count runs
        public bool EndingTry => Now == Phase.Ending && countingForLearn;
        public bool StillGoing => Now == Phase.Recording && countingForLearn && Clock < stillGoingUntil;
        double stillGoingUntil = double.NegativeInfinity;
        // How much of the count's current second is left
        public float EndSecondLeft => Now == Phase.Ending ? Mathf.Clamp01((float)((endEnds - Clock) - Math.Floor(endEnds - Clock - 1e-6))) : 0f;

        public string Hint
        {
            get
            {
                string what = countingForLearn ? "the try" : "recording";
                if (Now == Phase.Countdown) return countingForLearn ? $"Starting in {CountAt(countdownEnds)}..." : $"Recording in {CountAt(countdownEnds)}...";
                if (Now == Phase.Ending) return countingForLearn ? KeepGoingLine : $"Holding still: ending in {CountAt(endEnds)}. Move to keep {what} going.";
                string voiceStart = VoiceReady ? $", say “{StartPhrase}”" : "", voiceStop = VoiceReady ? $", say “{StopPhrase}”" : "";
                if (Now == Phase.Recording)
                    return EndsByStillness ? $"Recording. To end, hold still for a moment{voiceStop} or press the middle of the trackpad."
                        : $"Recording. To stop, press the middle of the trackpad{voiceStop}.";
                if (!Auto || Clock - stoppedAt < ResultSeconds) return "";
                return $"Hands-free: stand still on the STAND mark to start{voiceStart} or press the middle of the trackpad.";
            }
        }
    }
}
