using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The guided calibration, started by Calibrate on the home page
    public sealed partial class TrainerTablet
    {
        const float RowsTop = 116f, RowsBottom = 626f, RowPitchMax = 104f, RowGap = 12f;
        const float RowPad = 22f, RowNameWidth = 250f, RowSegmentsX = 288f, RowSegmentsWidth = 300f, RowStatusX = 604f;
        const float ActionWidth = 216f, ActionHeight = 56f;
        const float DiagramW = 520f, DiagramH = 380f, ConeMetres = 1.5f;
        const string CalibratedKey = "xre_calibrated_at";
        static readonly Color SegmentCurrent = UiKit.Hex("#2C6378");

        sealed class SensorRowView
        {
            public RectTransform Root;
            public Image Outer, Fill;
            public TMP_Text Name, Kind, Status;
            public UiShapes Segments;
            public Button Action;
            public string ActionKind = "", Key = "", DrawnSegments = "";
            public float Height;
        }

        SensorService sensors;
        readonly HashSet<string> leftOut = new HashSet<string>();
        List<SensorProgress> progress = new List<SensorProgress>();
        float progressAt = float.NegativeInfinity, guidedRefresh = float.NegativeInfinity;
        bool guidedActive;
        int mostBases;
        readonly object readerKey = new object();
        RectTransform statusLine;
        SensorStatus.StatusLine homeStatus = new SensorStatus.StatusLine { Chip = "Ready", Tone = UiTone.Safe, Sentence = "" };
        UiShapes diagram;
        readonly List<TMP_Text> diagramNames = new List<TMP_Text>();
        Transform diagramParent;

        TMP_Text DiagramNameAt(int i)
        {
            while (diagramNames.Count <= i)
            {
                var t = UiKit.OneLine(diagramParent, "Name " + diagramNames.Count, "", Vector2.zero, new Vector2(160f, 28f), UiKit.MinTextSize, UiKit.Muted);
                t.gameObject.SetActive(false);
                diagramNames.Add(t);
            }
            return diagramNames[i];
        }
        readonly UiShapes[] rings = new UiShapes[3];
        readonly int[] ringShown = { -1, -1, -1 };
        float diagramAt = float.NegativeInfinity;
        readonly List<SensorRowView> sensorViews = new List<SensorRowView>();
        UiChip overallChip;
        Button doneButton, againButton;
        int laidRows = -1;
        TMP_Text howTitle, howReason, howPictureNote;
        readonly List<(Image badge, TMP_Text text)> howSteps = new List<(Image, TMP_Text)>();
        Image howWell;
        RawImage howPicture;
        UiChip howChip;
        Button howLeave;
        string howKey = "", howSignature = "", howWaiting = "";
        HelpKind howKind;
        int howPictureIndex;
        float howSeenAt = -1f;

        public SensorService Sensors => sensors;
        public bool GuidedCalibrationActive => guidedActive;
        public IReadOnlyList<SensorProgress> SensorRows => progress;

        public static DateTime? LastCalibrated
        {
            get
            {
                string s = PlayerPrefs.GetString(CalibratedKey, "");
                return DateTime.TryParseExact(s, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime t) ? t : (DateTime?)null;
            }
            set
            {
                PlayerPrefs.SetString(CalibratedKey, value.HasValue ? value.Value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : "");
                PlayerPrefs.Save();
            }
        }

        static bool IsGuidedPage(Page p) => p == Page.Calibrate || p == Page.Calibrating || p == Page.ShowMeHow || p == Page.SystemCheck;

        void BuildGuided()
        {
            sensors = SensorService.Ensure(gameObject);
            BuildCalibrate();
            BuildCalibrating();
            BuildShowMeHow();
            PageShown += GuidedPageShown;
        }

        void GuidedPageShown(Page p)
        {
            progressAt = guidedRefresh = float.NegativeInfinity;
            if (p == Page.Calibrate)
            {
                diagramAt = float.NegativeInfinity;
                for (int i = 0; i < ringShown.Length; i++) ringShown[i] = -1;
            }
            if (p == Page.Calibrating) laidRows = -1;
            if (!IsGuidedPage(p)) SteamVrReader.Active?.Want(readerKey, 0f);
        }

        void WantSensors()
        {
            sensors?.Want(1f);
            sensors?.WantBoards(0.5f);
            SteamVrReader.Active?.Want(readerKey, 10f);
        }

        // Home's Calibrate
        void OpenCalibrate() => Show(guidedActive ? Page.Calibrating : Page.Calibrate);

        void StartCalibration()
        {
            Debug.Log("[XRE] Calibrate: checking the room and reading the board.");
            guidedActive = true;
            leftOut.Clear();
            progressAt = float.NegativeInfinity;
            if (calib != null)
            {
                calib.Run(VrCalibration.Step.Room);
                if (hub == null || !hub.BoardRunning) calib.Run(VrCalibration.Step.Cameras);
            }
            Show(Page.Calibrating);
        }

        void StopCalibration()
        {
            StopTouching();
            guidedActive = false;
            Debug.Log("[XRE] Calibrate: stopped.");
            SetupHome();
        }

        void FinishCalibration()
        {
            StopTouching();
            guidedActive = false;
            LastCalibrated = DateTime.Now;
            var parts = new List<string>();
            foreach (var p in progress) parts.Add($"{p.Name}: {(p.LeftOut ? "left out" : p.Status)}");
            Debug.Log("[XRE] Calibrate: done. " + string.Join("; ", parts));
            SetupHome();
        }

        void ReadBoardAgain()
        {
            if (calib == null || (hub != null && hub.BoardRunning)) return;
            calib.Run(VrCalibration.Step.Cameras);
            progressAt = float.NegativeInfinity;
        }

        void StopTouching()
        {
            if (calib == null) return;
            foreach (var s in new[] { VrCalibration.Step.Tip, VrCalibration.Step.Board, VrCalibration.Step.Check, VrCalibration.Step.Look })
                if (calib[s].Running) calib.Run(s);
        }

        bool GuidedRunning
        {
            get
            {
                if (!guidedActive) return false;
                if (hub != null && hub.BoardRunning) return true;
                if (calib == null) return false;
                foreach (VrCalibration.Step s in Enum.GetValues(typeof(VrCalibration.Step)))
                    if (calib[s].Running) return true;
                return false;
            }
        }

        // what the sensors say

        List<SensorProgress> CurrentProgress()
        {
            if (Time.unscaledTime - progressAt < 0.25f) return progress;
            progressAt = Time.unscaledTime;
            var rows = sensors != null ? sensors.Rows : new List<SensorRow>();
            bool known = sensors != null && sensors.Known, answering = sensors != null && sensors.Answering;
            var room = RoomNow();
            progress = SensorStatus.Build(rows, known, answering, CameraContextNow(room), HeadsetProgress(room), BasesProgress(), leftOut);
            return progress;
        }

        // The room's link as both the trainer and the skeleton service see it
        RoomLink LinkNow()
        {
            var views = hub != null && hub.ViewsAnswering ? hub.Views : null;
            return SensorStatus.EffectiveLink(aligner != null ? aligner.Link : RoomLink.None, views != null ? views.vr_placement : null);
        }

        string StaleWhyNow() => aligner != null ? aligner.StaleWhy : "";

        bool LookAvailable
        {
            get
            {
                var lastLook = calib != null ? calib.Look.Result : null;
                return TrackingHub.AllowProcesses && (lastLook == null || lastLook.Ok);
            }
        }

        RunningSteps StepsNow(SensorLine room)
        {
            bool looking = calib != null && calib[VrCalibration.Step.Look].Running, touching = calib != null && calib[VrCalibration.Step.Board].Running;
            return new RunningSteps
            {
                BoardReading = hub != null && hub.BoardRunning,
                BoardInRoom = looking || touching || (room != null && room.Room == RoomState.Placing),
                TouchCheck = calib != null && calib[VrCalibration.Step.Check].Running,
                Tip = calib != null && calib[VrCalibration.Step.Tip].Running,
                Looking = looking,
                Touching = touching,
                Corner = calib != null ? calib.CornerIndex : 0,
                LookLine = looking ? calib.LookLine : "",
            };
        }

        public SensorLine RoomNow()
        {
            var views = hub != null && hub.ViewsAnswering ? hub.Views : null;
            bool notRecognised = false;
            if (sensors != null && sensors.Answering)
                foreach (var r in sensors.Rows) if (r.State == "not recognised") notRecognised = true;
            return SensorStatus.ForRoom(LinkNow(), views != null ? views.vr_placement : null, StaleWhyNow(), calib != null ? calib.LastAttempt() : null,
                notRecognised, calib != null && calib.Tips.wands.Count > 0, LookAvailable, StepsNow(null));
        }

        // What the camera rows are worked out from besides the skeleton service's rows
        CameraContext CameraContextNow(SensorLine room)
        {
            var read = hub != null ? hub.BoardResult : null;
            return new CameraContext
            {
                TouchCm = TouchCm,
                Live = sensors != null ? sensors.Boards : null,
                Read = read,
                ReadAgeSeconds = read != null ? (float)(DateTime.Now - read.ReadAt).TotalSeconds : -1f,
                Room = LinkNow(),
                Running = StepsNow(room),
            };
        }

        float TouchCm(string name)
        {
            if (calib == null) return -1f;
            foreach (var kv in calib.Touched)
                if (string.Equals(kv.Key, name, StringComparison.OrdinalIgnoreCase)) return kv.Value * 100f;
            return -1f;
        }

        static bool LatestDevices(out Dictionary<string, SteamVrSpace.Device> devices)
        {
            devices = null;
            var reader = SteamVrReader.Active;
            if (reader == null || !reader.Answering || !reader.Latest(out var r) || r.Devices == null) return false;
            if (SteamVrReader.Now - r.Time > 2.0) return false;
            devices = r.Devices;
            return true;
        }

        SensorProgress HeadsetProgress(SensorLine room)
        {
            bool answering = LatestDevices(out var d);
            return SensorStatus.Headset(answering, answering && d.ContainsKey("hmd"), answering && d.ContainsKey("left"), answering && d.ContainsKey("right"),
                BodyOverlay.HeadsetWorn(), LookAvailable, room);
        }

        SensorProgress BasesProgress()
        {
            var reader = SteamVrReader.Active;
            bool answering = LatestDevices(out var d);
            int seen = 0;
            if (answering) foreach (var k in d.Keys) if (k.StartsWith("base", StringComparison.Ordinal)) seen++;
            mostBases = Mathf.Max(mostBases, seen);
            bool steady = answering && reader != null && BasesSteady(reader.Between(SteamVrReader.Now - 2.0, SteamVrReader.Now), 0.01f, 1.5);
            return SensorStatus.Bases(answering, seen, Mathf.Max(2, mostBases), reader != null && reader.Bounds() != null,
                calib != null && calib[VrCalibration.Step.Room].Running, steady);
        }

        public static bool BasesSteady(IList<SteamVrReader.Reading> readings, float metres, double seconds)
        {
            if (readings == null || readings.Count < 3 || readings[readings.Count - 1].Time - readings[0].Time < seconds) return false;
            var first = readings[0].Devices;
            int bases = 0;
            foreach (var kv in first)
            {
                if (!kv.Key.StartsWith("base", StringComparison.Ordinal)) continue;
                bases++;
                foreach (var r in readings)
                    if (r.Devices == null || !r.Devices.TryGetValue(kv.Key, out var d) || (d.P - kv.Value.P).magnitude > metres) return false;
            }
            return bases > 0;
        }

        // Home's status line

        // The status line at the foot of Home
        void BuildStatusRow(RectTransform home)
        {
            statusLine = UiKit.Block(home, "Status Line", HomeStatus.position, HomeStatus.size, UiKit.Surface2, 18f).rectTransform;
            setupText = UiKit.Paragraph(statusLine, "Setup", "", new Vector2(RowPad, 4f), new Vector2(HomeStatus.width - 2f * RowPad, HomeStatus.height - 8f),
                24f, UiKit.Text, TextAlignmentOptions.MidlineLeft);
            setupText.lineSpacing = 0f;
            setupText.maxVisibleLines = 2;
        }

        void RefreshStatusRow()
        {
            if (statusLine == null) return;
            sensors?.Want(3f);
            homeStatus = HomeStatusLine();
            SetText(setupText, homeStatus.Sentence);
            ShowStatusDots(homeStatus.Tone);
        }

        // The status row's chip and sentence
        public SensorStatus.StatusLine HomeStatusLine()
        {
            bool calibrating = guidedActive || (hub != null && hub.BoardRunning);
            var rows = CurrentProgress();
            SensorStatus.Count(rows, out int done, out int total);
            var sensorProblems = SensorStatus.HomeProblems(rows, LinkNow(), StaleWhyNow());
            string ready = (SensorStatus.CalibratedLine(LastCalibrated, DateTime.Now) + " " + SensorStatus.ReadyLine(VoiceReady, ModelReady)).Trim();
            return SensorStatus.HomeStatus(calibrating, done, total, sensorProblems, CheckProblems(), ready);
        }

        // page "Calibrate"

        static readonly string[] ChecklistItems = { "The board in view of each camera", "Each phone shows its camera page", "Headset on, both wands in hand" };

        void BuildCalibrate()
        {
            var rt = NewPage(Page.Calibrate, "Calibrate", "Back", SetupHome, out _);
            var instruction = UiKit.Paragraph(rt, "Instruction", "Lay the board flat on the floor where every camera can see it.",
                new Vector2(48f, 124f), new Vector2(904f, 80f), UiKit.SizeHeading, UiKit.Text);
            instruction.fontStyle = FontStyles.Bold;
            instruction.lineSpacing = 0f;
            instruction.maxVisibleLines = 2;

            var panel = UiKit.Card(rt, "Diagram", new Vector2(48f, 220f), new Vector2(DiagramW, DiagramH), UiKit.Inset, UiKit.RadiusCard);
            panel.gameObject.AddComponent<RectMask2D>();
            diagram = UiKit.Shapes(panel.transform, "Top View", Vector2.zero, new Vector2(DiagramW, DiagramH));
            diagramParent = panel.transform;
            for (int i = 0; i < 12; i++) DiagramNameAt(i);

            float y = 220f;
            for (int i = 0; i < ChecklistItems.Length; i++)
            {
                rings[i] = UiKit.Shapes(rt, "Ring " + (i + 1), new Vector2(596f, y + 2f), new Vector2(40f, 40f));
                rings[i].Design = new Vector2(40f, 40f);
                var text = UiKit.Paragraph(rt, "Check " + (i + 1), ChecklistItems[i], new Vector2(648f, y), new Vector2(304f, 72f), UiKit.SizeLabel, UiKit.Text);
                text.lineSpacing = 0f;
                text.maxVisibleLines = 2;
                SetRing(i, false);
                y += 72f + 22f;
            }
            var note = UiKit.Paragraph(rt, "Note", "Stand beside the board, not on it. It takes about a minute.", new Vector2(596f, y), new Vector2(356f, 600f - y), UiKit.SizeCaption, UiKit.Muted);
            note.lineSpacing = 0f;
            note.maxVisibleLines = 3;
            Primary(rt, "Start", "Start calibration", StartCalibration);
            var ticker = rt.gameObject.AddComponent<UiTicker>();
            ticker.Tick = TickCalibrate;
            ticker.Hidden = () => SteamVrReader.Active?.Want(readerKey, 0f);
        }

        void SetRing(int i, bool on)
        {
            int state = on ? 1 : 0;
            if (ringShown[i] == state) return;
            ringShown[i] = state;
            var g = rings[i];
            g.Clear();
            var c = new Vector2(20f, 20f);
            if (on)
            {
                g.Disc(c, 18f, UiKit.Safe);
                g.Line(new Vector2(12f, 20.5f), new Vector2(17.5f, 26f), 3.5f, UiKit.Surface);
                g.Line(new Vector2(17.5f, 26f), new Vector2(28f, 14.5f), 3.5f, UiKit.Surface);
            }
            else g.Ring(c, 16.5f, 3f, UiKit.Accent);
            g.Commit();
        }

        void TickCalibrate()
        {
            WantSensors();
            if (Time.unscaledTime - guidedRefresh < 0.25f) return;
            guidedRefresh = Time.unscaledTime;
            var rows = sensors != null ? sensors.Rows : null;
            bool answering = sensors != null && sensors.Answering;
            var read = hub != null ? hub.BoardResult : null;
            SetRing(0, answering && SensorStatus.EveryBoardInView(rows, sensors.Boards, read, read != null ? (float)(DateTime.Now - read.ReadAt).TotalSeconds : -1f));
            SetRing(1, answering && SensorStatus.EveryPhoneStreaming(rows));
            SetRing(2, HeadsetInHand());
            if (Time.unscaledTime - diagramAt < 1f) return;
            diagramAt = Time.unscaledTime;
            DrawDiagram();
        }

        static bool HeadsetInHand() =>
            LatestDevices(out var d) && d.ContainsKey("hmd") && d.ContainsKey("left") && d.ContainsKey("right") && BodyOverlay.HeadsetWorn();

        struct DiagramMark
        {
            public string Name;
            public Vector2 At, Ahead;
            public float HalfAngle;     // radians
        }

        // The room from above
        void DrawDiagram()
        {
            var outline = new List<Vector2>();
            IEnumerable<Vector3> corners = RoomBoundary.Active != null && RoomBoundary.Active.Corners.Count >= 3 ? RoomBoundary.Active.Corners
                : (IEnumerable<Vector3>)SteamVrReader.Active?.Bounds();
            if (corners != null) foreach (var c in corners) outline.Add(new Vector2(c.x, c.z));

            var marks = new List<DiagramMark>();
            void Add(string name, Pose pose, float half)
            {
                Vector3 f = pose.rotation * Vector3.forward;
                var ahead = new Vector2(f.x, f.z);
                marks.Add(new DiagramMark { Name = name, At = new Vector2(pose.position.x, pose.position.z), Ahead = ahead.sqrMagnitude > 0.01f ? ahead.normalized : Vector2.zero, HalfAngle = half });
            }
            var twin = KinectTwin.Active;
            if (twin != null && twin.Placed) Add("Kinect", twin.Pose, 35f * Mathf.Deg2Rad);
            else if (TwinMemory.TryGet(KinectTwin.MemoryName, out Pose kinect)) Add("Kinect", kinect, 35f * Mathf.Deg2Rad);
            var stands = CameraStands.Active;
            if (stands != null)
            {
                foreach (var s in stands.Stands)
                    if (s.Root != null && s.Root.gameObject.activeSelf && !s.Place.IsKinect)
                        Add(UiCopy.ShortDeviceName(s.Place.Name), s.Pose, CameraPlaces.HalfAngles(s.Place.Fx, s.Place.Fy, s.Place.Width, s.Place.Height).x);
                int n = 0;
                foreach (var kv in stands.BaseStations)
                    if (kv.Value != null && kv.Value.gameObject.activeSelf)
                        Add("Base station " + (++n), new Pose(kv.Value.localPosition, kv.Value.localRotation), 0f);
            }

            var all = new List<Vector2>(outline);
            foreach (var m in marks) all.Add(m.At);
            Vector2 min = all.Count > 0 ? all[0] : Vector2.zero, max = min;
            foreach (var p in all) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            Vector2 mid = (min + max) / 2f, span = Vector2.Max(max - min, new Vector2(2f, 2f));
            const float pad = 40f;
            float scale = Mathf.Min((DiagramW - 2f * pad) / span.x, (DiagramH - 2f * pad) / span.y);
            Vector2 To(Vector2 w) => new Vector2(DiagramW / 2f + (w.x - mid.x) * scale, DiagramH / 2f - (w.y - mid.y) * scale);

            var g = diagram;
            g.Clear();
            var cone = new Color(UiKit.Accent.r, UiKit.Accent.g, UiKit.Accent.b, 0.12f);
            foreach (var m in marks)
            {
                if (m.HalfAngle <= 0f || m.Ahead == Vector2.zero) continue;
                Vector2 a = Turn(m.Ahead, m.HalfAngle), b = Turn(m.Ahead, -m.HalfAngle);
                g.Triangle(To(m.At), To(m.At + a * ConeMetres), To(m.At + b * ConeMetres), cone);
            }
            if (outline.Count >= 3)
            {
                var line = new List<Vector2>();
                foreach (var p in outline) line.Add(To(p));
                line.Add(line[0]);
                g.Polyline(line, 3f, UiKit.Hivis);
            }
            Vector2 centre = Vector2.zero;
            if (outline.Count > 0) { foreach (var p in outline) centre += p; centre /= outline.Count; }
            else if (marks.Count > 0) centre = mid;
            float sq = CameraPlaces.BoardSquare;
            Vector2 origin = centre - new Vector2(2.5f * sq, -3.5f * sq);
            var light = new Color(UiKit.TapeWhite.r, UiKit.TapeWhite.g, UiKit.TapeWhite.b, 0.85f);
            for (int col = 0; col < 5; col++)
                for (int row = 0; row < 7; row++)
                {
                    Vector2 c0 = origin + new Vector2(col * sq, -row * sq), c1 = c0 + new Vector2(sq, 0f), c2 = c0 + new Vector2(sq, -sq), c3 = c0 + new Vector2(0f, -sq);
                    var colour = (col + row) % 2 == 0 ? UiKit.Surface3 : light;
                    g.Triangle(To(c0), To(c1), To(c2), colour);
                    g.Triangle(To(c0), To(c2), To(c3), colour);
                }
            int shown = 0;
            foreach (var m in marks)
            {
                Vector2 p = To(m.At);
                const float h = 8f;
                g.Triangle(p + new Vector2(-h, -h), p + new Vector2(h, -h), p + new Vector2(h, h), UiKit.Backdrop);
                g.Triangle(p + new Vector2(-h, -h), p + new Vector2(h, h), p + new Vector2(-h, h), UiKit.Backdrop);
                g.Polyline(new[] { p + new Vector2(-h, -h), p + new Vector2(h, -h), p + new Vector2(h, h), p + new Vector2(-h, h), p + new Vector2(-h, -h) }, 2f, UiKit.Hivis);
                var label = DiagramNameAt(shown++);
                label.text = m.Name;
                float w = Mathf.Min(200f, Mathf.Ceil(label.GetPreferredValues(m.Name).x) + 4f);
                float x = Mathf.Clamp(p.x + 14f, 8f, DiagramW - w - 8f), y = Mathf.Clamp(p.y - 14f, 8f, DiagramH - 36f);
                if (p.x + 14f + w > DiagramW - 8f) x = Mathf.Clamp(p.x - 14f - w, 8f, DiagramW - w - 8f);
                UiKit.Place(label.rectTransform, new Vector2(x, y), new Vector2(w, 28f));
                if (!label.gameObject.activeSelf) label.gameObject.SetActive(true);
            }
            for (int i = shown; i < diagramNames.Count; i++)
                if (diagramNames[i].gameObject.activeSelf) diagramNames[i].gameObject.SetActive(false);
            g.Commit();
        }

        static Vector2 Turn(Vector2 v, float radians)
        {
            float c = Mathf.Cos(radians), s = Mathf.Sin(radians);
            return new Vector2(c * v.x - s * v.y, s * v.x + c * v.y);
        }

        // page "Calibrating"

        void BuildCalibrating()
        {
            var rt = NewPage(Page.Calibrating, "Calibrating", null, null, out _);
            UiKit.Button(rt, "Camera Feeds", "Camera feeds", new Vector2(728f, 32f), new Vector2(224f, 64f), UiVariant.Secondary, () => OpenFeeds(Page.Calibrating), UiKit.SizeLabel);
            overallChip = new UiChip(rt, "Overall", new Vector2(952f, 44f), 44f, true);
            overallChip.Set("0 of 0 checked", UiTone.Accent);
            sensorList = TileList.Build(rt, "Sensors", new Vector2(48f, RowsTop), new Vector2(904f, RowsBottom - RowsTop),
                TileList.Geometry.Grid(1, new Vector2(904f, RowPitchMax - RowGap), RowGap, RowsBottom - RowsTop), 12f, 40f, 32f);
            UiKit.Button(rt, "Stop", "Stop", new Vector2(48f, 642f), new Vector2(200f, 72f), UiVariant.Quiet, StopCalibration);
            againButton = UiKit.Button(rt, "Read Again", "Read the board again", new Vector2(264f, 642f), new Vector2(340f, 72f), UiVariant.Secondary, ReadBoardAgain, UiKit.SizeLabel);
            doneButton = UiKit.Button(rt, "Done", "Done", new Vector2(652f, 632f), new Vector2(300f, UiKit.PrimaryHeight), UiVariant.Primary, FinishCalibration);
            var ticker = rt.gameObject.AddComponent<UiTicker>();
            ticker.Tick = TickCalibrating;
            ticker.Hidden = () => SteamVrReader.Active?.Want(readerKey, 0f);
        }

        TileList sensorList;

        SensorRowView SensorViewAt(int index)
        {
            while (sensorViews.Count <= index) sensorViews.Add(SensorRowAt(sensorList.Items, sensorViews.Count));
            return sensorViews[index];
        }

        SensorRowView SensorRowAt(RectTransform rt, int index)
        {
            var card = UiKit.Card(rt, "Sensor " + (index + 1), Vector2.zero, new Vector2(904f, 92f), UiKit.Surface2, UiKit.RadiusButton, UiKit.Line, UiKit.BorderWidth);
            var v = new SensorRowView { Root = card.rectTransform, Outer = card, Fill = card.transform.Find("Fill").GetComponent<Image>(), Height = 92f };
            v.Name = UiKit.OneLine(card.transform, "Name", "", new Vector2(RowPad, 14f), new Vector2(RowNameWidth, 36f), UiKit.SizeButton, UiKit.Text, true);
            v.Kind = UiKit.OneLine(card.transform, "Kind", "", new Vector2(RowPad, 50f), new Vector2(RowNameWidth, 28f), UiKit.SizeCaption, UiKit.Muted);
            v.Segments = UiKit.Shapes(card.transform, "Progress", new Vector2(RowSegmentsX, 39f), new Vector2(RowSegmentsWidth, 14f));
            v.Segments.Design = new Vector2(RowSegmentsWidth, 14f);
            v.Status = UiKit.Paragraph(card.transform, "Status", "", new Vector2(RowStatusX, 4f), new Vector2(904f - RowPad - RowStatusX, 84f), UiKit.SizeCaption, UiKit.Text, TextAlignmentOptions.MidlineLeft);
            v.Status.lineSpacing = 0f;
            v.Status.maxVisibleLines = 2;
            v.Action = UiKit.Button(card.transform, "Action", "Show me how", new Vector2(904f - RowPad - ActionWidth, 18f), new Vector2(ActionWidth, ActionHeight),
                UiVariant.Secondary, () => RowAction(index), UiKit.SizeLabel);
            v.Action.gameObject.SetActive(false);
            card.gameObject.SetActive(false);
            return v;
        }

        // The rows' pitch
        public static float SensorRowPitch(int n) => RowPitchMax;

        void LayoutSensorRows(int n)
        {
            laidRows = n;
            sensorList.SetCount(n);
            float h = RowPitchMax - RowGap;
            for (int i = 0; i < n; i++) SensorViewAt(i);
            for (int i = 0; i < sensorViews.Count; i++)
            {
                var v = sensorViews[i];
                bool on = i < n;
                if (v.Root.gameObject.activeSelf != on) v.Root.gameObject.SetActive(on);
                if (!on) continue;
                v.Height = h;
                var at = sensorList.At(i);
                UiKit.Place(v.Root, at, new Vector2(904f, h));
                bool kind = h >= 70f;
                float nameY = kind ? (h - 64f) / 2f : (h - 36f) / 2f;
                UiKit.Place(v.Name.rectTransform, new Vector2(RowPad, nameY), new Vector2(RowNameWidth, 36f));
                UiKit.Place(v.Kind.rectTransform, new Vector2(RowPad, nameY + 36f), new Vector2(RowNameWidth, 28f));
                v.Kind.gameObject.SetActive(kind);
                UiKit.Place((RectTransform)v.Action.transform, new Vector2(904f - RowPad - ActionWidth, (h - ActionHeight) / 2f), new Vector2(ActionWidth, ActionHeight));
                v.ActionKind = "-";
                v.DrawnSegments = "";
            }
        }

        void TickCalibrating()
        {
            WantSensors();
            if (Time.unscaledTime - guidedRefresh < 0.1f) return;
            guidedRefresh = Time.unscaledTime;
            var rows = CurrentProgress();
            int n = rows.Count;
            if (n != laidRows) LayoutSensorRows(n);
            for (int i = 0; i < n; i++) FillSensorRow(sensorViews[i], rows[i]);
            var (word, tone) = SensorStatus.Overall(rows, GuidedRunning, hub != null && hub.BoardFailed);
            overallChip.Set(word, tone);
            doneButton.interactable = SensorStatus.DoneReady(rows);
            againButton.interactable = hub != null && !hub.BoardRunning && TrackingHub.AllowProcesses;
        }

        void FillSensorRow(SensorRowView v, SensorProgress p)
        {
            v.Key = p.Key;
            SetText(v.Name, p.Name);
            SetText(v.Kind, p.KindText);
            bool problem = p.NotSeen && !p.LeftOut;
            v.Fill.color = problem ? UiKit.CautionFill : UiKit.Surface2;
            v.Outer.color = problem ? UiKit.CautionBorder : UiKit.Line;

            string action = RowActionOf(p);
            if (action != v.ActionKind)
            {
                v.ActionKind = action;
                bool on = action.Length > 0;
                v.Action.gameObject.SetActive(on);
                if (on) UiKit.SetLabel(v.Action, ActionLabel(action));
                PlaceRowParts(v, on);
            }
            SetText(v.Status, SensorStatus.RowLine(p));
            v.Status.color = p.LeftOut ? UiKit.Muted : p.Toned ? UiKit.ToneColor(p.Tone) : UiKit.Text;

            var looks = SensorStatus.Segments(p);
            string drawn = string.Join(",", looks);
            if (drawn == v.DrawnSegments) return;
            v.DrawnSegments = drawn;
            var g = v.Segments;
            g.Clear();
            const float gap = 8f, height = 14f;
            float w = (RowSegmentsWidth - 3f * gap) / 4f;
            for (int i = 0; i < 4; i++)
            {
                var c = looks[i] == SegmentLook.Done ? UiKit.Accent : looks[i] == SegmentLook.Current ? SegmentCurrent
                    : looks[i] == SegmentLook.Problem ? UiKit.Caution : UiKit.Line;
                float x = i * (w + gap);
                g.Line(new Vector2(x + height / 2f, height / 2f), new Vector2(x + w - height / 2f, height / 2f), height, c);
            }
            g.Commit();
        }

        // Without a button the status sits at the right
        void PlaceRowParts(SensorRowView v, bool button)
        {
            float h = v.Height;
            if (!button)
            {
                UiKit.Place(v.Segments.rectTransform, new Vector2(RowSegmentsX, (h - 14f) / 2f), new Vector2(RowSegmentsWidth, 14f));
                UiKit.Place(v.Status.rectTransform, new Vector2(RowStatusX, 4f), new Vector2(904f - RowPad - RowStatusX, h - 8f));
                v.Status.maxVisibleLines = h >= 64f ? 2 : 1;
                return;
            }
            bool two = h >= 88f;
            float segY = two ? 12f : Mathf.Max(6f, (h - 14f - 6f - 30f) / 2f);
            UiKit.Place(v.Segments.rectTransform, new Vector2(RowSegmentsX, segY), new Vector2(RowSegmentsWidth, 14f));
            float statusW = 904f - RowPad - ActionWidth - 16f - RowSegmentsX, top = segY + 20f;
            UiKit.Place(v.Status.rectTransform, new Vector2(RowSegmentsX, top), new Vector2(statusW, two ? h - top - 2f : 30f));
            v.Status.maxVisibleLines = two ? 2 : 1;
        }

        // The row's button
        string RowActionOf(SensorProgress p)
        {
            if (p.LeftOut) return "";
            if (p.NotSeen || p.Help == HelpKind.BoardCutOff || p.Help == HelpKind.NotWorn) return "how";
            if (p.PlaceAgain) return "again";
            if (calib == null) return "";
            bool tipKnown = calib.Tips.wands.Count > 0;
            if (menu != null)
            {
                if (p.Kind != SensorKind.Headset) return "";
                bool waits = p.Room == RoomState.TipNotCalibrated || p.Room == RoomState.BoardNotInRoom || p.Room == RoomState.Stale || p.Room == RoomState.NotRecognised;
                return waits ? "wands" : "";
            }
            if (p.Kind == SensorKind.Headset)
            {
                if (calib[VrCalibration.Step.Tip].Running || calib[VrCalibration.Step.Board].Running || calib[VrCalibration.Step.Look].Running) return "stop";
                bool needsBoard = p.Room == RoomState.TipNotCalibrated || p.Room == RoomState.BoardNotInRoom || p.Room == RoomState.Stale || p.Room == RoomState.NotRecognised;
                if (!needsBoard) return "";
                if (LookAvailable) return "look";
                return tipKnown ? "corners" : "tip";
            }
            if ((p.Kind == SensorKind.Kinect || p.Kind == SensorKind.Phone) && p.Step == 3)
            {
                if (calib[VrCalibration.Step.Check].Running) return "stop";
                return tipKnown ? "touch" : "";
            }
            return "";
        }

        static string ActionLabel(string kind) =>
            kind == "how" ? "Show me how" : kind == "again" ? "Place again" : kind == "look" ? "Look at board" : kind == "corners" ? "Touch board" : kind == "tip" ? "Wand tip"
            : kind == "touch" ? "Touch lens" : kind == "stop" ? "Stop" : kind == "wands" ? "Calibrate" : "";

        void RowAction(int index)
        {
            if (index >= sensorViews.Count) return;
            var v = sensorViews[index];
            var p = progress.Find(r => r.Key == v.Key);
            if (p == null) return;
            switch (v.ActionKind)
            {
                case "how": OpenHelp(p); break;
                case "again": PlaceAgain(p); break;
                case "look": if (!calib[VrCalibration.Step.Look].Running) calib.Run(VrCalibration.Step.Look); break;
                case "corners": if (!calib[VrCalibration.Step.Board].Running) calib.Run(VrCalibration.Step.Board); break;
                case "tip": if (!calib[VrCalibration.Step.Tip].Running) calib.Run(VrCalibration.Step.Tip); break;
                case "touch": if (!calib[VrCalibration.Step.Check].Running) calib.Run(VrCalibration.Step.Check); break;
                case "stop": StopTouching(); break;
                case "wands": menu?.Open(MainMenu.Section.Calibrate); break;
            }
            progressAt = guidedRefresh = float.NegativeInfinity;
        }

        void PlaceAgain(SensorProgress p)
        {
            Debug.Log("[XRE] Calibrate: placing " + p.Name + " again.");
            if (p.Kind == SensorKind.Phone)
            {
                if (hub != null && BoardResult.MayPlacePhoneAgain(hub.BoardResult, p.ServiceName, System.DateTime.Now)) hub.PlaceAgain(p.ServiceName);
                else if (calib != null && !calib[VrCalibration.Step.Cameras].Running) calib.Run(VrCalibration.Step.Cameras);
                CameraStands.Active?.RefreshSoon();
                return;
            }
            var lastLook = calib != null ? calib.Look.Result : null;
            bool lookFailed = lastLook != null && !lastLook.Ok;
            if (calib != null && TrackingHub.AllowProcesses && !lookFailed)
            {
                if (!calib[VrCalibration.Step.Look].Running) calib.Run(VrCalibration.Step.Look);
            }
            else if (calib != null && calib.Tips.wands.Count > 0)
            {
                if (!calib[VrCalibration.Step.Board].Running) calib.Run(VrCalibration.Step.Board);
            }
            else hub?.PlaceHeadsetAgain();
        }

        // page "Show me how"

        void BuildShowMeHow()
        {
            var rt = NewPage(Page.ShowMeHow, "", null, null, out howTitle);
            howTitle.rectTransform.sizeDelta = new Vector2(904f, 64f);
            howReason = UiKit.Paragraph(rt, "Reason", "", new Vector2(48f, 112f), new Vector2(904f, 64f), UiKit.SizeLabel, UiKit.Muted);
            howReason.lineSpacing = 0f;
            howReason.maxVisibleLines = 2;
            for (int i = 0; i < 4; i++)
            {
                var badge = UiKit.Card(rt, "Step " + (i + 1), new Vector2(48f, 190f), new Vector2(44f, 44f), UiKit.AccentSoft, 22f, UiKit.Accent, UiKit.BorderWidth);
                var digit = UiKit.Label(badge.transform, "Digit", (i + 1).ToString(), Vector2.zero, new Vector2(44f, 44f), 24f, TextAlignmentOptions.Center);
                UiKit.Fill(digit.rectTransform);
                digit.color = UiKit.Accent;
                digit.fontStyle = FontStyles.Bold;
                var text = UiKit.Paragraph(rt, "Step Text " + (i + 1), "", new Vector2(108f, 190f), new Vector2(844f, 120f), UiKit.SizeBody, UiKit.Text);
                text.lineSpacing = 0f;
                howSteps.Add((badge, text));
            }
            howWell = UiKit.Block(rt, "Live Picture", new Vector2(732f, 190f), new Vector2(220f, 220f), UiKit.Inset, 12f);
            howWell.gameObject.AddComponent<RectMask2D>();
            howPicture = UiKit.Rect(howWell.transform, "Picture", Vector2.zero, new Vector2(204f, 204f)).gameObject.AddComponent<RawImage>();
            howPicture.raycastTarget = false;
            howPictureNote = UiKit.OneLine(rt, "Picture Note", "", new Vector2(732f, 418f), new Vector2(220f, 28f), UiKit.SizeCaption, UiKit.Muted, false, TextAlignmentOptions.Center);
            howChip = new UiChip(rt, "Live", new Vector2(48f, 548f), 48f);
            howLeave = UiKit.Button(rt, "Leave Out", "Leave it out", new Vector2(48f, 642f), new Vector2(300f, 72f), UiVariant.Quiet, LeaveOut);
            UiKit.Button(rt, "Back", "Back to calibration", new Vector2(592f, 632f), new Vector2(360f, UiKit.PrimaryHeight), UiVariant.Secondary, () => Show(Page.Calibrating));
            var ticker = rt.gameObject.AddComponent<UiTicker>();
            ticker.Tick = TickShowMeHow;
            ticker.Hidden = () => SteamVrReader.Active?.Want(readerKey, 0f);
        }

        void OpenHelp(SensorProgress p)
        {
            howKey = p.Key;
            howSeenAt = -1f;
            FillHow(p);
            Show(Page.ShowMeHow);
        }

        static string HowSignature(SensorProgress p) =>
            p.Help + "|" + p.State + "|" + p.Reason + "|" + p.Fix + "|" + (p.Live != null ? p.Live.Points : -1) + "|" + p.Missing + "|" + p.MissingCount;

        string AddressFor(SensorProgress p)
        {
            string a = SensorStatus.AddressIn(p.Fix);
            if (a.Length == 0 && hub != null && hub.CameraState != null) a = hub.CameraState.phone_url ?? "";
            return a;
        }

        void FillHow(SensorProgress p)
        {
            howKind = p.Help;
            howSignature = HowSignature(p);
            var help = SensorStatus.Explain(p, AddressFor(p));
            howWaiting = help.Waiting;
            howTitle.text = help.Title;
            howReason.text = help.Reason;
            bool picture = p.Help == HelpKind.BoardCutOff;
            howPictureIndex = picture ? CameraIndexOf(p) : 0;
            howWell.gameObject.SetActive(picture);
            howPictureNote.gameObject.SetActive(picture);
            howPictureNote.text = p.Live != null ? p.Live.Count : "";
            pictureIndices = howPictureIndex > 0 ? new[] { howPictureIndex } : NoPictures;
            float width = picture ? 732f - 16f - 108f : 952f - 108f, y = 190f;
            for (int i = 0; i < howSteps.Count; i++)
            {
                var (badge, text) = howSteps[i];
                bool on = i < help.Steps.Length && y < 520f;
                badge.gameObject.SetActive(on);
                text.gameObject.SetActive(on);
                if (!on) continue;
                string s = UiCopy.ServicesPlace(help.Steps[i]);
                if (help.Address.Length > 0 && s.Contains(help.Address))
                {
                    string shown = UiKit.Tinted("<b><mspace=0.6em>" + help.Address + "</mspace></b>", UiKit.AccentHover);
                    s = s.Contains(" " + help.Address + ".") ? s.Replace(" " + help.Address + ".", "\n" + shown) : s.Replace(help.Address, shown);
                }
                text.text = s;
                float h = Mathf.Max(44f, Mathf.Ceil(text.GetPreferredValues(s, width, 0f).y));
                h = Mathf.Min(h, 540f - y);
                UiKit.Place(text.rectTransform, new Vector2(108f, y), new Vector2(width, h));
                UiKit.Place(badge.rectTransform, new Vector2(48f, y - 3f), new Vector2(44f, 44f));
                y += h + 26f;
            }
            howLeave.gameObject.SetActive(help.CanLeaveOut);
            howChip.Set(help.Waiting, UiTone.Caution);
        }

        // The camera service's number of the camera a row stands for, or 0
        int CameraIndexOf(SensorProgress p)
        {
            var cams = hub != null ? hub.CameraState : null;
            if (cams == null) return 0;
            for (int i = 0; i < cams.cams.Length; i++)
            {
                var c = cams.cams[i];
                if (p.Kind == SensorKind.Kinect ? c.source == "kinect:color" || (c.IsKinect && c.source != "kinect:body") : c.source == p.Key) return i + 1;
            }
            return 0;
        }

        void TickShowMeHow()
        {
            WantSensors();
            if (howPictureIndex > 0) ShowHowPicture(hub != null ? hub.PictureOf(howPictureIndex, out _) : null);
            if (Time.unscaledTime - guidedRefresh < 0.1f) return;
            guidedRefresh = Time.unscaledTime;
            var now = CurrentProgress().Find(r => r.Key == howKey);
            if (SensorStatus.Resolved(howKind, now))
            {
                if (howSeenAt < 0f) howSeenAt = Time.unscaledTime;
                howChip.Set(howKind == HelpKind.BoardCutOff ? "In view" : howKind == HelpKind.NotWorn ? "Worn" : "Seen", UiTone.Safe);
                if (Time.unscaledTime - howSeenAt >= 1f) Show(Page.Calibrating);
                return;
            }
            howSeenAt = -1f;
            if (now != null && now.Help != HelpKind.None && HowSignature(now) != howSignature) FillHow(now);
            else if (now != null && now.Help == HelpKind.BoardCutOff && now.Live != null) howPictureNote.text = now.Live.Count;
            howChip.Set(howWaiting, UiTone.Caution);
        }

        void ShowHowPicture(Texture2D tex)
        {
            howPicture.texture = tex;
            howPicture.enabled = tex != null;
            if (tex == null) return;
            var box = new Vector2(204f, 204f);
            Vector2 size = BodyProjection.Fit(box, tex.width / (float)Mathf.Max(1, tex.height));
            UiKit.Place(howPicture.rectTransform, new Vector2(8f + (box.x - size.x) / 2f, 8f + (box.y - size.y) / 2f), size);
        }

        void LeaveOut()
        {
            if (howKey.Length > 0) leftOut.Add(howKey);
            Debug.Log("[XRE] Calibrate: " + howKey + " left out.");
            progressAt = float.NegativeInfinity;
            Show(Page.Calibrating);
        }
    }
}
