using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The tablet's tracking pages, opened from Cameras and tracking on the home page
    public sealed partial class TrainerTablet
    {
        const int MaxParts = 6;
        // Camera pictures
        public const float PanelTileW = 288f, PanelTileH = 278f, PanelTileGap = 20f, PanelListTop = 176f, PanelIndexTop = 120f, PanelIndexH = 44f;
        public const float PanelListH = 2f * PanelTileH + PanelTileGap, PanelGutter = 32f;
        TileList picturesList;
        CameraIndex picturesIndex;
        readonly List<CameraRoster.Entry> pictureEntries = new List<CameraRoster.Entry>();
        int picturesHeadset = -1;
        public TileList PicturesList => picturesList;
        public CameraIndex PicturesIndex => picturesIndex;
        static readonly int[] NoPictures = new int[0];

        sealed class PartRow
        {
            public TrackingHub.PartStatus Status;
            public RectTransform Root;
            public TMP_Text Name, Line;
            public UiChip Chip;
            public Button Button;
            public float Height;
        }

        sealed class CameraTile
        {
            public RectTransform Root;
            public RawImage Picture;
            public LineGraphic Overlay;
            public TMP_Text Note, Name, Meta;
            public RectTransform Band;
        }

        sealed class BodyView
        {
            public string Key, Name;
            public RectTransform Rect;
            public LineGraphic Lines;
            public TMP_Text Note;
        }

        ViewsMessage drawnViews;
        float drawnYaw = float.NaN, drawnPitch = float.NaN;
        readonly Vector3[] levelPoints = new Vector3[KJ.Count];
        readonly Vector2[] viewPoints = new Vector2[KJ.Count];

        TrackingHub hub;
        readonly List<PartRow> partRows = new List<PartRow>();
        readonly List<CameraTile> tiles = new List<CameraTile>();
        readonly List<BodyView> bodyViews = new List<BodyView>();
        UiSegments viewModes, bodyChoice;
        TMP_Text trackingBody, trackingPhones, camerasNote, bodyViewsNote;
        Image bodyViewsNoteBack;
        int[] pictureIndices = NoPictures;
        int tileCount = -1, viewMode, trainerBody = -1;
        float yaw, pitch, trackingRefresh = float.NegativeInfinity;

        public TrackingHub Hub => hub;
        // The guided calibration's pages and the system check count as tracking pages too
        public static bool IsTrackingPage(Page p) => p == Page.Tracking || p == Page.Cameras || p == Page.BodyViews || p == Page.Calibration || p == Page.Feeds || IsGuidedPage(p);

        public static bool CamerasWanted(TrainingState state, bool recording, bool trackingPage) =>
            state != TrainingState.Menu || recording || trackingPage;

        static readonly (string name, float yaw, float pitch)[] Modes = { ("Front", 0f, 0f), ("Side", -90f, 0f), ("Above", 0f, 90f), ("Turning", 0f, 15f) };

        void BuildTracking()
        {
            hub = GetComponent<TrackingHub>();
            if (hub == null) hub = gameObject.AddComponent<TrackingHub>();
            BuildTrackingSetup();
            BuildCameras();
            BuildBodyViews();
            BuildCalibration();
            SetMode(0);
        }

        static TMP_Text Caption(Transform parent, string name, Vector2 at, Vector2 size, bool oneLine = false)
        {
            var t = oneLine ? UiKit.OneLine(parent, name, "", at, size, UiKit.SizeCaption, UiKit.Muted, false, TextAlignmentOptions.TopLeft)
                : UiKit.Paragraph(parent, name, "", at, size, UiKit.SizeCaption, UiKit.Muted);
            if (!oneLine) t.lineSpacing = 0f;
            return t;
        }

        void BuildTrackingSetup()
        {
            var rt = NewPage(Page.Tracking, "Cameras and tracking", menu != null ? "Back" : "Home", SetupHome, out _);
            int n = Mathf.Min(hub.Parts.Count, MaxParts);
            float pitch = SetupRowPitch(n), h = pitch - 8f;
            for (int i = 0; i < n; i++)
            {
                int index = i;
                var card = UiKit.Card(rt, "Part " + i, new Vector2(48f, 120f + i * pitch), new Vector2(904f, h), UiKit.Surface2, UiKit.RadiusButton);
                var row = new PartRow { Status = hub.Parts[i], Root = card.rectTransform, Height = h };
                float top = Mathf.Max(2f, (h - 64f) / 2f);
                row.Name = UiKit.OneLine(card.transform, "Name", hub.Parts[i].Part.name, new Vector2(24f, top), new Vector2(560f, 36f), UiKit.SizeButton, UiKit.Text, true);
                row.Line = UiKit.OneLine(card.transform, "State", "", new Vector2(24f, top + 38f), new Vector2(560f, 26f), UiKit.SizeCaption, UiKit.Muted);
                row.Chip = new UiChip(card.transform, "Chip", new Vector2(744f, (h - 40f) / 2f), 40f, true);
                row.Chip.Set("Stopped", UiTone.Resting);
                row.Button = UiKit.Button(card.transform, "Part Button " + i, "Start", new Vector2(760f, (h - 56f) / 2f), new Vector2(120f, 56f), UiVariant.Secondary, () => TogglePart(index), 26f);
                partRows.Add(row);
            }
            float y = 120f + n * pitch;
            const float gap = 8f, size = 26f;
            float x = 48f;
            Vector2 B(float w) { var at = new Vector2(x, y); x += w + gap; return at; }
            UiKit.Button(rt, "Start All", "Start all", B(132f), new Vector2(132f, 64f), UiVariant.Primary, () => hub.StartAll(), size);
            UiKit.Button(rt, "Stop All", "Stop all", B(132f), new Vector2(132f, 64f), UiVariant.QuietDanger, () => hub.StopAll(), size);
            UiKit.Button(rt, "Open Cameras", "Camera pictures", B(248f), new Vector2(248f, 64f), UiVariant.Secondary, () => Show(Page.Cameras), size);
            UiKit.Button(rt, "Open Body Views", "Body views", B(180f), new Vector2(180f, 64f), UiVariant.Secondary, () => Show(Page.BodyViews), size);
            UiKit.Button(rt, "Open Calibration", "Calibration", B(180f), new Vector2(180f, 64f), UiVariant.Secondary, () => Show(Page.Calibration), size);
            y += 64f + 12f;
            trackingBody = Caption(rt, "Trainer Body Line", new Vector2(48f, y), new Vector2(904f, 28f), true);
            trackingPhones = Caption(rt, "Phones Line", new Vector2(48f, y + 32f), new Vector2(904f, 28f), true);
            bool room = y + 60f <= 728f;
            trackingBody.gameObject.SetActive(room);
            trackingPhones.gameObject.SetActive(room);
        }

        public static float SetupRowPitch(int parts) =>
            parts <= 0 ? 88f : Mathf.Min(88f, Mathf.Floor((728f - 120f - 76f - 60f) / parts));

        void TogglePart(int index)
        {
            var p = hub.Parts[index];
            if (p.Answering || p.ProcessFound) hub.StopPart(p);
            else hub.StartPart(p);
        }

        void BuildCameras()
        {
            var rt = NewPage(Page.Cameras, "Camera pictures", "Back", () => Show(Page.Tracking), out _);
            camerasNote = UiKit.Paragraph(rt, "Note", "", new Vector2(48f, 340f), new Vector2(904f, 120f), 28f, UiKit.Muted, TextAlignmentOptions.Top);
            picturesIndex = new CameraIndex(rt, "Index", new Vector2(48f, PanelIndexTop), 904f, PanelIndexH, 19f, rt);
            picturesIndex.Pressed = i => { if (picturesList != null) picturesList.Reveal(i); };
            picturesList = TileList.Build(rt, "Pictures", new Vector2(48f, PanelListTop), new Vector2(904f, PanelListH),
                TileList.Geometry.Grid(3, new Vector2(PanelTileW, PanelTileH), PanelTileGap, PanelListH), 12f, 40f, PanelGutter);
        }

        CameraTile CameraTileAt(int i)
        {
            while (tiles.Count <= i) tiles.Add(BuildCameraTile(picturesList.Items, tiles.Count));
            return tiles[i];
        }

        CameraTile BuildCameraTile(RectTransform rt, int i)
        {
            {
                var tile = new CameraTile { Root = UiKit.Rect(rt, "Camera " + (i + 1), Vector2.zero, new Vector2(PanelTileW, PanelTileH)) };
                var well = tile.Root.gameObject.AddComponent<Image>();
                well.color = UiKit.Inset;
                well.raycastTarget = false;
                UiSprites.Round(well, UiKit.RadiusButton);
                tile.Root.gameObject.AddComponent<RectMask2D>();
                tile.Picture = UiKit.Rect(tile.Root, "Picture", Vector2.zero, new Vector2(10f, 10f)).gameObject.AddComponent<RawImage>();
                tile.Picture.raycastTarget = false;
                tile.Picture.color = Color.white;
                tile.Overlay = UiKit.Rect(tile.Picture.transform, "Skeleton", Vector2.zero, new Vector2(10f, 10f)).gameObject.AddComponent<LineGraphic>();
                UiKit.Fill(tile.Overlay.rectTransform);
                tile.Overlay.raycastTarget = false;
                tile.Note = UiKit.Paragraph(tile.Root, "Note", "", Vector2.zero, new Vector2(10f, 10f), UiKit.SizeLabel, UiKit.Muted, TextAlignmentOptions.Center);
                var band = UiKit.Rect(tile.Root, "Caption", Vector2.zero, new Vector2(10f, 72f));
                var bandImage = band.gameObject.AddComponent<Image>();
                bandImage.color = new Color(UiKit.Backdrop.r, UiKit.Backdrop.g, UiKit.Backdrop.b, 0.85f);
                bandImage.raycastTarget = false;
                tile.Band = band;
                tile.Name = UiKit.OneLine(band, "Name", "", new Vector2(16f, 8f), new Vector2(10f, 30f), 24f, UiKit.Text, true);
                tile.Meta = UiKit.OneLine(band, "Meta", "", new Vector2(16f, 38f), new Vector2(10f, 28f), UiKit.SizeCaption, UiKit.Muted);
                tile.Root.gameObject.SetActive(false);
                return tile;
            }
        }

        // One row of up to three tiles, as large as the page allows
        void LayoutTiles(int n)
        {
            if (n == tileCount) return;
            bool grid = n > 3, wasGrid = tileCount > 3;
            if (tileCount < 0 || grid != wasGrid || (!grid && n != tileCount))
            {
                if (grid) picturesList.Reshape(new Vector2(48f, PanelListTop), new Vector2(904f, PanelListH),
                    TileList.Geometry.Grid(3, new Vector2(PanelTileW, PanelTileH), PanelTileGap, PanelListH));
                else
                {
                    var one = UiCopy.CameraTile(0, Mathf.Max(1, n));
                    picturesList.Reshape(new Vector2(48f, one.y), new Vector2(904f, one.height),
                        TileList.Geometry.Grid(Mathf.Max(1, n), new Vector2(one.width, one.height), 16f, one.height));
                }
            }
            tileCount = n;
            picturesList.SetCount(n);
            if (picturesIndex.Root.gameObject.activeSelf != grid) picturesIndex.Root.gameObject.SetActive(grid);
            for (int i = 0; i < n; i++) CameraTileAt(i);
            for (int i = 0; i < tiles.Count; i++)
            {
                var t = tiles[i];
                bool on = i < n;
                t.Root.gameObject.SetActive(on);
                if (!on) continue;
                var at = picturesList.At(i);
                var r = new Rect(at.x, at.y, picturesList.Shape.Tile.x, picturesList.Shape.Tile.y);
                UiKit.Place(t.Root, new Vector2(r.x, r.y), new Vector2(r.width, r.height));
                var box = new Vector2(r.width - 16f, r.height - 16f);
                UiKit.Place(t.Note.rectTransform, new Vector2(8f, 8f), new Vector2(box.x, box.y - 72f));
                t.Note.alignment = TextAlignmentOptions.Center;
                UiKit.Place(t.Picture.rectTransform, new Vector2(8f, 8f), box);
                UiKit.Place(t.Band, new Vector2(0f, r.height - 72f), new Vector2(r.width, 72f));
                t.Name.rectTransform.sizeDelta = new Vector2(r.width - 32f, 30f);
                t.Meta.rectTransform.sizeDelta = new Vector2(r.width - 32f, 28f);
            }
        }

        void BuildBodyViews()
        {
            var rt = NewPage(Page.BodyViews, "Body views", "Back", () => Show(Page.Tracking), out _);
            var names = new string[Modes.Length];
            for (int i = 0; i < Modes.Length; i++) names[i] = Modes[i].name;
            viewModes = new UiSegments(rt, "View", new Vector2(48f, 120f), new Vector2(ViewControlWidth, 64f), names, names, SetMode);

            KeyRow(rt, 952f, 122f, ("Kinect", UiKit.SourceKinect), ("Cameras", UiKit.SourceCameras));
            KeyRow(rt, 952f, 154f, ("Headset and wands", UiKit.SourceHeadset), ("Combined", UiKit.SourceCombined));

            var defs = new[]
            {
                ("kinect", "Kinect only", "Kinect only", new[] { UiKit.SourceKinect }),
                ("cameras", "Cameras only", "Cameras only", new[] { UiKit.SourceCameras }),
                ("combined", "Combined", "Combined", new[] { UiKit.SourceKinect, UiKit.SourceCameras }),
                ("cameras_vr", "Cameras + headset", "Cameras + headset", new[] { UiKit.SourceCameras, UiKit.SourceHeadset }),
                ("combined_vr", "Combined + headset", "Combined + headset", new[] { UiKit.SourceKinect, UiKit.SourceCameras, UiKit.SourceHeadset }),
                ("all", "All three overlaid", "All three", new[] { UiKit.SourceKinect, UiKit.SourceCameras, UiKit.SourceCombined }),
            };
            for (int i = 0; i < defs.Length; i++)
            {
                var (k, full, shortName, colours) = defs[i];
                var view = new BodyView { Key = k, Name = full };
                view.Rect = UiKit.Rect(rt, full, new Vector2(48f + (i % 3) * 307f, 200f + (i / 3) * 196f), new Vector2(ViewW, ViewH));
                var well = view.Rect.gameObject.AddComponent<Image>();
                well.color = UiKit.Inset;
                UiSprites.Round(well, UiKit.RadiusButton);
                view.Rect.gameObject.AddComponent<RectMask2D>();
                view.Rect.gameObject.AddComponent<DragArea>().Dragged = Turn;
                var area = UiKit.Rect(view.Rect, full, new Vector2(0f, ViewTop), new Vector2(ViewW, DrawH));
                area.gameObject.AddComponent<RectMask2D>();
                view.Lines = UiKit.Rect(area, "Figure", Vector2.zero, new Vector2(ViewW, DrawH)).gameObject.AddComponent<LineGraphic>();
                UiKit.Fill(view.Lines.rectTransform);
                view.Lines.raycastTarget = true;
                view.Lines.gameObject.AddComponent<DragArea>().Dragged = Turn;
                UiKit.OneLine(view.Rect, "Name", shortName, new Vector2(12f, 8f), new Vector2(ViewW - 24f, 28f), UiKit.SizeCaption, UiKit.Text, true, TextAlignmentOptions.TopLeft);
                for (int c = 0; c < colours.Length; c++) UiKit.Circle(view.Rect, "Key " + c, new Vector2(14f + c * 20f, ViewH - 26f), 12f, colours[c]);
                view.Note = UiKit.Paragraph(view.Rect, "Note", "", new Vector2(16f, 60f), new Vector2(ViewW - 32f, 84f), UiKit.SizeCaption, UiKit.Muted, TextAlignmentOptions.Center);
                view.Note.lineSpacing = 0f;
                bodyViews.Add(view);
            }
            float gridTop = 200f;
            bodyViewsNoteBack = UiKit.Block(rt, "Views Note Back", new Vector2(176f, gridTop + ViewTop + DrawH / 2f - 32f), new Vector2(648f, 64f),
                new Color(UiKit.Backdrop.r, UiKit.Backdrop.g, UiKit.Backdrop.b, 0.92f), 32f);
            bodyViewsNote = UiKit.OneLine(bodyViewsNoteBack.transform, "Views Note", "", new Vector2(24f, 0f), new Vector2(600f, 64f), UiKit.SizeLabel, UiKit.Muted, false, TextAlignmentOptions.Center);
            bodyViewsNoteBack.gameObject.SetActive(false);
            UiKit.OneLine(rt, "Trainer Body Label", "Trainer body", new Vector2(48f, 588f), new Vector2(300f, 28f), UiKit.SizeCaption, UiKit.Muted);
            var hint = UiKit.OneLine(rt, "Hint", "Drag a view to turn it", new Vector2(600f, 588f), new Vector2(352f, 28f), UiKit.SizeCaption, UiKit.Muted, false, TextAlignmentOptions.MidlineRight);
            hint.alignment = TextAlignmentOptions.MidlineRight;
            var labels = new string[TrainerBody.Choices.Length];
            var buttonNames = new string[TrainerBody.Choices.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i] = TrainerBody.Choices[i].Label;
                buttonNames[i] = "Body " + i;
            }
            bodyChoice = new UiSegments(rt, "Trainer Body", new Vector2(48f, 624f), new Vector2(904f, 96f), labels, buttonNames, ChooseBody, UiKit.SizeCaption, true);
        }

        // Keys of the source colours on one line, ending at the right edge
        static void KeyRow(RectTransform parent, float right, float y, params (string word, Color colour)[] items)
        {
            float x = right;
            for (int i = items.Length - 1; i >= 0; i--)
            {
                var t = UiKit.OneLine(parent, "Key " + items[i].word, items[i].word, new Vector2(0f, y), new Vector2(300f, 28f), UiKit.SizeCaption, UiKit.Muted);
                float w = Mathf.Ceil(t.GetPreferredValues(items[i].word).x) + 2f;
                x -= w;
                UiKit.Place(t.rectTransform, new Vector2(x, y), new Vector2(w, 28f));
                x -= 8f + 12f;
                UiKit.Circle(parent, "Dot " + items[i].word, new Vector2(x, y + 8f), 12f, items[i].colour);
                x -= 20f;
            }
        }

        void SetMode(int m)
        {
            viewMode = m;
            yaw = Modes[m].yaw;
            pitch = Modes[m].pitch;
            viewModes?.Select(m);
        }

        void Turn(Vector2 delta)
        {
            viewModes?.Select(-1);
            viewMode = -1;
            yaw += delta.x * 0.4f;
            pitch = Mathf.Clamp(pitch - delta.y * 0.4f, -10f, 90f);
        }

        void ChooseBody(int index) => ChooseTrainerBody(index);

        // The trainer body chosen
        public bool ChooseTrainerBody(int index)
        {
            string path = BodySourceSettings.DefaultPath;
            var s = BodySourceSettings.Load(path);
            TrainerBody.Apply(s, index);
            if (!s.Save(path))
            {
                Debug.LogWarning("[XRE] Could not write " + path);
                return false;
            }
            trainerBody = index;
            flow.Learner?.ReloadLive();
            ShowChoice();
            return true;
        }

        void ShowChoice()
        {
            if (trainerBody < 0) trainerBody = TrainerBody.Current(BodySourceSettings.Load(BodySourceSettings.DefaultPath));
            bodyChoice.Select(trainerBody);
        }

        // A numbered step of the calibration page
        TMP_Text CalibrationStep(RectTransform rt, int number, string title, float y, float detailWidth, float detailHeight)
        {
            UiKit.Badge(rt, number.ToString(), new Vector2(48f, y + 4f));
            UiKit.OneLine(rt, title, title, new Vector2(104f, y), new Vector2(584f, 44f), UiKit.SizeBody, UiKit.Text, true);
            var detail = Caption(rt, title + " Detail", new Vector2(104f, y + 44f), new Vector2(detailWidth, detailHeight), detailHeight <= 40f);
            detail.maxVisibleLines = Mathf.Max(1, Mathf.FloorToInt(detailHeight / 27f));
            return detail;
        }

        void FillTracking(Page shown)
        {
            tileCount = -1;
            drawnViews = null;
            drawnYaw = float.NaN;
            if (shown == Page.BodyViews) { trainerBody = -1; ShowChoice(); }
        }

        void UpdateTracking()
        {
            if (hub == null) return;
            var page = SetupPage;
            bool menuShown = menu != null && menu.Visible;
            bool tracking = IsTrackingPage(page) || menuShown;
            hub.CamerasWanted = CamerasWanted(flow.State, flow.Editor != null && flow.Editor.Recording, IsTrackingPage(page) || (menu != null && menu.WantsCameras));
            hub.ViewsRate = page == Page.BodyViews ? 15f : page == Page.Cameras ? 10f : tracking ? 1f : 0f;
            hub.StateWanted = tracking;
            hub.PartsWanted = page == Page.Tracking || page == Page.Calibration || (menu != null && menu.Visible);
            hub.PictureIndices = page == Page.Cameras || page == Page.ShowMeHow ? pictureIndices : page == Page.Feeds ? feedIndices : NoPictures;
            hub.BoardPictures = page == Page.Feeds;
            if (menuShown && menu.CamerasFeed(out int[] menuPictures, out bool menuBoard, out float menuViews))
            {
                if (menuPictures != null) hub.PictureIndices = menuPictures;
                hub.BoardPictures = menuBoard;
                hub.BoardBanner = menu.Current == MainMenu.Section.Calibrate;
                hub.ViewsRate = Mathf.Max(hub.ViewsRate, menuViews);
            }
            else if (menu != null && menu.LaptopPictures(out int[] laptopPictures))
            {
                hub.PictureIndices = laptopPictures;
                hub.BoardPictures = false;
                hub.StateWanted = true;
            }
            if (!tracking) return;
            if (page == Page.BodyViews) DrawBodyViews();
            if (Time.unscaledTime - trackingRefresh < 0.1f) return;
            trackingRefresh = Time.unscaledTime;
            switch (page)
            {
                case Page.Tracking: RefreshSetup(); break;
                case Page.Cameras: RefreshCameras(); break;
                case Page.BodyViews: RefreshBodyNotes(); break;
                case Page.Calibration: RefreshCalibration(); break;
                case Page.Feeds: RefreshFeeds(); break;
            }
        }

        public static (string word, UiTone tone) PartChip(TrackingHub.PartState s) =>
            s == TrackingHub.PartState.Running ? ("Running", UiTone.Safe)
            : s == TrackingHub.PartState.Starting ? ("Starting", UiTone.Caution)
            : s == TrackingHub.PartState.Stopping ? ("Stopping", UiTone.Caution)
            : s == TrackingHub.PartState.NotAnswering ? ("Not answering", UiTone.High)
            : ("Stopped", UiTone.Resting);

        void RefreshSetup()
        {
            var views = hub.ViewsAnswering ? hub.Views : null;
            var cams = hub.CameraState;
            foreach (var row in partRows)
            {
                var state = row.Status.State;
                var (word, tone) = PartChip(state);
                row.Chip.Set(word, tone);
                string detail = state == TrackingHub.PartState.Running ? Detail(row.Status.Part.key, views, cams)
                    : state == TrackingHub.PartState.Starting ? "Loading, this can take up to a minute."
                    : state == TrackingHub.PartState.NotAnswering ? "Its window is open but it does not answer."
                    : "";
                row.Line.text = detail;
                // Without a detail line the name sits in the middle of the row
                UiKit.Place(row.Name.rectTransform, new Vector2(24f, detail.Length > 0 ? Mathf.Max(2f, (row.Height - 64f) / 2f) : (row.Height - 36f) / 2f), new Vector2(560f, 36f));
                bool on = row.Status.Answering || row.Status.ProcessFound;
                UiKit.SetLabel(row.Button, on ? "Stop" : "Start");
                row.Button.interactable = !row.Status.Busy && TrackingHub.AllowProcesses;
            }
            if (trainerBody < 0) trainerBody = TrainerBody.Current(BodySourceSettings.Load(BodySourceSettings.DefaultPath));
            var learner = flow.Learner;
            bool kinectChoice = trainerBody == TrainerBody.Choices.Length - 1;
            bool waiting = learner != null && learner.Source == SkeletonView.SourceKind.Kinect && !learner.UsingFusedBody && !kinectChoice;
            SetText(trackingBody, TrainerBodyLine(TrainerBody.Choices[trainerBody].Label, waiting));
            string m = UiCopy.Clean(hub.Message);
            string ar = IteScene.Current == IteScene.Kind.AR && ArScene.Instance != null ? UiCopy.Clean(ArScene.Instance.Status) : "";
            SetText(trackingPhones, m.Length > 0 ? m : ar.Length > 0 ? ar : PhonesLine(cams != null && cams.HasLease, cams != null && cams.wanted, cams?.phone_url));
        }

        static void SetText(TMP_Text t, string s)
        {
            s = UiCopy.ServicesPlace(s);
            if (t.text != s) t.text = s;
        }

        // The tracking page's first caption
        public static string TrainerBodyLine(string label, bool usingKinectMeanwhile) =>
            "Trainer body: " + label + (usingKinectMeanwhile ? ". The Kinect stands in for now." : ".");

        // The second caption
        public static string PhonesLine(bool lease, bool wanted, string url)
        {
            bool hasUrl = !string.IsNullOrEmpty(url);
            if (!lease) return hasUrl ? "Phones join at " + url : "";
            string state = wanted ? "Phone cameras on" : "Phone cameras on standby";
            return hasUrl ? state + " · join at " + url : state;
        }

        // The headset line with the devices named for people
        static string Devices(string vr)
        {
            int at = vr.IndexOf("tracking ", System.StringComparison.Ordinal);
            if (at < 0) return vr;
            string tail = vr.Substring(at + 9).TrimEnd('.', ' ');
            var names = new List<string>();
            foreach (var d in tail.Split(','))
            {
                string t = d.Trim();
                names.Add(t == "hmd" ? "headset" : t == "left" ? "left wand" : t == "right" ? "right wand" : t);
            }
            return vr.Substring(0, at) + "tracking " + string.Join(", ", names) + ".";
        }

        public static string HeadsetStep(string vr, bool readerRunning)
        {
            string line = UiCopy.HeadsetLine(Devices(vr ?? ""));
            return line;
        }

        bool ReaderRunning
        {
            get
            {
                var p = hub != null ? hub.PartFor("devices") : null;
                return p != null && p.Answering;
            }
        }

        // What a running service reports, for the main menu's Services view
        public static string PartDetail(string key, ViewsMessage views, CameraServiceState cams) => Detail(key, views, cams);

        static string Detail(string key, ViewsMessage views, CameraServiceState cams)
        {
            switch (key)
            {
                case "cameras":
                    if (cams == null) return "";
                    int live = 0;
                    foreach (var c in cams.cams) if (c.state != "disconnected" && c.state != "standby" && c.fps > 0f) live++;
                    return live == 1 ? "1 camera sending" : $"{live} cameras sending";
                case "skeletons":
                    return views != null && views.status.Length > 0 ? UiCopy.Clean(views.status) : "";
                case "devices":
                    if (views == null || views.vr.Length == 0) return "";
                    return HeadsetStep(views.vr, true);
                case "speech":
                    var speech = Narrator.Settings ?? SpeechSettings.Load(SpeechSettings.DefaultPath);
                    return speech.UseKokoro ? "Voice " + speech.VoiceName + ", speed " + speech.speed.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture) : "Set to the Windows voice in speech.json";
                default:
                    return "";
            }
        }

        void RefreshCameras()
        {
            var cams = hub.CameraState;
            var views = hub.ViewsAnswering ? hub.Views : null;
            pictureEntries.Clear();
            foreach (var e in CameraRoster.Now(cams).Live) if (e.Cam != null && e.Live) pictureEntries.Add(e);
            bool quest = MainMenu.Quest;
            picturesHeadset = quest ? Mathf.Min(1, pictureEntries.Count) : -1;
            int n = pictureEntries.Count + (quest ? 1 : 0);
            LayoutTiles(n);
            SetText(camerasNote, cams == null ? "The camera service is not running. Start it on the Cameras and tracking page."
                : n == 0 ? "No camera is connected yet." + (cams.phone_url.Length > 0 ? $"\nPhones join at {cams.phone_url}" : "") : "");
            if (cams == null && !quest) { pictureIndices = NoPictures; return; }
            var near = new HashSet<int>(picturesList.InView(1));
            var seen = new HashSet<int>(picturesList.InView(0));
            var wanted = new List<int>();
            var pills = new List<CameraIndex.Pill>();
            for (int i = 0; i < n; i++)
            {
                var tile = tiles[i];
                var look = seen.Contains(i) ? CameraIndex.Look.InView : CameraIndex.Look.OutOfView;
                if (i == picturesHeadset)
                {
                    bool linked = HeadsetLinkStatus.HasLink;
                    if (near.Contains(i)) QuestSetup.WantCamera(MainMenu.CameraWantSeconds);
                    var htex = HeadsetLinkStatus.CameraPicture;
                    ShowPicture(tile, htex);
                    tile.Note.text = htex != null ? "" : "No picture from the headset";
                    DrawOnPicture(tile, null);
                    tile.Name.text = "Headset";
                    SetText(tile.Meta, linked ? "Linked · live while worn" : "Not linked: look at the board");
                    pills.Add(new CameraIndex.Pill { Name = "Headset", State = linked ? "Linked" : "Not linked", Dot = linked ? UiTone.Safe : UiTone.Caution, Look = look });
                    continue;
                }
                var e = pictureEntries[picturesHeadset >= 0 && i > picturesHeadset ? i - 1 : i];
                int index = e.Index;
                var cam = e.Cam;
                tile.Name.text = e.Kinect ? "Kinect" : e.Name;
                SetText(tile.Meta, CameraMeta(cam.state, cam.fps));
                bool? placed = MainMenu.PlacedNow(cam, e.Kinect);
                pills.Add(new CameraIndex.Pill { Name = e.Kinect ? "Kinect" : e.Name, State = placed == false ? "Not placed" : "Placed", Dot = placed == false ? UiTone.Caution : UiTone.Safe,
                    Look = look, New = e.New });
                if (!near.Contains(i)) continue;
                wanted.Add(index);
                var tex = hub.PictureOf(index, out bool missing);
                var phone = views?.PhoneFor(index, cam.source);
                ShowPicture(tile, tex);
                tile.Note.text = tex != null ? "" : CameraNote(cam.state, missing);
                DrawOnPicture(tile, tex != null ? phone : null);
            }
            picturesIndex.Set(pills);
            wanted.Sort();
            pictureIndices = wanted.ToArray();
        }

        static void ShowPicture(CameraTile tile, Texture tex)
        {
            tile.Picture.texture = tex;
            tile.Picture.enabled = tex != null;
            if (tex == null) return;
            var root = tile.Root.sizeDelta;
            var box = new Vector2(root.x - 16f, root.y - 16f);
            Vector2 size = BodyProjection.Fit(box, tex.width / (float)Mathf.Max(1, tex.height));
            tile.Picture.rectTransform.sizeDelta = size;
            tile.Picture.rectTransform.anchoredPosition = new Vector2(8f + (box.x - size.x) / 2f, -(8f + (box.y - size.y) / 2f));
        }

        // The model's 2D joints over the camera's picture
        static void DrawOnPicture(CameraTile tile, ViewPhone phone)
        {
            var g = tile.Overlay;
            g.Clear();
            if (phone != null && phone.HasJoints)
            {
                Vector2 size = tile.Picture.rectTransform.sizeDelta;
                Vector2 At(int k) => BodyProjection.OnPicture(phone.uv[2 * k], phone.uv[2 * k + 1], size);
                for (int b = 0; b < KJ.Bones.Length; b += 2)
                {
                    int i = KJ.Bones[b], j = KJ.Bones[b + 1];
                    if (phone.Visible(i) && phone.Visible(j)) g.Line(At(i), At(j), 4f, BodyProjection.CamerasColor);
                }
                for (int k = 0; k < KJ.MainJoints; k++)
                    if (phone.Visible(k)) g.Point(At(k), k == KJ.Head ? 7f : 5f, BodyProjection.CamerasColor);
            }
            g.Commit();
        }

        public static string CameraNote(string state, bool missing) =>
            state == "disconnected" ? "Not connected"
            : state == "standby" ? "Standby: resting until a test starts"
            : state == "asking" ? "Waiting for Allow on the phone"
            : state == "starting" ? "The camera is starting"
            : missing ? "No picture yet" : "Waiting for a picture";

        static string CaptionState(string state) =>
            state == "disconnected" ? "Not connected" : state == "standby" ? "Standby" : state == "asking" ? "Waiting for Allow on the phone"
            : state == "starting" ? "Starting" : null;

        // One short line under a picture
        public static string CameraMeta(string state, float fps)
        {
            string waiting = CaptionState(state);
            if (waiting != null) return waiting;
            int n = Mathf.RoundToInt(fps);
            return n == 1 ? "1 frame a second" : $"{n} frames a second";
        }

        void RefreshBodyNotes()
        {
            bool answering = hub.ViewsAnswering;
            var views = answering ? hub.Views : null;
            string idle = !answering ? "The skeleton service is not running."
                : views == null || views.status.Length == 0 || views.status == "Cameras placed." ? "Nobody seen." : UiCopy.Clean(views.status);
            int shown = 0;
            foreach (var v in bodyViews)
                if (views != null && (v.Key == "all" ? views.Body("kinect") != null || views.Body("cameras") != null || views.Body("combined") != null : views.Body(v.Key) != null))
                    shown++;
            bool none = shown == 0;
            if (bodyViewsNoteBack.gameObject.activeSelf != none) bodyViewsNoteBack.gameObject.SetActive(none);
            if (none) bodyViewsNote.text = idle;
            foreach (var v in bodyViews)
            {
                bool has = views != null && (v.Key == "all" ? views.Body("kinect") != null || views.Body("cameras") != null || views.Body("combined") != null : views.Body(v.Key) != null);
                v.Note.text = has || none ? "" : "No body";
            }
        }

        void DrawBodyViews()
        {
            if (viewMode == 3) yaw = Mathf.Repeat(Time.unscaledTime * 30f, 360f);
            var views = hub.ViewsAnswering ? hub.Views : null;
            if (ReferenceEquals(views, drawnViews) && yaw == drawnYaw && pitch == drawnPitch) return;
            drawnViews = views;
            drawnYaw = yaw;
            drawnPitch = pitch;
            foreach (var v in bodyViews)
            {
                var g = v.Lines;
                g.Clear();
                if (views != null)
                {
                    if (v.Key == "all")
                    {
                        var k = views.Body("kinect");
                        var c = views.Body("cameras");
                        var o = views.Body("combined");
                        var first = k ?? o ?? c;
                        if (first != null)
                        {
                            var frame = FrameOf(views, first);
                            DrawFloor(g);
                            if (k != null) DrawFigure(g, frame, k, BodyProjection.KinectColor, Dots.Kinect, 2.5f, 3.5f);
                            if (c != null) DrawFigure(g, frame, c, BodyProjection.CamerasColor, Dots.Cameras, 2.5f, 3.5f);
                            if (o != null) DrawFigure(g, frame, o, BodyProjection.CombinedColor, Dots.Combined, 2.5f, 3.5f);
                        }
                    }
                    else
                    {
                        var b = views.Body(v.Key);
                        if (b != null)
                        {
                            var frame = FrameOf(views, b);
                            DrawFloor(g);
                            var dots = v.Key == "kinect" ? Dots.Kinect : v.Key == "cameras" ? Dots.Cameras : Dots.Source;
                            DrawFigure(g, frame, b, BodyProjection.BoneColor, dots, 3f, 4.5f);
                        }
                    }
                }
                g.Commit();
            }
        }

        enum Dots { Kinect, Cameras, Combined, Source }

        BodyProjection.Frame FrameOf(ViewsMessage views, ViewBody b)
        {
            for (int k = 0; k < KJ.Count; k++) levelPoints[k] = b.Joint(k);
            return new BodyProjection.Frame(views.Floor, levelPoints, levelPoints[KJ.SpineBase]);
        }

        // A body view
        const float ViewW = 290f, ViewH = 180f, ViewTop = 44f, DrawH = ViewH - ViewTop, ViewScale = 58f, ViewControlWidth = 504f;

        // Where a levelled point lands in a view's drawing area
        public static Vector2 ToView(Vector3 level, float yawDeg, float pitchDeg)
        {
            Vector2 s = BodyProjection.Orbit(level, yawDeg, pitchDeg);
            float floorY = Mathf.Lerp(18f, DrawH / 2f, Mathf.Clamp01(pitchDeg / 90f));
            return new Vector2(ViewW / 2f + s.x * ViewScale, floorY + s.y * ViewScale);
        }

        // The size of the area the figure is drawn in
        public static Vector2 ViewDrawingSize => new Vector2(ViewW, DrawH);

        Vector2 ToView(Vector3 level) => ToView(level, yaw, pitch);

        void DrawFloor(LineGraphic g)
        {
            for (int i = -2; i <= 2; i++)
            {
                float a = i * 0.5f;
                g.Line(ToView(new Vector3(a, 0f, -1f)), ToView(new Vector3(a, 0f, 1f)), 2f, BodyProjection.FloorColor);
                g.Line(ToView(new Vector3(-1f, 0f, a)), ToView(new Vector3(1f, 0f, a)), 2f, BodyProjection.FloorColor);
            }
        }

        void DrawFigure(LineGraphic g, BodyProjection.Frame frame, ViewBody b, Color bone, Dots dots, float width, float radius)
        {
            var at = viewPoints;
            for (int k = 0; k < KJ.Count; k++) at[k] = ToView(frame.Level(b.Joint(k)));
            for (int i = 0; i < KJ.Bones.Length; i += 2) g.Line(at[KJ.Bones[i]], at[KJ.Bones[i + 1]], width, bone);
            for (int k = 0; k < KJ.MainJoints; k++)
            {
                Color c = dots == Dots.Kinect ? BodyProjection.KinectColor : dots == Dots.Cameras ? BodyProjection.CamerasColor
                    : dots == Dots.Combined ? BodyProjection.CombinedColor : BodyProjection.SourceColor(b.Source(k));
                bool seen = b.q != null && k < b.q.Length && b.q[k] >= 2;
                g.Point(at[k], (seen ? radius : radius * 0.65f) * (k == KJ.Head ? 1.4f : 1f), c);
            }
        }

        // The board step in two lines
        public static string BoardLine(string status, BoardResult result)
        {
            if (result == null && string.IsNullOrEmpty(status)) return "Lay the board flat where every camera sees all of it, then read it.";
            var cams = new List<string>();
            if (result != null)
                foreach (var c in result.cameras)
                {
                    string name = UiCopy.DeviceName(c.name);
                    if (!c.Seen) { cams.Add(name + " did not see it"); continue; }
                    string s = $"{name} {c.height_m:0.00} m";
                    if (c.place_again)
                        s += UiKit.Tinted(BoardResult.IsKinect(c) || result.KinectFound ? " placed again" : " moved, placement kept", UiKit.Caution);
                    cams.Add(s);
                }
            string first = UiCopy.Clean(status ?? "");
            return cams.Count == 0 ? first : (first.Length > 0 ? first + "\n" : "") + string.Join(" · ", cams);
        }
    }
}
