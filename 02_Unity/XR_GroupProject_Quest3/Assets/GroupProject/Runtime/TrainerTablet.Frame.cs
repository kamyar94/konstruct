using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace XRE.GroupProject
{
    // The tablet's frame controls on a second canvas: Stay in view, Dock the HUD, wand use, Recentre
    public sealed partial class TrainerTablet
    {
        public const float TabWidth = 276f, TabHeight = 64f, TabRadius = 20f, TabFont = 24f, TabSwitchX = 14f, TabLabelX = 82f;
        public const float StayTabX = 24f, DockTabX = 700f, GripLeft = 330f, GripRight = 670f;
        public const float StripFont = 22f, WandsTabX = 24f, WandsTabWidth = 462f, TrackInset = 6f;
        public const float RecentreTabX = 498f, RecentreTabWidth = 190f, RecentreMark = 30f, RecentreGap = 10f;
        public const string RecentreWord = "Recentre";
        public static readonly string[] WandsUseWords = { "Auto", "Hands only", "Wands" };
        const float TabletWidth = 1000f, TabletHeight = 760f;

        sealed class FrameTabView
        {
            public RectTransform Root;
            public Image Fill, FillBottom, Track, TrackFill, Knob;
            public TMP_Text Label;
            public bool? On;
        }

        RectTransform frameControls;
        FrameTabView stayTab, dockTab, predictTab;
        Button recentreTab;
        UiSegments wandsUse;
        PanelStayInView stay;
        HudWing wing;

        public PanelStayInView StayInView => stay;
        public HudWing Wing => wing;
        public RectTransform FrameControls => frameControls;
        public bool StayInViewShown => stayTab != null && stayTab.On == true;
        public bool DockHudShown => dockTab != null && dockTab.On == true;
        public int WandsUseShown => wandsUse != null ? wandsUse.Selected : -1;
        public RectTransform StayTab => stayTab?.Root;
        public RectTransform DockTab => dockTab?.Root;
        public bool PredictHandsShown => predictTab != null && predictTab.On == true;
        public Button RecentreTab => recentreTab;

        void BuildFrame()
        {
            var go = new GameObject("Frame Controls", typeof(RectTransform));
            frameControls = (RectTransform)go.transform;
            frameControls.SetParent(area, false);
            UiKit.Fill(frameControls);
            go.AddComponent<Canvas>();
            go.AddComponent<GraphicRaycaster>();
            go.AddComponent<TrackedDeviceGraphicRaycaster>();
            stayTab = FrameTab("Stay In View", "Stay in view", StayTabX, -TabHeight, false, () => flow?.SetStayInView(!(flow.Cues?.stayInView ?? true)));
            dockTab = FrameTab("Dock The HUD", "Dock the HUD", DockTabX, -TabHeight, false, () => flow?.SetDockHud(!(flow.Cues?.dockHud ?? false)));
            var wandsTab = UiKit.Rect(frameControls, "Wands Tab", new Vector2(WandsTabX, TabletHeight), new Vector2(WandsTabWidth, TabHeight));
            wandsTabRoot = wandsTab;
            TabFill(wandsTab, WandsTabWidth, true, out _, out _);
            predictTab = FrameTab("Predict Hands", "Predict hands", DockTabX, TabletHeight, true, () => MenuSettings.SetPredictHands(!MenuSettings.Current.predict_hands));
            recentreTab = RecentreFrameTab();
            wandsUse = new UiSegments(wandsTab, "Wands Use", new Vector2(TrackInset, TrackInset), new Vector2(WandsTabWidth - 2f * TrackInset, TabHeight - 2f * TrackInset),
                WandsUseWords, null, i =>
                {
                    HandsOnlyMode.Choose(i == 1 ? HandsOnlyMode.Choice.On : i == 2 ? HandsOnlyMode.Choice.Off : HandsOnlyMode.Choice.Auto);
                    UpdateFrame();
                }, StripFont);
            if (IteScene.Current == IteScene.Kind.Desktop) go.SetActive(false);
            wing = HudWing.Build(area);
            var handle = GetComponentInParent<PanelHandle>();
            if (handle != null)
            {
                stay = handle.GetComponent<PanelStayInView>() ?? handle.gameObject.AddComponent<PanelStayInView>();
                handle.Released += () => { if (wing != null && wing.Shown) wing.ChooseSide(); };
            }
            UpdateFrame();
        }

        // A tab on the frame's edge
        FrameTabView FrameTab(string name, string text, float x, float y, bool hanging, System.Action toggle)
        {
            var v = new FrameTabView();
            v.Root = UiKit.Rect(frameControls, name, new Vector2(x, y), new Vector2(TabWidth, TabHeight));
            var hit = v.Root.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            TabFill(v.Root, TabWidth, hanging, out v.Fill, out v.FillBottom);
            v.Track = UiKit.Block(v.Root, "Switch", new Vector2(TabSwitchX, (TabHeight - 32f) / 2f), new Vector2(56f, 32f), UiKit.LineStrong, 16f);
            v.TrackFill = UiKit.Block(v.Track.transform, "Track", Vector2.zero, new Vector2(56f, 32f), UiKit.Surface3, 14f);
            UiKit.InsetIn(v.TrackFill.rectTransform, 2f);
            v.Knob = UiKit.Circle(v.Track.transform, "Knob", new Vector2(4f, 4f), 24f, UiKit.Muted);
            v.Label = UiKit.OneLine(v.Root, "Label", text, new Vector2(TabLabelX, 0f), new Vector2(TabWidth - TabLabelX - TabSwitchX, TabHeight), TabFont, UiKit.Muted, true);
            foreach (var g in v.Root.GetComponentsInChildren<Graphic>(true)) if (g != hit) g.raycastTarget = false;
            var tab = v.Root.gameObject.AddComponent<FrameTab>();
            tab.Init(v.Fill, v.FillBottom, () =>
            {
                toggle();
                UpdateFrame();
            });
            return v;
        }

        Button RecentreFrameTab()
        {
            var root = UiKit.Rect(frameControls, RecentreWord, new Vector2(RecentreTabX, TabletHeight), new Vector2(RecentreTabWidth, TabHeight));
            var hit = root.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            TabFill(root, RecentreTabWidth, true, out var fill, out var square);
            float words = Mathf.Ceil(UiKit.TextWidth(RecentreWord, TabFont, true)) + 4f;
            float x = (RecentreTabWidth - RecentreMark - RecentreGap - words) / 2f;
            var mark = UiKit.Shapes(root, "Mark", new Vector2(x, (TabHeight - RecentreMark) / 2f), new Vector2(RecentreMark, RecentreMark));
            DrawRecentreMark(mark, RecentreMark, UiKit.AccentHover);
            float labelX = x + RecentreMark + RecentreGap;
            UiKit.OneLine(root, "Label", RecentreWord, new Vector2(labelX, 0f), new Vector2(RecentreTabWidth - 8f - labelX, TabHeight), TabFont, UiKit.Text, true);
            foreach (var g in root.GetComponentsInChildren<Graphic>(true)) if (g != hit) g.raycastTarget = false;
            var b = root.gameObject.AddComponent<Button>();
            b.targetGraphic = hit;
            b.transition = Selectable.Transition.None;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(() => aligner?.RecentreOnUser());
            root.gameObject.AddComponent<FrameTab>().Init(fill, square, null);
            VoiceWords.Add(b);
            return b;
        }

        // The recentre mark in a size-by-size box
        public static void DrawRecentreMark(UiShapes g, float size, Color colour)
        {
            float m = size, r = m * 0.38f, w = m * 0.09f;
            var c = new Vector2(m * 0.5f, m * 0.5f);
            g.Clear();
            DrawTurnArrow(g, c, r, w, colour);
            g.Disc(c, m * 0.12f, colour);
            g.Commit();
        }

        static void DrawTurnArrow(UiShapes g, Vector2 c, float r, float w, Color colour)
        {
            const float from = -20f, to = 290f;
            g.Arc(c, r, from, to, w, colour);
            float a = to * Mathf.Deg2Rad;
            var radial = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var ahead = new Vector2(-Mathf.Sin(a), Mathf.Cos(a));
            Vector2 end = c + radial * r;
            g.Triangle(end + ahead * w * 2.2f, end - radial * w * 2f, end + radial * w * 2f, colour);
        }

        // A tab's body in the frame's colour
        static void TabFill(RectTransform root, float width, bool hanging, out Image fill, out Image square)
        {
            fill = UiKit.Block(root, "Fill", Vector2.zero, new Vector2(width, TabHeight), UiKit.Backdrop, TabRadius);
            square = UiKit.Block(root, "Fill Square", new Vector2(0f, hanging ? 0f : TabHeight / 2f), new Vector2(width, TabHeight / 2f), UiKit.Backdrop, 0f);
            fill.raycastTarget = square.raycastTarget = false;
        }

        static void SetTab(FrameTabView v, bool on)
        {
            if (v == null || v.On == on) return;
            v.On = on;
            v.Track.color = on ? UiKit.Accent : UiKit.LineStrong;
            v.TrackFill.color = on ? UiKit.Accent : UiKit.Surface3;
            v.Knob.color = on ? UiKit.AccentInk : UiKit.Muted;
            v.Knob.rectTransform.anchoredPosition = new Vector2(on ? 56f - 4f - 24f : 4f, -4f);
            v.Label.color = on ? UiKit.Text : UiKit.Muted;
        }

        void UpdateFrame()
        {
            var cues = flow != null ? flow.Cues : null;
            SetTab(stayTab, cues == null || cues.stayInView);
            SetTab(dockTab, cues != null && cues.dockHud);
            SetTab(predictTab, MenuSettings.Current.predict_hands);
            var c = HandsOnlyMode.Chosen;
            int i = c == HandsOnlyMode.Choice.On ? 1 : c == HandsOnlyMode.Choice.Off ? 2 : 0;
            if (wandsUse != null && wandsUse.Selected != i) wandsUse.Select(i);
            UpdateQuestFrame();
        }
    }

    // A frame tab as a target
    [DisallowMultipleComponent]
    public sealed class FrameTab : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        Image fill, fillBottom;
        System.Action press;

        public bool Hovered { get; private set; }

        public void Init(Image f, Image fb, System.Action onPress)
        {
            fill = f;
            fillBottom = fb;
            press = onPress;
        }

        void Paint()
        {
            Color c = Hovered ? UiKit.SurfaceHover : UiKit.Backdrop;
            if (fill != null) fill.color = c;
            if (fillBottom != null) fillBottom.color = c;
        }

        public void OnPointerEnter(PointerEventData e)
        {
            Hovered = true;
            UiSound.Hover(e);
            Paint();
        }

        public void OnPointerExit(PointerEventData e)
        {
            Hovered = false;
            Paint();
        }

        public void OnPointerClick(PointerEventData e)
        {
            UiSound.Click(e);
            SnapTick.Pulse(SnapTick.HandOf(e), UiSound.HoverPulse, UiSound.HoverPulseSeconds);
            press?.Invoke();
        }

        // For the tests
        public void Press() => press?.Invoke();

        void OnDisable()
        {
            Hovered = false;
            Paint();
        }
    }
}
