using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // Quest-version pages of the main menu, shown while the headset link is active
    public sealed partial class MainMenu
    {
        public static bool Quest => HeadsetLinkStatus.Active;

        public const string QuestCalibrateLine = "Look at the board with the headset, then one press.";
        public const string QuestCalibrateTab = "Board and headset";
        public const float BoardReadToleranceCm = 2f, WandMeasureSeconds = 10f, CameraWantSeconds = 2f;
        public const string QuestStageLine = "About 3 seconds. The room cameras read the board at the same moment.";
        public const string WakeHeadset = "Wake the headset and hang it on its chair, facing the board, or put it on and look at the board.";
        public const string QuestStartAnyway = "The trainer runs; the marks on the floor show once the headset is linked.";

        static string ToFixWords(int n) => n == 1 ? "1 to fix" : $"{n} to fix";

        // The link's chip in its tone
        public static UiTone LinkTone(HeadsetLinkStatus.ChipKind kind) =>
            kind == HeadsetLinkStatus.ChipKind.Linked ? UiTone.Safe : kind == HeadsetLinkStatus.ChipKind.LookAtBox ? UiTone.Accent
            : kind == HeadsetLinkStatus.ChipKind.Check ? UiTone.Caution : UiTone.Resting;

        public static (string word, UiTone tone) LinkChipNow()
        {
            string word = HeadsetLinkStatus.Chip(out var kind);
            return (word, LinkTone(kind));
        }

        // The Calibration card's line, from the same state as its chip
        public static string QuestLinkLine()
        {
            if (!HeadsetLinkStatus.HasLink) return LookAtBoardLine;
            if (HeadsetLinkStatus.State == HeadsetLinkStatus.LinkState.Check)
                return "The headset's view of the board disagreed with its link: calibrate again.";
            return HeadsetLinkStatus.CardLine();
        }

        // Whether the box's view keeps disagreeing with this headset room's link
        static bool LinkNeedsCheck => HeadsetLinkStatus.HasLink && HeadsetLinkStatus.State == HeadsetLinkStatus.LinkState.Check;

        // The headset camera's chip on Calibrate
        public static (string word, UiTone tone) CameraChip(HeadsetLinkStatus.CameraState cam)
        {
            switch (cam)
            {
                case HeadsetLinkStatus.CameraState.SeesBoard: return ("Sees the board", UiTone.Safe);
                case HeadsetLinkStatus.CameraState.PartOfBoard: return ("Part of the board", UiTone.Caution);
                case HeadsetLinkStatus.CameraState.NoBoard: return ("No board", UiTone.Caution);
                case HeadsetLinkStatus.CameraState.Waiting: return ("No picture yet", UiTone.Resting);
                default: return ("No picture", UiTone.Resting);
            }
        }

        // Whether the camera's chip counts board points
        static bool CameraCounts(HeadsetLinkStatus.CameraState cam) =>
            cam == HeadsetLinkStatus.CameraState.NoBoard || cam == HeadsetLinkStatus.CameraState.PartOfBoard || cam == HeadsetLinkStatus.CameraState.SeesBoard;

        // The result's row "Headset read the board"
        public static (string value, string tolerance, bool ok) BoardReadRow(bool? read, float differenceM)
        {
            if (read == true)
            {
                float cm = differenceM < 0f ? float.NaN : differenceM * 100f;
                bool within = !float.IsNaN(cm) && cm <= BoardReadToleranceCm;
                return (float.IsNaN(cm) ? "–" : cm.ToString("0.0", CultureInfo.InvariantCulture) + " cm", "within " + BoardReadToleranceCm.ToString("0", CultureInfo.InvariantCulture) + " cm", within);
            }
            if (read == false) return ("not read", "the room is calibrated", false);
            return ("reading", "the headset's pictures", false);
        }

        static bool ReadWithin(bool? read, float differenceM) => read == true && differenceM >= 0f && differenceM * 100f <= BoardReadToleranceCm;

        // The result's sentence after a calibration that held
        public static string QuestResultSentence(string lead, bool? read, float differenceM)
        {
            string start = string.IsNullOrEmpty(lead) ? "" : lead.Trim() + " ";
            if (ReadWithin(read, differenceM)) return start + "The headset is linked to the room.";
            if (read == true)
                return start + "The room is calibrated, but the headset read the board more than 2 cm off: turn it to see all of the board and calibrate again.";
            if (read == false)
                return start + "The room is calibrated. The headset did not read the board: turn it to see all of the board and calibrate again.";
            return start + "The room is calibrated. The headset is still reading the board: keep the board where it is.";
        }

        // Whether the result offers the two other ways
        public static bool OtherWaysWanted(bool? read, float differenceM, bool linkNeedsCheck) =>
            read == false || linkNeedsCheck || (read == true && !ReadWithin(read, differenceM));

        public static (string chip, UiTone tone, string line, string button, bool press) WandCard(bool on, string at, string message, bool measuring)
        {
            const string how = "Strap wand 1 on top of the box, then press. The cameras measure it in 2 seconds.";
            string m = message ?? "";
            if (measuring || WandMeasuringWords(m)) return ("Measuring", UiTone.Accent, "Keep the box still: the cameras are reading its codes.", "Measuring…", false);
            if (m.Length > 0 && !m.StartsWith("On the box", StringComparison.Ordinal))
                return ("Try again", UiTone.Caution, UiCopy.MenuText(UiCopy.Clean(m)), "Wand 1 is on the box", true);
            if (on) return ("Done", UiTone.Safe, "On the box" + (string.IsNullOrEmpty(at) ? "" : " · " + at), "Measure again", true);
            return ("Next", UiTone.Accent, how, "Wand 1 is on the box", true);
        }

        static bool WandMeasuringWords(string message) => (message ?? "").StartsWith("Measuring", StringComparison.Ordinal);

        // The other ways' card while one runs
        public static (string chip, string line) WayProgress(QuestSetup.OtherWay way, int corners, float seconds)
        {
            switch (way)
            {
                case QuestSetup.OtherWay.Corners:
                    return ($"Corner {Mathf.Clamp(corners + 1, 1, QuestSetup.CornersAll)} of {QuestSetup.CornersAll}",
                        "With the headset still on its chair, touch the board's four corners in turn with a controller's tip.");
                case QuestSetup.OtherWay.Wand2:
                    return ($"{Mathf.Clamp(Mathf.FloorToInt(seconds), 0, (int)QuestSetup.WaveAll)} of {(int)QuestSetup.WaveAll} s",
                        "Hold wand 2 and a controller together in one hand and move them slowly in front of the headset.");
                default: return ("", "");
            }
        }

        // One of the six dots of the headset and wands card: its words and tone
        public struct Dot6
        {
            public string Words, Fix;
            public UiTone Tone;
            public Section Where;
            public Dot6(string words, UiTone tone, string fix = "", Section where = Section.Room) { Words = words; Tone = tone; Fix = fix; Where = where; }
        }

        // The six dots
        public static (string line, string chip, UiTone tone) QuestSpaceFact(bool linked, string reason, bool done, bool matches, float metres, float degrees)
        {
            string r = (reason ?? "").Trim().ToLowerInvariant();
            if (r.Length > 0)
            {
                switch (r)
                {
                    case "no head": return ("Checked once the headset sends its pose: wake it.", "Not checked", UiTone.Resting);
                    case "not worn": return ("Checked once the headset is worn.", "Not checked", UiTone.Resting);
                    case "no link": return ("Checked once the headset is linked: calibrate with the board.", "Not checked", UiTone.Resting);
                    case "old link": return ("The link is from an earlier start: calibrate with the board.", "Not checked", UiTone.Resting);
                    case "bad link": return ("The headset's link can't be used: calibrate again.", "Off", UiTone.Caution);
                    default: return ("Checked once the headset is linked: calibrate with the board.", "Not checked", UiTone.Resting);
                }
            }
            if (!linked || !done) return ("Checked once the headset is linked: calibrate with the board.", "Not checked", UiTone.Resting);
            string cm = (metres * 100f).ToString("0.0", CultureInfo.InvariantCulture), deg = degrees.ToString("0.0", CultureInfo.InvariantCulture);
            if (matches) return ($"The headset and the cameras agree through the board ({cm} cm, {deg}°).", "Ready", UiTone.Safe);
            return ($"The headset and the cameras disagree by {cm} cm: calibrate again.", "Off", UiTone.Caution);
        }

        public static (string title, string line, string chip, UiTone tone)[] StartRows(bool linked)
        {
            return new[]
            {
                ("Calibrate with the board", linked ? "The headset and every camera read the board." : "Press Calibrate with the headset facing the board.",
                    linked ? "Done" : "Next", linked ? UiTone.Safe : UiTone.Accent),
                ("Take the headset", "From its chair, put it on at STAND. The training appears when you press Start VR.", linked ? "Next" : "", UiTone.Accent),
                ("Controllers for the panel", "Set them down before a try: your hands lift the box.", "", UiTone.Resting),
            };
        }

        public float SetupProgress
        {
            get
            {
                int required = 0;
                if (readiness.Fixes != null) foreach (var f in readiness.Fixes) if (f.Required) required++;
                return Mathf.Clamp01(1f - required / 6f);
            }
        }

        // The sidebar's and the Calibration card's chip
        MenuStatus.Chip QuestCalibrateChip(MenuStatus.Chip cal, bool holds)
        {
            if (!Quest || wands.Running || !holds || cal.Word == "Align") return cal;
            if (!HeadsetLinkStatus.HasLink) return new MenuStatus.Chip("Look at board", QuestLinkLine(), UiTone.Accent);
            if (LinkNeedsCheck) return new MenuStatus.Chip("Check link", QuestLinkLine(), UiTone.Caution);
            float m = QuestErrorM;
            return new MenuStatus.Chip(m >= 0f ? (m * 100f).ToString("0.0", CultureInfo.InvariantCulture) + " cm" : "Linked", QuestLinkLine(), UiTone.Safe);
        }

        MenuStatus.Chip questCalBase;

        // Start VR's "Calibrated" pill
        MenuStatus.Chip QuestStartCalibrated(MenuStatus.Chip cal)
        {
            if (!Quest || wands.Running || !(calibrationHolds || PreviewReady) || cal.Word == "Align") return cal;
            if (!HeadsetLinkStatus.HasLink) return new MenuStatus.Chip("Look at the board", "", UiTone.Accent);
            if (LinkNeedsCheck) return new MenuStatus.Chip("Check the link", "", UiTone.Caution);
            return new MenuStatus.Chip("Linked", "", UiTone.Safe);
        }

        // Room chip for the Quest
        MenuStatus.Chip QuestRoomChip(MenuStatus.Chip room, bool preview = false)
        {
            if (!Quest) return room;
            var (line, chip, _) = QuestSpaceNow();
            bool boundary = !QuestSetup.BoundaryMissing;
            bool linkOff = LinkNeedsCheck || chip == "Off";
            bool area = preview || AreaSize(QuestSetup.TrainingArea).x > 0f;
            bool floor = preview || TrainerTablet.LastCalibrated.HasValue || HeadsetLinkStatus.HasLink;
            var (word, tone) = QuestRoomWord(HeadsetLinkStatus.HasLink, linkOff, boundary, area, floor);
            string why = word == "No link" ? line : !boundary ? "Set your boundary in the headset." : linkOff ? line : "";
            return new MenuStatus.Chip(word, why, tone);
        }

        // The tracking space through the link as it stands
        (string line, string chip, UiTone tone) QuestSpaceNow()
        {
            var check = TrackingSpaceCheck.Active;
            var sp = QuestPreviewSpace ?? (check != null && check.Done, check != null && check.Matches, check != null ? check.Metres : float.NaN, check != null ? check.Degrees : float.NaN);
            return QuestSpaceFact(HeadsetLinkStatus.HasLink, QuestSetup.ReaderReason, sp.done, sp.matches, sp.metres, sp.degrees);
        }

        // The readiness with the Quest's own
        MenuStatus.Readiness QuestReadiness(MenuStatus.Readiness r)
        {
            if (!Quest) return r;
            questFixes.Clear();
            var fixes = new List<MenuStatus.Fix>(r.Fixes ?? new List<MenuStatus.Fix>());
            fixes.RemoveAll(f => f.Text.Contains("wand"));
            for (int i = 0; i < fixes.Count; i++)
                if (fixes[i].Text == "The headset is not tracked.")
                {
                    fixes[i] = new MenuStatus.Fix { Text = "The headset is not tracked: wake it on its chair.", Section = fixes[i].Section, Required = fixes[i].Required };
                    questFixes.Add(fixes[i].Text);
                }
            foreach (var d in QuestDotsNow())
            {
                if (d.Tone != UiTone.Caution || d.Fix.Length == 0 || d.Words == "Headset") continue;
                fixes.Add(new MenuStatus.Fix { Text = d.Fix, Section = (MenuStatus.Where)(int)d.Where, Required = true });
                questFixes.Add(d.Fix);
            }
            if (!HeadsetLinkStatus.HasLink)
            {
                fixes.Add(new MenuStatus.Fix { Text = NotLinkedFix, Section = MenuStatus.Where.Calibrate, Required = true });
                questFixes.Add(NotLinkedFix);
            }
            var (spaceLine, spaceChip, _) = QuestSpaceNow();
            if (spaceChip == "Off")
            {
                fixes.Add(new MenuStatus.Fix { Text = spaceLine, Section = MenuStatus.Where.Room, Required = false });
                questFixes.Add(spaceLine);
            }
            if (LinkNeedsCheck)
            {
                fixes.Add(new MenuStatus.Fix { Text = "The headset's link needs a check: see Calibrate.", Section = MenuStatus.Where.Calibrate, Required = false });
                questFixes.Add("The headset's link needs a check: see Calibrate.");
            }
            bool ready = !fixes.Exists(f => f.Required);
            return new MenuStatus.Readiness
            {
                Ready = ready,
                Word = fixes.Count == 0 ? "Ready for VR" : ToFixWords(fixes.Count),
                Tone = fixes.Count == 0 ? UiTone.Safe : UiTone.Caution,
                Fixes = fixes,
            };
        }

        readonly HashSet<string> questFixes = new HashSet<string>();

        // The sidebar's Status row for the Quest
        MenuStatus.Chip QuestStatusChip(MenuStatus.Chip c)
        {
            if (!Quest) return c;
            int n = readiness.Fixes != null ? readiness.Fixes.Count : 0;
            return new MenuStatus.Chip(n == 0 ? "Ready" : ToFixWords(n), c.Line, n == 0 ? UiTone.Safe : UiTone.Caution);
        }

        // The line under "Start anyway"
        string StartNotReadyLine() =>
            Quest && readiness.Fixes != null && readiness.Fixes.Count > 0 && questFixes.Contains(readiness.Fixes[0].Text)
                ? QuestStartAnyway : "The trainer runs, but the body may not line up until you calibrate.";

        Dot6[] QuestDotsNow()
        {
            var reader = SteamVrReader.Active;
            int bases = 0;
            bool left = false, right = false;
            if (reader != null && reader.Answering && reader.Latest(out var r) && r.Devices != null)
                foreach (var k in r.Devices.Keys)
                {
                    if (k.StartsWith("base", StringComparison.Ordinal)) bases++;
                    left |= k == "left";
                    right |= k == "right";
                }
            return HeadsetDots(QuestSetup.HeadTracked, QuestSetup.Controllers, QuestSetup.Hands, HeadsetLinkStatus.Camera, QuestSetup.BoundaryKnown, HeadsetLinkStatus.HasLink);
        }

        // For the tests' pictures
        public (bool left, bool right, int bases)? QuestPreviewDevices;
        public (bool done, bool matches, float metres, float degrees)? QuestPreviewSpace;

        // The Status cards for the Quest
        void QuestVerdicts(MenuStatus.Chip[] verdicts)
        {
            if (!Quest) return;
            if (verdicts[0].Tone == UiTone.Safe) verdicts[0].Line = "Follows the headset's wearer only.";
            if (verdicts[1].Tone == UiTone.Safe && !string.IsNullOrEmpty(verdicts[1].Word)) verdicts[1].Line = verdicts[1].Word + " placed from the board.";
            if (verdicts[2].Tone == UiTone.Safe) verdicts[2].Line = "Heard in the headset's speakers.";
            if (verdicts[3].Tone == UiTone.Safe) verdicts[3].Line = "Hears the trainee through the headset.";
            var dots = QuestDotsNow();
            int fix = 0;
            foreach (var d in dots) if (d.Tone == UiTone.Caution) fix++;
            verdicts[4] = new MenuStatus.Chip(fix == 0 ? "Ready" : ToFixWords(fix), "", fix == 0 ? UiTone.Safe : UiTone.Caution);
            if (!wands.Running && (calibrationHolds || PreviewReady))
            {
                var chip = QuestCalibrateChip(PreviewReady ? new MenuStatus.Chip("1.2 cm", "", UiTone.Safe) : questCalBase, true);
                verdicts[5] = new MenuStatus.Chip(chip.Word, QuestLinkLine(), chip.Tone);
                chips[(int)Section.Calibrate] = chip;
                if ((int)Section.Calibrate < nav.Count) nav[(int)Section.Calibrate].Chip.Set(SideChipWord(chip.Word), chip.Tone == UiTone.High ? UiTone.Caution : chip.Tone);
            }
        }

        static readonly string[] QuestCardSources = { "Skeleton service, lab computer", "Kinect and phones", "Plays in the headset", "The headset's microphone", "Quest 3, over the cable", "Board and headset" };

        string CardNameWord(int i) => Quest && i == 4 ? "Headset" : CardNames[i];

        string CardSourceWord(int i) => Quest ? QuestCardSources[i] : CardSources[i];
        string CardActionWord(int i) => Quest && i == 4 ? "Test the headset camera" : CardActions[i];

        // "Test the headset camera"
        void QuestTestCamera()
        {
            QuestSetup.WantCamera(CameraWantSeconds);
            QuestSetup.AskTestCamera();
            Open(Section.Calibrate);
        }

        readonly List<(UiShapes dot, TMP_Text words)> questDots = new List<(UiShapes, TMP_Text)>();
        TMP_Text roomScanLine;

        // The seventh dot
        public const string ReadingRoomScan = "Reading the room scan", RoomScanNoTable = "Room scan · no table";

        public static (string words, UiTone tone, string line) RoomScanDot(RealSurfaces.ScanState state, bool refused) => RoomScanDot(state, refused, false, 0, null);

        public static (string words, UiTone tone, string line) RoomScanDot(RealSurfaces.ScanState state, bool refused, bool notAnswering, int tries = 0,
            IReadOnlyList<RealSurfaces.Surface> surfaces = null)
        {
            if (refused) return (RealSurfaces.NoRoomScanDot, UiTone.Resting, RealSurfaces.AllowSpatialData);
            switch (state)
            {
                case RealSurfaces.ScanState.Ready: return (RealSurfaces.RoomScanDot + " · " + SurfacesWords(surfaces), UiTone.Safe, "");
                case RealSurfaces.ScanState.NoSurfaces: return (RoomScanNoTable, UiTone.Resting, RealSurfaces.NoSurfacesLine);
                case RealSurfaces.ScanState.NoScan: return (RealSurfaces.NoRoomScanDot, UiTone.Resting, RealSurfaces.RoomScanDotLine);
                case RealSurfaces.ScanState.Unavailable: return (RealSurfaces.NoRoomScanDot, UiTone.Resting, RealSurfaces.RoomScanDotLine);
                case RealSurfaces.ScanState.Loading: return (ReadingRoomScan, UiTone.Accent, notAnswering ? RealSurfaces.RoomScanNotAnsweringLine : "");
                default: return (RealSurfaces.RoomScanDot, UiTone.Resting, "");
            }
        }

        // "1 table", "2 tables", or "3 surfaces" when they are not all tables
        public static string SurfacesWords(IReadOnlyList<RealSurfaces.Surface> surfaces)
        {
            int n = surfaces != null ? surfaces.Count : 0, tables = 0;
            if (surfaces != null) foreach (var s in surfaces) if (s != null && s.Name == "Table") tables++;
            if (n == 0) return "no table";
            if (tables == n) return n == 1 ? "1 table" : $"{n} tables";
            return n == 1 ? "1 surface" : $"{n} surfaces";
        }

        public string RoomScanWords => questDots.Count > 6 ? questDots[6].words.text : "";
        public string RoomScanLine => roomScanLine != null && roomScanLine.gameObject.activeSelf ? roomScanLine.text : "";

        // The six dots in two columns where the card's line would be
        void DrawQuestDots(CheckCard c)
        {
            bool on = Quest;
            if (c.Line.gameObject.activeSelf == on) c.Line.gameObject.SetActive(!on);
            if (questDots.Count == 0)
            {
                if (!on) return;
                for (int i = 0; i < 7; i++)
                {
                    var dot = UiKit.Shapes(c.Border.transform, "Dot " + i, Vector2.zero, new Vector2(8f, 8f));
                    dot.Feather = 0.5f;
                    var words = UiKit.OneLine(c.Border.transform, "Dot Words " + i, "", Vector2.zero, new Vector2(120f, 18f), 12f, Text2);
                    questDots.Add((dot, words));
                }
                roomScanLine = UiKit.Paragraph(c.Border.transform, "Room Scan Line", "", Vector2.zero, new Vector2(cardW - 36f, 26f), 11f, UiKit.Muted);
                roomScanLine.lineSpacing = -8f;
            }
            if (roomScanLine.gameObject.activeSelf && !on) roomScanLine.gameObject.SetActive(false);
            foreach (var (dot, words) in questDots)
            {
                if (dot.gameObject.activeSelf != on) dot.gameObject.SetActive(on);
                if (words.gameObject.activeSelf != on) words.gameObject.SetActive(on);
            }
            if (!on) return;
            var six = QuestDotsNow();
            var (scanWords, scanTone, scanLine) = RoomScanDot(RealSurfaces.State, RealSurfaces.Refused, RealSurfaces.NotAnswering, RealSurfaces.Tries, RealSurfaces.All);
            bool scanPulse = scanTone == UiTone.Accent;
            var now = new Dot6[six.Length + 1];
            System.Array.Copy(six, now, six.Length);
            now[six.Length] = new Dot6(scanWords, scanTone);
            var top = -c.Line.rectTransform.anchoredPosition.y;
            float colW = (cardW - 36f) / 2f;
            float pitch = scanLine.Length > 0 ? 15f : 20f;
            for (int i = 0; i < questDots.Count; i++)
            {
                var (dot, words) = questDots[i];
                bool used = i < now.Length;
                if (dot.gameObject.activeSelf != used) dot.gameObject.SetActive(used);
                if (words.gameObject.activeSelf != used) words.gameObject.SetActive(used);
                if (!used) continue;
                int col = i % 2, row = i / 2;
                var d = now[i];
                float x = 18f + col * colW, y = top + row * pitch;
                bool scan = i == six.Length;
                ((RectTransform)dot.transform).anchoredPosition = new Vector2(x, -(y + 5f));
                var dc = d.Tone == UiTone.Resting ? UiKit.Muted : UiKit.ToneColor(d.Tone);
                if (scan && scanPulse) dc.a = 0.55f + 0.45f * (0.5f + 0.5f * Mathf.Cos(2f * Mathf.PI * Time.unscaledTime));
                Dot(dot, dc);
                UiKit.Place(words.rectTransform, new Vector2(x + 14f, y), new Vector2((scan ? 2f * colW : colW) - 16f, 18f));
                if (words.text != d.Words) words.text = d.Words;
                words.color = d.Tone == UiTone.Caution ? UiKit.Caution : Text2;
            }
            bool showLine = scanLine.Length > 0;
            if (roomScanLine.gameObject.activeSelf != showLine) roomScanLine.gameObject.SetActive(showLine);
            if (showLine)
            {
                if (roomScanLine.text != scanLine) roomScanLine.text = scanLine;
                int rows = (now.Length + 1) / 2;
                UiKit.Place(roomScanLine.rectTransform, new Vector2(18f, top + rows * pitch), new Vector2(cardW - 36f, 26f));
            }
        }

        RectTransform questGuide, questPicFrame;
        UiShapes questGuideShapes;
        RawImage questPic;
        TMP_Text questNoPic, questPicPoints;
        MiniChip questPicChip;
        const float SideX = 16f, SideY = 512f, SideW = 220f, HeadAboveY = 586f, PicX = 440f, PicY = 536f, PicW = 144f, PicH = 108f;

        void BuildQuestGuide(Transform draw)
        {
            questGuide = UiKit.Rect(draw, "Headset On Its Chair", Vector2.zero, new Vector2(GuideW, GuideH));
            questGuideShapes = UiKit.Shapes(questGuide, "Drawing", Vector2.zero, new Vector2(GuideW, GuideH));
            questGuideShapes.raycastTarget = false;
            var side = UiKit.OneLine(questGuide, "From The Side", "From the side", new Vector2(SideX, SideY), new Vector2(SideW, 16f), 12f, UiKit.Muted);
            UiKit.Medium(side);
            UiKit.OneLine(questGuide, "About 1 m Up", "Headset about 1 m up", new Vector2(SideX, SideY + 16f), new Vector2(SideW, 16f), 12f, UiKit.AccentHover, true);
            var name = UiKit.OneLine(questGuide, "Headset Words", "Headset", new Vector2(BoardLeft + BoardW / 2f - 60f, HeadAboveY + 18f), new Vector2(120f, 16f), 12f, Text2, true);
            name.alignment = TextAlignmentOptions.Center;
            UiKit.OneLine(questGuide, "Camera Title", "Headset camera", new Vector2(PicX, SideY), new Vector2(PicW, 18f), 12f, Text2, true);
            questPicFrame = UiKit.Block(questGuide, "Headset Picture", new Vector2(PicX, PicY), new Vector2(PicW, PicH), UiKit.Inset, 8f).rectTransform;
            questPicFrame.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            questNoPic = UiKit.Paragraph(questPicFrame, "No Picture", WakeHeadset, new Vector2(8f, 0f), new Vector2(PicW - 16f, PicH), 12f, UiKit.Muted, TextAlignmentOptions.Center);
            questNoPic.lineSpacing = 0f;
            questPic = UiKit.Rect(questPicFrame, "Picture", Vector2.zero, new Vector2(PicW, PicH)).gameObject.AddComponent<RawImage>();
            questPic.raycastTarget = false;
            var strip = UiKit.Block(questPicFrame, "Strip", new Vector2(0f, PicH - 20f), new Vector2(PicW, 20f), new Color(0f, 0f, 0f, 0.6f), 0f);
            strip.raycastTarget = false;
            questPicPoints = UiKit.OneLine(questPicFrame, "Points", "", new Vector2(6f, PicH - 20f), new Vector2(PicW - 12f, 20f), 12f, UiKit.Text, true, TextAlignmentOptions.Center);
            questPicChip = new MiniChip(questPicFrame, "Chip", 6f, 6f, false, 12f);
            foreach (var g in questGuide.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            DrawQuestGuide();
            questGuide.gameObject.SetActive(false);
        }

        // From above
        void DrawQuestGuide()
        {
            var g = questGuideShapes;
            g.Clear();
            g.Feather = 0.5f;
            var edge = new Color(UiKit.Accent.r, UiKit.Accent.g, UiKit.Accent.b, 0.6f);
            float cx = BoardLeft + BoardW / 2f, eye = HeadAboveY - 14f;
            Vector2 farL = new Vector2(BoardLeft + 4f, BoardTop + 16f), farR = new Vector2(BoardLeft + BoardW - 4f, BoardTop + 16f), at = new Vector2(cx, eye);
            Dashed(g, at, farL, edge);
            Dashed(g, at, farR, edge);
            // The headset from above
            g.Arc(new Vector2(cx, HeadAboveY + 2f), 26f, 20f, 160f, 4f, UiKit.LineStrong);
            FillRound(g, new Rect(cx - 32f, HeadAboveY - 16f, 64f, 22f), 9f, UiKit.Surface3);
            StrokeRound(g, new Rect(cx - 32f, HeadAboveY - 16f, 64f, 22f), 9f, 2f, UiKit.Accent);
            float floor = SideY + 132f, bx0 = SideX + 30f, bx1 = SideX + 112f, chair = SideX + 168f, headY = floor - 70f;
            g.Line(new Vector2(SideX + 4f, floor), new Vector2(SideX + SideW - 4f, floor), 1.5f, UiKit.LineStrong);
            g.Line(new Vector2(bx0, floor - 2f), new Vector2(bx1, floor - 2f), 4f, UiKit.Hex("#F4F6F8"), false);
            // The chair
            g.Line(new Vector2(chair - 14f, floor), new Vector2(chair - 14f, floor - 30f), 2f, Text2);
            g.Line(new Vector2(chair + 14f, floor), new Vector2(chair + 14f, floor - 30f), 2f, Text2);
            g.Line(new Vector2(chair - 16f, floor - 30f), new Vector2(chair + 16f, floor - 30f), 2.5f, Text2);
            g.Line(new Vector2(chair + 14f, floor - 30f), new Vector2(chair + 14f, headY + 6f), 2f, Text2);
            // The headset hung on the chair's back, looking down at the board
            FillRound(g, new Rect(chair - 4f, headY - 6f, 22f, 12f), 4f, UiKit.Surface3);
            StrokeRound(g, new Rect(chair - 4f, headY - 6f, 22f, 12f), 4f, 1.5f, UiKit.Accent);
            Dashed(g, new Vector2(chair - 4f, headY), new Vector2(bx0, floor - 4f), edge);
            Dashed(g, new Vector2(chair - 4f, headY), new Vector2(bx1, floor - 4f), edge);
            float mx = chair + 34f;
            g.Line(new Vector2(mx, floor), new Vector2(mx, headY), 1.5f, UiKit.Muted);
            g.Line(new Vector2(mx - 4f, floor), new Vector2(mx + 4f, floor), 1.5f, UiKit.Muted);
            g.Line(new Vector2(mx - 4f, headY), new Vector2(mx + 4f, headY), 1.5f, UiKit.Muted);
            g.Commit();
        }

        static void Dashed(UiShapes g, Vector2 a, Vector2 b, Color c, float dash = 6f, float gap = 5f)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return;
            for (float t = 0f; t < len; t += dash + gap) g.Line(a + d * (t / len), a + d * (Mathf.Min(len, t + dash) / len), 1.5f, c, false);
        }

        static List<Vector2> RoundPoints(Rect r, float radius)
        {
            var pts = new List<Vector2>();
            float rad = Mathf.Min(radius, r.width / 2f, r.height / 2f);
            void Corner(float cx, float cy, float from)
            {
                for (int i = 0; i <= 5; i++)
                {
                    float a = (from + 90f * i / 5f) * Mathf.Deg2Rad;
                    pts.Add(new Vector2(cx + rad * Mathf.Cos(a), cy + rad * Mathf.Sin(a)));
                }
            }
            Corner(r.xMin + rad, r.yMin + rad, 180f);
            Corner(r.xMax - rad, r.yMin + rad, 270f);
            Corner(r.xMax - rad, r.yMax - rad, 0f);
            Corner(r.xMin + rad, r.yMax - rad, 90f);
            return pts;
        }

        static void FillRound(UiShapes g, Rect r, float radius, Color c)
        {
            var pts = RoundPoints(r, radius);
            Vector2 mid = r.center;
            for (int i = 0; i < pts.Count; i++) g.Triangle(mid, pts[i], pts[(i + 1) % pts.Count], c);
        }

        static void StrokeRound(UiShapes g, Rect r, float radius, float width, Color c)
        {
            var pts = RoundPoints(r, radius);
            pts.Add(pts[0]);
            g.Polyline(pts, width, c);
        }

        int questGuideVersion = -1;

        void TickQuestCalibrate()
        {
            if (questGuide == null) return;
            bool on = Quest;
            if (questGuide.gameObject.activeSelf != on) questGuide.gameObject.SetActive(on);
            if (!on) return;
            QuestSetup.WantCamera(CameraWantSeconds);
            var tex = HeadsetLinkStatus.CameraPicture;
            questPic.texture = tex;
            questPic.enabled = tex != null;
            questNoPic.gameObject.SetActive(tex == null);
            if (tex != null)
            {
                float k = Mathf.Max(PicW / tex.width, PicH / tex.height);
                UiKit.Place(questPic.rectTransform, new Vector2((PicW - tex.width * k) / 2f, (PicH - tex.height * k) / 2f), new Vector2(tex.width * k, tex.height * k));
            }
            if (questGuideVersion == QuestVersion) return;
            questGuideVersion = QuestVersion;
            var (word, tone) = CameraChip(HeadsetLinkStatus.Camera);
            questPicChip.Set(word, tone);
            bool counted = CameraCounts(HeadsetLinkStatus.Camera);
            questPicPoints.text = counted ? $"{HeadsetLinkStatus.BoardPoints} of {HeadsetLinkStatus.BoardPointsAll} board points" : "";
            questPicPoints.transform.parent.Find("Strip").gameObject.SetActive(counted);
            string none = QuestSetup.CameraMessage.Length > 0 ? UiCopy.MenuText(UiCopy.Clean(QuestSetup.CameraMessage)) : WakeHeadset;
            if (questNoPic.text != none) questNoPic.text = none;
        }

        RectTransform wandCard, waysCard, placeCard, placeInset;
        UiShapes wandCardBorder, wandPicture;
        TMP_Text wandLine, waysLine, wandThen, waysTitle, placeWords;
        float questFailTop = 312f;
        MiniChip wandChip, waysChip;
        Button wandButton, cornersButton, waveButton;
        const float WandCardH = 196f, WaysCardH = 138f;

        // The right column's Quest cards, under Placement
        void BuildQuestResult(RectTransform view, float x, float rw)
        {
            wandCard = UiKit.Rect(view, "Wand 1 On The Box", new Vector2(x, 312f), new Vector2(rw, WandCardH));
            UiKit.Card(wandCard, "Card", Vector2.zero, new Vector2(rw, WandCardH), UiKit.Surface, 16f);
            wandCardBorder = UiKit.Shapes(wandCard, "Border", Vector2.zero, new Vector2(rw, WandCardH));
            var title = UiKit.OneLine(wandCard, "Title", "Wand 1 on the box", new Vector2(18f, 16f), new Vector2(rw - 36f, 22f), 16f, UiKit.Text, true);
            wandChip = new MiniChip(wandCard, "Chip", rw - 16f, 15f);
            wandChip.Squeeze(title);
            var tile = UiKit.Block(wandCard, "Picture Tile", new Vector2(18f, 50f), new Vector2(64f, 64f), UiKit.Surface3, 12f);
            wandPicture = UiKit.Shapes(tile.transform, "Picture", new Vector2(8f, 8f), new Vector2(48f, 48f));
            DrawBoxWithWand(wandPicture, UiKit.AccentHover);
            wandLine = UiKit.Paragraph(wandCard, "Line", "", new Vector2(96f, 50f), new Vector2(rw - 96f - 18f, 64f), 13f, Text2);
            wandLine.lineSpacing = 0f;
            wandButton = UiKit.Button(wandCard, "Wand 1 Is On The Box", "Wand 1 is on the box", new Vector2(18f, 126f), new Vector2(rw - 36f, 40f), UiVariant.MenuSecondary,
                PressWandOnBox, 14f, 10f);
            wandThen = UiKit.OneLine(wandCard, "Then", "Then take the headset from the chair.", new Vector2(18f, 172f), new Vector2(rw - 36f, 16f), 12f, UiKit.Muted);

            waysCard = UiKit.Rect(view, "Other Ways", new Vector2(x, 312f + WandCardH + 16f), new Vector2(rw, WaysCardH));
            UiKit.Card(waysCard, "Card", Vector2.zero, new Vector2(rw, WaysCardH), UiKit.Surface, 16f);
            waysTitle = UiKit.OneLine(waysCard, "Title", OtherWaysTitle, new Vector2(18f, 16f), new Vector2(rw - 36f, 22f), 16f, UiKit.Text, true);
            waysChip = new MiniChip(waysCard, "Chip", rw - 16f, 15f);
            waysChip.Squeeze(waysTitle);
            placeCard = (RectTransform)view.Find("Placement");
            placeInset = (RectTransform)placeCard.Find("Drawing Card");
            placeWords = placeCard.Find("Line").GetComponent<TMP_Text>();
            waysLine = UiKit.Paragraph(waysCard, "Line", "", new Vector2(18f, 44f), new Vector2(rw - 36f, 40f), 13f, Text2);
            waysLine.lineSpacing = 0f;
            cornersButton = UiKit.Button(waysCard, "Touch The Corners", "Touch the corners", new Vector2(18f, 90f), new Vector2(150f, 36f), UiVariant.MenuSecondary,
                () => PressWay(QuestSetup.OtherWay.Corners), 13f, 10f);
            waveButton = UiKit.Button(waysCard, "Move Wand 2", "Move wand 2", new Vector2(180f, 90f), new Vector2(130f, 36f), UiVariant.MenuSecondary,
                () => PressWay(QuestSetup.OtherWay.Wand2), 13f, 10f);
            wandCard.gameObject.SetActive(false);
            waysCard.gameObject.SetActive(false);
        }

        public const string OtherWaysTitle = "Link the headset another way";
        const float PlaceFullH = 296f, PlaceShortDrawH = 112f, PlaceShortH = 48f + PlaceShortDrawH + 18f;

        void PressWay(QuestSetup.OtherWay way)
        {
            if (QuestSetup.Way == way) QuestSetup.AskStopWay();
            else if (QuestSetup.Way == QuestSetup.OtherWay.None) QuestSetup.AskStartWay(way);
        }

        float wandAsked = -1f;
        string wandAskedState = "";
        static string WandStateNow => HeadsetLinkStatus.WandOnBox + "|" + HeadsetLinkStatus.WandOnBoxAt + "|" + HeadsetLinkStatus.WandOnBoxMessage;
        // For the tests' pictures
        public bool QuestPreviewMeasuring;

        bool WandMeasuring => QuestPreviewMeasuring || WandMeasuringWords(HeadsetLinkStatus.WandOnBoxMessage)
            || (wandAsked >= 0f && Time.unscaledTime - wandAsked < WandMeasureSeconds && WandStateNow == wandAskedState);

        void PressWandOnBox()
        {
            wandAsked = Time.unscaledTime;
            wandAskedState = WandStateNow;
            QuestSetup.AskMeasureWandOnBox();
            questResultVersion = -1;
        }

        // Raised whenever the link's holder or the pages' asks change
        static int QuestVersion => HeadsetLinkStatus.Version * 7919 + QuestSetup.Version;

        static void DrawBoxWithWand(UiShapes g, Color c)
        {
            g.Clear();
            g.Feather = 0.5f;
            var s = g.rectTransform.sizeDelta;
            float k = Mathf.Min(s.x, s.y) / 48f;
            Vector2 P(float x, float y) => new Vector2(x * k, y * k);
            Color top = UiKit.Hex("#CC9C6A"), left = UiKit.Hex("#B98A5A"), right = UiKit.Hex("#9C7348");
            g.Triangle(P(6, 20), P(24, 12), P(42, 20), top);
            g.Triangle(P(6, 20), P(42, 20), P(24, 28), top);
            g.Triangle(P(6, 20), P(24, 28), P(24, 46), left);
            g.Triangle(P(6, 20), P(24, 46), P(6, 38), left);
            g.Triangle(P(24, 28), P(42, 20), P(42, 38), right);
            g.Triangle(P(24, 28), P(42, 38), P(24, 46), right);
            g.Line(P(14, 20), P(28, 14), 3f * k, UiKit.Hex("#1B232D"));
            g.Ring(P(32, 12.5f), 4.2f * k, 1.8f * k, UiKit.Hex("#1B232D"));
            g.Ring(P(32, 12.5f), 6f * k, 1f * k, c);
            g.Commit();
        }

        // The Quest's cards in the result's right column
        bool FillQuestResult(bool done)
        {
            if (wandCard == null) return false;
            bool on = false;
            if (wandCard.gameObject.activeSelf != on) wandCard.gameObject.SetActive(on);
            bool ways = on && OtherWaysWanted(QuestRead, QuestErrorM, LinkNeedsCheck);
            if (waysCard.gameObject.activeSelf != ways) waysCard.gameObject.SetActive(ways);
            if (!on) return false;
            bool measuring = WandMeasuring;
            var (chip, tone, line, button, press) = WandCard(HeadsetLinkStatus.WandOnBox, HeadsetLinkStatus.WandOnBoxAt, HeadsetLinkStatus.WandOnBoxMessage, measuring);
            wandChip.Set(chip, tone);
            wandLine.text = line;
            wandLine.color = HeadsetLinkStatus.WandOnBox && !measuring ? UiKit.Safe : Text2;
            UiKit.SetLabel(wandButton, button);
            wandButton.interactable = press;
            float rw = placeCard.sizeDelta.x;
            float placeH = ways ? PlaceShortH : PlaceFullH, drawH = ways ? PlaceShortDrawH : PlaceDrawH;
            placeCard.sizeDelta = new Vector2(rw, placeH);
            placeInset.sizeDelta = new Vector2(placeInset.sizeDelta.x, drawH);
            placeView.rectTransform.sizeDelta = new Vector2(placeView.rectTransform.sizeDelta.x, drawH);
            if (placeWords.gameObject.activeSelf == ways) placeWords.gameObject.SetActive(!ways);
            bool then = HeadsetLinkStatus.HasLink && !LinkNeedsCheck;
            if (wandThen.gameObject.activeSelf != then) wandThen.gameObject.SetActive(then);
            float wandH = then ? WandCardH : WandCardH - 24f, wandTop = placeH + 16f;
            wandCard.anchoredPosition = new Vector2(wandCard.anchoredPosition.x, -wandTop);
            wandCard.sizeDelta = new Vector2(wandCard.sizeDelta.x, wandH);
            foreach (Transform child in wandCard)
                if (child.name == "Card" || child.name == "Border") ((RectTransform)child).sizeDelta = new Vector2(wandCard.sizeDelta.x, wandH);
            questFailTop = wandTop + wandH + 16f;
            var b = wandCardBorder;
            b.Clear();
            var size = b.rectTransform.sizeDelta;
            if (!HeadsetLinkStatus.WandOnBox || measuring)
                StrokeRound(b, new Rect(0.75f, 0.75f, size.x - 1.5f, size.y - 1.5f), 16f, 1.5f, UiKit.Accent);
            b.Commit();
            if (ways)
            {
                var way = QuestSetup.Way;
                var (progress, doing) = WayProgress(way, QuestSetup.CornersDone, QuestSetup.WaveSeconds);
                waysChip.Set(progress, UiTone.Accent);
                string title = way == QuestSetup.OtherWay.Corners ? "Touch the corners" : way == QuestSetup.OtherWay.Wand2 ? "Move wand 2" : OtherWaysTitle;
                if (waysTitle.text != title) waysTitle.text = title;
                string why = QuestSetup.WayMessage.Length > 0 ? QuestSetup.WayMessage : LinkNeedsCheck ? "" : HeadsetLinkStatus.PressMessage ?? "";
                waysLine.text = way != QuestSetup.OtherWay.None ? doing
                    : why.Length > 0 ? UiCopy.MenuText(UiCopy.Clean(why)) + " Keep the headset on its chair, facing the board."
                    : LinkNeedsCheck ? "The box's view disagreed three times. Keep the headset on its chair, facing the board."
                    : "The headset did not read the board. Keep the headset on its chair, facing the board.";
                UiKit.SetLabel(cornersButton, way == QuestSetup.OtherWay.Corners ? "Stop" : "Touch the corners");
                UiKit.SetLabel(waveButton, way == QuestSetup.OtherWay.Wand2 ? "Stop" : "Move wand 2");
                cornersButton.interactable = way != QuestSetup.OtherWay.Wand2;
                waveButton.interactable = way != QuestSetup.OtherWay.Corners;
                float lineW = waysCard.sizeDelta.x - 36f;
                float lineH = Mathf.Max(18f, Mathf.Ceil(waysLine.GetPreferredValues(waysLine.text, lineW, 0f).y) + 1f);
                waysLine.rectTransform.sizeDelta = new Vector2(lineW, lineH);
                float buttonsTop = 44f + lineH + 12f;
                float cw = FitButton(cornersButton), ww = FitButton(waveButton);
                ((RectTransform)cornersButton.transform).anchoredPosition = new Vector2(18f, -buttonsTop);
                ((RectTransform)waveButton.transform).anchoredPosition = new Vector2(18f + cw + 10f, -buttonsTop);
                float waysH = buttonsTop + 36f + 18f;
                waysCard.anchoredPosition = new Vector2(waysCard.anchoredPosition.x, -questFailTop);
                waysCard.sizeDelta = new Vector2(waysCard.sizeDelta.x, waysH);
                foreach (Transform child in waysCard)
                    if (child.name == "Card") ((RectTransform)child).sizeDelta = new Vector2(waysCard.sizeDelta.x, waysH);
            }
            return true;
        }

        int questResultVersion = -1;

        // While the result shows
        void TickQuestResult()
        {
            int v = QuestVersion * 2 + (WandMeasuring ? 1 : 0);
            if (!Quest || !showingResult || questResultVersion == v) return;
            questResultVersion = v;
            FillResult();
        }

        // Start VR

        readonly List<RectTransform> stepCards = new List<RectTransform>();
        readonly List<(RectTransform card, UiShapes picture, TMP_Text title, TMP_Text line, MiniChip chip)> questRows = new List<(RectTransform, UiShapes, TMP_Text, TMP_Text, MiniChip)>();
        string startLineVive = "";
        static readonly string[] StartPictures = { "board", "headset", "controller" };
        const float QuestRowH = 100f;
        public const string QuestStartLine = "In the headset now: the setup menu over the room. After Start VR: the panel, the guide and the marks, and this laptop shows the view picker.";

        void BuildQuestStart(RectTransform rt, RectTransform hero)
        {
            float w = (BodyWidth - 32f) / 3f;
            for (int i = 0; i < 3; i++)
            {
                var card = (RectTransform)UiKit.Card(rt, "Before You Start " + (i + 1), new Vector2(i * (w + 16f), BodyHeight - QuestRowH), new Vector2(w, QuestRowH), UiKit.Surface, 16f).transform;
                var tile = UiKit.Block(card, "Picture Tile", new Vector2(14f, (QuestRowH - 52f) / 2f), new Vector2(52f, 52f), UiKit.Surface3, 12f);
                var pic = UiKit.Shapes(tile.transform, "Picture", new Vector2(8f, 8f), new Vector2(36f, 36f));
                DrawStartPicture(pic, StartPictures[i]);
                var title = UiKit.OneLine(card, "Title", "", new Vector2(78f, 12f), new Vector2(w - 78f - 14f, 20f), 14f, UiKit.Text, true);
                var chip = new MiniChip(card, "Chip", w - 12f, 10f, true, 12f);
                chip.Squeeze(title);
                var line = UiKit.Paragraph(card, "Line", "", new Vector2(78f, 34f), new Vector2(w - 78f - 14f, QuestRowH - 42f), 12f, Text2);
                line.lineSpacing = 0f;
                card.gameObject.SetActive(false);
                questRows.Add((card, pic, title, line, chip));
            }
            startLineVive = startLine.text;
        }

        // The rows' pictures
        static void DrawStartPicture(UiShapes g, string what)
        {
            switch (what)
            {
                case "box":
                    DrawBoxWithWand(g, UiKit.AccentHover);
                    return;
                case "headset":
                case "calibrate":
                    MenuIcons.Draw(g, what, Text2);
                    return;
                case "board":
                {
                    g.Clear();
                    var bs = g.rectTransform.sizeDelta;
                    float sq = Mathf.Min(bs.x, bs.y) / 5f;
                    for (int r = 0; r < 4; r++)
                        for (int c = 0; c < 5; c++)
                            if ((r + c) % 2 == 0) FillRound(g, new Rect(c * sq, sq * 0.5f + r * sq, sq, sq), 0.5f, Text2);
                    g.Commit();
                    return;
                }
            }
            g.Clear();
            g.Feather = 0.5f;
            var s = g.rectTransform.sizeDelta;
            float k = Mathf.Min(s.x, s.y) / 24f;
            var pts = new List<Vector2>();
            foreach (var run in MenuIcons.Path("M8 4 C8 2.5 9.5 1.5 12 1.5 C14.5 1.5 16 2.5 16 4 L15 9 L14 21 C14 22 13 22.5 12 22.5 C11 22.5 10 22 10 21 L9 9 Z"))
            {
                pts.Clear();
                foreach (var v in run) pts.Add(v * k);
                g.Polyline(pts, Mathf.Max(0.8f, 1.8f * k - 0.5f), Text2);
            }
            g.Line(new Vector2(9f, 9f) * k, new Vector2(15f, 9f) * k, Mathf.Max(0.8f, 1.8f * k - 0.5f), Text2);
            g.Commit();
        }

        // Start VR on the Quest
        void TickQuestStart()
        {
            if (questRows.Count == 0) return;
            bool on = Quest;
            foreach (var c in stepCards) if (c.gameObject.activeSelf == on) c.gameObject.SetActive(!on);
            foreach (var r in questRows) if (r.card.gameObject.activeSelf != on) r.card.gameObject.SetActive(on);
            string want = on ? QuestStartLine : startLineVive;
            if (startLine.text != want) startLine.text = want;
            float heroH = BodyHeight - (on ? QuestRowH : StepCardH) - 16f;
            if (Mathf.Abs(startHero.sizeDelta.y - heroH) > 0.5f) startHero.sizeDelta = new Vector2(startHero.sizeDelta.x, heroH);
            if (!on) return;
            var rows = StartRowsV2(HeadsetLinkStatus.HasLink, HeadsetLinkStatus.HasLink ? HeadsetLinkStatus.RenewedAt.ToString("HH:mm", CultureInfo.InvariantCulture) : "");
            for (int i = 0; i < 3; i++)
            {
                var (_, _, title, line, chip) = questRows[i];
                if (title.text != rows[i].title) title.text = rows[i].title;
                if (line.text != rows[i].line) line.text = rows[i].line;
                chip.Set(rows[i].chip, rows[i].tone);
            }
        }

        RectTransform questFeed;
        RawImage feedPic;
        TMP_Text feedNone, feedPoints;
        MiniChip feedChip;
        string roomEmptyVive = "";
        const float FeedW = GuideW, FeedPicH = (GuideW - 32f) * 0.75f;

        void BuildQuestFeed(RectTransform view)
        {
            questFeed = (RectTransform)UiKit.Card(view, "Headset Camera", Vector2.zero, new Vector2(FeedW, GuideH), UiKit.Surface, 16f).transform;
            UiKit.OneLine(questFeed, "Title", "Headset camera", new Vector2(16f, 14f), new Vector2(FeedW - 32f, 22f), 16f, UiKit.Text, true);
            feedChip = new MiniChip(questFeed, "Chip", FeedW - 16f, 13f);
            var frame = UiKit.Block(questFeed, "Picture", new Vector2(16f, 48f), new Vector2(FeedW - 32f, FeedPicH), UiKit.Inset, 10f).rectTransform;
            frame.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            feedNone = UiKit.Paragraph(frame, "No Picture", WakeHeadset, new Vector2(40f, 0f), new Vector2(FeedW - 32f - 80f, FeedPicH), 15f, UiKit.Muted, TextAlignmentOptions.Center);
            feedNone.lineSpacing = 0f;
            feedPic = UiKit.Rect(frame, "Live", Vector2.zero, new Vector2(FeedW - 32f, FeedPicH)).gameObject.AddComponent<RawImage>();
            feedPic.raycastTarget = false;
            feedPoints = UiKit.OneLine(questFeed, "Points", "", new Vector2(16f, 48f + FeedPicH + 12f), new Vector2(FeedW - 32f, 20f), 14f, Text2, true);
            var how = UiKit.Paragraph(questFeed, "How", "Wear the headset and look down at the board from its end, or set it on its chair facing the board. Hold still while it reads.",
                new Vector2(16f, 48f + FeedPicH + 14f), new Vector2(FeedW - 32f, 44f), 13f, UiKit.Muted);
            how.lineSpacing = 0f;
            foreach (var g in questFeed.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            questFeed.gameObject.SetActive(false);
        }

        int feedVersion = -1;

        // Calibrate on the Quest
        void LayQuestCalibrate()
        {
            if (questFeed == null) return;
            bool on = Quest;
            if (questFeed.gameObject.activeSelf != on) questFeed.gameObject.SetActive(on);
            foreach (var name in new[] { "Guide", "Wands" })
            {
                var t = guideView.Find(name);
                if (t != null && t.gameObject.activeSelf == on) t.gameObject.SetActive(!on);
            }
            if (pivotButton.gameObject.activeSelf == on) pivotButton.gameObject.SetActive(!on);
            if (endsLine.gameObject.activeSelf == on) endsLine.gameObject.SetActive(!on);
            float top = on ? 0f : WandsCardH + 16f;
            if (Mathf.Abs(-camsCardRt.anchoredPosition.y - top) > 0.5f) camsCardRt.anchoredPosition = new Vector2(camsCardRt.anchoredPosition.x, -top);
            if (!on) return;
            var tex = HeadsetLinkStatus.CameraPicture;
            feedPic.texture = tex;
            feedPic.enabled = tex != null;
            if (feedNone.gameObject.activeSelf == (tex != null)) feedNone.gameObject.SetActive(tex == null);
            if (tex != null)
            {
                float w = FeedW - 32f, k = Mathf.Max(w / tex.width, FeedPicH / tex.height);
                UiKit.Place(feedPic.rectTransform, new Vector2((w - tex.width * k) / 2f, (FeedPicH - tex.height * k) / 2f), new Vector2(tex.width * k, tex.height * k));
            }
            if (feedVersion == QuestVersion) return;
            feedVersion = QuestVersion;
            var (word, tone) = CameraChipCounted(HeadsetLinkStatus.Camera, HeadsetLinkStatus.BoardPoints, HeadsetLinkStatus.BoardPointsAll, HeadsetLinkStatus.CameraPicture != null);
            feedChip.Set(word, tone);
            string none = QuestSetup.CameraMessage.Length > 0 ? UiCopy.MenuText(UiCopy.Clean(QuestSetup.CameraMessage)) : WakeHeadset;
            if (feedNone.text != none) feedNone.text = none;
            bool counted = CameraCounts(HeadsetLinkStatus.Camera);
            string fps = QuestSetup.CameraFps > 0f ? " · " + Mathf.RoundToInt(QuestSetup.CameraFps).ToString(CultureInfo.InvariantCulture) + " pictures a second" : "";
            feedPoints.text = "";
        }

        // The result's figures on the Quest
        void QuestFigures()
        {
            bool on = Quest;
            var parent = figures[0].transform.parent;
            string[] vive = { "expected position error", "expected turn error", "cameras read the board" };
            string[] quest = { "headset to the board", "cameras read the board", "anchor boards learned" };
            for (int i = 0; i < 3; i++)
            {
                var label = parent.Find("Figure Label " + i).GetComponent<TMP_Text>();
                string want = on ? quest[i] : vive[i];
                if (label.text != want) label.text = want;
            }
            if (!on) return;
            var (value, _, _) = BoardReadRow(QuestRead, QuestErrorM);
            figures[0].text = value == "reading" ? "–" : value;
            figures[1].text = figures[2].text;
            figures[2].text = $"{QuestSetup.AnchorsLearnedCount} of {QuestSetup.AnchorsAll}";
        }

        // every frame

        void TickQuest()
        {
            TickQuestTrainee();
            if (!Quest) return;
            SetupSign.Ensure();
            if (roomEmpty != null)
            {
                string empty = "The room is drawn from the board once the cameras and the headset have read it.";
                if (roomEmpty.text != empty) roomEmpty.text = empty;
            }
            if (roomServices != null && roomServices.gameObject.activeSelf) roomServices.gameObject.SetActive(false);
            if (checkRoom != null && checkRoom.gameObject.activeSelf) checkRoom.gameObject.SetActive(false);
            TickQuestResult();
        }
    }
}
