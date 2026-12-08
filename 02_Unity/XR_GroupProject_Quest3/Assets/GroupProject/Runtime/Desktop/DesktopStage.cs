using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace XRE.GroupProject
{
    // The desktop scene
    public sealed class DesktopStage : MonoBehaviour
    {
        public enum View { Menu, Training }

        [SerializeField] Camera tvCamera;
        [SerializeField] Camera xrCamera;
        [SerializeField] TrainingFlowManager flow;
        [SerializeField] TrainerTablet tablet;
        [SerializeField] BodyDiagram monitor;
        [SerializeField] Transform trackingSpace;
        [SerializeField] Transform[] hideInScreen = new Transform[0];
        [Tooltip("The part of the stage the TV frames: both figures from their feet to above their heads.")]
        [SerializeField] Bounds stage = new Bounds(new Vector3(-0.075f, 1.2f, 3.2f), new Vector3(2.3f, 2.55f, 0.6f));

        public const float TabletDepth = 0.8f, DisplayDepth = 0.85f, KeyboardDepth = 0.6f, LayoutSeconds = 0.3f;
        public const float MinBodyTextDegrees = 0.3f, StandEyeHeight = 1.6f, MenuHoldSeconds = 2f;
        public const float ColumnMin = 0.36f, ColumnMax = 0.47f;

        public static DesktopStage Instance { get; private set; }

        public View Current { get; private set; } = View.Menu;
        public bool ViewChosen { get; private set; }
        public PcInputRig Input { get; private set; }
        public TvPlacer Placer { get; } = new TvPlacer();
        public TvScreen Tv => Input != null ? Input.Tv : null;
        public Camera TvCamera => tvCamera;
        public Transform TrackingSpace => trackingSpace;
        public DesktopOverlay Overlay { get; private set; }
        public float Column { get; private set; } = 0.38f;
        public ScreenFraming.Lens Lens { get; private set; }
        public Transform TabletRoot => tablet != null ? tablet.transform.parent : null;
        public Transform DisplayRoot => monitor != null ? monitor.transform.parent : null;
        public bool DisplayShown { get; private set; }

        Rect figuresRect, tabletRect, displayRect;
        float displayAlpha;
        TvScreen tvBeforePlacing;
        readonly Vector3?[] squeezeTip = new Vector3?[2];
        readonly bool[] triggerWas = new bool[2];
        readonly List<Vector3>[] recentTips = { new List<Vector3>(), new List<Vector3>() };
        float nextSweep, startedAt;
        bool autoPlaceOffered;
        Vector3 keyboardBaseScale;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (flow != null) flow.StateChanged -= OnState;
            if (SpatialTyping.PlaceOverride == (Func<Transform, TMP_InputField, bool>)PlaceKeyboard) SpatialTyping.PlaceOverride = null;
        }

        void Start()
        {
            startedAt = Time.unscaledTime;
            if (tvCamera == null) tvCamera = Camera.main;
            Input = PcInputRig.Ensure(tvCamera, true, true);
            Input.Tv = TvScreen.Load();
            SetUpCameras();
            Sweep();
            SpatialTyping.PlaceOverride = PlaceKeyboard;
            if (flow != null) flow.StateChanged += OnState;
            Current = ViewFor(flow != null ? flow.State : TrainingState.Menu);
            ChooseColumn();
            Layout target = Target(Current);
            figuresRect = target.Figures;
            tabletRect = target.Tablet;
            displayRect = target.Display;
            displayAlpha = Current == View.Training ? 1f : 0f;
            DisplayShown = displayAlpha > 0.5f;
            ShowPanel(DisplayRoot, DisplayShown);
            Overlay = DesktopOverlay.Create(this);
            Apply();
        }

        void SetUpCameras()
        {
            if (tvCamera != null)
            {
                tvCamera.nearClipPlane = 0.05f;
                tvCamera.depth = 10f;
                tvCamera.enabled = true;
            }
            if (xrCamera != null)
            {
                if (DesktopView.XrRunning)
                {
                    xrCamera.cullingMask = 0;
                    xrCamera.clearFlags = CameraClearFlags.SolidColor;
                    xrCamera.backgroundColor = Color.black;
                    UnityEngine.XR.XRSettings.gameViewRenderMode = UnityEngine.XR.GameViewRenderMode.None;
                }
                else xrCamera.enabled = false;
            }
        }

        // The parts made for the headset
        void Sweep()
        {
            nextSweep = Time.unscaledTime + 1f;
            foreach (var model in FindObjectsByType<ViveControllerModel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                HideRenderers(model.transform);
            if (trackingSpace != null)
                foreach (var interactor in trackingSpace.GetComponentsInChildren<XRBaseInteractor>(true))
                {
                    if (interactor.transform.IsChildOf(transform)) continue;
                    if (interactor.enabled) interactor.enabled = false;
                    HideRenderers(interactor.transform);
                }
            foreach (var t in hideInScreen) if (t != null) HideRenderers(t);
            foreach (var root in new[] { TabletRoot, DisplayRoot })
            {
                if (root == null) continue;
                var grab = root.GetComponent<XRGrabInteractable>();
                if (grab != null && grab.enabled) grab.enabled = false;
                foreach (Transform child in root)
                    if (child.name.StartsWith("Handle") || child.name == "Stand") HideRenderers(child);
            }
        }

        static void HideRenderers(Transform t)
        {
            foreach (var r in t.GetComponentsInChildren<Renderer>(true)) if (r.enabled) r.enabled = false;
            foreach (var c in t.GetComponentsInChildren<Canvas>(true)) if (c.enabled) c.enabled = false;
        }

        public static View ViewFor(TrainingState s) =>
            s == TrainingState.Demonstration || s == TrainingState.Practice ? View.Training : View.Menu;

        void OnState(TrainingState s)
        {
            ViewChosen = false;
            Current = ViewFor(s);
        }

        public void Show(View v)
        {
            Current = v;
            ViewChosen = true;
        }

        public void ToggleView() => Show(Current == View.Menu ? View.Training : View.Menu);

        public struct Layout
        {
            public Rect Figures, Tablet, Display;
            public bool DisplayShown;
        }

        // The parts of the picture
        public static Layout Target(View v, float column, float aspect = 16f / 9f)
        {
            float tabletH = Mathf.Min(0.62f, column * aspect * 0.76f);
            var tablet = new Rect(1f - column - 0.02f, 0.03f, column, tabletH);
            float displayY = tablet.yMax + 0.02f;
            var display = new Rect(1f - column - 0.02f, displayY, column, 0.97f - displayY);
            if (v == View.Menu)
                return new Layout
                {
                    Tablet = new Rect(0.02f, 0.04f, 0.60f, 0.90f),
                    Figures = new Rect(0.645f, 0.06f, 0.335f, 0.80f),
                    Display = display,
                    DisplayShown = false,
                };
            return new Layout
            {
                Figures = new Rect(0.02f, 0.05f, 1f - column - 0.06f, 0.82f),
                Tablet = tablet,
                Display = display,
                DisplayShown = true,
            };
        }

        Layout Target(View v) => Target(v, Column, Aspect());

        // Width of the right-hand column in the training view
        void ChooseColumn()
        {
            Column = 0.38f;
            var tv = Tv;
            if (tv == null || trackingSpace == null) return;
            float distance = ViewingDistance(tv);
            float aspect = Aspect();
            for (float c = ColumnMin; c <= ColumnMax + 1e-4f; c += 0.01f)
            {
                Column = c;
                if (TabletBodyTextDegrees(Target(View.Training, c, aspect).Tablet, aspect, tv.height, distance) >= MinBodyTextDegrees) break;
            }
        }

        // The eyes of someone standing on the STAND mark, in tracking space
        public Vector3 StandEye()
        {
            Vector3 stand = trackingSpace != null ? trackingSpace.InverseTransformPoint(Vector3.zero) : Vector3.zero;
            return stand + Vector3.up * StandEyeHeight;
        }

        // From the eyes of someone on the STAND mark to the TV's centre
        public float ViewingDistance(TvScreen tv) => Vector3.Distance(StandEye(), tv.centre);

        public static float TabletBodyTextDegrees(Rect rect, float aspect, float pictureHeight, float distance)
        {
            Vector2 size = new Vector2(1000f, 760f);
            float heightPart = Mathf.Min(rect.height, rect.width * aspect * size.y / size.x);
            return ScreenFraming.Degrees(UiKit.SizeBody / size.y * heightPart * pictureHeight, distance);
        }

        float Aspect()
        {
            if (tvCamera != null && tvCamera.pixelHeight > 0) return tvCamera.pixelWidth / (float)tvCamera.pixelHeight;
            return 16f / 9f;
        }

        void Update()
        {
            if (Time.unscaledTime >= nextSweep) Sweep();
            if (Input == null) return;
            if (Placer.Running) UpdatePlacing();
            else
            {
                if (PcInput.BackPressed) ToggleView();
                for (int i = 0; i < 2; i++)
                    if (Input.MenuHeldSeconds(i) >= MenuHoldSeconds) BeginPlacing();
                if (!autoPlaceOffered && Tv == null && Time.unscaledTime - startedAt > 2f && Input.Wands != null && Input.Wands.AnyTracked)
                {
                    autoPlaceOffered = true;
                    BeginPlacing();
                }
            }
        }

        void LateUpdate() => Apply();

        void Apply()
        {
            if (tvCamera == null) return;
            Layout target = Target(Current);
            float k = Application.isBatchMode || LayoutSeconds <= 0f ? 1f : 1f - Mathf.Exp(-Time.unscaledDeltaTime * 4f / LayoutSeconds);
            figuresRect = Lerp(figuresRect, target.Figures, k);
            tabletRect = Lerp(tabletRect, target.Tablet, k);
            displayRect = Lerp(displayRect, target.Display, k);
            displayAlpha = Mathf.MoveTowards(displayAlpha, target.DisplayShown ? 1f : 0f, k >= 1f ? 1f : Time.unscaledDeltaTime / LayoutSeconds);

            float aspect = Aspect();
            Transform cam = tvCamera.transform;
            Lens = ScreenFraming.Fit(cam.position, cam.rotation, stage, figuresRect, aspect);
            ScreenFraming.Apply(tvCamera, Lens, aspect);

            PlaceRoot(TabletRoot, tablet != null ? (RectTransform)tablet.transform : null, tabletRect, TabletDepth, 0f, aspect);
            bool showDisplay = displayAlpha > 0.5f;
            if (showDisplay != DisplayShown) ShowPanel(DisplayRoot, showDisplay);
            DisplayShown = showDisplay;
            PlaceRoot(DisplayRoot, monitor != null ? (RectTransform)monitor.transform : null, displayRect, DisplayDepth, 0.5f, aspect, 2f * 0.024f);
        }

        static Rect Lerp(Rect a, Rect b, float t) =>
            new Rect(Mathf.Lerp(a.x, b.x, t), Mathf.Lerp(a.y, b.y, t), Mathf.Lerp(a.width, b.width, t), Mathf.Lerp(a.height, b.height, t));

        void PlaceRoot(Transform root, RectTransform canvas, Rect rect, float depth, float alignX, float aspect, float frame = 0f)
        {
            if (root == null || canvas == null) return;
            Vector2 size = canvas.rect.size * 0.001f + Vector2.one * frame;
            Transform cam = tvCamera.transform;
            ScreenFraming.PlacePanel(cam.position, cam.rotation, Lens, aspect, rect, depth, size, out Vector3 centre, out float scale, alignX, 0.5f);
            Quaternion inRoot = Quaternion.Inverse(root.rotation) * canvas.rotation;
            Vector3 offset = canvas.position - root.position;
            float oldScale = Mathf.Max(root.localScale.x, 1e-5f);
            Vector3 localOffset = Quaternion.Inverse(root.rotation) * offset / oldScale;
            Quaternion rot = cam.rotation * Quaternion.Inverse(inRoot);
            root.localScale = Vector3.one * scale;
            root.SetPositionAndRotation(centre - rot * (localOffset * scale), rot);
        }

        static void ShowPanel(Transform root, bool show)
        {
            if (root == null) return;
            foreach (var c in root.GetComponentsInChildren<Canvas>(true))
                if (c.isRootCanvas) c.enabled = show;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                if (r.transform.parent == root && r.name != "Stand") r.enabled = show;
        }

        bool PlaceKeyboard(Transform keyboard, TMP_InputField field)
        {
            if (tvCamera == null || keyboard == null) return false;
            var canvas = keyboard.GetComponentInChildren<Canvas>(true);
            if (canvas == null) return false;
            if (keyboardBaseScale == Vector3.zero) keyboardBaseScale = keyboard.localScale;
            keyboard.localScale = keyboardBaseScale;
            var corners = new Vector3[4];
            ((RectTransform)canvas.transform).GetWorldCorners(corners);
            Vector2 size = new Vector2((corners[3] - corners[0]).magnitude, (corners[1] - corners[0]).magnitude);
            Transform cam = tvCamera.transform;
            float aspect = Aspect();
            var rect = new Rect(0.2f, 0.03f, 0.6f, 0.42f);
            ScreenFraming.PlacePanel(cam.position, cam.rotation, Lens, aspect, rect, KeyboardDepth, size, out Vector3 centre, out float scale, 0.5f, 0f);
            keyboard.localScale = keyboardBaseScale * scale;
            keyboard.rotation = cam.rotation;
            ((RectTransform)canvas.transform).GetWorldCorners(corners);
            Vector3 canvasCentre = (corners[0] + corners[2]) / 2f;
            keyboard.position += centre - canvasCentre;
            return true;
        }

        public void BeginPlacing()
        {
            if (Placer.Running) return;
            tvBeforePlacing = Tv;
            Placer.Viewer = StandEye();
            Placer.Begin();
            Input.SuspendWands = true;
            Input.Modal = true;
            for (int i = 0; i < 2; i++)
            {
                squeezeTip[i] = null;
                triggerWas[i] = Input.Wands != null && Input.Wands.State[i].TriggerHeld;
                recentTips[i].Clear();
            }
        }

        public void CancelPlacing()
        {
            Placer.Cancel();
            Input.Tv = tvBeforePlacing;
            Input.SuspendWands = false;
            Input.Modal = false;
            ChooseColumn();
        }

        public void PlaceAgain()
        {
            Placer.Cancel();
            Input.Tv = tvBeforePlacing;
            Placer.Begin();
            Input.SuspendWands = true;
        }

        // Keeps the checked placement
        public void FinishPlacing()
        {
            var tv = Placer.Result;
            if (tv == null) return;
            tv.placed = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            tv.tipInAim = TvScreen.ViveRingTip;
            try { tv.Save(); }
            catch (Exception e) { Debug.LogWarning("[XRE] TV placement not saved: " + e.Message); }
            Input.Tv = tv;
            Placer.Finish();
            Input.SuspendWands = false;
            Input.Modal = false;
            ChooseColumn();
            Debug.Log("[XRE] TV placed: " + tv.Describe());
        }

        void UpdatePlacing()
        {
            if (PcInput.BackPressed)
            {
                CancelPlacing();
                return;
            }
            var wands = Input.Wands;
            if (wands == null) return;
            for (int i = 0; i < 2; i++)
            {
                var s = wands.State[i];
                if (s.Tracked)
                {
                    var tips = recentTips[i];
                    tips.Add(s.Tip);
                    if (tips.Count > 8) tips.RemoveAt(0);
                }
                if (s.Trigger >= PcInputRig.SqueezeStart && !squeezeTip[i].HasValue && s.Tracked) squeezeTip[i] = SteadyTip(recentTips[i], s.Tip);
                if (s.Trigger < PcInputRig.SqueezeStart && !s.TriggerHeld) squeezeTip[i] = null;
                bool pressed = s.TriggerHeld && !triggerWas[i];
                triggerWas[i] = s.TriggerHeld;
                if (!pressed || !s.Tracked) continue;
                if (Placer.Current == TvPlacer.Step.Corner)
                {
                    Vector3 tip = squeezeTip[i] ?? s.Tip;
                    if (Placer.Offer(tip))
                    {
                        Input.Pulse(i, 0.5f, 0.08f);
                        if (Placer.Current == TvPlacer.Step.Check)
                        {
                            Placer.Result.wand = i == 0 ? "left" : "right";
                            Input.Tv = Placer.Result;
                            Input.SuspendWands = false;
                        }
                    }
                }
                else if (Placer.Current == TvPlacer.Step.Check &&
                         !(Overlay != null && Overlay.PointerOnButton(PcInput.Get(i == 0 ? PointerKind.LeftWand : PointerKind.RightWand))))
                    FinishPlacing();
            }
        }

        public static Vector3 SteadyTip(List<Vector3> recent, Vector3 now)
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (var p in recent)
                if ((p - now).sqrMagnitude < 0.02f * 0.02f)
                {
                    sum += p;
                    n++;
                }
            return n > 0 ? sum / n : now;
        }

        // The STAND mark's distance to the TV and the picture's size, for the placement's last step
        public string PlacementSummary(TvScreen tv)
        {
            if (tv == null) return "";
            return $"The picture is {tv.DiagonalInches:0} inches across ({tv.width * 100f:0} by {tv.height * 100f:0} cm), {ViewingDistance(tv):0.0} m from your eyes on the STAND mark.";
        }
    }
}
