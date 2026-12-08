using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace XRE.GroupProject
{
    // A low disc under a stage figure that can be dragged, turned and reset; the figure stands on it
    public sealed class FigurePlatform : MonoBehaviour, ISeeThrough
    {
        public enum Role { You, Guide, Demonstrator }

        [SerializeField] SkeletonView figure;
        [SerializeField] Role role;
        [SerializeField] PlatformPose home;
        [SerializeField] float floorY;
        float surfaceY;
        public const float SurfaceReach = 10f;
        public float SurfaceHeight => docked && dock != null ? dock.LiveSurface : LiveSurface;
        float LiveSurface => RealSurfaces.Enabled ? surfaceY : 0f;
        bool surfacesWere;
        public const float CarryLift = 0.10f, NoteSeconds = 8f, KeptTolerance = 0.05f;
        string surfaceLabel = "";               // the surface's label
        RealSurfaces.Surface surface, carryTarget;
        bool surfaceCheck;
        float carryLift;                        // while carried in the real room
        string note, noteTitle;
        float noteUntil = -10f;
        bool noteCaution, hintCaution;
        // Each placing in the real room, for the laptop's bottom bar
        public static event System.Action<FigurePlatform, string> Placed;
        public float KeptSurfaceHeight => docked && dock != null ? dock.KeptSurfaceHeight : surfaceY;
        public string SurfaceLabel => docked && dock != null ? dock.SurfaceLabel : surfaceY > 0f ? surfaceLabel : "";
        // The surface it stands on this run, or null
        public RealSurfaces.Surface SurfaceUnder => docked && dock != null ? dock.SurfaceUnder : surfaceY > 0f && carryLift <= 0f ? surface : null;
        public bool Carried => dragWho != null && dragMoved && carryLift > 0f;
        public string NoteTitle => Time.unscaledTime < noteUntil ? noteTitle ?? "" : "";
        public string NoteLine => Time.unscaledTime < noteUntil ? note ?? "" : "";
        public string Who => role == Role.Demonstrator ? "Demonstrator" : role == Role.Guide ? "Guide" : "Your figure";
        [Tooltip("The guide's platform: the platform it stands on at first and returns to.")]
        [SerializeField] FigurePlatform dock;
        [SerializeField] bool docked;
        [SerializeField] Material template;

        public const float ControlAngle = 65f, TabAngle = 20f, GuideHintOut = 0.22f;
        public const float PlateWidth = 900f, PlateHeight = 408f, HintHeight = 92f, ResetWidth = 320f, ResetHeight = 160f;
        // The size presets' row between the hint and Reset
        public const float PresetTop = 112f, PresetHeight = 120f, PresetSize = 56f, PresetGap = 24f;
        public static readonly float[] PresetWidths = { 220f, 300f, 220f };
        // The size handle
        public const float HandleAngle = 105f, HandlePost = 0.24f, KnobRadius = 0.03f, KnobPick = 0.06f;
        public const float HintSize = 56f, ResetSize = 72f, PlateDistance = 2.9f, PlateScaleMin = 0.55f, PlateScaleMax = 2.2f;
        public const float PlateOut = PlatformMath.RimRadius + 0.10f, PlateLift = 0.02f;
        public const float EaseSeconds = 0.35f, HintLinger = 1.2f, HintPad = 16f;
        // A step's start glides the figures to their places over this long
        public const float StepGlideSeconds = 0.6f;
        float easeSeconds = EaseSeconds;

        public const string MoveHint = "Drag to move", TurnHint = "Drag to turn", TabHint = "Drag to move the guide",
            DockHint = "Let go to put it on you", ResetLabel = "Reset", SizeHandleHint = "Drag up to grow",
            SmallLabel = "Small", LifeSizeLabel = "Life size", LargeLabel = "Large";

        // The size as the hint shows it while it changes
        public static string SizeText(float size) =>
            Mathf.Approximately(size, 1f) ? LifeSizeLabel : size < 1f ? $"{size:0.00} times" : $"{size:0.0} times";

        FigurePlatforms group;
        Transform visual, grabArea, tab, homeMark;
        Renderer discR, rimR, ticksR, outlineDiscR, outlineRimR, tabR, gripR, homeR;
        float opacity = 1f;
        readonly System.Collections.Generic.Dictionary<Renderer, Color> glowing = new System.Collections.Generic.Dictionary<Renderer, Color>();
        Collider discCollider, tabCollider;
        GameObject plate;
        Canvas plateCanvas;
        Image hintPill;
        TMP_Text hintText;
        Button resetButton;
        PlatformInteractable interactable;
        bool built;
        Button[] presetButtons;
        PlateHover plateHover;

        float size = 1f, lift;
        Transform plinth, sizeHandle, knob;
        Renderer plinthR, postR, knobR;
        Collider knobCollider;
        float pressSize, startRise;
        Vector3 pressKnob;
        object stretchA, stretchB;
        float stretchStartSize, stretchStartSpan, stretchStartYaw;
        Vector2 stretchStartLine;
        bool userHidden;

        object dragWho;
        PlatformPart dragPart;
        Vector2 grabOffset, startHit;
        float startYaw, lastPressAt = -10f;
        bool dragMoved, lastPressMoved;
        PlatformPose pressPose;
        bool pressDocked;
        bool easing, easeDocks;
        float easeT;
        PlatformPose easeFrom, easeTo;
        PlatformPart hoverPart;
        int hoverFrame = -10;
        float lastHoverAt = -10f;
        Vector2 controlSide = Vector2.down, tabSide = Vector2.down;
        string shownHint;
        PlatformPart shownPart = (PlatformPart)(-1);

        public SkeletonView Figure => figure;
        public Role Kind => role;
        public PlatformPose Home => home;
        public bool Docked => docked;
        public FigurePlatform Dock => dock;
        public bool Dragging => dragWho != null;
        public PlatformPart DragPart => dragWho != null ? dragPart : PlatformPart.None;
        public bool Easing => easing;
        public PlatformPart HoverPart => dragWho != null ? dragPart : hoverFrame >= Time.frameCount - 1 ? hoverPart : PlatformPart.None;
        public string Hint => shownHint ?? "";
        public bool ControlsShown => plate != null && plate.activeSelf;
        public bool ResetShown => resetButton != null && resetButton.gameObject.activeSelf && ControlsShown;
        public Button ResetButton => resetButton;
        public TMP_Text HintText => hintText;
        public Transform Controls => plate != null ? plate.transform : null;
        public Transform Tab => tab;
        public Transform HomeMark => homeMark;

        public bool MovedByYou { get; private set; }
        public bool TurnedByYou { get; private set; }
        public float TurnOffset { get; private set; }
        internal void SetByYou(bool moved, bool turned, float offset = 0f) { MovedByYou = moved; TurnedByYou = turned; TurnOffset = turned ? offset : 0f; }
        void NoteByYou(PlatformPose before)
        {
            var after = Pose;
            if ((after.Position - before.Position).magnitude > 0.02f) MovedByYou = true;
            if (Mathf.Abs(Mathf.DeltaAngle(after.Yaw, before.Yaw)) > 2f) NoteTurn();
        }

        // Turned by hand
        void NoteTurn()
        {
            TurnedByYou = true;
            TurnOffset = Mathf.DeltaAngle(FacingTrainee(), Pose.Yaw);
        }

        // The heading that faces the trainee from where it stands
        float FacingTrainee()
        {
            Vector2 trainee;
            var cam = Application.isPlaying ? Camera.main : null;
            var fr = Frame;
            if (cam != null && cam.isActiveAndEnabled)
            {
                Vector3 h = fr != null ? fr.InverseTransformPoint(cam.transform.position) : cam.transform.position;
                trainee = new Vector2(h.x, h.z);
            }
            else if (group != null && group.StepTrainee.HasValue) trainee = group.StepTrainee.Value;
            else return home.Yaw;
            Vector2 away = Pose.Position - trainee;
            return away.sqrMagnitude > 1e-4f ? PlatformMath.Heading(away) : home.Yaw;
        }

        internal void PlaceForStep(PlatformPose facing, float yaw)
        {
            if (docked || dragWho != null || stretchA != null) return;
            home = new PlatformPose(facing.Position, facing.Yaw, home.Size);
            easeFrom = Pose;
            easeTo = new PlatformPose(facing.Position, yaw, size);
            easeDocks = false;
            easeT = 0f;
            easeSeconds = StepGlideSeconds;
            easing = true;
            if (!UiFade.Motion || !Application.isPlaying) FinishEase();
        }

        // Turned to a heading for the step, its place kept
        internal void FaceForStep(float yaw)
        {
            if (docked || dragWho != null || stretchA != null) return;
            if (!Away) home = new PlatformPose(home.Position, yaw, home.Size);
            var pose = Pose;
            easeFrom = pose;
            easeTo = new PlatformPose(pose.Position, yaw, pose.Size);
            easeDocks = false;
            easeT = 0f;
            easeSeconds = StepGlideSeconds;
            easing = true;
            if (!UiFade.Motion || !Application.isPlaying) FinishEase();
        }

        public bool FigureShown => figure != null && figure.gameObject.activeSelf;
        public bool DiscShown => FigureShown && !docked && !userHidden;
        public bool TabShown => role == Role.Guide && docked && FigureShown && !userHidden;

        // The size against life size, and the plinth's height under the platform
        public float Size => size;
        public float PlinthLift => lift;
        public bool Stretching => stretchA != null;
        public Transform SizeHandle => sizeHandle;
        public bool SizeHandleShown => sizeHandle != null && sizeHandle.gameObject.activeSelf;
        public bool PresetsShown => presetButtons != null && presetButtons[0].gameObject.activeSelf && ControlsShown;
        public Button[] PresetButtons => presetButtons;
        public int SizeTicks { get; private set; }
        public bool LastTickSnapped { get; private set; }

        public bool Shown
        {
            get => !userHidden;
            set
            {
                userHidden = !value;
                if (figure != null) figure.Hidden = userHidden;
            }
        }
        // Off its place
        public bool Away => role == Role.Guide ? !docked : PlatformMath.Away(Pose, home);

        Transform Frame => group != null ? group.transform : transform.parent;

        public PlatformPose Pose
        {
            get
            {
                var fr = Frame;
                Vector3 p = fr != null ? fr.InverseTransformPoint(transform.position) : transform.position;
                Vector3 f = fr != null ? fr.InverseTransformDirection(transform.forward) : transform.forward;
                return new PlatformPose(p.x, p.z, PlatformMath.Heading(new Vector2(f.x, f.z)), docked ? 1f : size);
            }
            set
            {
                if (docked) return;
                size = PlatformMath.ClampSize(value.Size);
                lift = PlatformMath.PlinthHeight(size);
                var fr = Frame;
                Vector3 p = value.Point(floorY + LiveSurface + carryLift + lift);
                transform.SetPositionAndRotation(fr != null ? fr.TransformPoint(p) : p, (fr != null ? fr.rotation : Quaternion.identity) * value.Rotation);
                transform.localScale = Vector3.one * size;
            }
        }

        float ShownSize => docked && dock != null ? dock.size : size;
        float ShownLift => docked && dock != null ? dock.lift : lift;
        float ShownPlateOut => PlateOut + PlatformMath.RimRadius * Mathf.Max(0f, ShownSize - 1f);
        float TopHeight => floorY + SurfaceHeight + (docked && dock != null ? dock.carryLift : carryLift) + ShownLift + PlatformMath.RimHeight * ShownSize;

        internal void Configure(SkeletonView figure, Role role, PlatformPose home, float floorY, FigurePlatform dock, bool docked, Material template)
        {
            this.figure = figure;
            this.role = role;
            this.home = home;
            this.floorY = floorY;
            this.dock = dock;
            this.docked = docked;
            this.template = template;
        }

        internal void Attach(FigurePlatforms owner) => group = owner;

        void Awake()
        {
            if (group == null) group = GetComponentInParent<FigurePlatforms>();
            if (Application.isPlaying) Build();
        }

        // Where a ray meets this platform, the part it meets and how far along the ray
        public bool Hit(Ray worldRay, out PlatformPart part, out float distance)
        {
            part = PlatformPart.None;
            distance = 0f;
            bool disc = DiscShown, tabShown = TabShown;
            if (!disc && !tabShown) return false;
            UpdateSides();
            if (disc && KnobHit(worldRay, out distance))
            {
                part = PlatformPart.SizeHandle;
                return true;
            }
            Ray ray = ToFrame(worldRay);
            if (!PlatformMath.OnPlane(ray, TopHeight, out var xz, out distance)) return false;
            part = PlatformMath.PartAt((xz - Pose.Position) / ShownSize, disc, tabShown ? tabSide : Vector2.zero);
            return part != PlatformPart.None;
        }

        // Whether a ray passes within KnobPick of the size handle's knob, and how far along it
        bool KnobHit(Ray worldRay, out float distance)
        {
            distance = 0f;
            if (knob == null || !sizeHandle.gameObject.activeSelf) return false;
            Vector3 c = knob.position, w = worldRay.origin - c;
            float b = Vector3.Dot(worldRay.direction, w), cc = w.sqrMagnitude - KnobPick * KnobPick, disc = b * b - cc;
            if (disc < 0f) return false;
            distance = -b - Mathf.Sqrt(disc);
            return distance > 0f && distance <= PlatformMath.MaxRayMetres;
        }

        // The height on a vertical line closest to a ray
        static float RiseOn(Ray worldRay, Vector3 linePoint, float fallback)
        {
            Vector3 u = Vector3.up, d = worldRay.direction, w = worldRay.origin - linePoint;
            float b = Vector3.Dot(d, u), denom = 1f - b * b;
            if (denom < 1e-4f) return fallback;
            float t = (Vector3.Dot(u, w) - b * Vector3.Dot(d, w)) / denom;
            return linePoint.y + t;
        }

        // A pointer is over this platform this frame
        public void Hover(PlatformPart part)
        {
            if (part == PlatformPart.None) return;
            hoverPart = part;
            hoverFrame = Time.frameCount;
            lastHoverAt = Time.unscaledTime;
        }

        // A press starts on the platform
        public bool Press(object who, Ray worldRay, PlatformPart fallback = PlatformPart.Disc)
        {
            if (who == null || (dragWho != null && !ReferenceEquals(dragWho, who))) return false;
            if (RealSurfaces.Frozen && dragWho == null) return false;
            if (!Hit(worldRay, out var part, out _)) part = TabShown ? PlatformPart.GuideTab : DiscShown ? fallback : PlatformPart.None;
            if (part == PlatformPart.None) return false;
            float now = Time.unscaledTime;
            bool second = now - lastPressAt <= PlatformMath.DoublePressSeconds && !lastPressMoved && part != PlatformPart.GuideTab;
            lastPressAt = now;
            Hover(part);
            if (second)
            {
                lastPressAt = -10f;
                ResetToHome();
                return true;
            }
            easing = false;
            dragWho = who;
            dragPart = part;
            dragMoved = false;
            carryTarget = null;
            if (part == PlatformPart.Disc || part == PlatformPart.GuideTab) RealSurfaces.Placing = RealSurfaces.Enabled;
            pressPose = Pose;
            pressDocked = docked;
            pressSize = size;
            pressKnob = knob != null ? knob.position : transform.position;
            startRise = RiseOn(worldRay, pressKnob, 0f);
            Ray ray = ToFrame(worldRay);
            startHit = PlatformMath.OnPlane(ray, TopHeight, out var xz, out _) ? xz : pressPose.Position;
            grabOffset = pressPose.Position - startHit;
            startYaw = pressPose.Yaw;
            return true;
        }

        // The pointer that took the platform moved
        public void Drag(object who, Ray worldRay)
        {
            if (dragWho == null || !ReferenceEquals(dragWho, who)) return;
            if (dragPart == PlatformPart.SizeHandle)
            {
                float next = PlatformMath.Handled(pressSize, RiseOn(worldRay, pressKnob, startRise) - startRise);
                if (!dragMoved && Mathf.Abs(next - pressSize) < 0.005f) return;
                dragMoved = true;
                float before = size;
                Pose = Pose.WithSize(next);
                Tick(before, size);
                return;
            }
            if (dragPart != PlatformPart.Rim && RealSurfaces.Enabled)
            {
                Carry(worldRay);
                return;
            }
            if (dragPart != PlatformPart.Rim && surfaceY > 0f)
            {
                surfaceY = 0f;
                surfaceLabel = "";
                surface = null;
            }
            Ray ray = ToFrame(worldRay);
            if (!PlatformMath.OnPlane(ray, TopHeight, out var xz, out _)) return;
            if (dragPart == PlatformPart.Rim)
            {
                float yaw = PlatformMath.Turned(startYaw, pressPose.Position, startHit, xz);
                if (!dragMoved && Mathf.Abs(Mathf.DeltaAngle(yaw, startYaw)) < 1f) return;
                dragMoved = true;
                Pose = new PlatformPose(Pose.Position, yaw, size);
                return;
            }
            Rect floor = group != null ? group.Floor : new Rect(-100f, -100f, 200f, 200f);
            Vector2 c = PlatformMath.Clamp(PlatformMath.Moved(grabOffset, xz), floor, PlatformMath.RimRadius * size);
            if (!dragMoved && (c - pressPose.Position).magnitude < 0.02f) return;
            if (docked) Undock();
            dragMoved = true;
            Pose = new PlatformPose(c, Pose.Yaw, size);
            SetLanding(null);
        }

        // While a disc is carried in the real room
        void SetLanding(RealSurfaces.Surface surface)
        {
            if (!RealSurfaces.Placing) return;
            var fr = Frame;
            RealSurfaces.Target = surface;
            RealSurfaces.Landing = true;
            RealSurfaces.LandingAt = transform.position;
            RealSurfaces.LandingRadius = PlatformMath.DiscRadius * size * (fr != null ? fr.lossyScale.x : 1f);
            RealSurfaces.CarriedAt = transform.position;
        }

        // The pointer let go
        public void Release(object who)
        {
            if (dragWho == null || !ReferenceEquals(dragWho, who)) return;
            dragWho = null;
            RealSurfaces.Placing = false;
            RealSurfaces.Landing = false;
            RealSurfaces.ControlsKnown = false;
            RealSurfaces.Target = null;
            lastPressMoved = dragMoved;
            bool carried = carryLift > 0f;
            if (!dragMoved) { carryLift = 0f; return; }
            if (carried) Land();
            float before = size;
            if (role == Role.Guide)
            {
                if (dock != null && dragPart != PlatformPart.SizeHandle && PlatformMath.Docks(Pose.Position, dock.Pose.Position)) DockOn();
                else Pose = Pose.WithSize(PlatformMath.SnapSize(size));
            }
            else if (surfaceY <= 0f) Pose = PlatformMath.SnapHome(Pose, home);
            Snapped(before);
            if (!(role == Role.Guide && pressDocked)) NoteByYou(pressPose);
            if (group != null) group.Remember(this);
        }

        // Two hands took the platform
        public bool BeginStretch(object a, object b, Vector3 handA, Vector3 handB)
        {
            if (docked || !DiscShown || a == null || b == null || ReferenceEquals(a, b)) return false;
            dragWho = null;
            easing = false;
            stretchA = a;
            stretchB = b;
            Vector2 la = FrameXZ(handA), lb = FrameXZ(handB);
            stretchStartSpan = (lb - la).magnitude;
            stretchStartLine = lb - la;
            stretchStartSize = size;
            stretchStartYaw = Pose.Yaw;
            return true;
        }

        public void Stretch(Vector3 handA, Vector3 handB)
        {
            if (stretchA == null) return;
            Vector2 la = FrameXZ(handA), lb = FrameXZ(handB);
            float before = size;
            var pose = Pose;
            Pose = new PlatformPose(pose.Position, PlatformMath.Twisted(stretchStartYaw, stretchStartLine, lb - la),
                PlatformMath.Stretched(stretchStartSize, stretchStartSpan, (lb - la).magnitude));
            Tick(before, size);
            lastHoverAt = Time.unscaledTime;
        }

        // A hand let go
        public void EndStretch()
        {
            if (stretchA == null) return;
            stretchA = stretchB = null;
            float before = size;
            Pose = Pose.WithSize(PlatformMath.SnapSize(size));
            if (Mathf.Abs(Mathf.DeltaAngle(Pose.Yaw, stretchStartYaw)) > 2f) NoteTurn();
            Snapped(before);
            if (group != null) group.Remember(this);
        }

        // Eases to a preset size, keeping the place and the turn
        public void SizeTo(float target)
        {
            if (docked) return;
            dragWho = null;
            stretchA = stretchB = null;
            easeFrom = Pose;
            easeTo = Pose.WithSize(PlatformMath.ClampSize(target));
            easeDocks = false;
            easeT = 0f;
            easeSeconds = EaseSeconds;
            easing = true;
            if (!UiFade.Motion || !Application.isPlaying) FinishEase();
        }

        public void SizeBy(float factor)
        {
            if (dragWho != null || stretchA != null || docked || !DiscShown || factor <= 0f || Mathf.Approximately(factor, 1f)) return;
            easing = false;
            float before = size;
            Pose = Pose.WithSize(PlatformMath.SnapSize(PlatformMath.ClampSize(size * factor)));
            Tick(before, size);
            Snapped(before);
            lastHoverAt = Time.unscaledTime;
            if (group != null) group.Remember(this);
        }

        void Tick(float before, float after)
        {
            if (float.IsNaN(PlatformMath.TickCrossed(before, after))) return;
            SizeTicks++;
            LastTickSnapped = false;
        }

        void Snapped(float before)
        {
            if (Mathf.Approximately(before, size) || !Mathf.Approximately(size, PlatformMath.LifeSize)) return;
            SizeTicks++;
            LastTickSnapped = true;
        }

        Vector2 FrameXZ(Vector3 world)
        {
            var fr = Frame;
            Vector3 p = fr != null ? fr.InverseTransformPoint(world) : world;
            return new Vector2(p.x, p.z);
        }

        public void TurnBy(float degrees)
        {
            if (dragWho != null || !DiscShown || Mathf.Abs(degrees) < 1e-3f) return;
            easing = false;
            var pose = Pose;
            Pose = new PlatformPose(pose.Position, PlatformMath.Wrap(pose.Yaw + degrees), pose.Size);
            if (Mathf.Abs(degrees) > 0.5f) NoteTurn();
            lastHoverAt = Time.unscaledTime;
            if (group != null) group.Remember(this);
        }

        public bool WouldDock => role == Role.Guide && !docked && dragWho != null && dock != null && PlatformMath.Docks(Pose.Position, dock.Pose.Position);

        // Back to the original place and turn, in a short eased move
        public void ResetToHome()
        {
            dragWho = null;
            MovedByYou = TurnedByYou = false;
            TurnOffset = 0f;
            surfaceY = 0f;
            surfaceLabel = "";
            surface = null;
            carryLift = 0f;
            surfaceCheck = false;
            stretchA = stretchB = null;
            if (role == Role.Guide)
            {
                if (docked) return;
                if (dock != null) { surfaceY = dock.KeptSurfaceHeight; surfaceLabel = dock.SurfaceLabel; surface = dock.SurfaceUnder; }
                easeTo = dock != null ? dock.Pose : home;
                easeDocks = dock != null;
            }
            else
            {
                easeTo = home;
                easeDocks = false;
            }
            easeFrom = Pose;
            easeT = 0f;
            easeSeconds = EaseSeconds;
            easing = true;
            if (!UiFade.Motion || !Application.isPlaying) FinishEase();
        }

        void FinishEase()
        {
            easing = false;
            if (easeDocks) DockOn();
            else Pose = easeTo;
            if (group != null) group.Remember(this);
        }

        internal void DockOn()
        {
            if (dock == null) return;
            docked = true;
            easing = false;
            size = 1f;
            lift = 0f;
            transform.SetParent(dock.transform, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;
        }

        internal void Undock()
        {
            if (!docked) return;
            var fr = Frame;
            float carried = ShownSize;
            if (dock != null) { surfaceY = dock.KeptSurfaceHeight; surfaceLabel = dock.SurfaceLabel; surface = dock.SurfaceUnder; }
            docked = false;
            transform.SetParent(fr, true);
            Pose = Pose.WithSize(carried);
        }

        // The kept surface of a remembered layout
        public void RestoreSurface(float height, string label)
        {
            if (docked || height <= 0f) return;
            surfaceY = height;
            surfaceLabel = label ?? "";
            surfaceCheck = true;
            Pose = Pose;
        }

        internal void Restore(PlatformPose pose, bool wasDocked)
        {
            if (role == Role.Guide && dock != null)
            {
                if (wasDocked) { DockOn(); return; }
                Undock();
            }
            Pose = pose;
        }

        Ray ToFrame(Ray worldRay)
        {
            var fr = Frame;
            return fr == null ? worldRay : new Ray(fr.InverseTransformPoint(worldRay.origin), fr.InverseTransformDirection(worldRay.direction));
        }

        // The eye that looks at the platforms
        Vector2 Viewer(out Vector3 eyeWorld)
        {
            var cam = Camera.main;
            eyeWorld = cam != null ? cam.transform.position : new Vector3(0f, TrainingRoomLayout.EyeHeight, 0f);
            var fr = Frame;
            Vector3 e = fr != null ? fr.InverseTransformPoint(eyeWorld) : eyeWorld;
            return new Vector2(e.x, e.z);
        }

        public Vector2 ControlDirection
        {
            get
            {
                UpdateSides();
                return controlSide;
            }
        }

        public Vector2 TabDirection
        {
            get
            {
                UpdateSides();
                return tabSide;
            }
        }

        readonly System.Collections.Generic.List<Vector2> others = new System.Collections.Generic.List<Vector2>();

        void UpdateSides()
        {
            Vector2 viewer = Viewer(out _);
            Vector2 centre = Pose.Position;
            others.Clear();
            if (group != null)
                foreach (var p in group.Platforms)
                    if (p != null && p != this && p.DiscShown) others.Add(p.Pose.Position);
            controlSide = PlatformMath.ControlsSide(centre, viewer, ControlAngle, ShownPlateOut, others);
            tabSide = PlatformMath.FromFront(centre, viewer, TabAngle);
            if (role == Role.Guide && docked) controlSide = tabSide;
            else if (lift > 0.001f) controlSide = PlatformMath.FromFront(centre, viewer, 0f);
        }

        void LateUpdate()
        {
            if (!built) return;
            if (surfacesWere != RealSurfaces.Enabled)
            {
                surfacesWere = RealSurfaces.Enabled;
                if (!RealSurfaces.Enabled) carryLift = 0f;
                if (!docked && !easing && (surfaceY > 0f || carryLift > 0f)) Pose = Pose;
            }
            CheckKeptSurface();
            if (Carried) RealSurfaces.CarriedAt = transform.position;
            if (easing)
            {
                easeT += Time.unscaledDeltaTime / Mathf.Max(0.01f, easeSeconds);
                if (role == Role.Guide && easeDocks && dock != null) easeTo = dock.Pose;
                if (easeT >= 1f) FinishEase();
                else Pose = PlatformMath.Ease(easeFrom, easeTo, easeT);
            }
            bool disc = DiscShown, tabShown = TabShown;
            if (visual.gameObject.activeSelf != disc) visual.gameObject.SetActive(disc);
            if (discCollider.enabled != disc) discCollider.enabled = disc;
            bool onPlinth = disc && lift > 0.001f;
            if (plinth.gameObject.activeSelf != onPlinth) plinth.gameObject.SetActive(onPlinth);
            if (onPlinth) plinth.localScale = new Vector3(1f, lift / Mathf.Max(0.01f, size), 1f);
            if (tab != null)
            {
                if (tab.gameObject.activeSelf != tabShown) tab.gameObject.SetActive(tabShown);
                if (tabCollider.enabled != tabShown) tabCollider.enabled = tabShown;
            }
            UpdateSides();
            var fr = Frame;
            Quaternion frameRot = fr != null ? fr.rotation : Quaternion.identity;
            if (tabShown)
            {
                tab.SetPositionAndRotation(transform.position, frameRot * Quaternion.LookRotation(new Vector3(tabSide.x, 0f, tabSide.y), Vector3.up));
            }
            PlatformPart part = HoverPart;
            Paint(part);
            PlaceSizeHandle(disc, part);
            bool away = Away;
            if (homeMark != null)
            {
                bool showHome = disc && role != Role.Guide && (away || (dragWho != null && dragMoved));
                if (homeMark.gameObject.activeSelf != showHome) homeMark.gameObject.SetActive(showHome);
            }
            UpdateControls(disc || tabShown, part, away);
        }

        void Paint(PlatformPart part)
        {
            if (part == shownPart) return;
            shownPart = part;
            bool onDisc = part == PlatformPart.Disc, onRim = part == PlatformPart.Rim, onTab = part == PlatformPart.GuideTab;
            outlineDiscR.enabled = onDisc;
            outlineRimR.enabled = onRim;
            SetColour(knobR, part == PlatformPart.SizeHandle ? UiKit.AccentHover : UiKit.Accent, part == PlatformPart.SizeHandle);
            SetColour(ticksR, onRim ? UiKit.Accent : UiKit.LineStrong, onRim);
            if (tabR != null)
            {
                SetColour(tabR, onTab ? UiKit.AccentSoft : TabColour, false);
                SetColour(gripR, onTab ? UiKit.Accent : UiKit.Muted, onTab);
            }
        }

        void PlaceSizeHandle(bool disc, PlatformPart part)
        {
            bool recent = Time.unscaledTime - lastHoverAt <= HintLinger;
            bool show = disc && (part != PlatformPart.None || recent || dragWho != null || stretchA != null || Away);
            if (sizeHandle.gameObject.activeSelf != show) sizeHandle.gameObject.SetActive(show);
            if (knobCollider.enabled != show) knobCollider.enabled = show;
            if (!show) return;
            Vector2 viewer = Viewer(out _), centre = Pose.Position;
            Vector2 dir = PlatformMath.FromFront(centre, viewer, HandleAngle);
            var fr = Frame;
            Vector3 foot = new Vector3(centre.x + dir.x * PlatformMath.RimRadius * size, floorY + LiveSurface + carryLift + lift + PlatformMath.RimHeight * size, centre.y + dir.y * PlatformMath.RimRadius * size);
            sizeHandle.SetPositionAndRotation(fr != null ? fr.TransformPoint(foot) : foot, fr != null ? fr.rotation : Quaternion.identity);
            sizeHandle.localScale = Vector3.one / Mathf.Max(0.01f, size);
        }

        void UpdateControls(bool platformShown, PlatformPart part, bool away)
        {
            string hint = null;
            if (platformShown)
            {
                hintCaution = false;
                if (WouldDock) hint = DockHint;
                else if (stretchA != null || (dragWho != null && dragPart == PlatformPart.SizeHandle && dragMoved)) hint = SizeText(size);
                else if (Carried)
                {
                    hint = RealSurfaces.Offered ? RealSurfaces.LetGoLine(carryTarget) : RealSurfaces.OnlyFloorLine;
                    hintCaution = !RealSurfaces.Offered;
                }
                else if (dragWho == null)
                {
                    PlatformPart p = part != PlatformPart.None ? part : Time.unscaledTime - lastHoverAt <= HintLinger ? hoverPart : PlatformPart.None;
                    hint = p == PlatformPart.Disc ? (RealSurfaces.Enabled ? RealSurfaces.HoverHint : MoveHint) : p == PlatformPart.Rim ? TurnHint
                        : p == PlatformPart.GuideTab ? TabHint : p == PlatformPart.SizeHandle ? SizeHandleHint : null;
                }
            }
            bool noting = platformShown && dragWho == null && stretchA == null && Time.unscaledTime < noteUntil;
            bool reset = platformShown && away && dragWho == null && stretchA == null && !easing;
            bool presets = platformShown && !docked && dragWho == null && stretchA == null;
            bool pointed = plate.activeSelf && plateHover != null && plateHover.Pointed;
            bool show = hint != null || reset || noting || (pointed && (presets || reset));
            if (plate.activeSelf != show) plate.SetActive(show);
            shownHint = show ? hint : null;
            if (!show) return;
            if (resetButton.gameObject.activeSelf != reset) resetButton.gameObject.SetActive(reset);
            float[] sizes = { PlatformMath.SmallSize, PlatformMath.LifeSize, PlatformMath.LargeSize };
            for (int i = 0; i < presetButtons.Length; i++)
            {
                var b = presetButtons[i];
                if (b.gameObject.activeSelf != presets) b.gameObject.SetActive(presets);
                var variant = Mathf.Abs(size - sizes[i]) < 0.005f ? UiVariant.Chosen : UiVariant.Secondary;
                if (presets && UiKit.VariantOf(b) != variant) UiKit.SetVariant(b, variant);
            }
            ShowNote(noting);
            shownPlates.Add(this);
            bool hasHint = hint != null;
            if (hintPill.gameObject.activeSelf != hasHint) hintPill.gameObject.SetActive(hasHint);
            Color hintColour = hintCaution ? UiKit.Caution : UiKit.Text;
            if (hasHint && hintText.color != hintColour) hintText.color = hintColour;
            if (hasHint && hintText.text != hint)
            {
                hintText.text = hint;
                float w = Mathf.Min(HintMaxWidth, hintText.GetPreferredValues(hint).x + HintPad);
                var rt = hintPill.rectTransform;
                rt.anchoredPosition = new Vector2((PlateWidth - w) / 2f, rt.anchoredPosition.y);
                rt.sizeDelta = new Vector2(w, HintHeight);
            }
            Stack(noting, hasHint, presets, reset);
            DrawOverEverything(plate.transform);
            if (Carried)
            {
                var pr = (RectTransform)plate.transform;
                RealSurfaces.ControlsAt = pr.TransformPoint(pr.rect.center);
                RealSurfaces.ControlsKnown = true;
            }
            var fr = Frame;
            Vector2 at2 = Pose.Position + controlSide * (ShownPlateOut + (role == Role.Guide && docked ? GuideHintOut * ShownSize : 0f));
            Vector3 foot = new Vector3(at2.x, floorY + SurfaceHeight + PlateLift, at2.y);
            Vector3 world = fr != null ? fr.TransformPoint(foot) : foot;
            Viewer(out Vector3 eye);
            Vector3 look = world + Vector3.up * 0.12f - eye;
            float d = look.magnitude;
            float s = Mathf.Clamp(d / PlateDistance, PlateScaleMin, PlateScaleMax) * 0.001f;
            var prt = (RectTransform)plate.transform;
            prt.SetPositionAndRotation(world, look.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(look.normalized, Vector3.up) : Quaternion.identity);
            Vector3 parentScale = prt.parent != null ? prt.parent.lossyScale : Vector3.one;
            prt.localScale = new Vector3(s / Mathf.Max(1e-6f, parentScale.x), s / Mathf.Max(1e-6f, parentScale.y), s / Mathf.Max(1e-6f, parentScale.z));
            if (plateCanvas.worldCamera == null || !plateCanvas.worldCamera.isActiveAndEnabled) plateCanvas.worldCamera = Camera.main;
        }

        static readonly Color TabColour = Color.Lerp(UiKit.Surface3, UiKit.Reference, 0.22f);
        Color DiscColour => role == Role.Guide ? Color.Lerp(UiKit.Surface2, UiKit.Reference, 0.10f) : UiKit.Surface2;

        void Build()
        {
            if (built) return;
            built = true;
            const float R = PlatformMath.DiscRadius, Rim = PlatformMath.RimRadius, H = PlatformMath.Height, RH = PlatformMath.RimHeight;
            visual = Child(transform, "Platform Look");
            discR = Part(visual, "Disc", PlatformMeshes.Disc(R, 0f, H), DiscColour, false, true);
            rimR = Part(visual, "Rim", PlatformMeshes.Ring(R, Rim, 0f, RH), UiKit.Surface3, false, true);
            ticksR = Part(visual, "Ticks", PlatformMeshes.Ticks(R + 0.022f, Rim - 0.012f, RH + 0.0008f, 15f, 0.008f, R + 0.006f), UiKit.LineStrong, false, false);
            Part(visual, "Front Mark", PlatformMeshes.Ticks(R + 0.006f, Rim - 0.006f, RH + 0.0012f, 360f, 0.014f, R + 0.006f), UiKit.Muted, false, false);
            outlineDiscR = Part(visual, "Disc Outline", PlatformMeshes.FlatRing(R - 0.022f, R - 0.004f, H + 0.0012f), UiKit.Accent, true, false);
            outlineRimR = Part(visual, "Rim Outline", PlatformMeshes.FlatRing(Rim - 0.016f, Rim + 0.006f, RH + 0.0016f), UiKit.Accent, true, false);
            outlineDiscR.enabled = outlineRimR.enabled = false;

            plinth = Child(visual, "Plinth");
            plinthR = Part(plinth, "Plinth Column", PlatformMeshes.Disc(Rim, -1f, 0f), UiKit.Surface3, false, true);
            plinth.gameObject.SetActive(false);

            grabArea = Child(transform, "Grab Area");
            sizeHandle = Child(grabArea, "Size Handle");
            postR = Part(sizeHandle, "Post", PlatformMeshes.Disc(0.008f, 0f, HandlePost), UiKit.Muted, false, false);
            knob = Child(sizeHandle, "Knob");
            knob.localPosition = new Vector3(0f, HandlePost, 0f);
            knobR = Part(knob, "Ball", BallMesh(), UiKit.Accent, false, false);
            knobR.transform.localScale = Vector3.one * (2f * KnobRadius);
            var knobSphere = knob.gameObject.AddComponent<SphereCollider>();
            knobSphere.radius = KnobPick;
            knobCollider = knobSphere;
            var discCol = Child(grabArea, "Disc Collider");
            var mc = discCol.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = ColliderDisc();
            discCollider = mc;
            if (role == Role.Guide)
            {
                tab = Child(grabArea, "Guide Tab");
                const float start = Rim - 0.03f;
                tabR = Part(tab, "Tab", PlatformMeshes.Tab(start, PlatformMath.TabLength + 0.03f, PlatformMath.TabWidth, 0f, RH - 0.002f), TabColour, false, true);
                gripR = Part(tab, "Grip", PlatformMeshes.Grip(Rim + PlatformMath.TabLength * 0.5f, 0.11f, 0.034f, 0.010f, RH - 0.001f), UiKit.Muted, false, false);
                var box = tab.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0.02f, Rim + ColliderOut + (PlatformMath.TabLength + 0.01f - ColliderOut) / 2f);
                box.size = new Vector3(PlatformMath.TabWidth, 0.04f, PlatformMath.TabLength + 0.01f - ColliderOut);
                tabCollider = box;
            }
            interactable = grabArea.gameObject.AddComponent<PlatformInteractable>();
            interactable.Platform = this;
            if (tab != null) tab.gameObject.SetActive(false);
            sizeHandle.gameObject.SetActive(false);

            if (role != Role.Guide && group != null)
            {
                homeMark = Child(group.transform, name + " Home");
                homeMark.localPosition = home.Point(floorY);
                homeMark.localRotation = home.Rotation;
                homeR = Part(homeMark, "Dashes", PlatformMeshes.DashedRing(Rim - 0.012f, 0.024f, 0.007f, 28, 0.55f), UiKit.LineStrong, false, false);
                homeMark.gameObject.SetActive(false);
            }
            BuildControls();
            shownPart = (PlatformPart)(-1);
            Paint(PlatformPart.None);
        }

        static Mesh colliderDisc, ballMesh;
        const float ColliderOut = 0.015f;

        static Mesh BallMesh()
        {
            if (ballMesh != null) return ballMesh;
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            g.SetActive(false);
            ballMesh = g.GetComponent<MeshFilter>().sharedMesh;
            if (Application.isPlaying) Destroy(g);
            else DestroyImmediate(g);
            return ballMesh;
        }

        static Mesh ColliderDisc()
        {
            if (colliderDisc != null) return colliderDisc;
            const int n = 32;
            float r = PlatformMath.RimRadius + ColliderOut, h = 0.04f;
            var v = new Vector3[2 * n + 2];
            var t = new System.Collections.Generic.List<int>();
            v[2 * n] = new Vector3(0f, h, 0f);
            v[2 * n + 1] = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                float a = 2f * Mathf.PI * i / n;
                v[i] = new Vector3(Mathf.Sin(a) * r, h, Mathf.Cos(a) * r);
                v[n + i] = new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                t.AddRange(new[] { 2 * n, i, j });                 // top, seen from above
                t.AddRange(new[] { 2 * n + 1, n + j, n + i });     // bottom
                t.AddRange(new[] { i, n + i, n + j, i, n + j, j }); // side
            }
            colliderDisc = new Mesh { name = "Platform Collider", hideFlags = HideFlags.DontSave };
            colliderDisc.vertices = v;
            colliderDisc.SetTriangles(t, 0);
            colliderDisc.RecalculateNormals();
            colliderDisc.RecalculateBounds();
            return colliderDisc;
        }

        Image notePill;
        TMP_Text noteText;
        public const float NoteSize = 44f, NoteMinHeight = 96f, NoteGap = 20f, HintMaxWidth = 1400f;
        public const float StackGap = 24f, EdgeWidth = 2f, NotePad = 18f, NoteSide = 32f, NoteMinWidth = 360f;
        public const int NoteMaxLines = 3;
        float noteHeight;
        public const int PlateSortingOrder = 200;

        // A canvas's graphics and words drawn over the figures and their box
        static readonly System.Collections.Generic.Dictionary<Material, Material> overMaterials = new System.Collections.Generic.Dictionary<Material, Material>();
        static readonly System.Collections.Generic.HashSet<FigurePlatform> shownPlates = new System.Collections.Generic.HashSet<FigurePlatform>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void WatchCanvases()
        {
            shownPlates.Clear();
            Canvas.willRenderCanvases -= OverBeforeDrawing;
            Canvas.willRenderCanvases += OverBeforeDrawing;
        }

        static void OverBeforeDrawing()
        {
            foreach (var p in shownPlates)
                if (p != null && p.plate != null && p.plate.activeInHierarchy) DrawOverEverything(p.plate.transform);
        }

        public static void DrawOverEverything(Transform root)
        {
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(false))
                if (t.havePropertiesChanged) t.ForceMeshUpdate();
            foreach (var g in root.GetComponentsInChildren<Graphic>(true))
            {
                if (g is TMP_SubMeshUI sub)
                {
                    var fm = sub.sharedMaterial;
                    if (fm != null) fm.SetFloat(GuiZTest, (float)CompareFunction.Always);   // the shader reads it unlisted
                    continue;
                }
                if (g is TMP_Text t) { if (t.fontSharedMaterial != null) t.fontSharedMaterial = Over(t.fontSharedMaterial); }
                else g.material = Over(g.material != null ? g.material : Graphic.defaultGraphicMaterial);
            }
        }

        static readonly System.Collections.Generic.HashSet<Material> overCopies = new System.Collections.Generic.HashSet<Material>();
        static readonly int GuiZTest = Shader.PropertyToID("unity_GUIZTestMode");

        static Material Over(Material m)
        {
            if (m == null || overCopies.Contains(m)) return m;
            if (!overMaterials.TryGetValue(m, out var over) || over == null)
            {
                over = new Material(m) { name = m.name + " Over" };
                over.SetFloat(GuiZTest, (float)CompareFunction.Always);
                overMaterials[m] = over;
                overCopies.Add(over);
            }
            return over;
        }

        // Carried in the real room
        void Carry(Ray worldRay)
        {
            var fr = Frame;
            float scale = fr != null ? fr.lossyScale.x : 1f;
            float radius = PlatformMath.RimRadius * size;
            RealSurfaces.Surface on = null;
            Vector3 land;
            if (RealSurfaces.TryHit(worldRay, SurfaceReach, out var hit, out var s))
            {
                var offset = fr != null ? fr.TransformVector(new Vector3(grabOffset.x, 0f, grabOffset.y)) : new Vector3(grabOffset.x, 0f, grabOffset.y);
                land = RealSurfaces.KeepInside(s, hit + offset, radius * scale);
                on = s;
            }
            else
            {
                if (!PlatformMath.OnPlane(ToFrame(worldRay), floorY, out var xz, out _)) return;
                Rect floor = group != null ? group.Floor : new Rect(-100f, -100f, 200f, 200f);
                Vector2 c = PlatformMath.Clamp(PlatformMath.Moved(grabOffset, xz), floor, radius);
                land = fr != null ? fr.TransformPoint(new Vector3(c.x, floorY, c.y)) : new Vector3(c.x, floorY, c.y);
            }
            Vector3 local = fr != null ? fr.InverseTransformPoint(land) : land;
            var at = new Vector2(local.x, local.z);
            if (!dragMoved && (at - pressPose.Position).magnitude < 0.02f) return;
            if (docked) Undock();
            dragMoved = true;
            carryTarget = on;
            surfaceY = on != null ? Mathf.Max(0f, local.y - floorY) : 0f;
            carryLift = CarryLift;
            Pose = new PlatformPose(at, Pose.Yaw, size);
            if (!RealSurfaces.Placing) return;
            RealSurfaces.Target = on;
            RealSurfaces.Landing = true;
            RealSurfaces.LandingAt = land;
            RealSurfaces.LandingRadius = PlatformMath.DiscRadius * size * scale;
            RealSurfaces.CarriedAt = transform.position;
        }

        // Let go after carrying
        void Land()
        {
            carryLift = 0f;
            surface = carryTarget;
            surfaceLabel = carryTarget != null ? carryTarget.Label : "";
            surfaceCheck = false;
            Pose = Pose;
            if (carryTarget != null) Notice(null, RealSurfaces.OnLine(carryTarget), false);
            else if (!RealSurfaces.Offered) Notice(RealSurfaces.OnlyFloorTitle, RealSurfaces.NoSurfaceSteps, true);
            Placed?.Invoke(this, carryTarget != null ? "placed on the " + carryTarget.Name.ToLowerInvariant() : "placed on the floor");
            carryTarget = null;
        }

        public const float ClearMetres = 0.10f;

        public Vector2 ClearOfOthers(Vector2 at)
        {
            if (group == null) return at;
            float mine = PlatformMath.RimRadius * size;
            for (int pass = 0; pass < 3; pass++)
            {
                bool moved = false;
                foreach (var other in group.Platforms)
                {
                    if (other == null || other == this || !other.DiscShown) continue;
                    Vector2 o = other.Pose.Position;
                    float need = mine + PlatformMath.RimRadius * other.Size + ClearMetres;
                    Vector2 d = at - o;
                    float dist = d.magnitude;
                    if (dist >= need - 1e-4f) continue;
                    Vector2 dir = dist > 1e-4f ? d / dist : Vector2.right;
                    at = o + dir * need;
                    moved = true;
                }
                if (!moved) break;
            }
            return PlatformMath.Clamp(at, group.Floor, mine);
        }

        void Notice(string title, string line, bool caution)
        {
            noteTitle = title;
            note = line;
            noteCaution = caution;
            noteUntil = Time.unscaledTime + NoteSeconds;
        }

        public void CheckKeptSurface()
        {
            if (!surfaceCheck || !RealSurfaces.Enabled || RealSurfaces.State == RealSurfaces.ScanState.Unknown
                || RealSurfaces.State == RealSurfaces.ScanState.Loading) return;
            surfaceCheck = false;
            var under = RealSurfaces.Under(transform.position, surfaceY, KeptTolerance);
            if (under != null) { surface = under; surfaceY = under.Above; Pose = Pose; return; }
            string was = surfaceLabel;
            surfaceY = 0f;
            surfaceLabel = "";
            surface = null;
            Pose = new PlatformPose(ClearOfOthers(Pose.Position), Pose.Yaw, size);
            Notice(null, RealSurfaces.GoneLine(was), false);
            Placed?.Invoke(this, "back on the floor");
        }

        // The note above the controls
        void ShowNote(bool show)
        {
            if (notePill == null) return;
            if (notePill.gameObject.activeSelf != show) notePill.gameObject.SetActive(show);
            if (!show) return;
            string key = (noteTitle ?? "") + "|" + (note ?? "") + "|" + noteCaution;
            if (key == shownNote) return;
            shownNote = key;
            bool titled = !string.IsNullOrEmpty(noteTitle);
            string line = note ?? "";
            float widest = Mathf.Max(PlateWidth, hintPill != null && hintPill.gameObject.activeSelf ? hintPill.rectTransform.sizeDelta.x : PlateWidth);
            widest = Mathf.Min(HintMaxWidth, widest) - 2f * NoteSide;
            float inner;
            if (!titled && line.Contains(": "))
            {
                int at = line.IndexOf(": ", System.StringComparison.Ordinal);
                line = line.Substring(0, at + 1) + "\n" + line.Substring(at + 2);
                inner = Mathf.Min(widest, noteText.GetPreferredValues(line, 4000f, 0f).x + 4f);
            }
            else inner = BalancedWidth(noteText, line, widest);
            string text = titled
                ? $"<color=#{ColorUtility.ToHtmlStringRGB(noteCaution ? UiKit.Caution : UiKit.Text)}><b>{noteTitle}</b></color>\n{line}"
                : line;
            noteText.text = text;
            noteText.color = titled ? UiKit.Muted : noteCaution ? UiKit.Caution : UiKit.Text;
            float w = Mathf.Max(NoteMinWidth, inner + 2f * NoteSide);
            float h = Mathf.Max(NoteMinHeight, noteText.GetPreferredValues(text, inner, 0f).y + 2f * NotePad + 4f);
            noteHeight = h;
            var rt = notePill.rectTransform;
            rt.anchoredPosition = new Vector2((PlateWidth - w) / 2f, rt.anchoredPosition.y);
            rt.sizeDelta = new Vector2(w, h);
        }

        string shownNote;

        // The narrowest width that keeps the words on as few lines as the widest allows
        public static float BalancedWidth(TMP_Text t, string words, float widest)
        {
            float one = t.GetPreferredValues("Ag", 4000f, 0f).y;
            int Lines(float width) => Mathf.Max(1, Mathf.RoundToInt(t.GetPreferredValues(words, width, 0f).y / Mathf.Max(1f, one)));
            int n = Lines(widest);
            if (n > NoteMaxLines) return widest;
            float lo = Mathf.Min(widest, 200f), hi = widest;
            for (int i = 0; i < 14; i++)
            {
                float mid = (lo + hi) / 2f;
                if (Lines(mid) <= n) hi = mid; else lo = mid;
            }
            return Mathf.Min(widest, hi + 4f);
        }

        // Top down from their real heights, StackGap apart
        void Stack(bool noteShown, bool hintShown, bool presetsShown, bool resetShown)
        {
            float y = 0f;
            void Top(RectTransform r) => r.anchoredPosition = new Vector2(r.anchoredPosition.x, -y);
            if (noteShown) { Top(notePill.rectTransform); y += noteHeight + StackGap; }
            if (hintShown) { Top(hintPill.rectTransform); y += HintHeight + StackGap; }
            if (presetsShown)
            {
                foreach (var b in presetButtons) Top((RectTransform)b.transform);
                y += PresetHeight + StackGap;
            }
            if (resetShown) { Top((RectTransform)resetButton.transform); y += ResetHeight + StackGap; }
            var prt = (RectTransform)plate.transform;
            float height = Mathf.Max(1f, y - StackGap);
            if (!Mathf.Approximately(prt.sizeDelta.y, height)) prt.sizeDelta = new Vector2(PlateWidth, height);
        }

        // A pill with a 1 px edge in the stronger line colour, as the menu's chips have
        public static void Edge(Image pill, float radius)
        {
            var fill = UiKit.Block(pill.transform, "Fill", Vector2.zero, pill.rectTransform.sizeDelta, pill.color, Mathf.Max(0f, radius - EdgeWidth));
            UiKit.InsetIn(fill.rectTransform, EdgeWidth);
            fill.transform.SetAsFirstSibling();
            pill.color = UiKit.LineStrong;
        }

        void BuildControls()
        {
            plate = new GameObject(name + " Controls", typeof(RectTransform));
            plate.SetActive(false);
            plate.transform.SetParent(transform, false);
            plateCanvas = plate.AddComponent<Canvas>();
            plateCanvas.renderMode = RenderMode.WorldSpace;
            plateCanvas.vertexColorAlwaysGammaSpace = true;
            plate.AddComponent<GraphicRaycaster>();
            plate.AddComponent<TrackedDeviceGraphicRaycaster>();
            var rt = (RectTransform)plate.transform;
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(PlateWidth, PlateHeight);
            rt.localScale = Vector3.one * 0.001f;
            hintPill = UiKit.Block(rt, "Hint", Vector2.zero, new Vector2(PlateWidth, HintHeight), UiKit.Surface, HintHeight / 2f);
            hintText = UiKit.OneLine(hintPill.transform, "Text", "", Vector2.zero, new Vector2(PlateWidth, HintHeight), HintSize, UiKit.Text, false,
                TextAlignmentOptions.Center);
            UiKit.Fill(hintText.rectTransform);
            hintText.margin = new Vector4(24f, 0f, 24f, 0f);
            Edge(hintPill, HintHeight / 2f);
            notePill = UiKit.Block(rt, "Note", new Vector2(0f, -NoteGap - NoteMinHeight), new Vector2(PlateWidth, NoteMinHeight), UiKit.Surface, 28f);
            noteText = UiKit.OneLine(notePill.transform, "Text", "", Vector2.zero, new Vector2(PlateWidth, NoteMinHeight), NoteSize, UiKit.Text, false,
                TextAlignmentOptions.Center);
            UiKit.Fill(noteText.rectTransform);
            noteText.margin = new Vector4(0f, 0f, 0f, 0f);
            noteText.rectTransform.offsetMin = new Vector2(NoteSide, NotePad);
            noteText.rectTransform.offsetMax = new Vector2(-NoteSide, -NotePad);
            noteText.textWrappingMode = TextWrappingModes.Normal;
            noteText.overflowMode = TextOverflowModes.Overflow;
            notePill.gameObject.SetActive(false);
            Edge(notePill, 28f);
            resetButton = UiKit.Button(rt, "Reset", ResetLabel, new Vector2((PlateWidth - ResetWidth) / 2f, PlateHeight - ResetHeight),
                new Vector2(ResetWidth, ResetHeight), UiVariant.Secondary, ResetToHome, ResetSize, 40f);
            string[] labels = { SmallLabel, LifeSizeLabel, LargeLabel };
            float[] sizes = { PlatformMath.SmallSize, PlatformMath.LifeSize, PlatformMath.LargeSize };
            presetButtons = new Button[3];
            float row = PresetGap * (PresetWidths.Length - 1);
            foreach (float w in PresetWidths) row += w;
            float x = (PlateWidth - row) / 2f;
            for (int i = 0; i < 3; i++)
            {
                float target = sizes[i];
                presetButtons[i] = UiKit.Button(rt, labels[i], labels[i], new Vector2(x, PresetTop), new Vector2(PresetWidths[i], PresetHeight),
                    UiVariant.Secondary, () => SizeTo(target), PresetSize, 32f);
                x += PresetWidths[i] + PresetGap;
            }
            plateHover = plate.AddComponent<PlateHover>();
            plateCanvas.worldCamera = Camera.main;
            plateCanvas.sortingOrder = PlateSortingOrder;
            DrawOverEverything(plate.transform);
            plate.SetActive(false);
        }

        // The size buttons
        public bool ControlsPointed => plateHover != null && plateHover.Pointed;

        static Transform Child(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        Renderer Part(Transform parent, string name, Mesh mesh, Color colour, bool glow, bool receiveShadows)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = NewMaterial(name);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = receiveShadows;
            SetColour(r, colour, glow);
            return r;
        }

        Material NewMaterial(string name)
        {
            Material m;
            if (template != null) m = new Material(template);
            else
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                m = new Material(shader != null ? shader : Shader.Find("Standard"));
            }
            m.name = "Platform " + name;
            m.enableInstancing = false;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.25f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            return m;
        }

        // A part's colour
        void SetColour(Renderer r, Color c, bool glow)
        {
            if (r == null) return;
            var m = r.sharedMaterial;
            if (m == null) return;
            if (glow) glowing[r] = c;
            else glowing.Remove(r);
            c.a = opacity;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_EmissionColor"))
            {
                if (glow && opacity >= 0.999f)
                {
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    m.SetColor("_EmissionColor", c * 0.75f);
                }
                else
                {
                    m.DisableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", Color.black);
                }
            }
        }

        public void SetOpacity(float value)
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(value, opacity)) return;
            opacity = value;
            bool fade = opacity < 0.999f;
            foreach (var r in new[] { discR, rimR, ticksR, outlineDiscR, outlineRimR, tabR, gripR, homeR })
            {
                if (r == null || r.sharedMaterial == null) continue;
                var m = r.sharedMaterial;
                bool canFade = Transparent(m, fade);
                if (fade && m.HasProperty("_EmissionColor"))
                {
                    m.DisableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", Color.black);
                }
                else if (!fade && glowing.TryGetValue(r, out var shine) && m.HasProperty("_EmissionColor"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", shine * 0.75f);
                }
                if (m.HasProperty("_BaseColor")) { var c = m.GetColor("_BaseColor"); c.a = opacity; m.SetColor("_BaseColor", c); }
                if (m.HasProperty("_Color")) { var c = m.GetColor("_Color"); c.a = opacity; m.SetColor("_Color", c); }
                r.forceRenderingOff = !canFade && opacity < 0.65f;
            }
        }

        // Switches a Universal Render Pipeline Lit material between opaque and alpha-blended
        static bool Transparent(Material m, bool on)
        {
            if (!m.HasProperty("_Surface")) return false;
            if (on == m.GetFloat("_Surface") > 0.5f) return true;
            m.SetFloat("_Surface", on ? 1f : 0f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", on ? "Transparent" : "Opaque");
            m.SetFloat("_SrcBlend", (float)(on ? BlendMode.SrcAlpha : BlendMode.One));
            m.SetFloat("_DstBlend", (float)(on ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)(on ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            m.SetFloat("_ZWrite", on ? 0f : 1f);
            if (on) m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            else m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = on ? (int)RenderQueue.Transparent : -1;
            return true;
        }

        void OnDestroy()
        {
            if (homeMark != null) Destroy(homeMark.gameObject);
        }
    }
}
