using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The main menu's Calibrate page and Trainee and task, in the body's units
    public sealed partial class MainMenu
    {
        // Calibrate

        readonly WandsCalibration wands = new WandsCalibration();
        readonly HandleEndPivot pivot = new HandleEndPivot();
        WandTips tips;
        RectTransform guideView, resultView;
        UiShapes guide;
        readonly TMP_Text[] wandRowNames = new TMP_Text[2];
        readonly MiniChip[,] wandChips = new MiniChip[2, 3];
        MiniChip apartChip, boardChip, nobodyChip;
        TMP_Text liveLine, stageLine, endsLine, slopeTitle, slopeLine;
        UiKnob slopeKnob;
        Button calibrateButton, pivotButton;
        bool showingResult, wandsWereRunning, pressed;
        int peopleAtPress = -1;
        float liveAt;
        string drawnGuide = "";
        readonly object liveKey = new object();

        public WandsCalibration Wands => wands;
        public string LiveLine => liveLine != null ? liveLine.text : "";
        public bool ShowingResult => showingResult;
        // For the tests
        public string ResultSentence => resultSentence != null ? resultSentence.text : "";
        public string ResultHeadline => resultHead != null ? resultHead.text : "";

        public const string LayGuide = "Nobody in the room. Lay the board flat where every camera sees all of it, and both wands as drawn: flat on the carpet, trackpad up, pressed against the board's long edge, handle ends level with corners 1 and 4, rings toward each other.";

        // The drawing's scale
        const float PerMetre = 452f, GuideW = 600f, GuideH = 656f;

        void BuildCalibrate(RectTransform rt)
        {
            tips = WandTips.Load();
            guideView = UiKit.Rect(rt, "Board And Wands", Vector2.zero, new Vector2(BodyWidth, BodyHeight));
            var drawCard = UiKit.Card(guideView, "Guide", Vector2.zero, new Vector2(GuideW, GuideH), Carpet, 16f);
            drawCard.gameObject.AddComponent<RectMask2D>();
            var draw = drawCard.transform;
            var carpet = UiKit.Rect(draw, "Carpet", Vector2.zero, new Vector2(GuideW, GuideH)).gameObject.AddComponent<RawImage>();
            carpet.texture = CarpetTexture();
            carpet.uvRect = new Rect(0f, 0f, GuideW / 6f, GuideH / 6f);
            carpet.raycastTarget = false;
            guide = UiKit.Shapes(draw, "Drawing", Vector2.zero, new Vector2(GuideW, GuideH));
            GuideLabels(draw);
            DrawGuide(guide, null, null);
            // The Quest's headset on its chair, its camera's picture beside it
            BuildQuestGuide(draw);
            // The Quest's headset camera, large, in the drawing's place
            BuildQuestFeed(guideView);
            BuildQuestColumn(guideView);

            float x = GuideW + 16f, w = BodyWidth - x;
            var wandsCard = UiKit.Card(guideView, "Wands", new Vector2(x, 0f), new Vector2(w, WandsCardH), UiKit.Surface, 14f).transform;
            UiKit.OneLine(wandsCard, "Title", "Wands", new Vector2(16f, 14f), new Vector2(w - 32f, 22f), 16f, UiKit.Text, true);
            for (int i = 0; i < 2; i++)
            {
                float y = 46f + i * 66f;
                if (i > 0) UiKit.Block(wandsCard, "Line", new Vector2(16f, y - 10f), new Vector2(w - 32f, 1f), UiKit.Line, 0f);
                MenuIcons.Draw(UiKit.Shapes(wandsCard, "Wand Icon " + i, new Vector2(16f, y + 1f), new Vector2(18f, 18f)), "wand", Text2);
                wandRowNames[i] = UiKit.OneLine(wandsCard, "Wand " + i, i == 0 ? "Wand at corner 1" : "Wand at corner 4", new Vector2(42f, y), new Vector2(w - 58f, 20f), 14f, UiKit.Text, true);
                for (int k = 0; k < 3; k++) wandChips[i, k] = new MiniChip(wandsCard, "Chip " + i + k, 16f, y + 26f, false);
            }
            var apart = UiKit.OneLine(wandsCard, "Apart", "Handle ends apart", new Vector2(16f, 180f), new Vector2(w - 32f, 24f), 14f, Text2);
            UiKit.SemiBold(apart);
            apartChip = new MiniChip(wandsCard, "Apart Chip", w - 16f, 180f);
            apartChip.Squeeze(apart);
            liveLine = UiKit.Paragraph(wandsCard, "Live", "", new Vector2(16f, 212f), new Vector2(w - 32f, 46f), 12f, UiKit.Caution);
            liveLine.lineSpacing = 0f;

            var camsCard = UiKit.Card(guideView, "Cameras", new Vector2(x, WandsCardH + 16f), new Vector2(w, CamsCardH), UiKit.Surface, 14f).transform;
            camsCardRt = (RectTransform)camsCard;
            float thumbGap = Mathf.Max(6f, (w - 32f - 3f * ThumbW) / 2f);
            for (int i = 0; i < 3; i++)
            {
                var frame = UiKit.Block(camsCard, "Thumb " + (i + 1), new Vector2(16f + i * (ThumbW + thumbGap), CamsCardH), new Vector2(ThumbW, ThumbH), Color.black, 6f).rectTransform;
                frame.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                frame.GetComponent<Image>().color = UiKit.Inset;
                var none = UiKit.OneLine(frame, "No Picture", "No picture", Vector2.zero, new Vector2(ThumbW, ThumbH), 12f, UiKit.Muted, false, TextAlignmentOptions.Center);
                var pic = UiKit.Rect(frame, "Picture", Vector2.zero, new Vector2(ThumbW, ThumbH)).gameObject.AddComponent<RawImage>();
                pic.raycastTarget = false;
                var points = UiKit.OneLine(camsCard, "Thumb Points " + (i + 1), "", new Vector2(16f + i * (ThumbW + thumbGap), CamsCardH + ThumbH + 4f), new Vector2(ThumbW, 16f), 12f, UiKit.Muted, true, TextAlignmentOptions.Center);
                calThumbs.Add((frame, pic, points));
                frame.gameObject.SetActive(false);
                points.gameObject.SetActive(false);
            }
            UiKit.OneLine(camsCard, "Title", "Cameras", new Vector2(16f, 14f), new Vector2(w - 32f, 22f), 16f, UiKit.Text, true);
            var boardName = UiKit.OneLine(camsCard, "Board", "Board in every picture", new Vector2(16f, 44f), new Vector2(w - 32f, 24f), 14f, Text2);
            UiKit.SemiBold(boardName);
            boardChip = new MiniChip(camsCard, "Board Chip", w - 16f, 44f);
            boardChip.Squeeze(boardName);
            var nobodyName = UiKit.OneLine(camsCard, "Nobody", "Nobody in the room", new Vector2(16f, 72f), new Vector2(w - 32f, 24f), 14f, Text2);
            UiKit.SemiBold(nobodyName);
            nobodyChip = new MiniChip(camsCard, "Nobody Chip", w - 16f, 72f);
            nobodyChip.Squeeze(nobodyName);

            var slopeCard = UiKit.Card(guideView, "Floor Slope", new Vector2(x, WandsCardH + 16f + CamsCardH + 16f), new Vector2(w, SlopeCardH), UiKit.Surface, 14f).transform;
            slopeCardRt = (RectTransform)slopeCard;
            float knobW = UiKnob.WidthFor(SlopeDial, SlopeButton), words = w - 32f - knobW - 12f;
            slopeTitle = UiKit.OneLine(slopeCard, "Title", "Floor slope", new Vector2(16f, 18f), new Vector2(words, 22f), 16f, UiKit.Text, true);
            slopeLine = UiKit.Paragraph(slopeCard, "Line", SlopeWords(float.NaN), new Vector2(16f, 46f), new Vector2(words, 46f), 12f, UiKit.Muted);
            slopeLine.lineSpacing = 0f;
            UiKit.Medium(slopeLine);
            slopeKnob = UiKnob.Build(slopeCard, "Slope Limit", new Vector2(w - 16f - knobW, (SlopeCardH - SlopeDial) / 2f), SlopeDial, null,
                WandBoardFit.MinSlopeLimitDeg, WandBoardFit.MaxSlopeLimitDeg, () => MenuSettings.SlopeLimitDeg, MenuSettings.StepSlopeLimit,
                SlopeButton, UiVariant.MenuSecondary, 16f);

            float endsTop = BodyHeight - 30f, stageTop = endsTop - 14f - 34f, buttonTop = stageTop - 10f - 56f;
            calibrateButton = UiKit.Button(guideView, "Calibrate", "Calibrate", new Vector2(x, buttonTop), new Vector2(w, 56f), UiVariant.Primary, PressCalibrate, 17f, 14f);
            stageLine = UiKit.Paragraph(guideView, "Stage", "", new Vector2(x, stageTop), new Vector2(w, 34f), 13f, UiKit.Muted, TextAlignmentOptions.Top);
            stageLine.alignment = TextAlignmentOptions.Top;
            stageLine.lineSpacing = 0f;
            pivotButton = UiKit.Button(guideView, "Measure Ends", "Measure", new Vector2(x, endsTop), new Vector2(80f, 30f), UiVariant.Link, PressPivot, 13f, 8f);
            var pt = pivotButton.GetComponent<UiSkin>().Text;
            pt.margin = Vector4.zero;
            pt.alignment = TextAlignmentOptions.MidlineLeft;
            endsLine = UiKit.Paragraph(guideView, "Ends", "", new Vector2(x, endsTop), new Vector2(w - 90f, 30f), 12f, UiKit.Muted, TextAlignmentOptions.MidlineLeft);
            endsLine.lineSpacing = 0f;

            BuildResult(rt);
            resultView.gameObject.SetActive(false);
        }

        string laidEnds;

        void LayEnds(string ends)
        {
            endsLine.text = ends;
            float colX = GuideW + 16f, colW = BodyWidth - colX;
            float pw = FitButton(pivotButton, 40f);
            float tw = Mathf.Min(colW - pw - 6f, Mathf.Ceil(TextWidth(endsLine, ends)) + 2f);
            float left = colX + (colW - tw - 6f - pw) / 2f;
            var er = endsLine.rectTransform;
            er.anchoredPosition = new Vector2(left, er.anchoredPosition.y);
            er.sizeDelta = new Vector2(tw, er.sizeDelta.y);
            var prt = (RectTransform)pivotButton.transform;
            prt.anchoredPosition = new Vector2(left + tw + 6f, prt.anchoredPosition.y);
        }

        const float WandsCardH = 266f, CamsCardH = 104f, SlopeCardH = 104f, SlopeDial = 52f, SlopeButton = 36f, ThumbW = 96f, ThumbH = 54f;
        RectTransform camsCardRt, slopeCardRt;
        readonly List<(RectTransform frame, RawImage pic, TMP_Text points)> calThumbs = new List<(RectTransform, RawImage, TMP_Text)>();

        // The cameras' small pictures with their board points while calibrating
        void FillCalThumbs(bool calibrating)
        {
            if (camsCardRt == null) return;
            var hub = tablet.Hub;
            var state = hub != null ? hub.CameraState : null;
            var boards = tablet.Sensors != null ? tablet.Sensors.Boards : null;
            var shownCams = CamerasView.Shown(state);
            int n = Mathf.Min(calThumbs.Count, shownCams.Count);
            bool show = calibrating && n > 0;
            float h = show ? CamsCardH + ThumbH + 26f : CamsCardH;
            if (Mathf.Abs(camsCardRt.sizeDelta.y - h) > 0.5f) camsCardRt.sizeDelta = new Vector2(camsCardRt.sizeDelta.x, h);
            bool slope = !show && !Quest;
            if (slopeCardRt != null && slopeCardRt.gameObject.activeSelf != slope) slopeCardRt.gameObject.SetActive(slope);
            for (int i = 0; i < calThumbs.Count; i++)
            {
                var (frame, pic, points) = calThumbs[i];
                bool on = show && i < n;
                if (frame.gameObject.activeSelf != on) frame.gameObject.SetActive(on);
                if (points.gameObject.activeSelf != on) points.gameObject.SetActive(on);
                if (!on) continue;
                int index = shownCams[i] + 1;
                var tex = hub.PictureOf(index, out _);
                pic.texture = tex;
                pic.enabled = tex != null;
                if (tex != null)
                {
                    float k = Mathf.Max(ThumbW / tex.width, ThumbH / tex.height);
                    UiKit.Place(pic.rectTransform, new Vector2((ThumbW - tex.width * k) / 2f, (ThumbH - tex.height * k) / 2f), new Vector2(tex.width * k, tex.height * k));
                }
                BoardView b = null;
                if (boards != null) foreach (var x in boards) if (x != null && x.N == index) b = x;
                points.text = b == null ? "–" : !b.Seen ? "No board" : $"{b.Points} of {b.PointsOf}";
                points.color = b != null && b.Readable && b.Whole ? UiKit.Safe : b != null && b.Seen ? UiKit.Caution : UiKit.Muted;
            }
        }

        // The slope card's line
        static string SlopeWords(float slopeDeg) => float.IsNaN(slopeDeg) ? "Calibrate takes a floor up to this slope."
            : $"Now {slopeDeg.ToString("0.0", CultureInfo.InvariantCulture)}° under the wands. Calibrate takes up to this.";
        static readonly Color Carpet = UiKit.Hex("#141B23"), CarpetDot = UiKit.Hex("#18212B");
        static Texture2D carpetTexture;

        // One tile of the carpet
        static Texture2D CarpetTexture()
        {
            if (carpetTexture != null) return carpetTexture;
            carpetTexture = new Texture2D(6, 6, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, name = "Carpet" };
            var px = new Color[36];
            for (int i = 0; i < 36; i++)
            {
                int x = i % 6, y = i / 6;
                px[i] = x >= 2 && x <= 3 && y >= 2 && y <= 3 ? CarpetDot : Carpet;
            }
            carpetTexture.SetPixels(px);
            carpetTexture.Apply();
            return carpetTexture;
        }

        // The board in the drawing
        static float BoardW => WandBoardFit.Width * PerMetre;
        static float BoardH => WandBoardFit.Length * PerMetre;
        const float BoardLeft = 280f, BoardTop = 140f;
        static Vector2 Corner(int i) => new Vector2(BoardLeft + (i == 1 || i == 2 ? BoardW : 0f), BoardTop + (i >= 2 ? BoardH : 0f));
        static float WandX => BoardLeft - 0.02f * PerMetre - 0.0587f * PerMetre * 0.9f - 4f;
        static float WordsRight => WandX - 0.0587f * PerMetre * 0.9f - 18f;

        // The words on the drawing
        void GuideLabels(Transform draw)
        {
            TMP_Text Words(string name, string text, float y, float h, float size, Color c, bool named)
            {
                var t = UiKit.Paragraph(draw, name, text, new Vector2(16f, y), new Vector2(WordsRight - 16f, h), size, c, TextAlignmentOptions.MidlineRight);
                t.fontStyle = FontStyles.Normal;
                if (named) UiKit.SemiBold(t);
                t.lineSpacing = 0f;
                return t;
            }
            float ring = BoardTop + 0.2f * PerMetre;
            Words("Corner 1 Words", "Handle end at corner 1", BoardTop - 12f, 24f, 14f, UiKit.Text, true);
            UiKit.Medium(Words("Lay Words", "Flat, trackpad up, side pressed against the edge", ring - 26f, 52f, 12f, UiKit.Muted, false));
            Words("Rings Words", "Rings toward each other", BoardTop + BoardH / 2f - 11f, 22f, 12f, UiKit.AccentHover, false);
            Words("Corner 4 Words", "Handle end at corner 4", BoardTop + BoardH - 12f, 24f, 14f, UiKit.Text, true);
            var top = UiKit.OneLine(draw, "Width Words", "0.55 m", new Vector2(BoardLeft, BoardTop - 58f), new Vector2(BoardW, 18f), 12f, UiKit.Muted);
            top.alignment = TextAlignmentOptions.Center;
            UiKit.OneLine(draw, "Length Words", "0.77 m", new Vector2(BoardLeft + BoardW + 26f, BoardTop + BoardH / 2f - 9f), new Vector2(GuideW - BoardLeft - BoardW - 30f, 18f), 12f, UiKit.Muted);
        }

        // The corners' numbers over their hi-vis dots, after the drawing so they sit on top
        void CornerNumbers(Transform draw)
        {
            for (int i = 0; i < 4; i++)
            {
                var c = Corner(i);
                var n = UiKit.OneLine(draw, "Corner " + (i + 1), (i + 1).ToString(CultureInfo.InvariantCulture), c - new Vector2(13f, 13f), new Vector2(26f, 26f), 14f, UiKit.Backdrop, true);
                n.alignment = TextAlignmentOptions.Center;
            }
        }

        void DrawGuide(UiShapes g, bool? ok1, bool? ok4)
        {
            g.Clear();
            float margin = 0.02f * PerMetre, sq = CameraPlaces.BoardSquare * PerMetre;
            void Quad(float x0, float y0, float x1, float y1, Color c)
            {
                g.Triangle(new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), c);
                g.Triangle(new Vector2(x0, y0), new Vector2(x1, y1), new Vector2(x0, y1), c);
            }
            Color dark = UiKit.Hex("#1B232D"), paper = UiKit.Hex("#F4F6F8");
            Quad(BoardLeft - margin, BoardTop - margin, BoardLeft + BoardW + margin, BoardTop + BoardH + margin, paper);
            for (int i = 0; i < 5; i++)
                for (int j = 0; j < 7; j++)
                {
                    float x0 = BoardLeft + i * sq, y0 = BoardTop + j * sq;
                    if ((i + j) % 2 == 0) Quad(x0, y0, x0 + sq, y0 + sq, dark);
                    else
                    {
                        float m = sq * 0.2f, k = sq * 0.6f;
                        Quad(x0 + m, y0 + m, x0 + m + k, y0 + m + k, dark);
                        Quad(x0 + m + k * 0.2f, y0 + m + k * 0.2f, x0 + m + k * 0.45f, y0 + m + k * 0.45f, paper);
                    }
                }
            Color dim = UiKit.Muted;
            float dy = BoardTop - 34f, dx = BoardLeft + BoardW + 16f;
            g.Line(new Vector2(BoardLeft, dy), new Vector2(BoardLeft + BoardW, dy), 1.5f, dim);
            g.Line(new Vector2(BoardLeft, dy - 5f), new Vector2(BoardLeft, dy + 5f), 1.5f, dim);
            g.Line(new Vector2(BoardLeft + BoardW, dy - 5f), new Vector2(BoardLeft + BoardW, dy + 5f), 1.5f, dim);
            g.Line(new Vector2(dx, BoardTop), new Vector2(dx, BoardTop + BoardH), 1.5f, dim);
            g.Line(new Vector2(dx - 5f, BoardTop), new Vector2(dx + 5f, BoardTop), 1.5f, dim);
            g.Line(new Vector2(dx - 5f, BoardTop + BoardH), new Vector2(dx + 5f, BoardTop + BoardH), 1.5f, dim);
            float handle = 0.16f * PerMetre, ringAt = 0.2f * PerMetre, ringR = 0.0587f * PerMetre * 0.9f, wx = WandX;
            for (int k = 0; k < 2; k++)
            {
                bool? ok = k == 0 ? ok1 : ok4;
                Color c = ok == false ? UiKit.Caution : Text2;
                float end = k == 0 ? BoardTop : BoardTop + BoardH, dir = k == 0 ? 1f : -1f;
                for (float x = BoardLeft - 16f; x > WordsRight + 6f; x -= 8f) g.Line(new Vector2(x, end), new Vector2(Mathf.Max(WordsRight + 6f, x - 4f), end), 1.5f, UiKit.Accent, false);
                g.Line(new Vector2(wx, end), new Vector2(wx, end + dir * handle), 0.04f * PerMetre, c);
                g.Ring(new Vector2(wx, end + dir * ringAt), ringR, 7f, c);
                g.Disc(new Vector2(wx, end + dir * (ringAt - ringR - 10f)), 6f, UiKit.Surface3);
            }
            float mid = BoardTop + BoardH / 2f, top = BoardTop + ringAt + ringR + 8f, bottom = BoardTop + BoardH - ringAt - ringR - 8f;
            foreach (var (from, to) in new[] { (top, mid - 14f), (bottom, mid + 14f) })
            {
                g.Line(new Vector2(wx, from), new Vector2(wx, to), 3f, UiKit.Accent);
                float d = Mathf.Sign(to - from);
                g.Triangle(new Vector2(wx, to + d * 8f), new Vector2(wx - 7f, to - d * 2f), new Vector2(wx + 7f, to - d * 2f), UiKit.Accent);
            }
            for (int i = 0; i < 4; i++) g.Disc(Corner(i), 13f, HiVis);
            g.Commit();
            if (!cornersNumbered)
            {
                cornersNumbered = true;
                CornerNumbers(g.transform.parent);
            }
        }

        bool cornersNumbered;

        void PressCalibrate()
        {
            if (wands.Running)
            {
                wands.Stop();
                return;
            }
            if (pivot.Running) pivot.Stop();
            peopleAtPress = ServiceViews != null ? ServiceViews.people_total : -1;
            if (Quest)
            {
                if (wands.StartQuest(tablet.Hub)) pressed = true;
                return;
            }
            tips = WandTips.Load();
            if (wands.Start(tablet.Hub, SteamVrReader.Active, tips))
            {
                pressed = true;
            }
        }

        void PressPivot()
        {
            if (pivot.Running)
            {
                pivot.Stop();
                return;
            }
            if (wands.Running) return;
            pivot.Start(SteamVrReader.Active);
        }

        void StopCalibrating()
        {
            wands.Stop();
            pivot.Stop();
        }

        void TickCalibrate()
        {
            var reader = SteamVrReader.Active;
            wands.Tick(reader);
            if (pivot.Running) pivot.Tick(reader, tips ??= WandTips.Load());
            if (wandsWereRunning && !wands.Running && pressed)
            {
                pressed = false;
                if (wands.Calibrated)
                {
                    TrainerTablet.LastCalibrated = DateTime.Now;
                    if (wands.Fit != null) LastErrorCm = wands.Fit.ExpectedErrorCm;
                }
                if (wands.Line != "Stopped.") ShowResult();
            }
            wandsWereRunning = wands.Running;
            bool open = own.TryGetValue(Section.Calibrate, out var panel) && panel.gameObject.activeInHierarchy;
            reader?.Want(liveKey, open ? 10f : 0f);
            if (!open) return;
            tablet.Sensors?.WantBoards(0.5f);
            if (showingResult) return;
            TickQuestCalibrate();
            UiKit.SetLabel(calibrateButton, wands.Running ? "Stop" : "Calibrate");
            UiKit.SetLabel(pivotButton, pivot.Running ? "Stop" : tips != null && tips.handles.Count > 0 ? "Measure again" : "Measure");
            string ends = pivot.Running || (pivot.Line.Length > 0 && pivot.Line != "Stopped.") ? pivot.Line : EndsLine(tips);
            string endsKey = ends + "|" + pivotButton.GetComponent<UiSkin>().Text.text;
            if (endsKey != laidEnds)
            {
                laidEnds = endsKey;
                LayEnds(ends);
            }
            pivotButton.interactable = !wands.Running;
            slopeKnob.Interactable = !wands.Running;
            if (Time.unscaledTime < liveAt) return;
            liveAt = Time.unscaledTime + 0.1f;
            var live = LiveWands(reader, tips, MenuSettings.SlopeLimitDeg);
            float slopeNow = live.Fit != null ? live.Fit.TiltDeg : float.NaN;
            slopeLine.text = SlopeWords(slopeNow);
            slopeLine.color = slopeNow > MenuSettings.SlopeLimitDeg ? UiKit.Caution : UiKit.Muted;
            for (int i = 0; i < 2; i++)
            {
                for (int k = 0; k < 3; k++)
                {
                    var (word, tone) = live.Chip(i, k);
                    wandChips[i, k].Set(word, tone);
                }
                Flow(new[] { wandChips[i, 0], wandChips[i, 1], wandChips[i, 2] }, 16f);
            }
            var (aw, at) = live.Apart();
            apartChip.Set(aw, at);
            liveLine.text = live.Ok ? "" : UiCopy.MenuText(live.Check);
            var hubNow = tablet.Hub;
            var cams = MenuStatus.Cameras(hubNow != null ? hubNow.CameraState : null, tablet.Sensors != null ? tablet.Sensors.Boards : null);
            boardChip.Set(cams.Word, cams.Tone);
            FillCalThumbs(wands.Running || PreviewCalibrating);
            var views = ServiceViews;
            int people = views != null ? views.people_total : -1;
            nobodyChip.Set(people < 0 ? "Not known" : people == 0 || views.nobody ? "Clear" : people == 1 ? "1 in view" : $"{people} in view",
                people < 0 ? UiTone.Resting : people == 0 || views.nobody ? UiTone.Safe : UiTone.Caution);
            stageLine.text = wands.Running ? WandsCalibration.StageLine(wands.Stage) + "…"
                : Quest ? QuestStageLine : QuestStageLine;
            if (Quest) LayQuestCalibrate();
            TickQuestColumn();
            string key = (live.Ok1?.ToString() ?? "-") + (live.Ok4?.ToString() ?? "-");
            if (key != drawnGuide)
            {
                drawnGuide = key;
                DrawGuide(guide, live.Ok1, live.Ok4);
            }
        }

        public static string BoardLines(IList<BoardView> boards)
        {
            if (boards == null || boards.Count == 0) return "No camera's reading yet: start the camera service on Status.";
            var lines = new List<string>();
            foreach (var b in boards)
            {
                if (b == null) continue;
                string name = UiCopy.DeviceName(b.Name);
                string dot = UiKit.Tinted("●", b.Readable ? (b.Whole ? UiKit.Safe : UiKit.Caution) : UiKit.High);
                string state = !b.Seen ? "no picture" : b.Readable ? (b.Whole ? $"{b.Points} of {b.PointsOf} points" : $"{b.Points} of {b.PointsOf} points, runs off an edge") : $"not readable ({b.Points} of {b.PointsOf} points)";
                lines.Add($"{dot} {name}: {state}");
            }
            return string.Join("\n", lines);
        }

        // The wands' current pose: chip texts, first fit problem and corner checks
        public sealed class WandsNow
        {
            public bool LeftSeen, RightSeen, Moving, Ok;
            public bool? Ok1, Ok4;
            public WandBoardFit.Result Fit;
            public string Check = "";

            bool Placed => Fit != null && Fit.Corner1Wand.Length > 0;

            public (string, UiTone) Chip(int row, int chip)
            {
                bool seen = Placed || (row == 0 ? LeftSeen : RightSeen);
                if (chip == 0) return seen ? ("Seen", UiTone.Safe) : ("Not seen", UiTone.High);
                if (!seen || !Placed) return (chip == 1 ? "Flat" : "Along the edge", UiTone.Resting);
                if (chip == 1)
                {
                    bool flat = Mathf.Abs(Fit.PitchDeg[row] - WandBoardFit.RestPitchDeg) <= WandBoardFit.PitchToleranceDeg && Mathf.Abs(Fit.RollDeg[row]) <= WandBoardFit.RollToleranceDeg;
                    return flat ? ("Flat", UiTone.Safe) : ("Not flat", UiTone.Caution);
                }
                float toe = Fit.ToeIn[row], other = Fit.ToeIn[1 - row];
                bool along = toe >= WandBoardFit.ToeInMinDeg && toe <= WandBoardFit.ToeInMaxDeg && Mathf.Abs(toe - other) <= WandBoardFit.ParallelToleranceDeg;
                return along ? ("Along the edge", UiTone.Safe)
                    : ($"{Mathf.Abs(toe - WandBoardFit.ToeInDeg).ToString("0", CultureInfo.InvariantCulture)}° off the edge", UiTone.Caution);
            }

            // The handle ends' distance
            public (string, UiTone) Apart()
            {
                if (Fit == null || float.IsNaN(Fit.ApartM)) return ("Not known", UiTone.Resting);
                float off = Mathf.Abs(Fit.ApartM - WandBoardFit.Length);
                return (Fit.ApartM.ToString("0.00", CultureInfo.InvariantCulture) + " m", off <= 0.02f ? UiTone.Safe : off <= 0.05f ? UiTone.Caution : UiTone.High);
            }
        }

        public static WandsNow LiveWands(SteamVrReader reader, WandTips tips, float slopeLimitDeg = WandBoardFit.DefaultSlopeLimitDeg)
        {
            if (reader == null || !reader.Answering) return new WandsNow { Check = VrCalibration.ReaderMissing };
            double t = SteamVrReader.Now;
            return LiveWands(reader.Between(t - 1.0, t), tips, slopeLimitDeg);
        }

        public static WandsNow LiveWands(IReadOnlyList<SteamVrReader.Reading> readings, WandTips tips, float slopeLimitDeg = WandBoardFit.DefaultSlopeLimitDeg)
        {
            var now = new WandsNow();
            var rest = new Dictionary<string, SteamVrSpace.Device>();
            foreach (string wand in new[] { "left", "right" })
            {
                var poses = new List<SteamVrSpace.Device>();
                if (readings != null) foreach (var r in readings) if (r.Devices != null && r.Devices.TryGetValue(wand, out var d)) poses.Add(d);
                if (!WandBoardFit.Rest(poses, out var mean, out float metres, out float degrees)) continue;
                if (wand == "left") now.LeftSeen = true;
                else now.RightSeen = true;
                if (!WandBoardFit.Still(metres, degrees))
                {
                    now.Moving = true;
                    continue;
                }
                rest[wand] = mean;
            }
            if (!now.LeftSeen || !now.RightSeen)
            {
                now.Check = WandBoardFit.NotSeen(now.LeftSeen, now.RightSeen);
                return now;
            }
            if (now.Moving)
            {
                now.Check = "Let go of the wands: they are read lying still.";
                return now;
            }
            now.Fit = WandBoardFit.Fit(rest, tips, slopeLimitDeg);
            now.Ok = now.Fit.Ok;
            now.Check = now.Fit.Ok ? "" : now.Fit.Message;
            if (now.Fit.Corner1Wand.Length > 0)
            {
                bool Passes(int row) => now.Chip(row, 1).Item2 == UiTone.Safe && now.Chip(row, 2).Item2 == UiTone.Safe;
                now.Ok1 = Passes(0);
                now.Ok4 = Passes(1);
            }
            return now;
        }

        static string EndsLine(WandTips tips)
        {
            var have = new List<string>();
            if (tips != null)
                foreach (string w in new[] { "left", "right" })
                    if (tips.HandleOf(w) != null) have.Add(w);
            return have.Count == 2 ? "Both handle ends measured."
                : have.Count == 1 ? $"Only the {have[0]} handle end is measured."
                : "Handle ends not measured: 1 cm more error.";
        }

        UiShapes resultRing, placeView;
        TMP_Text resultHead, resultSentence, failLine;
        RectTransform failCard;
        UiShapes failBorder;
        readonly TMP_Text[] figures = new TMP_Text[3];
        static readonly string[] ResultChecks = { "Wands along the edge", "Handle ends apart", "Wands lying alike", "Floor slope", "Board read by every camera", "Headset read the board", "Sent to the posture service" };
        const int HeadsetRow = 5;
        readonly TMP_Text[] checkNames = new TMP_Text[ResultChecks.Length], checkValues = new TMP_Text[ResultChecks.Length], checkTols = new TMP_Text[ResultChecks.Length];
        readonly UiShapes[] checkMarks = new UiShapes[ResultChecks.Length];
        readonly Image[] checkLines = new Image[ResultChecks.Length];
        const float ResultW = 600f, CheckTop = 228f, CheckH = 41f, PlaceDrawW = 300f, PlaceDrawH = 168f;

        void BuildResult(RectTransform rt)
        {
            resultView = UiKit.Rect(rt, "Result", Vector2.zero, new Vector2(BodyWidth, BodyHeight));
            float w = ResultW;
            var card = UiKit.Card(resultView, "Result Card", Vector2.zero, new Vector2(w, BodyHeight), UiKit.Surface, 20f).transform;
            resultRing = UiKit.Shapes(card, "Ring", new Vector2(28f, 28f), new Vector2(56f, 56f));
            resultHead = UiKit.OneLine(card, "Headline", "", new Vector2(100f, 26f), new Vector2(w - 128f, 38f), 30f, UiKit.Text, true);
            resultSentence = UiKit.Paragraph(card, "Sentence", "", new Vector2(100f, 68f), new Vector2(w - 128f, 44f), 14f, Text2);
            resultSentence.lineSpacing = 0f;
            string[] labels = { "expected position error", "expected turn error", "cameras read the board" };
            float col = (w - 56f) / 3f;
            for (int i = 0; i < 3; i++)
            {
                figures[i] = UiKit.OneLine(card, "Figure " + i, "", new Vector2(28f + i * col, 132f), new Vector2(col, 46f), 38f, UiKit.Text, true);
                figures[i].alignment = TextAlignmentOptions.Center;
                var label = UiKit.OneLine(card, "Figure Label " + i, labels[i], new Vector2(28f + i * col, 180f), new Vector2(col, 16f), 12f, UiKit.Muted);
                label.alignment = TextAlignmentOptions.Center;
            }
            for (int i = 0; i < ResultChecks.Length; i++)
            {
                float y = CheckTop + i * CheckH;
                checkLines[i] = UiKit.Divider(card, new Vector2(28f, y), w - 56f);
                checkMarks[i] = UiKit.Shapes(card, "Mark " + i, new Vector2(28f, y + (CheckH - 28f) / 2f), new Vector2(28f, 28f));
                checkMarks[i].Feather = 0.5f;
                checkNames[i] = UiKit.Paragraph(card, "Check " + i, ResultChecks[i], new Vector2(68f, y + 1f), new Vector2(236f, CheckH - 2f), 14f, UiKit.Text, TextAlignmentOptions.MidlineLeft);
                UiKit.SemiBold(checkNames[i]);
                checkNames[i].lineSpacing = 0f;
                checkValues[i] = UiKit.OneLine(card, "Value " + i, "", new Vector2(308f, y + 1f), new Vector2(88f, CheckH - 2f), 14f, UiKit.Text, true, TextAlignmentOptions.MidlineRight);
                checkTols[i] = UiKit.Paragraph(card, "Tolerance " + i, "", new Vector2(404f, y + 1f), new Vector2(w - 28f - 404f, CheckH - 2f), 12f, UiKit.Muted, TextAlignmentOptions.MidlineRight);
                checkTols[i].lineSpacing = 0f;
            }
            var next = UiKit.Button(card, "Next", "Next: Real objects", new Vector2(28f, BodyHeight - 28f - 48f), new Vector2(200f, 48f), UiVariant.Primary, () => Open(Section.Objects), 15f, 12f);
            float nextW = FitButton(next);
            UiKit.Button(card, "Again", "Calibrate again", new Vector2(28f + nextW + 12f, BodyHeight - 28f - 48f), new Vector2(160f, 48f), UiVariant.MenuSecondary, HideResult, 15f, 12f);
            FitButton(card.Find("Again").GetComponent<Button>());

            float x = w + 16f, rw = BodyWidth - x;
            var place = UiKit.Card(resultView, "Placement", new Vector2(x, 0f), new Vector2(rw, 296f), UiKit.Surface, 16f).transform;
            UiKit.OneLine(place, "Title", "Placement", new Vector2(18f, 16f), new Vector2(rw - 36f, 22f), 16f, UiKit.Text, true);
            var inset = UiKit.Card(place, "Drawing Card", new Vector2(18f, 48f), new Vector2(rw - 36f, PlaceDrawH), UiKit.Inset, 10f);
            inset.gameObject.AddComponent<RectMask2D>();
            placeView = UiKit.Shapes(inset.transform, "Drawing", Vector2.zero, new Vector2(rw - 36f, PlaceDrawH));
            var placeLine = UiKit.Paragraph(place, "Line", "Redo only when a camera or the board moves.", new Vector2(18f, 48f + PlaceDrawH + 14f), new Vector2(rw - 36f, 40f), 14f, Text2);
            placeLine.lineSpacing = 0f;
            failCard = UiKit.Rect(resultView, "What To Do", new Vector2(x, 312f), new Vector2(rw, 120f));
            failBorder = UiKit.Shapes(failCard, "Border", Vector2.zero, new Vector2(rw, 120f));
            UiKit.OneLine(failCard, "Title", "What to do", new Vector2(18f, 16f), new Vector2(rw - 36f, 22f), 16f, UiKit.Text, true);
            failLine = UiKit.Paragraph(failCard, "Line", "", new Vector2(18f, 46f), new Vector2(rw - 36f, 60f), 14f, Text2);
            failLine.lineSpacing = 0f;
            BuildQuestResult(resultView, x, rw);
            BuildQuestResultColumn(resultView, x, rw);
        }

        // The section's line stays while the result shows
        void ShowResult()
        {
            showingResult = true;
            guideView.gameObject.SetActive(false);
            resultView.gameObject.SetActive(true);
            FillResult();
        }

        void HideResult()
        {
            previewing = false;
            showingResult = false;
            resultView.gameObject.SetActive(false);
            guideView.gameObject.SetActive(true);
        }

        bool previewing, previewDone;
        WandBoardFit.Result previewFit;
        BoardResult previewBoard;
        UiTone previewTone;
        string previewLine = "", previewRoomLine = "", previewSideLine = "";
        DateTime? previewFinished;
        Vector3? previewKinect;
        List<Vector3> previewBounds, previewBases;

        public void CloseResult() => HideResult();

        // For the tests' pictures
        public void PreviewTask(int index)
        {
            if (index < 0)
            {
                chosenTaskIndex = -1;
                chosenTask = chosenTaskId = "";
                FillTrainee();
            }
            else ChooseTask(index);
        }

        public void PreviewResult(WandBoardFit.Result fit, BoardResult board, bool calibrated, UiTone tone, string line, DateTime finished,
            Vector3? kinect = null, List<Vector3> bounds = null, List<Vector3> bases = null, string roomLine = "", string sideLine = "")
        {
            previewRoomLine = roomLine ?? "";
            previewSideLine = sideLine ?? "";
            previewBounds = bounds;
            previewBases = bases;
            previewing = true;
            previewFit = fit;
            previewBoard = board;
            previewDone = calibrated;
            previewTone = tone;
            previewLine = line ?? "";
            previewFinished = finished;
            previewKinect = kinect;
            ShowResult();
        }

        void FillResult()
        {
            var fit = previewing ? previewFit : wands.Fit;
            var board = previewing ? previewBoard : wands.Board;
            bool done = previewing ? previewDone : wands.Calibrated;
            var resultTone = previewing ? previewTone : wands.Tone;
            string resultLine = previewing ? previewLine : wands.Line;
            string roomLine = previewing ? previewRoomLine : wands.RoomLine;
            string sideLine = previewing ? previewSideLine : wands.SideLine;
            var finished = previewing ? previewFinished : wands.Finished;
            bool warned = done && resultTone != UiTone.Safe;
            var questWords = QuestResultWords(QuestRead, QuestErrorM, HeadsetLinkStatus.PressMessage);
            if (Quest && done && !warned) warned = questWords.warned;
            string Inv(float v, string f) => float.IsNaN(v) ? "–" : v.ToString(f, CultureInfo.InvariantCulture);
            resultRing.Clear();
            var tone = done && !warned ? UiKit.Safe : UiKit.Caution;
            resultRing.Disc(new Vector2(28f, 28f), 28f, UiKit.ToneFill(done && !warned ? UiTone.Safe : UiTone.Caution));
            resultRing.Ring(new Vector2(28f, 28f), 26f, 3f, tone);
            if (done && !warned)
            {
                resultRing.Line(new Vector2(17f, 29f), new Vector2(25f, 37f), 4f, tone);
                resultRing.Line(new Vector2(25f, 37f), new Vector2(40f, 20f), 4f, tone);
            }
            else resultRing.Line(new Vector2(28f, 16f), new Vector2(28f, 32f), 4f, tone);
            resultRing.Commit();
            resultHead.text = done ? (warned ? "Calibrated, with a warning" : "Calibrated") : "Not calibrated";
            string lead = (roomLine + " " + sideLine).Trim();
            resultSentence.text = done && !warned
                ? (Quest ? QuestResultSentence(lead, QuestRead, QuestErrorM)
                    : lead.Length > 0 ? lead + " The board can be put away." : "The cameras, the board and the room agree. The board can be put away.")
                : UiCopy.MenuText(UiCopy.Clean(resultLine));
            if (Quest && done && resultTone == UiTone.Safe)
            {
                LayQuestResultHead();
                resultHead.text = questWords.heading;
                resultSentence.text = questWords.line;
            }
            resultSentence.fontSize = resultSentence.text.Length > 150 ? 12f : 14f;
            int found = 0, all = 0;
            if (board != null && board.cameras != null)
                foreach (var c in board.cameras)
                {
                    all++;
                    if (c != null && c.found) found++;
                }
            figures[0].text = fit != null ? Inv(fit.ExpectedErrorCm, "0.0") + " cm" : "–";
            figures[1].text = fit != null ? Inv(fit.ExpectedTurnDeg, "0.0") + "°" : "–";
            figures[2].text = all > 0 ? $"{found} of {all}" : "–";
            // Quest figures, from the cameras' count
            QuestFigures();
            bool Ok(string key) => fit != null && fit.Checks.Exists(c => c.Key == key && c.Ok);
            var rows = new (string value, string tol, bool ok)[]
            {
                (fit != null ? Inv(Mathf.Abs(fit.ToeIn[0] - fit.ToeIn[1]), "0.0") + "°" : "–", "within " + WandBoardFit.ParallelToleranceDeg.ToString("0.0", CultureInfo.InvariantCulture) + "°", Ok("parallel") && Ok("flush")),
                (fit != null ? Inv(fit.ApartM, "0.000") + " m" : "–", "board " + WandBoardFit.Length.ToString("0.000", CultureInfo.InvariantCulture) + " m", Ok("apart")),
                (fit != null ? Inv(Mathf.Abs(fit.AlikeM) * 1000f, "0.0") + " mm" : "–", "within " + (WandBoardFit.AlikeTolerance * 1000f).ToString("0.0", CultureInfo.InvariantCulture) + " mm", Ok("alike") && Ok("flat")),
                (fit != null ? Inv(fit.TiltDeg, "0.0") + "°" : "–", "within " + (fit != null ? fit.SlopeLimitDeg : MenuSettings.SlopeLimitDeg).ToString("0", CultureInfo.InvariantCulture) + "°", Ok("slope")),
                (all > 0 ? $"{found} of {all}" : "–", board != null && board.KinectFound ? "same reading" : "the Kinect must read it", board != null && board.KinectFound && found == all),
                BoardReadRow(QuestRead, QuestErrorM),
                (done && finished.HasValue ? finished.Value.ToString("HH:mm", CultureInfo.InvariantCulture) : "not sent", done ? "saved, the four corners" : "", done),
            };
            if (Quest)
            {
                int qFound = 0, qAll = 0;
                if (board != null && board.cameras != null)
                    foreach (var c in board.cameras)
                    {
                        qAll++;
                        if (c != null && c.found) qFound++;
                    }
                rows = QuestRows(QuestRead, QuestErrorM, HeadsetLinkStatus.PressMessage, qFound, qAll,
                    board != null && board.KinectFound, QuestSetup.AnchorsLearnedCount, done, finished);
            }
            int at = 0;
            for (int i = 0; i < ResultChecks.Length; i++)
            {
                bool shown = Quest ? i < QuestRowNames.Length : i != HeadsetRow;
                string name = Quest && shown ? QuestRowNames[i] : ResultChecks[i];
                if (checkNames[i].text != name) checkNames[i].text = name;
                foreach (var part in new Component[] { checkLines[i], checkMarks[i], checkNames[i], checkValues[i], checkTols[i] })
                    if (part.gameObject.activeSelf != shown) part.gameObject.SetActive(shown);
                if (!shown) continue;
                float y = CheckTop + at++ * CheckH;
                checkLines[i].rectTransform.anchoredPosition = new Vector2(28f, -y);
                checkMarks[i].rectTransform.anchoredPosition = new Vector2(28f, -(y + (CheckH - 28f) / 2f));
                checkNames[i].rectTransform.anchoredPosition = new Vector2(68f, -(y + 1f));
                checkValues[i].rectTransform.anchoredPosition = new Vector2(308f, -(y + 1f));
                checkTols[i].rectTransform.anchoredPosition = new Vector2(404f, -(y + 1f));
            }
            for (int i = 0; i < rows.Length; i++)
            {
                checkValues[i].text = rows[i].value;
                checkTols[i].text = rows[i].tol;
                checkNames[i].color = rows[i].ok ? UiKit.Text : UiKit.Caution;
                var g = checkMarks[i];
                g.Clear();
                Color c = rows[i].ok ? UiKit.Safe : UiKit.Caution;
                g.Disc(new Vector2(14f, 14f), 13.5f, UiKit.ToneFill(rows[i].ok ? UiTone.Safe : UiTone.Caution));
                g.Ring(new Vector2(14f, 14f), 13f, 1.5f, c);
                if (rows[i].ok)
                {
                    g.Line(new Vector2(8.5f, 14.5f), new Vector2(12.5f, 18.5f), 2f, c);
                    g.Line(new Vector2(12.5f, 18.5f), new Vector2(19.5f, 10f), 2f, c);
                }
                else
                {
                    g.Line(new Vector2(14f, 8f), new Vector2(14f, 16f), 2f, c);
                    g.Disc(new Vector2(14f, 20f), 1.3f, c);
                }
                g.Commit();
            }
            var lines = new List<string>();
            string outcome = UiCopy.MenuText(UiCopy.Clean(resultLine));
            if ((!done || warned) && !(Quest && outcome.StartsWith("Calibrated", StringComparison.Ordinal))) lines.Add(outcome);
            if (peopleAtPress > 0 && !Quest) lines.Add("Someone is in the pictures: step out of the cameras' view and calibrate again.");
            bool questCards = FillQuestResult(done);
            float failTop = questCards ? questFailTop : 312f;
            bool failShown = !questCards || (!waysCard.gameObject.activeSelf && lines.Count > 0);
            if (FillQuestResultColumn(out float questTop))
            {
                failTop = questTop;
                failShown = lines.Count > 0;
            }
            if (failCard.gameObject.activeSelf != failShown) failCard.gameObject.SetActive(failShown);
            failCard.anchoredPosition = new Vector2(failCard.anchoredPosition.x, -failTop);
            if (lines.Count == 0) lines.Add("Nothing to do. If a check fails another time, this says what to change.");
            failLine.text = string.Join("\n\n", lines);
            float rw = failCard.sizeDelta.x;
            float lineH = Mathf.Max(18f, Mathf.Ceil(failLine.GetPreferredValues(failLine.text, rw - 36f, 0f).y) + 1f);
            lineH = Mathf.Min(lineH, BodyHeight - failTop - 46f - 18f);
            failLine.rectTransform.sizeDelta = new Vector2(rw - 36f, lineH);
            failCard.sizeDelta = new Vector2(rw, 46f + lineH + 18f);
            failBorder.rectTransform.sizeDelta = failCard.sizeDelta;
            DashedBox(failBorder, UiKit.LineStrong);
            var kinect = previewing ? previewKinect : (wands.KinectAfter.Known ? wands.KinectAfter.P : (Vector3?)null);
            DrawPlacement(fit != null && fit.Corners != null && fit.Corners.Length == 4 ? fit.Corners : null, kinect);
        }

        // The room as placed, from above
        void DrawPlacement(Vector3[] corners, Vector3? kinect)
        {
            var g = placeView;
            g.Clear();
            g.Feather = 0.5f;
            var reader = SteamVrReader.Active;
            List<Vector3> bounds;
            var bases = new List<Vector3>();
            var baseNames = new List<string>();
            if (previewing && (previewBounds != null || previewBases != null))
            {
                bounds = previewBounds;
                if (previewBases != null) foreach (var b in previewBases) { bases.Add(b); baseNames.Add(""); }
            }
            else
            {
                bounds = reader != null && reader.Answering ? reader.Bounds() : null;
                if (reader != null && reader.Answering && reader.Latest(out var r) && r.Devices != null)
                    foreach (var kv in r.Devices)
                        if (kv.Key.StartsWith("base", StringComparison.Ordinal))
                        {
                            bases.Add(SteamVrSpace.ToTracking(kv.Value.P));
                            baseNames.Add(kv.Key);
                        }
            }
            var vrPlace = ServiceViews != null ? ServiceViews.vr_placement : null;
            string movedBase = vrPlace != null && vrPlace.BaseMoved ? vrPlace.base_moved ?? "" : "";
            var board = new List<Vector3>();
            if (corners != null) foreach (var c in corners) board.Add(SteamVrSpace.ToTracking(c));
            Vector3? cam = kinect.HasValue ? SteamVrSpace.ToTracking(kinect.Value) : (Vector3?)null;
            var pts = new List<Vector2>();
            if (bounds != null) foreach (var p in bounds) pts.Add(new Vector2(p.x, p.z));
            foreach (var b in bases) pts.Add(new Vector2(b.x, b.z));
            foreach (var b in board) pts.Add(new Vector2(b.x, b.z));
            if (cam.HasValue) pts.Add(new Vector2(cam.Value.x, cam.Value.z));
            var size = g.rectTransform.sizeDelta;
            if (pts.Count == 0)
            {
                g.Commit();
                return;
            }
            Vector2 min = pts[0], max = pts[0];
            foreach (var p in pts) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            min -= Vector2.one * 0.4f;
            max += Vector2.one * 0.4f;
            float s = Mathf.Min((size.x - 24f) / Mathf.Max(0.5f, max.x - min.x), (size.y - 24f) / Mathf.Max(0.5f, max.y - min.y));
            Vector2 mid = (min + max) / 2f, centre = size / 2f;
            Vector2 At(Vector3 v) => centre + new Vector2((v.x - mid.x) * s, -(v.z - mid.y) * s);
            for (float gx = Mathf.Ceil(mid.x - centre.x / s); gx <= mid.x + centre.x / s; gx += 1f)
                g.Line(At(new Vector3(gx, 0f, mid.y - centre.y / s)), At(new Vector3(gx, 0f, mid.y + centre.y / s)), 1f, Grid, false);
            for (float gz = Mathf.Ceil(mid.y - centre.y / s); gz <= mid.y + centre.y / s; gz += 1f)
                g.Line(At(new Vector3(mid.x - centre.x / s, 0f, gz)), At(new Vector3(mid.x + centre.x / s, 0f, gz)), 1f, Grid, false);
            if (bounds != null && bounds.Count >= 3)
            {
                var loop = new List<Vector2>();
                foreach (var p in bounds) loop.Add(At(p));
                loop.Add(loop[0]);
                g.Polyline(loop, 2f, HiVis);
            }
            for (int i = 0; i < bases.Count; i++)
            {
                Vector2 at = At(bases[i]);
                Color c = movedBase.Length > 0 && baseNames[i] == movedBase ? UiKit.Caution : UiKit.Safe;
                BaseDiamond(g, at, c);
            }
            Vector2 boardMid = Vector2.zero;
            if (board.Count == 4)
            {
                var q = new Vector2[4];
                for (int i = 0; i < 4; i++)
                {
                    q[i] = At(board[i]);
                    boardMid += q[i] / 4f;
                }
                Vector2 Cell(float u, float v) => q[0] + (q[1] - q[0]) * u + (q[3] - q[0]) * v;
                for (int i = 0; i < 5; i++)
                    for (int j = 0; j < 7; j++)
                    {
                        Color c = (i + j) % 2 == 0 ? UiKit.Hex("#141B23") : UiKit.Hex("#EEF1F4");
                        Vector2 a = Cell(i / 5f, j / 7f), b = Cell((i + 1) / 5f, j / 7f), d = Cell((i + 1) / 5f, (j + 1) / 7f), e = Cell(i / 5f, (j + 1) / 7f);
                        g.Triangle(a, b, d, c);
                        g.Triangle(a, d, e, c);
                    }
                g.Polyline(new List<Vector2> { q[0], q[1], q[2], q[3], q[0] }, 1.5f, UiKit.Safe);
            }
            if (cam.HasValue)
            {
                Vector2 at = At(cam.Value);
                if (board.Count == 4)
                {
                    Vector2 d = boardMid - at;
                    float len = d.magnitude;
                    for (float t = 0f; t < len; t += 8f) g.Line(at + d * (t / len), at + d * (Mathf.Min(len, t + 4f) / len), 1.5f, UiKit.Safe, false);
                }
                CameraBox(g, at, HiVis);
            }
            g.Commit();
        }

        // Trainee and task

        const int TraineeRows = 7, TaskRows = 6;
        readonly List<Button> traineeRows = new List<Button>(), taskRows = new List<Button>();
        readonly List<TMP_Text> traineeTitles = new List<TMP_Text>(), traineeMetas = new List<TMP_Text>(), traineeInitials = new List<TMP_Text>();
        readonly List<TMP_Text> taskTitles = new List<TMP_Text>(), taskMetas = new List<TMP_Text>();
        TMP_InputField newTrainee;
        Button learnButton, teachButton;
        Button taskBack, taskOn;
        TMP_Text taskPageText, teachNote, trialSummary, trialSummaryMode;
        List<TraineeProfile> trainees = new List<TraineeProfile>();
        int taskFirst, chosenTaskIndex = -1;
        string chosenTask = "", chosenTaskId = "";
        bool teachMode, traineeWasShown;

        public int ChosenTaskIndex => chosenTaskIndex;
        public bool TeachChosen => teachMode;

        // A small switch of the menu's
        sealed class MenuSwitch
        {
            public Button Button;
            public Image Track, Knob, Pill;
            public TMP_Text Label, Value;
            public bool On;
        }

        readonly List<(Cue cue, MenuSwitch sw)> trialSwitches = new List<(Cue, MenuSwitch)>();
        List<Button> menuWandsUse;
        MenuSwitch spokenGo, predictHands, lookSelectSwitch, voiceControlSwitch;
        TMP_Text trialKeptFor, lookSecondsText;

        // A stepper's minus or plus, drawn, centred on its button
        static void StepGlyph(Button b, bool plus)
        {
            var g = UiKit.Shapes(b.transform, plus ? "Plus" : "Minus", Vector2.zero, new Vector2(24f, 24f));
            g.raycastTarget = false;
            g.Line(new Vector2(7f, 12f), new Vector2(17f, 12f), 2f, UiKit.Text, true);
            if (plus) g.Line(new Vector2(12f, 7f), new Vector2(12f, 17f), 2f, UiKit.Text, true);
            g.Commit();
        }

        // For the tests' pictures
        public bool PreviewCalibrating;

        // A group's label
        static void GroupLabel(Transform card, string words, float y, float w)
        {
            var t = UiKit.OneLine(card, words + " Label", words.ToUpperInvariant(), new Vector2(18f, y), new Vector2(w - 36f, 16f), 12f, UiKit.Muted, true);
            t.characterSpacing = 4f;
        }

        // A choice of a few words whose parts are sized to their words, its left edge at topLeft.x
        List<Button> SizedTrack(Transform parent, string name, Vector2 topLeft, float height, string[] words, System.Action<int> choose, float font)
        {
            var list = new List<Button>();
            var track = UiKit.Card(parent, name, topLeft, new Vector2(10f, height), UiKit.Surface2, 9f, UiKit.Line, 1f).rectTransform;
            float x = 3f;
            for (int i = 0; i < words.Length; i++)
            {
                int index = i;
                var b = UiKit.Button(track, words[i], words[i], new Vector2(x, 3f), new Vector2(60f, height - 6f), UiVariant.Switch, () => choose(index), font, 0f);
                var label = b.GetComponent<UiSkin>().Text;
                label.margin = Vector4.zero;
                label.enableAutoSizing = false;
                label.fontSize = font;
                label.fontStyle = TMPro.FontStyles.Bold;
                float wi = Mathf.Ceil(UiKit.TextWidth(words[i], font, true)) + 24f;
                UiKit.Place((RectTransform)b.transform, new Vector2(x, 3f), new Vector2(wi, height - 6f));
                list.Add(b);
                x += wi;
            }
            track.sizeDelta = new Vector2(x + 3f, height);
            return list;
        }

        MenuSwitch Switch(Transform parent, string name, string label, Vector2 at, float width, UnityEngine.Events.UnityAction onClick)
        {
            var sw = new MenuSwitch();
            var rt = UiKit.Rect(parent, name, at, new Vector2(width, 40f));
            var hit = rt.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            sw.Button = rt.gameObject.AddComponent<Button>();
            sw.Button.transition = Selectable.Transition.None;
            sw.Button.navigation = new Navigation { mode = Navigation.Mode.None };
            sw.Button.onClick.AddListener(onClick);
            sw.Label = UiKit.OneLine(rt, "Label", label, new Vector2(0f, 0f), new Vector2(width - 50f, 40f), 14f, UiKit.Text);
            UiKit.SemiBold(sw.Label);
            sw.Track = UiKit.Block(rt, "Track", new Vector2(width - 36f, 10f), new Vector2(36f, 20f), UiKit.LineStrong, 10f);
            sw.Knob = UiKit.Circle(rt, "Knob", new Vector2(width - 34f, 12f), 16f, UiKit.Muted);
            return sw;
        }

        static void SetSwitch(MenuSwitch sw, bool on, bool usable)
        {
            sw.On = on;
            float w = ((RectTransform)sw.Button.transform).sizeDelta.x;
            sw.Track.color = on ? UiKit.Accent : UiKit.LineStrong;
            sw.Knob.color = on ? UiKit.AccentInk : UiKit.Muted;
            UiKit.Place(sw.Knob.rectTransform, new Vector2(on ? w - 18f : w - 34f, 12f), new Vector2(16f, 16f));
            sw.Label.color = usable ? UiKit.Text : UiKit.Muted;
            sw.Button.interactable = usable;
        }

        const float LookDial = 40f, LookButton = 30f;

        void BuildTrainee(RectTransform rt)
        {
            float w = (BodyWidth - 32f) / 3f, h = BodyHeight;
            var who = UiKit.Card(rt, "Trainee", Vector2.zero, new Vector2(w, h), UiKit.Surface, 16f).transform;
            UiKit.OneLine(who, "Title", "Trainee", new Vector2(18f, 18f), new Vector2(w - 36f, 22f), 16f, UiKit.Text, true);
            for (int i = 0; i < TraineeRows; i++)
            {
                int row = i;
                var b = UiParts.Row(who, "Trainee " + i, new Vector2(18f, 52f + i * 70f), new Vector2(w - 36f, 64f), () => ChooseTrainee(row), out var tt, out var tm, 60f, 15f, 12f);
                UiKit.SetVariant(b, UiVariant.Row);
                tt.fontStyle = FontStyles.Bold;
                UiKit.Circle(b.transform, "Initial Disc", new Vector2(12f, 14f), 36f, UiKit.Surface3);
                var init = UiKit.OneLine(b.transform, "Initial", "", new Vector2(12f, 14f), new Vector2(36f, 36f), 15f, UiKit.Text, true);
                init.alignment = TextAlignmentOptions.Center;
                traineeRows.Add(b);
                traineeTitles.Add(tt);
                traineeMetas.Add(tm);
                traineeInitials.Add(init);
            }
            var add = UiKit.Button(who, "Add Trainee", "New trainee", new Vector2(0f, h - 18f - 40f), new Vector2(120f, 40f), UiVariant.MenuSecondary, () => AddTrainee(newTrainee.text), 13f, 10f);
            float addW = FitButton(add, 100f);
            ((RectTransform)add.transform).anchoredPosition = new Vector2(w - 18f - addW, -(h - 18f - 40f));
            newTrainee = UiKit.Input(who, "New Trainee", "Name", new Vector2(18f, h - 18f - 40f), new Vector2(w - 36f - addW - 8f, 40f), 14f, false);
            newTrainee.onSubmit.AddListener(AddTrainee);
            traineeAdded = UiKit.OneLine(who, "Trainee Added", "", new Vector2(18f, h - 18f - 40f - 8f - 18f), new Vector2(w - 36f, 18f), 12f, UiKit.Safe);
            newTrainee.onValueChanged.AddListener(v =>
            {
                if (!string.IsNullOrEmpty(v) && traineeAdded.text.Length > 0) traineeAdded.text = "";
            });

            var what = UiKit.Card(rt, "Task", new Vector2(w + 16f, 0f), new Vector2(w, h), UiKit.Surface, 16f).transform;
            UiKit.OneLine(what, "Title", "Task", new Vector2(18f, 18f), new Vector2(w - 36f, 22f), 16f, UiKit.Text, true);
            var track = UiKit.Card(what, "Learn Teach", new Vector2(18f, 52f), new Vector2(w - 36f, 42f), UiKit.Surface2, 11f, UiKit.Line, 1f).transform;
            float half = (w - 36f - 6f) / 2f;
            learnButton = UiKit.Button(track, "Learn", "Learn", new Vector2(3f, 3f), new Vector2(half, 36f), UiVariant.Picked, () => ChooseMode(0), 13f, 8f);
            teachButton = UiKit.Button(track, "Teach", "Teach", new Vector2(3f + half, 3f), new Vector2(half, 36f), UiVariant.Switch, () => ChooseMode(1), 13f, 8f);
            for (int i = 0; i < TaskRows; i++)
            {
                int row = i;
                var b = UiParts.Row(what, "Task " + i, new Vector2(18f, 108f + i * 70f), new Vector2(w - 36f, 64f), () => ChooseTask(taskFirst + row), out var kt, out var km, 16f, 15f, 12f);
                kt.fontStyle = FontStyles.Bold;
                taskRows.Add(b);
                taskTitles.Add(kt);
                taskMetas.Add(km);
            }
            taskBack = UiKit.Button(what, "Tasks Back", "Previous", new Vector2(18f, h - 18f - 34f - 46f), new Vector2(90f, 34f), UiVariant.Link, () => { taskFirst = Mathf.Max(0, taskFirst - TaskRows); FillTrainee(); }, 13f, 8f);
            taskOn = UiKit.Button(what, "Tasks On", "Next", new Vector2(w - 18f - 90f, h - 18f - 34f - 46f), new Vector2(90f, 34f), UiVariant.Link, () => { taskFirst += TaskRows; FillTrainee(); }, 13f, 8f);
            taskPageText = UiKit.OneLine(what, "Tasks Page", "", new Vector2(108f, h - 18f - 34f - 46f), new Vector2(w - 216f, 34f), 12f, UiKit.Muted);
            taskPageText.alignment = TextAlignmentOptions.Center;
            teachNote = UiKit.Paragraph(what, "Teach Note", "Teach records a new task. Its objects come from Real objects.", new Vector2(18f, h - 18f - 36f), new Vector2(w - 36f, 36f), 12f, UiKit.Muted);
            teachNote.lineSpacing = 0f;

            var trial = UiKit.Card(rt, "In The Headset", new Vector2(2f * (w + 16f), 0f), new Vector2(w, h), UiKit.Surface, 16f).transform;
            UiKit.OneLine(trial, "Title", "In the headset", new Vector2(18f, 18f), new Vector2(w - 36f, 22f), 16f, UiKit.Text, true);
            trialKeptFor = UiKit.Paragraph(trial, "Line", "Changeable in the headset too.", new Vector2(18f, 44f), new Vector2(w - 36f, 32f), 12f, UiKit.Muted);
            trialKeptFor.lineSpacing = 0f;
            GroupLabel(trial, "Cues", 82f, w);
            var cues = new[] { Cue.HeadsUp, Cue.VoiceGuide, Cue.Corrections, Cue.Guide, Cue.ColoursOnYou, Cue.OnBody };
            float y = 100f;
            foreach (var cue in cues)
            {
                var c = cue;
                bool indent = cue == Cue.Corrections;
                var sw = Switch(trial, "Switch " + cue, CueSwitches.Label(cue), new Vector2(indent ? 38f : 18f, y), w - 36f - (indent ? 20f : 0f), () => ToggleTrialCue(c));
                if (indent)
                {
                    sw.Pill = UiKit.Block(sw.Button.transform, "Threshold Pill", new Vector2(0f, 9f), new Vector2(44f, 22f), UiKit.Surface3, 8f);
                    sw.Pill.raycastTarget = false;
                    sw.Value = UiKit.OneLine(sw.Pill.transform, "Threshold", "", Vector2.zero, new Vector2(44f, 22f), 12f, UiKit.AccentHover, true);
                    sw.Value.alignment = TextAlignmentOptions.Center;
                }
                trialSwitches.Add((cue, sw));
                y += 40f;
            }
            spokenGo = Switch(trial, "Switch Go", "Say “Go” after the count", new Vector2(18f, y), w - 36f, () =>
            {
                MenuSettings.SetSpokenGo(!MenuSettings.Current.spoken_go);
                FillTrainee();
            });
            y += 40f;
            predictHands = Switch(trial, "Switch Predict", "Predict hands", new Vector2(18f, y), w - 36f, () =>
            {
                MenuSettings.SetPredictHands(!MenuSettings.Current.predict_hands);
                FillTrainee();
            });
            y += 40f;
            GroupLabel(trial, "Hands-free", y + 8f, w);
            y += 26f;
            var wandsWord = UiKit.OneLine(trial, "Wands Word", "Wands", new Vector2(18f, y), new Vector2(w - 36f, 24f), 14f, UiKit.Text);
            UiKit.SemiBold(wandsWord);
            menuWandsUse = SizedTrack(trial, "Wands Use", new Vector2(18f, y + 26f), 32f, TrainerTablet.WandsUseWords, i =>
            {
                HandsOnlyMode.Choose(i == 1 ? HandsOnlyMode.Choice.On : i == 2 ? HandsOnlyMode.Choice.Off : HandsOnlyMode.Choice.Auto);
                FillTrainee();
            }, 12f);
            y += 64f;
            lookSelectSwitch = Switch(trial, "Switch Look", "Look to select", new Vector2(18f, y), w - 36f, () =>
            {
                tablet.Flow?.SetLookSelect(!(tablet.Flow?.Cues.lookSelect ?? true));
                FillTrainee();
            });
            float sx = w - 36f - 36f - 10f - 92f;
            StepGlyph(UiKit.Button(lookSelectSwitch.Button.transform, "Less", "", new Vector2(sx, 8f), new Vector2(24f, 24f), UiVariant.MenuSecondary, () => { tablet.Flow?.StepLookSeconds(-1); FillTrainee(); }, 14f, 6f), false);
            lookSecondsText = UiKit.OneLine(lookSelectSwitch.Button.transform, "Seconds", LookSelect.Words(LookSelect.DefaultSeconds), new Vector2(sx + 24f, 8f), new Vector2(44f, 24f), 13f, UiKit.AccentHover, true, TextAlignmentOptions.Center);
            StepGlyph(UiKit.Button(lookSelectSwitch.Button.transform, "More", "", new Vector2(sx + 68f, 8f), new Vector2(24f, 24f), UiVariant.MenuSecondary, () => { tablet.Flow?.StepLookSeconds(+1); FillTrainee(); }, 14f, 6f), true);
            lookSelectSwitch.Label.rectTransform.sizeDelta = new Vector2(sx - 6f, 40f);
            y += 40f;
            voiceControlSwitch = Switch(trial, "Switch Voice Control", "Voice control", new Vector2(18f, y), w - 36f, () =>
            {
                tablet.Flow?.SetVoiceControl(!(tablet.Flow?.Cues.voiceControl ?? true));
                FillTrainee();
            });
        }

        // A trial switch from the menu
        void ToggleTrialCue(Cue c)
        {
            var flow = tablet.Flow;
            if (flow == null) return;
            if (c == Cue.HeadsUp) flow.SetHeadsUp(!flow.Cues.headsUp);
            else
            {
                flow.SetCue(c, !flow.CueOn(c));
                flow.SaveCues();
            }
            FillTrainee();
        }

        void ChooseMode(int i)
        {
            teachMode = i == 1;
            FillTrainee();
        }

        void TickTrainee()
        {
            bool shown = own.TryGetValue(Section.Trainee, out var panel) && panel.gameObject.activeInHierarchy;
            if (shown && !traineeWasShown) FillTrainee();
            traineeWasShown = shown;
        }

        void FillTrainee()
        {
            var flow = tablet.Flow;
            try { trainees = ProfileStore.All(); }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] Trainees not read: " + e.Message);
                trainees = new List<TraineeProfile>();
            }
            string chosen = flow != null && flow.Trainee != null ? flow.Trainee.name : "";
            trainees = ChosenFirst(trainees, chosen);
            for (int i = 0; i < TraineeRows; i++)
            {
                bool show = i < trainees.Count;
                traineeRows[i].gameObject.SetActive(show);
                if (!show) continue;
                var p = trainees[i];
                traineeTitles[i].text = p.name;
                traineeInitials[i].text = p.name.Length > 0 ? char.ToUpperInvariant(p.name[0]).ToString() : "";
                traineeMetas[i].text = TraineeLine(p);
                UiKit.SetVariant(traineeRows[i], ProfileStore.SameName(p.name, chosen) ? UiVariant.Picked : UiVariant.Row);
            }
            int count = flow != null && !teachMode ? flow.Library.Count : 0;
            taskFirst = Mathf.Clamp(taskFirst, 0, Mathf.Max(0, (count - 1) / TaskRows * TaskRows));
            for (int i = 0; i < TaskRows; i++)
            {
                int index = taskFirst + i;
                bool show = index < count;
                taskRows[i].gameObject.SetActive(show);
                if (!show) continue;
                var t = flow.Library[index];
                taskTitles[i].text = string.IsNullOrWhiteSpace(t.title) ? "Untitled task" : t.title;
                taskMetas[i].text = UiCopy.TaskMeta(t.BuiltIn, t.author, t.steps.Count);
                UiKit.SetVariant(taskRows[i], index == chosenTaskIndex ? UiVariant.Picked : UiVariant.Row);
            }
            UiKit.SetVariant(learnButton, teachMode ? UiVariant.Switch : UiVariant.Picked);
            UiKit.SetVariant(teachButton, teachMode ? UiVariant.Picked : UiVariant.Switch);
            bool paged = count > TaskRows;
            taskBack.gameObject.SetActive(paged);
            taskOn.gameObject.SetActive(paged);
            taskBack.interactable = taskFirst > 0;
            taskOn.interactable = taskFirst + TaskRows < count;
            taskPageText.text = paged ? $"{taskFirst / TaskRows + 1} of {(count + TaskRows - 1) / TaskRows}" : "";
            var cues = flow != null ? flow.Cues : null;
            foreach (var (cue, sw) in trialSwitches)
            {
                bool on = cues != null && CueSwitches.Get(cues, cue);
                SetSwitch(sw, on, cues != null && CueSwitches.Usable(cues, cue));
                if (sw.Value != null)
                {
                    string deg = CueSwitches.Threshold(cues).ToString(CultureInfo.InvariantCulture) + "°";
                    if (sw.Value.text != deg)
                    {
                        sw.Value.text = deg;
                        float sww = ((RectTransform)sw.Button.transform).sizeDelta.x;
                        float pw = Mathf.Ceil(TextWidth(sw.Value, deg)) + 18f;
                        UiKit.Place((RectTransform)sw.Pill.transform, new Vector2(sww - 36f - 10f - pw, 9f), new Vector2(pw, 22f));
                        sw.Value.rectTransform.sizeDelta = new Vector2(pw, 22f);
                        sw.Label.rectTransform.sizeDelta = new Vector2(sww - 36f - 10f - pw - 8f, 40f);
                    }
                }
            }
            var chosenUse = HandsOnlyMode.Chosen;
            SetTrack(menuWandsUse, chosenUse == HandsOnlyMode.Choice.On ? 1 : chosenUse == HandsOnlyMode.Choice.Off ? 2 : 0);
            if (spokenGo != null) SetSwitch(spokenGo, MenuSettings.Current.spoken_go, true);
            if (predictHands != null) SetSwitch(predictHands, MenuSettings.Current.predict_hands, true);
            string who = flow != null && flow.Trainee != null ? flow.Trainee.name : "";
            if (trialKeptFor != null) trialKeptFor.text = who.Length == 0 ? "Changeable in the headset too." : $"Kept for {who}. Changeable in the headset too.";
            if (lookSelectSwitch != null) SetSwitch(lookSelectSwitch, cues == null || cues.lookSelect, cues != null);
            if (voiceControlSwitch != null) SetSwitch(voiceControlSwitch, cues == null || cues.voiceControl, cues != null);
            if (lookSecondsText != null) lookSecondsText.text = LookSelect.Words(cues != null ? cues.lookSeconds : LookSelect.DefaultSeconds);
        }

        // A trainee's line
        static string TraineeLine(TraineeProfile p)
        {
            if (p.SessionCount <= 0 && !p.LastSessionAt.HasValue) return "Not trained yet";
            string when = p.LastSessionAt.HasValue ? DayOf(p.LastSessionAt.Value) : "";
            string count = p.SessionCount == 1 ? "1 session" : $"{p.SessionCount} sessions";
            return when.Length > 0 ? when + " · " + count : count;
        }

        static string DayOf(DateTime t)
        {
            var today = DateTime.Today;
            if (t.Date == today) return "Today";
            if (t.Date == today.AddDays(-1)) return "Yesterday";
            return t.ToString("d MMM", CultureInfo.InvariantCulture);
        }

        void ChooseTrainee(int row)
        {
            if (row < 0 || row >= trainees.Count) return;
            tablet.UseTrainee(trainees[row]);
            var flow = tablet.Flow;
            if (flow != null && chosenTaskId.Length > 0)
            {
                chosenTaskIndex = -1;
                for (int i = 0; i < flow.Library.Count; i++) if (flow.Library[i].id == chosenTaskId) chosenTaskIndex = i;
                if (chosenTaskIndex < 0) chosenTask = chosenTaskId = "";
                else flow.SelectTask(chosenTaskIndex);
            }
            FillTrainee();
        }

        void ChooseTask(int index)
        {
            var flow = tablet.Flow;
            if (flow == null || index < 0 || index >= flow.Library.Count) return;
            chosenTaskIndex = index;
            var t = flow.Library[index];
            chosenTaskId = t.id ?? "";
            chosenTask = string.IsNullOrWhiteSpace(t.title) ? "Untitled task" : t.title;
            flow.SelectTask(index);
            FillTrainee();
        }

        // A trainee added or chosen by name
        public const string NamePlaceholder = "Name";
        TMP_Text traineeAdded;
        public string TraineeAddedLine => traineeAdded != null ? traineeAdded.text : "";
        public Color TraineeAddedColour => traineeAdded != null ? traineeAdded.color : Color.clear;

        public static string AddedTraineeWords(string name, bool already) =>
            already ? $"{name} was already here: selected." : $"Added {name}.";

        void AddTrainee(string text)
        {
            string name = (text ?? "").Trim();
            if (name.Length == 0) return;
            string said;
            Color colour;
            try
            {
                bool already = ProfileStore.Find(name) != null;
                var p = ProfileStore.Create(name);
                tablet.UseTrainee(p);
                newTrainee.SetTextWithoutNotify("");
                said = AddedTraineeWords(p.name, already);
                colour = already ? Text2 : UiKit.Safe;
                Debug.Log("[XRE] Trainee: " + said);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] Trainee not added: " + e.Message);
                said = "Not added: " + UiCopy.Clean(e.Message);
                colour = UiKit.Caution;
            }
            if (newTrainee.placeholder is TMP_Text ph && ph.text != NamePlaceholder) ph.text = NamePlaceholder;
            if (traineeAdded != null)
            {
                traineeAdded.text = said;
                traineeAdded.color = colour;
            }
            FillTrainee();
        }

        // The chosen trainee first, then the others as they are kept
        public static List<TraineeProfile> ChosenFirst(List<TraineeProfile> all, string chosen)
        {
            var list = new List<TraineeProfile>(all);
            int i = list.FindIndex(p => ProfileStore.SameName(p.name, chosen));
            if (i > 0)
            {
                var c = list[i];
                list.RemoveAt(i);
                list.Insert(0, c);
            }
            return list;
        }

        // Into the headset
        void StartChosenTraining()
        {
            var flow = tablet.Flow;
            if (teachMode && flow != null && flow.State == TrainingState.Menu) flow.StartTeach();
            else tablet.ShowTraining(chosenTaskIndex);
        }
    }
}
