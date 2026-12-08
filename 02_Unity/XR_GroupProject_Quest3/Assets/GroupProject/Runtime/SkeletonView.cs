using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace XRE.GroupProject
{
    // Shows one body as a heat-painted avatar or joint spheres and bones, and computes angles and heat
    public sealed class SkeletonView : MonoBehaviour, ISeeThrough
    {
        public enum SourceKind { Kinect, Demo, Playback }

        [SerializeField] SourceKind source = SourceKind.Kinect;
        [Tooltip("Show the body like a reflection, so the person's right hand appears on the viewer's right.")]
        [SerializeField] bool mirror = true;
        [SerializeField] bool smooth = true;
        [Tooltip("A see-through reference body: no markers and no caption.")]
        [SerializeField] bool ghost;
        [SerializeField] Material material;
        [SerializeField] TMP_Text caption;
        [SerializeField] string title = "You";
        [SerializeField] float jointRadius = 0.035f;
        [SerializeField] float boneRadius = 0.016f;
        [SerializeField] AvatarDriver avatar;
        [Tooltip("Stand the figure on its feet (the middle of the ankles) rather than centre it on the spine base, so the " +
                 "feet stay put while the hips move (the demonstrator, whose carton stands in front of its feet).")]
        [SerializeField] bool anchorAtFeet;

        const double FreshSeconds = 1.0;
        const float SmoothAlpha = 0.45f;
        public const float CaptionHeight = 2.05f, CaptionTitleSize = 90f, CaptionSubtitleSize = 60f, StandEyeHeight = 1.6f;
        static readonly Vector2 CaptionSize = new Vector2(1400f, 260f);
        static string mutedHex;

        IBodySource body;
        readonly BodySample sample = new BodySample();
        readonly SkeletonStabilizer stabilizer = new SkeletonStabilizer();
        readonly Vector3[] stable = new Vector3[KJ.Count];
        readonly Vector3[] smoothed = new Vector3[KJ.Count];
        readonly Vector3[] viewP = new Vector3[KJ.Count];
        readonly JointQuality[] quality = new JointQuality[KJ.Count];
        readonly Band[] bands = new Band[KJ.Count];
        readonly HeatModel heat = new HeatModel();
        readonly GuideHeading guideHeading = new GuideHeading();
        readonly TraineeFacing facing = new TraineeFacing();
        float steadyHeading = float.NaN;
        int facingVersion, seenFacingVersion = -1;
        bool seeThrough;
        bool hidden, markersFaded;
        readonly System.Collections.Generic.List<Renderer> drawn = new System.Collections.Generic.List<Renderer>();
        readonly System.Collections.Generic.List<Renderer> drawnAvatar = new System.Collections.Generic.List<Renderer>();
        AvatarHeatmap.Look? lookBeforeSeeThrough;
        AvatarHeatmap heatmap;
        ulong smoothedId;
        bool hasSmoothed;
        double lastFrameAt = double.NegativeInfinity, lastProcessAt = double.NegativeInfinity, lastTickAt = double.NegativeInfinity;
        bool logged, loggedHasBody;
        string loggedSource;
        string subtitle = "", captionTitle, captionSubtitle;
        bool captionStyled;
        Transform captionRoot, standMark;
        Canvas captionCanvas;
        bool standSearched;
        bool captionLaidOut;
        Vector3 captionScale;
        Transform figure;
        Transform[] joints, bones;
        Renderer[] jointRenderers, boneRenderers;
        MaterialPropertyBlock block;

        public BodyAngles Angles { get; } = new BodyAngles();
        public BodySample RawSample => sample;
        public event System.Action<BodySample, double> FrameArrived;
        public bool HasBody { get; private set; }
        public SourceKind Source => source;
        public bool IsSynthetic => body != null && body.IsSynthetic;
        public string SourceStatus => body == null ? "No source" : body.Status;
        public bool UsingFusedBody => body is LiveBodySource live && live.UsingFused;
        public string StandGuidance => source != SourceKind.Kinect ? "" : StandSpot.Guidance(HasBody, sample.Positions[KJ.SpineBase]);
        public int JointsSeen { get; private set; }
        public int JointsHeld { get; private set; }
        public AvatarDriver Avatar => avatar;
        public HeatModel Heat => heat;
        public AvatarHeatmap Heatmap => heatmap;
        public string Title { get => title; set => title = value; }
        public string Subtitle { get => subtitle; set => subtitle = value ?? ""; }
        public TMP_Text Caption => caption;
        // The caption's own canvas under this figure
        public Transform CaptionRoot => captionRoot;
        public bool CaptionShown { get; private set; }
        public bool CaptionOnGuide { get; set; }

        // Gives this figure a caption like another's when it has none
        public bool UseCaptionOf(SkeletonView other)
        {
            if (caption != null) return true;
            if (other == null || other.caption == null) return false;
            var canvas = other.caption.GetComponentInParent<Canvas>(true);
            var source = canvas != null && canvas.transform.parent == other.transform ? canvas.gameObject : other.caption.gameObject;
            var copy = Instantiate(source, transform, false);
            copy.name = source.name;
            caption = copy.GetComponentInChildren<TMP_Text>(true);
            captionStyled = false;
            captionTitle = captionSubtitle = null;
            return caption != null;
        }
        public bool Mirror => mirror;
        public bool AnchorAtFeet { get => anchorAtFeet; set => anchorAtFeet = value; }
        // Joint position as the figure shows it
        public Vector3 ViewPosition(int joint) => viewP[joint];
        // Joint position in Kinect space after the stabiliser, matching JointState
        public Vector3 SteadyPosition(int joint) => stable[joint];
        public JointQuality JointState(int joint) => quality[joint];
        public IBodySource Playback => source == SourceKind.Playback ? body : null;
        public float SteadyHeading => steadyHeading;
        // A guide turns to face the way the trainee faces
        public bool FacesTrainee { get; set; } = true;
        public SkeletonView FaceLike { get; set; }
        public float GuideTurn => guideHeading.Degrees;
        public float FacingTurn => facing.Degrees;
        // Takes the trainee's body heading over the next frames as facing the training
        public void FaceTrainingNow() => facing.Capture(Time.unscaledTime);
        // Counts the trainee's facing turns taken
        public int FacingVersion => facingVersion;
        public bool SeeThrough => seeThrough;

        public bool Hidden
        {
            get => hidden;
            set
            {
                if (hidden == value) return;
                hidden = value;
                ApplyDrawing();
            }
        }

        // Every renderer of the figure draws unless the figure is hidden
        void ApplyDrawing()
        {
            drawn.Clear();
            GetComponentsInChildren(true, drawn);
            foreach (var r in drawn) if (r != null) r.forceRenderingOff = hidden;
            if (avatar != null && !avatar.transform.IsChildOf(transform))
            {
                drawnAvatar.Clear();
                avatar.GetComponentsInChildren(true, drawnAvatar);
                foreach (var r in drawnAvatar) if (r != null) r.forceRenderingOff = hidden;
            }
            if (!hidden && markersFaded && figure != null)
                foreach (var r in figure.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
        }

        // The work cell turns see-through while the head is near it
        public void SetOpacity(float opacity)
        {
            if (ghost) return;
            bool faded = opacity < 0.999f;
            if (faded != seeThrough)
            {
                seeThrough = faded;
                if (heatmap != null)
                {
                    if (faded)
                    {
                        lookBeforeSeeThrough = heatmap.Override;
                        heatmap.Override = AvatarHeatmap.Look.Ghost;
                    }
                    else heatmap.Override = lookBeforeSeeThrough;
                }
            }
            if (figure != null)
            {
                markersFaded = opacity < 0.65f;
                if (!hidden) foreach (var r in figure.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = markersFaded;
            }
        }

        public void SetSource(SourceKind kind)
        {
            if (body != null && kind == source) return;
            if (kind == SourceKind.Playback) return;   // use SetPlayback
            Use(kind == SourceKind.Kinect ? new LiveBodySource() : (IBodySource)new DemoBodySource(), kind);
        }

        public void ReloadLive()
        {
            if (source != SourceKind.Kinect || body == null) return;
            body.Dispose();
            body = null;
            Use(new LiveBodySource(), SourceKind.Kinect);
        }

        // Plays recorded frames, for a demonstration step or the ghost
        public void SetPlayback(IBodySource playback) => Use(playback, SourceKind.Playback);

        void Use(IBodySource next, SourceKind kind)
        {
            if (body != null && body != next) body.Dispose();
            body = next;
            source = kind;
            hasSmoothed = false;
            guideHeading.Reset();
            steadyHeading = float.NaN;
            lastFrameAt = double.NegativeInfinity;
            HasBody = false;
        }

        void OnEnable()
        {
            if (body == null) SetSource(source == SourceKind.Playback ? SourceKind.Demo : source);
            if (figure == null) BuildFigure();
            if (avatar != null && heatmap == null)
                heatmap = AvatarHeatmap.Attach(avatar.gameObject, this, mirror, ghost ? AvatarHeatmap.Role.Ghost : AvatarHeatmap.Role.Figure);
            RoomAligner.Recentred += OnRecentred;
        }

        void OnDisable() => RoomAligner.Recentred -= OnRecentred;

        // Each recentre turns the training to where the person looks
        void OnRecentred()
        {
            if (IsTrainee) facing.Capture(Time.unscaledTime);
        }

        void OnDestroy()
        {
            body?.Dispose();
            body = null;
        }

        void Update() => Tick(Time.unscaledTimeAsDouble);

        public void Tick(double now)
        {
            if (body == null) SetSource(SourceKind.Demo);
            if (body.Poll(sample, now) && sample.HasBody)
            {
                if (source == SourceKind.Kinect && !UsingFusedBody && !ghost && CameraFusion.Instance != null) CameraFusion.Instance.Exchange(sample);
                EnsureAvatar();
                Process(now);
                lastFrameAt = now;
                FrameArrived?.Invoke(sample, now);
            }
            HasBody = now - lastFrameAt < FreshSeconds;
            float dt = double.IsNegativeInfinity(lastTickAt) || now < lastTickAt ? 0f : (float)System.Math.Min(0.5, now - lastTickAt);
            lastTickAt = now;
            if (!ghost)
            {
                if (HasBody) heat.Update(Angles, HeatScene.Holding(this), HeatScene.GuideFor(this), now, dt);
                else heat.Rest(dt);
            }
            if (figure != null && figure.gameObject.activeSelf != HasBody) figure.gameObject.SetActive(HasBody);
            if (avatar != null && !HasBody && avatar.gameObject.activeSelf) avatar.gameObject.SetActive(false);
            if (hidden) ApplyDrawing();
            UpdateCaption();
            if (ghost) return;
            string status = SourceStatus;
            if (!logged || HasBody != loggedHasBody || !string.Equals(status, loggedSource))
            {
                logged = true;
                loggedHasBody = HasBody;
                loggedSource = status;
                Debug.Log($"[XRE] {name}: {(HasBody ? "person tracked, " : "no person, ")}{status}");
            }
        }

        // The avatar waits in its rest pose, switched off, until the first body arrives
        void EnsureAvatar()
        {
            if (avatar == null) return;
            if (!avatar.gameObject.activeSelf) avatar.gameObject.SetActive(true);
            if (!avatar.Ready) avatar.Init(transform);
        }

        public Band TrackingBand =>
            source != SourceKind.Kinect ? Band.Neutral
            : HasBody ? (JointsSeen >= 15 ? Band.Good : Band.Warn)
            : SourceStatus.StartsWith("Kinect streaming") || SourceStatus.StartsWith("Starting") || SourceStatus.StartsWith("Kinect connected") ? Band.Warn
            : Band.Bad;

        public string TrackingSummary =>
            source == SourceKind.Demo ? "Reference motion in place of your body"
            : source == SourceKind.Playback ? "Recorded motion"
            : HasBody ? (UsingFusedBody ? SourceStatus : "Kinect") + $": person tracked, {JointsSeen} of {KJ.MainJoints} joints seen"
                + (JointsHeld > 0 ? $", {JointsHeld} held" : "") + "."
            : SourceStatus == "Kinect streaming" ? "Kinect: no person in view."
            : "Kinect: " + SourceStatus;

        public const string WaitingCaption = "Waiting for your body";

        void UpdateCaption()
        {
            if (caption == null) return;
            StyleCaption();
            bool show = (!ghost || CaptionOnGuide) && !hidden && HasBody && !string.IsNullOrEmpty(title);
            if (show)
            {
                FaceStand();
                KeepCaptionReadable();
                if (!ReferenceEquals(title, captionTitle) || !ReferenceEquals(subtitle, captionSubtitle))
                {
                    captionTitle = title;
                    captionSubtitle = subtitle;
                    caption.text = CaptionText(title, subtitle);
                }
                var eye = Camera.main;
                if (captionRoot != null && eye != null && Vector3.Dot(eye.transform.position - captionRoot.position, captionRoot.forward) > 0f)
                    show = false;
            }
            CaptionShown = show;
            if (captionCanvas != null)
            {
                if (captionCanvas.enabled != show) captionCanvas.enabled = show;
                if (!caption.enabled) caption.enabled = true;
            }
            else if (caption.enabled != show) caption.enabled = show;
        }

        // The caption text
        public static string CaptionText(string title, string subtitle)
        {
            if (string.IsNullOrEmpty(subtitle)) return title ?? "";
            if (mutedHex == null) mutedHex = ColorUtility.ToHtmlStringRGB(UiKit.Muted);
            return $"{title}\n<size={CaptionSubtitleSize:0}><color=#{mutedHex}>{subtitle}</color></size>";
        }

        void StyleCaption()
        {
            if (captionStyled) return;
            captionStyled = true;
            var canvas = caption.GetComponentInParent<Canvas>(true);
            if (canvas != null && canvas.transform.parent == transform)
            {
                captionCanvas = canvas;
                captionRoot = canvas.transform;
            }
            var font = UiKit.Font;
            if (font != null && caption.font != font) caption.font = font;
            caption.richText = true;
            caption.raycastTarget = false;
            bool onPlate = captionRoot == null || caption.transform.parent != captionRoot;
            if (!onPlate)
            {
                caption.fontSize = CaptionTitleSize;
                caption.color = UiKit.Text;
                caption.alignment = TextAlignmentOptions.Center;
                caption.textWrappingMode = TextWrappingModes.NoWrap;
                caption.overflowMode = TextOverflowModes.Overflow;
                var rt = caption.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                if (captionRoot is RectTransform canvasT)
                {
                    canvasT.pivot = new Vector2(0.5f, 0.5f);
                    canvasT.sizeDelta = CaptionSize;
                    canvasT.localPosition = new Vector3(0f, CaptionHeight, 0f);
                    captionScale = canvasT.localScale;
                    captionLaidOut = true;
                }
            }
            var m = caption.fontMaterial;
            if (m != null && m.HasProperty("_CullMode")) m.SetFloat("_CullMode", (float)CullMode.Back);
        }

        void KeepCaptionReadable()
        {
            if (!captionLaidOut || captionRoot == null) return;
            float s = transform.lossyScale.y;
            float k = s > 1e-3f && s < 1f ? 1f / s : 1f;
            const float headTop = 1.8f;
            captionRoot.localScale = captionScale * k;
            captionRoot.localPosition = new Vector3(0f, headTop + (CaptionHeight - headTop) * k, 0f);
        }

        void FaceStand()
        {
            if (captionRoot == null) return;
            if (!standSearched)
            {
                standSearched = true;
                var mark = GameObject.Find("Stand Mark");
                standMark = mark != null ? mark.transform : null;
            }
            Vector3 up = transform.up;
            Vector3 floor = standMark != null ? standMark.position : transform.parent != null ? transform.parent.position : Vector3.zero;
            var head = Camera.main;
            Vector3 eye = head != null && head.isActiveAndEnabled ? head.transform.position : floor + up * StandEyeHeight;
            Vector3 away = Vector3.ProjectOnPlane(captionRoot.position - eye, up);
            if (away.sqrMagnitude > 1e-4f) captionRoot.rotation = Quaternion.LookRotation(away.normalized, up);
        }

        void Process(double now)
        {
            float dt = double.IsNegativeInfinity(lastProcessAt) ? 1f / 30f : (float)System.Math.Min(0.5, now - lastProcessAt);
            lastProcessAt = now;
            var ground = new Ground(sample.Floor, sample.Positions);
            stabilizer.Update(sample.BodyId, sample.Positions, sample.States, ground.Up, now, stable, quality);
            Vector3[] P = stable;
            if (smooth)
            {
                if (!hasSmoothed || smoothedId != sample.BodyId)
                {
                    System.Array.Copy(stable, smoothed, KJ.Count);
                    smoothedId = sample.BodyId;
                    hasSmoothed = true;
                }
                else
                {
                    for (int k = 0; k < KJ.Count; k++) smoothed[k] += (stable[k] - smoothed[k]) * (quality[k] == JointQuality.Ok ? SmoothAlpha : 0.2f);
                }
                P = smoothed;
            }
            ground = new Ground(sample.Floor, P);
            JointAngles.Compute(P, quality, ground.Up, Angles);
            JointAngles.JointBands(Angles, bands);

            int seen = 0, held = 0;
            for (int k = 0; k < KJ.MainJoints; k++)
            {
                if (quality[k] == JointQuality.Ok) seen++;
                else if (quality[k] == JointQuality.Held) held++;
            }
            JointsSeen = seen;
            JointsHeld = held;
            if (figure != null) Place(P, ground, dt);
        }

        // Kinect space to this object's local space
        void Place(Vector3[] P, Ground g, float dt)
        {
            Vector3 ez = Vec.Norm(Vec.Reject(Vector3.forward, g.Up));
            Vector3 ex = Vec.Norm(Vec.Reject(Vec.Reject(Vector3.right, g.Up), ez));
            bool feet = anchorAtFeet && quality[KJ.AnkleLeft] != JointQuality.Lost && quality[KJ.AnkleRight] != JointQuality.Lost;
            Vector3 origin = feet ? (P[KJ.AnkleLeft] + P[KJ.AnkleRight]) * 0.5f : P[KJ.SpineBase];
            for (int k = 0; k < KJ.Count; k++)
            {
                Vector3 q = P[k] - origin;
                float x = Vector3.Dot(q, ex);
                viewP[k] = new Vector3(mirror ? x : -x, g.Height(P[k]), Vector3.Dot(q, ez));
            }
            float heading = GuideHeading.Of(viewP, quality);
            if (ghost) TurnToTrainee(heading, dt);
            else
            {
                float jump = 0f;
                if (IsTrainee)
                {
                    float was = facing.Degrees;
                    float turn = facing.Step(heading, TraineeFacing.FrontHeading(mirror), Time.unscaledTime);
                    if (turn != was)
                    {
                        jump = Mathf.DeltaAngle(was, turn);
                        facingVersion++;
                    }
                    if (turn != 0f)
                    {
                        GuideHeading.Turn(viewP, turn);
                        if (!float.IsNaN(heading)) heading = Mathf.DeltaAngle(0f, heading + turn);
                    }
                }
                if (jump != 0f && !float.IsNaN(heading)) steadyHeading = heading;
                else if (jump != 0f && !float.IsNaN(steadyHeading)) steadyHeading = Mathf.DeltaAngle(0f, steadyHeading + jump);
                else if (!float.IsNaN(heading)) steadyHeading = GuideHeading.Ease(steadyHeading, heading, dt, GuideHeading.TraineeSeconds);
            }
            bool withAvatar = avatar != null && avatar.Ready;
            if (withAvatar) avatar.Apply(viewP, quality, mirror, dt);
            for (int k = 0; k < KJ.MainJoints; k++)
            {
                joints[k].localPosition = viewP[k];
                bool show = !ghost && !withAvatar && quality[k] != JointQuality.Lost;
                joints[k].gameObject.SetActive(show);
                if (show) Paint(jointRenderers[k], quality[k] == JointQuality.Held ? BandColors.Held : BandColors.Of(bands[k]));
            }
            for (int b = 0; b < bones.Length; b++)
            {
                int i = KJ.Bones[2 * b], j = KJ.Bones[2 * b + 1];
                bool show = !ghost && !withAvatar && quality[i] != JointQuality.Lost && quality[j] != JointQuality.Lost;
                bones[b].gameObject.SetActive(show);
                if (!show) continue;
                Vector3 a = joints[i].localPosition, c = joints[j].localPosition, d = c - a;
                bones[b].localPosition = (a + c) * 0.5f;
                bones[b].localRotation = Quaternion.FromToRotation(Vector3.up, d);
                bones[b].localScale = new Vector3(boneRadius * 2f, d.magnitude * 0.5f, boneRadius * 2f);
                Color color = BandColors.Of(JointAngles.BoneBand(i, j, bands));
                if (quality[i] == JointQuality.Held || quality[j] == JointQuality.Held) color = Color.Lerp(color, BandColors.Held, 0.5f);
                Paint(boneRenderers[b], color);
            }
        }

        bool IsTrainee
        {
            get
            {
                if (ghost || source == SourceKind.Demo) return false;
                var flow = HeatScene.Flow;
                return flow != null && flow.Learner == this;
            }
        }

        // The guide's points turn about its anchor so its hips face like the trainee's
        void TurnToTrainee(float heading, float dt)
        {
            if (!FacesTrainee)
            {
                guideHeading.Reset();
                return;
            }
            SkeletonView trainee = FaceLike;
            if (trainee == null)
            {
                var flow = HeatScene.Flow;
                trainee = flow != null ? flow.Learner : null;
            }
            if (trainee != null && trainee.facingVersion != seenFacingVersion)
            {
                seenFacingVersion = trainee.facingVersion;
                guideHeading.Reset();
            }
            float to = trainee != null && trainee != this && trainee.HasBody && trainee.mirror == mirror ? trainee.steadyHeading : float.NaN;
            GuideHeading.Turn(viewP, guideHeading.Step(heading, to, dt));
        }

        void Paint(Renderer r, Color c)
        {
            block.SetColor("_BaseColor", c);
            block.SetColor("_Color", c);
            r.SetPropertyBlock(block);
        }

        void BuildFigure()
        {
            block = new MaterialPropertyBlock();
            figure = new GameObject("Figure").transform;
            figure.SetParent(transform, false);
            figure.localRotation = Quaternion.identity;
            joints = new Transform[KJ.MainJoints];
            jointRenderers = new Renderer[KJ.MainJoints];
            for (int k = 0; k < KJ.MainJoints; k++)
            {
                float size = jointRadius * 2f * (k == KJ.Head ? 2.4f : 1f);
                joints[k] = Part(PrimitiveType.Sphere, "Joint " + k, size, out jointRenderers[k]);
            }
            int boneCount = KJ.Bones.Length / 2;
            bones = new Transform[boneCount];
            boneRenderers = new Renderer[boneCount];
            for (int b = 0; b < boneCount; b++) bones[b] = Part(PrimitiveType.Cylinder, "Bone " + b, 1f, out boneRenderers[b]);
            figure.gameObject.SetActive(false);
        }

        Transform Part(PrimitiveType type, string name, float size, out Renderer r)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
            go.transform.SetParent(figure, false);
            go.transform.localScale = Vector3.one * size;
            r = go.GetComponent<Renderer>();
            if (material != null) r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }
    }
}
