using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The main menu's Cameras section
    public sealed partial class MainMenu
    {
        RectTransform picturesView, bodyViewsView;
        bool picturesShown, bodyViewsShown;

        void BuildCameras(RectTransform panel)
        {
            picturesView = SubPanel(panel, Section.Cameras, "Pictures");
            bodyViewsView = SubPanel(panel, Section.Cameras, "Body views");
            BuildPictures(picturesView);
            BuildBvView(bodyViewsView);
        }

        void TickCameras()
        {
            if (picturesView == null) return;
            bool pictures = picturesView.gameObject.activeInHierarchy, views = bodyViewsView.gameObject.activeInHierarchy;
            if (pictures) TickPictures(!picturesShown);
            if (views) TickBvView(!bodyViewsShown);
            picturesShown = pictures;
            bodyViewsShown = views;
        }

        // What the Cameras views need from the tracking link while one shows
        public bool CamerasFeed(out int[] pictures, out bool board, out float viewsRate)
        {
            pictures = null;
            board = false;
            viewsRate = 0f;
            if (picturesView != null && picturesView.gameObject.activeInHierarchy)
            {
                pictures = camFeed;
                board = true;
                return true;
            }
            if (TilesShowing(out int[] tiles))
            {
                pictures = tiles;
                return true;
            }
            if (QuestRoomCamsShowing(out int[] room))
            {
                pictures = room;
                return true;
            }
            if (bodyViewsView != null && bodyViewsView.gameObject.activeInHierarchy)
            {
                viewsRate = 15f;
                return true;
            }
            return false;
        }

        // Status's Services view, from a Cameras view
        void OpenServicesFromCameras()
        {
            Open(Section.Status);
            OpenTab(TabOf(Section.Status, "Services"));
        }

        static void SetCamText(TMP_Text t, string s)
        {
            if (t.text != s) t.text = s;
        }

        // The labels of the Cameras views that must always show whole
        public List<TMP_Text> CamerasWholeLabels()
        {
            var list = new List<TMP_Text>();
            foreach (var t in camTiles) if (t != null) list.Add(t.Name);
            if (camLegend != null) list.AddRange(camLegend.GetComponentsInChildren<TMP_Text>(true));
            foreach (var b in bvModeButtons) if (b != null) list.Add(b.GetComponent<UiSkin>()?.Text);
            foreach (var t in bvTiles) if (t != null) list.Add(t.Name);
            foreach (var r in bvChoiceRows) if (r != null) list.Add(r.GetComponent<UiSkin>()?.Text);
            list.RemoveAll(t => t == null);
            return list;
        }

        // What the Cameras views show, worked out from what the services say, apart from the drawing
        public static class CamerasView
        {
            // A tile's footer for a camera that is not placed
            public const string PlaceItWords = "Calibrate to place it";
            public const float CropShare = 0.12f;

            // A camera's place in the grid
            public struct Slot
            {
                public int Index;
                public bool Kinect;
                public Slot(int index, bool kinect) { Index = index; Kinect = kinect; }
            }

            // The Kinect first, listed or not, then each phone in the camera service's order
            public static List<Slot> Slots(CameraServiceState state)
            {
                int kinect = 0;
                var phones = new List<int>();
                foreach (int i in Shown(state))
                {
                    var c = state.cams[i];
                    if (!c.IsKinect) phones.Add(i + 1);
                    else if (kinect == 0) kinect = i + 1;
                }
                var list = new List<Slot> { new Slot(kinect, true) };
                foreach (int p in phones) list.Add(new Slot(p, false));
                if (state != null && phones.Count == 0) list.Add(new Slot(0, false));
                return list;
            }

            // The camera service's cameras the menu shows, by their place in its list, in its order
            public static List<int> Shown(CameraServiceState state)
            {
                var list = new List<int>();
                if (state == null || state.cams == null) return list;
                for (int i = 0; i < state.cams.Length; i++)
                    if (state.cams[i] != null && !(state.cams[i].stale && !state.cams[i].IsKinect) && !Ghost(state.cams, i)) list.Add(i);
                return list;
            }

            // The cameras shown, as the camera service lists them
            public static List<CameraEntry> ShownCameras(CameraServiceState state)
            {
                var list = new List<CameraEntry>();
                foreach (int i in Shown(state)) list.Add(state.cams[i]);
                return list;
            }

            // Start VR's line of phones not streaming
            public static List<string> NotStreaming(CameraServiceState state)
            {
                var list = new List<string>();
                foreach (var c in ShownCameras(state))
                    if (!c.IsKinect && (c.state ?? "").ToLowerInvariant() == "disconnected") list.Add(UiCopy.DeviceName(c.Label));
                return list;
            }

            // The camera numbers of the cameras shown, the Kinect first
            public static List<int> ShownKinectFirst(CameraServiceState state)
            {
                var list = new List<int>();
                foreach (int i in Shown(state)) if (state.cams[i].IsKinect) list.Add(i + 1);
                foreach (int i in Shown(state)) if (!state.cams[i].IsKinect) list.Add(i + 1);
                return list;
            }

            public static bool Ghost(CameraEntry[] cams, int i)
            {
                var c = cams != null && i >= 0 && i < cams.Length ? cams[i] : null;
                if (c == null || c.IsKinect || !(CamOff(c) || c.stale)) return false;
                for (int j = 0; j < cams.Length; j++)
                {
                    var o = cams[j];
                    if (j == i || o == null || o.IsKinect || !SameName(c, o)) continue;
                    if (!(CamOff(o) || o.stale) || j > i) return true;
                }
                return false;
            }

            // Whether two cameras carry one name, with case, spaces and punctuation ignored
            public static bool SameName(CameraEntry a, CameraEntry b)
            {
                if (a == null || b == null) return false;
                string[] x = { Plain(a.name), Plain(a.Label) };
                string[] y = { Plain(b.name), Plain(b.Label) };
                foreach (var p in x)
                    if (p.Length > 0)
                        foreach (var q in y)
                            if (p == q) return true;
                return false;
            }

            // A camera tile's chip outside calibrating
            public static (string word, UiTone tone) Chip(string state, BoardView board, bool calibrating, bool? placed)
            {
                if (calibrating) return Chip(state, board);
                var (word, tone) = Chip(state, null);
                if (word != "Live") return (word, tone);
                return placed == true ? ("Placed", UiTone.Safe) : placed == false ? ("Not placed", UiTone.Caution) : (word, tone);
            }

            // A camera tile's chip while calibrating
            public static (string word, UiTone tone) Chip(string state, BoardView board)
            {
                switch ((state ?? "").ToLowerInvariant())
                {
                    case "disconnected": return ("Not connected", UiTone.Caution);
                    case "standby": return ("Standby", UiTone.Resting);
                    case "asking": return ("Waiting for Allow", UiTone.Caution);
                    case "starting": return ("Starting", UiTone.Resting);
                    case "paused": return ("Paused", UiTone.Caution);
                }
                if (board == null) return ("Live", UiTone.Resting);
                if (!board.Seen) return ("No board", UiTone.Caution);
                return ($"{board.Points} of {board.PointsOf}", board.Readable && board.Whole ? UiTone.Safe : UiTone.Caution);
            }

            // What is wrong with the board in a camera's picture, for the tile's footer
            public static string Problem(BoardView b)
            {
                if (b == null) return "";
                if (!b.Seen) return "No board in the picture";
                if (!b.Readable) return "Board not readable";
                if (b.Whole) return "";
                return b.OffEdges != null && b.OffEdges.Length > 0 ? "Board cut off at " + SensorStatus.EdgesText(b.OffEdges) : "Part of the board hidden";
            }

            // The footer's rate
            public static string Rate(string state, float fps, float delayMs)
            {
                string s = (state ?? "").ToLowerInvariant();
                if (s == "disconnected" || s == "standby" || s == "asking" || s == "starting" || s == "paused") return "";
                int n = Mathf.RoundToInt(fps);
                string rate = n == 1 ? "1 frame a second" : n.ToString(CultureInfo.InvariantCulture) + " frames a second";
                return delayMs >= 0f ? rate + " · " + Mathf.RoundToInt(delayMs).ToString(CultureInfo.InvariantCulture) + " ms" : rate;
            }

            // The picture's size as the camera service reads it
            public static string Resolution(BoardView b, bool kinect) =>
                b == null || b.Width <= 0 || b.Height <= 0 ? ""
                : (kinect ? "Colour " : "") + b.Width.ToString(CultureInfo.InvariantCulture) + " × " + b.Height.ToString(CultureInfo.InvariantCulture);

            // When a phone that is not connected last sent pictures
            public static string LastSeen(float secondsAgo)
            {
                if (float.IsNaN(secondsAgo) || secondsAgo < 0f) return "Not seen yet";
                if (secondsAgo < 60f) return "Last seen just now";
                if (secondsAgo < 3600f) return "Last seen " + Mathf.FloorToInt(secondsAgo / 60f).ToString(CultureInfo.InvariantCulture) + " min ago";
                return "Last seen " + Mathf.FloorToInt(secondsAgo / 3600f).ToString(CultureInfo.InvariantCulture) + " h ago";
            }

            // The summary card's line after calibrating
            public const string PlacedLine = "Each camera keeps its place until it moves. The board matters only while calibrating.";

            // A camera's row after calibrating
            public static string PlacedWord(string tileWord, System.DateTime? calibrated) =>
                tileWord == "Placed" && calibrated.HasValue ? "Placed " + calibrated.Value.ToString("HH:mm", CultureInfo.InvariantCulture) : tileWord;

            // The summary card's line, by how many cameras there are
            public static string SummaryLine(int cameras)
            {
                string where = cameras <= 1 ? "the picture" : cameras == 2 ? "both pictures" : cameras == 3 ? "all three pictures" : "every picture";
                return $"Each camera must read all {SensorStatus.BoardPoints} points of the board. Lay the board where the empty room is in {where}.";
            }

            // A picture of the given width-to-height shape in a frame
            public static Vector2 FitPicture(float aspect, Vector2 box, out Rect uv)
            {
                uv = new Rect(0f, 0f, 1f, 1f);
                if (aspect <= 0f || box.x <= 0f || box.y <= 0f) return box;
                float ratio = aspect / (box.x / box.y);
                if (ratio > 1f + CropShare || ratio < 1f / (1f + CropShare)) return BodyProjection.Fit(box, aspect);
                if (ratio > 1f)
                {
                    float w = 1f / ratio;
                    uv = new Rect((1f - w) / 2f, 0f, w, 1f);
                }
                else uv = new Rect(0f, (1f - ratio) / 2f, 1f, ratio);
                return box;
            }

            public static bool KinectStandsIn(bool learnerOnKinect, bool usingFused, int choice) =>
                learnerOnKinect && !usingFused && choice != TrainerBody.Choices.Length - 1;

            // While the Kinect stands in
            public static string StandInLine(int choice, bool serviceAnswering, bool camerasBody, bool headsetTracked)
            {
                string order = choice >= 0 && choice < TrainerBody.Choices.Length ? TrainerBody.Choices[choice].Order ?? "" : "";
                bool needsHeadset = order.StartsWith("combined_vr", System.StringComparison.Ordinal) || order.StartsWith("cameras_vr", System.StringComparison.Ordinal);
                if (!serviceAnswering) return "The Kinect stands in until the skeleton service answers.";
                if (!camerasBody) return "The Kinect stands in until the cameras find a body.";
                if (needsHeadset && !headsetTracked) return "The Kinect stands in until the headset is tracked.";
                return "The Kinect stands in until the chosen body arrives.";
            }
        }

        // A camera's tile
        sealed class CamTile
        {
            public RectTransform Root, Frame, NewBadge;
            public TMP_Text Name, Rate, Detail, Note;
            public MiniChip Chip;
            public RawImage Picture;
            public Button Services;
            public UiShapes Outline;
            public bool OutlineOn;
        }

        enum CamItemKind { Camera, Headset, Summary, Add, Gone }

        struct CamItem
        {
            public CamItemKind Kind;
            public CameraRoster.Entry Entry;
            public CamItem(CamItemKind kind, CameraRoster.Entry entry) { Kind = kind; Entry = entry; }
        }

        const float CamTileW = 461f, CamTileH = 307f, CamGap = 16f;
        const float CamPicW = 441f, CamPicH = 232f, CamPicX = 10f, CamPicTop = 44f, CamFootTop = CamPicTop + CamPicH + 9f, CamFootH = 17f;
        const float CamIndexTop = 96f - BodyTop, CamIndexH = 28f, CamListTop = 140f - BodyTop, CamListW = 2f * CamTileW + CamGap, CamListH = BodyHeight - CamListTop;
        const float CamGoneTop = 96f, CamGoneRowPitch = 52f;
        public const float CameraFlashSeconds = 1f;

        readonly List<CamTile> camTiles = new List<CamTile>();
        readonly List<CamItem> camItems = new List<CamItem>();
        readonly List<int> camPillItems = new List<int>();
        readonly Dictionary<string, float> camLastSeen = new Dictionary<string, float>();
        TileList camList;
        CameraIndex camIndex;
        RectTransform camSummary, camLegend, camAdd, camGone;
        TMP_Text camSummaryLine, camSummaryTitle, camAddOpen, camAddAddress, camGoneLine;
        MiniChip camGoneCount;
        readonly List<(RectTransform row, TMP_Text name, TMP_Text seen, TMP_Text how)> camGoneRows = new List<(RectTransform, TMP_Text, TMP_Text, TMP_Text)>();
        Button camGoCalibrate;
        int[] camFeed = new int[0];
        float camPicturesAt;
        int camFlashItem = -1;
        float camFlashUntil;
        string camRevealKey;

        public TileList CamerasList => camList;
        public CameraIndex CamerasIndex => camIndex;

        void BuildPictures(RectTransform view)
        {
            camIndex = new CameraIndex(view, "Index", new Vector2(0f, CamIndexTop), BodyWidth, CamIndexH, 13f, view);
            camIndex.Pressed = RevealCamPill;
            camList = TileList.Build(view, "Cameras", new Vector2(0f, CamListTop), new Vector2(CamListW, CamListH),
                TileList.Geometry.Grid(2, new Vector2(CamTileW, CamTileH), CamGap, CamListH));
            BuildCamSummary(camList.Items);
            BuildCamAdd(camList.Items);
            BuildCamGone(camList.Items);
            camSummary.gameObject.SetActive(false);
            camGone.gameObject.SetActive(false);
        }

        CamTile CamTileAt(int k)
        {
            while (camTiles.Count <= k) camTiles.Add(BuildCamTile(camList.Items, camTiles.Count));
            return camTiles[k];
        }

        CamTile BuildCamTile(RectTransform parent, int i)
        {
            var t = new CamTile();
            t.Root = UiKit.Card(parent, "Camera " + (i + 1), Vector2.zero, new Vector2(CamTileW, CamTileH), UiKit.Surface, 16f).rectTransform;
            MenuIcons.Draw(UiKit.Shapes(t.Root, "Icon", new Vector2(14f, 14f), new Vector2(20f, 20f)), "cameras", UiKit.Muted);
            t.Name = UiKit.OneLine(t.Root, "Name", "", new Vector2(42f, 12f), new Vector2(CamTileW - 42f - 14f, 24f), 15f, UiKit.Text, true);
            t.Chip = new MiniChip(t.Root, "Chip", CamTileW - 12f, 12f);
            t.Chip.Squeeze(t.Name);
            var badge = UiKit.Block(t.Root, "New", new Vector2(0f, 14f), new Vector2(40f, 20f), UiKit.Accent, 10f);
            t.NewBadge = badge.rectTransform;
            var bw = UiKit.OneLine(t.NewBadge, "Word", "New", Vector2.zero, new Vector2(40f, 20f), 11f, UiKit.AccentInk, true, TextAlignmentOptions.Center);
            bw.overflowMode = TextOverflowModes.Overflow;
            t.NewBadge.gameObject.SetActive(false);

            var frame = UiKit.Block(t.Root, "Picture Frame", new Vector2(CamPicX, CamPicTop), new Vector2(CamPicW, CamPicH), UiKit.Inset, 10f);
            frame.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            t.Frame = frame.rectTransform;
            t.Picture = UiKit.Rect(t.Frame, "Picture", Vector2.zero, new Vector2(CamPicW, CamPicH)).gameObject.AddComponent<RawImage>();
            t.Picture.raycastTarget = false;
            t.Picture.enabled = false;
            t.Note = UiKit.Paragraph(t.Frame, "Note", "", new Vector2(24f, 96f), new Vector2(CamPicW - 48f, 36f), 13f, UiKit.Muted, TextAlignmentOptions.Top);
            t.Note.lineSpacing = 0f;
            t.Services = UiKit.Button(t.Frame, "Open Services", "Open Services", Vector2.zero, new Vector2(140f, 34f), UiVariant.Link, OpenServicesFromCameras, 13f, 10f);
            FitButton(t.Services);
            t.Services.gameObject.SetActive(false);

            t.Rate = UiKit.OneLine(t.Root, "Rate", "", new Vector2(CamPicX, CamFootTop), new Vector2(CamPicW / 2f, CamFootH), 12f, UiKit.Muted);
            t.Detail = UiKit.OneLine(t.Root, "Detail", "", new Vector2(CamPicX + CamPicW / 2f, CamFootTop), new Vector2(CamPicW / 2f, CamFootH), 12f, UiKit.Muted,
                false, TextAlignmentOptions.MidlineRight);
            t.Outline = UiKit.Shapes(t.Root, "Outline", Vector2.zero, new Vector2(CamTileW, CamTileH));
            StrokeRound(t.Outline, new Rect(1f, 1f, CamTileW - 2f, CamTileH - 2f), 16f, 2f, UiKit.Accent);
            t.Outline.Commit();
            t.Outline.gameObject.SetActive(false);
            return t;
        }

        // "Board in every picture"
        void BuildCamSummary(RectTransform parent)
        {
            float w = CamTileW - 36f;
            camSummary = UiKit.Card(parent, "Board In Every Picture", Vector2.zero, new Vector2(CamTileW, CamTileH), UiKit.Surface, 16f).rectTransform;
            camSummaryTitle = UiKit.OneLine(camSummary, "Title", "Board in every picture", new Vector2(18f, 18f), new Vector2(w, 22f), 16f, UiKit.Text, true);
            camGoCalibrate = UiKit.Button(camSummary, "Go To Calibrate", "Go to Calibrate", new Vector2(18f, CamTileH - 18f - 32f), new Vector2(150f, 32f), UiVariant.Link,
                () => Open(Section.Calibrate), 13f, 8f);
            camSummaryLine = UiKit.Paragraph(camSummary, "Line", CamerasView.SummaryLine(3), new Vector2(18f, 50f), new Vector2(w, 38f), 13f, UiKit.Muted);
            camSummaryLine.lineSpacing = 0f;

            camLegend = UiKit.Rect(camSummary, "Legend", new Vector2(18f, 104f), new Vector2(w, 42f));
            float x = CamSwatch(camLegend, "Found Outline", 0f, 0f, HiVis);
            x = CamLegendWord(camLegend, "Board found", x) + 12f;
            var cornerDot = UiKit.Shapes(camLegend, "Corner Dot", new Vector2(x, (16f - 7f) / 2f), new Vector2(7f, 7f));
            cornerDot.Feather = 0.5f;
            Dot(cornerDot, UiKit.Accent);
            x = CamLegendWord(camLegend, "Corners read", x + 7f + 6f) + 12f;
            var codeSquare = UiKit.Shapes(camLegend, "Code Square", new Vector2(x, 3f), new Vector2(10f, 10f));
            codeSquare.Feather = 0.5f;
            codeSquare.Polyline(new List<Vector2> { new Vector2(0.75f, 0.75f), new Vector2(9.25f, 0.75f), new Vector2(9.25f, 9.25f), new Vector2(0.75f, 9.25f), new Vector2(0.75f, 0.75f) }, 1.5f, UiKit.Safe);
            codeSquare.Commit();
            CamLegendWord(camLegend, "Codes read", x + 10f + 6f);
            var cutLine = UiKit.Shapes(camLegend, "Cut Off Line", new Vector2(0f, 26f), new Vector2(22f, 16f));
            cutLine.Line(new Vector2(0f, 8f), new Vector2(22f, 8f), 2.5f, UiKit.High, false);
            cutLine.Commit();
            CamLegendWord(camLegend, "Cut off: move the board toward the middle of that picture", 30f, 26f);
        }

        // "Add a camera", always last of the live ones
        public const string AddCameraName = "Type a name for it on that page, then press Start camera. It joins this list at once, under its name.";
        public const string AddCameraRename = "Rename it on the phone at any time: every page shows the new name.";
        public const string AddCameraPlace = "Its picture shows at once. Calibrate places it: the board must be in its picture.";

        void BuildCamAdd(RectTransform parent)
        {
            float w = CamTileW - 32f;
            camAdd = UiKit.Rect(parent, "Add A Camera", Vector2.zero, new Vector2(CamTileW, CamTileH));
            var back = camAdd.gameObject.AddComponent<Image>();
            back.color = UiKit.Surface;
            back.raycastTarget = false;
            UiSprites.Round(back, 16f);
            CamDashedBox(UiKit.Shapes(camAdd, "Border", Vector2.zero, new Vector2(CamTileW, CamTileH)), new Rect(0.5f, 0.5f, CamTileW - 1f, CamTileH - 1f), 16f, UiKit.LineStrong, 1f);
            var plus = UiKit.Shapes(camAdd, "Icon", new Vector2(16f, 15f), new Vector2(20f, 20f));
            plus.Ring(new Vector2(10f, 10f), 8.5f, 1.6f, UiKit.Muted);
            plus.Line(new Vector2(10f, 6f), new Vector2(10f, 14f), 1.6f, UiKit.Muted);
            plus.Line(new Vector2(6f, 10f), new Vector2(14f, 10f), 1.6f, UiKit.Muted);
            plus.Commit();
            UiKit.OneLine(camAdd, "Title", "Add a camera", new Vector2(44f, 13f), new Vector2(w - 28f, 24f), 15f, UiKit.Text, true);
            camAddOpen = UiKit.OneLine(camAdd, "Open", "On a phone, open", new Vector2(16f, 52f), new Vector2(w, 20f), 13f, UiKit.Text, true);
            camAddAddress = UiKit.OneLine(camAdd, "Address", "", new Vector2(16f, 74f), new Vector2(w, 22f), 14f, UiKit.AccentHover);
            var a = UiKit.Paragraph(camAdd, "Name It", AddCameraName, new Vector2(16f, 108f), new Vector2(w, 40f), 13f, Text2);
            a.lineSpacing = 0f;
            var b = UiKit.Paragraph(camAdd, "Rename It", AddCameraRename, new Vector2(16f, 162f), new Vector2(w, 40f), 13f, Text2);
            b.lineSpacing = 0f;
            var c = UiKit.Paragraph(camAdd, "Place It", AddCameraPlace, new Vector2(16f, 206f), new Vector2(w, 40f), 13f, Text2);
            c.lineSpacing = 0f;
        }

        // "Not connected", only while there is one
        public const string GoneLine = "Phones that stopped sending pictures. One that comes back, under any id, takes its place again.";
        public const string GoneHow = "Open the camera page on it again to bring it back.";

        void BuildCamGone(RectTransform parent)
        {
            float w = CamTileW - 36f;
            camGone = UiKit.Card(parent, "Not Connected", Vector2.zero, new Vector2(CamTileW, CamTileH), UiKit.Surface, 16f).rectTransform;
            var title = UiKit.OneLine(camGone, "Title", "Not connected", new Vector2(18f, 16f), new Vector2(w, 22f), 15f, UiKit.Text, true);
            camGoneCount = new MiniChip(camGone, "Count", CamTileW - 16f, 15f);
            camGoneCount.Squeeze(title);
            camGoneLine = UiKit.Paragraph(camGone, "Line", GoneLine, new Vector2(18f, 44f), new Vector2(w, 40f), 12f, UiKit.Muted);
            camGoneLine.lineSpacing = 0f;
        }

        // The Not connected card's rows
        float FillCamGone(CameraRoster roster)
        {
            int n = roster.NotConnected.Count;
            float w = CamTileW - 36f, h = Mathf.Max(CamTileH, CamGoneTop + n * CamGoneRowPitch + 8f);
            if (n == 0) return 0f;
            camGoneCount.Set(n.ToString(CultureInfo.InvariantCulture), UiTone.Resting);
            for (int k = 0; k < n; k++)
            {
                while (camGoneRows.Count <= k)
                {
                    int j = camGoneRows.Count;
                    var row = UiKit.Rect(camGone, "Row " + (j + 1), new Vector2(18f, CamGoneTop + j * CamGoneRowPitch), new Vector2(w, CamGoneRowPitch - 8f));
                    MenuIcons.Draw(UiKit.Shapes(row, "Icon", new Vector2(0f, 1f), new Vector2(16f, 16f)), "phone", UiKit.Muted);
                    float seenW = Mathf.Ceil(UiKit.TextWidth("Last seen 00:00", 12f, false)) + 4f;
                    var nm = UiKit.OneLine(row, "Name", "", new Vector2(24f, 0f), new Vector2(w - 24f - seenW - 8f, 18f), 13f, UiKit.Text, true);
                    var seen = UiKit.OneLine(row, "Seen", "", new Vector2(w - seenW, 0f), new Vector2(seenW, 18f), 12f, UiKit.Muted, false, TextAlignmentOptions.MidlineRight);
                    var how = UiKit.OneLine(row, "How", GoneHow, new Vector2(24f, 22f), new Vector2(w - 24f, 16f), 12f, UiKit.Muted);
                    camGoneRows.Add((row, nm, seen, how));
                }
                var r = camGoneRows[k];
                if (!r.row.gameObject.activeSelf) r.row.gameObject.SetActive(true);
                var e = roster.NotConnected[k];
                SetCamText(r.name, e.Name);
                SetCamText(r.seen, e.LastSeen.HasValue ? "Last seen " + e.LastSeen.Value.ToString("HH:mm", CultureInfo.InvariantCulture) : "Not seen yet");
            }
            for (int k = n; k < camGoneRows.Count; k++) if (camGoneRows[k].row.gameObject.activeSelf) camGoneRows[k].row.gameObject.SetActive(false);
            if (Mathf.Abs(camGone.sizeDelta.y - h) > 0.5f) camGone.sizeDelta = new Vector2(CamTileW, h);
            return h;
        }

        // A legend's outline swatch at the row's left
        static float CamSwatch(RectTransform legend, string name, float x, float y, Color c)
        {
            var g = UiKit.Shapes(legend, name, new Vector2(x, y + 1f), new Vector2(22f, 14f));
            const float h = 1.25f;
            g.Line(new Vector2(0f, h), new Vector2(22f, h), 2.5f, c, false);
            g.Line(new Vector2(0f, 14f - h), new Vector2(22f, 14f - h), 2.5f, c, false);
            g.Line(new Vector2(h, 0f), new Vector2(h, 14f), 2.5f, c, false);
            g.Line(new Vector2(22f - h, 0f), new Vector2(22f - h, 14f), 2.5f, c, false);
            g.Commit();
            return x + 22f + 8f;
        }

        // A legend's words from x, as wide as they are
        static float CamLegendWord(RectTransform legend, string text, float x, float y = 0f)
        {
            var t = UiKit.OneLine(legend, text, text, new Vector2(x, y), new Vector2(10f, 16f), 12f, UiKit.Muted);
            float w = Mathf.Min(legend.sizeDelta.x - x, Mathf.Ceil(TextWidth(t, text)) + 2f);
            t.rectTransform.sizeDelta = new Vector2(w, 16f);
            return x + w;
        }

        // A dashed rounded rectangle, its corners whole
        static void CamDashedBox(UiShapes g, Rect r, float radius, Color c, float width, float dash = 4f, float gap = 3f)
        {
            void Dashes(Vector2 a, Vector2 b)
            {
                float len = Vector2.Distance(a, b);
                for (float t = 0f; t < len; t += dash + gap)
                    g.Line(Vector2.Lerp(a, b, t / len), Vector2.Lerp(a, b, Mathf.Min(len, t + dash) / len), width, c, false);
            }
            float l = r.xMin, top = r.yMin, rt = r.xMax, bottom = r.yMax;
            Dashes(new Vector2(l + radius, top), new Vector2(rt - radius, top));
            Dashes(new Vector2(l + radius, bottom), new Vector2(rt - radius, bottom));
            Dashes(new Vector2(l, top + radius), new Vector2(l, bottom - radius));
            Dashes(new Vector2(rt, top + radius), new Vector2(rt, bottom - radius));
            // y is downwards in the drawing, so the corners' arcs run clockwise from the left
            g.Arc(new Vector2(l + radius, top + radius), radius, 180f, 270f, width, c);
            g.Arc(new Vector2(rt - radius, top + radius), radius, 270f, 360f, width, c);
            g.Arc(new Vector2(rt - radius, bottom - radius), radius, 0f, 90f, width, c);
            g.Arc(new Vector2(l + radius, bottom - radius), radius, 90f, 180f, width, c);
            g.Commit();
        }

        void TickPictures(bool opened)
        {
            if (opened) camPicturesAt = 0f;
            if (Time.unscaledTime < camPicturesAt) return;
            camPicturesAt = Time.unscaledTime + 0.1f;
            RefreshPictures();
        }

        // A pill pressed
        void RevealCamPill(int pill)
        {
            if (pill < 0 || pill >= camPillItems.Count) return;
            int item = camPillItems[pill];
            camList.Reveal(item);
            camFlashItem = item;
            camFlashUntil = Time.unscaledTime + CameraFlashSeconds;
            camPicturesAt = 0f;
        }

        void PlaceCamItem(RectTransform rt, int i)
        {
            var at = camList.At(i);
            var p = new Vector2(at.x, -at.y);
            if (rt.anchoredPosition != p) rt.anchoredPosition = p;
            if (!rt.gameObject.activeSelf) rt.gameObject.SetActive(true);
        }

        void RefreshPictures()
        {
            var hub = tablet.Hub;
            var state = hub != null ? hub.CameraState : null;
            var sensors = tablet.Sensors;
            if (sensors != null) sensors.WantBoards(0.5f);
            var boards = sensors != null ? sensors.Boards : null;
            var views = ServiceViews;
            float now = Time.unscaledTime;
            if (state != null && state.cams != null)
                foreach (var c in state.cams)
                    if (c != null && !CamOff(c))
                    {
                        camLastSeen[CamKey(c)] = now;
                        if (c.IsKinect) camLastSeen[KinectSeenKey] = now;
                    }

            var roster = CameraRoster.Now(state);
            camItems.Clear();
            camItems.Add(new CamItem(CamItemKind.Camera, roster.Live[0]));
            if (Quest) camItems.Add(new CamItem(CamItemKind.Headset, null));
            for (int k = 1; k < roster.Live.Count; k++) camItems.Add(new CamItem(CamItemKind.Camera, roster.Live[k]));
            if (!Quest) camItems.Add(new CamItem(CamItemKind.Summary, null));
            camItems.Add(new CamItem(CamItemKind.Add, null));
            if (roster.NotConnected.Count > 0) camItems.Add(new CamItem(CamItemKind.Gone, null));
            float goneH = FillCamGone(roster);
            camList.SetCount(camItems.Count, Mathf.Max(0f, goneH - CamTileH));

            if (camRevealKey != null)
            {
                for (int i = 0; i < camItems.Count; i++)
                    if (camItems[i].Entry != null && camItems[i].Entry.Key == camRevealKey)
                    {
                        camList.Reveal(i);
                        camFlashItem = i;
                        camFlashUntil = now + CameraFlashSeconds;
                    }
                camRevealKey = null;
            }

            var near = new HashSet<int>(camList.InView(1));
            var seen = new HashSet<int>(camList.InView(0));
            bool calibratingNow = wands != null && wands.Running;
            var feed = new List<int>();
            int tiles = 0;
            bool headset = false, summary = false, gone = false;
            for (int i = 0; i < camItems.Count; i++)
            {
                var item = camItems[i];
                switch (item.Kind)
                {
                    case CamItemKind.Camera:
                        var tile = CamTileAt(tiles++);
                        PlaceCamItem(tile.Root, i);
                        FillCamTile(tile, item.Entry, state, boards, views, now, near.Contains(i));
                        SetCamOutline(tile, item.Entry.New || (camFlashItem == i && now < camFlashUntil));
                        if (near.Contains(i) && item.Entry.Cam != null && item.Entry.Live) feed.Add(item.Entry.Index);
                        break;
                    case CamItemKind.Headset:
                        headset = true;
                        QuestCameraTile(true, camList.At(i), near.Contains(i));
                        break;
                    case CamItemKind.Summary:
                        summary = true;
                        PlaceCamItem(camSummary, i);
                        break;
                    case CamItemKind.Add:
                        PlaceCamItem(camAdd, i);
                        string url = state != null ? (state.phone_url ?? "").Trim() : "";
                        SetCamText(camAddOpen, url.Length > 0 ? "On a phone, open" : "On a phone, open the camera page.");
                        if (camAddAddress.gameObject.activeSelf != url.Length > 0) camAddAddress.gameObject.SetActive(url.Length > 0);
                        if (url.Length > 0) SetCamText(camAddAddress, "<mspace=0.6em>" + url + "</mspace>");
                        break;
                    case CamItemKind.Gone:
                        gone = true;
                        PlaceCamItem(camGone, i);
                        break;
                }
            }
            for (int k = tiles; k < camTiles.Count; k++) if (camTiles[k].Root.gameObject.activeSelf) camTiles[k].Root.gameObject.SetActive(false);
            if (!headset) QuestCameraTile(false, Vector2.zero, false);
            if (camSummary.gameObject.activeSelf != summary) camSummary.gameObject.SetActive(summary);
            if (camGone.gameObject.activeSelf != gone) camGone.gameObject.SetActive(gone);
            if (summary)
            {
                SetCamText(camSummaryTitle, calibratingNow ? "Board in every picture" : "Placed at the calibration");
                SetCamText(camSummaryLine, calibratingNow ? CamerasView.SummaryLine(roster.Live.Count) : CamerasView.PlacedLine);
                if (camLegend.gameObject.activeSelf != calibratingNow) camLegend.gameObject.SetActive(calibratingNow);
                if (camGoCalibrate.gameObject.activeSelf == calibratingNow) camGoCalibrate.gameObject.SetActive(!calibratingNow);
            }

            var pills = new List<CameraIndex.Pill>();
            camPillItems.Clear();
            int goneItem = camItems.FindIndex(x => x.Kind == CamItemKind.Gone);
            for (int i = 0; i < camItems.Count; i++)
            {
                var item = camItems[i];
                if (item.Kind == CamItemKind.Camera)
                {
                    var e = item.Entry;
                    var (dot, word) = CamPillState(e);
                    pills.Add(new CameraIndex.Pill { Name = e.Name, State = word, Dot = dot, New = e.New,
                        Look = seen.Contains(i) ? CameraIndex.Look.InView : CameraIndex.Look.OutOfView });
                    camPillItems.Add(i);
                }
                else if (item.Kind == CamItemKind.Headset)
                {
                    bool linked = HeadsetLinkStatus.HasLink && !LinkNeedsCheck;
                    pills.Add(new CameraIndex.Pill { Name = "Headset", State = linked ? "Linked" : "Not linked", Dot = linked ? UiTone.Safe : UiTone.Caution,
                        Look = seen.Contains(i) ? CameraIndex.Look.InView : CameraIndex.Look.OutOfView });
                    camPillItems.Add(i);
                }
            }
            foreach (var e in roster.NotConnected)
            {
                pills.Add(new CameraIndex.Pill { Name = e.Name, State = "Not connected", Dot = UiTone.Resting, Look = CameraIndex.Look.NotConnected });
                camPillItems.Add(goneItem);
            }
            camIndex.Set(pills);
            if (!SameCamFeed(feed)) camFeed = feed.ToArray();
        }

        // A camera's dot and word in the index
        (UiTone dot, string word) CamPillState(CameraRoster.Entry e)
        {
            if (e.Reconnecting) return (UiTone.Resting, "Reconnecting");
            if (e.Cam == null || !e.Live) return (UiTone.Resting, e.Kinect ? "No pictures" : "Not connected");
            bool? placed = PlacedNow(e.Cam, e.Kinect);
            return placed == false ? (UiTone.Caution, PlacingNow(e.Cam) ? PlacingWord : "Not placed") : placed == true ? (UiTone.Safe, "Placed") : (UiTone.Safe, "Live");
        }

        public const double PlacingSeconds = 90.0;
        public const string PlacingWord = "Placing…", PlacingFooter = "Being placed from the board";

        public static bool Placing(BoardResult r, CameraEntry cam, System.DateTime now)
        {
            if (r == null || cam == null || cam.IsKinect || (now - r.ReadAt).TotalSeconds > PlacingSeconds) return false;
            foreach (var name in r.PhonesToPlaceAgain())
            {
                string a = Plain(name);
                if (a.Length > 0 && (a == Plain(cam.name) || a == Plain(cam.Label) || a == Plain(cam.given) || a == Plain(UiCopy.DeviceName(cam.Label)))) return true;
            }
            return false;
        }

        bool PlacingNow(CameraEntry cam) => Placing(tablet != null && tablet.Hub != null ? tablet.Hub.BoardResult : null, cam, System.DateTime.Now);

        static void SetCamOutline(CamTile t, bool on)
        {
            if (t.OutlineOn == on) return;
            t.OutlineOn = on;
            t.Outline.gameObject.SetActive(on);
        }

        bool SameCamFeed(List<int> feed)
        {
            if (feed.Count != camFeed.Length) return false;
            for (int i = 0; i < feed.Count; i++) if (feed[i] != camFeed[i]) return false;
            return true;
        }

        static bool CamOff(CameraEntry c) => (c.state ?? "").ToLowerInvariant() == "disconnected";

        const string KinectSeenKey = "#kinect";

        static string CamKey(CameraEntry c) => string.IsNullOrEmpty(c.source) ? c.name ?? "" : c.source;

        // A camera's tile
        void FillCamTile(CamTile t, CameraRoster.Entry e, CameraServiceState state, IList<BoardView> boards, ViewsMessage views, float now, bool near)
        {
            var cam = e.Cam;
            string name = e.Kinect ? "Kinect" : e.Name;
            string camState = cam != null ? (cam.state ?? "").ToLowerInvariant() : "disconnected";
            bool off = camState == "disconnected";
            var board = cam != null && !off ? CamBoardFor(boards, e.Index, cam) : null;
            bool calibrating = wands != null && wands.Running;
            bool? placed = PlacedNow(cam, e.Kinect);
            var (word, tone) = e.Reconnecting ? ("Reconnecting", UiTone.Caution) : CamerasView.Chip(camState, board, calibrating, placed);
            bool placing = !e.Reconnecting && !off && placed == false && PlacingNow(cam);
            if (placing) (word, tone) = (PlacingWord, UiTone.Caution);
            SetCamText(t.Name, name);
            t.Chip.Set(word, tone);
            if (t.NewBadge.gameObject.activeSelf != e.New) t.NewBadge.gameObject.SetActive(e.New);
            if (e.New)
            {
                float nameW = Mathf.Min(t.Name.rectTransform.sizeDelta.x, Mathf.Ceil(TextWidth(t.Name, name)) + 2f);
                t.NewBadge.anchoredPosition = new Vector2(42f + nameW + 8f, -14f);
            }

            bool missing = true;
            Texture2D tex = null;
            if (cam != null && !off && tablet.Hub != null && near) tex = tablet.Hub.PictureOf(e.Index, out missing);
            if (near || off || cam == null) ShowCamPicture(t, tex);
            bool kept = !near && t.Picture.texture != null;
            string note = state == null ? "The camera service is not answering."
                : e.Reconnecting ? "Reconnecting…"
                : cam == null ? "The Kinect sends no pictures. Start the Kinect bridge."
                : off ? SensorStatus.KinectFix
                : tex != null || kept ? "" : TrainerTablet.CameraNote(camState, missing);
            LayCamNote(t, note, state == null || (e.Kinect && (cam == null || off)));
            if (cam == null || off || e.Reconnecting)
            {
                string key = cam != null ? CamKey(cam) : KinectSeenKey;
                float ago = camLastSeen.TryGetValue(key, out float seenAt) ? now - seenAt : -1f;
                LayCamFooter(t, CamerasView.LastSeen(ago), "");
                t.Detail.color = UiKit.Muted;
                return;
            }
            var phone = views != null ? views.PhoneFor(e.Index, cam.source) : null;
            string rate = CamerasView.Rate(camState, cam.fps, phone != null && !e.Kinect ? phone.delay_ms : -1f);
            string problem = calibrating ? CamerasView.Problem(board) : "";
            bool notPlaced = !calibrating && placed == false;
            LayCamFooter(t, rate, problem.Length > 0 ? problem : notPlaced ? (placing ? PlacingFooter : CamerasView.PlaceItWords) : CamerasView.Resolution(board, e.Kinect));
            var dc = notPlaced && problem.Length == 0 ? UiKit.Caution : UiKit.Muted;
            if (t.Detail.color != dc) t.Detail.color = dc;
        }

        internal static bool? PlacedNow(CameraEntry cam, bool kinect)
        {
            if (kinect || (cam != null && cam.IsKinect)) return KinectTwin.Active != null ? KinectTwin.Active.Placed : (bool?)null;
            if (cam == null || CameraStands.Active == null) return null;
            foreach (var s in CameraStands.Active.Stands)
                if (s != null && s.Place != null && SameCamera(s.Place, cam))
                    return s.Place.State == CameraPlace.Look.Placed && s.Place.HasPose;
            return false;
        }

        // How many of the cameras shown and sending pictures have a placement that holds
        static int PlacedCount(CameraServiceState state)
        {
            if (state == null || state.cams == null) return 0;
            int n = 0;
            foreach (var c in CamerasView.ShownCameras(state)) if (!CamOff(c) && PlacedNow(c, c.IsKinect) == true) n++;
            return n;
        }

        public static bool SameCamera(CameraPlace p, CameraEntry c)
        {
            if (p == null || c == null) return false;
            if (!string.IsNullOrEmpty(p.Source) && !string.IsNullOrEmpty(c.source) && string.Equals(p.Source, c.source, System.StringComparison.OrdinalIgnoreCase)) return true;
            string a = Plain(p.Name);
            return a.Length > 0 && (a == Plain(c.name) || a == Plain(c.Label) || a == Plain(c.given) || a == Plain(UiCopy.DeviceName(c.Label)));
        }

        static string Plain(string s)
        {
            var b = new System.Text.StringBuilder();
            foreach (char ch in s ?? "") if (char.IsLetterOrDigit(ch)) b.Append(char.ToLowerInvariant(ch));
            return b.ToString();
        }

        static BoardView CamBoardFor(IList<BoardView> boards, int index, CameraEntry cam)
        {
            if (boards == null) return null;
            BoardView found = null;
            foreach (var b in boards) if (b != null && b.N == index) { found = b; break; }
            if (found == null) found = SensorStatus.LiveFor(boards, cam.source, cam.name);
            if (found == null || (found.AgeSeconds >= 0f && found.AgeSeconds > SensorStatus.BoardViewFreshSeconds)) return null;
            return found;
        }

        void ShowCamPicture(CamTile t, Texture2D tex)
        {
            if (t.Picture.texture != tex) t.Picture.texture = tex;
            if (t.Picture.enabled != (tex != null)) t.Picture.enabled = tex != null;
            if (tex == null) return;
            var box = new Vector2(CamPicW, CamPicH);
            var size = CamerasView.FitPicture(tex.width / (float)Mathf.Max(1, tex.height), box, out Rect uv);
            if (t.Picture.uvRect != uv) t.Picture.uvRect = uv;
            UiKit.Place(t.Picture.rectTransform, (box - size) / 2f, size);
        }

        void LayCamNote(CamTile t, string note, bool services)
        {
            bool shown = note.Length > 0;
            if (t.Note.gameObject.activeSelf != shown) t.Note.gameObject.SetActive(shown);
            services &= shown;
            if (t.Services.gameObject.activeSelf != services) t.Services.gameObject.SetActive(services);
            if (!shown) return;
            SetCamText(t.Note, note);
            float w = CamPicW - 48f;
            float h = Mathf.Clamp(Mathf.Ceil(t.Note.GetPreferredValues(note, w, 0f).y) + 2f, 18f, 60f);
            float block = h + (services ? 8f + 34f : 0f), top = Mathf.Max(8f, (CamPicH - block) / 2f);
            UiKit.Place(t.Note.rectTransform, new Vector2(24f, top), new Vector2(w, h));
            if (services)
            {
                var b = (RectTransform)t.Services.transform;
                b.anchoredPosition = new Vector2((CamPicW - b.sizeDelta.x) / 2f, -(top + h + 8f));
            }
        }

        void LayCamFooter(CamTile t, string rate, string detail)
        {
            if (t.Rate.text == rate && t.Detail.text == detail) return;
            t.Rate.text = rate;
            t.Detail.text = detail;
            float rw = rate.Length > 0 ? Mathf.Min(CamPicW, Mathf.Ceil(TextWidth(t.Rate, rate)) + 2f) : 0f;
            UiKit.Place(t.Rate.rectTransform, new Vector2(CamPicX, CamFootTop), new Vector2(Mathf.Max(1f, rw), CamFootH));
            float dx = CamPicX + rw + (rw > 0f ? 12f : 0f);
            UiKit.Place(t.Detail.rectTransform, new Vector2(dx, CamFootTop), new Vector2(Mathf.Max(1f, CamPicX + CamPicW - dx), CamFootH));
        }

        // the note when a camera joins

        public const string JoinNotPlaced = "Not placed yet: Calibrate with the board in its picture.";
        const float JoinNoteW = 400f, JoinNoteH = 104f;
        RectTransform joinNote;
        TMP_Text joinTitle, joinLine;
        string joinClosedKey;

        public bool JoinNoteShown => joinNote != null && joinNote.gameObject.activeSelf;
        public string JoinNoteTitle => joinTitle != null ? joinTitle.text : "";

        public const float JoinRefreshSeconds = 10f;
        string joinRefreshedKey;

        void TickJoinNote()
        {
            if (root == null) return;
            var roster = CameraRoster.Now(tablet.Hub != null ? tablet.Hub.CameraState : null);
            var e = roster.LastJoined;
            if (e != null && e.Key != joinRefreshedKey)
            {
                joinRefreshedKey = e.Key;
                CameraStands.Active?.RefreshSoon(JoinRefreshSeconds);
            }
            bool show = e != null && roster.JoinNoteShowing(Time.unscaledTime) && e.Key != joinClosedKey;
            if (joinNote == null)
            {
                if (!show) return;
                joinNote = UiKit.Card(root, "Camera Joined", new Vector2(BodyLeft + BodyWidth - JoinNoteW, BodyTop + BodyHeight - JoinNoteH), new Vector2(JoinNoteW, JoinNoteH),
                    UiKit.Surface2, 12f, UiKit.Accent).rectTransform;
                MenuIcons.Draw(UiKit.Shapes(joinNote, "Icon", new Vector2(16f, 16f), new Vector2(16f, 16f)), "phone", UiKit.Accent);
                joinTitle = UiKit.OneLine(joinNote, "Title", "", new Vector2(42f, 12f), new Vector2(JoinNoteW - 58f, 22f), 14f, UiKit.Text, true);
                joinLine = UiKit.OneLine(joinNote, "Line", JoinNotPlaced, new Vector2(42f, 36f), new Vector2(JoinNoteW - 58f, 18f), 12f, Text2);
                var show2 = UiKit.Button(joinNote, "Show", "Show", new Vector2(42f, JoinNoteH - 14f - 32f), new Vector2(80f, 32f), UiVariant.Secondary, ShowJoined, 13f, 8f);
                float sw = FitButton(show2);
                var close = UiKit.Button(joinNote, "Close", "Close", new Vector2(42f + sw + 8f, JoinNoteH - 14f - 32f), new Vector2(80f, 32f), UiVariant.Link, () =>
                {
                    if (CameraRoster.Shared.LastJoined != null) joinClosedKey = CameraRoster.Shared.LastJoined.Key;
                }, 13f, 8f);
                FitButton(close);
            }
            if (joinNote.gameObject.activeSelf != show) joinNote.gameObject.SetActive(show);
            if (!show) return;
            if (joinNote.GetSiblingIndex() != joinNote.parent.childCount - 1) joinNote.SetAsLastSibling();
            SetCamText(joinTitle, e.Name + " joined");
            bool placed = PlacedNow(e.Cam, false) == true;
            SetCamText(joinLine, placed ? "Placed: it keeps its place from before." : JoinNotPlaced);
        }

        void ShowJoined()
        {
            var e = CameraRoster.Shared.LastJoined;
            if (e == null) return;
            joinClosedKey = e.Key;
            camRevealKey = e.Key;
            Open(Section.Cameras);
            OpenTab(TabOf(Section.Cameras, "Pictures"));
            camPicturesAt = 0f;
        }

        // Body views

        // One of the six views
        sealed class BvTile
        {
            public string Key;
            public RectTransform Root;
            public TMP_Text Name, Note;
            public UiShapes Figure;
            public Vector2 Size;
        }

        static readonly (string name, float yaw, float pitch)[] BvModes = { ("Front", 0f, 0f), ("Side", -90f, 0f), ("Above", 0f, 90f), ("Turning", 0f, 15f) };

        static readonly (string key, string name, Color[] dots)[] BvDefs =
        {
            ("kinect", "Kinect only", new[] { UiKit.SourceKinect }),
            ("cameras", "Cameras only", new[] { UiKit.SourceCameras }),
            ("combined", "Combined", new[] { UiKit.SourceKinect, UiKit.SourceCameras }),
            ("cameras_vr", "Cameras + headset", new[] { UiKit.SourceCameras, UiKit.SourceHeadset }),
            ("combined_vr", "Combined + headset", new[] { UiKit.SourceKinect, UiKit.SourceCameras, UiKit.SourceHeadset }),
            ("all", "All three", new[] { UiKit.SourceKinect, UiKit.SourceCameras, UiKit.SourceCombined }),
        };

        const float BvCardW = 320f, BvLeftW = BodyWidth - 16f - BvCardW, BvSwitchH = 36f, BvGridTop = BvSwitchH + 14f, BvKeyH = 16f;
        const float BvTileW = (BvLeftW - 32f) / 3f, BvTileH = (BodyHeight - BvGridTop - 14f - BvKeyH - 16f) / 2f;
        const float BvDrawTop = 32f, BvDrawH = BvTileH - BvDrawTop - 12f - 12f - 6f;
        const float BvRowH = 52f, BvRowGap = 8f;

        readonly List<BvTile> bvTiles = new List<BvTile>();
        readonly List<Button> bvModeButtons = new List<Button>();
        readonly List<Button> bvChoiceRows = new List<Button>();
        readonly List<UiShapes> bvRadios = new List<UiShapes>();
        readonly Vector3[] bvLevel = new Vector3[KJ.Count];
        readonly Vector2[] bvPoints = new Vector2[KJ.Count];
        readonly List<Vector2> bvRing = new List<Vector2>();
        RectTransform bvOverlay;
        TMP_Text bvOverlayLine, bvStandIn;
        Button bvServices;
        ViewsMessage bvDrawnViews;
        bool bvDrawn;
        int bvMode, bvChoice = -1;
        float bvYaw, bvPitch, bvDrawnYaw = float.NaN, bvDrawnPitch = float.NaN, bvNotesAt;

        void BuildBvView(RectTransform view)
        {
            BuildBvSwitch(view);
            var hint = UiKit.OneLine(view, "Hint", "Drag a view to turn it.", Vector2.zero, new Vector2(10f, BvSwitchH), 12f, UiKit.Muted, false, TextAlignmentOptions.MidlineRight);
            float hw = Mathf.Ceil(TextWidth(hint, hint.text)) + 2f;
            UiKit.Place(hint.rectTransform, new Vector2(BvLeftW - hw, 0f), new Vector2(hw, BvSwitchH));
            for (int i = 0; i < BvDefs.Length; i++) bvTiles.Add(BuildBvTile(view, i));
            BuildBvKey(view);
            BuildBvOverlay(view);
            BuildTrainerBodyCard(view);
            BvSetMode(0);
            bvChoice = TrainerBody.Current(BodySourceSettings.Load(BodySourceSettings.DefaultPath));
            MarkBodyChoice();
            DrawBvViews(null);
        }

        // Front, Side, Above and Turning
        void BuildBvSwitch(RectTransform view)
        {
            const float pad = 3f, partH = 30f;
            float total = 0f;
            for (int i = 0; i < BvModes.Length; i++)
            {
                int mode = i;
                var b = UiKit.Button(view, "View " + BvModes[i].name, BvModes[i].name, Vector2.zero, new Vector2(60f, partH), UiVariant.Switch, () => BvSetMode(mode), 13f, 8f);
                b.GetComponent<UiSkin>().Text.margin = new Vector4(14f, 0f, 14f, 0f);
                total += FitButton(b);
                bvModeButtons.Add(b);
            }
            var track = UiKit.Card(view, "View Switch", Vector2.zero, new Vector2(total + 2f * pad, partH + 2f * pad), UiKit.Surface2, 11f, UiKit.Line, 1f).rectTransform;
            float x = pad;
            foreach (var b in bvModeButtons)
            {
                b.transform.SetParent(track, false);
                var rt = (RectTransform)b.transform;
                rt.anchoredPosition = new Vector2(x, -pad);
                x += rt.sizeDelta.x;
            }
        }

        BvTile BuildBvTile(RectTransform view, int i)
        {
            var (key, name, dots) = BvDefs[i];
            var at = new Vector2(i % 3 * (BvTileW + 16f), BvGridTop + i / 3 * (BvTileH + 16f));
            var well = UiKit.Block(view, name, at, new Vector2(BvTileW, BvTileH), UiKit.Inset, 12f);
            well.raycastTarget = true;
            well.gameObject.AddComponent<DragArea>().Dragged = BvTurn;
            var t = new BvTile { Key = key, Root = well.rectTransform, Size = new Vector2(BvTileW - 24f, BvDrawH) };
            t.Name = UiKit.OneLine(t.Root, "Name", name, new Vector2(12f, 12f), new Vector2(BvTileW - 24f, 18f), 13f, UiKit.Text, true);
            var area = UiKit.Rect(t.Root, "Drawing", new Vector2(12f, BvDrawTop), t.Size);
            area.gameObject.AddComponent<RectMask2D>();
            t.Figure = UiKit.Shapes(area, "Figure", Vector2.zero, t.Size);
            t.Note = UiKit.OneLine(t.Root, "Note", "", new Vector2(12f, BvDrawTop + BvDrawH / 2f - 30f), new Vector2(BvTileW - 24f, 18f), 13f, UiKit.Muted,
                false, TextAlignmentOptions.Center);
            for (int c = 0; c < dots.Length; c++) UiKit.Circle(t.Root, "Source " + (c + 1), new Vector2(12f + c * 15f, BvTileH - 12f - 12f + 1.5f), 9f, dots[c]);
            return t;
        }

        // The key under the views, in the trainer's source colours
        void BuildBvKey(RectTransform view)
        {
            var items = new[] { ("Kinect", UiKit.SourceKinect), ("Cameras", UiKit.SourceCameras), ("Headset", UiKit.SourceHeadset), ("Combined", UiKit.SourceCombined) };
            float x = 0f, y = BodyHeight - BvKeyH;
            foreach (var (word, colour) in items)
            {
                UiKit.Circle(view, "Key " + word, new Vector2(x, y + (BvKeyH - 9f) / 2f), 9f, colour);
                var t = UiKit.OneLine(view, "Key Word " + word, word, new Vector2(x + 15f, y), new Vector2(10f, BvKeyH), 12f, Text2);
                float w = Mathf.Ceil(TextWidth(t, word)) + 2f;
                t.rectTransform.sizeDelta = new Vector2(w, BvKeyH);
                x += 15f + w + 18f;
            }
        }

        // One centred line over the views while none has a body
        void BuildBvOverlay(RectTransform view)
        {
            const float w = 440f;
            var back = UiKit.Block(view, "Views Note", Vector2.zero, new Vector2(w, 52f), new Color(UiKit.Backdrop.r, UiKit.Backdrop.g, UiKit.Backdrop.b, 0.92f), 14f);
            bvOverlay = back.rectTransform;
            bvOverlayLine = UiKit.OneLine(bvOverlay, "Line", "", new Vector2(16f, 16f), new Vector2(w - 32f, 20f), 14f, UiKit.Muted, false, TextAlignmentOptions.Center);
            bvServices = UiKit.Button(bvOverlay, "Open Services", "Open Services", Vector2.zero, new Vector2(140f, 34f), UiVariant.Link, OpenServicesFromCameras, 13f, 10f);
            float bw = FitButton(bvServices);
            ((RectTransform)bvServices.transform).anchoredPosition = new Vector2((w - bw) / 2f, -44f);
            bvOverlay.gameObject.SetActive(false);
        }

        // "Trainer body"
        void BuildTrainerBodyCard(RectTransform view)
        {
            float w = BvCardW - 36f;
            var card = UiKit.Card(view, "Trainer Body", new Vector2(BvLeftW + 16f, 0f), new Vector2(BvCardW, BodyHeight), UiKit.Surface, 16f).transform;
            UiKit.OneLine(card, "Title", "Trainer body", new Vector2(18f, 18f), new Vector2(w, 22f), 16f, UiKit.Text, true);
            const string about = "The body the trainer follows in the headset.";
            var line = UiKit.Paragraph(card, "Line", about, new Vector2(18f, 44f), new Vector2(w, 18f), 13f, UiKit.Muted);
            line.lineSpacing = 0f;
            float lineH = TextWidth(line, about) <= w - 2f ? 18f : 36f;
            line.rectTransform.sizeDelta = new Vector2(w, lineH);
            float y = 44f + lineH + 12f;
            for (int i = 0; i < TrainerBody.Choices.Length; i++)
            {
                int index = i;
                var b = UiKit.Button(card, "Body " + i, TrainerBody.Choices[i].Label, new Vector2(18f, y + i * (BvRowH + BvRowGap)), new Vector2(w, BvRowH), UiVariant.Row,
                    () => ChooseTrainerBody(index), 14f, 12f);
                var t = b.GetComponent<UiSkin>().Text;
                t.alignment = TextAlignmentOptions.Left;
                t.margin = new Vector4(44f, 0f, 14f, 0f);
                t.textWrappingMode = TextWrappingModes.Normal;
                t.overflowMode = TextOverflowModes.Overflow;
                t.lineSpacing = 0f;
                bvRadios.Add(UiKit.Shapes(b.transform, "Radio", new Vector2(14f, (BvRowH - 18f) / 2f), new Vector2(18f, 18f)));
                bvChoiceRows.Add(b);
            }
            y += TrainerBody.Choices.Length * (BvRowH + BvRowGap) - BvRowGap + 12f;
            bvStandIn = UiKit.Paragraph(card, "Kinect Stands In", "The Kinect stands in until the cameras find a body.", new Vector2(18f, y), new Vector2(w, 36f), 13f, UiKit.Caution);
            bvStandIn.lineSpacing = 0f;
            bvStandIn.gameObject.SetActive(false);
            UiKit.OneLine(card, "Remembered", "Remembered for every session.", new Vector2(18f, BodyHeight - 18f - 18f), new Vector2(w, 18f), 13f, UiKit.Muted);
        }

        void BvSetMode(int m)
        {
            bvMode = m;
            bvYaw = BvModes[m].yaw;
            bvPitch = BvModes[m].pitch;
            MarkBvModes();
        }

        // A drag turns all six views together
        void BvTurn(Vector2 delta)
        {
            bvMode = -1;
            bvYaw += delta.x * 0.4f;
            bvPitch = Mathf.Clamp(bvPitch - delta.y * 0.4f, -10f, 90f);
            MarkBvModes();
        }

        void MarkBvModes()
        {
            for (int i = 0; i < bvModeButtons.Count; i++) UiKit.SetVariant(bvModeButtons[i], i == bvMode ? UiVariant.SwitchOn : UiVariant.Switch);
        }

        void ChooseTrainerBody(int index)
        {
            if (!tablet.ChooseTrainerBody(index)) return;
            bvChoice = index;
            MarkBodyChoice();
            bvNotesAt = 0f;
        }

        // The chosen row in accent-soft with its accent border and filled ring, its label bold
        void MarkBodyChoice()
        {
            for (int i = 0; i < bvChoiceRows.Count; i++)
            {
                bool on = i == bvChoice;
                UiKit.SetVariant(bvChoiceRows[i], on ? UiVariant.Picked : UiVariant.Row);
                var t = bvChoiceRows[i].GetComponent<UiSkin>().Text;
                t.fontStyle = on ? FontStyles.Bold : FontStyles.Normal;
                UiKit.SemiBold(t);
                var g = bvRadios[i];
                g.Clear();
                g.Ring(new Vector2(9f, 9f), 8f, 2f, on ? UiKit.Accent : UiKit.LineStrong);
                if (on) g.Disc(new Vector2(9f, 9f), 4f, UiKit.Accent);
                g.Commit();
            }
        }

        void TickBvView(bool opened)
        {
            if (opened)
            {
                bvChoice = TrainerBody.Current(BodySourceSettings.Load(BodySourceSettings.DefaultPath));
                MarkBodyChoice();
                bvDrawn = false;
                bvNotesAt = 0f;
            }
            if (bvMode == 3) bvYaw = Mathf.Repeat(Time.unscaledTime * 30f, 360f);
            var views = ServiceViews;
            if (!bvDrawn || !ReferenceEquals(views, bvDrawnViews) || bvYaw != bvDrawnYaw || bvPitch != bvDrawnPitch) DrawBvViews(views);
            if (Time.unscaledTime < bvNotesAt) return;
            bvNotesAt = Time.unscaledTime + 0.25f;
            RefreshBvNotes(views);
        }

        static bool BvHasBody(ViewsMessage views, string key) =>
            views != null && (key == "all" ? views.Body("kinect") != null || views.Body("cameras") != null || views.Body("combined") != null : views.Body(key) != null);

        // The views say why they are empty
        void RefreshBvNotes(ViewsMessage views)
        {
            bool answering = tablet.Hub != null && tablet.Hub.ViewsAnswering;
            int shown = 0;
            foreach (var t in bvTiles) if (BvHasBody(views, t.Key)) shown++;
            bool none = shown == 0;
            foreach (var t in bvTiles)
            {
                string note = none || BvHasBody(views, t.Key) ? "" : "No body";
                SetCamText(t.Note, note);
            }
            if (bvOverlay.gameObject.activeSelf != none) bvOverlay.gameObject.SetActive(none);
            if (none)
            {
                string status = views != null ? views.status ?? "" : "";
                SetCamText(bvOverlayLine, !answering ? "The skeleton service is not running."
                    : status.Length == 0 || status == "Cameras placed." ? "Nobody seen." : UiCopy.Clean(status));
                if (bvServices.gameObject.activeSelf == answering) bvServices.gameObject.SetActive(!answering);
                float h = answering ? 52f : 92f;
                UiKit.Place(bvOverlay, new Vector2((BvLeftW - bvOverlay.sizeDelta.x) / 2f, BvGridTop + BvDrawTop + (BvDrawH - h) / 2f), new Vector2(bvOverlay.sizeDelta.x, h));
            }
            var flow = tablet.Flow;
            var learner = flow != null ? flow.Learner : null;
            bool standsIn = learner != null && bvChoice >= 0
                && CamerasView.KinectStandsIn(learner.Source == SkeletonView.SourceKind.Kinect, learner.UsingFusedBody, bvChoice);
            if (bvStandIn.gameObject.activeSelf != standsIn) bvStandIn.gameObject.SetActive(standsIn);
            if (standsIn)
            {
                var reader = SteamVrReader.Active;
                bool tracked = false;
                if (reader != null && reader.Answering && reader.Latest(out var r) && r.Devices != null)
                    tracked = r.Devices.ContainsKey("hmd") && r.Devices.ContainsKey("left") && r.Devices.ContainsKey("right");
                SetCamText(bvStandIn, CamerasView.StandInLine(bvChoice, answering, BvHasBody(views, "cameras"), tracked));
            }
        }

        void DrawBvViews(ViewsMessage views)
        {
            bvDrawn = true;
            bvDrawnViews = views;
            bvDrawnYaw = bvYaw;
            bvDrawnPitch = bvPitch;
            foreach (var t in bvTiles) DrawBvTile(t, views);
        }

        void DrawBvTile(BvTile t, ViewsMessage views)
        {
            var g = t.Figure;
            g.Clear();
            float scale = BvScale(t.Size);
            Vector2 o = BvAt(Vector3.zero, t.Size, scale);
            if (bvPitch < 60f) g.Line(o, BvAt(new Vector3(0f, 2.05f, 0f), t.Size, scale), 1f, Grid, false);
            float rx = 0.5f * scale, ry = rx * Mathf.Max(Mathf.Sin(bvPitch * Mathf.Deg2Rad), 0.17f);
            bvRing.Clear();
            for (int i = 0; i <= 48; i++)
            {
                float a = i * Mathf.PI * 2f / 48f;
                bvRing.Add(o + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry));
            }
            g.Polyline(bvRing, 1.5f, UiKit.Line);
            if (views != null)
            {
                if (t.Key == "all")
                {
                    var k = views.Body("kinect");
                    var c = views.Body("cameras");
                    var m = views.Body("combined");
                    var first = k ?? m ?? c;
                    if (first != null)
                    {
                        var frame = BvFrame(views, first);
                        if (k != null) BvFigure(g, t.Size, scale, frame, k, UiKit.SourceKinect);
                        if (c != null) BvFigure(g, t.Size, scale, frame, c, UiKit.SourceCameras);
                        if (m != null) BvFigure(g, t.Size, scale, frame, m, UiKit.SourceCombined);
                    }
                }
                else
                {
                    var b = views.Body(t.Key);
                    if (b != null)
                    {
                        Color? one = t.Key == "kinect" ? UiKit.SourceKinect : t.Key == "cameras" ? UiKit.SourceCameras : (Color?)null;
                        BvFigure(g, t.Size, scale, BvFrame(views, b), b, one);
                    }
                }
            }
            g.Commit();
        }

        BodyProjection.Frame BvFrame(ViewsMessage views, ViewBody b)
        {
            for (int k = 0; k < KJ.Count; k++) bvLevel[k] = b.Joint(k);
            return new BodyProjection.Frame(views.Floor, bvLevel, bvLevel[KJ.SpineBase]);
        }

        // Units a metre in a view's drawing area
        static float BvScale(Vector2 size) => Mathf.Min((size.y - 20f) / 2f, size.x / 1.3f);

        // Where a levelled point lands in a view's drawing area
        Vector2 BvAt(Vector3 level, Vector2 size, float scale)
        {
            Vector2 s = BodyProjection.Orbit(level, bvYaw, bvPitch);
            float floor = Mathf.Lerp(20f, size.y / 2f, Mathf.Clamp01(bvPitch / 90f));
            return new Vector2(size.x / 2f + s.x * scale, size.y - floor - s.y * scale);
        }

        // A stick figure
        void BvFigure(UiShapes g, Vector2 size, float scale, BodyProjection.Frame frame, ViewBody b, Color? one)
        {
            for (int k = 0; k < KJ.Count; k++) bvPoints[k] = BvAt(frame.Level(b.Joint(k)), size, scale);
            Color Of(int k) => BvFaded(one ?? BodyProjection.SourceColor(b.Source(k)));
            float headR = 0.1f * scale;
            for (int i = 0; i < KJ.Bones.Length; i += 2)
            {
                int a = KJ.Bones[i], c = KJ.Bones[i + 1];
                int child = KJ.Parent[a] == c ? a : c;
                Vector2 pa = bvPoints[a], pc = bvPoints[c];
                if (a == KJ.Head || c == KJ.Head)
                {
                    Vector2 head = a == KJ.Head ? pa : pc, neck = a == KJ.Head ? pc : pa;
                    float d = Vector2.Distance(head, neck);
                    if (d <= headR) continue;
                    pa = neck;
                    pc = head + (neck - head) * (headR / d);
                }
                g.Line(pa, pc, 3f, Of(child));
            }
            for (int k = 0; k < KJ.MainJoints; k++)
            {
                if (k == KJ.Head) continue;
                bool seen = b.q != null && k < b.q.Length && b.q[k] >= 2;
                g.Disc(bvPoints[k], seen ? 2.8f : 1.9f, Of(k));
            }
            g.Ring(bvPoints[KJ.Head], headR, 3f, Of(KJ.Head));
        }

        static Color BvFaded(Color c)
        {
            c.a = 0.92f;
            return c;
        }
    }
}
