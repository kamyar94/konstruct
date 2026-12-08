using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // Camera feeds during calibration
    public sealed partial class TrainerTablet
    {
        const float FeedW = 288f, FeedPictureH = 216f, FeedTop = 112f, FeedPitchX = 308f, FeedPitchY = 300f, FeedStripPictureH = 162f, FeedStripTop = 504f;
        TileList feedsList;
        CameraIndex feedsIndex;
        readonly List<CameraRoster.Entry> feedEntries = new List<CameraRoster.Entry>();
        public TileList FeedsList => feedsList;

        sealed class FeedTile
        {
            public RectTransform Root;
            public RawImage Picture;
            public TMP_Text Name, Caption, Fix;
            public int Version = -1;
        }

        readonly List<FeedTile> feedTiles = new List<FeedTile>();
        int[] feedIndices = NoPictures;
        RectTransform headsetTile;
        RawImage headsetPicture;
        TMP_Text headsetLine;
        Texture2D headsetTexture;
        int headsetVersion = -1;
        bool headsetLayout;
        Page feedsBack = Page.Calibration;
        TMP_Text feedsNote;

        public int FeedsShown { get; private set; }

        void BuildFeeds()
        {
            var rt = NewPage(Page.Feeds, "Camera feeds", menu != null ? null : "Back", () => Show(feedsBack), out _);
            feedsPage = rt;
            feedsIndex = new CameraIndex(rt, "Index", new Vector2(48f, PanelIndexTop), 904f, PanelIndexH, 19f, rt);
            feedsIndex.Pressed = i => { if (feedsList != null) feedsList.Reveal(i); };
            feedsList = TileList.Build(rt, "Feeds", new Vector2(48f, PanelListTop), new Vector2(904f, PanelListH),
                TileList.Geometry.Grid(3, new Vector2(PanelTileW, PanelTileH), PanelTileGap, PanelListH), 12f, 40f, PanelGutter);
            BuildFeedsRest(rt);
        }

        RectTransform feedsPage;

        FeedTile FeedTileAt(int i)
        {
            while (feedTiles.Count <= i) feedTiles.Add(BuildFeedTile(feedsList.Items, feedTiles.Count));
            return feedTiles[i];
        }

        FeedTile BuildFeedTile(RectTransform rt, int i)
        {
            {
                var tile = new FeedTile();
                tile.Root = UiKit.Rect(rt, "Feed " + (i + 1), Vector2.zero, new Vector2(FeedW, PanelTileH));
                var frame = UiKit.Rect(tile.Root, "Picture Frame", Vector2.zero, new Vector2(FeedW, FeedPictureH));
                frame.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);
                tile.Picture = UiKit.Rect(frame, "Picture", Vector2.zero, new Vector2(FeedW, FeedPictureH)).gameObject.AddComponent<RawImage>();
                tile.Picture.raycastTarget = false;
                tile.Fix = UiKit.Paragraph(frame, "Fix", "", new Vector2(14f, 14f), new Vector2(FeedW - 28f, FeedPictureH - 28f), UiKit.SizeCaption, UiKit.Text,
                    TextAlignmentOptions.Center);
                tile.Fix.lineSpacing = 0f;
                tile.Fix.enableAutoSizing = true;
                tile.Fix.fontSizeMin = 16f;
                tile.Fix.fontSizeMax = UiKit.SizeCaption;
                tile.Fix.gameObject.SetActive(false);
                tile.Name = UiKit.OneLine(tile.Root, "Name", "", new Vector2(0f, FeedPictureH + 6f), new Vector2(FeedW, 30f), UiKit.SizeCaption, UiKit.Text, true);
                tile.Caption = UiKit.OneLine(tile.Root, "Caption", "", new Vector2(0f, FeedPictureH + 36f), new Vector2(FeedW, 28f), UiKit.SizeCaption, UiKit.Muted);
                tile.Root.gameObject.SetActive(false);
                LayFeedTile(tile, headsetLayout ? FeedStripPictureH : FeedPictureH);
                return tile;
            }
        }

        // A feed's picture and its two lines under it, for the grid or the strip
        static void LayFeedTile(FeedTile t, float pictureH)
        {
            t.Root.sizeDelta = new Vector2(FeedW, pictureH + 62f);
            UiKit.Place((RectTransform)t.Picture.transform.parent, Vector2.zero, new Vector2(FeedW, pictureH));
            UiKit.Place((RectTransform)t.Picture.transform, Vector2.zero, new Vector2(FeedW, pictureH));
            UiKit.Place(t.Name.rectTransform, new Vector2(0f, pictureH + 4f), new Vector2(FeedW, 30f));
            UiKit.Place(t.Caption.rectTransform, new Vector2(0f, pictureH + 33f), new Vector2(FeedW, 28f));
            t.Fix.rectTransform.sizeDelta = new Vector2(FeedW - 28f, pictureH - 28f);
        }

        void BuildFeedsRest(RectTransform rt)
        {
            feedsNote = UiKit.OneLine(rt, "Feeds Note", "", new Vector2(48f, 760f), new Vector2(904f, 30f), UiKit.SizeCaption, UiKit.Muted);
            headsetTile = UiKit.Rect(rt, "Headset View", new Vector2(48f, FeedTop), new Vector2(904f, 380f));
            var hFrame = UiKit.Rect(headsetTile, "Picture Frame", Vector2.zero, new Vector2(904f, 340f));
            hFrame.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);
            headsetPicture = UiKit.Rect(hFrame, "Picture", Vector2.zero, new Vector2(904f, 340f)).gameObject.AddComponent<RawImage>();
            headsetPicture.raycastTarget = false;
            headsetLine = UiKit.OneLine(headsetTile, "Line", "", new Vector2(0f, 346f), new Vector2(904f, 30f), UiKit.SizeCaption, UiKit.Muted);
            headsetTile.gameObject.SetActive(false);
        }

        // Opens the feeds, coming back to 'back'
        public void OpenFeeds(Page back)
        {
            feedsBack = back;
            Show(Page.Feeds);
        }

        void RefreshFeeds()
        {
            var state = hub.CameraState;
            feedEntries.Clear();
            foreach (var e in CameraRoster.Now(state).Live) if (e.Cam != null && e.Live) feedEntries.Add(e);
            int n = feedEntries.Count;
            FeedsShown = n;
            RefreshHeadsetView();
            feedsList.SetCount(n);
            if (feedsIndex.Root.gameObject.activeSelf == headsetLayout) feedsIndex.Root.gameObject.SetActive(!headsetLayout);
            var near = new HashSet<int>(feedsList.InView(1));
            var seen = new HashSet<int>(feedsList.InView(0));
            var want = new List<int>();
            var pills = new List<CameraIndex.Pill>();
            for (int i = 0; i < n; i++) FeedTileAt(i);
            for (int i = 0; i < feedTiles.Count; i++)
            {
                var tile = feedTiles[i];
                bool on = i < n;
                if (tile.Root.gameObject.activeSelf != on) tile.Root.gameObject.SetActive(on);
                if (!on) continue;
                var at = feedsList.At(i);
                tile.Root.anchoredPosition = new Vector2(at.x, -at.y);
                var entry = feedEntries[i];
                var cam = entry.Cam;
                string name = entry.Kinect ? "Kinect" : entry.Name;
                SetText(tile.Name, name);
                bool? placed = MainMenu.PlacedNow(cam, entry.Kinect);
                pills.Add(new CameraIndex.Pill { Name = name, State = placed == false ? "Not placed" : "Placed", Dot = placed == false ? UiTone.Caution : UiTone.Safe,
                    Look = seen.Contains(i) ? CameraIndex.Look.InView : CameraIndex.Look.OutOfView, New = entry.New });
                if (!near.Contains(i)) continue;
                want.Add(entry.Index);
                var texture = hub.PictureOf(entry.Index, out bool missing);
                if (texture != null && tile.Picture.texture != texture) tile.Picture.texture = texture;
                tile.Picture.color = missing || texture == null ? new Color(1f, 1f, 1f, 0.25f) : Color.white;
                SetText(tile.Caption, FeedCaption(cam.state, missing || texture == null));
                string fix = missing || texture == null ? UiCopy.Clean(cam.fix ?? "") : "";
                if (tile.Fix.gameObject.activeSelf != fix.Length > 0) tile.Fix.gameObject.SetActive(fix.Length > 0);
                if (fix.Length > 0) SetText(tile.Fix, fix);
            }
            if (!headsetLayout) feedsIndex.Set(pills);
            want.Sort();
            bool same = want.Count == feedIndices.Length;
            for (int i = 0; same && i < want.Count; i++) same = want[i] == feedIndices[i];
            if (!same) feedIndices = want.ToArray();
            SetText(feedsNote, n == 0 ? "The camera service is not answering: start it on the Cameras and tracking page."
                : "Each picture shows the board as that camera reads it: green codes, corners and its outline (red where it runs off).");
        }

        // The headset's view at the top while it runs
        void RefreshHeadsetView()
        {
            var view = calib != null ? calib.HeadsetView : null;
            bool on = view != null && view.Running;
            if (headsetTile.gameObject.activeSelf != on) headsetTile.gameObject.SetActive(on);
            if (on != headsetLayout)
            {
                headsetLayout = on;
                if (on)
                {
                    float stripW = 3f * FeedW + 2f * PanelTileGap;
                    feedsList.Reshape(new Vector2(48f, FeedStripTop), new Vector2(stripW, FeedStripPictureH + 62f),
                        TileList.Geometry.Strip(new Vector2(FeedW, FeedStripPictureH + 62f), PanelTileGap, stripW));
                    feedsList.EndButtons(FeedStripPictureH / 2f, 19f);
                }
                else feedsList.Reshape(new Vector2(48f, PanelListTop), new Vector2(904f, PanelListH),
                    TileList.Geometry.Grid(3, new Vector2(PanelTileW, PanelTileH), PanelTileGap, PanelListH));
                for (int i = 0; i < feedTiles.Count; i++) LayFeedTile(feedTiles[i], on ? FeedStripPictureH : FeedPictureH);
            }
            if (!on) return;
            byte[] jpg = view.Picture(out int ver);
            if (jpg != null && ver != headsetVersion)
            {
                headsetVersion = ver;
                if (headsetTexture == null) headsetTexture = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "Headset View", wrapMode = TextureWrapMode.Clamp };
                if (headsetTexture.LoadImage(jpg)) headsetPicture.texture = headsetTexture;
            }
            headsetPicture.color = jpg != null ? Color.white : new Color(1f, 1f, 1f, 0.25f);
            SetText(headsetLine, HeadsetView.Line(view.State, view.Message, jpg != null));
        }

        // A tile's line under its picture
        public static string FeedCaption(string state, bool missing)
        {
            if (!missing) return "Live";
            switch ((state ?? "").ToLowerInvariant())
            {
                case "disconnected": return "Not connected: open the camera page on it";
                case "standby": return "Resting: it wakes while this page is open";
                case "paused": return "Paused on the phone";
                default: return "No picture yet";
            }
        }
    }
}
