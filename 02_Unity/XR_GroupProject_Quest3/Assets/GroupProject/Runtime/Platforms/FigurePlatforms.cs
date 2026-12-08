using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace XRE.GroupProject
{
    // Manages the three figure platforms of a scene, their floor and the non-wand pointers
    public sealed class FigurePlatforms : MonoBehaviour
    {
        [SerializeField] FigurePlatform[] platforms = new FigurePlatform[0];
        [Tooltip("The floor the platforms stay on, x and z in this object's frame; the room's floor by default.")]
        [SerializeField] Rect floor = Rect.MinMaxRect(TrainingRoomLayout.RoomLeft, TrainingRoomLayout.RoomBack, TrainingRoomLayout.RoomRight, TrainingRoomLayout.RoomFront);
        [Tooltip("Keep the layout from one run to the next (PlayerPrefs), rather than for the run only.")]
        [SerializeField] bool rememberBetweenRuns;
        [Tooltip("Let the mouse move the platforms when it is the way to point (no headset, or the desktop scene).")]
        [SerializeField] bool mouse = true;

        public const string PrefsKey = "ite_platform_";

        // Kept between runs
        public static bool RememberAcrossRuns { get; set; }
        public const float CameraCheckSeconds = 30f;
        bool Remembering => rememberBetweenRuns || RememberAcrossRuns;
        string keptCameras;
        float checkUntil;
        // The skeleton service's views in place of TrackingHub's
        public static ViewsMessage TestViews;
        static ViewsMessage CurrentViews => TestViews ?? (TrackingHub.Instance != null && TrackingHub.Instance.ViewsAnswering ? TrackingHub.Instance.Views : null);
        public bool CameraCheckPending => keptCameras != null;

        // The layout of the run, by scene and platform
        static readonly Dictionary<string, string> remembered = new Dictionary<string, string>();

        // F1, the figures at a step's start
        public static bool ArcAtStepStart { get; set; }
        public const float ArcDistanceM = 2.2f, ArcSpacingDeg = 32f, ArcClearM = 0.20f, ArcNearestM = 0.8f, FaceBodySeconds = 3f, FaceBodyMinDeg = 20f;
        public const string ByYouSuffix = "/by_you";
        static readonly Dictionary<string, string> byYou = new Dictionary<string, string>();
        string stepKey = "";
        float faceBodyUntil = float.NegativeInfinity;
        public const string GuideCaptionTitle = "Guide", GuideCaptionLine = "Move along with it";

        public static bool GuideOnYou => Instance != null && Instance.Guide != null && Instance.Guide.Docked && Instance.Guide.FigureShown;
        // Each step's launch, for the log and the tests
        public int Arranged { get; private set; }
        public Vector2? StepTrainee { get; private set; }

        readonly Dictionary<IPlatformPointer, PointerState> states = new Dictionary<IPlatformPointer, PointerState>();
        readonly List<IPlatformPointer> gone = new List<IPlatformPointer>();
        MousePlatformPointer mousePointer;

        sealed class PointerState
        {
            public bool Pressed;
            public FigurePlatform Holding;
        }

        public static FigurePlatforms Instance { get; private set; }
        public IReadOnlyList<FigurePlatform> Platforms => platforms;
        public Rect Floor => floor;
        public bool RememberBetweenRuns { get => rememberBetweenRuns; set => rememberBetweenRuns = value; }

        public FigurePlatform You => Find(FigurePlatform.Role.You);
        public FigurePlatform Guide => Find(FigurePlatform.Role.Guide);
        public FigurePlatform Demonstrator => Find(FigurePlatform.Role.Demonstrator);

        public static bool AnyAway
        {
            get
            {
                if (Instance == null) return false;
                foreach (var p in Instance.platforms) if (p != null && p.Away) return true;
                return false;
            }
        }

        // Puts every platform of the running scene back
        public static void ResetAll()
        {
            if (Instance != null) Instance.ResetPlatforms();
        }

        public void ResetPlatforms()
        {
            foreach (var p in platforms) if (p != null && p.Kind != FigurePlatform.Role.Guide) p.ResetToHome();
            foreach (var p in platforms) if (p != null && p.Kind == FigurePlatform.Role.Guide) p.ResetToHome();
        }

        public FigurePlatform Find(FigurePlatform.Role role)
        {
            foreach (var p in platforms) if (p != null && p.Kind == role) return p;
            return null;
        }

        static FigurePlatform Of(FigurePlatform.Role role) => Instance != null ? Instance.Find(role) : null;
        static FigurePlatform Of(SkeletonView figure) => Instance != null ? Instance.PlatformOf(figure) : null;

        // The platform a figure stands on, null when none
        public FigurePlatform PlatformOf(SkeletonView figure)
        {
            if (figure == null) return null;
            foreach (var p in platforms) if (p != null && p.Figure == figure) return p;
            return null;
        }

        // Whether a figure is shown
        public static bool IsShown(FigurePlatform.Role role) => ShownOn(Of(role));
        public static bool IsShown(SkeletonView figure) => ShownOn(Of(figure));

        public static void SetShown(FigurePlatform.Role role, bool shown) => Show(Of(role), shown);
        public static void SetShown(SkeletonView figure, bool shown) => Show(Of(figure), shown);

        // Puts one figure back to its own size, turn and place over the platforms' ease
        public static void Reset(FigurePlatform.Role role) => Of(role)?.ResetToHome();
        public static void Reset(SkeletonView figure) => Of(figure)?.ResetToHome();

        // Whether a figure stands off its own place, turn or size
        public static bool IsAway(FigurePlatform.Role role) => AwayOn(Of(role));
        public static bool IsAway(SkeletonView figure) => AwayOn(Of(figure));

        public static float SizeOf(FigurePlatform.Role role) => SizeOn(Of(role));
        public static float SizeOf(SkeletonView figure) => SizeOn(Of(figure));

        // The place, turn and size a figure goes back to
        public static PlatformPose HomeOf(FigurePlatform.Role role) => HomeOn(Of(role));
        public static PlatformPose HomeOf(SkeletonView figure) => HomeOn(Of(figure));

        static bool ShownOn(FigurePlatform p) => p == null || p.Shown;

        static void Show(FigurePlatform p, bool shown)
        {
            if (p != null) p.Shown = shown;
        }

        static bool AwayOn(FigurePlatform p) => p != null && p.Away;

        static float SizeOn(FigurePlatform p) => p == null ? 1f : p.Docked && p.Dock != null ? p.Dock.Size : p.Size;

        static PlatformPose HomeOn(FigurePlatform p)
        {
            if (p == null) return new PlatformPose(Vector2.zero, 0f);
            return p.Kind == FigurePlatform.Role.Guide && p.Dock != null ? p.Dock.Pose : p.Home;
        }

        // Forgets this run's layout
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ForgetRun() { remembered.Clear(); byYou.Clear(); }

        public static FigurePlatforms Build(Transform root, SkeletonView learner, SkeletonView ghost, SkeletonView demonstrator, Material template)
        {
            var existing = root != null ? root.GetComponentInChildren<FigurePlatforms>(true) : null;
            if (existing != null) return existing;
            var go = new GameObject("Figure Platforms");
            go.SetActive(false);
            go.transform.SetParent(root, false);
            var group = go.AddComponent<FigurePlatforms>();
            var list = new List<FigurePlatform>();
            FigurePlatform you = null;
            if (demonstrator != null) list.Add(Platform(group, "Platform Demonstrator", demonstrator, FigurePlatform.Role.Demonstrator, null, template));
            if (learner != null) list.Add(you = Platform(group, "Platform You", learner, FigurePlatform.Role.You, null, template));
            if (ghost != null) list.Add(Platform(group, "Platform Guide", ghost, FigurePlatform.Role.Guide, you, template));
            group.platforms = list.ToArray();
            foreach (var p in list) p.Attach(group);
            go.SetActive(true);
            return group;
        }

        static FigurePlatform Platform(FigurePlatforms group, string name, SkeletonView figure, FigurePlatform.Role role, FigurePlatform you, Material template)
        {
            Transform frame = group.transform, f = figure.transform;
            Vector3 at = frame.InverseTransformPoint(f.position);
            Vector3 ahead = frame.InverseTransformDirection(f.forward);
            float yaw = PlatformMath.Heading(new Vector2(ahead.x, ahead.z));
            var pose = new PlatformPose(at.x, at.z, yaw);
            float floorY = at.y;
            var go = new GameObject(name);
            go.transform.SetParent(frame, false);
            go.transform.localPosition = pose.Point(floorY);
            go.transform.localRotation = pose.Rotation;
            var platform = go.AddComponent<FigurePlatform>();
            bool docked = you != null && PlatformMath.Docks(pose.Position, you.Home.Position);
            if (docked)
            {
                pose = you.Home;
                go.transform.SetParent(you.transform, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
            }
            platform.Configure(figure, role, pose, floorY, you, docked, template);
            f.SetParent(go.transform, true);
            f.localPosition = new Vector3(0f, PlatformMath.Height, 0f);
            f.localRotation = Quaternion.identity;
            return platform;
        }

        void Awake()
        {
            Instance = this;
            foreach (var p in platforms) if (p != null) p.Attach(this);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (mousePointer != null) PlatformPointers.Unregister(mousePointer);
        }

        void Start() => RestoreKept();

        // The layout kept for each platform, with its real surface
        public void RestoreKept()
        {
            keptCameras = null;
            bool fromEarlierRun = false;
            foreach (var p in platforms)
            {
                if (p == null) continue;
                if (!remembered.ContainsKey(Key(p)) && Remembering && PlayerPrefs.HasKey(PrefsKey + Key(p))) fromEarlierRun = true;
                string saved = Load(p);
                if (PlatformMath.TryLoad(saved, out var pose, out bool docked))
                {
                    pose.Position = PlatformMath.Clamp(pose.Position, floor);
                    p.Restore(pose, docked);
                    string by = LoadByYou(p);
                    if (by.Length >= 3)
                    {
                        var parts = by.Split(' ');
                        float offset = 0f;
                        if (parts.Length > 2) float.TryParse(parts[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out offset);
                        p.SetByYou(by[0] == '1', by[2] == '1', offset);
                    }
                    else { bool away = !docked && PlatformMath.Away(pose, p.Home); p.SetByYou(away, away); }
                    if (PlatformMath.TryLoadSurface(saved, out float height, out string label)) p.RestoreSurface(height, label);
                }
            }
            if (fromEarlierRun)
            {
                keptCameras = PlayerPrefs.GetString(PrefsKey + SceneKey + CamerasSuffix, "");
                checkUntil = Time.unscaledTime + CameraCheckSeconds;
            }
        }

        public void CheckCameras(ViewsMessage views)
        {
            if (keptCameras == null) return;
            if (views == null)
            {
                if (Time.unscaledTime > checkUntil) keptCameras = null;
                return;
            }
            bool moved = CamerasMoved(keptCameras, views);
            keptCameras = null;
            if (!moved) return;
            Debug.Log("[XRE] Figures: a room camera moved since their places were kept, so they start from their original places.");
            ResetPlatforms();
            ForgetLayout();
        }

        public const string CamerasSuffix = "/room_cameras";

        public static string CameraStamp(ViewsMessage views)
        {
            if (views == null) return "";
            var sb = new System.Text.StringBuilder(views.vr_placement != null && views.vr_placement.stale ? "kinect-moved;" : "kinect;");
            if (views.phones != null)
                foreach (var ph in views.phones)
                    if (ph != null && ph.placed && !string.IsNullOrEmpty(ph.name)) sb.Append(ph.name.Replace(";", ",")).Append(';');
            return sb.ToString();
        }

        public static bool CamerasMoved(string keptStamp, ViewsMessage now)
        {
            if (now == null) return false;
            if (now.vr_placement != null && now.vr_placement.stale) return true;
            if (string.IsNullOrEmpty(keptStamp) || now.phones == null) return false;
            foreach (var name in keptStamp.Split(';'))
            {
                if (string.IsNullOrEmpty(name) || name.StartsWith("kinect", System.StringComparison.Ordinal)) continue;
                foreach (var ph in now.phones)
                    if (ph != null && ph.name == name && !ph.placed) return true;
            }
            return false;
        }

        // The board's frame
        static Transform BoardFrame()
        {
            var cam = Camera.main;
            for (var t = cam != null ? cam.transform.parent : null; t != null; t = t.parent)
                if (t.name == "Camera Offset") return t;
            return null;
        }

        // A layout between the platforms' frame and the board's
        string ToBoard(string text) => Reframe(text, transform, BoardFrame());
        string FromBoard(string text) => Reframe(text, BoardFrame(), transform);

        static string Reframe(string text, Transform from, Transform to)
        {
            if (from == null || to == null || from == to || string.IsNullOrWhiteSpace(text)) return text;
            var parts = text.Trim().Split(' ');
            if (parts.Length < 3 || !PlatformMath.TryLoad(text, out var pose, out _)) return text;
            Vector3 world = from.TransformPoint(new Vector3(pose.Position.x, 0f, pose.Position.y));
            Vector3 forward = from.TransformDirection(Quaternion.Euler(0f, pose.Yaw, 0f) * Vector3.forward);
            Vector3 local = to.InverseTransformPoint(world);
            Vector3 f = to.InverseTransformDirection(forward);
            parts[0] = local.x.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
            parts[1] = local.z.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
            parts[2] = PlatformMath.Heading(new Vector2(f.x, f.z)).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            return string.Join(" ", parts);
        }

        void Update()
        {
            bool wantMouse = mouse && MousePlatformPointer.Wanted && !PcInput.Active;
            if (wantMouse && mousePointer == null) PlatformPointers.Register(mousePointer = new MousePlatformPointer());
            else if (!wantMouse && mousePointer != null)
            {
                PlatformPointers.Unregister(mousePointer);
                mousePointer = null;
            }
            if (keptCameras != null) CheckCameras(CurrentViews);
            if (ArcAtStepStart) WatchStep();
            GuideCaption();
            var all = PlatformPointers.All;
            for (int i = 0; i < all.Count; i++) Step(all[i]);
            gone.Clear();
            foreach (var kv in states)
            {
                bool listed = false;
                for (int i = 0; i < all.Count; i++) if (ReferenceEquals(all[i], kv.Key)) { listed = true; break; }
                if (!listed) gone.Add(kv.Key);
            }
            foreach (var g in gone)
            {
                if (states[g].Holding != null) states[g].Holding.Release(g);
                states.Remove(g);
            }
        }

        // One pointer, one frame
        public void Step(IPlatformPointer pointer)
        {
            if (pointer == null) return;
            if (!states.TryGetValue(pointer, out var s)) states[pointer] = s = new PointerState();
            bool hasRay = pointer.TryGetRay(out Ray ray);
            bool pressed = pointer.Pressed;
            if (s.Holding != null)
            {
                if (pressed && hasRay) s.Holding.Drag(pointer, ray);
                if (!pressed)
                {
                    s.Holding.Release(pointer);
                    s.Holding = null;
                }
                s.Pressed = pressed;
                return;
            }
            FigurePlatform target = null;
            PlatformPart part = PlatformPart.None;
            if (hasRay) target = Nearest(ray, out part);
            if (target != null) target.Hover(part);
            if (pressed && !s.Pressed && target != null && target.Press(pointer, ray, part)) s.Holding = target.Dragging ? target : null;
            s.Pressed = pressed;
        }

        // The platform a ray meets first, and the part
        public FigurePlatform Nearest(Ray ray, out PlatformPart part)
        {
            part = PlatformPart.None;
            FigurePlatform best = null;
            float bestDistance = float.MaxValue;
            foreach (var p in platforms)
            {
                if (p == null || !p.isActiveAndEnabled) continue;
                if (!p.Hit(ray, out var hitPart, out float d)) continue;
                if (hitPart == PlatformPart.GuideTab) d -= 0.05f;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = p;
                    part = hitPart;
                }
            }
            return best;
        }

        // the figures at a step's start

        // A step's launch
        void WatchStep()
        {
            string key = "";
            var flow = HeatScene.Flow;
            try
            {
                if (flow != null && flow.Mode == TrainingMode.Learn && flow.State != TrainingState.Menu && flow.Task != null)
                    key = flow.Task.id + "#" + flow.Step;
            }
            catch (System.Exception) { key = ""; }
            if (key != stepKey)
            {
                stepKey = key;
                var cam = Camera.main;
                if (key.Length > 0 && cam != null) Arrange(cam.transform.position, cam.transform.forward, cam.transform.up);
            }
            FaceBodies();
        }

        // The figures for a step's start, from the trainee's eyes
        public void Arrange(Vector3 eye, Vector3 forward, Vector3 up)
        {
            Vector3 e = transform.InverseTransformPoint(eye), f = transform.InverseTransformDirection(forward);
            Vector2 trainee = new Vector2(e.x, e.z), ahead = new Vector2(f.x, f.z);
            if (ahead.sqrMagnitude < 0.04f)                    // looking straight down
            {
                Vector3 u = transform.InverseTransformDirection(up);
                ahead = new Vector2(u.x, u.z);
            }
            float facing = ahead.sqrMagnitude > 1e-6f ? PlatformMath.Heading(ahead) : 0f;
            StepTrainee = trainee;
            var onArc = new List<FigurePlatform>();
            var kept = new List<(Vector2 at, float radius)>();
            foreach (var role in new[] { FigurePlatform.Role.Demonstrator, FigurePlatform.Role.Guide, FigurePlatform.Role.You })
            {
                var p = Find(role);
                if (p == null || p.Docked) continue;
                if (p.MovedByYou) kept.Add((p.Pose.Position, PlatformMath.RimRadius * p.Size));
                else onArc.Add(p);
            }
            var radii = new List<float>();
            foreach (var p in onArc) radii.Add(PlatformMath.RimRadius * p.Size);
            var poses = PlatformMath.Arc(trainee, facing, radii, kept, floor, ArcDistanceM, ArcSpacingDeg, ArcClearM, ArcNearestM);
            for (int i = 0; i < onArc.Count; i++)
            {
                var p = onArc[i];
                p.PlaceForStep(poses[i], PlatformMath.Wrap(poses[i].Yaw + (p.TurnedByYou ? p.TurnOffset : 0f)));
            }
            foreach (var role in new[] { FigurePlatform.Role.Demonstrator, FigurePlatform.Role.You, FigurePlatform.Role.Guide })
            {
                var p = Find(role);
                if (p == null || p.Docked || !p.MovedByYou) continue;
                p.FaceForStep(PlatformMath.Wrap(PlatformMath.Heading(p.Pose.Position - trainee) + (p.TurnedByYou ? p.TurnOffset : 0f)));
            }
            faceBodyUntil = Time.unscaledTime + FaceBodySeconds;
            Arranged++;
            Debug.Log($"[XRE] Figures for the step: {onArc.Count} on the arc {ArcDistanceM:0.0} m in front of the trainee" +
                      (kept.Count > 0 ? $", {kept.Count} where the trainee put them" : "") + ".");
        }

        void GuideCaption()
        {
            var g = Guide;
            var f = g != null ? g.Figure : null;
            if (f == null) return;
            bool off = !g.Docked && g.FigureShown;
            if (off && !f.CaptionOnGuide)
            {
                var you = You != null ? You.Figure : null;
                if (!f.UseCaptionOf(you)) return;
                f.Title = GuideCaptionTitle;
                f.Subtitle = GuideCaptionLine;
            }
            f.CaptionOnGuide = off;
        }

        // While the step's start plays
        void FaceBodies()
        {
            if (Time.unscaledTime > faceBodyUntil) return;
            var p = Demonstrator;
            var figure = p != null ? p.Figure : null;
            if (p == null || figure == null || p.TurnedByYou || p.Docked || !figure.HasBody || float.IsNaN(figure.SteadyHeading)) return;
            float turn = PlatformMath.BodyFacingTurn(figure.SteadyHeading, TraineeFacing.FrontHeading(figure.Mirror), FaceBodyMinDeg);
            faceBodyUntil = float.NegativeInfinity;
            if (turn == 0f) return;
            p.FaceForStep(PlatformMath.Wrap(p.Pose.Yaw + turn));
            Debug.Log($"[XRE] The demonstrator turned {turn:0} degrees so its recording faces the trainee.");
        }

        static string SceneKey => SceneManager.GetActiveScene().name;

        string Key(FigurePlatform p) => SceneKey + "/" + p.name;

        internal void Remember(FigurePlatform p)
        {
            if (p == null) return;
            string text = PlatformMath.Save(p.Pose, p.Docked) + PlatformMath.SaveSurface(p.Docked ? 0f : p.KeptSurfaceHeight, p.SurfaceLabel);
            remembered[Key(p)] = text;
            string by = (p.MovedByYou ? "1" : "0") + " " + (p.TurnedByYou ? "1" : "0") + " " +
                        p.TurnOffset.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            byYou[Key(p)] = by;
            if (Remembering)
            {
                PlayerPrefs.SetString(PrefsKey + Key(p) + ByYouSuffix, by);
                PlayerPrefs.SetString(PrefsKey + Key(p), ToBoard(text));
                var views = CurrentViews;
                if (views != null) PlayerPrefs.SetString(PrefsKey + SceneKey + CamerasSuffix, CameraStamp(views));
                PlayerPrefs.Save();
            }
        }

        string Load(FigurePlatform p)
        {
            if (remembered.TryGetValue(Key(p), out var text)) return text;
            return Remembering ? FromBoard(PlayerPrefs.GetString(PrefsKey + Key(p), "")) : "";
        }

        string LoadByYou(FigurePlatform p)
        {
            if (byYou.TryGetValue(Key(p), out var by)) return by;
            return Remembering ? PlayerPrefs.GetString(PrefsKey + Key(p) + ByYouSuffix, "") : "";
        }

        // The layout kept for a platform in this run, or empty
        public static string RememberedLayout(FigurePlatform p) =>
            p != null && remembered.TryGetValue(SceneKey + "/" + p.name, out var text) ? text : "";

        // Forgets the layout of the run
        public static void ForgetLayout()
        {
            foreach (var key in remembered.Keys) { PlayerPrefs.DeleteKey(PrefsKey + key); PlayerPrefs.DeleteKey(PrefsKey + key + ByYouSuffix); }
            if (Instance != null)
                foreach (var p in Instance.platforms)
                    if (p != null)
                    {
                        PlayerPrefs.DeleteKey(PrefsKey + SceneKey + "/" + p.name);
                        PlayerPrefs.DeleteKey(PrefsKey + SceneKey + "/" + p.name + ByYouSuffix);
                    }
            PlayerPrefs.DeleteKey(PrefsKey + SceneKey + CamerasSuffix);
            remembered.Clear();
            byYou.Clear();
        }

    }
}
