using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // Quest-only menu pages: Calibrate, result, headset dots, Start VR rows and Trainee and task
    public sealed partial class MainMenu
    {
        public const string NotLinkedFix = "The headset is not linked to the board yet: look at the board.";
        public const string LookAtBoardLine = "Look at the board: the headset links itself as soon as it sees it.";
        public const string QuestOrHeadset = "Change any time with Real room on the panel.";

        static string QuestStartNote => QuestOrHeadset;
        public const string HandsQuietLine = "Controllers and hands both work the panels; hands rest during a try.";
        public const string AnchorsLine = "Letter-size boards for the headset only. Everything works without them.";
        public const string LookingWords = "Looking for the board", PlaceCalibrateWords = "Calibrate to place the cameras.";
        public const string EveryStartLine = "The headset links itself as soon as it sees the board, with no press. Until then the menu says “Look at the board”.";

        // The headset camera's chip with its count
        public static (string word, UiTone tone) CameraChipCounted(HeadsetLinkStatus.CameraState cam, int points, int all, bool picture = false)
        {
            if ((cam == HeadsetLinkStatus.CameraState.SeesBoard || cam == HeadsetLinkStatus.CameraState.PartOfBoard) && points <= 0) return ("No board", UiTone.Caution);
            if (cam == HeadsetLinkStatus.CameraState.Waiting && picture) return (LookingWords, UiTone.Accent);
            switch (cam)
            {
                case HeadsetLinkStatus.CameraState.SeesBoard: return ($"Sees the board · {points} of {all}", UiTone.Safe);
                case HeadsetLinkStatus.CameraState.PartOfBoard: return ($"Part of the board · {points} of {all}", UiTone.Caution);
                default: return CameraChip(cam);
            }
        }

        // A room camera's chip on Calibrate
        public static (string word, UiTone tone) RoomCameraChip(bool seen, bool whole, DateTime? kept, bool everPlaced = true)
        {
            if (seen && whole) return ("All of the board", UiTone.Safe);
            if (seen) return ("Part of it", UiTone.Caution);
            if (!everPlaced) return ("Not placed", UiTone.Caution);
            return kept.HasValue ? ("Kept, " + kept.Value.ToString("HH:mm", CultureInfo.InvariantCulture), UiTone.Resting) : ("No board", UiTone.Caution);
        }

        // The result's five rows on the Quest
        public static readonly string[] QuestRowNames = { "Headset read the board", "Board read by every camera", "Kinect and phones placed", "Anchor boards", "Sent to the posture service" };

        public static (string value, string tol, bool ok)[] QuestRows(bool? read, float differenceM, string cause, int found, int all, bool kinect, int anchors, bool done, DateTime? finished)
        {
            var headset = BoardReadRow(read, differenceM);
            if (read == false) headset = ("not read", ShortCause(cause), false);
            return new[]
            {
                headset,
                (all > 0 ? $"{found} of {all}" : "–", kinect ? "same reading" : "the Kinect must read it", kinect && found == all),
                (done ? $"{found} of {all}" : "–", "from the board", done),
                ($"{anchors} of {QuestSetup.AnchorsAll}", "optional", true),
                (done && finished.HasValue ? finished.Value.ToString("HH:mm", CultureInfo.InvariantCulture) : "not sent", done ? "saved" : "", done),
            };
        }

        // The reader's cause as the row's few words
        public static string ShortCause(string cause)
        {
            string c = (cause ?? "").ToLowerInvariant();
            if (c.Contains("part")) return "part in view";
            if (c.Contains("no picture") || c.Contains("camera")) return "no picture";
            if (c.Contains("no board") || c.Contains("not in view") || c.Contains("didn't see") || c.Contains("did not see")) return "no board";
            return "see above";
        }

        public static (string heading, string line, bool warned) QuestResultWords(bool? read, float differenceM, string cause)
        {
            const string placed = " The room cameras are placed.";
            if (ReadWithin(read, differenceM)) return ("Calibrated", "The headset is linked to the board." + placed, false);
            if (read == false)
            {
                string why = UiCopy.MenuText(UiCopy.Clean(cause ?? "")).Trim();
                if (why.Length == 0) why = "Look at the middle of the board, with all of it in view, and press again.";
                if (!why.EndsWith(".")) why += ".";
                return ("The headset did not read the board", why + placed, true);
            }
            if (read == true) return ("Calibrated, with a warning", "The headset read the board more than 2 cm off: look at all of it and press again." + placed, true);
            return ("Calibrated", "The room cameras are placed. The headset is still reading the board.", false);
        }

        // The Headset card's six dots
        public static Dot6[] HeadsetDots(bool head, int controllers, int hands, HeadsetLinkStatus.CameraState cam, bool? boundary, bool linked)
        {
            controllers = Mathf.Clamp(controllers, 0, 2);
            hands = Mathf.Clamp(hands, 0, 2);
            var camTone = cam == HeadsetLinkStatus.CameraState.Off ? UiTone.Caution : cam == HeadsetLinkStatus.CameraState.Waiting ? UiTone.Resting : UiTone.Safe;
            return new[]
            {
                new Dot6("Headset", head ? UiTone.Safe : UiTone.Caution, head ? "" : "The headset is not tracked: wake it on its chair.", Section.Room),
                new Dot6($"Controllers {controllers} of 2", controllers == 2 ? UiTone.Safe : UiTone.Resting),
                new Dot6($"Hands {hands} of 2", hands == 2 ? UiTone.Safe : UiTone.Resting),
                new Dot6("Camera", camTone, camTone == UiTone.Caution ? "The headset camera sends no pictures: see Calibrate." : "", Section.Calibrate),
                boundary == true ? new Dot6(BoundarySetWords, UiTone.Safe, "", Section.Room)
                : boundary == false ? new Dot6(NoBoundaryWords, UiTone.Caution, SetBoundaryFix, Section.Room)
                : new Dot6(BoundaryUnknownWords, UiTone.Resting, "", Section.Room),
                new Dot6("Linked to the board", linked ? UiTone.Safe : UiTone.Resting),
            };
        }

        public const string BoundarySetWords = "Boundary set", NoBoundaryWords = "No boundary", BoundaryUnknownWords = "Boundary", SetBoundaryFix = "Set your boundary in the headset.";
        public const string BoundaryAskingLine = "Asking the headset about its boundary.";
        public const string BoundaryOverCableLine = "Set in the headset. Over the cable its outline stays in the headset, so the training area here follows the room cameras.";
        public const string BoundaryOutlineLine = "From the headset. The training area keeps inside it.";

        // Room's Boundary card
        public static (string chip, UiTone tone, string line) BoundaryCard(bool outline, bool? inHeadset) =>
            outline ? ("Set", UiTone.Safe, BoundaryOutlineLine)
            : inHeadset == true ? ("Set", UiTone.Safe, BoundaryOverCableLine)
            : inHeadset == false ? ("To set", UiTone.Caution, SetBoundaryFix)
            : ("Asking", UiTone.Resting, BoundaryAskingLine);

        // Start VR's rows
        public static (string title, string line, string chip, UiTone tone)[] StartRowsV2(bool linked, string at)
        {
            return new[]
            {
                ("Headset linked", linked ? (string.IsNullOrEmpty(at) ? "It saw the board and linked itself." : $"It saw the board at {at} and linked itself.")
                    : "Look at the board with the headset: it links itself.", linked ? "Done" : "Next", linked ? UiTone.Safe : UiTone.Accent),
                ("Take the headset", "From its chair, put it on at STAND. The training appears when you press Start VR.", linked ? "Next" : "", UiTone.Accent),
                ("Controllers or hands", "Point and press, or pinch. Set the controllers down before a try.", "", UiTone.Resting),
            };
        }

        RectTransform roomCamsCard, anchorsCard, feedOverlayRt;
        UiShapes feedOverlay;
        TMP_Text anchorsCount, anchorsLine;
        readonly List<(RectTransform row, RawImage pic, TMP_Text name, MiniChip chip)> roomCamRows = new List<(RectTransform, RawImage, TMP_Text, MiniChip)>();
        TileList roomCamList;
        MiniChip roomCamsCount;
        readonly List<CameraRoster.Entry> roomCamEntries = new List<CameraRoster.Entry>();
        public TileList RoomCamerasList => roomCamList;
        readonly List<UiShapes> anchorSquares = new List<UiShapes>();
        // Under each square while that board learns
        readonly List<UiShapes> anchorBars = new List<UiShapes>();
        public const float AnchorBarW = 34f, AnchorBarH = 3f, AnchorBarGap = 2f;
        MiniChip anchorsChip;
        const float RoomCamsH = 236f, AnchorsH = 150f, RoomCamPicW = 72f, RoomCamPicH = 44f, AnchorColW = 58f;

        // One headset state for the result, Status and the chips
        public static bool? HeadsetReadNow(bool? pressRead, bool linkedNow) => pressRead == false && linkedNow ? true : pressRead;

        public static float HeadsetErrorNow(bool? pressRead, float pressDifferenceM, bool linkedNow, float linkRmsM) =>
            pressRead == true && pressDifferenceM >= 0f ? pressDifferenceM : linkedNow ? linkRmsM : pressDifferenceM;

        bool QuestLinkedNow => HeadsetLinkStatus.HasLink && !LinkNeedsCheck;
        bool? QuestRead => HeadsetReadNow(HeadsetLinkStatus.HeadsetReadBoard, QuestLinkedNow);
        float QuestErrorM => HeadsetErrorNow(HeadsetLinkStatus.HeadsetReadBoard, HeadsetLinkStatus.BoardDifferenceM, QuestLinkedNow, HeadsetLinkStatus.Current.RmsM);

        // The sidebar's chip words
        public const string SideNoLinkWord = "No link", SideCheckWord = "Check";
        static string SideChipWord(string word) => word == "Look at board" ? SideNoLinkWord : word == "Check link" ? SideCheckWord : word;

        // "Learned 2 of 3"
        public static string AnchorsCountWords(int learned, int all) => $"Learned {learned} of {all}";

        // A learning board's bar
        public static void DrawAnchorBar(UiShapes g, int views, int needed)
        {
            g.Clear();
            needed = Mathf.Max(1, needed);
            float seg = (AnchorBarW - (needed - 1) * AnchorBarGap) / needed;
            for (int k = 0; k < needed; k++)
            {
                float x0 = k * (seg + AnchorBarGap), x1 = x0 + seg;
                var c = k < views ? UiKit.Accent : UiKit.LineStrong;
                g.Triangle(new Vector2(x0, 0f), new Vector2(x1, 0f), new Vector2(x1, AnchorBarH), c);
                g.Triangle(new Vector2(x0, 0f), new Vector2(x1, AnchorBarH), new Vector2(x0, AnchorBarH), c);
            }
            g.Commit();
        }

        // The anchor boards as printed
        public static string AnchorName(int i) => "Anchor " + (char)('A' + i);
        // Under each square on the Anchor boards card
        public static string AnchorLetter(int i) => ((char)('A' + i)).ToString();

        void BuildQuestColumn(RectTransform view)
        {
            float x = GuideW + 16f, w = BodyWidth - x;
            roomCamsCard = (RectTransform)UiKit.Card(view, "Room Cameras", new Vector2(x, 0f), new Vector2(w, RoomCamsH), UiKit.Surface, 14f).transform;
            var title = UiKit.OneLine(roomCamsCard, "Title", "Room cameras", new Vector2(16f, 14f), new Vector2(w - 32f, 22f), 16f, UiKit.Text, true);
            roomCamsCount = new MiniChip(roomCamsCard, "Count", w - 14f, 13f);
            roomCamsCount.Squeeze(title);
            UiKit.OneLine(roomCamsCard, "Line", "They read the board at the same moment.", new Vector2(16f, 38f), new Vector2(w - 32f, 18f), 12f, UiKit.Muted);
            float rowW = w - 32f - TileList.Gutter + 8f;
            roomCamList = TileList.Build(roomCamsCard, "Rows", new Vector2(16f, 66f), new Vector2(rowW, 160f),
                TileList.Geometry.Grid(1, new Vector2(rowW, 48f), 8f, 160f));
            anchorsCard = (RectTransform)UiKit.Card(view, "Anchor Boards", new Vector2(x, RoomCamsH + 16f), new Vector2(w, AnchorsH), UiKit.Surface, 14f).transform;
            var at = UiKit.OneLine(anchorsCard, "Title", "Anchor boards", new Vector2(16f, 14f), new Vector2(w - 32f, 22f), 16f, UiKit.Text, true);
            anchorsChip = new MiniChip(anchorsCard, "Chip", w - 16f, 13f);
            anchorsChip.Squeeze(at);
            anchorsChip.Set("Optional", UiTone.Resting);
            for (int i = 0; i < QuestSetup.AnchorsAll; i++)
            {
                var sq = UiKit.Shapes(anchorsCard, "Anchor " + (i + 1), new Vector2(16f + i * AnchorColW + (AnchorColW - 34f) / 2f, 46f), new Vector2(34f, 34f));
                sq.Feather = 0.5f;
                anchorSquares.Add(sq);
                var bar = UiKit.Shapes(anchorsCard, "Anchor Bar " + (i + 1), new Vector2(16f + i * AnchorColW + (AnchorColW - AnchorBarW) / 2f, 84f), new Vector2(AnchorBarW, AnchorBarH));
                bar.Feather = 0.25f;
                bar.gameObject.SetActive(false);
                anchorBars.Add(bar);
                var n = UiKit.OneLine(anchorsCard, "Anchor Word " + (i + 1), AnchorLetter(i), new Vector2(16f + i * AnchorColW, 92f), new Vector2(AnchorColW, 16f), 12f, UiKit.Muted);
                n.alignment = TextAlignmentOptions.Center;
                n.textWrappingMode = TextWrappingModes.NoWrap;
                n.overflowMode = TextOverflowModes.Overflow;
            }
            anchorsCount = UiKit.OneLine(anchorsCard, "Count", "", new Vector2(16f + 3f * AnchorColW + 8f, 52f), new Vector2(w - 32f - 3f * AnchorColW - 8f, 22f), 15f, UiKit.Text, true);
            anchorsLine = UiKit.Paragraph(anchorsCard, "Line", AnchorsLine, new Vector2(16f, 112f), new Vector2(w - 32f, 34f), 12f, UiKit.Muted);
            anchorsLine.lineSpacing = 0f;
            foreach (var g in roomCamsCard.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            foreach (var g in anchorsCard.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            roomCamList.KeepRays();
            feedOverlayRt = UiKit.Rect(feedPic.rectTransform, "Board", Vector2.zero, Vector2.zero);
            feedOverlayRt.anchorMin = Vector2.zero;
            feedOverlayRt.anchorMax = Vector2.one;
            feedOverlayRt.offsetMin = feedOverlayRt.offsetMax = Vector2.zero;
            feedOverlay = feedOverlayRt.gameObject.AddComponent<UiShapes>();
            feedOverlay.raycastTarget = false;
            roomCamsCard.gameObject.SetActive(false);
            anchorsCard.gameObject.SetActive(false);
        }

        int overlayVersion = -1;
        Vector2 overlaySize;

        void TickQuestColumn()
        {
            if (roomCamsCard == null) return;
            bool on = Quest;
            if (roomCamsCard.gameObject.activeSelf != on) roomCamsCard.gameObject.SetActive(on);
            if (anchorsCard.gameObject.activeSelf != on) anchorsCard.gameObject.SetActive(on);
            if (camsCardRt.gameObject.activeSelf == on) camsCardRt.gameObject.SetActive(!on);
            if (!on) return;
            var hub = tablet.Hub;
            var state = hub != null ? hub.CameraState : null;
            var boards = tablet.Sensors != null ? tablet.Sensors.Boards : null;
            // Every room camera the service lists, in the one order
            RoomCamEntries(state);
            int n = roomCamEntries.Count;
            roomCamList.SetCount(n);
            roomCamsCount.Set(n > 0 ? n.ToString(CultureInfo.InvariantCulture) : "", UiTone.Resting);
            var near = new HashSet<int>(roomCamList.InView(1));
            for (int i = 0; i < Mathf.Max(n, roomCamRows.Count); i++)
            {
                bool shown = i < n;
                if (!shown)
                {
                    if (roomCamRows[i].row.gameObject.activeSelf) roomCamRows[i].row.gameObject.SetActive(false);
                    continue;
                }
                var (row, pic, name, chip) = RoomCamRowAt(i);
                if (!row.gameObject.activeSelf) row.gameObject.SetActive(true);
                var at = roomCamList.At(i);
                row.anchoredPosition = new Vector2(at.x, -at.y);
                var e = roomCamEntries[i];
                int index = e.Index;
                if (name.text != e.Name) name.text = e.Name;
                if (!near.Contains(i)) continue;
                var tex = hub.PictureOf(index, out _);
                pic.texture = tex;
                pic.enabled = tex != null;
                if (tex != null)
                {
                    float k = Mathf.Max(RoomCamPicW / tex.width, RoomCamPicH / tex.height);
                    UiKit.Place(pic.rectTransform, new Vector2((RoomCamPicW - tex.width * k) / 2f, (RoomCamPicH - tex.height * k) / 2f), new Vector2(tex.width * k, tex.height * k));
                }
                BoardView b = null;
                if (boards != null) foreach (var x in boards) if (x != null && x.N == index) b = x;
                bool everPlaced = PlacedNow(e.Cam, e.Kinect) != false;
                var (word, tone) = RoomCameraChip(b != null && b.Seen, b != null && b.Readable && b.Whole, TrainerTablet.LastCalibrated, everPlaced);
                if (PlacedNow(e.Cam, e.Kinect) == false && PlacingNow(e.Cam)) (word, tone) = (PlacingWord, UiTone.Caution);
                chip.Set(word, tone);
            }
            for (int i = 0; i < anchorSquares.Count; i++)
            {
                var g = anchorSquares[i];
                bool learned = QuestSetup.AnchorsLearned[i];
                Color c = learned ? UiKit.Safe : UiKit.Muted;
                bool seen = i < HeadsetLinkStatus.AnchorsSeen.Length && HeadsetLinkStatus.AnchorsSeen[i];
                g.Clear();
                FillRound(g, new Rect(0f, 0f, 34f, 34f), 6f, UiKit.Inset);
                StrokeRound(g, new Rect(1f, 1f, 32f, 32f), 6f, seen ? 2f : 1.5f, seen ? UiKit.Accent : c);
                FillRound(g, new Rect(9f, 9f, 16f, 16f), 2f, c);
                FillRound(g, new Rect(13f, 13f, 8f, 8f), 1f, UiKit.Inset);
                g.Commit();
            }
            for (int i = 0; i < anchorBars.Count; i++)
            {
                bool learning = i < HeadsetLinkStatus.AnchorLearning.Length && HeadsetLinkStatus.AnchorLearning[i];
                if (anchorBars[i].gameObject.activeSelf != learning) anchorBars[i].gameObject.SetActive(learning);
                if (learning) DrawAnchorBar(anchorBars[i], HeadsetLinkStatus.AnchorViews[i], HeadsetLinkStatus.AnchorViewsNeeded[i]);
            }
            string count = AnchorsCountWords(QuestSetup.AnchorsLearnedCount, QuestSetup.AnchorsAll);
            if (anchorsCount.text != count) anchorsCount.text = count;
            string seenLine = HeadsetLinkStatus.AnchorsSeenLine ?? "";
            string aline = seenLine.Length > 0 ? UiCopy.MenuText(UiCopy.Clean(seenLine)) : AnchorsLine;
            if (anchorsLine.text != aline) anchorsLine.text = aline;
            DrawBoardOverlay();
        }

        // The board as the headset reads it
        void DrawBoardOverlay()
        {
            var tex = HeadsetLinkStatus.CameraPicture;
            var size = feedOverlayRt.rect.size;
            if (overlayVersion == QuestVersion && size == overlaySize) return;
            overlayVersion = QuestVersion;
            overlaySize = size;
            var g = feedOverlay;
            g.Clear();
            g.Feather = 0.5f;
            var outline = QuestSetup.BoardOutline;
            var points = QuestSetup.BoardPoints;
            if (tex != null && tex.width > 0 && tex.height > 0 && (outline.Length == 4 || points.Length > 0))
            {
                var k = new Vector2(size.x / tex.width, size.y / tex.height);
                Vector2 P(Vector2 px) => new Vector2(px.x * k.x, px.y * k.y);
                Color c = HeadsetLinkStatus.Camera == HeadsetLinkStatus.CameraState.SeesBoard ? UiKit.Safe : UiKit.Caution;
                if (outline.Length == 4)
                {
                    var loop = new List<Vector2> { P(outline[0]), P(outline[1]), P(outline[2]), P(outline[3]), P(outline[0]) };
                    g.Polyline(loop, 2.5f, c);
                    Vector2 c1 = P(outline[0]);
                    g.Line(c1, c1 + (P(outline[1]) - c1) * 0.3f, 3f, UiKit.Hex("#FF6B6B"));
                    g.Line(c1, c1 + (P(outline[3]) - c1) * 0.3f, 3f, UiKit.Accent);
                }
                foreach (var p in points) g.Disc(P(p), 3f, c);
            }
            g.Commit();
        }

        RectTransform resultPicCard, everyStartCard;
        RawImage resultPic;
        MiniChip resultPicChip;

        void BuildQuestResultColumn(RectTransform view, float x, float rw)
        {
            resultPicCard = (RectTransform)UiKit.Card(view, "Headset Camera Result", new Vector2(x, 0f), new Vector2(rw, 232f), UiKit.Surface, 16f).transform;
            var t = UiKit.OneLine(resultPicCard, "Title", "Headset camera", new Vector2(18f, 16f), new Vector2(rw - 36f, 22f), 16f, UiKit.Text, true);
            resultPicChip = new MiniChip(resultPicCard, "Chip", rw - 16f, 15f);
            resultPicChip.Squeeze(t);
            var frame = UiKit.Block(resultPicCard, "Picture", new Vector2(18f, 48f), new Vector2(rw - 36f, 166f), UiKit.Inset, 10f).rectTransform;
            frame.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            resultPic = UiKit.Rect(frame, "Live", Vector2.zero, new Vector2(rw - 36f, 166f)).gameObject.AddComponent<RawImage>();
            resultPic.raycastTarget = false;
            everyStartCard = (RectTransform)UiKit.Card(view, "At Every Start", new Vector2(x, 248f), new Vector2(rw, 120f), UiKit.Surface, 16f).transform;
            UiKit.OneLine(everyStartCard, "Title", "At every start", new Vector2(18f, 16f), new Vector2(rw - 36f, 22f), 16f, UiKit.Text, true);
            var line = UiKit.Paragraph(everyStartCard, "Line", EveryStartLine, new Vector2(18f, 46f), new Vector2(rw - 36f, 60f), 13f, Text2);
            line.lineSpacing = 0f;
            foreach (var g in resultPicCard.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            foreach (var g in everyStartCard.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            resultPicCard.gameObject.SetActive(false);
            everyStartCard.gameObject.SetActive(false);
        }

        // The Quest result column
        bool FillQuestResultColumn(out float failTop)
        {
            failTop = 312f;
            if (resultPicCard == null) return false;
            bool on = Quest;
            if (resultPicCard.gameObject.activeSelf != on) resultPicCard.gameObject.SetActive(on);
            if (everyStartCard.gameObject.activeSelf != on) everyStartCard.gameObject.SetActive(on);
            if (placeCard != null && placeCard.gameObject.activeSelf == on) placeCard.gameObject.SetActive(!on);
            if (!on) return false;
            var tex = HeadsetLinkStatus.CameraPicture;
            resultPic.texture = tex;
            resultPic.enabled = tex != null;
            if (tex != null)
            {
                var s = resultPic.rectTransform.parent as RectTransform;
                float w = s.sizeDelta.x, h = s.sizeDelta.y, k = Mathf.Max(w / tex.width, h / tex.height);
                UiKit.Place(resultPic.rectTransform, new Vector2((w - tex.width * k) / 2f, (h - tex.height * k) / 2f), new Vector2(tex.width * k, tex.height * k));
            }
            if (HeadsetLinkStatus.HasLink && HeadsetLinkStatus.State != HeadsetLinkStatus.LinkState.Check) resultPicChip.Set("Linked", UiTone.Safe);
            else if (LinkNeedsCheck) resultPicChip.Set("Check link", UiTone.Caution);
            else resultPicChip.Set("Look at board", UiTone.Accent);
            failTop = 248f + 120f + 16f;
            return true;
        }

        // Place object

        public const float QuestPlaceTileW = 170f, QuestPlacePicW = 150f, QuestPlacePicH = 96f, QuestPlaceTileTop = 44f;
        public const string HeadsetTooWords = ", the headset's too.";
        static readonly System.Text.RegularExpressions.Regex ReadInAll = new System.Text.RegularExpressions.Regex(@"^(\d+) markers? read in all\.");
        PlaceFeed placeHeadsetFeed;
        bool placeQuestLaid;

        public RectTransform PlaceHeadsetTile => placeHeadsetFeed != null ? placeHeadsetFeed.Root : null;

        void QuestPlaceTiles()
        {
            if (!Quest || placePanel == null) return;
            QuestPlaceMapEmpty();
            EnsurePlaceStrip();
            if (!placeQuestLaid)
            {
                placeQuestLaid = true;
                var h = BuildFeed(placeStrip.Items, 99, 0f, QuestPlaceTileW, PlaceSmallTileH, PlaceSmallTileGap, QuestPlacePicW, QuestPlacePicH);
                LayQuestPlaceTile(h);
                h.Root.name = "Headset Tile";
                h.Name.text = "Headset";
                MenuIcons.Draw(h.Glyph, "headset", Text2);
                var outline = UiKit.Shapes(h.Root, "Outline", Vector2.zero, new Vector2(QuestPlaceTileW, PlaceSmallTileH));
                outline.raycastTarget = false;
                StrokeRound(outline, new Rect(1f, 1f, QuestPlaceTileW - 2f, PlaceSmallTileH - 2f), 12f, 2f, UiKit.Accent);
                outline.Commit();
                placeHeadsetFeed = h;
            }
            var f = placeHeadsetFeed;
            int item = Mathf.Max(0, placeHeadsetItem);
            var at = placeStrip.At(item);
            f.Root.anchoredPosition = new Vector2(at.x, -at.y);
            if (placeStrip.InView(1).Contains(item)) QuestSetup.WantCamera(CameraWantSeconds);
            var tex = HeadsetLinkStatus.CameraPicture;
            f.Picture.texture = tex;
            f.Picture.color = tex != null ? Color.white : Color.black;
            if (tex != null) FitIn(f.Picture.rectTransform, tex.width, tex.height, new Vector2(f.PicW, f.PicH));
            f.Note.text = tex == null ? "No picture" : "";
            var ids = tex != null ? HeadsetMarkersOf(PlaceSpec()) : new int[0];
            f.Chip.Set("", UiTone.Resting);
            NarrowDot(f, tex != null ? ids : null);
            f.Footer.text = tex != null ? NarrowFooter(ids, f.Footer) : "";
            if (ids.Length == 0 || placeLine == null) return;
            var m = ReadInAll.Match(placeLine.text);
            if (!m.Success) return;
            var room = new HashSet<int>();
            var state = tablet.Hub != null ? tablet.Hub.CameraState : null;
            int n = state != null && state.cams != null ? state.cams.Length : 0;
            var spec = PlaceSpec();
            for (int i = 1; i <= n; i++)
            {
                var t = PlaceGuide.Tile(boxPlaceView, i, spec);
                if (t.shown && t.codes != null) foreach (var c in t.codes) room.Add(c);
            }
            int extra = 0;
            foreach (var id in ids) if (!room.Contains(id)) extra++;
            int all = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) + extra;
            placeLine.text = (all == 1 ? "1 marker read in all" : all + " markers read in all") + HeadsetTooWords + placeLine.text.Substring(m.Length);
        }

        int[] questRoomPics = new int[0];

        bool QuestRoomCamsShowing(out int[] indices)
        {
            indices = null;
            if (!Quest || roomCamsCard == null || !roomCamsCard.gameObject.activeInHierarchy) return false;
            var want = new List<int>();
            foreach (int i in roomCamList.InView(1))
                if (i < roomCamEntries.Count && roomCamEntries[i].Index > 0 && roomCamEntries[i].Live) want.Add(roomCamEntries[i].Index);
            bool same = questRoomPics.Length == want.Count;
            for (int i = 0; same && i < want.Count; i++) same = questRoomPics[i] == want[i];
            if (!same) questRoomPics = want.ToArray();
            indices = questRoomPics;
            return true;
        }

        // The room cameras for the card
        void RoomCamEntries(CameraServiceState state)
        {
            roomCamEntries.Clear();
            var roster = CameraRoster.Now(state);
            foreach (var e in roster.Live) if (e.Cam != null) roomCamEntries.Add(e);
        }

        (RectTransform row, RawImage pic, TMP_Text name, MiniChip chip) RoomCamRowAt(int i)
        {
            float w = roomCamList.Shape.Tile.x;
            while (roomCamRows.Count <= i)
            {
                int k = roomCamRows.Count;
                var row = UiKit.Rect(roomCamList.Items, "Camera " + (k + 1), Vector2.zero, new Vector2(w, 48f));
                var frame = UiKit.Block(row, "Frame", Vector2.zero, new Vector2(RoomCamPicW, RoomCamPicH), UiKit.Inset, 6f).rectTransform;
                frame.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                var pic = UiKit.Rect(frame, "Picture", Vector2.zero, new Vector2(RoomCamPicW, RoomCamPicH)).gameObject.AddComponent<RawImage>();
                pic.raycastTarget = false;
                var name = UiKit.OneLine(row, "Name", "", new Vector2(RoomCamPicW + 12f, 0f), new Vector2(w - RoomCamPicW - 12f, 20f), 13f, UiKit.Text, true);
                var chip = new MiniChip(row, "Chip", RoomCamPicW + 12f, 22f, false, 12f);
                var hit = row.gameObject.AddComponent<Image>();
                hit.color = new Color(0f, 0f, 0f, 0f);
                NameTip.On(row, name, (RectTransform)roomCamsCard.parent);
                roomCamRows.Add((row, pic, name, chip));
            }
            return roomCamRows[i];
        }

        TMP_Text placeMapEmpty;

        void QuestPlaceMapEmpty()
        {
            if (placeMapCard == null) return;
            if (placeMapEmpty == null)
            {
                placeMapEmpty = UiKit.Paragraph(placeMapCard, "No Cameras", PlaceCalibrateWords, new Vector2(30f, 66f), new Vector2(PlaceSmallMapW - 32f, PlaceSmallMapH), 14f,
                    UiKit.Muted, TextAlignmentOptions.Center);
                placeMapEmpty.verticalAlignment = VerticalAlignmentOptions.Middle;
            }
            bool none = boxPlaceView == null || boxPlaceView.Cameras.Count == 0;
            if (placeMapEmpty.gameObject.activeSelf != none) placeMapEmpty.gameObject.SetActive(none);
            if (none)
            {
                var state = tablet.Hub != null ? tablet.Hub.CameraState : null;
                bool placed = TrainerTablet.LastCalibrated.HasValue && state != null && state.cams != null && state.cams.Length > 0;
                string words = PlaceList.MapEmptyWords(placed);
                if (placeMapEmpty.text != words) placeMapEmpty.text = words;
            }
        }

        bool questHeadLaid;

        void LayQuestResultHead()
        {
            if (questHeadLaid || resultHead == null) return;
            questHeadLaid = true;
            resultHead.textWrappingMode = TextWrappingModes.Normal;
            resultHead.overflowMode = TextOverflowModes.Overflow;
            resultHead.enableAutoSizing = true;
            resultHead.fontSizeMax = 30f;
            resultHead.fontSizeMin = 22f;
            UiKit.Place(resultHead.rectTransform, new Vector2(100f, 20f), new Vector2(resultHead.rectTransform.sizeDelta.x, 66f));
            resultSentence.fontSize = 13f;
            UiKit.Place(resultSentence.rectTransform, new Vector2(100f, 88f), new Vector2(resultSentence.rectTransform.sizeDelta.x, 40f));
        }

        // The codes the headset reads on the chosen object, else QuestSetup's
        static int[] HeadsetMarkersOf(ObjectSpec spec)
        {
            var latest = ObjectService.Latest;
            if (spec != null && latest != null && latest.objects != null)
                foreach (var o in latest.objects)
                    if (o != null && o.id == spec.id && o.quest_markers != null && o.quest_markers.Length > 0)
                    {
                        var c = (int[])o.quest_markers.Clone();
                        Array.Sort(c);
                        return c;
                    }
            return QuestSetup.HeadsetMarkers;
        }

        // A kept spot closer than 30 cm to the training area's line
        bool KeptNearLine(KeptPlace kept)
        {
            if (!Quest || kept == null) return false;
            var line = BoundaryOnMap();
            return line.Count >= 3 && PlaceList.InsideBy(line, kept.MapXY) < PlaceList.LineClearM;
        }

        static bool ObjectsSee(string id, out int roomCameras)
        {
            roomCameras = 0;
            var latest = ObjectService.Answering ? ObjectService.Latest : null;
            if (latest == null || latest.objects == null) return false;
            foreach (var o in latest.objects)
                if (o != null && o.id == id && o.state != "unseen")
                {
                    roomCameras = o.room_cameras;
                    return o.room_cameras > 0;
                }
            return false;
        }

        // A narrow tile's footer
        public static string NarrowFooter(int[] codes)
        {
            int n = codes != null ? codes.Length : 0;
            if (n == 0) return "Not in view";
            string count = n == 1 ? "1 marker" : n + " markers";
            if (n > 3) return count;
            var sorted = (int[])codes.Clone();
            Array.Sort(sorted);
            var words = new List<string>();
            for (int i = 0; i < n - 1; i++) words.Add(sorted[i].ToString(CultureInfo.InvariantCulture));
            string last = sorted[n - 1].ToString(CultureInfo.InvariantCulture);
            string list = n == 1 ? last : string.Join(", ", words) + " and " + last;
            return count + " · " + list;
        }

        // The same on one line of a footer
        public static string NarrowFooter(int[] codes, float width, Func<string, float> measure)
        {
            string full = NarrowFooter(codes);
            int n = codes != null ? codes.Length : 0;
            if (n <= 1 || measure == null || measure(full) <= width + 0.5f) return full;
            return n + " markers";
        }

        static string NarrowFooter(int[] codes, TMP_Text footer) =>
            NarrowFooter(codes, footer.rectTransform.rect.width, s => TextWidth(footer, s));

        // A narrow tile's state as its dot
        static void NarrowDot(PlaceFeed f, int[] codes)
        {
            if (f.Dot == null) return;
            int n = codes != null ? codes.Length : 0;
            var c = codes == null ? UiKit.Faint : n >= 2 ? UiKit.Safe : n == 1 ? UiKit.Caution : UiKit.Faint;
            f.Dot.Clear();
            f.Dot.Disc(new Vector2(4f, 4f), 4f, c);
            f.Dot.Commit();
        }

        // A room camera's tile, narrow
        void LayQuestPlaceTile(PlaceFeed f)
        {
            f.W = QuestPlaceTileW;
            f.PicW = QuestPlacePicW;
            f.PicH = QuestPlacePicH;
            UiKit.Place(f.Root, Vector2.zero, new Vector2(QuestPlaceTileW, f.H));
            UiKit.Place(f.Frame, new Vector2(10f, QuestPlaceTileTop), new Vector2(QuestPlacePicW, QuestPlacePicH));
            UiKit.Place(f.Picture.rectTransform, Vector2.zero, new Vector2(QuestPlacePicW, QuestPlacePicH));
            UiKit.Place(f.Overlay.rectTransform, Vector2.zero, new Vector2(QuestPlacePicW, QuestPlacePicH));
            UiKit.Place(f.Note.rectTransform, new Vector2(0f, (QuestPlacePicH - 20f) / 2f), new Vector2(QuestPlacePicW, 20f));
            UiKit.Place(f.Footer.rectTransform, new Vector2(12f, QuestPlaceTileTop + QuestPlacePicH + 8f), new Vector2(QuestPlaceTileW - 24f, 20f));
            f.Chip.MoveTo(QuestPlaceTileW - 10f);
            f.Name.textWrappingMode = TMPro.TextWrappingModes.Normal;
            f.Name.overflowMode = TMPro.TextOverflowModes.Ellipsis;
            f.Name.fontSize = 13f;
            f.Name.lineSpacing = -10f;
            f.Name.verticalAlignment = TMPro.VerticalAlignmentOptions.Top;
            f.Name.margin = Vector4.zero;
            UiKit.Place(f.Name.rectTransform, new Vector2(32f, 7f), new Vector2(QuestPlaceTileW - 32f - 22f, 34f));
            f.Dot = UiKit.Shapes(f.Root, "Dot", new Vector2(QuestPlaceTileW - 10f - 8f, 12f), new Vector2(8f, 8f));
            f.Dot.Feather = 0.5f;
            NameTip.On(f.Root, f.Name, placePanel);
        }

        // Start VR

        public const string StartArWords = "Start in the real room (AR)", StartVrWords = "Start in the virtual hall (VR)";
        public const string StartArLine = "The room through the headset, with the training on it.", StartVrLine = "The training hall all round you.";
        public const float StartModeW = 300f, StartModeH = 60f, StartModeGap = 32f, StartModeExtraH = 48f, StartModeLineH = 36f, StartIcon = 22f;
        Button startGoVr;
        TMP_Text startArLine, startVrLine;
        UiShapes startArIcon, startVrIcon;
        bool? startQuestShown;

        public Button StartArButton => startGo;
        public Button StartVrButton => startGoVr;

        void BuildQuestStart(RectTransform hero)
        {
            startGoVr = UiKit.Button(hero, "Start Virtual Hall", StartVrWords, Vector2.zero, new Vector2(StartModeW, StartModeH), UiVariant.MenuSecondary, () => StartInMode(false), 16f, 14f);
            startGoVr.gameObject.SetActive(false);
            startArLine = UiKit.Paragraph(hero, "Real Room Line", StartArLine, Vector2.zero, new Vector2(StartModeW, StartModeLineH), 13f, Text2, TextAlignmentOptions.Top);
            startVrLine = UiKit.Paragraph(hero, "Virtual Hall Line", StartVrLine, Vector2.zero, new Vector2(StartModeW, StartModeLineH), 13f, Text2, TextAlignmentOptions.Top);
            startArLine.lineSpacing = 0f;
            startVrLine.lineSpacing = 0f;
            startArLine.gameObject.SetActive(false);
            startVrLine.gameObject.SetActive(false);
        }

        // The hero's first button
        void StartGoPressed()
        {
            if (Quest) StartInMode(true);
            else StartVr();
        }

        // Start VR in the chosen mode
        public void StartInMode(bool realRoom)
        {
            QuestSetup.ChooseRealRoom(realRoom);
            Debug.Log($"[XRE] Start VR in the {(realRoom ? "real room (AR)" : "virtual hall (VR)")}.");
            StartVr();
        }

        // The two buttons' words and looks
        void FillQuestStart()
        {
            if (startGoVr == null) return;
            bool quest = Quest;
            if (startQuestShown != quest)
            {
                startQuestShown = quest;
                startGoVr.gameObject.SetActive(quest);
                startArLine.gameObject.SetActive(quest);
                startVrLine.gameObject.SetActive(quest);
                ((RectTransform)startGo.transform).sizeDelta = new Vector2(quest ? StartModeW : 300f, quest ? StartModeH : 58f);
                if (quest && startArIcon == null)
                {
                    startArIcon = StartIconOn(startGo, "Real Room Icon");
                    startVrIcon = StartIconOn(startGoVr, "Virtual Hall Icon");
                }
                if (startArIcon != null) startArIcon.gameObject.SetActive(quest);
                var arText = startGo.GetComponent<UiSkin>().Text;
                arText.fontSize = quest ? 16f : 17f;
                arText.margin = quest ? new Vector4(StartIcon + 12f, 0f, 0f, 0f) : Vector4.zero;
            }
            if (!quest) return;
            bool ready = readiness.Ready, real = QuestSetup.RealRoom;
            UiKit.SetLabel(startGo, StartArWords);
            UiKit.SetLabel(startGoVr, StartVrWords);
            var ar = ready && real ? UiVariant.Primary : UiVariant.MenuSecondary;
            var vr = ready && !real ? UiVariant.Primary : UiVariant.MenuSecondary;
            if (UiKit.VariantOf(startGo) != ar) UiKit.SetVariant(startGo, ar);
            if (UiKit.VariantOf(startGoVr) != vr) UiKit.SetVariant(startGoVr, vr);
            MenuIcons.Draw(startArIcon, "eye", ar == UiVariant.Primary ? UiKit.AccentInk : UiKit.Text);
            MenuIcons.Draw(startVrIcon, "room", vr == UiVariant.Primary ? UiKit.AccentInk : UiKit.Text);
        }

        UiShapes StartIconOn(Button b, string name)
        {
            var g = UiKit.Shapes(b.transform, name, new Vector2(20f, (StartModeH - StartIcon) / 2f), new Vector2(StartIcon, StartIcon));
            g.raycastTarget = false;
            var t = b.GetComponent<UiSkin>().Text;
            t.margin = new Vector4(StartIcon + 12f, 0f, 0f, 0f);
            return g;
        }

        float LayQuestStart(float heroW, float y)
        {
            if (startGoVr == null || !Quest) return 0f;
            float left = (heroW - 2f * StartModeW - StartModeGap) / 2f, right = left + StartModeW + StartModeGap;
            ((RectTransform)startGo.transform).anchoredPosition = new Vector2(left, -y);
            ((RectTransform)startGoVr.transform).anchoredPosition = new Vector2(right, -y);
            UiKit.Place(startArLine.rectTransform, new Vector2(left, y + StartModeH + 6f), new Vector2(StartModeW, StartModeLineH));
            UiKit.Place(startVrLine.rectTransform, new Vector2(right, y + StartModeH + 6f), new Vector2(StartModeW, StartModeLineH));
            return StartModeExtraH;
        }

        // the view picker

        public static readonly string[] QuestViewWords = { "Headset", "Room camera", "Virtual hall", "Off" };
        public enum QuestView { Headset, RoomCamera, VirtualRoom, Off }
        const string QuestViewKey = "xre_quest_laptop_view";

        RectTransform questViewBar, questViewFrame;
        RawImage questPicture;
        AspectRatioFitter questPicAspect;
        readonly List<Button> questViewSwitch = new List<Button>();
        Button soundHere;
        UiShapes soundTrack;

        // A view shown for the tests without keeping it
        static QuestView? questViewPreview;

        public void PreviewQuestView(QuestView? v)
        {
            questViewPreview = v;
            ApplyLaptopView();
        }

        public string QuestViewNote => questViewNote;

        public static QuestView LaptopQuestView
        {
            get
            {
                if (questViewPreview.HasValue) return questViewPreview.Value;
                try { return (QuestView)Mathf.Clamp(PlayerPrefs.GetInt(QuestViewKey, (int)QuestView.Headset), 0, 3); }
                catch (Exception) { return QuestView.Headset; }
            }
            set
            {
                try { PlayerPrefs.SetInt(QuestViewKey, (int)value); PlayerPrefs.Save(); }
                catch (Exception) { }
            }
        }

        void BuildQuestViews()
        {
            questViewBar = Pin(topBar, "Quest Views", 0.5f, new Vector2(400f, 40f), 0f);
            questViewTrack = UiKit.Card(questViewBar, "Track", Vector2.zero, new Vector2(400f, 40f), UiKit.Surface2, 11f, UiKit.Line, 1f).rectTransform;
            for (int i = 0; i < QuestViewWords.Length; i++)
            {
                int index = i;
                UnityEngine.Events.UnityAction press = index == (int)QuestView.RoomCamera ? (UnityEngine.Events.UnityAction)ToggleRoomPick : () => ChooseQuestView((QuestView)index);
                questViewSwitch.Add(UiKit.Button(questViewBar, QuestViewWords[i], QuestViewWords[i], new Vector2(0f, 3f), new Vector2(80f, 34f), UiVariant.Switch, press, 13f, 8f));
            }
            roomViewChevron = UiKit.Shapes(questViewSwitch[(int)QuestView.RoomCamera].transform, "Chevron", Vector2.zero, new Vector2(10f, 6f));
            LayQuestViews(RoomViewWords("Kinect"));
            var sound = Pin(topBar, "Sound Here", 1f, new Vector2(170f, 38f), 24f + 160f + 14f);
            soundHere = UiKit.Button(sound, "Sound Here Too", "", Vector2.zero, new Vector2(170f, 38f), UiVariant.Link, () => QuestSetup.SetSoundHereToo(!QuestSetup.SoundHereToo), 13f, 0f);
            soundTrack = UiKit.Shapes(soundHere.transform, "Switch", new Vector2(0f, 9f), new Vector2(36f, 20f));
            UiKit.OneLine(soundHere.transform, "Words", "Sound here too", new Vector2(44f, 0f), new Vector2(126f, 38f), 13f, UiKit.Text);
            questViewFrame = new GameObject("Quest Picture", typeof(RectTransform)).GetComponent<RectTransform>();
            questViewFrame.SetParent(inVr, false);
            questViewFrame.anchorMin = Vector2.zero;
            questViewFrame.anchorMax = Vector2.one;
            questViewFrame.offsetMin = new Vector2(NormalMargin, BottomBarH + NormalMargin);
            questViewFrame.offsetMax = new Vector2(-NormalMargin, -(TopBarH + NormalMargin));
            var fit = UiKit.Block(questViewFrame, "Fit", Vector2.zero, new Vector2(1000f, 750f), Color.black, 12f).rectTransform;
            fit.anchorMin = fit.anchorMax = fit.pivot = new Vector2(0.5f, 0.5f);
            fit.anchoredPosition = Vector2.zero;
            questPicAspect = fit.gameObject.AddComponent<AspectRatioFitter>();
            questPicAspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            questPicAspect.aspectRatio = 4f / 3f;
            fit.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            questPicture = UiKit.Rect(fit, "Picture", Vector2.zero, new Vector2(1000f, 750f)).gameObject.AddComponent<RawImage>();
            questPicture.raycastTarget = false;
            UiKit.Fill(questPicture.rectTransform);
            questViewFrame.gameObject.SetActive(false);
            questViewBar.gameObject.SetActive(false);
            sound.gameObject.SetActive(false);
        }

        // The virtual room is the onlookers' picture
        static LaptopView.Mode QuestLaptopMode() => LaptopQuestView == QuestView.VirtualRoom ? LaptopView.Mode.Normal : LaptopView.Mode.None;

        void ChooseQuestView(QuestView v)
        {
            questViewPreview = null;
            LaptopQuestView = v;
            CloseRoomPick();
            ApplyLaptopView();
            Debug.Log($"[XRE] Laptop view: {QuestViewWords[(int)v]}.");
        }

        // the view picker's room cameras

        const string QuestRoomCameraKey = "xre_quest_room_camera";
        public const float RoomPickW = 360f, RoomPickRowH = 54f, RoomPickPicW = 72f, RoomPickPicH = 40f;
        RectTransform questViewTrack, roomPick;
        UiShapes roomViewChevron;
        TileList roomPickList;
        string roomViewLabel = "";
        static string roomCameraPreview;

        sealed class RoomPickRow
        {
            public RectTransform Root;
            public RawImage Picture;
            public TMP_Text Name, State;
            public UiShapes Tick;
            public Button Button;
        }

        readonly List<RoomPickRow> roomPickRows = new List<RoomPickRow>();
        readonly List<CameraRoster.Entry> roomPickEntries = new List<CameraRoster.Entry>();

        public bool RoomPickOpen => roomPick != null && roomPick.gameObject.activeSelf;
        public TileList RoomPickList => roomPickList;
        public string RoomViewLabel => roomViewLabel;

        public static string ChosenRoomCamera
        {
            get
            {
                if (roomCameraPreview != null) return roomCameraPreview;
                try { return PlayerPrefs.GetString(QuestRoomCameraKey, ""); }
                catch (Exception) { return ""; }
            }
            set
            {
                try { PlayerPrefs.SetString(QuestRoomCameraKey, value ?? ""); PlayerPrefs.Save(); }
                catch (Exception) { }
            }
        }

        // A choice for the tests, not kept
        public void PreviewRoomCamera(string name)
        {
            roomCameraPreview = name;
            ApplyLaptopView();
        }

        public static string RoomViewWords(string name) => "Room camera: " + name;

        // The room camera the laptop shows
        CameraRoster.Entry RoomCameraShown(out string stopped)
        {
            stopped = "";
            var roster = CameraRoster.Now(tablet.Hub != null ? tablet.Hub.CameraState : null);
            string chosen = Plain(ChosenRoomCamera);
            CameraRoster.Entry kinect = null, first = null, pick = null;
            foreach (var e in roster.Live)
            {
                if (e.Cam == null) continue;
                if (first == null) first = e;
                if (e.Kinect && kinect == null) kinect = e;
                if (chosen.Length > 0 && e.Live && !e.Reconnecting && Plain(e.Name) == chosen) pick = e;
            }
            if (pick != null) return pick;
            if (chosen.Length > 0 && chosen != "kinect") stopped = ChosenRoomCamera + " stopped: showing the Kinect.";
            return kinect ?? first ?? roster.Live[0];
        }

        public bool LaptopPictures(out int[] pictures)
        {
            pictures = null;
            if (!InHeadset || !Quest || questViewBar == null) return false;
            var v = LaptopQuestView;
            var want = new List<int>();
            if (v == QuestView.RoomCamera || v == QuestView.Headset)
            {
                var room = RoomCameraShown(out _);
                if (room.Index > 0) want.Add(room.Index);
            }
            if (RoomPickOpen)
                foreach (int i in roomPickList.InView(1))
                    if (i < roomPickEntries.Count && roomPickEntries[i].Index > 0 && roomPickEntries[i].Live && !want.Contains(roomPickEntries[i].Index)) want.Add(roomPickEntries[i].Index);
            want.Sort();
            pictures = want.ToArray();
            return true;
        }

        void LayQuestViews(string roomWords)
        {
            if (roomWords == roomViewLabel) return;
            roomViewLabel = roomWords;
            float total = 6f, x = 3f;
            var widths = new float[questViewSwitch.Count];
            for (int i = 0; i < questViewSwitch.Count; i++)
            {
                string words = i == (int)QuestView.RoomCamera ? roomWords : QuestViewWords[i];
                widths[i] = Mathf.Ceil(UiKit.TextWidth(words, 14f, true)) + 36f + (i == (int)QuestView.RoomCamera ? 16f : 0f);
                total += widths[i];
            }
            questViewBar.sizeDelta = new Vector2(total, 40f);
            questViewTrack.sizeDelta = new Vector2(total, 40f);
            for (int i = 0; i < questViewSwitch.Count; i++)
            {
                var rt = (RectTransform)questViewSwitch[i].transform;
                UiKit.Place(rt, new Vector2(x, 3f), new Vector2(widths[i], 34f));
                if (i == (int)QuestView.RoomCamera)
                {
                    UiKit.SetLabel(questViewSwitch[i], roomWords);
                    var label = questViewSwitch[i].GetComponent<UiSkin>().Text;
                    label.margin = new Vector4(16f, 0f, 30f, 0f);
                    UiKit.Place(roomViewChevron.rectTransform, new Vector2(widths[i] - 24f, 14f), new Vector2(10f, 6f));
                }
                x += widths[i];
            }
        }

        void DrawRoomChevron(Color c)
        {
            roomViewChevron.Clear();
            roomViewChevron.Line(new Vector2(1f, 1f), new Vector2(5f, 5f), 1.6f, c);
            roomViewChevron.Line(new Vector2(5f, 5f), new Vector2(9f, 1f), 1.6f, c);
            roomViewChevron.Commit();
        }

        // The list of room cameras under Room camera, opened or closed
        public void ShowRoomCameraList(bool open)
        {
            if (open == RoomPickOpen) return;
            ToggleRoomPick();
        }

        void ToggleRoomPick()
        {
            if (RoomPickOpen) CloseRoomPick();
            else OpenRoomPick();
            ApplyLaptopView();
        }

        void CloseRoomPick()
        {
            if (roomPick != null && roomPick.gameObject.activeSelf) roomPick.gameObject.SetActive(false);
        }

        void OpenRoomPick()
        {
            if (roomPick == null)
            {
                roomPick = UiKit.Card(inVr, "Room Cameras List", Vector2.zero, new Vector2(RoomPickW, 100f), UiKit.Surface2, 12f, UiKit.LineStrong).rectTransform;
                roomPick.anchorMin = roomPick.anchorMax = new Vector2(0.5f, 0.5f);
                roomPick.pivot = new Vector2(0f, 1f);
                float rowW = RoomPickW - 16f - TileList.Gutter;
                roomPickList = TileList.Build(roomPick, "Rows", new Vector2(8f, 8f), new Vector2(rowW, 6f * RoomPickRowH),
                    TileList.Geometry.Grid(1, new Vector2(rowW, RoomPickRowH), 0f, 6f * RoomPickRowH));
            }
            roomPick.gameObject.SetActive(true);
            roomPick.SetAsLastSibling();
        }

        RoomPickRow RoomPickRowAt(int k)
        {
            float w = roomPickList.Shape.Tile.x;
            while (roomPickRows.Count <= k)
            {
                int j = roomPickRows.Count;
                var r = new RoomPickRow();
                r.Root = UiKit.Rect(roomPickList.Items, "Camera " + (j + 1), Vector2.zero, new Vector2(w, RoomPickRowH));
                var hit = r.Root.gameObject.AddComponent<Image>();
                hit.color = new Color(0f, 0f, 0f, 0f);
                hit.raycastTarget = true;
                UiSprites.Round(hit, 8f);
                r.Button = r.Root.gameObject.AddComponent<Button>();
                r.Button.targetGraphic = hit;
                r.Button.transition = Selectable.Transition.None;
                r.Button.navigation = new Navigation { mode = Navigation.Mode.None };
                int at = j;
                r.Button.onClick.AddListener(() => PickRoomCamera(at));
                var frame = UiKit.Block(r.Root, "Frame", new Vector2(8f, (RoomPickRowH - RoomPickPicH) / 2f), new Vector2(RoomPickPicW, RoomPickPicH), UiKit.Inset, 6f).rectTransform;
                frame.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                r.Picture = UiKit.Rect(frame, "Picture", Vector2.zero, new Vector2(RoomPickPicW, RoomPickPicH)).gameObject.AddComponent<RawImage>();
                r.Picture.raycastTarget = false;
                float tx = 8f + RoomPickPicW + 12f;
                r.Name = UiKit.OneLine(r.Root, "Name", "", new Vector2(tx, 8f), new Vector2(w - tx - 30f, 20f), 13f, UiKit.Text, true);
                r.State = UiKit.OneLine(r.Root, "State", "", new Vector2(tx, 28f), new Vector2(w - tx - 30f, 18f), 12f, UiKit.Muted);
                r.Tick = UiKit.Shapes(r.Root, "Tick", new Vector2(w - 26f, (RoomPickRowH - 12f) / 2f), new Vector2(14f, 12f));
                r.Tick.Line(new Vector2(1f, 6f), new Vector2(5f, 10f), 1.8f, UiKit.Accent);
                r.Tick.Line(new Vector2(5f, 10f), new Vector2(13f, 1f), 1.8f, UiKit.Accent);
                r.Tick.Commit();
                roomPickRows.Add(r);
            }
            return roomPickRows[k];
        }

        // A row pressed
        void PickRoomCamera(int k)
        {
            if (k < 0 || k >= roomPickEntries.Count) return;
            var e = roomPickEntries[k];
            if (!e.Live || e.Cam == null) return;
            roomCameraPreview = null;
            ChosenRoomCamera = e.Kinect ? "" : e.Name;
            ChooseQuestView(QuestView.RoomCamera);
        }

        // The list's rows
        void FillRoomPick(CameraRoster.Entry shown)
        {
            if (!RoomPickOpen) return;
            roomPickEntries.Clear();
            var roster = CameraRoster.Now(tablet.Hub != null ? tablet.Hub.CameraState : null);
            foreach (var e in roster.Live) if (e.Cam != null) roomPickEntries.Add(e);
            roomPickEntries.AddRange(roster.NotConnected);
            int n = roomPickEntries.Count, visible = Mathf.Clamp(n, 1, 6);
            float viewH = visible * RoomPickRowH;
            roomPick.sizeDelta = new Vector2(RoomPickW, viewH + 16f);
            roomPickList.Viewport.sizeDelta = new Vector2(roomPickList.Viewport.sizeDelta.x, viewH);
            roomPickList.SetCount(n);
            var sw = (RectTransform)questViewSwitch[(int)QuestView.RoomCamera].transform;
            Vector3 corner = inVr.InverseTransformPoint(sw.TransformPoint(new Vector3(0f, -sw.sizeDelta.y - 8f, 0f)));
            roomPick.anchoredPosition = (Vector2)corner - inVr.rect.center;
            var near = new HashSet<int>(roomPickList.InView(1));
            for (int k = 0; k < n; k++)
            {
                var r = RoomPickRowAt(k);
                if (!r.Root.gameObject.activeSelf) r.Root.gameObject.SetActive(true);
                var at = roomPickList.At(k);
                r.Root.anchoredPosition = new Vector2(at.x, -at.y);
                var e = roomPickEntries[k];
                bool live = e.Live && e.Cam != null, chosen = live && e.Key == shown.Key;
                if (r.Name.text != e.Name) r.Name.text = e.Name;
                r.Name.color = live ? UiKit.Text : UiKit.Muted;
                bool? placed = live ? PlacedNow(e.Cam, e.Kinect) : null;
                string state = !live ? "Not connected" : (placed == false ? "Not placed" : "Placed") + (chosen ? " · showing now" : "");
                if (r.State.text != state) r.State.text = state;
                r.State.color = !live ? UiKit.Faint : placed == false ? UiKit.Caution : UiKit.Muted;
                if (r.Tick.gameObject.activeSelf != chosen) r.Tick.gameObject.SetActive(chosen);
                r.Button.interactable = live;
                var hit = r.Root.GetComponent<Image>();
                var fill = chosen ? UiKit.Surface3 : new Color(0f, 0f, 0f, 0f);
                if (hit.color != fill) hit.color = fill;
                if (near.Contains(k) && live && tablet.Hub != null)
                {
                    var tex = tablet.Hub.PictureOf(e.Index, out _);
                    if (tex != null)
                    {
                        r.Picture.texture = tex;
                        float s = Mathf.Max(RoomPickPicW / tex.width, RoomPickPicH / tex.height);
                        UiKit.Place(r.Picture.rectTransform, new Vector2((RoomPickPicW - tex.width * s) / 2f, (RoomPickPicH - tex.height * s) / 2f), new Vector2(tex.width * s, tex.height * s));
                    }
                }
                r.Picture.enabled = r.Picture.texture != null;
            }
            for (int k = n; k < roomPickRows.Count; k++) if (roomPickRows[k].Root.gameObject.activeSelf) roomPickRows[k].Root.gameObject.SetActive(false);
        }

        string questViewNote = "";
        TMP_Text questViewEmpty;
        public const string NoKinectPictureWords = "No picture from the Kinect yet.";

        // The Quest's top bar and picture, while the laptop shows In the headset
        void ApplyQuestView()
        {
            if (questViewBar == null) return;
            bool on = Quest;
            if (questViewBar.gameObject.activeSelf != on) questViewBar.gameObject.SetActive(on);
            if (viewBar.gameObject.activeSelf == on) viewBar.gameObject.SetActive(!on);
            var sound = soundHere.transform.parent.gameObject;
            if (sound.activeSelf != on) sound.SetActive(on);
            if (!on)
            {
                if (questViewFrame.gameObject.activeSelf) questViewFrame.gameObject.SetActive(false);
                return;
            }
            var v = LaptopQuestView;
            for (int i = 0; i < questViewSwitch.Count; i++)
            {
                var variant = i == (int)v ? UiVariant.Picked : UiVariant.Switch;
                if (UiKit.VariantOf(questViewSwitch[i]) != variant) UiKit.SetVariant(questViewSwitch[i], variant);
            }
            Texture tex = null;
            questViewNote = "";
            var room = RoomCameraShown(out string stopped);
            LayQuestViews(RoomViewWords(room.Kinect ? "Kinect" : room.Name));
            DrawRoomChevron(v == QuestView.RoomCamera ? UiKit.AccentInk : UiKit.Muted);
            FillRoomPick(room);
            Texture roomTex = room.Index > 0 && tablet.Hub != null ? tablet.Hub.PictureOf(room.Index, out _) : null;
            if (v == QuestView.Headset)
            {
                QuestSetup.WantCamera(CameraWantSeconds);
                tex = HeadsetLinkStatus.CameraPicture;
                if (tex == null)
                {
                    questViewNote = "No headset picture: showing Room camera.";
                    tex = roomTex;
                }
            }
            else if (v == QuestView.RoomCamera)
            {
                tex = roomTex;
                if (stopped.Length > 0) questViewNote = stopped;
            }
            bool picture = v == QuestView.Headset || v == QuestView.RoomCamera;
            if (questViewFrame.gameObject.activeSelf != picture) questViewFrame.gameObject.SetActive(picture);
            if (picture)
            {
                questPicture.texture = tex;
                questPicture.enabled = tex != null;
                if (questViewEmpty == null)
                {
                    questViewEmpty = UiKit.OneLine(questViewFrame, "No Picture", NoKinectPictureWords, Vector2.zero, new Vector2(600f, 24f), 16f, UiKit.Muted, false,
                        TextAlignmentOptions.Center);
                    var er = questViewEmpty.rectTransform;
                    er.anchorMin = er.anchorMax = er.pivot = new Vector2(0.5f, 0.5f);
                    er.anchoredPosition = Vector2.zero;
                }
                if (questViewEmpty.gameObject.activeSelf != (tex == null)) questViewEmpty.gameObject.SetActive(tex == null);
                if (tex != null && tex.height > 0) questPicAspect.aspectRatio = (float)tex.width / tex.height;
                if (inVrCard.gameObject.activeSelf) inVrCard.gameObject.SetActive(false);
            }
            if (questViewNote.Length > 0)
            {
                fixLine.text = questViewNote;
                fixLine.color = UiKit.Caution;
            }
            soundTrack.Clear();
            soundTrack.Feather = 0.5f;
            bool here = QuestSetup.SoundHereToo;
            FillRound(soundTrack, new Rect(0f, 0f, 36f, 20f), 10f, here ? UiKit.Accent : UiKit.Surface3);
            soundTrack.Disc(new Vector2(here ? 26f : 10f, 10f), 7f, here ? UiKit.AccentInk : UiKit.Muted);
            soundTrack.Commit();
        }

        CamTile headsetTile;
        UiShapes headsetTileBorder;

        // The headset camera's tile, second in the list after the Kinect
        void QuestCameraTile(bool on, Vector2 at, bool near)
        {
            on &= Quest;
            if (headsetTile == null)
            {
                if (!on) return;
                headsetTile = BuildCamTile(camList.Items, 98);
                headsetTile.Root.name = "Headset Camera Tile";
                SetCamText(headsetTile.Name, "Headset");
                var size = headsetTile.Root.sizeDelta;
                headsetTileBorder = UiKit.Shapes(headsetTile.Root, "Outline", Vector2.zero, size);
                headsetTileBorder.raycastTarget = false;
                StrokeRound(headsetTileBorder, new Rect(1f, 1f, size.x - 2f, size.y - 2f), 16f, 2f, UiKit.Accent);
                headsetTileBorder.Commit();
                MenuIcons.Draw(headsetTile.Root.Find("Icon").GetComponent<UiShapes>(), "headset", UiKit.Muted);
            }
            if (headsetTile.Root.gameObject.activeSelf != on) headsetTile.Root.gameObject.SetActive(on);
            if (!on) return;
            if (near) QuestSetup.WantCamera(CameraWantSeconds);
            var p = new Vector2(at.x, -at.y);
            if (headsetTile.Root.anchoredPosition != p) headsetTile.Root.anchoredPosition = p;
            var tex = HeadsetLinkStatus.CameraPicture;
            var pic = headsetTile.Picture;
            pic.texture = tex;
            pic.enabled = tex != null;
            if (tex != null)
            {
                float k = Mathf.Max(CamPicW / tex.width, CamPicH / tex.height);
                UiKit.Place(pic.rectTransform, new Vector2((CamPicW - tex.width * k) / 2f, (CamPicH - tex.height * k) / 2f), new Vector2(tex.width * k, tex.height * k));
            }
            SetCamText(headsetTile.Note, tex == null ? (QuestSetup.CameraMessage.Length > 0 ? UiCopy.MenuText(UiCopy.Clean(QuestSetup.CameraMessage)) : WakeHeadset) : "");
            bool linked = HeadsetLinkStatus.HasLink && !LinkNeedsCheck;
            headsetTile.Chip.Set(linked ? "Linked" : LinkNeedsCheck ? "Check link" : "Look at board", linked ? UiTone.Safe : LinkNeedsCheck ? UiTone.Caution : UiTone.Accent);
            string when = linked ? "Linked to the board, " + HeadsetLinkStatus.RenewedAt.ToString("HH:mm", CultureInfo.InvariantCulture) : "Not linked yet";
            string fps = QuestSetup.CameraFps > 0f ? Mathf.RoundToInt(QuestSetup.CameraFps).ToString(CultureInfo.InvariantCulture) + " frames a second" : "";
            SetCamText(headsetTile.Rate, when + " · live while worn" + (fps.Length > 0 ? ", " + fps : ""));
            headsetTile.Rate.rectTransform.sizeDelta = new Vector2(CamPicW, CamFootH);
            SetCamText(headsetTile.Detail, "");
        }

        // Room

        static readonly string[] QuestFactTitles = { "Training area", "Headset's boundary", "Headset link", "Floor" };
        static readonly string[] ViveFactTitles = { "Boundary", "Base stations", "Tracking space", "Floor" };

        bool QuestRoomHasContent => QuestSetup.TrainingArea.Length >= 3 || QuestSetup.Boundary != null || QuestSetup.AnchorsLearnedCount > 0 || HeadsetLinkStatus.HasLink;

        // The training area's size
        public static Vector2 AreaSize(Vector2[] outline)
        {
            if (outline == null || outline.Length < 3) return Vector2.zero;
            Vector2 min = outline[0], max = outline[0];
            foreach (var p in outline) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            return max - min;
        }

        // The four facts, under their own names
        void QuestRoomFacts()
        {
            for (int i = 0; i < facts.Count && i < 4; i++)
            {
                var title = facts[i].Card.Find("Title").GetComponent<TMP_Text>();
                if (title.text != QuestFactTitles[i]) title.text = QuestFactTitles[i];
                if (!facts[i].Card.gameObject.activeSelf) facts[i].Card.gameObject.SetActive(true);
            }
            var size = AreaSize(QuestSetup.TrainingArea);
            bool area = size.x > 0f;
            boundaryLine.text = area
                ? TrainingAreaLine(size, QuestSetup.Boundary != null)
                : QuestSetup.TrainingAreaWhy.Length > 0 ? UiCopy.MenuText(UiCopy.Clean(QuestSetup.TrainingAreaWhy))
                : "Worked out once the cameras are placed and the headset gives its boundary.";
            facts[0].Chip.Set(area ? "Ready" : "Not checked", area ? UiTone.Safe : UiTone.Resting);
            var (bChip, bTone, bLine) = BoundaryCard(QuestSetup.Boundary != null, QuestSetup.HeadsetHasBoundary);
            if (basesLine.text != bLine) basesLine.text = bLine;
            basesLine.color = bTone == UiTone.Caution ? UiKit.Caution : UiKit.Muted;
            facts[1].Chip.Set(bChip, bTone);
            if (basesFix.gameObject.activeSelf) basesFix.gameObject.SetActive(false);
            bool linked = HeadsetLinkStatus.HasLink && !LinkNeedsCheck;
            var check = TrackingSpaceCheck.Active;
            bool? same = check != null && check.Done && !float.IsNaN(check.Metres) ? check.Matches : (bool?)null;
            var (linkLine, linkChip, linkTone) = HeadsetLinkCard(linked, LinkNeedsCheck, HeadsetLinkStatus.BoardDifferenceM, DateTime.Now - HeadsetLinkStatus.RenewedAt, same,
                check != null ? check.Metres : float.NaN);
            if (spaceLine.text != linkLine) spaceLine.text = linkLine;
            facts[2].Chip.Set(linkChip, linkTone);
            bool floor = TrainerTablet.LastCalibrated.HasValue || HeadsetLinkStatus.HasLink;
            floorLine.text = floor ? "The board's plane: the floor where it lies." : "Set by the next calibration, from the board.";
            facts[3].Chip.Set(floor ? "Ready" : "Not checked", floor ? UiTone.Safe : UiTone.Resting);
            if (!roomAdvice.gameObject.activeSelf) roomAdvice.gameObject.SetActive(true);
            var adviceTitle = roomAdvice.Find("Title").GetComponent<TMP_Text>();
            if (adviceTitle.text != "Moved a camera or the board?") adviceTitle.text = "Moved a camera or the board?";
            if (adviceLine.text != "Calibrate again: the board places everything.") adviceLine.text = "Calibrate again: the board places everything.";
        }

        // Room's Headset link card
        public const string LinkWaitingLine = "Checked once the headset is linked: look at the board.";
        public const string LinkCheckingLine = "Checking that the posture service sees the same head.";

        // The Training area card's line
        public static string TrainingAreaLine(Vector2 size, bool boundary)
        {
            string m = $"{size.x.ToString("0.0", CultureInfo.InvariantCulture)} by {size.y.ToString("0.0", CultureInfo.InvariantCulture)} m.";
            return boundary ? "Where two or more cameras see you, inside the headset's boundary: " + m : "Where two or more cameras see you: " + m;
        }

        // The sidebar's Room chip from Room's four cards
        public static (string word, UiTone tone) QuestRoomWord(bool hasLink, bool linkOff, bool boundary, bool area, bool floor)
        {
            if (!hasLink) return ("No link", UiTone.Accent);
            int fix = (boundary ? 0 : 1) + (linkOff ? 1 : 0);
            if (fix > 0) return (fix.ToString(CultureInfo.InvariantCulture) + " to fix", UiTone.Caution);
            if (!area || !floor) return ("Not checked", UiTone.Resting);
            return ("Ready", UiTone.Safe);
        }

        // A phone on the maps where its stand draws it
        public static Vector3 StandOnMap(Transform room, CameraStands.Stand st) => RoomPoint(room, st.Root, st.Pose.position);

        public static (string line, string chip, UiTone tone) HeadsetLinkCard(bool linked, bool needsCheck, float boardM, TimeSpan since, bool? same, float postureM)
        {
            if (needsCheck) return ("The headset's view of the board disagreed with its link: calibrate again.", "Check link", UiTone.Caution);
            if (!linked) return (LinkWaitingLine, "Look at board", UiTone.Accent);
            string cm = boardM >= 0f ? (boardM * 100f).ToString("0.0", CultureInfo.InvariantCulture) + " cm, " : "";
            string first = $"To the board, {cm}{Ago(since)}.";
            string posture = float.IsNaN(postureM) ? "" : (postureM * 100f).ToString("0.0", CultureInfo.InvariantCulture);
            if (same == true) return (first + $" The posture service sees the same head ({posture} cm).", "Linked", UiTone.Safe);
            if (same == false) return ($"The headset and the posture service disagree by {posture} cm: look at the board, or calibrate again.", "Check link", UiTone.Caution);
            return (first + " " + LinkCheckingLine, "Linked", UiTone.Safe);
        }

        static string Ago(TimeSpan span)
        {
            double s = Math.Max(0.0, span.TotalSeconds);
            if (s < 60) return $"{(int)s} s ago";
            if (s < 3600) return $"{(int)(s / 60)} min ago";
            return $"{(int)(s / 3600)} h ago";
        }

        // The map's extent takes in the headset's boundary, the anchor boards and the board itself
        void AddQuestRoomPoints(List<Vector2> pts)
        {
            if (QuestSetup.Boundary != null) pts.AddRange(QuestSetup.Boundary);
            pts.AddRange(QuestSetup.TrainingArea);
            for (int i = 0; i < QuestSetup.AnchorsAll; i++)
                if (QuestSetup.AnchorsLearned[i] && !float.IsNaN(QuestSetup.AnchorPlaces[i].x)) pts.Add(QuestSetup.AnchorPlaces[i]);
            pts.Add(Vector2.zero);
            pts.Add(new Vector2(WandBoardFit.Width, WandBoardFit.Length));
            var room = BoardRoomSpace();
            foreach (var s in RealSurfaces.All)
                if (s != null && s.Outline != null)
                    foreach (var p in s.Outline) pts.Add(OnRoomMap(room, p));
            foreach (var (p, _, _) in PlacedOffTheFloor(room)) pts.Add(p);
        }

        // A point of the scene on the room map
        static Vector2 OnRoomMap(Transform room, Vector3 world)
        {
            var p = room != null ? room.InverseTransformPoint(world) : world;
            return new Vector2(p.x, p.z);
        }

        // The figures standing on a surface
        static List<(Vector2 at, float radius, string label)> PlacedOffTheFloor(Transform room)
        {
            var list = new List<(Vector2, float, string)>();
            var platforms = FigurePlatforms.Instance != null ? FigurePlatforms.Instance.Platforms : null;
            if (platforms == null) return list;
            foreach (var f in platforms)
            {
                if (f == null || !f.FigureShown || f.SurfaceUnder == null) continue;
                string surface = f.SurfaceLabel.Length > 0 ? f.SurfaceLabel : f.SurfaceUnder.Name.ToLowerInvariant();
                list.Add((OnRoomMap(room, f.transform.position), PlatformMath.RimRadius * f.transform.lossyScale.x, f.Who + " \u00B7 " + surface));
            }
            return list;
        }

        // Over the map
        void DrawQuestRoom(UiShapes g, Func<float, float, Vector2> at, Action<string, Vector2> label = null, Action<string, Vector2> mutedLabel = null)
        {
            var room = BoardRoomSpace();
            foreach (var s in RealSurfaces.All)
            {
                if (s == null || s.Outline == null || s.Outline.Length < 3) continue;
                var pts = new List<Vector2>();
                foreach (var p in s.Outline)
                {
                    var m = OnRoomMap(room, p);
                    pts.Add(at(m.x, m.y));
                }
                pts.Add(pts[0]);
                g.Polyline(pts, 1.5f, UiKit.Faint);
                var c = OnRoomMap(room, s.Centre);
                mutedLabel?.Invoke(s.Name, at(c.x, c.y));
            }
            foreach (var (p, r, words) in PlacedOffTheFloor(room))
            {
                Vector2 c = at(p.x, p.y), edge = at(p.x + r, p.y);
                float px = Mathf.Max(5f, Mathf.Abs(edge.x - c.x));
                g.Disc(c, px, UiKit.Surface3);
                g.Ring(c, px, 2f, Text2);
                mutedLabel?.Invoke(words, new Vector2(c.x, c.y + px + 10f));
            }
            var b = QuestSetup.Boundary;
            if (b != null && b.Length >= 2)
                for (int i = 0; i < b.Length; i++) Dashed(g, at(b[i].x, b[i].y), at(b[(i + 1) % b.Length].x, b[(i + 1) % b.Length].y), Text2, 6f, 5f);
            for (int i = 0; i < QuestSetup.AnchorsAll; i++)
            {
                var p = QuestSetup.AnchorPlaces[i];
                if (!QuestSetup.AnchorsLearned[i] || float.IsNaN(p.x)) continue;
                var c = at(p.x, p.y);
                FillRound(g, new Rect(c.x - 8f, c.y - 8f, 16f, 16f), 3f, UiKit.Safe);
                label?.Invoke(AnchorName(i), new Vector2(c.x, c.y + 12f));
            }
            var head = HeadInBoardRoom();
            if (HeadsetLinkStatus.HasLink && head.HasValue)
            {
                var c = at(head.Value.x, head.Value.z);
                FillRound(g, new Rect(c.x - 12f, c.y - 7f, 24f, 14f), 5f, UiKit.Surface3);
                StrokeRound(g, new Rect(c.x - 12f, c.y - 7f, 24f, 14f), 5f, 2f, UiKit.Accent);
            }
        }

        // The board room's frame in the scene
        static Transform BoardRoomSpace()
        {
            var origin = FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if (origin == null) return null;
            return origin.CameraFloorOffsetObject != null ? origin.CameraFloorOffsetObject.transform : origin.transform;
        }

        // A point the game draws at 'local' under 'parent', in the board room's frame
        public static Vector3 RoomPoint(Transform room, Transform parent, Vector3 local)
        {
            Vector3 world = parent != null ? parent.TransformPoint(local) : local;
            return room != null ? room.InverseTransformPoint(world) : world;
        }

        // The headset's place in the board room
        static Vector3? HeadInBoardRoom()
        {
            var cam = Camera.main;
            var origin = FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if (cam == null || origin == null) return null;
            var space = origin.CameraFloorOffsetObject != null ? origin.CameraFloorOffsetObject.transform : origin.transform;
            return space.InverseTransformPoint(cam.transform.position);
        }

        bool? questTrainee;
        bool questTraineeMoved;

        void TickQuestTrainee()
        {
            if (predictHands == null || questTrainee == Quest) return;
            bool on = Quest;
            questTrainee = on;
            bool move = on != questTraineeMoved;
            questTraineeMoved = on;
            var card = predictHands.Button.transform.parent;
            predictHands.Button.gameObject.SetActive(!on);
            foreach (var name in new[] { "Wands Word", "Wands Use" })
            {
                var t = card.Find(name);
                if (t != null) t.gameObject.SetActive(!on);
            }
            if (menuWandsUse != null) foreach (var b in menuWandsUse) if (b != null) b.gameObject.SetActive(!on);
            float up = on ? 1f : -1f;
            void Move(Transform t, float dy)
            {
                if (t == null || !move) return;
                var r = (RectTransform)t;
                r.anchoredPosition += new Vector2(0f, dy * up);
            }
            foreach (Transform child in card)
                if (child.GetComponent<TMP_Text>() != null && child.GetComponent<TMP_Text>().text.Replace("-", " ").ToLowerInvariant().Contains("hands free")) Move(child, 30f);
            Move(lookSelectSwitch.Button.transform, 94f);
            Move(voiceControlSwitch.Button.transform, 94f);
            var quiet = card.Find("Hands Line");
            if (quiet == null && on)
            {
                var vr = (RectTransform)voiceControlSwitch.Button.transform;
                var line = UiKit.Paragraph(card, "Hands Line", HandsQuietLine, new Vector2(18f, -vr.anchoredPosition.y + 48f), new Vector2(vr.sizeDelta.x, 34f), 12f, UiKit.Muted);
                line.lineSpacing = 0f;
                line.raycastTarget = false;
            }
            else if (quiet != null) quiet.gameObject.SetActive(on);
        }
    }
}
