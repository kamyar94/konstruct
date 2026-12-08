using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // Calibrate's second view, "Align with the box"
    public sealed partial class MainMenu
    {
        public const string AlignTab = AlignRules.Tab;
        public const float AlignAskSeconds = 0.5f, AlignSlowSeconds = 2f, AlignStillSpeed = 0.03f, AlignRowH = 42f, AlignRowsTop = 140f;

        enum AlignStage { Collect, Solving, Solved, Done }

        sealed class AlignRow
        {
            public Button Hit;
            public UiShapes Badge;
            public TextMeshProUGUI Number, Name, How;
            public MiniChip Chip;
            public Image Rule;
        }

        sealed class AlignCamRow
        {
            public TextMeshProUGUI Name, Before, After;
            public Image Rule;
        }

        RectTransform alignView, alignNeeds, alignContent, alignCollect, alignSolved, alignDone;
        readonly List<PlaceFeed> alignFeeds = new List<PlaceFeed>();
        readonly List<AlignRow> alignRows = new List<AlignRow>();
        readonly List<AlignCamRow> alignCamRows = new List<AlignCamRow>();
        RoomMap alignRoom;
        UiShapes alignRing;
        TextMeshProUGUI alignNeedsLine, alignOf, alignInstruction, alignStatus, alignSeconds, alignSolving, alignSolvedLine, alignRefineLine, alignDoneWords, alignUseLine;
        MiniChip alignSolvedChip, alignRefineChip;
        Button alignSolve, alignAgain, alignUse, alignKeep;
        readonly HoldRing alignHold = new HoldRing();
        readonly AlignSession alignSession = new AlignSession();
        AlignAnswer alignAnswer;
        SolveAnswer alignSolveAnswer;
        AlignStage alignStage;
        UnityWebRequest alignAsk, alignPost;
        string alignPostKind = "", alignSpotsKey = "", alignProblem = "", alignBase;
        string alignUseProblem = "";
        int alignPostSpot;
        float alignAskAt, alignProblemUntil;
        bool alignPreviewing, alignHoldFrozen;
        ObjectSpec alignPreviewBox;
        readonly List<(string name, string chip, int[] codes)> alignTileWhy = new List<(string, string, int[])>();
        string alignLogged = "";
        float alignLoggedAt = float.NegativeInfinity;
        public const float AlignLogSeconds = 5f;

        public AlignSession Align => alignSession;
        // For the tests
        public string AlignUseProblem => alignUseProblem;
        public bool AlignUseAvailable => alignUse != null && alignUse.gameObject.activeInHierarchy && alignUse.interactable;
        public void PreviewUseAnswer(bool answered, long code, string text) => UseAnswered(answered, code, text);
        // For the tests
        public int AlignMapShapes => alignRoom != null && alignRoom.Map != null ? alignRoom.Map.Count : 0;
        public int PlaceMapShapes => placeRoom != null && placeRoom.Map != null ? placeRoom.Map.Count : 0;
        public bool AlignShowing => OwnShowing(Section.Calibrate, AlignTab);

        // For the tests' pictures
        public void PreviewAlign(string alignJson, ObjectSpec box, int done = 0, string solveJson = null, bool finished = false)
        {
            alignPreviewing = alignJson != null;
            alignPreviewBox = box;
            alignAnswer = alignJson != null ? AlignAnswer.Parse(alignJson) : null;
            alignSpotsKey = "";
            alignSession.SetSpots(new List<Vector2>());
            alignStage = AlignStage.Collect;
            alignSolveAnswer = null;
            alignUseProblem = "";
            alignHold.Empty();
            alignHoldFrozen = false;
            if (!alignPreviewing) return;
            TickAlignSpots(true);
            for (int n = 1; n <= done && n <= alignSession.Count; n++) alignSession.Mark(n, 3, 7);
            if (solveJson != null)
            {
                alignSolveAnswer = SolveAnswer.Parse(solveJson);
                alignStage = finished ? AlignStage.Done : AlignStage.Solved;
                if (finished) alignDoneWords.text = "The new placements are in use.";
            }
        }

        // A spot's hold, as the tests' pictures show it
        public bool PreviewHold(float seconds, bool still, int cameras)
        {
            alignHoldFrozen = true;
            alignHold.Empty();
            return alignHold.Step(seconds, still, cameras);
        }
        public float HoldProgress => alignHold.Progress;

        void BuildAlign(RectTransform rt)
        {
            alignView = rt;
            alignNeeds = UiKit.Card(rt, "Needs A Box", new Vector2((BodyWidth - 560f) / 2f, 200f), new Vector2(560f, 180f), UiKit.Surface, 16f).rectTransform;
            UiKit.OneLine(alignNeeds, "Words", AlignRules.NeedsBoxWords, new Vector2(24f, 28f), new Vector2(512f, 28f), 18f, UiKit.Text, true);
            alignNeedsLine = UiKit.OneLine(alignNeeds, "Line", AlignRules.NeedsLine(null, false, null), new Vector2(24f, 62f), new Vector2(512f, 20f), 14f, UiKit.Muted);
            UiKit.Button(alignNeeds, "Open Real Objects", "Open Real objects", new Vector2(24f, 180f - 24f - 48f), new Vector2(200f, 48f), UiVariant.Primary, () => Open(Section.Objects), 15f, 12f);

            alignContent = UiKit.Rect(rt, "Align", Vector2.zero, new Vector2(BodyWidth, BodyHeight));
            for (int i = 0; i < 3; i++) alignFeeds.Add(BuildFeed(alignContent, i));

            var mapCard = UiKit.Card(alignContent, "Where To Put It", new Vector2(0f, PlaceCardY), new Vector2(PlaceCardW, PlaceCardH), UiKit.Surface, 16f).rectTransform;
            UiKit.OneLine(mapCard, "Title", "Where to put it", new Vector2(14f, 12f), new Vector2(300f, 22f), 16f, UiKit.Text, true);
            UiKit.OneLine(mapCard, "Line", AlignRules.SpotsLine, new Vector2(14f, 34f), new Vector2(PlaceCardW - 28f, 18f), 12f, UiKit.Muted);
            alignRoom = BuildRoomMap(mapCard);
            AlignLegend(mapCard, new Vector2(14f, 58f + PlaceMapH + 14f));

            var prog = UiKit.Card(alignContent, "Progress", new Vector2(PlaceCardW + 16f, PlaceCardY), new Vector2(PlaceCardW, PlaceCardH), UiKit.Surface, 16f).rectTransform;
            alignCollect = UiKit.Rect(prog, "Collect", Vector2.zero, new Vector2(PlaceCardW, PlaceCardH));
            alignOf = UiKit.OneLine(alignCollect, "Of", "", new Vector2(18f, 16f), new Vector2(300f, 20f), 14f, UiKit.Muted, true);
            alignInstruction = UiKit.Paragraph(alignCollect, "Instruction", "", new Vector2(18f, 40f), new Vector2(300f, 60f), 22f, UiKit.Text);
            alignInstruction.fontStyle = FontStyles.Bold;
            alignStatus = UiKit.OneLine(alignCollect, "Status", "", new Vector2(18f, 106f), new Vector2(320f, 20f), 14f, UiKit.Muted);
            alignRing = UiKit.Shapes(alignCollect, "Hold Ring", new Vector2(PlaceCardW - 18f - 96f, 12f), new Vector2(96f, 96f));
            alignRing.raycastTarget = false;
            alignSeconds = UiKit.OneLine(alignCollect, "Seconds", "", new Vector2(PlaceCardW - 18f - 96f, 42f), new Vector2(96f, 36f), 22f, UiKit.Text, true, TextAlignmentOptions.Center);
            UiKit.OneLine(alignCollect, "Hold", "Hold still: 3 s", new Vector2(PlaceCardW - 18f - 96f - 10f, 112f), new Vector2(116f, 18f), 12f, UiKit.Muted, false, TextAlignmentOptions.Center);
            for (int i = 0; i < AlignRules.SpotCount; i++)
            {
                int n = i + 1;
                float y = AlignRowsTop + i * AlignRowH;
                var r = new AlignRow();
                r.Hit = UiKit.Button(alignCollect, "Spot Row " + n, "", new Vector2(10f, y), new Vector2(PlaceCardW - 20f, AlignRowH), UiVariant.Row, () => AgainSpot(n), 14f, 8f);
                r.Badge = UiKit.Shapes(alignCollect, "Badge " + n, new Vector2(18f, y + (AlignRowH - 26f) / 2f), new Vector2(26f, 26f));
                r.Badge.raycastTarget = false;
                r.Number = UiKit.OneLine(alignCollect, "Number " + n, n.ToString(), new Vector2(18f, y + (AlignRowH - 26f) / 2f), new Vector2(26f, 26f), 13f, UiKit.Text, true, TextAlignmentOptions.Center);
                r.Name = UiKit.OneLine(alignCollect, "Name " + n, "Spot " + n, new Vector2(56f, y), new Vector2(70f, AlignRowH), 14f, UiKit.Text, true);
                r.How = UiKit.OneLine(alignCollect, "How " + n, "", new Vector2(130f, y), new Vector2(160f, AlignRowH), 14f, Text2);
                r.Chip = new MiniChip(alignCollect, "Chip " + n, PlaceCardW - 18f, y + (AlignRowH - MiniChip.Height) / 2f, true, 12f);
                if (i < AlignRules.SpotCount - 1) r.Rule = UiKit.Block(alignCollect, "Rule " + n, new Vector2(18f, y + AlignRowH), new Vector2(PlaceCardW - 36f, 1f), UiKit.Line, 0f);
                alignRows.Add(r);
            }
            UiKit.OneLine(alignCollect, "Solve Line", AlignRules.SolveLine, new Vector2(18f, AlignRowsTop + AlignRules.SpotCount * AlignRowH + 10f), new Vector2(PlaceCardW - 36f, 18f), 12f, UiKit.Muted);
            alignSolve = UiKit.Button(alignCollect, "Solve", "Solve", new Vector2(18f, PlaceCardH - 18f - 48f), new Vector2(120f, 48f), UiVariant.Primary, Solve, 15f, 12f);
            alignAgain = UiKit.Button(alignCollect, "Start Again", "Start again", new Vector2(150f, PlaceCardH - 18f - 48f), new Vector2(150f, 48f), UiVariant.Link, StartAlignAgain, 15f, 12f);
            alignSolving = UiKit.OneLine(alignCollect, "Solving", "Solving…", new Vector2(18f, PlaceCardH - 18f - 36f), new Vector2(300f, 24f), 15f, UiKit.Muted, true);

            alignSolved = UiKit.Rect(prog, "Solved", Vector2.zero, new Vector2(PlaceCardW, PlaceCardH));
            UiKit.OneLine(alignSolved, "Title", "Solved", new Vector2(18f, 14f), new Vector2(200f, 32f), 22f, UiKit.Text, true);
            alignSolvedChip = new MiniChip(alignSolved, "Chip", PlaceCardW - 18f, 18f, true, 12f);
            alignSolvedLine = UiKit.OneLine(alignSolved, "Line", "", new Vector2(18f, 54f), new Vector2(PlaceCardW - 36f, 20f), 14f, UiKit.Muted);
            for (int i = 0; i < 5; i++)
            {
                float y = 84f + i * 38f;
                var r = new AlignCamRow
                {
                    Name = UiKit.OneLine(alignSolved, "Camera " + i, "", new Vector2(18f, y), new Vector2(190f, 38f), 14f, UiKit.Text, true),
                    Before = UiKit.OneLine(alignSolved, "Before " + i, "", new Vector2(212f, y), new Vector2(120f, 38f), 13f, UiKit.Muted, false, TextAlignmentOptions.MidlineRight),
                    After = UiKit.OneLine(alignSolved, "After " + i, "", new Vector2(338f, y), new Vector2(112f, 38f), 14f, UiKit.Safe, true, TextAlignmentOptions.MidlineRight),
                };
                if (i < 4) r.Rule = UiKit.Block(alignSolved, "Rule " + i, new Vector2(18f, y + 38f), new Vector2(PlaceCardW - 36f, 1f), UiKit.Line, 0f);
                alignCamRows.Add(r);
            }
            alignUse = UiKit.Button(alignSolved, "Use These Placements", "Use these placements", new Vector2(18f, PlaceCardH - 18f - 48f), new Vector2(220f, 48f), UiVariant.Primary, UsePlacements, 15f, 12f);
            alignKeep = UiKit.Button(alignSolved, "Keep The Old Ones", "Keep the old ones", new Vector2(254f, PlaceCardH - 18f - 48f), new Vector2(196f, 48f), UiVariant.Link, KeepOldPlacements, 15f, 12f);
            alignUseLine = UiKit.Paragraph(alignSolved, "Use Problem", "", new Vector2(18f, PlaceCardH - 18f - 48f - 12f - 54f), new Vector2(PlaceCardW - 36f, 54f), 14f, UiKit.ToneText(UiTone.Caution));
            alignUseLine.gameObject.SetActive(false);

            alignDone = UiKit.Rect(prog, "Afterwards", Vector2.zero, new Vector2(PlaceCardW, PlaceCardH));
            alignDoneWords = UiKit.OneLine(alignDone, "Result", "", new Vector2(18f, 14f), new Vector2(PlaceCardW - 36f, 32f), 22f, UiKit.Text, true);
            UiKit.OneLine(alignDone, "Title", "On its own afterwards", new Vector2(18f, 70f), new Vector2(300f, 24f), 16f, UiKit.Text, true);
            alignRefineChip = new MiniChip(alignDone, "Chip", PlaceCardW - 18f, 70f, true, 12f);
            alignRefineLine = UiKit.Paragraph(alignDone, "Line", "", new Vector2(18f, 100f), new Vector2(PlaceCardW - 36f, 60f), 14f, Text2);
            UiKit.Button(alignDone, "Align Again", "Align again", new Vector2(18f, PlaceCardH - 18f - 48f), new Vector2(160f, 48f), UiVariant.Secondary, StartAlignAgain, 15f, 12f);
            alignSolved.gameObject.SetActive(false);
            alignDone.gameObject.SetActive(false);
        }

        void AlignLegend(RectTransform card, Vector2 at)
        {
            var g = UiKit.Shapes(card, "Legend Marks", at, new Vector2(PlaceMapW, 18f));
            string[] words = { "Done", "Now", "To do", "Seen by 2 or 3 cameras" };
            float x = 0f;
            for (int i = 0; i < words.Length; i++)
            {
                var c = new Vector2(x + 7f, 9f);
                if (i == 0) g.Ring(c, 6f, 1.6f, UiKit.Safe);
                else if (i == 1) g.Disc(c, 6f, UiKit.Accent);
                else if (i == 2) Dashed(g, Circle(c, 6f), 1.4f, UiKit.Muted);
                else Fill(g, Square(c, 6f, 0f), CoverColour(2));
                float tw = Mathf.Ceil(UiKit.TextWidth(words[i], 12f, false)) + 2f;
                UiKit.OneLine(card, "Legend " + i, words[i], at + new Vector2(x + 20f, 0f), new Vector2(tw, 18f), 12f, UiKit.Muted);
                x += 20f + tw + 16f;
            }
            g.Commit();
        }

        // A closed circle's points, for a dashed ring
        static List<Vector2> Circle(Vector2 c, float r, int n = 24)
        {
            var pts = new List<Vector2>(n + 1);
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                pts.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
            return pts;
        }

        string AlignAddress(string path)
        {
            alignBase ??= TrackingSettings.Load(TrackingSettings.DefaultPath).skeletons;
            return TrackingSettings.Join(alignBase ?? "http://127.0.0.1:8452", path);
        }

        // The Box to align with
        static bool Fitted(ObjectSpec o) => RealObjectRegistry.IsRegistered(o) && RealObjectRegistry.AllFitted(o);

        ObjectSpec AlignBox()
        {
            if (alignPreviewing) return alignPreviewBox;
            var spec = PlaceSpec();
            return Fitted(spec) ? spec : null;
        }

        // While aligning, the object chosen is a fitted one when the task has any
        void ChooseFittedBox()
        {
            if (Fitted(PlaceSpec())) return;
            int i = placeChoices.FindIndex(Fitted);
            if (i < 0 || i == placeChoice) return;
            placeChoice = i;
            placeAskAt = 0f;
            ChoosePlaceObject();
        }

        void TickAlign()
        {
            TickAlignPost();
            bool showing = alignView != null && AlignShowing;
            if (!showing)
            {
                if (Visible && !alignPreviewing)
                {
                    if (placeId.Length == 0) ChoosePlaceObject();
                    AskAlign(false);
                }
                return;
            }
            if (!alignPreviewing)
            {
                ChoosePlaceObject();
                ChooseFittedBox();
            }
            var box = AlignBox();
            bool needs = box == null;
            if (alignNeeds.gameObject.activeSelf != needs) alignNeeds.gameObject.SetActive(needs);
            if (alignContent.gameObject.activeSelf == needs) alignContent.gameObject.SetActive(!needs);
            if (needs)
            {
                var registered = alignPreviewing ? null : placeChoices.FirstOrDefault(RealObjectRegistry.IsRegistered);
                alignNeedsLine.text = AlignRules.NeedsLine(registered != null ? UiCopy.Clean(registered.name) : null, registered != null,
                    registered != null ? RealObjectRegistry.ToFit(registered) : null);
                return;
            }
            if (!alignPreviewing)
            {
                AskPlacement();
                AskAlign(true);
            }
            TickAlignSpots(false);
            var (seen, still, cams) = AlignBoxNow();
            if (alignHoldFrozen) { }
            else if (alignStage == AlignStage.Collect && alignSession.Now > 0 && alignSession.Now <= alignSession.Count && alignPost == null)
            {
                if (alignHold.Step(Time.unscaledDeltaTime, still, cams)) KeepSpot(alignSession.Now, cams);
            }
            else if (alignPost == null) alignHold.Empty();
            DrawAlignFeeds(box);
            DrawRoomMap(alignRoom, alignSession);
            WriteAlign(seen, still, cams);
            LogWhyNoSpot(seen, still, cams);
        }

        void LogWhyNoSpot(bool seen, bool still, int cams)
        {
            if (alignPreviewing || alignStage != AlignStage.Collect || alignSession.Now <= 0 || alignPost != null) return;
            if (seen && still && cams >= AlignRules.MinCameras) return;
            var (status, _) = AlignRules.Status(seen, still, cams);
            string key = status + "|" + string.Join("|", alignTileWhy.Select(t => t.name + t.chip));
            if (key == alignLogged || Time.unscaledTime - alignLoggedAt < AlignLogSeconds) return;
            alignLogged = key;
            alignLoggedAt = Time.unscaledTime;
            Debug.Log("[XRE] " + AlignRules.WhyNotLine(alignSession.Now, alignSession.Count, status, alignTileWhy, alignAnswer != null && alignAnswer.Still,
                alignAnswer != null ? alignAnswer.SeenCount : cams));
        }

        // The spots, from the coverage map, while none is kept yet
        void TickAlignSpots(bool force)
        {
            var v = boxPlaceView;
            if (v == null || !v.Map.Known) return;
            if (!force && (alignSession.DoneCount > 0 || alignStage != AlignStage.Collect)) return;
            var boundary = BoundaryOnMap();
            var stand = StandOnMap();
            int cells = 0;
            foreach (int n in v.Map.Cameras) cells = cells * 31 + n;
            string key = $"{v.Map.X0:0.00}|{v.Map.Y0:0.00}|{v.Map.Cols}|{v.Map.Rows}|{cells}|" + BoxPlacementView.Query(boundary, stand);
            if (key == alignSpotsKey && !force) return;
            alignSpotsKey = key;
            var spec = AlignBox();
            float foot = spec != null ? new Vector2(spec.Size.x, spec.Size.z).magnitude / 2f : 0.25f;
            alignSession.SetPlan(AlignRules.PlanSpots(v.Map, boundary, stand, foot));
            alignHold.Empty();
        }

        (bool seen, bool still, int cameras) AlignBoxNow()
        {
            if (alignAnswer != null)
            {
                int n = alignAnswer.SeenCount;
                return (n > 0, alignAnswer.Still, n);
            }
            var s = alignPreviewing ? null : ObjectService.Find(placeId);
            if (s == null || !s.Shown) return (false, false, 0);
            return (s.cameras > 0, s.Tracked && !s.moving && s.speed < AlignStillSpeed, s.cameras);
        }

        void AskAlign(bool fast)
        {
            if (alignAsk != null)
            {
                if (!alignAsk.isDone) return;
                alignAnswer = alignAsk.result == UnityWebRequest.Result.Success ? AlignAnswer.Parse(alignAsk.downloadHandler.text) : null;
                alignAsk.Dispose();
                alignAsk = null;
            }
            if (alignPreviewing || placeId.Length == 0 || Time.unscaledTime < alignAskAt) return;
            alignAskAt = Time.unscaledTime + (fast ? AlignAskSeconds : AlignSlowSeconds);
            alignAsk = UnityWebRequest.Get(AlignAddress("/align?id=" + Uri.EscapeDataString(placeId)));
            alignAsk.timeout = 2;
            alignAsk.SendWebRequest();
        }

        static UnityWebRequest PostJson(string url, string json, int timeout)
        {
            var r = new UnityWebRequest(url, "POST")
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = timeout,
            };
            r.SetRequestHeader("Content-Type", "application/json");
            r.SendWebRequest();
            return r;
        }

        string AlignBody(string extra = "") => "{\"id\": \"" + placeId.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"" + extra + "}";

        void Post(string kind, string path, string body, int timeout)
        {
            alignPost?.Dispose();
            alignPostKind = kind;
            alignPost = PostJson(AlignAddress(path), body, timeout);
        }

        void KeepSpot(int n, int cameras)
        {
            int reads = alignAnswer != null ? alignAnswer.Cameras.Where(c => c.Seen).Sum(c => c.Codes.Length) : 0;
            if (alignPreviewing)
            {
                SpotKept(n, cameras, reads);
                return;
            }
            alignPostSpot = n;
            Debug.Log($"[XRE] Align, spot {n} of {alignSession.Count}: held still 3 s, seen by {cameras} cameras; asking the skeleton service to keep it.");
            alignLogged = "";
            Post("spot", "/align/spot", AlignBody($", \"n\": {n}, \"height\": \"{(alignSession.Chest(n) ? "chest" : "floor")}\""), 10);
        }

        void SpotKept(int n, int cameras, int reads)
        {
            alignSession.Mark(n, cameras, reads);
            alignHold.Empty();
            UiSound.Click(null);
        }

        void AgainSpot(int n)
        {
            if (alignStage != AlignStage.Collect || !alignSession.IsDone(n)) return;
            alignSession.Again(n);
            alignHold.Empty();
        }

        void Solve()
        {
            if (!alignSession.CanSolve || alignPost != null) return;
            alignStage = AlignStage.Solving;
            if (!alignPreviewing) Post("solve", "/align/solve", AlignBody(), 120);
        }

        void UsePlacements()
        {
            if (alignPost != null) return;
            alignUseProblem = "";
            if (alignPreviewing) { AlignFinished(AlignRules.UsedWords); return; }
            Post("use", "/align/use", AlignBody(), 20);
        }

        void KeepOldPlacements()
        {
            if (alignPost != null) return;
            if (!alignPreviewing) Post("keep", "/align/reset", AlignBody(), 10);
            AlignFinished("The old placements are kept.");
        }

        void StartAlignAgain()
        {
            if (!alignPreviewing && alignPost == null) Post("reset", "/align/reset", AlignBody(), 10);
            alignSession.Reset();
            alignHold.Empty();
            alignSolveAnswer = null;
            alignUseProblem = "";
            alignStage = AlignStage.Collect;
            alignSpotsKey = "";
        }

        void AlignFinished(string words)
        {
            alignUseProblem = "";
            alignDoneWords.text = words;
            alignStage = AlignStage.Done;
        }

        void AlignSays(string problem)
        {
            alignProblem = problem;
            alignProblemUntil = Time.unscaledTime + 6f;
        }

        // The skeleton service's answers to the presses
        void TickAlignPost()
        {
            SendHeldSolveQuestion();
            if (alignPost == null || !alignPost.isDone) return;
            bool ok = alignPost.result == UnityWebRequest.Result.Success;
            long code = alignPost.responseCode;
            string text = alignPost.downloadHandler != null ? alignPost.downloadHandler.text : "";
            string kind = alignPostKind;
            alignPost.Dispose();
            alignPost = null;
            switch (kind)
            {
                case "spot":
                    {
                        var answer = ok ? MiniJson.Parse(text) as Dictionary<string, object> : null;
                        bool kept = answer != null && AlignAnswer.Bool(answer, "ok");
                        var spot = answer != null && answer.TryGetValue("spot", out object so) ? so as Dictionary<string, object> : null;
                        if (kept && spot != null)
                        {
                            SpotKept(alignPostSpot, (int)AlignJson.Num(spot, "cameras"), (int)AlignJson.Num(spot, "reads"));
                            Debug.Log($"[XRE] Align, spot {alignPostSpot} kept: {(int)AlignJson.Num(spot, "cameras")} cameras, {(int)AlignJson.Num(spot, "reads")} reads.");
                        }
                        else
                        {
                            alignHold.Empty();
                            string said = answer != null ? AlignJson.Str(answer, "message") : "";
                            AlignSays(said.Length > 0 ? said : ok ? "The skeleton service did not keep the spot." : "The skeleton service did not answer: " + ShortError(code));
                            Debug.Log($"[XRE] Align, spot {alignPostSpot} not kept: {alignProblem}");
                        }
                    }
                    break;
                case "solve":
                case "solve-wait":
                    if (ok && code == 202)
                    {
                        alignPostKind = "solve-wait";
                        alignPostHeld?.Dispose();
                        alignPostHeld = UnityWebRequest.Get(AlignAddress("/align/solve?id=" + Uri.EscapeDataString(placeId)));
                        alignPostHeld.timeout = 3;
                        alignPostWait = Time.unscaledTime + 1f;
                        alignStage = AlignStage.Solving;
                        break;
                    }
                    alignSolveAnswer = ok ? SolveAnswer.Parse(text) : null;
                    if (alignSolveAnswer != null && alignSolveAnswer.Ok)
                    {
                        alignStage = AlignStage.Solved;
                        Debug.Log($"[XRE] Align, solved: the cameras agree within {alignSolveAnswer.AgreeCm:0.0} cm{(alignSolveAnswer.Better ? "" : ", not better than now for every camera")}.");
                    }
                    else
                    {
                        alignStage = AlignStage.Collect;
                        AlignSays(alignSolveAnswer != null && alignSolveAnswer.Message.Length > 0 ? alignSolveAnswer.Message : "The solve did not finish: " + ShortError(code));
                        Debug.Log($"[XRE] Align, not solved: {alignProblem}");
                    }
                    break;
                case "use":
                    UseAnswered(ok, code, text);
                    break;
            }
        }

        UnityWebRequest alignPostHeld;
        float alignPostWait;

        void SendHeldSolveQuestion()
        {
            if (alignPostHeld == null || Time.unscaledTime < alignPostWait || alignPost != null) return;
            alignPost = alignPostHeld;
            alignPostHeld = null;
            alignPost.SendWebRequest();
        }

        static string ShortError(long code) => AlignRules.ShortError(code);

        // "Use these placements" answered
        void UseAnswered(bool answered, long code, string text)
        {
            var (written, words) = AlignRules.UseResult(answered, code, text);
            if (written) AlignFinished(words);
            else alignUseProblem = words;
            Debug.Log("[XRE] Align, Use these placements: " + (written ? "written." : "not written: " + words));
        }

        void DrawAlignFeeds(ObjectSpec box)
        {
            var hub = tablet.Hub;
            var state = hub != null ? hub.CameraState : null;
            var cams = state != null && state.cams != null ? state.cams.OrderBy(c => c != null && c.IsKinect ? 0 : 1).ToList() : new List<CameraEntry>();
            var latest = alignPreviewing ? placePreviewObjects : ObjectService.Latest;
            alignTileWhy.Clear();
            for (int i = 0; i < alignFeeds.Count; i++)
            {
                var f = alignFeeds[i];
                var cam = i < cams.Count ? cams[i] : null;
                int index = cam != null && state != null ? Array.IndexOf(state.cams, cam) + 1 : 0;
                f.Name.text = cam != null ? (cam.IsKinect ? "Kinect" : UiCopy.DeviceName(cam.Label)) : "";
                var tex = cam != null && hub != null ? hub.PictureOf(index, out _) : null;
                f.Picture.texture = tex;
                f.Picture.color = tex != null ? Color.white : Color.black;
                if (tex != null) FitIn(f.Picture.rectTransform, tex.width, tex.height, new Vector2(PlacePicW, PlacePicH));
                f.Note.text = cam == null ? "No camera" : tex == null ? "No picture" : "";
                var mc = latest != null && latest.cameras != null ? latest.cameras.FirstOrDefault(c => c != null && (c.index == index || (cam != null && c.source == cam.source))) : null;
                var ac = alignAnswer != null ? alignAnswer.Cameras.FirstOrDefault(c => c.Index == index) : null;
                var codes = mc != null && mc.markers != null && box != null ? mc.markers.Where(m => box.markers.Any(k => k.id == m)).ToArray() : new int[0];
                if (ac != null)
                {
                    bool picture = mc != null ? mc.age_ms >= 0 && mc.age_ms < 3000 : tex != null;
                    var fittedNow = mc != null && mc.boxes != null && box != null ? mc.boxes.FirstOrDefault(b => b != null && b.id == box.id) : null;
                    bool inPicture = fittedNow != null && mc.size != null && mc.size.Length >= 2 && AlignRules.InPicture(fittedNow.uv, mc.size[0], mc.size[1]);
                    var (word, tone) = AlignRules.TileChip(ac.Seen, ac.OffsetCm, ac.Codes.Length, picture, mc != null ? mc.state : "", codes.Length, inPicture);
                    f.Chip.Set(index > 0 ? word : "", tone);
                    f.Footer.text = ac.Seen ? AlignRules.Footer(ac.Codes, ac.Px) : AlignRules.Footer(codes, 0f);
                    if (index > 0 && cam != null) alignTileWhy.Add((UiCopy.ShortDeviceName(cam.IsKinect ? "Kinect" : cam.Label), word, ac.Seen ? ac.Codes : codes));
                }
                else
                {
                    f.Chip.Set("", UiTone.Resting);
                    f.Footer.text = AlignRules.Footer(codes, 0f);
                }
                f.Overlay.Clear();
                var fitted = mc != null && mc.boxes != null && box != null ? mc.boxes.FirstOrDefault(b => b != null && b.id == box.id) : null;
                if (tex != null && fitted != null && fitted.uv != null && fitted.uv.Length >= 16)
                {
                    float served = mc.size != null && mc.size.Length >= 1 ? mc.size[0] : 0f;
                    var p = new Vector2[8];
                    for (int k = 0; k < 8; k++) p[k] = BoxPlacementView.InTile(new Vector2(fitted.uv[2 * k], fitted.uv[2 * k + 1]), served, tex.width, tex.height, PlacePicW, PlacePicH);
                    for (int k = 0; k < 8; k++)
                        foreach (int bit in new[] { 1, 2, 4 })
                            if ((k & bit) == 0) f.Overlay.Line(p[k], p[k | bit], 2f, UiKit.Accent);
                }
                f.Overlay.Commit();
                for (int t = 0; t < f.Tags.Count; t++)
                {
                    f.Tags[t].gameObject.SetActive(false);
                    f.TagBacks[t].gameObject.SetActive(false);
                }
            }
        }

        void WriteAlign(bool seen, bool still, int cams)
        {
            bool collect = alignStage == AlignStage.Collect || alignStage == AlignStage.Solving;
            if (alignCollect.gameObject.activeSelf != collect) alignCollect.gameObject.SetActive(collect);
            if (alignSolved.gameObject.activeSelf != (alignStage == AlignStage.Solved)) alignSolved.gameObject.SetActive(alignStage == AlignStage.Solved);
            if (alignDone.gameObject.activeSelf != (alignStage == AlignStage.Done)) alignDone.gameObject.SetActive(alignStage == AlignStage.Done);
            if (collect) WriteCollect(seen, still, cams);
            else if (alignStage == AlignStage.Solved) WriteSolved();
            else
            {
                var (refineWord, refineTone) = AlignRules.RefineChip(alignAnswer);
                alignRefineChip.Set(refineWord, refineTone);
                alignRefineLine.text = AlignRules.RefineLine(alignAnswer);
            }
        }

        void SetInstruction(string text)
        {
            alignInstruction.fontSize = text.Length > 48 ? 14f : 22f;
            alignInstruction.text = text;
        }

        void WriteCollect(bool seen, bool still, int cams)
        {
            int count = alignSession.Count, now = alignSession.Now;
            bool problem = alignProblem.Length > 0 && Time.unscaledTime < alignProblemUntil;
            if (count == 0)
            {
                alignOf.text = "";
                SetInstruction(boxPlaceView != null && boxPlaceView.Map.Known ? (alignSession.Why.Length > 0 ? alignSession.Why : AlignRules.NoSpotsWords)
                    : placeProblem.Length > 0 ? placeProblem : "Working out where to put it.");
            }
            else if (now > 0)
            {
                alignOf.text = $"Spot {now} of {count}" + (count < AlignRules.SolveFrom ? $" · Solve needs {AlignRules.SolveFrom}" : "");
                SetInstruction(alignSession.Instruction(now));
            }
            else
            {
                alignOf.text = $"{count} of {count} spots done";
                SetInstruction(alignSession.DoneLine);
            }
            string service = AlignRules.ServiceLine(alignAnswer);
            var (line, tone) = problem ? (alignProblem, UiTone.Caution) : service != null ? (service, UiTone.Caution) : AlignRules.Status(seen, still, cams);
            alignStatus.text = line;
            alignStatus.color = tone == UiTone.Resting ? UiKit.Muted : UiKit.ToneText(tone);
            alignRing.Clear();
            var c = new Vector2(48f, 48f);
            alignRing.Ring(c, 42f, 7f, UiKit.Surface3);
            if (alignHold.Progress > 0f) alignRing.Arc(c, 42f, -90f, -90f + 360f * alignHold.Progress, 7f, UiKit.Accent);
            alignRing.Commit();
            alignSeconds.text = alignHold.Seconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s";
            for (int i = 0; i < alignRows.Count; i++)
            {
                var r = alignRows[i];
                int n = i + 1;
                bool shown = n <= count;
                foreach (var go in new[] { r.Hit.gameObject, r.Badge.gameObject, r.Number.gameObject, r.Name.gameObject, r.How.gameObject })
                    if (go.activeSelf != shown) go.SetActive(shown);
                if (r.Rule != null && r.Rule.gameObject.activeSelf != (shown && n < count)) r.Rule.gameObject.SetActive(shown && n < count);
                if (!shown)
                {
                    r.Chip.Set("", UiTone.Resting);
                    continue;
                }
                bool done = alignSession.IsDone(n), isNow = n == now;
                r.How.text = alignSession.How(n);
                r.Hit.interactable = done && alignStage == AlignStage.Collect;
                if (done)
                {
                    var (k, reads) = alignSession.Reads(n);
                    r.Chip.Set(AlignRules.DoneChip(k, reads), UiTone.Safe);
                }
                else r.Chip.Set(isNow ? "Now" : "To do", isNow ? UiTone.Accent : UiTone.Resting);
                Badge(r.Badge, r.Number, done, isNow);
            }
            bool solving = alignStage == AlignStage.Solving;
            if (alignSolve.gameObject.activeSelf == solving) alignSolve.gameObject.SetActive(!solving);
            if (alignAgain.gameObject.activeSelf == solving) alignAgain.gameObject.SetActive(!solving);
            if (alignSolving.gameObject.activeSelf != solving) alignSolving.gameObject.SetActive(solving);
            alignSolve.interactable = alignSession.CanSolve && alignPost == null;
        }

        // A spot's badge
        static void Badge(UiShapes g, TextMeshProUGUI number, bool done, bool now)
        {
            g.Clear();
            var c = new Vector2(13f, 13f);
            if (done)
            {
                g.Ring(c, 11f, 2f, UiKit.Safe);
                g.Line(c + new Vector2(-5f, 0f), c + new Vector2(-1.5f, 4f), 2f, UiKit.Safe);
                g.Line(c + new Vector2(-1.5f, 4f), c + new Vector2(5.5f, -4f), 2f, UiKit.Safe);
            }
            else if (now) g.Disc(c, 12f, UiKit.Accent);
            else Dashed(g, Circle(c, 11f), 1.4f, UiKit.Muted);
            g.Commit();
            number.gameObject.SetActive(!done);
            number.color = now ? UiKit.AccentInk : Text2;
        }

        void WriteSolved()
        {
            var s = alignSolveAnswer;
            var (chip, tone, line, usePrimary) = AlignRules.Solved(s);
            alignSolvedChip.Set(chip, tone);
            alignSolvedLine.text = line;
            alignSolvedLine.color = usePrimary ? UiKit.Muted : UiKit.Caution;
            for (int i = 0; i < alignCamRows.Count; i++)
            {
                var r = alignCamRows[i];
                var c = s != null && i < s.Cameras.Count ? s.Cameras[i] : null;
                bool shown = c != null;
                if (r.Name.gameObject.activeSelf != shown)
                {
                    r.Name.gameObject.SetActive(shown);
                    r.Before.gameObject.SetActive(shown);
                    r.After.gameObject.SetActive(shown);
                }
                if (r.Rule != null) r.Rule.gameObject.SetActive(shown && s != null && i < s.Cameras.Count - 1);
                if (!shown) continue;
                r.Name.text = c.Name.Length > 0 ? (c.Name.StartsWith("Kinect") ? "Kinect" : UiCopy.DeviceName(c.Name)) : "Camera " + c.Index;
                r.Before.text = AlignRules.Before(c.BeforeCm);
                var (after, afterTone) = AlignRules.After(c.AfterCm);
                r.After.text = after;
                r.After.color = UiKit.ToneText(afterTone);
            }
            var use = usePrimary ? UiVariant.Primary : UiVariant.MenuSecondary;
            var keep = usePrimary ? UiVariant.Link : UiVariant.Primary;
            if (UiKit.VariantOf(alignUse) != use) UiKit.SetVariant(alignUse, use);
            if (UiKit.VariantOf(alignKeep) != keep) UiKit.SetVariant(alignKeep, keep);
            alignUse.interactable = alignKeep.interactable = alignPost == null;
            bool useFailed = alignUseProblem.Length > 0;
            if (alignUseLine.gameObject.activeSelf != useFailed) alignUseLine.gameObject.SetActive(useFailed);
            if (useFailed && alignUseLine.text != alignUseProblem) alignUseLine.text = alignUseProblem;
        }

        // The header chip on this view
        (string word, UiTone tone) AlignChip() => alignAnswer != null ? AlignRules.AgreeChip(alignAnswer.Measured, alignAnswer.AgreeCm) : AlignRules.AgreeChip(false, -1f);
    }
}
