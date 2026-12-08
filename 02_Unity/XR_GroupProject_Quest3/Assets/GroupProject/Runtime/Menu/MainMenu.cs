using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The setup main menu shown in a laptop window before the headset, with a sidebar of sections
    public sealed partial class MainMenu : MonoBehaviour
    {
        public enum Section { Status, Room, Cameras, Calibrate, Objects, Trainee, Place, Refine, Start }

        public static readonly string[] SectionNames = { "Status", "Room", "Cameras", "Calibrate", "Real objects", "Trainee and task", "Place object", "Refine", "Start VR" };
        static readonly string[] SectionLines =
        {
            "Everything the trainer needs, checked before you put on the headset.", "The real room as the headset and the cameras see it.",
            "Live pictures from every camera.", "Look at the board with the headset, then one press.",
            RealObjectsSection.Line, "Who trains, and what. Remembered for next time.", "Put the Box where the cameras see it best, then start.",
            RefineTitleLine, "Everything is set. The headset takes it from here.",
        };
        // The sidebar's icons, in the sections' order
        static readonly string[] NavIcons = { "status", "room", "cameras", "calibrate", "objects", "trainee", "target", "refine", "headset" };

        public const float RefWidth = 1280f, RefHeight = 800f, SideWidth = 256f, PageWidth = 1000f, PageHeight = 760f;
        // The section's page
        public const float BodyLeft = SideWidth + 36f, BodyTop = 104f, BodyWidth = RefWidth - SideWidth - 72f, BodyHeight = RefHeight - BodyTop - 30f;
        const float SideInset = 18f, RowTop = 82f, RowHeight = 52f, RowGap = 4f;

        public static readonly Color SideFill = UiKit.Hex("#0E141B"), SideLine = UiKit.Hex("#18212B"), HiVis = UiKit.Hex("#F2C230"),
            Text2 = UiKit.Hex("#C9D3DE"), Grid = UiKit.Hex("#151D26");

        // A tab of a section
        public struct Tab
        {
            public string Label;
            public TrainerTablet.Page Page;
            public bool Own;
            public Tab(string label, TrainerTablet.Page page) { Label = label; Page = page; Own = false; }
            public static Tab OwnPanel(string label) => new Tab { Label = label, Own = true };
        }

        sealed class NavRow
        {
            public Button Button;
            public Image Active, Bar;
            public UiShapes Icon;
            public TMP_Text Name;
            public MiniChip Chip;
        }

        public static MainMenu Active { get; private set; }
        // Whether this scene has the main menu
        public static bool WantedHere => Application.isPlaying && IteScene.Instance != null && IteScene.Current == IteScene.Kind.VR;

        TrainerTablet tablet;
        Canvas canvas;
        MenuScaler scaler;
        RectTransform root, body, pageHost, pageArea, tabsRow, inVr;
        readonly Dictionary<Section, RectTransform> own = new Dictionary<Section, RectTransform>();
        readonly List<NavRow> nav = new List<NavRow>();
        readonly List<Button> tabButtons = new List<Button>();
        TMP_Text title, titleLine, sessionLine, inVrSession, inVrStatus;
        MiniChip readyChip;
        Button startButton;
        Section section = Section.Status;
        Tab shownTab;
        float nextChips;
        readonly MenuStatus.Chip[] chips = new MenuStatus.Chip[9];
        MenuStatus.Readiness readiness;

        public RectTransform PageArea => pageArea;
        public bool Visible => root != null && root.gameObject.activeSelf;
        public bool InHeadset => inVr != null && inVr.gameObject.activeSelf;
        public Section Current => section;
        public string CurrentTab => shownTab.Label ?? "";
        public bool OwnsCalibrate => own.ContainsKey(Section.Calibrate);
        public TrainerTablet Tablet => tablet;
        public MenuStatus.Chip ChipOf(Section s) => chips[(int)s];
        public MenuStatus.Readiness Readiness => readiness;
        public bool WantsCameras => Visible && (section == Section.Status || section == Section.Cameras || section == Section.Calibrate || section == Section.Place);

        // The tabs of each section
        public static Tab[] TabsOf(Section s)
        {
            switch (s)
            {
                case Section.Status: return new[] { Tab.OwnPanel("Checks"), Tab.OwnPanel("Services") };
                case Section.Room: return new[] { Tab.OwnPanel("Room") };
                case Section.Cameras: return new[] { Tab.OwnPanel("Pictures"), Tab.OwnPanel("Body views") };
                case Section.Calibrate when Quest: return new[] { Tab.OwnPanel(QuestCalibrateTab) };
                case Section.Calibrate:
                    return MenuSettings.CalibrateFallbackViews
                        ? new[] { Tab.OwnPanel(BoardTab), Tab.OwnPanel(AlignTab), new Tab("Sensors", TrainerTablet.Page.Calibrating), new Tab("Step by step", TrainerTablet.Page.Calibration) }
                        : new[] { Tab.OwnPanel(BoardTab), Tab.OwnPanel(AlignTab) };
                case Section.Objects: return new[] { Tab.OwnPanel("Real objects") };
                case Section.Trainee: return new[] { Tab.OwnPanel("Trainee and task") };
                case Section.Place: return new[] { Tab.OwnPanel(PlaceTab) };
                case Section.Refine: return new[] { Tab.OwnPanel(RefineTabLabel) };
                default: return new[] { Tab.OwnPanel(StartTab) };
            }
        }

        // The section a setup page belongs to
        public static Section SectionOf(TrainerTablet.Page p)
        {
            switch (p)
            {
                case TrainerTablet.Page.SystemCheck:
                case TrainerTablet.Page.Tracking: return Section.Status;
                case TrainerTablet.Page.Feeds:
                case TrainerTablet.Page.Cameras:
                case TrainerTablet.Page.BodyViews: return Section.Cameras;
                default: return Section.Calibrate;
            }
        }

        // A section's title over its page
        string TitleOf(Section s) => s == Section.Objects && objects != null && objects.EditorOpen ? objects.HeaderTitle
            : s == Section.Place ? PlaceList.Title(placeChoices.Count) : SectionNames[(int)s];

        public static MainMenu Create(TrainerTablet tablet)
        {
            var go = new GameObject("Main Menu", typeof(RectTransform));
            go.layer = 5;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            var scaler = go.AddComponent<MenuScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(RefWidth, RefHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            go.AddComponent<GraphicRaycaster>();
            var menu = go.AddComponent<MainMenu>();
            menu.tablet = tablet;
            menu.canvas = canvas;
            menu.scaler = scaler;
            menu.Build((RectTransform)go.transform);
            Active = menu;
            return menu;
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
            RefineService.RunEnded -= OnRunEnded;
        }

        void Build(RectTransform rt)
        {
            UiKit.Rounded = UiSprites.Rounded;
            if (FindFirstObjectByType<SurfaceBlocks>() == null) new GameObject("Surface Blocks").AddComponent<SurfaceBlocks>();
            measurer = UiKit.Label(rt, "Text Measure", "", Vector2.zero, Vector2.zero, 12f);
            measurer.color = new Color(0f, 0f, 0f, 0f);
            measurer.textWrappingMode = TextWrappingModes.NoWrap;
            var bg = UiKit.Rect(rt, "Background", Vector2.zero, Vector2.zero);
            UiKit.Fill(bg);
            backdrop = bg.gameObject.AddComponent<Image>();
            backdrop.color = UiKit.Backdrop;
            root = UiKit.Rect(rt, "Window", Vector2.zero, new Vector2(RefWidth, RefHeight));
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
            root.anchoredPosition = Vector2.zero;
            root.gameObject.AddComponent<Image>().color = UiKit.Backdrop;
            bg.SetParent(rt, false);
            bg.SetAsFirstSibling();
            BuildSidebar();

            title = UiKit.OneLine(root, "Title", "", new Vector2(BodyLeft, 28f), new Vector2(BodyWidth, 38f), 28f, UiKit.Text, true);
            titleLine = UiKit.OneLine(root, "Title Line", "", new Vector2(BodyLeft, 68f), new Vector2(BodyWidth, 22f), 14f, UiKit.Muted);
            tabsRow = UiKit.Rect(root, "Tabs", new Vector2(BodyLeft, HeaderTop), new Vector2(BodyWidth, 38f));
            runChecks = UiKit.Button(tabsRow, "Run All Checks", "Run all checks", Vector2.zero, new Vector2(140f, 38f), UiVariant.MenuSecondary, () => tablet.RunChecks(), 13f, 10f);
            FitButton(runChecks, 120f);
            runChecks.gameObject.SetActive(false);
            registerObject = UiKit.Button(tabsRow, "Register An Object", "Register an object", Vector2.zero, new Vector2(160f, 38f), UiVariant.MenuSecondary,
                () => objects?.NewObject(), 13f, 10f);
            FitButton(registerObject, 140f);
            registerObject.gameObject.SetActive(false);
            checkRoom = UiKit.Button(tabsRow, "Check The Room", "Check the room", Vector2.zero, new Vector2(140f, 38f), UiVariant.MenuSecondary,
                () => tablet.Calibration?.Run(VrCalibration.Step.Room), 13f, 10f);
            FitButton(checkRoom, 120f);
            checkRoom.gameObject.SetActive(false);
            body = UiKit.Rect(root, "Body", new Vector2(BodyLeft, BodyTop), new Vector2(BodyWidth, BodyHeight));
            float scale = Mathf.Min(BodyWidth / PageWidth, BodyHeight / PageHeight);
            pageHost = UiKit.Rect(body, "Pages Host", new Vector2((BodyWidth - PageWidth * scale) / 2f, 0f), new Vector2(PageWidth, PageHeight));
            pageHost.localScale = Vector3.one * scale;
            var face = UiKit.Block(pageHost, "Surface", Vector2.zero, new Vector2(PageWidth, PageHeight), UiKit.Surface, UiKit.RadiusPanel);
            face.raycastTarget = true;
            pageArea = UiKit.Rect(pageHost, "Pages", Vector2.zero, new Vector2(PageWidth, PageHeight));
            BuildInHeadset(rt);
            // Over every page, the headset's too
            BuildRefining(rt);
        }

        void BuildSidebar()
        {
            var side = UiKit.Rect(root, "Sidebar", Vector2.zero, new Vector2(SideWidth, RefHeight));
            side.gameObject.AddComponent<Image>().color = SideFill;
            UiKit.Block(side, "Border", new Vector2(SideWidth - 1f, 0f), new Vector2(1f, RefHeight), SideLine, 0f);
            UiKit.Block(side, "Mark", new Vector2(24f, 26f), new Vector2(34f, 34f), UiKit.Accent, 10f);
            var glyph = UiKit.Shapes(side, "Mark Glyph", new Vector2(24f, 26f), new Vector2(34f, 34f));
            glyph.Disc(new Vector2(17f, 9f), 3.5f, UiKit.AccentInk);
            glyph.Line(new Vector2(17f, 13f), new Vector2(17f, 22f), 3f, UiKit.AccentInk);
            glyph.Line(new Vector2(17f, 22f), new Vector2(12f, 28f), 3f, UiKit.AccentInk);
            glyph.Line(new Vector2(17f, 22f), new Vector2(22f, 28f), 3f, UiKit.AccentInk);
            glyph.Line(new Vector2(10f, 16f), new Vector2(24f, 16f), 3f, UiKit.AccentInk);
            glyph.Commit();
            UiKit.OneLine(side, "Name", UiCopy.TrainerName, new Vector2(70f, 24f), new Vector2(SideWidth - 70f - SideInset, 22f), 17f, UiKit.Text, true);
            UiKit.OneLine(side, "Setup", "Setup", new Vector2(70f, 45f), new Vector2(SideWidth - 70f - SideInset, 16f), 12f, UiKit.Muted);

            for (int i = 0; i < SectionNames.Length; i++)
            {
                var s = (Section)i;
                var row = new NavRow();
                var rt = UiKit.Rect(side, "Section " + SectionNames[i], new Vector2(SideInset, RowTop + i * (RowHeight + RowGap)), new Vector2(SideWidth - 2f * SideInset, RowHeight));
                var hit = rt.gameObject.AddComponent<Image>();
                hit.color = new Color(0f, 0f, 0f, 0f);
                row.Button = rt.gameObject.AddComponent<Button>();
                row.Button.transition = Selectable.Transition.None;
                row.Button.navigation = new Navigation { mode = Navigation.Mode.None };
                row.Button.onClick.AddListener(() => Open(s));
                row.Active = UiKit.Block(rt, "Active", Vector2.zero, rt.sizeDelta, UiKit.Surface2, 12f);
                row.Bar = UiKit.Block(rt, "Bar", new Vector2(0f, 12f), new Vector2(3f, RowHeight - 24f), UiKit.Accent, 1.5f);
                row.Icon = UiKit.Shapes(rt, "Icon", new Vector2(14f, 15f), new Vector2(22f, 22f));
                row.Name = UiKit.OneLine(rt, "Name", SectionNames[i], new Vector2(48f, 0f), new Vector2(rt.sizeDelta.x - 48f - 12f, RowHeight), 15f, Text2);
                row.Name.textWrappingMode = TextWrappingModes.NoWrap;
                UiKit.SemiBold(row.Name);   // Bold when its section is open
                row.Chip = new MiniChip(rt, "Chip", rt.sizeDelta.x - 12f, (RowHeight - MiniChip.Height) / 2f, true, 12f);
                row.Chip.Squeeze(row.Name);
                nav.Add(row);
            }

            var foot = UiKit.Card(side, "Foot", new Vector2(SideInset, RefHeight - 22f - 152f), new Vector2(SideWidth - 2f * SideInset, 152f), UiKit.Surface, 16f);
            readyChip = new MiniChip(foot.transform, "Ready", 16f, 16f, false);
            sessionLine = UiKit.Paragraph(foot.transform, "Session", "", new Vector2(16f, 44f), new Vector2(SideWidth - 2f * SideInset - 32f, 34f), 12f, UiKit.Muted);
            sessionLine.lineSpacing = 0f;
            startButton = UiKit.Button(foot.transform, "Start VR", "Start VR", new Vector2(16f, 88f), new Vector2(SideWidth - 2f * SideInset - 32f, 48f), UiVariant.Primary,
                () => Open(Section.Start), 15f, 12f);
        }

        // While the headset is in use
        void BuildInHeadset(RectTransform rt) => BuildHeadsetPage(rt);

        const string HeadsetOutline = "M30 48 C30 30 46 22 66 22 H194 C214 22 230 30 230 48 V86 C230 104 216 114 198 114 H170 L150 94 H110 L90 114 H62 C44 114 30 104 30 86 Z";
        const string HeadsetVisor = "M48 52 C48 42 56 38 68 38 H192 C204 38 212 42 212 52 V80 C212 90 206 96 196 96 H174 L156 78 H104 L86 96 H64 C54 96 48 90 48 80 Z";

        public static void DrawHeadset(UiShapes g)
        {
            var size = g.rectTransform.sizeDelta;
            float s = Mathf.Min(size.x / 260f, size.y / 150f);
            Vector2 off = new Vector2((size.x - 260f * s) / 2f, (size.y - 150f * s) / 2f);
            Vector2 P(Vector2 v) => off + v * s;
            g.Clear();
            var shadow = new Color(0f, 0f, 0f, 0.35f);
            Vector2 sc = P(new Vector2(130f, 132f));
            for (int i = 0; i < 24; i++)
            {
                float a0 = i * Mathf.PI * 2f / 24f, a1 = (i + 1) * Mathf.PI * 2f / 24f;
                g.Triangle(sc, sc + new Vector2(Mathf.Cos(a0) * 96f, Mathf.Sin(a0) * 10f) * s, sc + new Vector2(Mathf.Cos(a1) * 96f, Mathf.Sin(a1) * 10f) * s, shadow);
            }
            void Fill(string d, Color c, Vector2 centre)
            {
                foreach (var run in MenuIcons.Path(d))
                    for (int i = 1; i < run.Count; i++) g.Triangle(P(centre), P(run[i - 1]), P(run[i]), c);
            }
            void Stroke(string d, float width, Color c)
            {
                foreach (var run in MenuIcons.Path(d))
                {
                    var pts = new List<Vector2>();
                    foreach (var v in run) pts.Add(P(v));
                    g.Polyline(pts, width * s, c);
                }
            }
            // The straps, behind the body
            Stroke("M30 60 C12 62 6 72 6 84", 8f, UiKit.LineStrong);
            Stroke("M230 60 C248 62 254 72 254 84", 8f, UiKit.LineStrong);
            Fill(HeadsetOutline, UiKit.Hex("#1C242E"), new Vector2(130f, 62f));
            Fill(HeadsetVisor, UiKit.Inset, new Vector2(130f, 62f));
            Stroke(HeadsetOutline, 3f, UiKit.Accent);
            var lens = new Color(UiKit.Accent.r, UiKit.Accent.g, UiKit.Accent.b, 0.5f);
            g.Ring(P(new Vector2(92f, 66f)), 10f * s, 2f * s, lens);
            g.Ring(P(new Vector2(168f, 66f)), 10f * s, 2f * s, lens);
            g.Commit();
        }

        public void TabletBuilt()
        {
            var status = OwnPanel(Section.Status);
            BuildStatus(SubPanel(status, Section.Status, "Checks"));
            BuildServices(SubPanel(status, Section.Status, "Services"));
            BuildRoom(OwnPanel(Section.Room));
            BuildCameras(OwnPanel(Section.Cameras));
            var calibrate = OwnPanel(Section.Calibrate);
            BuildCalibrate(SubPanel(calibrate, Section.Calibrate, BoardTab));
            BuildAlign(SubPanel(calibrate, Section.Calibrate, AlignTab));
            BuildObjects(OwnPanel(Section.Objects));
            BuildTrainee(OwnPanel(Section.Trainee));
            BuildPlacement(OwnPanel(Section.Place));
            BuildRefineTab(OwnPanel(Section.Refine));
            BuildStart(OwnPanel(Section.Start));
            for (int i = 0; i < nav.Count; i++) MenuIcons.Draw(nav[i].Icon, NavIcons[i], Text2);
            UiKit.GammaVertexColours(canvas);
            Open(Section.Status);
        }

        RectTransform OwnPanel(Section s)
        {
            var rt = UiKit.Rect(body, SectionNames[(int)s] + " Panel", Vector2.zero, new Vector2(BodyWidth, BodyHeight));
            rt.gameObject.SetActive(false);
            own[s] = rt;
            return rt;
        }

        readonly Dictionary<Section, Dictionary<string, RectTransform>> subPanels = new Dictionary<Section, Dictionary<string, RectTransform>>();

        // Calibrate's board page
        const string BoardTab = "Board and wands";

        RectTransform SubPanel(RectTransform panel, Section s, string label)
        {
            var rt = UiKit.Rect(panel, label, Vector2.zero, new Vector2(BodyWidth, BodyHeight));
            if (!subPanels.TryGetValue(s, out var subs)) subPanels[s] = subs = new Dictionary<string, RectTransform>();
            subs[label] = rt;
            return rt;
        }

        bool OwnShowing(Section s, string label = null) =>
            own.TryGetValue(s, out var panel) && panel.gameObject.activeInHierarchy && (label == null || (shownTab.Own && shownTab.Label == label));

        RealObjectsSection objects;

        void BuildObjects(RectTransform panel)
        {
            float scale = Mathf.Min(BodyWidth / RealObjectsSection.Width, BodyHeight / RealObjectsSection.Height);
            var inner = UiKit.Rect(panel, "Section", new Vector2((BodyWidth - RealObjectsSection.Width * scale) / 2f, 0f), new Vector2(RealObjectsSection.Width, RealObjectsSection.Height));
            inner.localScale = Vector3.one * scale;
            objects = RealObjectsSection.Create(inner);
        }

        public void Open(Section s)
        {
            Dress(root);
            if (measurer != null) measurer.textPreprocessor = NoBreakUnits.Instance;
            if (!Visible) ShowMenu();
            section = s;
            var tabs = TabsOf(s);
            LayTabs(tabs);
            OpenTab(tabs[0]);
            MarkNav();
        }

        // The window's own text under a part
        void Dress(Transform part)
        {
            NoBreakUnits.Use(part);
            UiKit.DesignWeights(part, pageArea);
        }

        // Back to where a section starts
        public void OpenSectionHome() => Open(section);

        public void OpenTab(Tab t)
        {
            shownTab = t;
            if (t.Own)
            {
                tablet.HideSetupPages();
                pageHost.gameObject.SetActive(false);
                foreach (var kv in own) kv.Value.gameObject.SetActive(kv.Key == section);
                if (subPanels.TryGetValue(section, out var subs))
                    foreach (var kv in subs) kv.Value.gameObject.SetActive(kv.Key == t.Label || (kv.Key == BoardTab && t.Label == QuestCalibrateTab));
            }
            else
            {
                foreach (var kv in own) kv.Value.gameObject.SetActive(false);
                pageHost.gameObject.SetActive(true);
                tablet.Show(t.Page);
            }
            title.text = TitleOf(section);
            titleLine.text = SectionLine(section);
            MarkTabs();
        }

        // The section's line under its name
        string SectionLine(Section s) =>
            s == Section.Start && !readiness.Ready ? "Not everything is set. You can still start."
            : s == Section.Calibrate && shownTab.Own && shownTab.Label == AlignTab ? AlignRules.Line
            : s == Section.Place ? PlaceList.Line(placeChoices.Count, placeName)
            : s == Section.Objects && objects != null ? objects.HeaderLine
            : s == Section.Calibrate && Quest ? QuestCalibrateLine : SectionLines[(int)s];

        public void Showing(TrainerTablet.Page p)
        {
            foreach (var kv in own) if (kv.Value.gameObject.activeSelf) kv.Value.gameObject.SetActive(false);
            pageHost.gameObject.SetActive(true);
            var s = SectionOf(p);
            if (s != section)
            {
                section = s;
                LayTabs(TabsOf(s));
                MarkNav();
            }
            var tabs = TabsOf(s);
            shownTab = System.Array.Find(tabs, t => !t.Own && t.Page == p);
            if (shownTab.Label == null) shownTab = new Tab(p.ToString(), p);
            title.text = TitleOf(section);
            titleLine.text = SectionLines[(int)section];
            MarkTabs();
        }

        void LayTabs(Tab[] tabs)
        {
            foreach (var b in tabButtons) Destroy(b.gameObject);
            tabButtons.Clear();
            if (switchTrack != null) Destroy(switchTrack.gameObject);
            switchTrack = null;
            float left = tabsRow.sizeDelta.x;
            if (tabs.Length >= 2)
            {
                const float pad = 3f, partH = 30f;
                var parts = new List<Button>();
                float total = 0f;
                for (int i = 0; i < tabs.Length; i++)
                {
                    var tab = tabs[i];
                    var b = UiKit.Button(tabsRow, "Tab " + tab.Label, tab.Label, Vector2.zero, new Vector2(80f, partH), UiVariant.Switch, () => OpenTab(tab), 13f, 8f);
                    var t = b.GetComponent<UiSkin>().Text;
                    t.margin = new Vector4(14f, 0f, 14f, 0f);
                    total += FitButton(b, 56f);
                    parts.Add(b);
                }
                float trackW = total + 2f * pad, trackX = tabsRow.sizeDelta.x - trackW;
                switchTrack = UiKit.Card(tabsRow, "Switch", new Vector2(trackX, 0f), new Vector2(trackW, partH + 2f * pad), UiKit.Surface2, 11f, UiKit.Line, 1f).rectTransform;
                switchTrack.SetAsFirstSibling();
                float x = pad;
                foreach (var b in parts)
                {
                    b.transform.SetParent(switchTrack, false);
                    var rt = (RectTransform)b.transform;
                    rt.anchoredPosition = new Vector2(x, -pad);
                    x += rt.sizeDelta.x;
                    tabButtons.Add(b);
                }
                left = trackX;
            }
            foreach (var (b, want) in HeaderActions)
            {
                if (b == null) continue;
                b.gameObject.SetActive(want);
                if (!want) continue;
                var rc = (RectTransform)b.transform;
                left -= (left < tabsRow.sizeDelta.x ? 10f : 0f) + rc.sizeDelta.x;
                rc.anchoredPosition = new Vector2(left, -(38f - rc.sizeDelta.y) / 2f);
            }
            string chipWord = HeaderChip(out var chipTone);
            if (headerChip == null) headerChip = new MiniChip(tabsRow, "Header Chip", 0f, (38f - MiniChip.Height) / 2f, false);
            headerChip.Set(chipWord, chipTone);
            headerChipWord = chipWord;
            if (headerChip.Shown)
            {
                left -= (left < tabsRow.sizeDelta.x ? 12f : 0f) + headerChip.Width;
                headerChip.MoveTo(left);
            }
            title.rectTransform.sizeDelta = new Vector2(Mathf.Max(120f, left - 24f), title.rectTransform.sizeDelta.y);
            titleLine.rectTransform.sizeDelta = new Vector2(Mathf.Max(120f, left - 24f), titleLine.rectTransform.sizeDelta.y);
        }

        const float HeaderTop = 52f;
        RectTransform switchTrack;
        MiniChip headerChip;
        string headerChipWord = "";
        Button runChecks, registerObject, checkRoom;
        bool RunChecksWanted => section == Section.Status && shownTab.Own && shownTab.Label == "Checks";
        (Button, bool)[] HeaderActions => new[] { (runChecks, RunChecksWanted), (registerObject, section == Section.Objects && (objects == null || !objects.EditorOpen)), (checkRoom, section == Section.Room && !Quest) };

        void MarkTabs()
        {
            var tabs = TabsOf(section);
            foreach (var (b, want) in HeaderActions)
                if (b != null && b.gameObject.activeSelf != want)
                {
                    LayTabs(tabs);
                    break;
                }
            for (int i = 0; i < tabButtons.Count && i < tabs.Length; i++)
            {
                bool on = tabs[i].Own ? shownTab.Own && shownTab.Label == tabs[i].Label : !shownTab.Own && tabs[i].Page == shownTab.Page;
                UiKit.SetVariant(tabButtons[i], on ? UiVariant.SwitchOn : UiVariant.Switch);
            }
        }

        // Status's Services view, from any section
        void OpenServices()
        {
            if (section != Section.Status) Open(Section.Status);
            OpenTab(TabOf(Section.Status, "Services"));
        }

        // A tab of a section by its label
        public static Tab TabOf(Section s, string label)
        {
            var tabs = TabsOf(s);
            foreach (var t in tabs) if (t.Label == label) return t;
            return tabs[0];
        }

        void MarkNav()
        {
            for (int i = 0; i < nav.Count; i++)
            {
                bool on = i == (int)section;
                nav[i].Active.enabled = on;
                nav[i].Bar.enabled = on;
                nav[i].Name.fontStyle = on ? FontStyles.Bold : FontStyles.Normal;
                nav[i].Name.color = on ? UiKit.Text : Text2;
                MenuIcons.Draw(nav[i].Icon, NavIcons[i], on ? UiKit.Accent : Text2);
            }
        }

        // Start VR
        public void StartVr()
        {
            if (RefineService.Instance.Refining)
            {
                RefineService.Instance.HideRun(false);
                return;
            }
            HideForHeadset();
            Debug.Log("[XRE] Main menu: Start VR.");
            StartChosenTraining();
            if (Quest) tablet.ShowControlsOncePerDay();
        }

        // The window gives way to the headset's panel
        public void HideForHeadset()
        {
            tablet.HideSetupPages();
            StopCalibrating();
            root.gameObject.SetActive(false);
            inVr.gameObject.SetActive(true);
            ApplyLaptopView();
            RefreshInHeadset();
        }

        // Back to setup
        public void ShowMenu()
        {
            LeaveLaptopView();
            inVr.gameObject.SetActive(false);
            root.gameObject.SetActive(true);
            if (shownTab.Label != null) OpenTab(shownTab);
        }

        float inVrAt;

        void Update()
        {
            if (InHeadset)
            {
                if (Time.unscaledTime >= inVrAt)
                {
                    inVrAt = Time.unscaledTime + 1f;
                    RefreshInHeadset();
                }
                return;
            }
            if (!Visible) return;
            TickStatus();
            TickServices();
            TickRoom();
            TickCameras();
            TickJoinNote();
            TickCalibrate();
            TickTrainee();
            TickStart();
            TickPlacement();
            TickAlign();
            TickRefineTab();
            TickMirror();
            TickQuest();
            if (Time.unscaledTime < nextChips) return;
            nextChips = Time.unscaledTime + 0.5f;
            RefreshChips();
        }

        void RefreshInHeadset()
        {
            if (inVrSession == null) return;
            LayNormal();
            RefreshControls();
            ApplyQuestView();
            inVrSession.text = SessionLine();
        }

        string SessionLine()
        {
            string who = SessionWho();
            return who.Length == 0 ? "No trainee chosen" : who + " · " + SessionWhat();
        }

        string SessionWho()
        {
            var flow = tablet.Flow;
            return flow != null && flow.Trainee != null ? flow.Trainee.name : "";
        }

        string SessionWhat() => (chosenTask.Length > 0 ? chosenTask : "No task yet") + " · " + (teachMode ? "Teach" : "Learn");

        // The sidebar's foot
        string SessionFoot()
        {
            string one = SessionLine(), who = SessionWho();
            if (who.Length == 0) return one;
            float room = ((RectTransform)sessionLine.transform).sizeDelta.x - 2f;
            return TextWidth(sessionLine, one) <= room ? one : who + "\n" + SessionWhat();
        }

        ViewsMessage ServiceViews => tablet.Hub != null && tablet.Hub.ViewsAnswering ? tablet.Hub.Views : null;

        void RefreshChips()
        {
            var hub = tablet.Hub;
            var views = ServiceViews;
            var vr = views != null ? views.vr_placement : null;
            var parts = new List<(string, TrackingHub.PartState)>();
            if (hub != null) foreach (var p in hub.Parts) if (ServicePlan.Counts(p.Part.key)) parts.Add((UiCopy.Clean(p.Part.name), p.State));
            var posture = tablet.PostureCheck;
            var voice = tablet.VoiceCheckNow;
            chips[(int)Section.Status] = MenuStatus.Status(parts, posture, voice);
            chips[(int)Section.Room] = RoomChip(vr);
            var sensors = tablet.Sensors;
            if (sensors != null) sensors.WantBoards(0.5f);
            var state = hub != null ? hub.CameraState : null;
            chips[(int)Section.Cameras] = MenuStatus.Cameras(state, sensors != null ? sensors.Boards : null, wands.Running, PlacedCount(state));
            int shownCams = CamerasView.Shown(state).Count;
            if (shownCams > 0) knownCameras = shownCams;
            if (state == null) chips[(int)Section.Cameras] = new MenuStatus.Chip($"0 of {knownCameras}", "The camera service is not answering", UiTone.Caution);
            var cal = MenuStatus.Calibrate(wands.Running, wands.Line, tablet.StatusWord, tablet.StatusTone, tablet.StatusSentence);
            bool holds = CalibrationHolds(vr), ever = TrainerTablet.LastCalibrated.HasValue || (vr != null && vr.by == "board");
            var (word, tone) = MenuStatus.CalibrateWord(wands.Running, ever, holds, LastErrorCm);
            cal.Word = word;
            cal.Tone = tone;
            if (!Quest && !wands.Running && AlignRules.SidebarAlign(alignAnswer))
            {
                cal.Word = "Align";
                cal.Tone = UiTone.Caution;
                cal.Line = "The cameras disagree on the Box: align them with it.";
            }
            questCalBase = cal;
            chips[(int)Section.Calibrate] = QuestCalibrateChip(cal, holds);
            calibrationHolds = holds;
            calibratedEver = ever;
            chips[(int)Section.Objects] = objects != null ? MenuStatus.Objects(objects.Count, objects.StatusLine) : MenuStatus.Objects(0, "");
            var flow = tablet.Flow;
            chips[(int)Section.Trainee] = MenuStatus.Trainee(flow != null && flow.Trainee != null ? flow.Trainee.name : "", chosenTask);
            chips[(int)Section.Start] = new MenuStatus.Chip("", "", UiTone.Resting);
            chips[(int)Section.Place] = PlaceChip();
            chips[(int)Section.Refine] = RefineChip();

            var reader = SteamVrReader.Active;
            bool hmd = false, left = false, right = false;
            if (reader != null && reader.Answering && reader.Latest(out var r) && r.Devices != null)
            {
                hmd = r.Devices.ContainsKey("hmd");
                left = r.Devices.ContainsKey("left");
                right = r.Devices.ContainsKey("right");
            }
            if (Quest) hmd = QuestSetup.HeadTracked;
            bool kinect = false;
            var phonesOff = CamerasView.NotStreaming(state);
            foreach (var c in CamerasView.ShownCameras(state))
                if (c.IsKinect) kinect |= (c.state ?? "").ToLowerInvariant() != "disconnected";
            if (PreviewReady)
            {
                readiness = MenuStatus.Ready(new MenuStatus.Needs
                {
                    PostureAnswering = true, KinectStreaming = true, HeadsetTracked = true, LeftWand = true, RightWand = true,
                    CalibrationHolds = true, CalibratedEver = true, TraineeChosen = true, TaskChosen = true, PhonesLine = "",
                });
            }
            else readiness = MenuStatus.Ready(new MenuStatus.Needs
            {
                PostureAnswering = posture.Tone != UiTone.High,
                KinectStreaming = kinect,
                HeadsetTracked = hmd,
                LeftWand = left,
                RightWand = right,
                CalibrationHolds = holds,
                CalibratedEver = ever,
                TraineeChosen = flow != null && flow.Trainee != null,
                TaskChosen = chosenTaskIndex >= 0,
                VoiceWarns = voice.Warns,
                ListeningWarns = tablet.ListenCheckNow.Warns,
                PhonesLine = phonesOff.Count == 0 ? "" : string.Join(" and ", phonesOff) + (phonesOff.Count == 1 ? " is" : " are") + " not streaming.",
                PlaceLine = chips[(int)Section.Place].Word == "To do" || chips[(int)Section.Place].Word == "Moved" ? chips[(int)Section.Place].Line : "",
            });
            readiness = QuestReadiness(readiness);

            SetStatusChip(OwnShowing(Section.Status, "Checks") && drawnVerdicts != null ? drawnVerdicts : CheckVerdicts(), false);

            if (showingResult && previewing && previewDone && previewFit != null && !float.IsNaN(previewFit.ExpectedErrorCm))
                chips[(int)Section.Calibrate] = QuestCalibrateChip(new MenuStatus.Chip(previewFit.ExpectedErrorCm.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " cm",
                    "", previewTone == UiTone.Safe ? UiTone.Safe : UiTone.Caution), true);
            if (roomPreview != null)
                chips[(int)Section.Room] = roomPreview.MovedBase.Length > 0 ? new MenuStatus.Chip("Moved", roomPreview.BasesText, UiTone.Caution)
                    : new MenuStatus.Chip("Ready", "", UiTone.Safe);
            chips[(int)Section.Room] = QuestRoomChip(chips[(int)Section.Room]);
            if (PreviewReady)
            {
                chips[(int)Section.Status] = QuestStatusChip(new MenuStatus.Chip("Ready", "", UiTone.Safe));
                chips[(int)Section.Room] = QuestRoomChip(new MenuStatus.Chip("Ready", "", UiTone.Safe), true);
                chips[(int)Section.Cameras] = new MenuStatus.Chip($"{knownCameras} of {knownCameras}", "", UiTone.Safe);
                chips[(int)Section.Calibrate] = QuestCalibrateChip(new MenuStatus.Chip("1.2 cm", "", UiTone.Safe), true);
            }
            if (titleLine != null && titleLine.text != SectionLine(section)) titleLine.text = SectionLine(section);
            if (section == Section.Objects)
            {
                if (title != null && title.text != TitleOf(section)) title.text = TitleOf(section);
                if (registerObject != null && registerObject.gameObject.activeSelf == (objects != null && objects.EditorOpen)) MarkTabs();
            }

            for (int i = 0; i < nav.Count; i++)
            {
                var c = chips[i];
                nav[i].Chip.Set(SideChipWord(c.Word), c.Tone == UiTone.High ? UiTone.Caution : c.Tone);
            }
            readyChip.Set(readiness.Word, readiness.Tone);
            // What changed in the setup, in the log
            LogSetupChanges(state);
            if (HeaderChip(out _) != headerChipWord)
            {
                LayTabs(TabsOf(section));
                MarkTabs();
            }
            sessionLine.text = SessionFoot();
            UiKit.SetVariant(startButton, readiness.Ready ? UiVariant.Primary : UiVariant.MenuSecondary);
        }

        int knownCameras = 3;
        // For the tests' pictures
        public bool PreviewReady;
        bool calibrationHolds, calibratedEver;

        // The section's state chip at the header's right
        string HeaderChip(out UiTone tone)
        {
            tone = UiTone.Resting;
            var c = chips[(int)section];
            switch (section)
            {
                case Section.Room:
                    switch (c.Word ?? "")
                    {
                        case "Ready": tone = UiTone.Safe; return "Room ready";
                        case "No link": tone = UiTone.Accent; return "Look at the board";
                        case "Moved": tone = UiTone.Caution; return "Moved since the calibration";
                        case "Off": tone = UiTone.Caution; return "Tracking space off";
                        case "No boundary": tone = UiTone.Caution; return "No boundary";
                        case "Not checked": tone = UiTone.Resting; return "Not checked yet";
                        case "": return "";
                        default:
                            tone = UiTone.Caution;
                            return c.Word.EndsWith(" to fix") ? c.Word : "Not seen";
                    }
                case Section.Cameras:
                    if (string.IsNullOrEmpty(c.Word)) return "";
                    tone = c.Tone == UiTone.Safe ? UiTone.Safe : UiTone.Caution;
                    return c.Word + (wands.Running ? " see the board" : " placed") + (Quest && HeadsetLinkStatus.HasLink ? " · headset linked" : "");
                case Section.Calibrate:
                    if (shownTab.Own && shownTab.Label == AlignTab)
                    {
                        var (alignWord, alignTone) = AlignChip();
                        tone = alignTone;
                        return alignWord;
                    }
                    if (wands.Running) { tone = UiTone.Accent; return "Calibrating"; }
                    if (showingResult)
                    {
                        bool done = previewing ? previewDone : wands.Calibrated;
                        var at = previewing ? previewFinished : wands.Finished;
                        tone = done ? UiTone.Safe : UiTone.Caution;
                        return done ? "Calibrated" + (at.HasValue ? " " + at.Value.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture) : "") : "Not calibrated";
                    }
                    if (!calibratedEver) { tone = UiTone.Caution; return "Not calibrated yet"; }
                    string when = TrainerTablet.LastCalibrated.HasValue ? WhenSaid(TrainerTablet.LastCalibrated.Value) : "";
                    if (calibrationHolds)
                    {
                        tone = UiTone.Safe;
                        return when.Length > 0 ? "Last: " + when : "Calibrated";
                    }
                    tone = UiTone.Caution;
                    return when.Length > 0 ? "Last: " + when + " · redo" : "Calibrate again";
                case Section.Refine:
                    return RefineHeaderChip(out tone);
                default:
                    return "";
            }
        }

        static string WhenSaid(System.DateTime t)
        {
            var today = System.DateTime.Today;
            string clock = t.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
            if (t.Date == today) return "today " + clock;
            if (t.Date == today.AddDays(-1)) return "yesterday " + clock;
            return t.ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture) + " " + clock;
        }

        // The calibration in use holds
        bool CalibrationHolds(VrPlacement vr)
        {
            if (tablet.RoomLinkNow != RoomLink.Current) return false;
            if (vr != null && (vr.stale || vr.BaseMoved)) return false;
            return true;
        }

        MenuStatus.Chip RoomChip(VrPlacement vr)
        {
            var reader = SteamVrReader.Active;
            bool answering = reader != null && reader.Answering;
            var bounds = answering ? reader.Bounds() : null;
            int bases = 0;
            if (answering && reader.Latest(out var r) && r.Devices != null)
                foreach (var k in r.Devices.Keys) if (k.StartsWith("base", System.StringComparison.Ordinal)) bases++;
            var check = TrackingSpaceCheck.Active;
            return MenuStatus.Room(answering, bounds != null ? bounds.Count : 0, bases, check != null && check.Done, check != null && check.Matches,
                check != null ? check.Line : "", vr != null && vr.BaseMoved, vr != null ? vr.bases_text : "");
        }

        // The last calibration's expected error, kept between runs
        const string ErrorKey = "XRE.LastCalibrationErrorCm";
        public static float LastErrorCm
        {
            get => PlayerPrefs.HasKey(ErrorKey) ? PlayerPrefs.GetFloat(ErrorKey) : float.NaN;
            set
            {
                PlayerPrefs.SetFloat(ErrorKey, value);
                PlayerPrefs.Save();
            }
        }

        // Section icons drawn in a 22-unit box

        static void DrawIcon(UiShapes g, Section s, Color c)
        {
            g.Clear();
            switch (s)
            {
                case Section.Status:
                    g.Ring(new Vector2(11f, 11f), 8.5f, 2f, c);
                    g.Line(new Vector2(7f, 11.5f), new Vector2(10f, 14.5f), 2f, c);
                    g.Line(new Vector2(10f, 14.5f), new Vector2(15.5f, 8f), 2f, c);
                    break;
                case Section.Room:
                    g.Polyline(new[] { new Vector2(3f, 5f), new Vector2(19f, 4f), new Vector2(18f, 18f), new Vector2(4f, 18f), new Vector2(3f, 5f) }, 2f, c);
                    g.Disc(new Vector2(11f, 11f), 2f, c);
                    break;
                case Section.Cameras:
                    g.Polyline(new[] { new Vector2(2f, 7f), new Vector2(20f, 7f), new Vector2(20f, 18f), new Vector2(2f, 18f), new Vector2(2f, 7f) }, 2f, c);
                    g.Ring(new Vector2(11f, 12.5f), 3.5f, 2f, c);
                    g.Line(new Vector2(7f, 7f), new Vector2(9f, 4f), 2f, c);
                    g.Line(new Vector2(9f, 4f), new Vector2(13f, 4f), 2f, c);
                    g.Line(new Vector2(13f, 4f), new Vector2(15f, 7f), 2f, c);
                    break;
                case Section.Calibrate:
                    g.Ring(new Vector2(11f, 11f), 7f, 2f, c);
                    g.Line(new Vector2(11f, 1f), new Vector2(11f, 6f), 2f, c);
                    g.Line(new Vector2(11f, 16f), new Vector2(11f, 21f), 2f, c);
                    g.Line(new Vector2(1f, 11f), new Vector2(6f, 11f), 2f, c);
                    g.Line(new Vector2(16f, 11f), new Vector2(21f, 11f), 2f, c);
                    break;
                case Section.Objects:
                    g.Polyline(new[] { new Vector2(4f, 8f), new Vector2(11f, 4f), new Vector2(18f, 8f), new Vector2(18f, 16f), new Vector2(11f, 20f), new Vector2(4f, 16f), new Vector2(4f, 8f) }, 2f, c);
                    g.Line(new Vector2(4f, 8f), new Vector2(11f, 12f), 2f, c);
                    g.Line(new Vector2(18f, 8f), new Vector2(11f, 12f), 2f, c);
                    g.Line(new Vector2(11f, 12f), new Vector2(11f, 20f), 2f, c);
                    break;
                case Section.Trainee:
                    g.Ring(new Vector2(11f, 7f), 4f, 2f, c);
                    g.Arc(new Vector2(11f, 21f), 8f, 200f, 340f, 2f, c);
                    break;
                default:
                    g.Line(new Vector2(3f, 11f), new Vector2(19f, 11f), 10f, c);
                    g.Disc(new Vector2(7.5f, 11f), 2.5f, UiKit.Backdrop);
                    g.Disc(new Vector2(14.5f, 11f), 2.5f, UiKit.Backdrop);
                    break;
            }
            g.Commit();
        }

        // A small status chip

        // A small status chip: a pill with a dot and a word, anchored at its right or left edge
        public sealed class MiniChip
        {
            public const float Height = 24f, Pad = 10f, DotSize = 7f, DotGap = 6f;
            readonly RectTransform root;
            readonly Image outer, fill;
            readonly UiShapes dot;
            readonly TMP_Text label;
            readonly bool right;
            float x;
            readonly float y;
            string word;
            UiTone tone = (UiTone)(-1);
            TMP_Text beside;
            float besideRight;

            public string Word => word ?? "";
            public RectTransform Rect => root;
            public TMP_Text Label => label;
            public bool Shown => root.gameObject.activeSelf;
            public float Width => Shown ? root.sizeDelta.x : 0f;
            // The chip's left and right edges in its parent's units
            public float Left => right ? x - Width : x;
            public float Right => right ? x : x + Width;

            public MiniChip(Transform parent, string name, float x, float y, bool anchorRight = true, float fontSize = 12f)
            {
                right = anchorRight;
                this.x = x;
                this.y = y;
                root = UiKit.Rect(parent, name, new Vector2(x, y), new Vector2(60f, Height));
                outer = root.gameObject.AddComponent<Image>();
                outer.raycastTarget = false;
                UiSprites.Round(outer, Height / 2f);
                fill = UiKit.Rect(root, "Fill", Vector2.zero, root.sizeDelta).gameObject.AddComponent<Image>();
                fill.raycastTarget = false;
                UiSprites.Round(fill, Height / 2f - 1f);
                UiKit.InsetIn(fill.rectTransform, 1f);
                dot = UiKit.Shapes(root, "Dot", new Vector2(Pad, (Height - DotSize) / 2f), new Vector2(DotSize, DotSize));
                dot.Feather = 0.5f;
                label = UiKit.OneLine(root, "Word", "", new Vector2(Pad + DotSize + DotGap, 0f), new Vector2(20f, Height), fontSize, UiKit.Muted, true);
                label.overflowMode = TextOverflowModes.Overflow;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                root.gameObject.SetActive(false);
            }

            // A title in the same parent that ends 10 short of the chip
            public void Squeeze(TMP_Text title)
            {
                beside = title;
                var r = title.rectTransform;
                besideRight = r.anchoredPosition.x + r.sizeDelta.x;
                title.enableAutoSizing = true;
                title.fontSizeMax = title.fontSize;
                title.fontSizeMin = Mathf.Max(12f, title.fontSize - 3f);
                Fit();
            }

            public void Set(string w, UiTone t)
            {
                if (w == word && t == tone) return;
                word = w;
                tone = t;
                bool show = !string.IsNullOrEmpty(w);
                if (root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
                if (show)
                {
                    label.text = w;
                    label.color = t == UiTone.Resting ? Text2 : UiKit.ToneText(t);
                    outer.color = UiKit.ToneBorder(t);
                    fill.color = UiKit.ToneFill(t);
                    Dot(dot, t == UiTone.Resting ? UiKit.Muted : UiKit.ToneColor(t));
                    float text = Mathf.Ceil(TextWidth(label, w)) + 1f;
                    label.rectTransform.sizeDelta = new Vector2(text, Height);
                    root.sizeDelta = new Vector2(Pad + DotSize + DotGap + text + Pad, Height);
                }
                Fit();
            }

            // Moves a left-anchored chip
            public void MoveTo(float left)
            {
                x = left;
                Fit();
            }

            void Fit()
            {
                root.anchoredPosition = new Vector2(right ? x - root.sizeDelta.x : x, -y);
                if (beside == null) return;
                var r = beside.rectTransform;
                float end = Shown && right ? Mathf.Min(besideRight, Left - 10f) : besideRight;
                r.sizeDelta = new Vector2(Mathf.Max(24f, end - r.anchoredPosition.x), r.sizeDelta.y);
            }
        }

        public static void Dot(UiShapes g, Color c)
        {
            float r = g.rectTransform.sizeDelta.x / 2f;
            g.Clear();
            g.Disc(new Vector2(r, r), r - 0.25f, c);
            g.Commit();
        }

        // Chips laid left to right from x, gap apart
        public static void Flow(IEnumerable<MiniChip> chips, float x, float gap = 6f)
        {
            foreach (var c in chips)
            {
                c.MoveTo(x);
                if (c.Shown) x += c.Width + gap;
            }
        }

        // A button as wide as its label, at least min wide
        public static float FitButton(Button b, float min = 0f)
        {
            var skin = b.GetComponent<UiSkin>();
            var t = skin != null ? skin.Text : b.GetComponentInChildren<TMP_Text>(true);
            var rt = (RectTransform)b.transform;
            if (t == null) return rt.sizeDelta.x;
            float w = Mathf.Max(min, Mathf.Ceil(TextWidth(t, t.text)) + t.margin.x + t.margin.z + 4f);
            rt.sizeDelta = new Vector2(w, rt.sizeDelta.y);
            return w;
        }

        static TMP_Text measurer;

        public static float TextWidth(TMP_Text like, string text)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            UiKit.DesignWeight(like);
            if (measurer == null) return Mathf.Max(0f, like.GetPreferredValues(text).x - like.margin.x - like.margin.z);
            measurer.font = like.font;
            measurer.fontSize = like.fontSize;
            measurer.fontStyle = like.fontStyle;
            measurer.fontWeight = like.fontWeight;
            measurer.characterSpacing = like.characterSpacing;
            measurer.enableAutoSizing = false;
            float w = measurer.GetPreferredValues(text).x;
            return w;
        }

        public RectTransform Window => root;
        public RectTransform HeadsetPanel => inVr;
        public Transform[] NotOwn => objects != null ? new Transform[] { pageArea, objects.transform } : new Transform[] { pageArea };
        public Transform ObjectsSection => objects != null ? objects.transform : null;

        // The labels that must always show whole
        public List<TMP_Text> WholeLabels()
        {
            var list = new List<TMP_Text>();
            foreach (var n in nav) list.Add(n.Name);
            foreach (var b in tabButtons) if (b != null) list.Add(b.GetComponent<UiSkin>()?.Text);
            foreach (var c in cards) if (c != null) { list.Add(c.Name); list.Add(c.Source); list.Add(c.Line); }
            foreach (var r in serviceRows) { list.Add(r.Name); list.Add(r.Carries); list.Add(r.Detail); }
            list.Add(heroSentence);
            list.Add(liveLine);
            foreach (var p in startPills) { list.Add(p.Name); list.Add(p.Value); }
            list.Add(checkedAt);
            list.AddRange(wandRowNames);
            list.Add(slopeTitle);
            list.Add(slopeLine);
            if (slopeKnob != null) list.Add(slopeKnob.ValueText);
            list.AddRange(checkNames);
            list.AddRange(checkValues);
            list.AddRange(checkTols);
            list.AddRange(CamerasWholeLabels());
            foreach (var c in cards) if (c != null) list.Add(c.Action.GetComponent<UiSkin>()?.Text);
            foreach (var r in fixRows) list.Add(r.Link.GetComponent<UiSkin>()?.Text);
            foreach (var r in serviceRows) list.Add(r.Toggle.GetComponent<UiSkin>()?.Text);
            if (goTo != null) list.Add(goTo.GetComponent<UiSkin>()?.Text);
            if (pivotButton != null) list.Add(pivotButton.GetComponent<UiSkin>()?.Text);
            list.RemoveAll(t => t == null);
            return list;
        }

        // The window drawn into a picture
        public Texture2D Capture(int width = 1280, int height = 800)
        {
            BeginPicture(width, height);
            try { return PictureNow(); }
            finally { EndPicture(); }
        }

        Camera pictureCam;
        RenderTexture pictureTarget;

        // For the tests
        public void BeginPicture(int width, int height)
        {
            if (Mirroring) return;
            if (pictureCam != null) EndPicture();
            pictureCam = new GameObject("Menu Capture").AddComponent<Camera>();
            pictureCam.transform.position = new Vector3(0f, -5000f, 0f);
            pictureCam.clearFlags = CameraClearFlags.SolidColor;
            pictureCam.backgroundColor = UiKit.Backdrop;
            pictureCam.cullingMask = 1 << 5;
            pictureCam.orthographic = true;
            pictureTarget = new RenderTexture(width, height, 24);
            pictureCam.targetTexture = pictureTarget;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = pictureCam;
            canvas.planeDistance = 1f;
            scaler.FitNow();
            Canvas.ForceUpdateCanvases();
        }

        public Texture2D PictureNow()
        {
            Canvas.ForceUpdateCanvases();
            var cam = Mirroring ? mirrorCam : pictureCam;
            var target = Mirroring ? mirror : pictureTarget;
            cam.Render();
            RenderTexture.active = target;
            var tex = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            return tex;
        }

        // Where a point of the window lands in the picture, in its pixels from the bottom left
        public Vector2 PicturePoint(Vector3 world) => RectTransformUtility.WorldToScreenPoint(Mirroring ? mirrorCam : pictureCam, world);

        public float CanvasScale => canvas.scaleFactor;
        public RectTransform InHeadsetPanel => inVr;

        public void EndPicture()
        {
            if (Mirroring) return;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.worldCamera = null;
            scaler.FitNow();
            if (pictureCam != null)
            {
                pictureCam.targetTexture = null;
                Destroy(pictureCam.gameObject);
            }
            if (pictureTarget != null) Destroy(pictureTarget);
            pictureCam = null;
            pictureTarget = null;
        }
    }
}
