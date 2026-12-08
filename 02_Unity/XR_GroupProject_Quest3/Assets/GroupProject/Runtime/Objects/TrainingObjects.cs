using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace XRE.GroupProject
{
    // The physical objects of the training, in every scene
    public sealed class TrainingObjects : MonoBehaviour
    {
        public const float HandReach = 0.12f;
        // The scene's own box as a step object
        public const string SceneBoxId = "scene_box";
        public const float HandledSeconds = 0.3f, HandledMove = 0.15f;

        readonly List<HandledObject> candidates = new List<HandledObject>();

        [SerializeField] TrainingFlowManager flow;
        [SerializeField] RoomAligner aligner;
        [SerializeField] Transform trackingSpace;
        [SerializeField] Transform sensor;
        [SerializeField] Transform boxMark;

        public static TrainingObjects Instance { get; private set; }

        readonly Dictionary<int, StepObjects> teach = new Dictionary<int, StepObjects>();
        Tutorial editing;
        TutorialEditor subscribed;
        StepObjects recording;
        int recordingStep = -1;

        Tutorial loaded;
        Dictionary<int, StepObjects> task = new Dictionary<int, StepObjects>();
        readonly Dictionary<string, Dictionary<int, StepObjects>> saved = new Dictionary<string, Dictionary<int, StepObjects>>();

        Transform roomRoot;
        readonly Dictionary<string, ObjectView> roomViews = new Dictionary<string, ObjectView>();
        FigureObjects demoObjects, ghostObjects, learnerObjects;
        readonly Dictionary<SkeletonView, FigureObjects> otherFigures = new Dictionary<SkeletonView, FigureObjects>();
        GameObject defaultBox;
        string shownKey = "";

        public TrainingFlowManager Flow => flow;
        public Transform TrackingSpace => trackingSpace;
        public Transform Sensor => sensor;
        // The markers the cameras read, drawn where they are
        public SeenMarkersView SeenMarkers { get; private set; }

        public bool ToWorld(Vector3 kinect, Quaternion turn, out Vector3 position, out Quaternion rotation)
        {
            var cal = Calibration;
            if (cal != null && trackingSpace != null)
            {
                var p = ObjectFrames.ToTracking(cal, kinect, turn);
                position = trackingSpace.TransformPoint(p.position);
                rotation = trackingSpace.rotation * p.rotation;
                return true;
            }
            position = Vector3.zero;
            rotation = Quaternion.identity;
            return false;
        }

        // The Kinect's placement in tracking space, by the Kinect twin's own rule
        public KinectCalibration Placement(out bool current) => PlacementFrom(aligner != null ? aligner.CurrentCalibration : null, out current);

        public static KinectCalibration PlacementFrom(KinectCalibration currentCalibration, out bool current)
        {
            var look = KinectTwin.Decide(currentCalibration, out Pose pose);
            current = look == KinectTwin.Look.Placed;
            if (look == KinectTwin.Look.Hidden) return null;
            return current ? currentCalibration : new KinectCalibration { rotation = pose.rotation, translation = pose.position };
        }

        public KinectCalibration Calibration => Placement(out _);
        public event Action Changed;

        void Awake()
        {
            Instance = this;
            if (flow == null) flow = FindFirstObjectByType<TrainingFlowManager>();
            if (aligner == null) aligner = FindFirstObjectByType<RoomAligner>();
            if (trackingSpace == null)
            {
                var origin = FindFirstObjectByType<XROrigin>();
                if (origin != null) trackingSpace = origin.CameraFloorOffsetObject != null ? origin.CameraFloorOffsetObject.transform : origin.transform;
            }
            if (sensor == null) sensor = FindByPath("Kinect Marker", "Sensor");
            if (boxMark == null) boxMark = FindByPath("Box Mark");
            roomRoot = new GameObject("Training Objects").transform;
            roomRoot.SetParent(transform, false);
            SeenMarkers = SeenMarkersView.Create(roomRoot, this);
            TaskLoad.ForStep = LoadOf;
            RecordingPlayback.Started += OnPlaybackStarted;
        }

        void Start()
        {
            var box = FindObjectsByType<GrabbableBox>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(b => b.GetComponent<ObjectView>() == null);
            defaultBox = box != null ? box.gameObject : null;
            if (flow != null)
            {
                if (flow.Learner != null) flow.Learner.FrameArrived += OnLearnerFrame;
                demoObjects = new FigureObjects(this, flow.Demonstrator, false);
                ghostObjects = new FigureObjects(this, flow.Ghost, true);
                learnerObjects = new FigureObjects(this, flow.Learner, false);
            }
        }

        void OnDestroy()
        {
            RecordingPlayback.Started -= OnPlaybackStarted;
            TaskLoad.ForStep = null;
            Subscribe(null);
            if (flow != null && flow.Learner != null) flow.Learner.FrameArrived -= OnLearnerFrame;
            demoObjects?.Dispose();
            ghostObjects?.Dispose();
            learnerObjects?.Dispose();
            foreach (var f in otherFigures.Values) f.Dispose();
            if (Instance == this) Instance = null;
        }

        static Transform FindByPath(params string[] names)
        {
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.name != names[names.Length - 1]) continue;
                Transform p = t;
                bool ok = true;
                for (int i = names.Length - 2; i >= 0 && ok; i--)
                {
                    p = p.parent;
                    ok = p != null && p.name == names[i];
                }
                if (ok) return t;
            }
            return null;
        }

        TutorialEditor Editor => flow != null ? flow.Editor : null;
        public bool Teaching => flow != null && flow.Mode == TrainingMode.Teach && Editor != null && Editor.Current != null;
        public int SelectedStep => Teaching ? Editor.Selected : -1;
        public bool CanEdit => Teaching && !Editor.Recording;

        public IReadOnlyList<ObjectSpec> Current => CurrentStep()?.Objects ?? (IReadOnlyList<ObjectSpec>)Array.Empty<ObjectSpec>();

        StepObjects CurrentStep()
        {
            if (Teaching) return teach.TryGetValue(Editor.Selected, out var s) ? s : null;
            if (flow != null && flow.Mode == TrainingMode.Learn && flow.State != TrainingState.Menu)
                return task.TryGetValue(flow.Step, out var s) ? s : null;
            return null;
        }

        public bool StepHasMovement(int step) => teach.TryGetValue(step, out var s) && s.Frames.Count > 0;

        // The real object to offer for the step about to be recorded
        public ObjectSpec OfferForStep()
        {
            if (!CanEdit || (teach.TryGetValue(Editor.Selected, out var s) && s.Objects.Count > 0)) return null;
            if (Time.unscaledTime >= nextOfferRead)
            {
                nextOfferRead = Time.unscaledTime + 2f;
                offer = RealObjectRegistry.Registered().OrderByDescending(o => string.IsNullOrEmpty(o.registered) ? o.created : o.registered).FirstOrDefault();
            }
            return offer;
        }

        public string OfferLine()
        {
            var o = OfferForStep();
            return o == null ? "" : OfferWords(o.name);
        }

        public static string OfferWords(string name) => $"{name} is set up but not in this step. Add it under Objects.";

        public const float AddedSeconds = 5f;
        public static string AddedWords(string name) => $"{name} added to this step.";
        string addedLine = "";
        float addedAt = -100f;

        public string JustAdded => Time.unscaledTime - addedAt < AddedSeconds ? addedLine : "";

        public bool AddAtStart(ObjectSpec box)
        {
            if (box == null || !Add(box)) return false;
            addedLine = AddedWords(box.name);
            addedAt = Time.unscaledTime;
            Narrator.Announce(addedLine);
            MainMenu.SayOnBar(addedLine);
            Debug.Log($"[XRE] {box.name} added to the step at the recording's start: the teacher said yes.");
            return true;
        }

        // Puts the offered object in the selected step
        public bool AddOffered()
        {
            var o = OfferForStep();
            return o != null && Add(o);
        }

        public bool StepHasObjects(Tutorial t, int step)
        {
            var steps = StepsOf(t);
            return steps != null && steps.TryGetValue(step, out var s) && s.Objects.Count > 0;
        }

        public bool TaskHasObjects(Tutorial t)
        {
            var steps = StepsOf(t);
            return steps != null && steps.Values.Any(s => s.Objects.Count > 0);
        }

        // A line for the demonstration and the preview
        public string PlaybackNote(Tutorial t, int step)
        {
            if (t == null || t.BuiltIn) return "";
            if (StepHasObjects(t, step)) return "";
            return TaskHasObjects(t) ? "This step was recorded without an object." : "This task was recorded without an object.";
        }

        ObjectSpec offer;
        float nextOfferRead;

        // Puts an object in front of the person for the selected step
        public bool Add(ObjectSpec spec)
        {
            if (!CanEdit || spec == null) return false;
            if (!teach.TryGetValue(Editor.Selected, out var s)) teach[Editor.Selected] = s = new StepObjects();
            if (s.Objects.Any(o => o.id == spec.id)) return false;
            s.Objects.Add(spec.Copy());
            Changed?.Invoke();
            return true;
        }

        public bool Remove(string id)
        {
            if (!CanEdit || !teach.TryGetValue(Editor.Selected, out var s)) return false;
            if (s.Objects.RemoveAll(o => o.id == id) == 0) return false;
            s.Frames.RemoveAll(f => f.id == id);
            s.Changed();
            Changed?.Invoke();
            return true;
        }

        // A virtual object's weight in the selected step, for the posture score's load term
        public bool SetWeight(string id, float kg)
        {
            if (!CanEdit || !teach.TryGetValue(Editor.Selected, out var s)) return false;
            var o = s.Objects.FirstOrDefault(x => x.id == id);
            if (o == null || o.matched) return false;
            o.weight_kg = kg;
            Changed?.Invoke();
            return true;
        }

        // A changed object
        public void Replace(ObjectSpec spec)
        {
            if (spec == null) return;
            foreach (var s in teach.Values)
            {
                int i = s.Objects.FindIndex(o => o.id == spec.id);
                if (i >= 0) s.Objects[i] = spec.Copy();
            }
            if (roomViews.TryGetValue(spec.id, out var v) && v != null) v.Build(spec);
            Changed?.Invoke();
        }

        public ObjectView RoomView(string id) =>
            realViews.TryGetValue(id, out var r) && r != null ? r : roomViews.TryGetValue(id, out var v) ? v : null;

        void Update()
        {
            FollowEditor();
            FollowTask();
            FollowRealObjects();
            FollowStandIn();
            FollowBoxMark();
            var step = CurrentStep();
            var list = step?.Objects ?? new List<ObjectSpec>();
            string key = string.Join("|", list.Select(o => o.id + ":" + o.Size + ":" + o.markers.Count + ":" + o.grab.Count));
            if (key != shownKey)
            {
                shownKey = key;
                RebuildRoom(list);
            }
            if (list.Any(o => o.matched))
            {
                AskService();
            }
            bool keepDefault = (list.Count == 0 || list.Any(o => o.id == SceneBoxId)) && StandIn == null;
            if (defaultBox != null && defaultBox.activeSelf != keepDefault)
            {
                defaultBox.SetActive(keepDefault);
                if (keepDefault && defaultBox.TryGetComponent<GrabbableBox>(out var home)) home.ReturnHome();
            }
            if (recording != null && candidates.Any(c => c.Spec.matched))
            {
                AskService();
            }
            PlaceRoomViews(list);
            FollowLearnerHold(list);
            demoObjects?.Tick();
            ghostObjects?.Tick();
            learnerObjects?.Tick();
            foreach (var f in otherFigures.Values) f.Tick();
        }

        void RebuildRoom(List<ObjectSpec> list)
        {
            foreach (var id in roomViews.Keys.ToList())
                if (!list.Any(o => o.id == id))
                {
                    if (roomViews[id] != null) Destroy(roomViews[id].gameObject);
                    roomViews.Remove(id);
                }
            int i = 0;
            foreach (var spec in list)
            {
                if (spec.id == SceneBoxId) continue;           // the scene's own box stands for it
                if (spec.matched && realViews.ContainsKey(spec.id))
                {
                    if (roomViews.TryGetValue(spec.id, out var old) && old != null) Destroy(old.gameObject);
                    roomViews.Remove(spec.id);
                    i++;
                    continue;
                }
                if (roomViews.TryGetValue(spec.id, out var v) && v != null)
                {
                    v.Build(spec);
                    i++;
                    continue;
                }
                v = ObjectView.Create(roomRoot, spec);
                if (!spec.matched)
                {
                    Vector3 at = boxMark != null ? boxMark.position : new Vector3(0f, 0f, 0.45f);
                    Vector3 right = boxMark != null ? boxMark.right : Vector3.right;
                    Quaternion facing = boxMark != null ? Quaternion.LookRotation(Vec.Reject(boxMark.forward, Vector3.up).normalized, Vector3.up) : Quaternion.identity;
                    v.transform.SetPositionAndRotation(at + right * (0.6f * i), facing);
                    MakeCarriable(v);
                }
                roomViews[spec.id] = v;
                i++;
            }
        }

        static void MakeCarriable(ObjectView v)
        {
            var body = v.gameObject.AddComponent<Rigidbody>();
            body.mass = 3f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            var grab = v.gameObject.AddComponent<XRGrabInteractable>();
            grab.selectMode = InteractableSelectMode.Multiple;
            grab.useDynamicAttach = true;
            grab.movementType = XRBaseInteractable.MovementType.Kinematic;
            grab.throwOnDetach = false;
            v.gameObject.AddComponent<GrabbableBox>();
        }

        void PlaceRoomViews(List<ObjectSpec> list)
        {
            foreach (var spec in list)
            {
                if (!spec.matched || realViews.ContainsKey(spec.id) || !roomViews.TryGetValue(spec.id, out var v) || v == null) continue;
                var s = ObjectService.Find(spec.id);
                bool show = s != null && s.state != "unseen" && Calibration != null;
                if (v.gameObject.activeSelf != show) v.gameObject.SetActive(show);
                if (!show) continue;
                v.SetLook(s.Live ? ObjectView.Look.Solid : s.state == "held" ? ObjectView.Look.Held : ObjectView.Look.Lost);
                PlaceLive(v, s);
            }
        }

        // Puts a view where the marker service sees the object
        public bool PlaceLive(ObjectView v, TrackedObjectState s)
        {
            if (v == null || s == null) return false;
            var cal = Calibration;
            if (cal == null || trackingSpace == null) return false;
            if (v.transform.parent != trackingSpace) v.transform.SetParent(trackingSpace, false);
            var p = ObjectFrames.ToTracking(cal, s.Position, s.Rotation);
            v.SetLocal(p.position, p.rotation, Vector3.one);
            return true;
        }

        static void AskService()
        {
            ObjectService.Want();
            if (!ObjectService.Answering && TrackingHub.AllowProcesses) ObjectService.EnsureRunning();
        }

        public static bool ServiceFresh => (DateTime.UtcNow - ObjectService.LatestAt).TotalSeconds < 2.0;

        // Seconds a lost real object stays shown

        public const float LostShownSeconds = 120f;
        public const float RealJumpMetres = 0.15f, RealGlideSeconds = 0.12f;
        public const float FollowAheadSeconds = 0.15f;

        // Where a real object was last seen and where it is shown, in tracking space
        sealed class RealShown
        {
            public bool Seen, Placed;
            public Vector3 LastP, ShownP;
            public Vector3 V;
            public DateTime VAt;
            public Quaternion LastQ = Quaternion.identity, ShownQ = Quaternion.identity;
            // In the wearer's two hands
            public HandHoldRule Hold;
            public List<HandHoldRule.Point> Grabs;
            public Pose InHands;
            public DateTime CorrectedAt;
            public bool WaitMarkers;
        }

        public const float HandsCorrectShare = 0.1f, HandsCorrectMaxM = 0.25f;

        // A real object's grab points for the hands
        public static List<HandHoldRule.Point> RealGrabs(ObjectSpec spec)
        {
            var grabs = HandHeldObjects.GrabsOf(spec);
            if (grabs.Count >= 2 || spec == null) return grabs;
            var size = spec.Size;
            float h = size.y / 2f;
            return new List<HandHoldRule.Point>
            {
                new HandHoldRule.Point(new Vector3(-size.x / 2f, h, 0f), Vector3.left),
                new HandHoldRule.Point(new Vector3(size.x / 2f, h, 0f), Vector3.right),
                new HandHoldRule.Point(new Vector3(0f, h, -size.z / 2f), Vector3.back),
                new HandHoldRule.Point(new Vector3(0f, h, size.z / 2f), Vector3.forward),
            };
        }

        static Pose Times(Pose a, Pose b) => new Pose(a.position + a.rotation * b.position, a.rotation * b.rotation);
        static Pose Inverse(Pose a)
        {
            var r = Quaternion.Inverse(a.rotation);
            return new Pose(r * -a.position, r);
        }

        // The grip moved share of the way toward where the markers put the object
        public static Pose CorrectGrip(Pose grip, Pose byMarkers, float share) =>
            new Pose(Vector3.Lerp(grip.position, byMarkers.position, share), Quaternion.Slerp(grip.rotation, byMarkers.rotation, share));

        public bool InWearersHands(string id) =>
            realShown.TryGetValue(id, out var m) && m.Hold != null && m.Hold.Now == HandHoldRule.Phase.Held && m.Hold.Hands == 2;

        public enum HandsHold { Free, Held, LetGo }

        // One frame of the wearer's hands on a real object
        public static HandsHold HandsStep(HandHoldRule hold, double t, HandHoldRule.Hand left, HandHoldRule.Hand right, Pose shown,
                                          List<HandHoldRule.Point> grabs, Vector3 size, ref Pose grip, Pose? byMarkers, out Pose world)
        {
            world = shown;
            bool wasBoth = hold.Now == HandHoldRule.Phase.Held && hold.Hands == 2;
            var now = hold.Step(t, left, right, shown, grabs, size, out _);
            bool both = now == HandHoldRule.Phase.Held && hold.Hands == 2;
            if (now == HandHoldRule.Phase.Held && !both) hold.Release("one hand");
            if (wasBoth && !both) return HandsHold.LetGo;
            if (!both) return HandsHold.Free;
            if (!left.Seen || !right.Seen) return HandsHold.Held;
            var frame = HandHoldRule.Frame(left.P, right.P);
            if (!wasBoth) grip = Times(Inverse(frame), shown);
            else if (byMarkers.HasValue)
            {
                var inHands = Times(Inverse(frame), byMarkers.Value);
                if ((inHands.position - grip.position).magnitude <= HandsCorrectMaxM) grip = CorrectGrip(grip, inHands, HandsCorrectShare);
            }
            world = Times(frame, grip);
            return HandsHold.Held;
        }

        // One frame of a real object in the wearer's hands
        bool FollowHands(ObjectSpec spec, RealShown mem, TrackedObjectState s, bool live)
        {
            var source = HandHeldObjects.HandSource;
            if (source == null || trackingSpace == null)
            {
                if (mem.Hold != null && mem.Hold.Now != HandHoldRule.Phase.Free) mem.Hold.Release("no hands");
                return false;
            }
            if (mem.Hold == null) mem.Hold = new HandHoldRule();
            mem.Grabs = RealGrabs(spec);
            var left = source(true, out Vector3 lw) ? new HandHoldRule.Hand(lw) : HandHoldRule.Hand.Lost;
            var right = source(false, out Vector3 rw) ? new HandHoldRule.Hand(rw) : HandHoldRule.Hand.Lost;
            var shown = new Pose(trackingSpace.TransformPoint(mem.ShownP), trackingSpace.rotation * mem.ShownQ);
            bool wasHeld = mem.Hold.Now == HandHoldRule.Phase.Held && mem.Hold.Hands == 2;
            Pose? byMarkers = null;
            if (wasHeld && live && s != null && s.Tracked && s.by != "hands" && mem.VAt != mem.CorrectedAt)
            {
                mem.CorrectedAt = mem.VAt;
                byMarkers = new Pose(trackingSpace.TransformPoint(mem.LastP), trackingSpace.rotation * mem.LastQ);
            }
            var step = HandsStep(mem.Hold, Time.unscaledTimeAsDouble, left, right, shown, mem.Grabs, spec.Size, ref mem.InHands, byMarkers, out var world);
            if (step == HandsHold.LetGo)
            {
                mem.LastP = mem.ShownP;
                mem.LastQ = mem.ShownQ;
                mem.V = Vector3.zero;
                mem.WaitMarkers = true;
                Debug.Log($"[XRE] The real {spec.name} was let go of ({mem.Hold.LetGoBecause}).");
                return false;
            }
            if (step == HandsHold.Free) return false;
            if (!wasHeld)
            {
                mem.CorrectedAt = mem.VAt;
                Debug.Log($"[XRE] The real {spec.name} is held in both hands: it follows them.");
            }
            mem.ShownP = trackingSpace.InverseTransformPoint(world.position);
            mem.ShownQ = Quaternion.Inverse(trackingSpace.rotation) * world.rotation;
            return true;
        }

        readonly Dictionary<string, RealShown> realShown = new Dictionary<string, RealShown>();

        // How a real object shows
        public static bool RealLook(TrackedObjectState s, bool placed, bool placedNow, bool seenBefore, out ObjectView.Look look, out bool live)
        {
            look = ObjectView.Look.Lost;
            live = false;
            if (!placed) return false;
            if (s != null && s.Live)
            {
                live = true;
                look = placedNow ? ObjectView.Look.Solid : ObjectView.Look.Lost;
                return true;
            }
            if (s != null && s.state == "held")
            {
                look = placedNow ? ObjectView.Look.Held : ObjectView.Look.Lost;
                live = !seenBefore;
                return true;
            }
            return seenBefore;
        }

        // One frame's step toward where a real object is to show
        public static float GlideShare(Vector3 shown, Vector3 target, float dt) =>
            (target - shown).magnitude <= RealJumpMetres ? 1f : 1f - Mathf.Exp(-Mathf.Max(0f, dt) / RealGlideSeconds);

        public bool StandInPlace(out Vector3 world, out Quaternion rotation)
        {
            world = Vector3.zero;
            rotation = Quaternion.identity;
            if (StandIn == null || trackingSpace == null || !realShown.TryGetValue(StandIn.id, out var mem) || !mem.Seen) return false;
            world = trackingSpace.TransformPoint(mem.LastP);
            rotation = trackingSpace.rotation * mem.LastQ;
            return true;
        }
        readonly Dictionary<string, ObjectView> realViews = new Dictionary<string, ObjectView>();
        List<ObjectSpec> realObjects = new List<ObjectSpec>();
        Transform realRoot;
        float nextRealRead;
        string realKey = "";

        public IReadOnlyList<ObjectSpec> RealObjects => realObjects;
        public ObjectView RealView(string id) => realViews.TryGetValue(id, out var v) ? v : null;

        // Whether a real object shows, and how
        public static bool ShowReal(TrackedObjectState s, bool placed, bool placedNow, out ObjectView.Look look)
        {
            look = ObjectView.Look.Lost;
            if (!placed || s == null) return false;
            if (s.Live) look = placedNow ? ObjectView.Look.Solid : ObjectView.Look.Lost;
            else if (s.state == "held") look = placedNow ? ObjectView.Look.Held : ObjectView.Look.Lost;
            else if (s.state != "lost" || s.age_s < 0f || s.age_s > LostShownSeconds) return false;
            return true;
        }

        void FollowRealObjects()
        {
            if (Time.unscaledTime >= nextRealRead)
            {
                nextRealRead = Time.unscaledTime + 3f;
                try
                {
                    realObjects = RealObjectRegistry.Registered();
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[XRE] Real objects not read: " + e.Message);
                }
                string key = string.Join("|", realObjects.Select(o => o.id + ":" + o.Size + ":" + o.markers.Count + ":" + o.grab.Count));
                if (key != realKey)
                {
                    realKey = key;
                    RebuildReal();
                    shownKey = "";
                }
            }
            if (realObjects.Count == 0) return;
            if (ObjectService.Settings.watch_always && !Application.isBatchMode && TrackingHub.AllowProcesses) AskService();
            var cal = Placement(out bool now);
            bool fresh = ServiceFresh;
            foreach (var spec in realObjects)
            {
                if (!realViews.TryGetValue(spec.id, out var v) || v == null) continue;
                var s = fresh ? ObjectService.Find(spec.id) : null;
                if (!realShown.TryGetValue(spec.id, out var mem)) realShown[spec.id] = mem = new RealShown();
                bool show = RealLook(s, cal != null, now, mem.Seen, out var look, out bool live) && realRoot != null && trackingSpace != null;
                if (v.gameObject.activeSelf != show) v.gameObject.SetActive(show);
                if (!show)
                {
                    if (mem.Hold != null && mem.Hold.Now != HandHoldRule.Phase.Free) mem.Hold.Release("not shown");
                    continue;
                }
                if (live && mem.WaitMarkers)
                {
                    if (s.Tracked && s.by != "hands") mem.WaitMarkers = false;
                    else live = false;
                }
                if (live)
                {
                    var p = ObjectFrames.ToTracking(cal, s.Position, s.Rotation);
                    mem.LastP = p.position;
                    mem.LastQ = p.rotation;
                    mem.Seen = true;
                    var vK = s.Velocity;
                    mem.V = vK.sqrMagnitude > 1e-6f ? ObjectFrames.ToTracking(cal, s.Position + vK, s.Rotation).position - p.position : Vector3.zero;
                    mem.VAt = ObjectService.LatestAt;
                }
                bool inHands = mem.Placed && FollowHands(spec, mem, s, live);
                v.SetLook(inHands ? (now ? ObjectView.Look.Solid : ObjectView.Look.Lost) : look);   // a live pose, from the hands
                if (!mem.Placed)
                {
                    mem.ShownP = mem.LastP;
                    mem.ShownQ = mem.LastQ;
                    mem.Placed = true;
                }
                else if (!inHands)
                {
                    Vector3 target = mem.LastP + mem.V * Mathf.Clamp((float)(DateTime.UtcNow - mem.VAt).TotalSeconds, 0f, FollowAheadSeconds);
                    float k = GlideShare(mem.ShownP, target, Time.unscaledDeltaTime);
                    mem.ShownP = Vector3.Lerp(mem.ShownP, target, k);
                    mem.ShownQ = Quaternion.Slerp(mem.ShownQ, mem.LastQ, k);
                }
                Vector3 world = trackingSpace.TransformPoint(mem.ShownP);
                v.SetLocal(realRoot.InverseTransformPoint(world), Quaternion.Inverse(realRoot.rotation) * trackingSpace.rotation * mem.ShownQ, Vector3.one);
            }
        }

        void RebuildReal()
        {
            if (realRoot == null && trackingSpace != null)
            {
                var real = trackingSpace.Find("Real Room");
                realRoot = new GameObject("Real Objects").transform;
                realRoot.SetParent(real != null ? real : trackingSpace, false);
            }
            if (realRoot == null) return;
            foreach (var id in realViews.Keys.ToList())
                if (!realObjects.Any(o => o.id == id))
                {
                    if (realViews[id] != null) Destroy(realViews[id].gameObject);
                    realViews.Remove(id);
                }
            foreach (var spec in realObjects)
            {
                if (realViews.TryGetValue(spec.id, out var v) && v != null) v.Build(spec);
                else
                {
                    v = ObjectView.Create(realRoot, spec, "Real " + spec.name);
                    v.gameObject.SetActive(false);
                    realViews[spec.id] = v;
                }
            }
        }

        // the real box standing in for the virtual one

        public const float StandInLostSeconds = 2f;
        public ObjectSpec StandIn { get; private set; }
        public static bool RealBoxStandsIn => Instance != null && Instance.StandIn != null;
        float standInSeen = float.NegativeInfinity;

        public static ObjectSpec ChooseStandIn(IEnumerable<ObjectSpec> real, Func<string, TrackedObjectState> find, bool placed, bool virtualHeld, ObjectSpec standing)
        {
            if (!placed || real == null) return null;
            var boxes = real.Where(o => o != null && o.kind == "box").ToList();
            if (standing != null)
            {
                var again = boxes.FirstOrDefault(o => o.id == standing.id);
                var s = again != null ? find(again.id) : null;
                if (s != null && s.Shown) return again;
            }
            if (virtualHeld && standing == null) return null;
            foreach (var o in boxes)
            {
                var s = find(o.id);
                if (s != null && s.Shown) return o;
            }
            return null;
        }

        void FollowStandIn()
        {
            var cal = Placement(out _);
            bool virtualHeld = defaultBox != null && defaultBox.activeInHierarchy && HeldBy(defaultBox) != 0;
            var now = ChooseStandIn(realObjects, ObjectService.Find, cal != null && ServiceFresh, virtualHeld, StandIn);
            if (now != null)
            {
                if (StandIn == null || StandIn.id != now.id) Debug.Log($"[XRE] The real {now.name} stands in for the virtual box.");
                StandIn = now;
                standInSeen = Time.unscaledTime;
            }
            else if (StandIn != null && !realObjects.Any(o => o.id == StandIn.id))
            {
                Debug.Log($"[XRE] The real {StandIn.name} is no longer set up; the virtual box is back on its mark.");
                StandIn = null;
            }
        }

        void FollowBoxMark()
        {
            if (boxMark == null || flow == null || StandIn == null) return;
            if (flow.State == TrainingState.Practice || (Editor != null && Editor.Recording)) return;
            Vector3 at;
            var kept = KeptPlace.Of(StandIn.id);
            var cal = Calibration;
            if (kept != null && kept.Holds(StandIn.id, TrainerTablet.LastCalibrated) && cal != null && trackingSpace != null)
                at = trackingSpace.TransformPoint(ObjectFrames.ToTracking(cal, kept.KinectP, Quaternion.identity).position);
            else if (!StandInPlace(out at, out _)) return;
            Vector3 to = new Vector3(at.x, boxMark.position.y, at.z), shift = to - boxMark.position;
            if (shift.sqrMagnitude < 1e-6f) return;
            boxMark.position = to;
            var label = boxMark.parent != null ? boxMark.parent.Find("Box Label") : null;
            if (label != null) label.position += shift;
        }

        public static bool LearnerHoldsBox
        {
            get
            {
                var o = Instance;
                if (o == null) return false;
                if (o.defaultBox != null && o.defaultBox.activeInHierarchy && HeldBy(o.defaultBox) != 0) return true;
                return o.learnerHolding != null;
            }
        }

        void FollowEditor()
        {
            var ed = Editor;
            if (ed != subscribed) Subscribe(ed);
            if (ed == null || ed.Current == editing) return;
            editing = ed.Current;
            teach.Clear();
            recording = null;
            recordingStep = -1;
            if (editing != null && !string.IsNullOrEmpty(editing.id))
                foreach (var kv in TutorialObjectsFile.Load(Path.Combine(TutorialStore.TutorialsRoot, editing.id))) teach[kv.Key] = kv.Value;
            Changed?.Invoke();
        }

        void Subscribe(TutorialEditor ed)
        {
            if (subscribed != null)
            {
                subscribed.RecordingStarted -= OnRecordingStarted;
                subscribed.RecordingStopped -= OnRecordingStopped;
                subscribed.TrimUndone -= OnTrimUndone;
                subscribed.StepDeleted -= OnStepDeleted;
                subscribed.Saved -= OnSaved;
            }
            subscribed = ed;
            if (ed == null) return;
            ed.RecordingStarted += OnRecordingStarted;
            ed.RecordingStopped += OnRecordingStopped;
            ed.TrimUndone -= OnTrimUndone;
            ed.TrimUndone += OnTrimUndone;
            ed.StepDeleted += OnStepDeleted;
            ed.Saved += OnSaved;
        }

        void OnTrimUndone(int step, float cutStart)
        {
            if (!untrimmed.TryGetValue(step, out var u) || !teach.TryGetValue(step, out var s)) return;
            foreach (var f in u.all) f.t += u.shift;
            s.Frames.Clear();
            s.Frames.AddRange(u.all);
            untrimmed.Remove(step);
            s.Changed();
            Changed?.Invoke();
        }

        void OnRecordingStarted(int step)
        {
            recordingStep = step;
            recording = new StepObjects();
            candidates.Clear();
            var inStep = teach.TryGetValue(step, out var so) ? so.Objects : new List<ObjectSpec>();
            var scene = SceneBoxSpec();
            if (scene != null && !inStep.Any(o => o.id == SceneBoxId)) candidates.Add(new HandledObject(scene));
            try
            {
                foreach (var o in RealObjectRegistry.Registered())
                    if (!inStep.Any(x => x.id == o.id)) candidates.Add(new HandledObject(o));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] Objects not read for the recording: " + e.Message);
            }
        }

        public const float BoxMoveCm = 3f;

        public bool RecordingBoxMoves(out float first, out float last)
        {
            first = last = float.NaN;
            if (recording == null) return false;
            var all = new List<ObjectTrackFrame>(recording.Frames);
            foreach (var c in candidates) if (c.Joins) all.AddRange(c.Frames);
            return BoxMoves(all, out first, out last);
        }

        public static bool BoxMoves(IEnumerable<ObjectTrackFrame> frames, out float first, out float last)
        {
            first = last = float.NaN;
            foreach (var group in frames.Where(f => f != null && f.state != 0).GroupBy(f => f.id))
            {
                var seen = group.OrderBy(f => f.t).ToList();
                if (seen.Count < 2) continue;
                Vector3 start = seen[0].p, end = seen[seen.Count - 1].p;
                foreach (var f in seen)
                    if ((f.p - start).magnitude > BoxMoveCm / 100f || f.hands || f.held != 0)
                    {
                        if (float.IsNaN(first) || f.t < first) first = f.t;
                        break;
                    }
                for (int i = seen.Count - 1; i >= 0; i--)
                    if ((seen[i].p - end).magnitude > BoxMoveCm / 100f || seen[i].hands || seen[i].held != 0)
                    {
                        if (float.IsNaN(last) || seen[i].t > last) last = seen[i].t;
                        break;
                    }
            }
            return !float.IsNaN(first) && !float.IsNaN(last);
        }

        readonly Dictionary<int, (List<ObjectTrackFrame> all, float shift)> untrimmed = new Dictionary<int, (List<ObjectTrackFrame>, float)>();

        // Kept when the editor kept the body's recording of the step
        void OnRecordingStopped(int step, bool kept)
        {
            var joined = kept ? candidates.Where(c => c.Joins).ToList() : new List<HandledObject>();
            if (kept && ((recording != null && recording.Frames.Count > 0) || joined.Count > 0))
            {
                if (!teach.TryGetValue(step, out var s)) teach[step] = s = new StepObjects();
                s.Frames.Clear();
                if (recording != null) s.Frames.AddRange(recording.Frames);
                foreach (var c in joined)
                {
                    if (!s.Objects.Any(o => o.id == c.Spec.id)) s.Objects.Add(c.Spec.Copy());
                    s.Frames.AddRange(c.Frames);
                    Debug.Log($"[XRE] {c.Spec.name} joins the step's recording: it was held for {c.HeldSeconds:0.0} s and moved {c.Moved * 100f:0} cm.");
                }
                var ed = Editor;
                float shift = ed != null ? ed.LastCutStart : 0f;
                untrimmed[step] = (new List<ObjectTrackFrame>(s.Frames), shift);
                if (shift > 0f)
                {
                    foreach (var f in s.Frames) f.t -= shift;
                    s.Frames.RemoveAll(f => f.t < -1e-4f);
                }
                var clean = ObjectPathClean.Clean(s.Frames);
                if (clean.Any) Debug.Log($"[XRE] The step's object path cleaned: {clean}.");
                SettleHolds(s);
                s.Changed();
            }
            candidates.Clear();
            recording = null;
            recordingStep = -1;
            Changed?.Invoke();
        }

        // The scene's own box as an object
        ObjectSpec SceneBoxSpec()
        {
            if (defaultBox == null) return null;
            var col = defaultBox.GetComponent<BoxCollider>();
            Vector3 size = col != null ? Vector3.Scale(col.size, defaultBox.transform.lossyScale) : defaultBox.transform.lossyScale;
            var spec = new ObjectSpec { id = SceneBoxId, name = "Box", kind = "box", Size = size, matched = false, created = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") };
            ObjectLibrary.ResetGrab(spec);
            return spec;
        }

        Pose SceneBoxPose()
        {
            var t = defaultBox.transform;
            var col = defaultBox.GetComponent<BoxCollider>();
            Vector3 bottom = col != null ? col.center - new Vector3(0f, col.size.y / 2f, 0f) : new Vector3(0f, -0.5f, 0f);
            return new Pose(t.TransformPoint(bottom), t.rotation);
        }

        static int HeldBy(GameObject go)
        {
            var grab = go != null ? go.GetComponent<XRBaseInteractable>() : null;
            if (grab == null || !grab.isSelected) return 0;
            int mask = 0;
            foreach (var i in grab.interactorsSelecting)
            {
                var h = i.handedness;
                mask |= h == UnityEngine.XR.Interaction.Toolkit.Interactors.InteractorHandedness.Left ? 1
                      : h == UnityEngine.XR.Interaction.Toolkit.Interactors.InteractorHandedness.Right ? 2 : 4;
            }
            return mask;
        }

        // The step's objects go
        void OnStepDeleted(int gone)
        {
            var moved = teach.Where(kv => kv.Key != gone).ToDictionary(kv => kv.Key > gone ? kv.Key - 1 : kv.Key, kv => kv.Value);
            teach.Clear();
            foreach (var kv in moved) teach[kv.Key] = kv.Value;
            Changed?.Invoke();
        }

        void OnSaved(string dir)
        {
            try
            {
                TutorialObjectsFile.Save(dir, teach);
                if (editing != null && !string.IsNullOrEmpty(editing.id)) saved.Remove(editing.id);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] Objects of the tutorial not saved: " + e.Message);
            }
        }

        void OnLearnerFrame(BodySample s, double now)
        {
            if (!s.HasBody || LearnerPlaysATry) return;
            var ground = new Ground(s.Floor, s.Positions);
            var ed = Editor;
            if (recording != null && ed != null && ed.RecorderState == StepRecorder.Mode.Recording)
            {
                float t = ed.RecordedClockAt(now);
                if (teach.TryGetValue(recordingStep, out var step))
                    foreach (var spec in step.Objects) recording.Frames.Add(MakeFrame(spec, s, t, ground));
                foreach (var c in candidates) c.Add(MakeFrame(c.Spec, s, t, ground));
            }
            if (attempt != null)
            {
                float t = attemptSeconds();
                foreach (var spec in attemptObjects) attempt.Frames.Add(MakeFrame(spec, s, t, ground));
                foreach (var c in attemptCandidates) c.Add(MakeFrame(c.Spec, s, t, ground));
            }
        }

        bool LearnerPlaysATry => flow != null && flow.Learner != null && flow.Learner.Source == SkeletonView.SourceKind.Playback;

        // One instant of an object with the body
        ObjectTrackFrame MakeFrame(ObjectSpec spec, BodySample s, float t, Ground ground)
        {
            var f = new ObjectTrackFrame
            {
                t = t, id = spec.id, spine = s.Positions[KJ.SpineBase], left = s.Positions[KJ.HandLeft], right = s.Positions[KJ.HandRight],
            };
            if (!TryKinectPose(spec, out f.p, out f.q, out f.state)) return f;
            Vector3 leftK = KinectCalibration.ToUnity(s.Positions[KJ.HandLeft]), rightK = KinectCalibration.ToUnity(s.Positions[KJ.HandRight]);
            Vector3 neckK = KinectCalibration.ToUnity(s.Positions[KJ.SpineShoulder]), upK = KinectCalibration.ToUnity(ground.Up);
            var go = VirtualObject(spec);
            if (go != null)
            {
                f.held = HeldBy(go);
                int hand = ObjectHolds.FromGrips(f.held);
                bool tracked = hand == ObjectHolds.Both ? s.States[KJ.HandLeft] > 0 && s.States[KJ.HandRight] > 0
                             : hand == ObjectHolds.Left ? s.States[KJ.HandLeft] > 0 && s.States[KJ.SpineShoulder] > 0
                             : s.States[KJ.HandRight] > 0 && s.States[KJ.SpineShoulder] > 0;
                if (hand >= 0 && trackingSpace != null && Grips(go, out var gripL, out var gripR, out var head))
                {
                    Pose world = spec.id == SceneBoxId ? SceneBoxPose() : new Pose(go.transform.position, go.transform.rotation);
                    var inTracking = new Pose(trackingSpace.InverseTransformPoint(world.position), Quaternion.Inverse(trackingSpace.rotation) * world.rotation);
                    if (ObjectHolds.FromWands(f, f.held, gripL, gripR, head, inTracking, leftK, rightK, neckK, upK, tracked)) return f;
                }
            }
            bool hands = s.States[KJ.HandLeft] > 0 && s.States[KJ.HandRight] > 0
                         && NearObject(spec, f.p, f.q, s.Positions[KJ.HandLeft]) && NearObject(spec, f.p, f.q, s.Positions[KJ.HandRight]);
            if (hands && ObjectHolds.Frame(ObjectHolds.Both, leftK, rightK, neckK, upK, out var c, out var frame))
            {
                f.hands = true;
                f.hand = ObjectHolds.Both;
                ObjectHolds.Relative(c, frame, KinectCalibration.ToUnity(f.p), f.q, out f.handP, out f.handQ);
            }
            return f;
        }

        // The scene object of a virtual object, or null
        GameObject VirtualObject(ObjectSpec spec)
        {
            if (spec.matched) return null;
            if (spec.id == SceneBoxId) return defaultBox != null && defaultBox.activeInHierarchy ? defaultBox : null;
            return roomViews.TryGetValue(spec.id, out var v) && v != null ? v.gameObject : null;
        }

        bool Grips(GameObject go, out Vector3? left, out Vector3? right, out Vector3 head)
        {
            left = right = null;
            head = Vector3.zero;
            var grab = go != null ? go.GetComponent<XRBaseInteractable>() : null;
            var eye = Camera.main;
            if (grab == null || !grab.isSelected || eye == null || trackingSpace == null) return false;
            foreach (var i in grab.interactorsSelecting)
            {
                Vector3 at = trackingSpace.InverseTransformPoint(i.transform.position);
                if (i.handedness == UnityEngine.XR.Interaction.Toolkit.Interactors.InteractorHandedness.Left) left = at;
                else if (i.handedness == UnityEngine.XR.Interaction.Toolkit.Interactors.InteractorHandedness.Right) right = at;
            }
            Vector3 back = Vector3.ProjectOnPlane(eye.transform.forward, trackingSpace.up);
            Vector3 neck = eye.transform.position - (back.sqrMagnitude > 1e-6f ? back.normalized : Vector3.zero) * 0.09f;
            head = trackingSpace.InverseTransformPoint(neck);
            return left != null || right != null;
        }

        // Each object's frames of a kept step settled
        static void SettleHolds(StepObjects s)
        {
            foreach (var spec in s.Objects)
            {
                var mine = s.Frames.Where(x => x.id == spec.id).OrderBy(x => x.t).ToList();
                ObjectHolds.Settle(mine, !spec.matched);
            }
        }

        bool TryKinectPose(ObjectSpec spec, out Vector3 p, out Quaternion q, out int state)
        {
            p = Vector3.zero;
            q = Quaternion.identity;
            state = 0;
            if (spec.matched)
            {
                var s = ObjectService.Find(spec.id);
                if (s == null || !s.Shown) return false;
                p = s.Position;
                q = s.Rotation;
                state = s.Live ? 1 : 2;
                return true;
            }
            Pose world;
            if (spec.id == SceneBoxId)
            {
                if (defaultBox == null || !defaultBox.activeInHierarchy) return false;
                world = SceneBoxPose();
            }
            else
            {
                if (!roomViews.TryGetValue(spec.id, out var v) || v == null) return false;
                world = new Pose(v.transform.position, v.transform.rotation);
            }
            if (!FromWorld(world, out p, out q)) return false;
            state = 1;
            return true;
        }

        // A pose in the scene in the Kinect's space
        bool FromWorld(Pose world, out Vector3 p, out Quaternion q)
        {
            p = Vector3.zero;
            q = Quaternion.identity;
            var cal = Calibration;
            if (cal != null && trackingSpace != null)
            {
                var local = new Pose(trackingSpace.InverseTransformPoint(world.position), Quaternion.Inverse(trackingSpace.rotation) * world.rotation);
                ObjectFrames.FromTracking(cal, local, out p, out q);
                return true;
            }
            if (sensor == null) return false;
            ObjectFrames.FromSensor(sensor, world, out p, out q);
            return true;
        }

        // Whether a hand is within reach of the object's box
        public static bool NearObject(ObjectSpec spec, Vector3 p, Quaternion q, Vector3 hand) => NearObject(spec, p, q, hand, HandReach);

        public static bool NearObject(ObjectSpec spec, Vector3 p, Quaternion q, Vector3 hand, float reach)
        {
            Vector3 local = Quaternion.Inverse(q) * (KinectCalibration.ToUnity(hand) - KinectCalibration.ToUnity(p));
            Vector3 s = spec.Size;
            Vector3 d = new Vector3(Mathf.Max(0f, Mathf.Abs(local.x) - s.x / 2f), Mathf.Max(0f, Mathf.Max(-local.y, local.y - s.y)), Mathf.Max(0f, Mathf.Abs(local.z) - s.z / 2f));
            return d.magnitude <= reach;
        }

        // the end of a try

        public const float HandsAway = 0.1f, RestSeconds = 0.7f, RestCm = 3f;

        public static bool SetDown(ObjectSpec spec, IReadOnlyList<ObjectTrackFrame> frames)
        {
            if (spec == null || frames == null || frames.Count == 0 || !Lifted(frames)) return false;
            ObjectTrackFrame lastSeen = null;
            foreach (var f in frames)
                if (f != null && f.state != 0) lastSeen = f;
            if (lastSeen == null) return false;
            var latest = frames[frames.Count - 1];
            if (latest.state != 0 && (latest.hands || latest.held != 0)) return false;
            if (NearObject(spec, lastSeen.p, lastSeen.q, latest.left, HandReach + HandsAway) || NearObject(spec, lastSeen.p, lastSeen.q, latest.right, HandReach + HandsAway))
                return false;
            foreach (var f in frames)
                if (f != null && f.state != 0 && !f.hands && f.held == 0 && f.t >= lastSeen.t - RestSeconds && (f.p - lastSeen.p).magnitude > RestCm / 100f)
                    return false;
            return true;
        }

        public static bool Lifted(IReadOnlyList<ObjectTrackFrame> frames)
        {
            if (frames == null) return false;
            Vector3 first = Vector3.zero;
            bool started = false;
            float offSince = float.NaN;
            foreach (var f in frames)
            {
                if (f == null || f.state != 1) continue;
                if (!started)
                {
                    first = f.p;
                    started = true;
                    continue;
                }
                if ((f.p - first).magnitude < HandledMove)
                {
                    offSince = float.NaN;
                    continue;
                }
                if (float.IsNaN(offSince)) offSince = f.t;
                if (f.t - offSince >= HandledSeconds) return true;
            }
            return false;
        }

        // Whether the try's boxes are lifted and set down
        public bool AttemptSetDown(out bool any)
        {
            any = false;
            if (attempt == null) return true;
            foreach (var spec in attemptObjects)
            {
                var mine = attempt.Frames.Where(f => f.id == spec.id).ToList();
                if (!attemptOwn.Contains(spec.id) && !Lifted(mine)) continue;
                any = true;
                if (!SetDown(spec, mine)) return false;
            }
            foreach (var c in attemptCandidates)
            {
                if (!c.Joins || !Lifted(c.Frames)) continue;
                any = true;
                if (!SetDown(c.Spec, c.Frames)) return false;
            }
            return true;
        }

        public const float Within = 2.5f;

        public static ObjectSpec OnlyOneNear(IEnumerable<(ObjectSpec spec, Vector3 p, bool live)> tracked, Vector3 spine)
        {
            ObjectSpec found = null;
            foreach (var (spec, p, live) in tracked)
            {
                if (spec == null || !live) continue;
                Vector3 d = p - spine;
                d.y = 0f;
                if (d.magnitude > Within) continue;
                if (found != null) return null;
                found = spec;
            }
            return found;
        }

        public ObjectSpec BoxToAddAtStart(Vector3 spineKinect)
        {
            if (!CanEdit || (teach.TryGetValue(Editor.Selected, out var s) && s.Objects.Count > 0)) return null;
            List<ObjectSpec> registered;
            try { registered = RealObjectRegistry.Registered().ToList(); }
            catch (Exception) { return null; }
            var tracked = new List<(ObjectSpec, Vector3, bool)>();
            foreach (var o in registered)
            {
                var st = ObjectService.Find(o.id);
                if (st != null) tracked.Add((o, st.Position, st.Live));
            }
            return OnlyOneNear(tracked, spineKinect);
        }

        void FollowTask()
        {
            if (flow == null) return;
            var t = flow.Mode == TrainingMode.Learn ? flow.Task : null;
            if (t == loaded) return;
            loaded = t;
            task = StepsOf(t) ?? new Dictionary<int, StepObjects>();
        }

        // The objects of each step of a tutorial
        internal Dictionary<int, StepObjects> StepsOf(Tutorial t)
        {
            if (t == null) return null;
            if (Editor != null && t == Editor.Current) return teach;
            if (t.BuiltIn || string.IsNullOrEmpty(t.id)) return null;
            if (!saved.TryGetValue(t.id, out var d)) saved[t.id] = d = TutorialObjectsFile.Load(Path.Combine(TutorialStore.TutorialsRoot, t.id));
            return d;
        }

        // The recorded objects of a step for a figure that plays it
        internal StepObjects StepFor(int step)
        {
            if (Teaching) return teach.TryGetValue(step, out var s) ? s : null;
            return task.TryGetValue(step, out var l) ? l : null;
        }

        internal int PlayingStep => Teaching ? Editor.Selected : flow != null ? flow.Step : 0;

        // The load a step handles, for the posture score
        TaskLoad.Load LoadOf(Tutorial t, int step)
        {
            var steps = StepsOf(t);
            return steps != null && steps.TryGetValue(step, out var s) ? LoadOfStep(s) : TaskLoad.None;
        }

        public static TaskLoad.Load LoadOfStep(StepObjects s)
        {
            var load = TaskLoad.None;
            if (s == null) return load;
            foreach (var o in s.Objects)
            {
                if (o.weight_kg < 0f) continue;
                if (o.weight_kg > load.Kg) load.Kg = o.weight_kg;
                load.Shock |= o.shock;
            }
            return load;
        }

        // How far the load is held from the body, along the floor
        public bool TryReach(out float trainee, out float guide)
        {
            trainee = guide = -1f;
            var step = CurrentStep();
            var spec = step?.Objects.FirstOrDefault(o => o.matched) ?? StandIn;
            if (spec == null || flow == null || flow.Learner == null) return false;
            var s = ObjectService.Find(spec.id);
            var learner = flow.Learner;
            if (s != null && s.Tracked && learner.HasBody)
            {
                var g = new Ground(learner.RawSample.Floor, learner.RawSample.Positions);
                trainee = Reach(learner.SteadyPosition(KJ.SpineBase), s.Position, s.Rotation, spec.Size, g.Up);
            }
            if (ghostObjects != null) guide = ghostObjects.LastReach(spec.id);
            return trainee >= 0f || guide >= 0f;
        }

        public static bool HeldBy(SkeletonView figure) => HeldWeightKg(figure, out _);

        public static bool HeldWeightKg(SkeletonView figure, out float kg)
        {
            kg = -1f;
            var o = Instance;
            if (o == null || figure == null) return false;
            ObjectSpec held = null;
            if (o.demoObjects != null && o.demoObjects.Figure == figure) held = o.demoObjects.Holding;
            else if (o.ghostObjects != null && o.ghostObjects.Figure == figure) held = o.ghostObjects.Holding;
            else if (o.flow != null && o.flow.Learner == figure) held = o.LearnerPlaysATry ? o.learnerObjects?.Holding : o.learnerHolding;
            else if (o.otherFigures.TryGetValue(figure, out var other)) held = other.Holding;
            if (held == null) return false;
            kg = held.weight_kg;
            return true;
        }

        ObjectSpec learnerHolding;

        void FollowLearnerHold(List<ObjectSpec> stepObjects)
        {
            learnerHolding = null;
            if (LearnerPlaysATry) return;
            var list = StandIn != null && !stepObjects.Any(o => o.id == StandIn.id) ? stepObjects.Append(StandIn).ToList() : stepObjects;
            foreach (var spec in list)
                if (spec != null && InWearersHands(spec.id)) { learnerHolding = spec; return; }
            var learner = flow != null ? flow.Learner : null;
            if (learner == null || !learner.HasBody || list.Count == 0) return;
            var s = learner.RawSample;
            if (s.States[KJ.HandLeft] == 0 || s.States[KJ.HandRight] == 0) return;
            foreach (var spec in list)
            {
                if (!TryKinectPose(spec, out var p, out var q, out var state) || state == 0) continue;
                if (NearObject(spec, p, q, s.Positions[KJ.HandLeft]) && NearObject(spec, p, q, s.Positions[KJ.HandRight]))
                {
                    learnerHolding = spec;
                    return;
                }
            }
        }

        public static float Reach(Vector3 spineKinect, Vector3 objectKinect, Quaternion turn, Vector3 size, Vector3 upKinect)
        {
            Vector3 up = upKinect.sqrMagnitude > 0.5f ? upKinect.normalized : Vector3.up;
            Vector3 centre = objectKinect + KinectCalibration.ToUnity(turn * (Vector3.up * size.y / 2f));
            return Vec.Reject(centre - spineKinect, up).magnitude;
        }

        void OnPlaybackStarted(SkeletonView figure, Tutorial t, IStepClock clock)
        {
            if (demoObjects != null && demoObjects.Figure == figure) demoObjects.Follow(t, clock);
            if (ghostObjects != null && ghostObjects.Figure == figure) ghostObjects.Follow(t, clock);
            if (learnerObjects != null && learnerObjects.Figure == figure) learnerObjects.Follow(t, clock);
            if (otherFigures.TryGetValue(figure, out var other)) other.Follow(t, clock);
        }

        StepObjects attempt;
        List<ObjectSpec> attemptObjects = new List<ObjectSpec>();
        // The step's own objects' ids
        readonly HashSet<string> attemptOwn = new HashSet<string>();
        readonly List<HandledObject> attemptCandidates = new List<HandledObject>();
        Func<float> attemptSeconds;

        public bool Attempting => attempt != null;

        public void BeginAttempt(int step, Func<float> seconds)
        {
            attempt = new StepObjects();
            attemptSeconds = seconds ?? (() => 0f);
            attemptObjects = task.TryGetValue(step, out var so) ? so.Objects.Select(o => o.Copy()).ToList() : new List<ObjectSpec>();
            attemptOwn.Clear();
            foreach (var o in attemptObjects) attemptOwn.Add(o.id);
            if (StandIn != null && !attemptObjects.Any(o => o.id == StandIn.id) && !realObjects.Any(o => o.id == StandIn.id)) attemptObjects.Add(StandIn.Copy());
            attemptCandidates.Clear();
            var scene = SceneBoxSpec();
            if (scene != null && !attemptObjects.Any(o => o.id == SceneBoxId)) attemptCandidates.Add(new HandledObject(scene));
            foreach (var o in realObjects)
                if (!attemptObjects.Any(x => x.id == o.id)) attemptCandidates.Add(new HandledObject(o));
        }

        // The try's objects
        public StepObjects EndAttempt(bool keep)
        {
            if (attempt == null) return null;
            var result = keep ? ComposeAttempt(attemptObjects, attempt.Frames, attemptCandidates) : null;
            if (result != null && result.Objects.Count > 0)
                Debug.Log($"[XRE] The try's objects: {string.Join(", ", result.Objects.Select(o => o.name))}, {result.Frames.Count} frames.");
            attempt = null;
            attemptObjects = new List<ObjectSpec>();
            attemptOwn.Clear();
            attemptCandidates.Clear();
            attemptSeconds = null;
            return result;
        }

        public static StepObjects ComposeAttempt(IEnumerable<ObjectSpec> inStep, IEnumerable<ObjectTrackFrame> frames, IEnumerable<HandledObject> candidates)
        {
            var result = new StepObjects();
            foreach (var o in inStep) result.Objects.Add(o.Copy());
            result.Frames.AddRange(frames);
            foreach (var c in candidates)
            {
                if (!c.Joins) continue;
                if (!result.Objects.Any(o => o.id == c.Spec.id)) result.Objects.Add(c.Spec.Copy());
                result.Frames.AddRange(c.Frames);
            }
            var clean = ObjectPathClean.Clean(result.Frames);
            if (clean.Any) Debug.Log($"[XRE] The try's object path cleaned: {clean}.");
            SettleHolds(result);
            result.Changed();
            return result;
        }

        // Shows a recording's objects with a figure while it plays it
        public void Play(SkeletonView figure, StepObjects objects, IStepClock clock)
        {
            if (figure == null) return;
            FigureObjects f;
            if (demoObjects != null && demoObjects.Figure == figure) f = demoObjects;
            else if (ghostObjects != null && ghostObjects.Figure == figure) f = ghostObjects;
            else if (learnerObjects != null && learnerObjects.Figure == figure) f = learnerObjects;
            else if (!otherFigures.TryGetValue(figure, out f)) otherFigures[figure] = f = new FigureObjects(this, figure, false);
            f.Show(objects, clock);
        }

        // The objects shown with one figure while it plays a recording
        sealed class FigureObjects
        {
            readonly TrainingObjects owner;
            readonly SkeletonView figure;
            readonly bool guide;
            readonly Dictionary<string, ObjectView> views = new Dictionary<string, ObjectView>();
            readonly Dictionary<string, float> reach = new Dictionary<string, float>();
            Transform root;
            int lastMatch = -1, lastStep = -1;
            bool fresh, told;
            Tutorial tutorial;
            IStepClock clock;

            public SkeletonView Figure => figure;

            public FigureObjects(TrainingObjects owner, SkeletonView figure, bool guide)
            {
                this.owner = owner;
                this.figure = figure;
                this.guide = guide;
                if (figure == null) return;
                root = new GameObject("Figure Objects").transform;
                root.SetParent(figure.transform, false);
                figure.FrameArrived += OnFrame;
            }

            public void Dispose()
            {
                if (figure != null) figure.FrameArrived -= OnFrame;
            }

            DemoBoxCarry carton;
            bool cartonAside, cartonSearched;

            void Carton(bool aside)
            {
                if (!cartonSearched)
                {
                    cartonSearched = true;
                    carton = figure != null ? figure.GetComponentInChildren<DemoBoxCarry>(true) : null;
                }
                if (carton == null || aside == cartonAside) return;
                cartonAside = aside;
                carton.gameObject.SetActive(!aside);
            }

            public void Follow(Tutorial t, IStepClock c)
            {
                tutorial = t;
                given = null;
                clock = c;
                told = true;
                lastMatch = -1;
                fresh = true;
            }

            // A recording's objects given as they are, at the clock's time
            public void Show(StepObjects objs, IStepClock c)
            {
                tutorial = null;
                given = objs;
                clock = objs != null ? c : null;
                told = true;
                lastMatch = -1;
                fresh = true;
            }

            StepObjects given;

            public float LastReach(string id) => reach.TryGetValue(id, out var r) ? r : -1f;

            public ObjectSpec Holding { get; private set; }
            ObjectSpec holdingNow;

            void OnFrame(BodySample s, double now) => fresh = true;

            public void Tick()
            {
                if (figure == null || root == null) return;
                bool playing = figure.isActiveAndEnabled && figure.HasBody && figure.Source == SkeletonView.SourceKind.Playback && (!told || clock != null);
                if (!playing)
                {
                    Hide();
                    return;
                }
                if (!fresh) return;
                fresh = false;
                var s = figure.RawSample;
                int step;
                float t;
                StepObjects objs;
                if (told && clock != null && given != null)
                {
                    step = clock.StepIndex;
                    objs = given;
                    t = clock.StepTime;
                }
                else if (told && clock != null)
                {
                    step = clock.StepIndex;
                    var steps = owner.StepsOf(tutorial);
                    objs = steps != null && steps.TryGetValue(step, out var o) ? o : null;
                    t = clock.StepTime;
                }
                else
                {
                    step = owner.PlayingStep;
                    var pace = owner.flow != null ? owner.flow.GuidePlayback : null;
                    if (guide && pace != null)
                    {
                        step = pace.Step;
                        objs = owner.StepFor(step);
                        t = objs != null ? pace.StepProgress * objs.Duration : 0f;
                    }
                    else
                    {
                        objs = owner.StepFor(step);
                        if (step != lastStep) lastMatch = -1;
                        t = objs != null ? objs.MatchTime(s.Positions[KJ.SpineBase], s.Positions[KJ.HandLeft], s.Positions[KJ.HandRight], ref lastMatch) : -1f;
                    }
                }
                lastStep = step;
                if (objs == null || objs.Frames.Count == 0 || t < 0f)
                {
                    Hide();
                    if (UserRecording()) Carton(true);
                    return;
                }
                foreach (var id in views.Keys.ToList())
                    if (!objs.Objects.Any(o => o.id == id))
                    {
                        Destroy(views[id].gameObject);
                        views.Remove(id);
                    }
                var ground = new Ground(s.Floor, s.Positions);
                holdingNow = null;
                foreach (var spec in objs.Objects)
                {
                    if (!views.TryGetValue(spec.id, out var v) || v == null || v.Spec != spec)
                    {
                        if (v != null) Destroy(v.gameObject);
                        views[spec.id] = v = ObjectView.Create(root, spec);
                        v.ShowGrabPoints = false;
                        Destroy(v.Collider);
                    }
                    if (!Place(v, spec, objs, t, s, ground)) { v.gameObject.SetActive(false); continue; }
                    v.gameObject.SetActive(true);
                    Carton(true);
                    v.SetLook(guide ? ObjectView.Look.Guide : ObjectView.Look.Solid);
                }
                Holding = holdingNow;
            }

            bool Place(ObjectView v, ObjectSpec spec, StepObjects objs, float t, BodySample s, Ground ground)
            {
                if (!objs.Sample(spec.id, t, out var a, out var b, out float share)) return false;
                if (a.state == 0 && b.state == 0) return false;
                if (a.state == 0) { a = b; share = 0f; }
                if (b.state == 0) { b = a; share = 0f; }
                reach[spec.id] = Reach(Vector3.Lerp(a.spine, b.spine, share), Vector3.Lerp(a.p, b.p, share), Quaternion.Slerp(a.q, b.q, share), spec.Size, ground.Up);
                Vector3 local;
                Quaternion rot;
                bool mirror = figure.Mirror;
                Vector3 l = figure.ViewPosition(KJ.HandLeft), r = figure.ViewPosition(KJ.HandRight), neck = figure.ViewPosition(KJ.SpineShoulder);
                if (mirror) { l.x = -l.x; r.x = -r.x; neck.x = -neck.x; }
                if (ObjectHolds.OnFigure(a, b, share, l, r, neck, out local, out rot))
                    holdingNow = spec;
                else
                {
                    ObjectFrames.ToFigure(Vector3.Lerp(a.p, b.p, share), Quaternion.Slerp(a.q, b.q, share), s.Positions[KJ.SpineBase], ground, false,
                        out local, out rot, out _);
                }
                if (mirror)
                {
                    local.x = -local.x;
                    rot = new Quaternion(rot.x, -rot.y, -rot.z, rot.w);
                }
                v.SetLocal(local, rot, mirror ? new Vector3(-1f, 1f, 1f) : Vector3.one);
                return true;
            }

            void Hide()
            {
                foreach (var v in views.Values)
                    if (v != null && v.gameObject.activeSelf) v.gameObject.SetActive(false);
                Carton(false);
                Holding = null;
            }

            // Whether the figure plays a lesson the person recorded
            bool UserRecording()
            {
                if (told && given != null) return true;
                if (told && tutorial != null) return !tutorial.BuiltIn;
                if (owner.Teaching) return true;
                var task = owner.flow != null && owner.flow.Mode == TrainingMode.Learn ? owner.flow.Task : null;
                return task != null && !task.BuiltIn;
            }
        }
    }
}
