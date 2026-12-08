using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    [DisallowMultipleComponent]
    public sealed class HeadsUpDisplay : MonoBehaviour
    {
        public const float Unit = HudMath.Distance / 1000f;
        public const float HeightUnits = HudMath.PanelHeight / Unit, InsetUnits = HudMath.Inset / Unit;
        public const int SortingOrder = 30000;
        public const float Radius = 8f, Border = 2f, FillAlpha = 0.92f;
        // The line at the top of the picture
        public const float BandHeight = 22f, BandInset = 4f, BandPad = 7f, BandGap = 8f;
        const float BandAlpha = 0.8f, CaptionSize = HudCaptions.Size, DotSize = 8f, WaitingSize = 12f;
        const float CamerasCheckSeconds = 1f;
        public const float DockSeconds = 0.45f, WingFade = 0.12f, CountSize = 64f, CountDisc = 92f;

        TrainingFlowManager flow;
        Transform root;
        RectTransform canvas;
        CanvasGroup group;
        Image face, band, recordingDot;
        UiShapes border;
        RawImage picture;
        TMP_Text caption, recordingText, waiting, countText;
        Image countDisc;
        UiShapes countRing;
        TextMeshProUGUI countTitle, countLine;
        float dockT, wingAlpha, cross;
        bool overWorld = true, wasHidden = true;
        HudFigureCamera figures;
        HudPostureCopy posture;
        HudJointRows rows;
        string captionShown = "";
        float captionSizeShown = CaptionSize;
        readonly HudFollow follow = new HudFollow();
        Vector3 lastEye;
        bool hasEye, built;
        float dim = 1f, camerasCheckedAt = float.NegativeInfinity;
        RectTransform content;
        CanvasGroup contentGroup;
        HudView? laidOut;
        string bandText;
        bool bandRecording;

        public HudFollow Follow => follow;
        public float Opacity => dim;
        public bool Shown => root != null && root.gameObject.activeSelf;
        public HudView View { get; private set; }
        public HudFigure Figure { get; private set; }
        public bool GuideOverlaid { get; private set; }
        public string Caption => bandText ?? "";
        public string CaptionShown => captionShown;
        public float CaptionSizeShown => captionSizeShown;
        public int CaptionLines => HudCaptions.LineCount(captionShown);
        public bool RecordingShown => recordingDot != null && recordingDot.gameObject.activeInHierarchy;
        // The joint rows of the "Posture" view
        public HudJointRows Rows => rows;
        public Texture Picture => picture != null ? picture.texture : null;
        public HudFigureCamera Figures => figures;
        public HudPostureCopy Posture => posture;
        // The rectangle's size in metres
        public Vector2 Size => new Vector2(HudMath.WidthOf(View), HudMath.PanelHeight);
        public float Docked { get; private set; }
        public bool OverWorld => overWorld;
        public string CountShown => countText != null && countText.gameObject.activeSelf ? countText.text : "";

        void Awake() => flow = GetComponent<TrainingFlowManager>();
        void OnEnable() => RoomAligner.Recentred += Recentred;

        void OnDisable()
        {
            RoomAligner.Recentred -= Recentred;
            Hide();
        }

        void OnDestroy()
        {
            if (root != null) Destroy(root.gameObject);
            if (figures != null) Destroy(figures.gameObject);
            if (posture != null) Destroy(posture.gameObject);
        }

        // A recentre turns the training to where the person looks
        void Recentred() => follow.Forget();

        void LateUpdate()
        {
            if (flow == null) flow = GetComponent<TrainingFlowManager>();
            var cam = Camera.main;
            var cues = flow != null ? flow.Cues : null;
            var moment = flow != null ? MomentOf(flow) : default;
            var view = CueSwitches.View(cues);
            bool desktop = IteScene.Current == IteScene.Kind.Desktop;
            if (cam == null || cues == null || !HudContent.Shows(cues.headsUp, desktop, view, moment) || RefineService.Instance.Refining)
            {
                Hide();
                return;
            }
            if (!built) Build();
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            View = view;
            Figure = view == HudView.Avatar ? HudContent.Figure(moment) : HudFigure.None;
            GuideOverlaid = view == HudView.Avatar && HudContent.GuideOverlaid(moment);
            LayOut(view);
            DrawPicture(view);
            if (Time.unscaledTime - camerasCheckedAt >= CamerasCheckSeconds)
            {
                camerasCheckedAt = Time.unscaledTime;
                HudLayers.KeepOthersOff(figures != null ? figures.View : null, posture != null ? posture.View : null);
            }
            if (wasHidden)
            {
                wasHidden = false;
                dockT = wingAlpha = cues.dockHud && HudWing.Instance != null ? 1f : 0f;
            }
            Place(cam.transform, view, cues);
            if (view == HudView.Posture) rows.Show(posture != null ? posture.Copy : null, HudRows.Count(dockT), Time.unscaledTimeAsDouble);
            else rows.Hide();
            Band(view, moment, cues);
            Count();
        }

        // The recording's start and end counts, big in the middle
        void Count()
        {
            var hands = HandsFreeRecording.Instance;
            string word = hands != null ? hands.CountWord : "";
            bool on = word.Length > 0;
            Active(countDisc.gameObject, on);
            Active(countText.gameObject, on);
            bool ending = on && hands.EndingTry, still = !ending && hands != null && hands.StillGoing;
            Active(countRing.gameObject, ending);
            Active(countTitle.gameObject, ending);
            Active(countLine.gameObject, ending || still);
            if (ending || still)
            {
                string line = ending ? HandsFreeRecording.KeepGoingLine : HandsFreeRecording.StillGoingLine;
                if (countLine.text != line) countLine.text = line;
            }
            if (ending) TrainerTablet.DrawCountRing(countRing, CountDisc + 12f, hands.EndSecondLeft);
            if (!on) return;
            if (countText.text != word) countText.text = word;
            countText.color = hands.Ending && !hands.EndingTry ? UiKit.Caution : UiKit.Text;
        }

        static HudMoment MomentOf(TrainingFlowManager flow)
        {
            var learner = flow.Learner;
            var demonstrator = flow.Demonstrator;
            var preview = flow.GetComponent<TaskPreview>();
            var editor = flow.Editor;
            return new HudMoment
            {
                Mode = flow.Mode,
                State = flow.State,
                Watching = flow.Watching != null,
                YouReplays = learner != null && learner.Source == SkeletonView.SourceKind.Playback,
                DemonstratorPlays = demonstrator != null && demonstrator.isActiveAndEnabled && demonstrator.HasBody,
                GuidePreviews = preview != null && preview.Playing,
                Recording = flow.Mode == TrainingMode.Teach && editor != null && editor.RecorderState == StepRecorder.Mode.Recording,
            };
        }

        SkeletonView FigureOf(HudFigure f) =>
            f == HudFigure.You ? flow.Learner : f == HudFigure.Demonstrator ? flow.Demonstrator : f == HudFigure.Guide ? flow.Ghost : null;

        void DrawPicture(HudView view)
        {
            if (view == HudView.Avatar)
            {
                if (posture != null) posture.Hide();
                if (figures == null) figures = HudFigureCamera.Create();
                figures.Show(FigureOf(Figure), GuideOverlaid ? flow.Ghost : null);
                Use(figures.Target, figures.Figure != null);
                var learner = flow.Learner;
                Active(waiting.gameObject, Figure == HudFigure.You && (learner == null || !learner.HasBody));
            }
            else
            {
                if (figures != null) figures.Hide();
                if (posture == null) posture = HudPostureCopy.Create(flow);
                posture.Show(flow);
                Use(posture.Target, posture.Ready);
                Active(waiting.gameObject, false);
            }
        }

        void Use(Texture texture, bool ready)
        {
            if (picture.texture != texture) picture.texture = texture;
            var c = ready ? Color.white : Color.clear;
            if (picture.color != c) picture.color = c;
        }

        void Hide()
        {
            if (root != null && root.gameObject.activeSelf) root.gameObject.SetActive(false);
            if (figures != null) figures.Hide();
            if (posture != null) posture.Hide();
            if (rows != null) rows.Hide();
            follow.Forget();
            hasEye = false;
            if (!wasHidden && HudWing.Instance != null) HudWing.Instance.Show(false, View, 0f);
            wasHidden = true;
        }

        void Place(Transform head, HudView view, CueSettings cues)
        {
            float dt = Time.unscaledDeltaTime;
            Vector3 eye = head.position;
            if (hasEye && (eye - lastEye).magnitude > HudMath.JumpMetres) follow.Forget();
            lastEye = eye;
            hasEye = true;
            HudMath.YawPitchOf(head.forward, out float yaw, out float pitch);
            follow.Step(yaw, pitch, dt);
            Vector2 at = HudMath.Centre(view);
            Vector3 dir = HudMath.PanelDirection(follow.Yaw, follow.Pitch, at.x, at.y);
            Vector3 up = HudMath.Frame(follow.Yaw, follow.Pitch) * Vector3.up;
            Vector3 cornerAt = eye + dir * HudMath.Distance;
            Quaternion cornerTurn = Quaternion.LookRotation(dir, up);
            var wing = HudWing.Instance;
            bool dock = cues.dockHud && wing != null;
            float fade = 1f;
            if (UiFade.Motion)
            {
                if (dock)
                {
                    dockT = Mathf.MoveTowards(dockT, 1f, dt / DockSeconds);
                    wingAlpha = Mathf.Clamp01((dockT * DockSeconds - (DockSeconds - WingFade)) / WingFade);
                }
                else if (wingAlpha > 0f) wingAlpha = Mathf.MoveTowards(wingAlpha, 0f, dt / WingFade);
                else dockT = Mathf.MoveTowards(dockT, 0f, dt / DockSeconds);
            }
            else
            {
                float goal = dock ? 1f : 0f;
                if (cross > 0f || dockT != goal)
                {
                    cross = Mathf.Min(1f, cross + dt / WingFade);
                    if (cross >= 0.5f) dockT = goal;
                    fade = Mathf.Abs(2f * cross - 1f);
                    wingAlpha = (cross >= 0.5f) == dock ? fade : 0f;
                    if (cross >= 1f)
                    {
                        cross = 0f;
                        fade = 1f;
                        wingAlpha = goal;
                    }
                }
                else wingAlpha = goal;
            }
            if (wing != null) wing.Show(dock, view, wingAlpha);
            float k = wing != null ? CanvasPlacement.Ease(dockT) : 0f;
            Pose pose = new Pose(cornerAt, cornerTurn);
            float scale = 1f;
            if (k > 0f)
            {
                Pose inWing = wing.ContentPose(out Vector2 area);
                Vector2 size = Size;
                float fit = Mathf.Min(area.x / size.x, area.y / size.y);
                pose = new Pose(Vector3.Lerp(cornerAt, inWing.position, k), Quaternion.Slerp(cornerTurn, inWing.rotation, k));
                scale = Mathf.Lerp(1f, fit, k);
            }
            root.SetPositionAndRotation(pose.position, pose.rotation);
            root.localScale = Vector3.one * scale;
            bool over = dockT < 1f;
            if (over != overWorld)
            {
                overWorld = over;
                if (over) HudOverlay.Apply(canvas);
                else HudOverlay.Remove(canvas);
            }
            Docked = dockT;
            dim = HudMath.Dim(dim, FacesStage(head), dt);
            group.alpha = fade;
            if (contentGroup != null) contentGroup.alpha = Mathf.Lerp(dim, 1f, k);
        }

        // Whether the head faces the work cell's middle
        bool FacesStage(Transform head)
        {
            var platforms = FigurePlatforms.Instance;
            if (platforms == null) return false;
            FigurePlatform you = platforms.You, demo = platforms.Demonstrator;
            if (you == null && demo == null) return false;
            Vector3 mid = you != null && demo != null ? (you.transform.position + demo.transform.position) * 0.5f
                : (you != null ? you.transform.position : demo.transform.position);
            return HudMath.FacesStage(head.forward, head.position, mid + Vector3.up * (TrainingRoomLayout.FigureHeight * 0.5f));
        }

        void Build()
        {
            built = true;
            root = new GameObject("Heads-Up Display").transform;
            var go = new GameObject("Canvas", typeof(RectTransform));
            go.transform.SetParent(root, false);
            var c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;
            c.worldCamera = Camera.main;
            c.sortingOrder = SortingOrder;
            c.vertexColorAlwaysGammaSpace = true;
            canvas = (RectTransform)go.transform;
            canvas.pivot = new Vector2(0.5f, 0.5f);
            var size = new Vector2(HudMath.AvatarWidth / Unit, HeightUnits);
            canvas.sizeDelta = size;
            canvas.localScale = Vector3.one * Unit;
            group = go.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;

            var surface = UiKit.Surface;
            surface.a = FillAlpha;
            face = UiKit.Block(canvas, "Face", Vector2.zero, size, surface, Radius);
            content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(canvas, false);
            content.anchorMin = Vector2.zero;
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0f, 1f);
            content.offsetMin = content.offsetMax = Vector2.zero;
            contentGroup = content.gameObject.AddComponent<CanvasGroup>();
            contentGroup.interactable = false;
            contentGroup.blocksRaycasts = false;
            picture = UiKit.Rect(content, "Picture", new Vector2(InsetUnits, InsetUnits), size - 2f * InsetUnits * Vector2.one).gameObject.AddComponent<RawImage>();
            picture.raycastTarget = false;
            picture.color = Color.clear;
            waiting = UiKit.Paragraph(content, "Waiting", SkeletonView.WaitingCaption, Vector2.zero, new Vector2(100f, 36f), WaitingSize, UiKit.Caution, TextAlignmentOptions.Center);
            waiting.lineSpacing = 0f;
            waiting.gameObject.SetActive(false);
            rows = HudJointRows.Build(content);
            var backing = UiKit.Backdrop;
            backing.a = BandAlpha;
            band = UiKit.Block(canvas, "Caption", new Vector2(InsetUnits + BandInset, InsetUnits + BandInset), new Vector2(40f, BandHeight), backing, BandHeight / 2f);
            caption = UiKit.OneLine(band.transform, "Words", "", new Vector2(BandPad, 0f), new Vector2(26f, BandHeight), CaptionSize, UiKit.Text, true);
            caption.enableAutoSizing = false;
            caption.overflowMode = TextOverflowModes.Overflow;
            recordingDot = UiKit.Circle(band.transform, "Recording Dot", Vector2.zero, DotSize, UiKit.Record);
            recordingText = UiKit.OneLine(band.transform, "Recording", HudContent.RecordingWord, Vector2.zero, new Vector2(70f, BandHeight), CaptionSize, UiKit.High, true);
            band.gameObject.SetActive(false);
            border = UiKit.Shapes(canvas, "Border", Vector2.zero, size);
            countDisc = UiKit.Circle(canvas, "Count Disc", Vector2.zero, CountDisc, backing);
            countText = UiKit.OneLine(canvas, "Count", "", Vector2.zero, new Vector2(CountDisc, CountDisc), CountSize, UiKit.Text, true, TextAlignmentOptions.Center);
            countDisc.gameObject.SetActive(false);
            countText.gameObject.SetActive(false);
            countRing = UiKit.Shapes(canvas, "Count Ring", Vector2.zero, Vector2.one * (CountDisc + 12f));
            countTitle = UiKit.OneLine(canvas, "Count Title", HandsFreeRecording.EndTitle, Vector2.zero, new Vector2(200f, 24f), CaptionSize, UiKit.Text, true, TextAlignmentOptions.Center);
            countLine = UiKit.OneLine(canvas, "Count Line", HandsFreeRecording.KeepGoingLine, Vector2.zero, new Vector2(200f, 24f), CaptionSize, UiKit.Text, false, TextAlignmentOptions.Center);
            foreach (var t in new[] { countTitle, countLine }) t.overflowMode = TextOverflowModes.Overflow;
            countRing.gameObject.SetActive(false);
            countTitle.gameObject.SetActive(false);
            countLine.gameObject.SetActive(false);
            HudOverlay.Apply(canvas);
            UiKit.GammaVertexColours(canvas);
            root.gameObject.SetActive(false);
        }

        // The rectangle at the view's size
        void LayOut(HudView view)
        {
            if (laidOut == view) return;
            laidOut = view;
            var size = new Vector2(HudMath.WidthOf(view) / Unit, HeightUnits);
            var inner = size - 2f * InsetUnits * Vector2.one;
            canvas.sizeDelta = size;
            UiKit.Place(face.rectTransform, Vector2.zero, size);
            if (view == HudView.Posture)
            {
                UiKit.Place(picture.rectTransform, HudJointRows.FiguresTopLeft, HudJointRows.FiguresSize);
                picture.uvRect = HudPostureCopy.FiguresUv;
            }
            else
            {
                UiKit.Place(picture.rectTransform, new Vector2(InsetUnits, InsetUnits), inner);
                picture.uvRect = new Rect(0f, 0f, 1f, 1f);
            }
            UiKit.Place(waiting.rectTransform, new Vector2(InsetUnits + 6f, size.y / 2f - 18f), new Vector2(inner.x - 12f, 36f));
            UiKit.Place(border.rectTransform, Vector2.zero, size);
            RoundedOutline(border, size, Radius, Border, UiKit.Line);
            UiKit.Place(countDisc.rectTransform, size / 2f - Vector2.one * (CountDisc / 2f), Vector2.one * CountDisc);
            UiKit.Place(countText.rectTransform, size / 2f - Vector2.one * (CountDisc / 2f), Vector2.one * CountDisc);
            UiKit.Place(countRing.rectTransform, size / 2f - Vector2.one * (CountDisc / 2f + 6f), Vector2.one * (CountDisc + 12f));
            UiKit.Place(countTitle.rectTransform, new Vector2(InsetUnits, size.y / 2f - CountDisc / 2f - 6f - 26f), new Vector2(inner.x, 24f));
            UiKit.Place(countLine.rectTransform, new Vector2(InsetUnits, size.y / 2f + CountDisc / 2f + 8f), new Vector2(inner.x, 24f));
            bandText = null;
        }

        // The room for the words of the line at the top
        public static float CaptionRoom(HudView view)
        {
            float left = InsetUnits + BandInset;
            float right = view == HudView.Posture ? HudJointRows.HeaderX - BandGap : HudMath.WidthOf(view) / Unit - InsetUnits - BandInset;
            return Mathf.Min(HudCaptions.Width, right - left - 2f * BandPad);
        }

        // The recording mark's width in the line at the top, from its word's width
        public static float RecordingWidth(float wordWidth) => DotSize + 4f + Mathf.Ceil(wordWidth) + 2f;

        // The pill's height for a caption of one or two lines at a size
        public static float BandHeightFor(int lines, float size) => BandHeight + Mathf.Max(0, lines - 1) * size * UiKit.LineHeight;

        // The line at the top of the picture
        void Band(HudView view, HudMoment m, CueSettings cues)
        {
            string text = view == HudView.Posture ? HudContent.PostureTitle : HudContent.Caption(view, Figure, GuideOverlaid && cues.guide, m);
            bool rec = m.Recording;
            if (text == bandText && rec == bandRecording) return;
            bandText = text;
            bandRecording = rec;
            float recWidth = rec ? RecordingWidth(recordingText.GetPreferredValues(HudContent.RecordingWord).x) : 0f;
            captionShown = HudCaptions.Fit(text, CaptionRoom(view) - (rec ? recWidth + BandGap : 0f), out captionSizeShown);
            bool words = captionShown.Length > 0;
            Active(band.gameObject, words || rec);
            if (!words && !rec) return;
            float gap = words && rec ? BandGap : 0f;
            float textWidth = 0f;
            if (words)
            {
                caption.fontSize = captionSizeShown;
                caption.text = captionShown;
                textWidth = Mathf.Ceil(caption.GetPreferredValues(captionShown).x) + 2f;
            }
            float h = BandHeightFor(HudCaptions.LineCount(captionShown), captionSizeShown);
            Active(caption.gameObject, words);
            UiKit.Place(caption.rectTransform, new Vector2(BandPad, 0f), new Vector2(textWidth, h));
            float x = BandPad + textWidth + gap;
            Active(recordingDot.gameObject, rec);
            Active(recordingText.gameObject, rec);
            if (rec)
            {
                UiKit.Place(recordingDot.rectTransform, new Vector2(x, (h - DotSize) / 2f), new Vector2(DotSize, DotSize));
                UiKit.Place(recordingText.rectTransform, new Vector2(x + DotSize + 4f, 0f), new Vector2(recWidth - DotSize - 4f, h));
                x += recWidth;
            }
            UiKit.Place(band.rectTransform, new Vector2(InsetUnits + BandInset, InsetUnits + BandInset), new Vector2(x + BandPad, h));
        }

        static void Active(GameObject go, bool on)
        {
            if (go.activeSelf != on) go.SetActive(on);
        }

        // A rounded rectangle's outline, just inside the edge
        static void RoundedOutline(UiShapes g, Vector2 size, float radius, float width, Color colour)
        {
            float h = width / 2f, r = radius - h, w = size.x - h, b = size.y - h;
            g.Clear();
            g.Arc(new Vector2(h + r, h + r), r, 180f, 270f, width, colour);
            g.Arc(new Vector2(w - r, h + r), r, 270f, 360f, width, colour);
            g.Arc(new Vector2(w - r, b - r), r, 0f, 90f, width, colour);
            g.Arc(new Vector2(h + r, b - r), r, 90f, 180f, width, colour);
            g.Line(new Vector2(h + r, h), new Vector2(w - r, h), width, colour, false);
            g.Line(new Vector2(w, h + r), new Vector2(w, b - r), width, colour, false);
            g.Line(new Vector2(w - r, b), new Vector2(h + r, b), width, colour, false);
            g.Line(new Vector2(h, b - r), new Vector2(h, h + r), width, colour, false);
            g.Commit();
        }
    }

    // Drawing over the world
    public static class HudOverlay
    {
        static Material ui;
        static readonly Dictionary<Material, Material> texts = new Dictionary<Material, Material>();
        static readonly Dictionary<Material, Material> sources = new Dictionary<Material, Material>();
        static readonly int ZTestId = Shader.PropertyToID("unity_GUIZTestMode");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget()
        {
            ui = null;
            texts.Clear();
            sources.Clear();
        }

        public static Material Ui
        {
            get
            {
                if (ui != null) return ui;
                ui = new Material(Graphic.defaultGraphicMaterial) { name = "HUD Overlay" };
                ui.SetFloat(ZTestId, (float)CompareFunction.Always);
                return ui;
            }
        }

        // Every graphic and text under a panel drawn over the world
        public static void Apply(Transform panel)
        {
            foreach (var g in panel.GetComponentsInChildren<Graphic>(true))
            {
                if (g is TMP_Text t)
                {
                    var source = t.fontSharedMaterial;
                    if (source == null) continue;
                    if (!texts.TryGetValue(source, out var m) || m == null)
                    {
                        m = new Material(source) { name = source.name + " HUD" };
                        m.SetFloat(ZTestId, (float)CompareFunction.Always);
                        texts[source] = m;
                        sources[m] = source;
                    }
                    t.fontSharedMaterial = m;
                }
                else g.material = Ui;
            }
        }

        // Back to the ordinary materials, depth-tested like the rest of the room
        public static void Remove(Transform panel)
        {
            foreach (var g in panel.GetComponentsInChildren<Graphic>(true))
            {
                if (g is TMP_Text t)
                {
                    var m = t.fontSharedMaterial;
                    if (m != null && sources.TryGetValue(m, out var source) && source != null) t.fontSharedMaterial = source;
                }
                else if (g.material == Ui) g.material = null;
            }
        }
    }
}
