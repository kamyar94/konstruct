using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // Place object
    public sealed partial class MainMenu
    {
        public const string PlaceTab = "Place object", StartTab = "Start VR";
        public const float PlaceTileW = 306f, PlaceTileH = 230f, PlaceTileGap = 17f, PlacePicW = 286f, PlacePicH = 161f;
        public const float PlaceCardY = 246f, PlaceCardW = 468f, PlaceCardH = 420f, PlaceMapW = 440f, PlaceMapH = 312f, PlaceAskSeconds = 0.5f;
        // Place object's own layout
        public const float PlaceListW = 208f, PlaceRowW = 192f, PlaceRowH = 70f, PlaceRowGap = 6f, PlaceRowsTop = 50f;
        public const float PlaceTilesX = 224f, PlaceSmallTileW = 232f, PlaceSmallTileH = 192f, PlaceSmallTileGap = 16f, PlaceSmallPicW = 212f, PlaceSmallPicH = 119f;
        public const float PlaceLowY = 208f, PlaceLowW = 356f, PlaceLowH = 458f, PlaceSmallMapW = 328f, PlaceSmallMapH = 318f;
        public const int PlaceJointTimeout = 15;
        public const float PlaceJointRetrySeconds = 60f;

        sealed class PlaceFeed
        {
            public RectTransform Root;
            public RawImage Picture;
            public UiShapes Overlay, Glyph;
            public TextMeshProUGUI Name, Footer, Note;
            public MiniChip Chip;
            public RectTransform Frame;
            // The narrow tiles' state
            public UiShapes Dot;
            public float W, H, PicW, PicH;
            // The markers' number tags over the picture
            public readonly List<Image> TagBacks = new List<Image>();
            public readonly List<TextMeshProUGUI> Tags = new List<TextMeshProUGUI>();
        }

        sealed class PlaceRow
        {
            public TextMeshProUGUI Label;
            public MiniChip Chip;
        }

        // A row of the Objects list
        sealed class PlaceListRow
        {
            public Button Hit;
            public TextMeshProUGUI Name;
            public MiniChip Chip;
        }

        readonly List<PlaceFeed> placeFeeds = new List<PlaceFeed>();
        TileList placeStrip;
        readonly List<CameraRoster.Entry> placeEntries = new List<CameraRoster.Entry>();
        int placeHeadsetItem = -1;
        public TileList PlaceStrip => placeStrip;
        // The cameras "Seen by … of N" counts
        public int PlaceCamerasCounted { get; private set; }
        readonly List<PlaceRow> placeRows = new List<PlaceRow>();
        // A room from above in its card's inset
        sealed class RoomMap
        {
            public UiShapes Map;
            public float W, H;
            public readonly List<TextMeshProUGUI> Labels = new List<TextMeshProUGUI>();
            public readonly List<Image> Backs = new List<Image>();
            public readonly List<TextMeshProUGUI> Numbers = new List<TextMeshProUGUI>();
        }

        RoomMap placeRoom;
        readonly List<PlaceListRow> placeListRows = new List<PlaceListRow>();
        RectTransform placePanel, placeMapCard, placeListContent;
        UiShapes placeMap, placeArrow, placeCheck;
        TextMeshProUGUI placeHeadline, placeLine, placeFirst, placeSecond, placeLegendNow, placeMapLine, placeKeptCount;
        ObjectsMessage placePreviewObjects;
        string placeQuery = "";
        Button placeKeep, placeAgain, placeNext;
        bool placeButtonsNext;
        BoxPlacementView boxPlaceView, placeAnyView;
        readonly Dictionary<string, BoxPlacementView> placeViews = new Dictionary<string, BoxPlacementView>();
        bool placeAskJoint;
        string placeAskedId = "";
        float placeJointUntil;
        int placeTurn, placeOther;
        List<ObjectSpec> placePreviewSpecs;
        UnityWebRequest placeAsk;
        float placeAskAt;
        bool placeAgainAsked;
        string placeId = "", placeName = "Box", placeProblem = "";
        List<ObjectSpec> placeChoices = new List<ObjectSpec>();
        int placeChoice;

        public BoxPlacementView Placement => boxPlaceView;
        public string PlaceObjectId => placeId;

        // For the tests' pictures
        public void PreviewPlacement(string json, string objectsJson = null)
        {
            placeViews.Clear();
            placeAnyView = null;
            var joint = json != null ? PlaceList.ParseJoint(json) : null;
            if (joint != null) foreach (var kv in joint.Views) placeViews[kv.Key] = kv.Value;
            else placeAnyView = json != null ? BoxPlacementView.Parse(json) : null;
            boxPlaceView = ViewOf(placeId);
            placePreviewObjects = json != null && objectsJson != null ? JsonUtility.FromJson<ObjectsMessage>(objectsJson) : null;
            placeProblem = "";
            placeAskAt = json != null ? float.PositiveInfinity : 0f;
        }

        // For the tests' pictures
        public void PreviewPlaceObjects(IList<ObjectSpec> specs)
        {
            placePreviewSpecs = specs != null ? new List<ObjectSpec>(specs) : null;
            ChoosePlaceObject();
        }

        // For the tests
        public void PreviewChooseObject(int index) => ChoosePlaceRow(index);
        public void PreviewPlaceNext() => PlaceNext();
        public int PlaceRowCount => placeListRows.Count;
        public List<string> PlaceRowWords => RowWords();
        public bool PlaceNextShown => placeNext != null && placeNext.gameObject.activeInHierarchy;
        public string PlaceGuideFirst => placeFirst != null ? placeFirst.text : "";
        public string PlaceLiveLine => placeLine != null ? placeLine.text : "";
        public string PlaceGuideSecond => placeSecond != null ? placeSecond.text : "";

        // An object's answer
        BoxPlacementView ViewOf(string id) =>
            id != null && placeViews.TryGetValue(id, out var v) ? v : id == placeId ? placeAnyView : null;

        void BuildPlacement(RectTransform rt)
        {
            placePanel = rt;
            var list = UiKit.Card(rt, "Objects", Vector2.zero, new Vector2(PlaceListW, BodyHeight), UiKit.Surface, 16f).rectTransform;
            UiKit.OneLine(list, "Title", "Objects", new Vector2(16f, 14f), new Vector2(100f, 22f), 16f, UiKit.Text, true);
            placeKeptCount = UiKit.OneLine(list, "Kept Count", "", new Vector2(PlaceListW - 16f - 96f, 16f), new Vector2(96f, 18f), 12f, UiKit.Muted, false, TextAlignmentOptions.MidlineRight);
            float noteH = 48f, rowsH = BodyHeight - 16f - noteH - 8f - PlaceRowsTop;
            var viewport = UiKit.Rect(list, "Rows", new Vector2((PlaceListW - PlaceRowW) / 2f, PlaceRowsTop), new Vector2(PlaceRowW, rowsH));
            viewport.gameObject.AddComponent<RectMask2D>();
            placeListContent = UiKit.Rect(viewport, "Content", Vector2.zero, new Vector2(PlaceRowW, 0f));
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = placeListContent;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 24f;
            UiKit.Paragraph(list, "Rule", PlaceList.RuleWords, new Vector2(16f, BodyHeight - 16f - noteH), new Vector2(PlaceListW - 32f, noteH), 12f, UiKit.Muted);
            placeMapCard = UiKit.Card(rt, "From Above", new Vector2(PlaceTilesX, PlaceLowY), new Vector2(PlaceLowW, PlaceLowH), UiKit.Surface, 16f).rectTransform;
            UiKit.OneLine(placeMapCard, "Title", "From above", new Vector2(14f, 12f), new Vector2(300f, 22f), 16f, UiKit.Text, true);
            placeMapLine = UiKit.Paragraph(placeMapCard, "Line", MapLineWords, new Vector2(14f, 34f), new Vector2(PlaceLowW - 28f, 30f), 12f, UiKit.Muted);
            placeMapLine.lineSpacing = -6f;
            placeRoom = BuildRoomMap(placeMapCard, new Vector2(14f, 66f), PlaceSmallMapW, PlaceSmallMapH);
            placeMap = placeRoom.Map;
            Legend(placeMapCard, new Vector2(14f, 66f + PlaceSmallMapH + 12f));
            float cw = PlaceLowW - 36f;
            var live = UiKit.Card(rt, "Live", new Vector2(PlaceTilesX + PlaceLowW + 16f, PlaceLowY), new Vector2(PlaceLowW, PlaceLowH), UiKit.Surface, 16f).rectTransform;
            placeHeadline = UiKit.OneLine(live, "Headline", "", new Vector2(18f, 14f), new Vector2(cw, 40f), 30f, UiKit.Text, true);
            placeLine = UiKit.Paragraph(live, "Line", "", new Vector2(18f, 56f), new Vector2(cw, 40f), 14f, UiKit.Muted);
            placeLine.lineSpacing = -4f;
            var guide = UiKit.Block(live, "Guidance", new Vector2(18f, 104f), new Vector2(cw, 112f), UiKit.Surface2, 12f).rectTransform;
            placeArrow = UiKit.Shapes(guide, "Arrow", new Vector2(16f, 16f), new Vector2(24f, 24f));
            placeArrow.Line(new Vector2(3f, 12f), new Vector2(21f, 12f), 2.4f, UiKit.Accent);
            placeArrow.Line(new Vector2(14f, 5f), new Vector2(21f, 12f), 2.4f, UiKit.Accent);
            placeArrow.Line(new Vector2(14f, 19f), new Vector2(21f, 12f), 2.4f, UiKit.Accent);
            placeArrow.Commit();
            placeCheck = UiKit.Shapes(guide, "Check", new Vector2(16f, 16f), new Vector2(24f, 24f));
            placeCheck.Line(new Vector2(4f, 12.5f), new Vector2(10f, 18f), 2.6f, UiKit.Safe);
            placeCheck.Line(new Vector2(10f, 18f), new Vector2(20f, 6f), 2.6f, UiKit.Safe);
            placeCheck.Commit();
            placeCheck.gameObject.SetActive(false);
            placeFirst = UiKit.Paragraph(guide, "First", "", new Vector2(52f, 14f), new Vector2(cw - 68f, 46f), 17f, UiKit.Text);
            UiKit.SemiBold(placeFirst);
            placeFirst.lineSpacing = -6f;
            placeSecond = UiKit.Paragraph(guide, "Second", "", new Vector2(52f, 62f), new Vector2(cw - 68f, 40f), 14f, UiKit.Text);
            placeSecond.lineSpacing = -4f;
            string[] rows = { "Seen by", "On the spot", "Front faces STAND" };
            for (int i = 0; i < rows.Length; i++)
            {
                float y = 228f + i * 44f;
                var r = new PlaceRow { Label = UiKit.OneLine(live, "Row " + i, rows[i], new Vector2(18f, y), new Vector2(180f, 44f), 14f, UiKit.Text, true) };
                r.Chip = new MiniChip(live, "Chip " + i, PlaceLowW - 18f, y + (44f - MiniChip.Height) / 2f, true, 12f);
                if (i < rows.Length - 1) UiKit.Block(live, "Rule " + i, new Vector2(18f, y + 44f), new Vector2(cw, 1f), UiKit.Line, 0f);
                placeRows.Add(r);
            }
            float by = PlaceLowH - 18f - 48f;
            placeKeep = UiKit.Button(live, "Keep It Here", "Keep it here", new Vector2(18f, by), new Vector2(KeepW, 48f), UiVariant.Primary, KeepHere, 15f, 12f);
            placeAgain = UiKit.Button(live, "Find The Spot Again", "Find the spot again", new Vector2(18f + KeepW + 8f, by), new Vector2(cw - KeepW - 8f, 48f), UiVariant.Link,
                () => { placeAgainAsked = true; placeAskAt = 0f; }, 15f, 12f);
            placeNext = UiKit.Button(live, "Place Next", "Place next", new Vector2(18f, by), new Vector2(NextW, 48f), UiVariant.Primary, PlaceNext, 15f, 12f);
            placeNext.gameObject.SetActive(false);
        }

        // A camera's tile
        PlaceFeed BuildFeed(RectTransform parent, int i, float x0 = 0f, float w = PlaceTileW, float h = PlaceTileH, float gap = PlaceTileGap,
            float picW = PlacePicW, float picH = PlacePicH)
        {
            var card = UiKit.Card(parent, "Feed " + (i + 1), new Vector2(x0 + i * (w + gap), 0f), new Vector2(w, h), UiKit.Surface, 12f).rectTransform;
            var f = new PlaceFeed { Root = card, W = w, H = h, PicW = picW, PicH = picH };
            f.Glyph = UiKit.Shapes(card, "Glyph", new Vector2(12f, 10f), new Vector2(18f, 18f));
            MenuIcons.Draw(f.Glyph, "cameras", Text2);
            f.Name = UiKit.OneLine(card, "Name", "", new Vector2(36f, 8f), new Vector2(w - 36f - 110f, 22f), 14f, UiKit.Text, true);
            f.Chip = new MiniChip(card, "Markers", w - 10f, 8f, true, 12f);
            var frame = UiKit.Block(card, "Picture Frame", new Vector2(10f, 36f), new Vector2(picW, picH), Color.black, 8f).rectTransform;
            frame.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            f.Frame = frame;
            f.Picture = UiKit.Rect(frame, "Picture", Vector2.zero, new Vector2(picW, picH)).gameObject.AddComponent<RawImage>();
            f.Picture.raycastTarget = false;
            f.Overlay = UiKit.Shapes(frame, "Spot", Vector2.zero, new Vector2(picW, picH));
            f.Overlay.raycastTarget = false;
            f.Note = UiKit.OneLine(frame, "Note", "", new Vector2(0f, (picH - 20f) / 2f), new Vector2(picW, 20f), 13f, UiKit.Muted, false, TextAlignmentOptions.Center);
            f.Footer = UiKit.OneLine(card, "Footer", "", new Vector2(12f, 36f + picH + 8f), new Vector2(w - 24f, 20f), 12f, UiKit.Muted);
            return f;
        }

        // The room from above in a card
        RoomMap BuildRoomMap(RectTransform card, Vector2? at = null, float w = PlaceMapW, float h = PlaceMapH)
        {
            var inset = UiKit.Block(card, "Map Inset", at ?? new Vector2(14f, 58f), new Vector2(w, h), UiKit.Inset, 12f).rectTransform;
            inset.gameObject.AddComponent<RectMask2D>();
            var map = UiKit.Shapes(inset, "Map", Vector2.zero, new Vector2(w, h));
            map.raycastTarget = false;
            return new RoomMap { Map = map, W = w, H = h };
        }

        // The legend in three rows
        const float LegendPitch = 20f;
        void Legend(RectTransform card, Vector2 at)
        {
            var g = UiKit.Shapes(card, "Legend Marks", at, new Vector2(PlaceSmallMapW, 2f * LegendPitch + 18f));
            string[][] rows = { new[] { "Best spot", "Box now", "Kept" }, new[] { "Other spots" }, new[] { "1 sees it", "2 see it", "3 or more see it" } };
            int[][] kinds = { new[] { 0, 1, 2 }, new[] { 3 }, new[] { 4, 5, 6 } };
            for (int r = 0; r < rows.Length; r++)
            {
                float x = 0f, y = r * LegendPitch;
                for (int i = 0; i < rows[r].Length; i++)
                {
                    var c = new Vector2(x + 7f, y + 9f);
                    int kind = kinds[r][i];
                    if (kind == 0) Dashed(g, Square(c, 6f, 0f), 1.6f, UiKit.Accent);
                    else if (kind == 1) g.Polyline(Square(c, 6f, 0f), 1.6f, UiKit.Caution);
                    else if (kind == 2)
                    {
                        Fill(g, Square(c, 6f, 0f), new Color(UiKit.Safe.r, UiKit.Safe.g, UiKit.Safe.b, 0.22f));
                        g.Polyline(Square(c, 6f, 0f), 1.6f, UiKit.Safe);
                    }
                    else if (kind == 3) Dashed(g, Square(c, 6f, 0f), 1.6f, UiKit.Muted);
                    else Fill(g, Square(c, 6f, 0f), CoverColour(kind - 3));
                    float tw = kind == 1 ? 112f : Mathf.Ceil(UiKit.TextWidth(rows[r][i], 12f, false)) + 2f;
                    var t = UiKit.OneLine(card, "Legend " + kind, rows[r][i], at + new Vector2(x + 20f, y), new Vector2(tw, 18f), 12f, UiKit.Muted);
                    if (kind == 1)
                    {
                        placeLegendNow = t;
                        t.enableAutoSizing = true;
                        t.fontSizeMax = 12f;
                        t.fontSizeMin = 12f;
                    }
                    x += 20f + tw + 16f;
                }
            }
            g.Commit();
        }

        // The objects to place
        void ChoosePlaceObject()
        {
            var list = placePreviewSpecs;
            if (list == null)
            {
                list = new List<ObjectSpec>();
                var objects = TrainingObjects.Instance;
                if (objects != null)
                {
                    if (objects.StandIn != null) list.Add(objects.StandIn);
                    foreach (var o in objects.RealObjects) if (o != null && !list.Any(x => x.id == o.id)) list.Add(o);
                }
            }
            if (!SameChoices(list, placeChoices))
            {
                string was = placeId;
                placeChoices = list;
                int kept = list.FindIndex(o => o.id == was);
                placeChoice = kept >= 0 ? kept : 0;
                BuildPlaceList();
            }
            var spec = placeChoices.Count > 0 ? placeChoices[Mathf.Clamp(placeChoice, 0, placeChoices.Count - 1)] : null;
            placeId = spec != null ? spec.id : "";
            placeName = spec != null ? UiCopy.Clean(spec.name) : "Box";
            boxPlaceView = ViewOf(placeId);
        }

        static bool SameChoices(List<ObjectSpec> a, List<ObjectSpec> b) =>
            a.Count == b.Count && a.Select(o => o.id).SequenceEqual(b.Select(o => o.id));

        // One row per object
        void BuildPlaceList()
        {
            if (placeListContent == null) return;
            foreach (var r in placeListRows) if (r.Hit != null) Destroy(r.Hit.gameObject);
            placeListRows.Clear();
            float y = 0f, avail = PlaceRowW - 68f - 12f;
            for (int i = 0; i < placeChoices.Count; i++)
            {
                int index = i;
                string name = UiCopy.Clean(placeChoices[i].name);
                float size = UiKit.TextWidth(name, 14f, true) <= avail ? 14f : 12f;
                bool two = size < 14f && UiKit.TextWidth(name, 12f, true) > avail;
                float h = PlaceRowH + (two ? 16f : 0f), nameH = two ? 34f : 18f, top = (h - nameH - 4f - MiniChip.Height) / 2f;
                var hit = UiKit.Button(placeListContent, "Object Row " + (i + 1), "", new Vector2(0f, y), new Vector2(PlaceRowW, h),
                    i == placeChoice ? UiVariant.Picked : UiVariant.Row, () => ChoosePlaceRow(index), 14f, 12f);
                var drawing = UiKit.Block(hit.transform, "Drawing", new Vector2(12f, (h - 44f) / 2f), new Vector2(44f, 44f), UiKit.Inset, 9f);
                drawing.raycastTarget = false;
                var glyph = UiKit.Shapes(drawing.transform, "Glyph", new Vector2(10f, 10f), new Vector2(24f, 24f));
                glyph.raycastTarget = false;
                MenuIcons.Draw(glyph, "objects", Text2);
                TextMeshProUGUI label;
                if (two)
                {
                    label = UiKit.Paragraph(hit.transform, "Name", name, new Vector2(68f, top), new Vector2(avail, nameH), 12f, UiKit.Text);
                    UiKit.SemiBold(label);
                    label.lineSpacing = -6f;
                }
                else label = UiKit.OneLine(hit.transform, "Name", name, new Vector2(68f, top), new Vector2(avail, nameH), size, UiKit.Text, true);
                label.raycastTarget = false;
                var chip = new MiniChip(hit.transform, "State", 68f, top + nameH + 4f, false, 12f);
                placeListRows.Add(new PlaceListRow { Hit = hit, Name = label, Chip = chip });
                y += h + PlaceRowGap;
            }
            placeListContent.sizeDelta = new Vector2(PlaceRowW, Mathf.Max(0f, y - PlaceRowGap));
        }

        // A row clicked
        void ChoosePlaceRow(int index)
        {
            if (index < 0 || index >= placeChoices.Count) return;
            placeChoice = index;
            ChoosePlaceObject();
            if (!float.IsPositiveInfinity(placeAskAt)) placeAskAt = 0f;
        }

        // Place next
        void PlaceNext()
        {
            int i = PlaceList.Next(RowWords());
            if (i >= 0) ChoosePlaceRow(i);
        }

        (string word, UiTone tone) RowState(ObjectSpec o)
        {
            if (o == null) return ("", UiTone.Resting);
            var v = ViewOf(o.id);
            bool seen = PlaceList.SeenNow(v != null, v != null && v.Now.Known && v.Now.Cameras > 0, v == null && ObjectsSee(o.id, out _));
            var kept = KeptPlace.Of(o.id);
            return PlaceList.Row(kept, o.id, TrainerTablet.LastCalibrated, seen, v != null ? v.Now.MapXY : Vector2.zero, v != null ? v.Now.YawDeg : 0f, KeptNearLine(kept));
        }

        List<string> RowWords() => placeChoices.Select(o => RowState(o).word).ToList();

        void DrawPlaceList()
        {
            var words = new List<string>();
            for (int i = 0; i < placeChoices.Count; i++)
            {
                var (word, tone) = RowState(placeChoices[i]);
                words.Add(word);
                if (i >= placeListRows.Count) continue;
                var r = placeListRows[i];
                r.Chip.Set(word, tone);
                var variant = i == placeChoice ? UiVariant.Picked : UiVariant.Row;
                if (UiKit.VariantOf(r.Hit) != variant) UiKit.SetVariant(r.Hit, variant);
            }
            placeKeptCount.text = PlaceList.KeptLine(words);
        }

        void TickPlacement()
        {
            if (placePanel == null || !placePanel.gameObject.activeInHierarchy) return;
            ChoosePlaceObject();
            title.text = PlaceList.Title(placeChoices.Count);
            titleLine.text = PlaceList.Line(placeChoices.Count, placeName);
            AskPlacement();
            DrawPlaceList();
            DrawFeeds();
            DrawMap();
            WritePlacement();
            // Quest tiles
            QuestPlaceTiles();
        }

        // Every object's answer
        void AskPlacement()
        {
            if (placeAsk != null)
            {
                if (!placeAsk.isDone) return;
                bool ok = placeAsk.result == UnityWebRequest.Result.Success;
                if (placeAskJoint)
                {
                    var joint = ok ? PlaceList.ParseJoint(placeAsk.downloadHandler.text) : null;
                    if (joint != null)
                    {
                        foreach (var kv in joint.Views) placeViews[kv.Key] = kv.Value;
                        if (!joint.Views.ContainsKey(placeId)) placeViews.Remove(placeId);
                        placeProblem = joint.Views.ContainsKey(placeId) ? "" : UiCopy.Clean(joint.Message);
                    }
                    else
                    {
                        placeJointUntil = Time.unscaledTime + PlaceJointRetrySeconds;
                        Debug.Log("[XRE] Place object: the object service gave no answer for several objects (" + (ok ? "no objects in it" : placeAsk.responseCode.ToString()) + "): asking one object at a time.");
                    }
                }
                else if (ok)
                {
                    var v = BoxPlacementView.Parse(placeAsk.downloadHandler.text);
                    if (v != null) placeViews[placeAskedId] = v;
                    else placeViews.Remove(placeAskedId);
                    if (placeAskedId == placeId) placeProblem = v == null ? "The object service's answer could not be read." : "";
                }
                else
                {
                    placeViews.Remove(placeAskedId);
                    if (placeAskedId == placeId)
                        placeProblem = PlaceList.NoAnswerWords(ObjectService.Answering, (int)placeAsk.responseCode);
                }
                placeAsk.Dispose();
                placeAsk = null;
                boxPlaceView = ViewOf(placeId);
            }
            if (Time.unscaledTime < placeAskAt || placeId.Length == 0 || float.IsPositiveInfinity(placeAskAt)) return;
            placeAskAt = Time.unscaledTime + PlaceAskSeconds;
            if (boxPlaceView != null) placeQuery = BoxPlacementView.Query(BoundaryOnMap(), StandOnMap());
            string root = ObjectService.Settings.service.TrimEnd('/') + "/placement";
            placeAskJoint = placeChoices.Count > 1 && Time.unscaledTime >= placeJointUntil;
            string url;
            if (placeAskJoint) url = root + "?ids=" + string.Join(",", placeChoices.Select(o => Uri.EscapeDataString(o.id)));
            else
            {
                placeAskedId = NextSingleId();
                url = root + "?id=" + Uri.EscapeDataString(placeAskedId);
            }
            url += placeQuery + (placeAgainAsked ? "&again=1" : "");
            placeAgainAsked = false;
            placeAsk = UnityWebRequest.Get(url);
            placeAsk.timeout = placeAskJoint ? PlaceJointTimeout : 3;
            placeAsk.SendWebRequest();
        }

        // One object at a time
        string NextSingleId()
        {
            if (placeChoices.Count < 2 || (placeTurn++ & 1) == 0) return placeId;
            for (int k = 0; k < placeChoices.Count; k++)
            {
                placeOther = (placeOther + 1) % placeChoices.Count;
                if (placeChoices[placeOther].id != placeId) return placeChoices[placeOther].id;
            }
            return placeId;
        }

        ObjectSpec PlaceSpec() => placeChoices.FirstOrDefault(o => o.id == placeId);

        int[] tilePictures = new int[0];

        bool TilesShowing(out int[] indices)
        {
            bool place = placePanel != null && placePanel.gameObject.activeInHierarchy;
            bool align = alignContent != null && alignContent.gameObject.activeInHierarchy;
            indices = tilePictures;
            if (!place && !align) return false;
            var state = tablet != null && tablet.Hub != null ? tablet.Hub.CameraState : null;
            IEnumerable<int> shown;
            if (place && placeStrip != null)
            {
                var want = new List<int>();
                foreach (int item in placeStrip.InView(1))
                {
                    int k = PlaceEntryOf(item);
                    if (k >= 0 && k < placeEntries.Count && placeEntries[k].Live) want.Add(placeEntries[k].Index);
                }
                shown = want.OrderBy(i => i);
            }
            else shown = CamerasView.ShownKinectFirst(state).Take(alignFeeds.Count).OrderBy(i => i);
            if (!shown.SequenceEqual(tilePictures)) tilePictures = shown.ToArray();
            indices = tilePictures;
            return true;
        }

        // The strip's item for the headset, and a camera's place among the entries
        int PlaceEntryOf(int item) => placeHeadsetItem < 0 || item < placeHeadsetItem ? item : item == placeHeadsetItem ? -1 : item - 1;

        void EnsurePlaceStrip()
        {
            if (placeStrip != null || placePanel == null) return;
            float w = Quest ? QuestPlaceTileW : PlaceSmallTileW;
            float view = Quest ? 4f * QuestPlaceTileW + 3f * PlaceSmallTileGap : 3f * PlaceSmallTileW + 2f * PlaceSmallTileGap;
            placeStrip = TileList.Build(placePanel, "Tiles", new Vector2(PlaceTilesX, 0f), new Vector2(view, PlaceSmallTileH),
                TileList.Geometry.Strip(new Vector2(w, PlaceSmallTileH), PlaceSmallTileGap, view));
            placeStrip.EndButtons((Quest ? QuestPlaceTileTop : 36f) + (Quest ? QuestPlacePicH : PlaceSmallPicH) / 2f);
        }

        PlaceFeed PlaceFeedAt(int k)
        {
            while (placeFeeds.Count <= k)
            {
                int i = placeFeeds.Count;
                var f = Quest ? BuildFeed(placeStrip.Items, i, 0f, QuestPlaceTileW, PlaceSmallTileH, PlaceSmallTileGap, QuestPlacePicW, QuestPlacePicH)
                    : BuildFeed(placeStrip.Items, i, 0f, PlaceSmallTileW, PlaceSmallTileH, PlaceSmallTileGap, PlaceSmallPicW, PlaceSmallPicH);
                if (Quest) LayQuestPlaceTile(f);
                placeFeeds.Add(f);
            }
            return placeFeeds[k];
        }

        void DrawFeeds()
        {
            var hub = tablet.Hub;
            var state = hub != null ? hub.CameraState : null;
            EnsurePlaceStrip();
            placeEntries.Clear();
            foreach (var e in CameraRoster.Now(state).Live) if (e.Cam != null) placeEntries.Add(e);
            placeHeadsetItem = Quest ? Mathf.Min(1, placeEntries.Count) : -1;
            int items = placeEntries.Count + (Quest ? 1 : 0);
            placeStrip.SetCount(items);
            var near = new HashSet<int>(placeStrip.InView(1));
            var latest = placePreviewObjects ?? ObjectService.Latest;
            var spec = PlaceSpec();
            for (int i = placeEntries.Count; i < placeFeeds.Count; i++) if (placeFeeds[i].Root.gameObject.activeSelf) placeFeeds[i].Root.gameObject.SetActive(false);
            for (int item = 0; item < items; item++)
            {
                int i = PlaceEntryOf(item);
                if (i < 0) continue;
                var f = PlaceFeedAt(i);
                if (!f.Root.gameObject.activeSelf) f.Root.gameObject.SetActive(true);
                var at = placeStrip.At(item);
                f.Root.anchoredPosition = new Vector2(at.x, -at.y);
                var entry = placeEntries[i];
                var cam = entry.Cam;
                int index = entry.Index;
                string fullName = entry.Kinect ? "Kinect" : entry.Name;
                bool missing = true;
                bool inView = near.Contains(item);
                var tex = cam != null && hub != null && inView ? hub.PictureOf(index, out missing) : null;
                if (inView || f.Picture.texture == null)
                {
                    f.Picture.texture = tex;
                    f.Picture.color = tex != null ? Color.white : Color.black;
                    if (tex != null) FitIn(f.Picture.rectTransform, tex.width, tex.height, new Vector2(f.PicW, f.PicH));
                    f.Note.text = cam == null ? "No camera" : tex == null ? "No picture" : "";
                }
                var mc = latest != null && latest.cameras != null ? latest.cameras.FirstOrDefault(c => c != null && (c.index == index || c.source == cam?.source)) : null;
                var tile = PlaceGuide.Tile(boxPlaceView, index, spec);
                if (Quest)
                {
                    f.Chip.Set("", UiTone.Resting);
                    if (f.Name.text != fullName) f.Name.text = fullName;
                    NarrowDot(f, tile.shown ? tile.codes : null);
                    f.Footer.text = tile.shown ? NarrowFooter(tile.codes, f.Footer) : PlacedNow(cam, entry.Kinect) == false ? "Not placed yet" : "";
                }
                else
                {
                    f.Chip.Set(tile.shown ? tile.chip : "", tile.shown ? tile.tone : UiTone.Resting);
                    float nameRoom = f.W - 10f - WidestChipW - 10f - 36f;
                    f.Name.text = UiKit.TextWidth(fullName, 14f, true) <= nameRoom ? fullName : PlaceList.ShortName(fullName);
                    UiKit.Place(f.Name.rectTransform, new Vector2(36f, 8f), new Vector2(Mathf.Max(20f, nameRoom), 22f));
                    f.Footer.text = tile.shown ? PlaceList.Reads(tile.codes) : "";
                }
                f.Overlay.Clear();
                int tags = 0;
                var placed = boxPlaceView != null ? boxPlaceView.Cameras.FirstOrDefault(c => c.Index == index) : null;
                if (tex != null && boxPlaceView != null && boxPlaceView.Best.Footprint.TryGetValue(index, out var feet))
                {
                    float served = placed != null ? placed.Size.x : 0f;
                    var pts = feet.Select(uv => BoxPlacementView.InTile(uv, served, tex.width, tex.height, f.PicW, f.PicH)).ToList();
                    Fill(f.Overlay, pts, new Color(UiKit.Accent.r, UiKit.Accent.g, UiKit.Accent.b, 0.16f));
                    pts.Add(pts[0]);
                    Dashed(f.Overlay, pts, 2.4f, UiKit.Accent);
                }
                if (tex != null && mc != null && mc.marks != null)
                {
                    float served = mc.size != null && mc.size.Length >= 1 ? mc.size[0] : placed != null ? placed.Size.x : 0f;
                    foreach (var mark in mc.marks)
                    {
                        if (mark == null || !Counted(mark.id, tile.shown, tile.codes, spec)) continue;
                        var q = BoxPlacementView.MarkInTile(mark.uv, served, tex.width, tex.height, f.PicW, f.PicH);
                        if (q == null) continue;
                        q.Add(q[0]);
                        f.Overlay.Polyline(q, 2f, UiKit.Safe);
                        Vector2 top = q[0];
                        foreach (var p in q) if (p.y < top.y) top = p;
                        Tag(f, ref tags, mark.id.ToString(), top);
                    }
                }
                f.Overlay.Commit();
                for (int t = tags; t < f.Tags.Count; t++)
                {
                    f.Tags[t].gameObject.SetActive(false);
                    f.TagBacks[t].gameObject.SetActive(false);
                }
            }
        }

        // The widest chip a tile shows, "Not in view" at 11
        static float WidestChipW => MiniChip.Pad * 2f + MiniChip.DotSize + MiniChip.DotGap + Mathf.Ceil(UiKit.TextWidth("Not in view", 12f, true));

        static bool Counted(int code, bool perCamera, int[] codes, ObjectSpec spec)
        {
            if (perCamera) return codes != null && Array.IndexOf(codes, code) >= 0;
            return spec != null && spec.markers.Any(m => m.id == code);
        }

        // A marker's number on a dark tag, above its top corner, inside the picture
        void Tag(PlaceFeed f, ref int index, string text, Vector2 at)
        {
            while (f.Tags.Count <= index)
            {
                var back = UiKit.Block(f.Frame, "Tag Back " + f.Tags.Count, Vector2.zero, new Vector2(10f, 16f), new Color(11f / 255f, 16f / 255f, 22f / 255f, 0.85f), 4f);
                back.raycastTarget = false;
                var t = UiKit.OneLine(f.Frame, "Tag " + f.Tags.Count, "", Vector2.zero, new Vector2(10f, 16f), 12f, UiKit.Text, false, TextAlignmentOptions.Center);
                UiKit.SemiBold(t);
                t.raycastTarget = false;
                f.TagBacks.Add(back);
                f.Tags.Add(t);
            }
            var label = f.Tags[index];
            label.text = text;
            Vector2 size = new Vector2(Mathf.Ceil(UiKit.TextWidth(text, 12f, true)) + 8f, 16f);
            Vector2 topLeft = new Vector2(Mathf.Clamp(at.x - size.x / 2f, 0f, f.PicW - size.x), Mathf.Clamp(at.y - size.y - 3f, 0f, f.PicH - size.y));
            f.TagBacks[index].gameObject.SetActive(true);
            label.gameObject.SetActive(true);
            UiKit.Place(f.TagBacks[index].rectTransform, topLeft, size);
            UiKit.Place(label.rectTransform, topLeft, size);
            index++;
        }

        bool previewRoom;
        List<Vector2> previewBoundary;
        Vector2? previewStand;

        public void PreviewRoom(IList<Vector2> boundary, Vector2? stand, bool on = true)
        {
            previewRoom = on;
            previewBoundary = boundary != null ? new List<Vector2>(boundary) : null;
            previewStand = stand;
        }

        // The room's boundary on the map, corners in order
        List<Vector2> BoundaryOnMap()
        {
            if (previewRoom) return previewBoundary != null ? new List<Vector2>(previewBoundary) : new List<Vector2>();
            var boundary = new List<Vector2>();
            if (Quest)
            {
                var room = BoardRoomSpace();
                if (QuestSetup.TrainingArea != null)
                    foreach (var c in QuestSetup.TrainingArea)
                    {
                        var world = room != null ? room.TransformPoint(new Vector3(c.x, 0f, c.y)) : new Vector3(c.x, 0f, c.y);
                        var m = WorldOnMap(world);
                        if (m.HasValue) boundary.Add(m.Value);
                    }
                return boundary;
            }
            var rb = RoomBoundary.Active;
            if (rb != null) foreach (var c in rb.Corners) { var m = WorldOnMap(rb.transform.TransformPoint(c)); if (m.HasValue) boundary.Add(m.Value); }
            return boundary;
        }

        // The map card's line, or why the best spot is not 30 cm clear
        const string MapLineWords = "Shaded by how many cameras see the floor there.";
        public const string NotClearWords = "No spot is 30 cm clear of the boundary and STAND: this is the best one.";

        // A picture fitted inside its frame, kept in shape, centred
        static void FitIn(RectTransform r, int pw, int ph, Vector2 area)
        {
            if (pw <= 0 || ph <= 0) return;
            float k = Mathf.Min(area.x / pw, area.y / ph);
            Vector2 size = new Vector2(pw * k, ph * k);
            UiKit.Place(r, (area - size) / 2f, size);
        }

        // The map's frame
        struct MapFrame
        {
            public Vector2 Min, Max;
            public float Scale;
            public Vector2 Offset;
            public Vector2 Px(Vector2 xy) => new Vector2(Offset.x + (xy.x - Min.x) * Scale, Offset.y + (Max.y - xy.y) * Scale);
        }

        static MapFrame FrameFor(IEnumerable<Vector2> points, float w, float h, float margin)
        {
            var f = new MapFrame { Min = new Vector2(float.MaxValue, float.MaxValue), Max = new Vector2(float.MinValue, float.MinValue) };
            foreach (var p in points)
            {
                f.Min = Vector2.Min(f.Min, p);
                f.Max = Vector2.Max(f.Max, p);
            }
            if (f.Min.x > f.Max.x) { f.Min = new Vector2(-2f, 0f); f.Max = new Vector2(2f, 4f); }
            f.Min -= Vector2.one * margin;
            f.Max += Vector2.one * margin;
            Vector2 size = f.Max - f.Min;
            f.Scale = Mathf.Min(w / Mathf.Max(0.1f, size.x), h / Mathf.Max(0.1f, size.y));
            f.Offset = new Vector2((w - size.x * f.Scale) / 2f, (h - size.y * f.Scale) / 2f);
            return f;
        }

        // A point in the world on the map, or null
        Vector2? WorldOnMap(Vector3 world)
        {
            var v = boxPlaceView;
            var objects = TrainingObjects.Instance;
            var cal = objects != null ? objects.Calibration : null;
            var space = objects != null ? objects.TrackingSpace : null;
            if (v == null || cal == null || space == null) return null;
            ObjectFrames.FromTracking(cal, new Pose(space.InverseTransformPoint(world), Quaternion.identity), out var kinect, out _);
            return v.Map.ToMap(kinect);
        }

        // The room from above
        void DrawMap()
        {
            var v = boxPlaceView;
            bool clear = v == null || v.Best.Clear;
            placeMapLine.text = clear ? MapLineWords : NotClearWords;
            placeMapLine.color = clear ? UiKit.Muted : UiKit.Caution;
            DrawRoomMap(placeRoom, null);
        }

        // A room from above
        void DrawRoomMap(RoomMap room, AlignSession align)
        {
            room.Map.Clear();
            var v = boxPlaceView;
            int label = 0, numbers = 0;
            var taken = new List<Rect>();
            if (v != null && v.Map.Known)
            {
                var g = v.Map;
                var boundary = BoundaryOnMap();
                Vector2? stand = StandOnMap();
                var pts = new List<Vector2> { new Vector2(g.X0, g.Y0), new Vector2(g.X0 + g.Width, g.Y0 + g.Height) };
                pts.AddRange(v.Cameras.Select(c => c.MapXY));
                pts.AddRange(boundary);
                if (stand.HasValue) pts.Add(stand.Value);
                var f = FrameFor(pts, room.W, room.H, 0.25f);
                var specNow = PlaceSpec();
                Vector2 halfFoot = (specNow != null ? new Vector2(specNow.Size.x, specNow.Size.z) * 0.5f : new Vector2(0.2f, 0.15f)) * f.Scale;
                float reach = halfFoot.magnitude + 4f;
                if (align == null && v.Best.Known) taken.Add(new Rect(f.Px(v.Best.MapXY) - Vector2.one * reach, Vector2.one * 2f * reach));
                if (align == null && v.Now.Known) taken.Add(new Rect(f.Px(v.Now.MapXY) - Vector2.one * reach, Vector2.one * 2f * reach));
                if (align != null) foreach (var sp in align.Spots) taken.Add(new Rect(f.Px(sp) - Vector2.one * 22f, Vector2.one * 44f));
                var others = align == null ? OtherMarks(f) : null;
                if (others != null) foreach (var o in others) taken.Add(o.Bounds);
                for (float x = Mathf.Ceil(f.Min.x * 2f) / 2f; x <= f.Max.x; x += 0.5f)
                    room.Map.Line(f.Px(new Vector2(x, f.Min.y)), f.Px(new Vector2(x, f.Max.y)), 1f, GridColour(x));
                for (float y = Mathf.Ceil(f.Min.y * 2f) / 2f; y <= f.Max.y; y += 0.5f)
                    room.Map.Line(f.Px(new Vector2(f.Min.x, y)), f.Px(new Vector2(f.Max.x, y)), 1f, GridColour(y));
                for (int row = 0; row < g.Rows; row++)
                    for (int col = 0; col < g.Cols; col++)
                    {
                        int n = g.At(col, row);
                        if (n <= 0) continue;
                        Vector2 a = new Vector2(g.X0 + col * g.CellM, g.Y0 + row * g.CellM);
                        Fill(room.Map, new List<Vector2> { f.Px(a), f.Px(a + new Vector2(g.CellM, 0f)), f.Px(a + new Vector2(g.CellM, g.CellM)), f.Px(a + new Vector2(0f, g.CellM)) }, CoverColour(n));
                    }
                if (boundary.Count >= 3)
                {
                    var b = boundary.Select(f.Px).ToList();
                    b.Add(b[0]);
                    room.Map.Polyline(b, 2.5f, HiVis);
                    foreach (var p in boundary) room.Map.Disc(f.Px(p), 3f, HiVis);
                }
                var stands = CameraStands.Active;
                if (stands != null)
                    foreach (var kv in stands.BaseStations)
                    {
                        var m = kv.Value != null ? WorldOnMap(kv.Value.position) : null;
                        if (m.HasValue) room.Map.Disc(f.Px(m.Value), 4f, UiKit.Muted);
                    }
                var latest = ObjectService.Latest;
                foreach (var c in v.Cameras)
                {
                    var p = f.Px(c.MapXY);
                    float half = 30f;
                    var mc = latest != null && latest.cameras != null ? latest.cameras.FirstOrDefault(x => x != null && x.index == c.Index) : null;
                    if (mc != null && mc.focal > 1f && c.Size.x > 1f) half = Mathf.Atan(c.Size.x / 2f / mc.focal) * Mathf.Rad2Deg;
                    foreach (float side in new[] { -half, half })
                    {
                        float b = (c.FacingDeg + side) * Mathf.Deg2Rad;
                        var end = c.MapXY + new Vector2(Mathf.Sin(b), Mathf.Cos(b)) * 3f;
                        Dashed(room.Map, new List<Vector2> { p, f.Px(end) }, 1.2f, new Color(UiKit.Accent.r, UiKit.Accent.g, UiKit.Accent.b, 0.22f));
                    }
                    string name = PlaceGuide.Named(c.Name).Replace("the ", "");
                    if (OnMap(room, p, 8f))
                    {
                        var box = Rotated(p, new Vector2(9f, 6f), -c.FacingDeg);
                        Fill(room.Map, box, HiVis);
                        PlaceLabel(room, ref label, taken, p, name, new Vector2(9f, 6f));
                    }
                    else
                    {
                        var e = new Vector2(Mathf.Clamp(p.x, 10f, room.W - 10f), Mathf.Clamp(p.y, 10f, room.H - 10f));
                        Vector2 d = (p - e).sqrMagnitude > 1e-4f ? (p - e).normalized : Vector2.up, side = new Vector2(-d.y, d.x);
                        room.Map.Triangle(e + d * 7f, e - d * 5f + side * 6f, e - d * 5f - side * 6f, HiVis);
                        PlaceLabel(room, ref label, taken, e, name, new Vector2(7f, 7f));
                    }
                }
                if (stand.HasValue)
                {
                    var s = f.Px(stand.Value);
                    float half = 0.2f * f.Scale;
                    room.Map.Polyline(Square(s, half, 0f), 1.6f, UiKit.Text);
                    PlaceLabel(room, ref label, taken, s, "STAND", new Vector2(half, half));
                }
                if (others != null) DrawOthers(room, others, taken, ref label);
                var spec = PlaceSpec();
                Vector2 foot = spec != null ? new Vector2(spec.Size.x, spec.Size.z) * 0.5f : new Vector2(0.2f, 0.15f);
                if (align == null && v.Best.Known)
                {
                    var c = f.Px(v.Best.MapXY);
                    var sq = Footprint(c, foot * f.Scale, v.Best.YawDeg);
                    Dashed(room.Map, sq, 2f, UiKit.Accent);
                    var front = PlaceGuide.FrontOf(v.Best.YawDeg);
                    room.Map.Line(c, f.Px(v.Best.MapXY + front * (foot.y + 0.2f)), 2f, UiKit.Accent);
                    bool several = placeChoices.Count > 1;
                    PlaceLabel(room, ref label, taken, c, several ? placeName : "Best spot", Vector2.one * reach, several ? UiKit.AccentHover : (Color?)null);
                }
                bool seen = v.Now.Known && v.Now.Cameras > 0;
                if (align == null && placeLegendNow != null) placeLegendNow.text = seen ? $"{placeName} now" : "Last seen";
                if (align == null && v.Now.Known && v.Now.State != "unseen")
                {
                    var c = f.Px(v.Now.MapXY);
                    var sq = Footprint(c, foot * f.Scale, v.Now.YawDeg);
                    float k = seen ? 1f : 0.4f;
                    Fill(room.Map, sq.Take(4).ToList(), new Color(UiKit.Caution.r, UiKit.Caution.g, UiKit.Caution.b, 0.55f * k));
                    room.Map.Polyline(sq, 2f, new Color(UiKit.Caution.r, UiKit.Caution.g, UiKit.Caution.b, k));
                    if (seen && v.Best.Known && v.Now.ToBestM > PlaceGuide.OnMetres)
                    {
                        var b = f.Px(v.Best.MapXY);
                        Dashed(room.Map, new List<Vector2> { c, b }, 1.6f, UiKit.Caution);
                        DistanceLabel(room, ref label, taken, c, b, PlaceGuide.Cm(v.Now.ToBestM));
                    }
                }
                if (align != null) DrawSpots(room, f, align, ref numbers);
            }
            room.Map.Commit();
            for (int i = numbers; i < room.Numbers.Count; i++) room.Numbers[i].gameObject.SetActive(false);
            for (int i = label; i < room.Labels.Count; i++)
            {
                room.Labels[i].gameObject.SetActive(false);
                room.Backs[i].gameObject.SetActive(false);
            }
        }

        // Whether a point of the map's picture is inside it, a margin in
        static bool OnMap(RoomMap room, Vector2 p, float margin) => p.x >= margin && p.x <= room.W - margin && p.y >= margin && p.y <= room.H - margin;

        // Align's spots
        void DrawSpots(RoomMap room, MapFrame f, AlignSession s, ref int numbers)
        {
            for (int n = 1; n <= s.Count; n++)
            {
                var c = f.Px(s.Spots[n - 1]);
                if (s.Over(n) > 0) c += new Vector2(26f, -26f);
                if (s.IsDone(n))
                {
                    room.Map.Disc(c, 15f, new Color(UiKit.Safe.r, UiKit.Safe.g, UiKit.Safe.b, 0.14f));
                    room.Map.Ring(c, 15f, 2f, UiKit.Safe);
                    room.Map.Line(c + new Vector2(-6f, 0f), c + new Vector2(-2f, 5f), 2.2f, UiKit.Safe);
                    room.Map.Line(c + new Vector2(-2f, 5f), c + new Vector2(7f, -5f), 2.2f, UiKit.Safe);
                    continue;
                }
                bool now = n == s.Now;
                if (now)
                {
                    room.Map.Disc(c, 21f, new Color(UiKit.Accent.r, UiKit.Accent.g, UiKit.Accent.b, 0.35f));
                    room.Map.Disc(c, 15f, UiKit.Accent);
                }
                else
                {
                    room.Map.Disc(c, 15f, new Color(11f / 255f, 16f / 255f, 22f / 255f, 0.85f));
                    Dashed(room.Map, Circle(c, 15f), 1.6f, UiKit.Muted);
                }
                while (room.Numbers.Count <= numbers)
                {
                    var t = UiKit.OneLine(room.Map.transform, "Spot Number " + room.Numbers.Count, "", Vector2.zero, new Vector2(30f, 30f), 14f, UiKit.Text, true, TextAlignmentOptions.Center);
                    t.raycastTarget = false;
                    room.Numbers.Add(t);
                }
                var label = room.Numbers[numbers++];
                label.gameObject.SetActive(true);
                label.text = n.ToString();
                label.color = now ? UiKit.AccentInk : UiKit.Text;
                UiKit.Place(label.rectTransform, c - new Vector2(15f, 15f), new Vector2(30f, 30f));
            }
        }

        // The grid
        static readonly Color GridMetre = UiKit.Hex("#1C2632"), GridHalf = UiKit.Hex("#151D26");
        Color GridColour(float metres) => Mathf.Abs(metres - Mathf.Round(metres)) < 0.01f ? GridMetre : GridHalf;

        // STAND on the map
        Vector2? StandOnMap()
        {
            var v = boxPlaceView;
            if (v == null) return null;
            if (previewRoom) return previewStand;
            var hf = HandsFreeRecording.Instance;
            Vector3 k = hf != null ? hf.MarkInKinect() : StandSpot.InKinect;
            return v.Map.ToMap(k);
        }

        // The distance by the dashed line from the object to its spot
        void DistanceLabel(RoomMap room, ref int label, List<Rect> taken, Vector2 from, Vector2 to, string text)
        {
            Vector2 d = to - from;
            Vector2 n = d.sqrMagnitude > 1e-4f ? new Vector2(-d.y, d.x).normalized : Vector2.up;
            Vector2 away = d.sqrMagnitude > 1e-4f ? -d.normalized : Vector2.down;
            Vector2 mid = (from + to) / 2f;
            var tries = new List<Vector2> { mid };
            foreach (float k in new[] { 12f, 22f, 34f, 48f })
            {
                tries.Add(mid + n * k);
                tries.Add(mid - n * k);
            }
            tries.Add(from + away * 30f);
            tries.Add(from + away * 48f);
            foreach (var t in tries)
            {
                var at = new Vector2(Mathf.Clamp(t.x, 24f, room.W - 24f), Mathf.Clamp(t.y, 16f, room.H - 16f));
                if (PlaceLabel(room, ref label, taken, at, text, Vector2.zero)) return;
            }
        }

        // A label on the map, placed where it overlaps no other
        bool PlaceLabel(RoomMap room, ref int index, List<Rect> taken, Vector2 at, string text, Vector2 half, Color? colour = null, float fontSize = 12f)
        {
            if (string.IsNullOrEmpty(text)) return false;
            while (room.Labels.Count <= index)
            {
                var back = UiKit.Block(room.Map.transform, "Label Back " + room.Labels.Count, Vector2.zero, new Vector2(10f, 18f), new Color(11f / 255f, 16f / 255f, 22f / 255f, 0.85f), 4f);
                var t = UiKit.OneLine(back.transform.parent, "Label " + room.Labels.Count, "", Vector2.zero, new Vector2(10f, 18f), 12f, UiKit.Text);
                UiKit.SemiBold(t);
                room.Backs.Add(back);
                room.Labels.Add(t);
            }
            var label = room.Labels[index];
            label.text = text;
            label.color = colour ?? UiKit.Text;
            label.fontSize = fontSize;
            Vector2 size = new Vector2(Mathf.Ceil(UiKit.TextWidth(text, fontSize, true)) + 10f, fontSize + 6f);
            var spot = LabelPlacer.Place(taken, at, half, size, 6f, new Rect(0f, 0f, room.W, room.H));
            if (!spot.HasValue) return false;
            taken.Add(spot.Value);
            room.Backs[index].gameObject.SetActive(true);
            label.gameObject.SetActive(true);
            UiKit.Place(room.Backs[index].rectTransform, spot.Value.position, spot.Value.size);
            UiKit.Place(label.rectTransform, spot.Value.position + new Vector2(5f, 0f), spot.Value.size - new Vector2(10f, 0f));
            index++;
            return true;
        }

        static List<Vector2> Square(Vector2 c, float half, float deg) => Rotated(c, new Vector2(half, half), deg);

        // A rectangle's corners about a centre, half-sizes, turned by degrees
        static List<Vector2> Rotated(Vector2 c, Vector2 half, float deg)
        {
            float a = deg * Mathf.Deg2Rad;
            Vector2 x = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * half.x, y = new Vector2(-Mathf.Sin(a), Mathf.Cos(a)) * half.y;
            return new List<Vector2> { c - x - y, c + x - y, c + x + y, c - x + y, c - x - y };
        }

        // The box's base on the map for a yaw
        static List<Vector2> Footprint(Vector2 c, Vector2 halfPx, float yawDeg) => Rotated(c, halfPx, yawDeg + 180f);

        static void Fill(UiShapes g, List<Vector2> poly, Color colour)
        {
            int n = poly.Count > 1 && poly[poly.Count - 1] == poly[0] ? poly.Count - 1 : poly.Count;
            for (int i = 1; i + 1 < n; i++) g.Triangle(poly[0], poly[i], poly[i + 1], colour);
        }

        // A dashed line along points
        static void Dashed(UiShapes g, List<Vector2> pts, float width, Color colour)
        {
            const float on = 6f, off = 4f;
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                Vector2 a = pts[i], b = pts[i + 1];
                float len = (b - a).magnitude;
                for (float s = 0f; s < len; s += on + off)
                    g.Line(Vector2.Lerp(a, b, s / len), Vector2.Lerp(a, b, Mathf.Min(len, s + on) / len), width, colour, false);
            }
        }

        // Coverage
        public static Color CoverColour(int cameras)
        {
            var a = UiKit.Accent;
            float k = cameras >= 3 ? 0.20f : cameras == 2 ? 0.11f : 0.05f;
            return new Color(a.r, a.g, a.b, k);
        }

        public static Color CellColour(int cameras) => CoverColour(cameras);

        void WritePlacement()
        {
            var v = boxPlaceView;
            var kept = KeptPlace.Of(placeId);
            ShowKeptMark(false);
            PlaceButtons(false);
            if (placeId.Length == 0)
            {
                placeHeadline.text = "No real object set up";
                placeLine.text = "Register one on the Real objects page.";
                placeFirst.text = placeSecond.text = "";
                placeKeep.interactable = false;
                foreach (var r in placeRows) r.Chip.Set("", UiTone.Resting);
                return;
            }
            if (v == null)
            {
                bool seen = ObjectsSee(placeId, out int roomCams);
                var (head, line) = PlaceList.WithoutSpot(seen, roomCams, placeProblem);
                placeHeadline.text = head;
                placeLine.text = line;
                placeFirst.text = seen ? $"Keep the {placeName} where the cameras see it." : $"Bring the {placeName} into the cameras' view.";
                placeSecond.text = "The spot is drawn on every picture.";
                placeKeep.interactable = false;
                foreach (var r in placeRows) r.Chip.Set("", UiTone.Resting);
                return;
            }
            int cams = tablet.Hub != null && tablet.Hub.CameraState != null && tablet.Hub.CameraState.cams != null
                ? CamerasView.ShownCameras(tablet.Hub.CameraState).Count(c => !CamOff(c)) : v.Cameras.Count;
            PlaceCamerasCounted = cams;
            var a = PlaceGuide.Advise(v, StandOnMap(), cams);
            var (word, _) = PlaceList.Row(kept, placeId, TrainerTablet.LastCalibrated, a.Seen, v.Now.MapXY, v.Now.YawDeg, KeptNearLine(kept));
            bool keptThere = PlaceList.IsKept(word);
            bool several = placeChoices.Count > 1;
            int next = several && keptThere ? PlaceList.Next(RowWords()) : -1;
            placeHeadline.text = keptThere ? $"Kept at {kept.Clock}" : a.Headline;
            placeLine.text = !keptThere ? a.Line : a.Seen ? (v.Now.ReadCount == 1 ? "1 marker read in all." : $"{v.Now.ReadCount} markers read in all.") : KeptNotInViewWords;
            if (!keptThere)
            {
                placeFirst.text = a.First.Replace("the Box", "the " + placeName);
                placeSecond.text = a.Second;
            }
            else if (next >= 0)
            {
                placeFirst.text = $"{placeName} is kept.";
                placeSecond.text = $"Next: {UiCopy.Clean(placeChoices[next].name)}.";
            }
            else
            {
                placeFirst.text = several ? PlaceList.AllKeptWords : "On the spot.";
                placeSecond.text = PlaceList.ReadyWords;
            }
            ShowKeptMark(keptThere);
            SetRow(0, "Seen by", a.SeenChip, a.SeenTone);
            SetRow(1, "On the spot", a.SpotChip, a.SpotTone);
            SetRow(2, a.FrontRow, a.FrontChip, a.FrontTone);
            placeKeep.interactable = a.Seen && v.Now.Cameras >= 2;
            PlaceButtons(next >= 0);
            var variant = keptThere ? UiVariant.MenuSecondary : UiVariant.Primary;
            if (UiKit.VariantOf(placeKeep) != variant) UiKit.SetVariant(placeKeep, variant);
        }

        public const string KeptNotInViewWords = "Not in view now. Trials start with it where it was kept.";

        // The guidance block's mark
        void ShowKeptMark(bool kept)
        {
            if (placeCheck.gameObject.activeSelf != kept) placeCheck.gameObject.SetActive(kept);
            if (placeArrow.gameObject.activeSelf == kept) placeArrow.gameObject.SetActive(!kept);
        }

        void PlaceButtons(bool next)
        {
            if (placeNext.gameObject.activeSelf != next) placeNext.gameObject.SetActive(next);
            if (placeAgain.gameObject.activeSelf == next) placeAgain.gameObject.SetActive(!next);
            if (placeButtonsNext == next) return;
            placeButtonsNext = next;
            UiKit.Place((RectTransform)placeKeep.transform, new Vector2(next ? 18f + NextW + 10f : 18f, PlaceLowH - 18f - 48f), new Vector2(KeepW, 48f));
        }

        // The live card's buttons
        const float KeepW = 128f, NextW = 116f;

        // The other objects on the map
        sealed class OtherMark
        {
            public string Name;
            public bool Kept;
            public List<Vector2> Spot, Now;
            public Rect Bounds;
            public Vector2 At, Half;
        }

        List<OtherMark> OtherMarks(MapFrame f)
        {
            var list = new List<OtherMark>();
            foreach (var o in placeChoices)
            {
                if (o == null || o.id == placeId) continue;
                var v = placeViews.TryGetValue(o.id, out var own) ? own : null;
                Vector2 half = new Vector2(o.Size.x, o.Size.z) * 0.5f;
                var m = new OtherMark { Name = UiCopy.Clean(o.name), Kept = PlaceList.IsKept(RowState(o).word) };
                bool seen = v != null && v.Now.Known && v.Now.Cameras > 0;
                if (m.Kept)
                {
                    var k = KeptPlace.Of(o.id);
                    if (seen) m.Spot = MapPolygon(f, v.Now.FootprintXY, v.Now.MapXY, half, v.Now.YawDeg);
                    else if (k != null) m.Spot = MapPolygon(f, null, k.MapXY, half, k.yaw_deg);
                }
                else
                {
                    if (v != null && v.Best.Known) m.Spot = MapPolygon(f, v.Best.FootprintXY, v.Best.MapXY, half, v.Best.YawDeg);
                    if (seen) m.Now = MapPolygon(f, v.Now.FootprintXY, v.Now.MapXY, half, v.Now.YawDeg);
                }
                var poly = m.Spot ?? m.Now;
                if (poly == null) continue;
                Vector2 min = poly[0], max = poly[0];
                foreach (var p in poly)
                {
                    min = Vector2.Min(min, p);
                    max = Vector2.Max(max, p);
                }
                m.Bounds = new Rect(min, max - min);
                m.At = m.Bounds.center;
                m.Half = m.Bounds.size / 2f + Vector2.one * 2f;
                list.Add(m);
            }
            return list;
        }

        // An object's underside on the map
        static List<Vector2> MapPolygon(MapFrame f, Vector2[] footprint, Vector2 centre, Vector2 halfMetres, float yawDeg)
        {
            if (footprint != null && footprint.Length >= 3)
            {
                var pts = footprint.Select(f.Px).ToList();
                pts.Add(pts[0]);
                return pts;
            }
            return Footprint(f.Px(centre), halfMetres * f.Scale, yawDeg);
        }

        void DrawOthers(RoomMap room, List<OtherMark> others, List<Rect> taken, ref int label)
        {
            var safe = UiKit.Safe;
            var muted = UiKit.Muted;
            foreach (var o in others)
            {
                if (o.Kept)
                {
                    Fill(room.Map, o.Spot, new Color(safe.r, safe.g, safe.b, 0.22f));
                    room.Map.Polyline(o.Spot, 2f, safe);
                }
                else
                {
                    if (o.Spot != null)
                    {
                        Fill(room.Map, o.Spot, new Color(muted.r, muted.g, muted.b, 0.10f));
                        Dashed(room.Map, o.Spot, 1.8f, muted);
                    }
                    if (o.Now != null) Fill(room.Map, o.Now, new Color(muted.r, muted.g, muted.b, 0.40f));
                }
            }
            foreach (var o in others) PlaceLabel(room, ref label, taken, o.At, o.Name, o.Half, o.Kept ? safe : Text2, 12f);
        }

        // A row's label up to its chip
        void SetRow(int i, string label, string chip, UiTone tone)
        {
            var r = placeRows[i];
            r.Chip.Set(chip, tone);
            float room = (r.Chip.Shown ? r.Chip.Left - 10f : PlaceLowW - 18f) - 18f;
            const string faces = "Front faces the ";
            if (UiKit.TextWidth(label, 14f, true) > room && label.StartsWith(faces, StringComparison.Ordinal))
                label = faces + PlaceList.ShortName(label.Substring(faces.Length));
            r.Label.text = label;
            UiKit.Place(r.Label.rectTransform, new Vector2(18f, 228f + i * 44f), new Vector2(Mathf.Max(40f, room), 44f));
        }

        void KeepHere()
        {
            var v = boxPlaceView;
            if (v == null || !v.Now.Known) return;
            var s = ObjectService.Find(placeId);
            Vector3 k = s != null ? s.Position : v.Map.Origin + v.Map.Right * v.Now.MapXY.x + v.Map.Forward * v.Now.MapXY.y;
            KeptPlace.Keep(placeId, placeName, v.Now.MapXY, v.Now.YawDeg, k, DateTime.Now);
        }

        // The step's sidebar chip over every object, and its line, one line per object left
        MenuStatus.Chip PlaceChip()
        {
            var objects = TrainingObjects.Instance;
            bool real = placePreviewSpecs != null ? placePreviewSpecs.Count > 0 : objects != null && objects.RealObjects.Count > 0;
            if (!real) return new MenuStatus.Chip("", "", UiTone.Resting);
            if (placeChoices.Count == 0) ChoosePlaceObject();
            var words = RowWords();
            var (word, tone) = PlaceList.Step(words);
            return new MenuStatus.Chip(word, PlaceList.StepLine(placeChoices.Select(o => UiCopy.Clean(o.name)).ToList(), words), tone);
        }
    }

    // Labels placed with no overlap
    public static class LabelPlacer
    {
        public static Rect? Place(IList<Rect> taken, Vector2 at, Vector2 half, Vector2 size, float gap, Rect area)
        {
            var tries = new[]
            {
                new Vector2(at.x + half.x + gap, at.y - size.y / 2f),
                new Vector2(at.x - half.x - gap - size.x, at.y - size.y / 2f),
                new Vector2(at.x - size.x / 2f, at.y - half.y - gap - size.y),
                new Vector2(at.x - size.x / 2f, at.y + half.y + gap),
            };
            foreach (var p in tries)
            {
                var r = new Rect(p, size);
                if (r.xMin < area.xMin || r.yMin < area.yMin || r.xMax > area.xMax || r.yMax > area.yMax) continue;
                bool clear = true;
                foreach (var t in taken) if (t.Overlaps(r)) { clear = false; break; }
                if (clear) return r;
            }
            return null;
        }
    }
}
