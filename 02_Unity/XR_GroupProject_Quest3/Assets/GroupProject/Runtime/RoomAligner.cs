using System.Collections;
using System.Collections.Generic;
using System.Threading;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // Puts the room around the performer and ties the headset's space to the Kinect
    public sealed class RoomAligner : MonoBehaviour
    {
        public const float CalibrationSeconds = 10f;
        const float KinectLatency = 0.07f;
        public const float HeadsetToHeadCentre = 0.09f;
        const double PlacementPollSeconds = 3.0;

        [SerializeField] SkeletonView learner;
        [SerializeField] Transform standMark;
        [SerializeField] Transform kinectSpot;
        [SerializeField] ViveControllerModel leftController;
        [SerializeField] ViveControllerModel rightController;
        [SerializeField] TrainingFlowManager flow;

        readonly CalibrationPairs pairs = new CalibrationPairs();
        readonly List<(double t, Vector3 head, Vector3 left, Vector3 right, bool l, bool r)> history = new List<(double, Vector3, Vector3, Vector3, bool, bool)>();
        readonly List<float> agreement = new List<float>();
        XROrigin origin;
        KinectCalibration calibration, gestureCalibration;
        bool calibrationCurrent;
        HeadsetPlacement placement;
        volatile HeadsetPlacement polled;
        volatile bool pollNow, adoptNext;
        volatile bool polling;
        string[] placementPaths = new TrackingSettings().headset_placement;
        BodyOverlay overlay;
        bool recentrePending;
        InputAction menuButton;
        float menuHeldSince = -1f;
        bool menuHeldLong;

        public const float MenuHoldSeconds = 1.2f;

        public bool Calibrating { get; private set; }
        public bool Calibrated => calibration != null;
        public bool FromHeadset => placement != null && calibration != null;
        public string Status { get; private set; } = "";
        public string Agreement { get; private set; } = "";
        public KinectCalibration Calibration => calibration;
        // The calibration made from the current placement
        public KinectCalibration CurrentCalibration => calibrationCurrent ? calibration : null;
        // The room's link to the Kinect for the tablet's lines
        public RoomLink Link => CurrentCalibration != null ? RoomLink.Current : StaleWhy.Length > 0 ? RoomLink.Stale : RoomLink.None;
        public string StaleWhy
        {
            get
            {
                if (placement == null || CurrentCalibration != null) return "";
                if (!string.IsNullOrEmpty(placement.Stale)) return placement.Stale;
                string why = placement.SetAside ? placement.Why ?? "" : "";
                return why.IndexOf("Kinect", System.StringComparison.OrdinalIgnoreCase) >= 0 || why.IndexOf("room", System.StringComparison.OrdinalIgnoreCase) >= 0 ? why : "";
            }
        }
        // Raised after every recentre
        public static event System.Action Recentred;
        public bool PlacedByBoard => calibrationCurrent && placement != null && placement.PlacedBy == "board";

        public float KinectToTrainingYaw
        {
            get
            {
                var cal = CurrentCalibration;
                if (cal == null || !PlacedByBoard || origin == null) return float.NaN;
                Transform space = origin.CameraFloorOffsetObject != null ? origin.CameraFloorOffsetObject.transform : origin.transform;
                Vector3 facingKinect = Vector3.ProjectOnPlane(-space.TransformDirection(cal.SensorForward), Vector3.up);
                return facingKinect.sqrMagnitude < 1e-6f ? float.NaN : Vector3.SignedAngle(facingKinect, TrainingForward, Vector3.up);
            }
        }
        public BodyOverlay Overlay => overlay;
        public TrackingSpaceCheck SpaceCheck { get; private set; }

        void Awake()
        {
            menuButton = new InputAction(binding: "<XRController>/{MenuButton}");
            menuButton.Enable();
        }

        void OnDestroy()
        {
            polling = false;
            menuButton?.Dispose();
            if (learner != null) learner.FrameArrived -= MeasureAgreement;
        }

        public bool StandInKinect(out Vector3 kinect)
        {
            kinect = StandSpot.InKinect;
            var cal = CurrentCalibration;
            if (cal == null || standMark == null || origin == null) return false;
            Transform space = origin.CameraFloorOffsetObject != null ? origin.CameraFloorOffsetObject.transform : origin.transform;
            ObjectFrames.FromTracking(cal, new Pose(space.InverseTransformPoint(standMark.position), Quaternion.identity), out kinect, out _);
            return true;
        }

        void PlaceStandMark()
        {
            if (standMark == null || kinectSpot == null) return;
            Vector3 at = StandSpot.MarkPosition(kinectSpot.position, kinectSpot.forward, StandSpot.Distance, StandSpot.Side);
            at.y = standMark.position.y;
            Vector3 shift = at - standMark.position;
            standMark.position = at;
            if (standMark.parent == null) return;
            foreach (string part in new[] { "Stand Mark", "Stand Label", "Stand Teleport Anchor" })
            {
                Transform t = standMark.parent.Find(part);
                if (t != null) t.position += shift;
            }
        }

        void Start()
        {
            PlaceStandMark();
            origin = FindFirstObjectByType<XROrigin>();
            TrackingSettings.FindRoot();
            placementPaths = TrackingSettings.Load(TrackingSettings.DefaultPath).headset_placement;
            gestureCalibration = KinectCalibration.Load(KinectCalibration.DefaultPath);
            calibration = gestureCalibration;
            SteamVrReader.Ensure(gameObject);
            if (IteScene.Current != IteScene.Kind.AR) CeilingMounts.Ensure(transform);
            RoomSetupSpace.Enforce();
            if (DesktopView.XrRunning)
                Debug.Log(RoomSetupSpace.RecenteringOff ? "[XRE] Tracking space: the headset's room-scale space (OpenXR stage space, recentering off)."
                    : "[XRE] Tracking space: recentering could not be turned off (" + RoomSetupSpace.Problem + "); the real layer may be turned.");
            if (origin != null)
            {
                Transform space = origin.CameraFloorOffsetObject != null ? origin.CameraFloorOffsetObject.transform : origin.transform;
                overlay = BodyOverlay.Create(learner, space, () => CurrentCalibration, origin.Camera != null ? origin.Camera.transform : null);
                if (IteScene.Current == IteScene.Kind.VR)
                {
                    HandsOnlyMode.Ensure();
                    HandHeldObjects.Ensure();
                    VoiceCommands.Ensure();
                    if (origin.Camera != null) LookSelect.Ensure(origin.Camera.transform);
                }
                SpaceCheck = gameObject.GetComponent<TrackingSpaceCheck>() ?? gameObject.AddComponent<TrackingSpaceCheck>();
                SpaceCheck.Init(origin.Camera != null ? origin.Camera.transform : null);
                if (origin.Camera != null) RecentreFade.Ensure(gameObject, origin.Camera.transform);
            }
            if (learner != null) learner.FrameArrived += MeasureAgreement;
            if (IteScene.Current != IteScene.Kind.AR) MakeWorkCellSeeThrough();
            SetStatus("Waiting for the Kinect's placement in the room (calibrate on the main menu: the board places it).");
            recentrePending = true;
            polling = true;
            new Thread(PollPlacement) { IsBackground = true, Name = "Headset placement" }.Start();
        }

        // Reads the placement files on a thread of its own
        void PollPlacement()
        {
            double last = double.NegativeInfinity;
            while (polling)
            {
                double now = System.DateTime.UtcNow.Ticks / 1e7;
                if (pollNow || now - last >= PlacementPollSeconds)
                {
                    pollNow = false;
                    last = now;
                    polled = HeadsetPlacement.Newest(placementPaths);
                }
                Thread.Sleep(100);
            }
        }

        void Update()
        {
            TakePlacement();
            if (recentrePending && HeadTracked()) RecentreOnUser();
            RecordPoses();
            switch (MenuPress(menuButton.WasPressedThisFrame(), menuButton.IsPressed(), menuButton.WasReleasedThisFrame(), Time.unscaledTime, HeadTracked()))
            {
                case MenuAction.Back:
                    if (flow != null) flow.BackToMenu();
                    break;
                case MenuAction.Recentre:
                    RecentreOnUser();
                    break;
            }
            var k = Keyboard.current;
            if (k == null || TrainingFlowManager.Typing()) return;
            if (k.aKey.wasPressedThisFrame) RecentreOnUser();
            if (k.kKey.wasPressedThisFrame) StartCalibration();
        }

        public enum MenuAction { None, Back, Recentre }

        // The menu button
        public MenuAction MenuPress(bool pressed, bool held, bool released, float now, bool headWorn)
        {
            if (pressed)
            {
                menuHeldSince = now;
                menuHeldLong = false;
            }
            if (menuHeldSince >= 0f && held && !menuHeldLong && headWorn && now - menuHeldSince >= MenuHoldSeconds)
            {
                menuHeldLong = true;
                return MenuAction.Recentre;
            }
            if (released && menuHeldSince >= 0f)
            {
                bool wasLong = menuHeldLong || now - menuHeldSince >= MenuHoldSeconds;
                menuHeldSince = -1f;
                if (!wasLong) return MenuAction.Back;
            }
            return MenuAction.None;
        }

        static bool HeadTracked()
        {
            Camera cam = Camera.main;
            return DesktopView.HeadsetRunning && cam != null && cam.transform.localPosition.y > 0.8f;
        }

        void SetStatus(string text)
        {
            Status = text;
            Debug.Log("[XRE] " + text);
        }

        public void AdoptHeadsetPlacement()
        {
            adoptNext = true;
            pollNow = true;
        }

        void TakePlacement()
        {
            var p = polled;
            if (p != null && p.SetAside)
            {
                if (placement == null || !placement.SetAside || p.FileTime != placement.FileTime)
                {
                    placement = p;
                    calibration = null;
                    calibrationCurrent = false;
                    agreement.Clear();
                    Agreement = "";
                    adoptNext = false;
                    SetStatus(PlacingAgainLine(p.Why));
                }
                return;
            }
            if (p == null)
            {
                if (adoptNext && polled == null && !pollNow)
                {
                    adoptNext = false;
                    SetStatus("The Kinect is not placed in SteamVR's room yet: calibrate on the main menu.");
                }
                return;
            }
            bool force = adoptNext && !pollNow;
            if (!force && placement != null && !placement.SetAside && p.FileTime == placement.FileTime) return;
            var next = p.ToCalibration();
            if (!HeadsetPlacement.Holds(p))
            {
                bool news = placement == null || placement.Stale != p.Stale || calibrationCurrent;
                placement = p;
                calibration = next;
                calibrationCurrent = false;
                adoptNext = false;
                if (news) SetStatus(StaleLine(p.Stale));
                return;
            }
            bool moved = calibration == null || placement == null || placement.SetAside || !calibrationCurrent || force || Differs(calibration, next);
            placement = p;
            if (!moved) return;
            adoptNext = false;
            calibration = next;
            calibrationCurrent = true;
            agreement.Clear();
            Agreement = "";
            string by = p.PlacedBy == "board" ? "from the board" : "from the headset";
            SetStatus($"Kinect placed in the room {by} (within {p.RmsMetres * 100f:0.0} cm, {next.date}).");
        }

        // What the room's status says while the placement is out of date, with the service's reason
        public static string StaleLine(string why) =>
            "The Kinect's placement is out of date" + (string.IsNullOrEmpty(why) ? "" : " (" + UiCopy.Clean(why) + ")")
            + ": calibrate again on the main menu.";

        public static string PlacingAgainLine(string why)
        {
            string reason = string.IsNullOrEmpty(why) ? "" : why.IndexOf("Kinect", System.StringComparison.OrdinalIgnoreCase) >= 0 && why.IndexOf("room", System.StringComparison.OrdinalIgnoreCase) >= 0
                ? "The Kinect or the room moved. "
                : why.IndexOf("Kinect", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "The Kinect moved. "
                : why.IndexOf("room", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "The room moved. " : "";
            return reason + "The Kinect needs placing again: calibrate again on the main menu.";
        }

        static bool Differs(KinectCalibration a, KinectCalibration b) =>
            (a.translation - b.translation).magnitude > 0.02f || Quaternion.Angle(a.rotation, b.rotation) > 1f;

        // Distance between the headset and the live body's head, a check that the two spaces agree
        void MeasureAgreement(BodySample s, double now)
        {
            if (calibration == null || !HeadTracked() || learner.Source != SkeletonView.SourceKind.Kinect || s.States[KJ.Head] < 1) return;
            Transform c = Camera.main.transform;
            Vector3 head = c.localPosition - c.localRotation * Vector3.forward * HeadsetToHeadCentre;
            agreement.Add((calibration.ToTracking(s.Positions[KJ.Head]) - head).magnitude);
            if (agreement.Count > 90) agreement.RemoveAt(0);
            if (agreement.Count < 15) return;
            var sorted = new List<float>(agreement);
            sorted.Sort();
            Agreement = $"Headset and body agree within {sorted[sorted.Count / 2] * 100f:0} cm.";
        }

        // The figures, the posture display and the backdrop behind the figures
        void MakeWorkCellSeeThrough()
        {
            var backdrop = GameObject.Find("Backdrop");
            if (backdrop != null) SeeThroughNear.Attach(backdrop);
            if (flow != null)
                foreach (var v in new[] { flow.Demonstrator, flow.Learner, flow.Ghost })
                    if (v != null) SeeThroughNear.Attach(v.gameObject);
            foreach (var p in FindObjectsByType<FigurePlatform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                SeeThroughNear.Attach(p.gameObject);
            var display = GameObject.Find("Posture Display");
            if (display != null) SeeThroughNear.Attach(display);
        }

        public void StandOnMark() => RecentreOnUser();

        public Vector3 TrainingForward
        {
            get
            {
                if (standMark == null) return Vector3.forward;
                var demo = flow != null ? flow.Demonstrator : null;
                return TrainingAhead(standMark.position, standMark.forward, demo != null ? demo.transform.position : (Vector3?)null,
                    learner != null ? learner.transform.position : (Vector3?)null);
            }
        }

        // From the STAND mark toward the middle of the two figures, along the floor
        public static Vector3 TrainingAhead(Vector3 stand, Vector3 standFacing, Vector3? demonstrator, Vector3? mirror)
        {
            Vector3 ahead = demonstrator.HasValue && mirror.HasValue ? (demonstrator.Value + mirror.Value) / 2f - stand : standFacing;
            ahead.y = 0f;
            if (ahead.sqrMagnitude < 1e-4f)
            {
                ahead = standFacing;
                ahead.y = 0f;
            }
            return ahead.sqrMagnitude > 1e-8f ? ahead.normalized : Vector3.forward;
        }

        // Where the XR Origin goes on Recentre
        public static Pose RecentredOrigin(Pose origin, Vector3 head, Vector3 headForward, Vector3 stand, Vector3 ahead)
        {
            Vector3 f = Vector3.ProjectOnPlane(headForward, Vector3.up), a = Vector3.ProjectOnPlane(ahead, Vector3.up);
            float yaw = f.sqrMagnitude > 1e-8f && a.sqrMagnitude > 1e-8f ? Vector3.SignedAngle(f, a, Vector3.up) : 0f;
            Quaternion turn = Quaternion.AngleAxis(yaw, Vector3.up);
            Vector3 position = head + turn * (origin.position - head) + new Vector3(stand.x - head.x, 0f, stand.z - head.z);
            return new Pose(position, turn * origin.rotation);
        }

        public void RecentreOnUser()
        {
            recentrePending = false;
            var fade = RecentreFade.Active;
            if (DesktopView.HeadsetRunning && fade != null)
            {
                if (!fade.Busy) fade.Play(TurnToUser);
                return;
            }
            TurnToUser();
        }

        void TurnToUser()
        {
            SteamVrReader.Active?.ReadBoundsNow();
            Camera cam = origin != null && origin.Camera != null ? origin.Camera : Camera.main;
            if (origin == null || cam == null || standMark == null) return;
            Transform o = origin.transform;
            var to = RecentredOrigin(new Pose(o.position, o.rotation), cam.transform.position, cam.transform.forward, standMark.position, TrainingForward);
            o.SetPositionAndRotation(to.position, to.rotation);
            SetStatus("Room centred on you, the training ahead.");
            Recentred?.Invoke();
        }

        public void StartCalibration()
        {
            if (!Calibrating) StartCoroutine(Calibrate());
        }

        IEnumerator Calibrate()
        {
            if (!DesktopView.HeadsetRunning || learner == null || origin == null)
            {
                SetStatus("Calibration needs the headset, both controllers and the live Kinect.");
                yield break;
            }
            Calibrating = true;
            pairs.Clear();
            learner.FrameArrived += OnKinectFrame;
            float start = Time.unscaledTime;
            while (Time.unscaledTime - start < CalibrationSeconds)
            {
                float left = CalibrationSeconds - (Time.unscaledTime - start);
                SetStatusQuiet($"Calibrating: face the Kinect and slowly move both hands up, down and out to the sides. {left:0} s left, {pairs.Count} points.");
                yield return null;
            }
            learner.FrameArrived -= OnKinectFrame;
            Calibrating = false;

            if (pairs.Count < 60)
            {
                SetStatus($"Calibration by movement found only {pairs.Count} points; the room lines up from the headset and wands instead.");
                yield break;
            }
            if (!pairs.Solve(out Quaternion r, out Vector3 t, out float rms, out bool swapped) || rms > 0.12f)
            {
                SetStatus("Calibration by movement did not fit; the room lines up from the headset and wands instead.");
                yield break;
            }
            gestureCalibration = new KinectCalibration { rotation = r, translation = t, rmsMetres = rms, samples = pairs.Count, date = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") };
            gestureCalibration.Save(KinectCalibration.DefaultPath);
            if (placement == null)
            {
                calibration = gestureCalibration;
                calibrationCurrent = true;
            }
            SetStatus($"Kinect calibrated by movement: fit error {rms * 100f:0.0} cm from {pairs.Count} points" +
                (swapped ? " (the controllers are held the other way round)" : "") + ".");
        }

        void SetStatusQuiet(string text) => Status = text;

        void RecordPoses()
        {
            if (!Calibrating) return;
            Camera cam = Camera.main;
            if (cam == null || leftController == null || rightController == null) return;
            Transform c = cam.transform;
            Vector3 head = c.localPosition - c.localRotation * Vector3.forward * HeadsetToHeadCentre;
            history.Add((Time.unscaledTimeAsDouble, head, leftController.transform.localPosition, rightController.transform.localPosition,
                leftController.IsTracked, rightController.IsTracked));
            while (history.Count > 0 && Time.unscaledTimeAsDouble - history[0].t > 1.0) history.RemoveAt(0);
        }

        void OnKinectFrame(BodySample s, double now)
        {
            if (history.Count == 0) return;
            double when = now - (s.Age > 0f ? s.Age : KinectLatency);
            var best = history[0];
            foreach (var h in history)
                if (System.Math.Abs(h.t - when) < System.Math.Abs(best.t - when)) best = h;
            if (s.States[KJ.Head] == 2) pairs.Head(s.Positions[KJ.Head], best.head);
            foreach (bool leftHand in new[] { true, false })
            {
                int hand = leftHand ? KJ.HandLeft : KJ.HandRight;
                if (s.States[hand] != 2) continue;
                if (best.l) pairs.Hand(s.Positions[hand], leftHand, best.left, true);
                if (best.r) pairs.Hand(s.Positions[hand], leftHand, best.right, false);
            }
        }
    }
}
