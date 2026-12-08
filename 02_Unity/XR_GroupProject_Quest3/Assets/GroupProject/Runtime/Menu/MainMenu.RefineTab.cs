using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The main menu's Refine tab
    public sealed partial class MainMenu
    {
        public const string RefineTabLabel = "Refine";
        public const string RefineTitleLine = "Better motion for recorded steps, worked out on the lab computer from their saved videos.";
        public const string SelectAllLabel = "Select all that can be refined", AllStepsLabel = "‹ All steps", SwitchBackLine = "You can switch back here at any time.",
                            PausesLine = "Live tracking pauses while it runs. Cancel resumes it at once.", ToCheckLine = "Refined steps waiting for your choice.",
                            BothPlayLine = "Both play together, side by side, on the same timeline.";
        public const string RefineSwitchLabel = "Refine recorded steps", RefineOnLine = "Steps you choose are refined on the lab computer.",
                            RefineOffLine = "Steps aren't refined, and the lab computer isn't used.", RefineOffTitle = "Refine is off",
                            RefineOffSteps = "Turn on “Refine recorded steps” above to choose steps.", RefineOffChip = "Off",
                            RefineBusyLine = "Can't be turned off while steps are refining.";
        public const float RefListW = 600f, RefSideX = 616f, RefSideW = 336f, RefSwitchH = 96f, RefSelTop = 112f, RefSelH = 290f, RefCheckTop = 418f, RefCheckH = 150f,
                           RefRowH = 44f;
        public const float PreviewW = 474f, PreviewH = 300f, PreviewTop = 96f, TrackW = 840f, StepTitleW = 200f, LengthX = 286f, CheckW = 84f;

        // A list line
        sealed class RefLine
        {
            public Tutorial Tutorial;
            public int Step = -1;
        }

        TutorialEditor refineEditor;
        List<Tutorial> refTutorials = new List<Tutorial>();
        readonly List<RefLine> refLines = new List<RefLine>();
        readonly HashSet<(string tutorial, int step)> ticked = new HashSet<(string, int)>();
        float refListAt;

        RectTransform refTab, refListCard, refSelCard, refToCheckCard, refCheckView, refSwitchCard;
        TileList refList;
        readonly List<RefRowView> refRowViews = new List<RefRowView>();
        TMP_Text refSelTitle, refSelNames, refSelEstimate, refSelWhy, refToCheckCount, refPauses, refSwitchLine;
        Button refGo, refSelectAll;
        MenuSwitch refSwitch;
        readonly List<(RectTransform row, TMP_Text title, Button check)> refToCheckRows = new List<(RectTransform, TMP_Text, Button)>();

        TMP_Text chkTitle, chkSub, chkCount, chkReport, chkTime, chkChipRecorded, chkChipRefined;
        UiShapes chkRecorded, chkRefined;
        Image chkFill, chkHead;
        Button chkPlay, chkUse, chkKeep;
        UiShapes chkPlayGlyph;
        bool chkGlyphPlaying;
        List<RecordedFrame> chkFramesRecorded, chkFramesRefined;
        string chkTutorial = "";
        int chkStep = -1;
        float chkT, chkLength;
        bool chkPlaying;
        Vector3 chkForward = Vector3.forward, chkOrigin;
        float chkFloor;

        sealed class RefRowView
        {
            public RectTransform Root;
            public Image Line, Box, Tick, Bar, BarFill;
            public TMP_Text Number, Title, Length, Meta, Plain;
            public UiShapes NumberDisc;
            public MiniChip Chip, ChipBeforeCheck;
            public Button Toggle, Check;
        }

        // For the tests
        public bool RefineChecking => refCheckView != null && refCheckView.gameObject.activeSelf;
        public string RefineCheckTitle => chkTitle != null ? chkTitle.text : "";
        public Button RefineGoButton => refGo;
        public string RefineWhyShown => refSelWhy != null && refSelWhy.gameObject.activeSelf ? refSelWhy.text : "";
        public int RefineTickedCount => ticked.Count;
        public TutorialEditor RefineEditor => refineEditor;
        public float RefineCheckTime => chkT;
        public Button RefineSwitchButton => refSwitch?.Button;
        public bool RefineSwitchShownOn => refSwitch != null && refSwitch.On;

        void BuildRefineTab(RectTransform rt)
        {
            refTab = rt;
            var host = new GameObject("Refine Editor");
            host.transform.SetParent(transform, false);
            refineEditor = host.AddComponent<TutorialEditor>();

            refListCard = UiKit.Card(rt, "Recorded Steps", Vector2.zero, new Vector2(RefListW, BodyHeight), UiKit.Surface, 16f).rectTransform;
            UiKit.OneLine(refListCard, "Title", "Recorded steps", new Vector2(18f, 18f), new Vector2(300f, 22f), 16f, UiKit.Text, true);
            refSelectAll = UiKit.Button(refListCard, "Select All", SelectAllLabel, new Vector2(RefListW - 18f - 240f, 14f), new Vector2(240f, 28f), UiVariant.Link, SelectAll, 13f, 8f);
            var t = refSelectAll.GetComponent<UiSkin>()?.Text;
            if (t != null)
            {
                t.alignment = TextAlignmentOptions.MidlineRight;
                t.margin = Vector4.zero;
            }
            refList = TileList.Build(refListCard, "Steps", new Vector2(18f, 52f), new Vector2(RefListW - 36f - TileList.Gutter, BodyHeight - 70f),
                TileList.Geometry.Grid(1, new Vector2(RefListW - 36f - TileList.Gutter, RefRowH), 0f, BodyHeight - 70f));

            refSwitchCard = UiKit.Card(rt, "Refine Switch", new Vector2(RefSideX, 0f), new Vector2(RefSideW, RefSwitchH), UiKit.Surface, 16f).rectTransform;
            refSwitch = Switch(refSwitchCard, "Switch Refine", RefineSwitchLabel, new Vector2(18f, 12f), RefSideW - 36f, ToggleRefine);
            refSwitchLine = UiKit.Paragraph(refSwitchCard, "Line", "", new Vector2(18f, 52f), new Vector2(RefSideW - 36f, 32f), 12f, UiKit.Muted);
            refSwitchLine.lineSpacing = 0f;

            refSelCard = UiKit.Card(rt, "Selected", new Vector2(RefSideX, RefSelTop), new Vector2(RefSideW, RefSelH), UiKit.Surface, 16f).rectTransform;
            refSelTitle = UiKit.OneLine(refSelCard, "Title", "", new Vector2(18f, 18f), new Vector2(RefSideW - 36f, 22f), 16f, UiKit.Text, true);
            refSelNames = UiKit.Paragraph(refSelCard, "Steps", "", new Vector2(18f, 46f), new Vector2(RefSideW - 36f, 36f), 12f, Text2);
            refSelNames.lineSpacing = 0f;
            refSelEstimate = UiKit.Paragraph(refSelCard, "Estimate", "", new Vector2(18f, 88f), new Vector2(RefSideW - 36f, 34f), 12f, UiKit.Text);
            refSelEstimate.lineSpacing = 0f;
            refPauses = UiKit.Paragraph(refSelCard, "Pauses", PausesLine, new Vector2(18f, 128f), new Vector2(RefSideW - 36f, 34f), 12f, UiKit.Muted);
            refPauses.lineSpacing = 0f;
            refGo = UiKit.Button(refSelCard, "Refine Go", "Refine", new Vector2(14f, 172f), new Vector2(RefSideW - 28f, 48f), UiVariant.Primary, Launch, 15f, 12f);
            refSelWhy = UiKit.Paragraph(refSelCard, "Why", "", new Vector2(18f, 228f), new Vector2(RefSideW - 36f, 50f), 12f, UiKit.Muted);
            refSelWhy.lineSpacing = 0f;

            refToCheckCard = UiKit.Card(rt, "To Check", new Vector2(RefSideX, RefCheckTop), new Vector2(RefSideW, RefCheckH), UiKit.Surface, 16f).rectTransform;
            UiKit.OneLine(refToCheckCard, "Title", "To check", new Vector2(18f, 16f), new Vector2(200f, 22f), 16f, UiKit.Text, true);
            refToCheckCount = UiKit.OneLine(refToCheckCard, "Count", "", new Vector2(RefSideW - 18f - 60f, 16f), new Vector2(60f, 22f), 13f, UiKit.Accent, true, TextAlignmentOptions.MidlineRight);
            UiKit.OneLine(refToCheckCard, "Line", ToCheckLine, new Vector2(18f, 42f), new Vector2(RefSideW - 36f, 18f), 12f, UiKit.Muted);
            for (int i = 0; i < 2; i++)
            {
                int k = i;
                var row = UiKit.Rect(refToCheckCard, "Row " + i, new Vector2(18f, 68f + i * 38f), new Vector2(RefSideW - 36f, 36f));
                var title = UiKit.OneLine(row, "Step", "", Vector2.zero, new Vector2(RefSideW - 36f - 84f, 36f), 13f, UiKit.Text, true);
                var check = UiKit.Button(row, "Check", RefineService.CheckLabel, new Vector2(RefSideW - 36f - 76f, 3f), new Vector2(76f, 30f), UiVariant.MenuSecondary,
                    () => CheckToCheck(k), 13f, 8f);
                refToCheckRows.Add((row, title, check));
            }

            BuildCheckView(rt);
        }

        void BuildCheckView(RectTransform rt)
        {
            refCheckView = UiKit.Rect(rt, "Check", Vector2.zero, new Vector2(BodyWidth, BodyHeight));
            var back = UiKit.Button(refCheckView, "All Steps", AllStepsLabel, new Vector2(0f, 0f), new Vector2(120f, 24f), UiVariant.Link, CloseCheck, 13f, 6f);
            var bt = back.GetComponent<UiSkin>()?.Text;
            if (bt != null)
            {
                bt.alignment = TextAlignmentOptions.MidlineLeft;
                bt.margin = Vector4.zero;
            }
            chkTitle = UiKit.OneLine(refCheckView, "Title", "", new Vector2(0f, 28f), new Vector2(700f, 32f), 22f, UiKit.Text, true);
            chkSub = UiKit.OneLine(refCheckView, "Line", "", new Vector2(0f, 62f), new Vector2(760f, 20f), 13f, UiKit.Muted);
            chkCount = UiKit.OneLine(refCheckView, "Count", "", new Vector2(BodyWidth - 200f, 32f), new Vector2(200f, 24f), 13f, UiKit.Muted, false, TextAlignmentOptions.MidlineRight);
            chkRecorded = Preview(new Vector2(0f, PreviewTop), "Recorded", UiTone.Resting, out chkChipRecorded);
            chkRefined = Preview(new Vector2(BodyWidth - PreviewW, PreviewTop), "Refined", UiTone.Accent, out chkChipRefined);
            float tl = PreviewTop + PreviewH + 16f;
            chkPlay = UiKit.Button(refCheckView, "Play Both", "", new Vector2(0f, tl), new Vector2(40f, 40f), UiVariant.MenuSecondary, TogglePlayBoth, 13f, 20f);
            chkPlayGlyph = LearnGlyphs.Centred(chkPlay, LearnGlyphs.Kind.Play, 16f);
            UiKit.Block(refCheckView, "Track", new Vector2(56f, tl + 18f), new Vector2(TrackW, 4f), UiKit.Inset, 2f);
            chkFill = UiKit.Block(refCheckView, "Track Fill", new Vector2(56f, tl + 18f), new Vector2(0f, 4f), UiKit.Accent, 2f);
            chkHead = UiKit.Circle(refCheckView, "Playhead", new Vector2(56f - 8f, tl + 12f), 16f, UiKit.Text);
            chkTime = UiKit.Paragraph(refCheckView, "Time", "", new Vector2(56f + TrackW + 4f, tl + 2f), new Vector2(BodyWidth - 56f - TrackW - 4f, 36f), 11f, UiKit.Muted,
                TextAlignmentOptions.TopRight);
            chkTime.lineSpacing = 0f;
            UiKit.OneLine(refCheckView, "Both Play", BothPlayLine, new Vector2(0f, tl + 46f), new Vector2(600f, 18f), 12f, UiKit.Muted);
            chkReport = UiKit.Paragraph(refCheckView, "Report", "", new Vector2(0f, tl + 72f), new Vector2(BodyWidth, 40f), 14f, Text2);
            chkReport.lineSpacing = 0f;
            float by = tl + 120f;
            chkUse = UiKit.Button(refCheckView, "Use Refined", RefineService.UseRefinedLabel, new Vector2(0f, by), new Vector2(200f, 48f), UiVariant.Primary, UseRefinedHere, 15f, 12f);
            chkKeep = UiKit.Button(refCheckView, "Keep Recorded", RefineService.KeepRecordedLabel, new Vector2(212f, by), new Vector2(200f, 48f), UiVariant.MenuSecondary, KeepOrBack, 15f, 12f);
            UiKit.OneLine(refCheckView, "Switch Back", SwitchBackLine, new Vector2(BodyWidth - 400f, by), new Vector2(400f, 48f), 13f, UiKit.Muted, false, TextAlignmentOptions.MidlineRight);
            refCheckView.gameObject.SetActive(false);
        }

        UiShapes Preview(Vector2 at, string label, UiTone tone, out TMP_Text chip)
        {
            var card = UiKit.Block(refCheckView, label + " Preview", at, new Vector2(PreviewW, PreviewH), UiKit.Inset, 12f);
            var g = UiKit.Shapes(card.transform, "Figure", Vector2.zero, new Vector2(PreviewW, PreviewH));
            g.raycastTarget = false;
            var mini = new MiniChip(card.transform, "Chip", 12f, 12f, false, 12f);
            mini.Set(label, tone);
            chip = null;
            return g;
        }

        // every frame on the tab

        void TickRefineTab()
        {
            if (refTab == null || !refTab.gameObject.activeInHierarchy) return;
            if (RefineChecking)
            {
                TickCheck();
                return;
            }
            if (Time.unscaledTime < refListAt) return;
            refListAt = Time.unscaledTime + 0.5f;
            FillRefineTab();
        }

        void ReloadTutorials()
        {
            var all = TutorialStore.All();
            var builtIn = all.Where(x => x.BuiltIn).ToList();
            var saved = all.Where(x => !x.BuiltIn).OrderByDescending(x => x.created ?? "").ToList();
            refTutorials = saved.Concat(builtIn).ToList();
            refLines.Clear();
            foreach (var tu in refTutorials)
            {
                refLines.Add(new RefLine { Tutorial = tu });
                if (tu.BuiltIn || tu.steps == null) continue;
                for (int i = 0; i < tu.steps.Count; i++) refLines.Add(new RefLine { Tutorial = tu, Step = i });
            }
            ticked.RemoveWhere(k => !refTutorials.Exists(x => x.id == k.tutorial));
        }

        // A step's state on the list
        public static (string word, UiTone tone, bool tickable, bool check) RowState(TutorialStep s, out float progress) =>
            RowState(s, s != null && (s.frames > 0 || !string.IsNullOrEmpty(s.framesFile)), out progress);

        public static (string word, UiTone tone, bool tickable, bool check) RowState(TutorialStep s, bool recorded, out float progress)
        {
            progress = -1f;
            if (!recorded) return ("", UiTone.Resting, false, false);
            var v = RefineService.ViewOf(s, true);
            switch (v)
            {
                case RefineView.NoVideos: return ("No videos", UiTone.Resting, false, false);
                case RefineView.Waiting: return ("Waiting", UiTone.Resting, false, false);
                case RefineView.Refining:
                    progress = Mathf.Clamp01(s.refine_progress);
                    return ("Refining " + RefineService.PercentWords(progress), UiTone.Accent, false, false);
                case RefineView.Ready: return ("Ready to check", UiTone.Accent, false, true);
                case RefineView.Used: return ("Refined", UiTone.Safe, false, true);
                case RefineView.Kept: return ("Refined, not used", UiTone.Resting, false, true);
                case RefineView.Failed: return ("Failed", UiTone.Caution, true, false);
                case RefineView.Stopped: return ("Stopped", UiTone.Resting, true, false);
                default: return ("Recorded", UiTone.Resting, true, false);
            }
        }

        // A tutorial's line
        public static string TutorialLine(Tutorial t, DateTime now)
        {
            int n = t.steps != null ? t.steps.Count : 0;
            if (t.BuiltIn) return $"Built-in · {UiCopy.Plural(n, "step")} · no videos to refine";
            int refined = 0, check = 0;
            if (t.steps != null)
                foreach (var s in t.steps)
                {
                    var v = RefineService.ViewOf(s, s.frames > 0 || !string.IsNullOrEmpty(s.framesFile));
                    if (v == RefineView.Used) refined++;
                    if (v == RefineView.Ready) check++;
                }
            string line = UiCopy.Plural(n, "step");
            if (refined > 0) line += $" · {refined} refined";
            if (check > 0) line += $" · {check} to check";
            string when = TaughtWords(t.created, now);
            return when.Length > 0 ? line + " · " + when : line;
        }

        public static string TaughtWords(string created, DateTime now)
        {
            if (!DateTime.TryParse(created ?? "", CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var at))
            {
                if (!DateTime.TryParseExact(created ?? "", "yyyyMMdd_HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out at)) return "";
            }
            return at.Date == now.Date ? "taught today " + at.ToString("HH:mm", CultureInfo.InvariantCulture) : "taught " + at.ToString("d MMM", CultureInfo.InvariantCulture);
        }

        void FillRefineTab()
        {
            ReloadTutorials();
            var service = RefineService.Instance;
            bool refineOn = RefineService.On;
            // The switch
            SetSwitch(refSwitch, refineOn, !service.Refining);
            SetText(refSwitchLine, service.Refining ? RefineBusyLine : refineOn ? RefineOnLine : RefineOffLine);
            if (!refineOn) ticked.Clear();
            int n = refLines.Count;
            refList.SetCount(n);
            while (refRowViews.Count < n) refRowViews.Add(NewRefRow(refRowViews.Count));
            for (int i = 0; i < refRowViews.Count; i++)
            {
                var v = refRowViews[i];
                bool on = i < n;
                if (v.Root.gameObject.activeSelf != on) v.Root.gameObject.SetActive(on);
                if (!on) continue;
                var at = refList.Shape.At(i);
                v.Root.anchoredPosition = new Vector2(at.x, -at.y);
                FillRefRow(v, refLines[i]);
            }
            var picked = PickedSteps();
            int count = picked.Count;
            SetText(refSelTitle, !refineOn ? RefineOffTitle : count == 0 ? "No steps selected" : count == 1 ? "1 step selected" : $"{count} steps selected");
            float seconds = picked.Sum(p => p.s.seconds);
            SetText(refSelNames, !refineOn ? RefineOffSteps : count == 0 ? "Tick the steps to refine in the list." :
                string.Join(", ", picked.Select(p => RefineService.StepTitle(p.s, p.step))) + $" · {seconds.ToString("0.0", CultureInfo.InvariantCulture)} s recorded");
            Show(refPauses, refineOn);
            SetText(refSelEstimate, count == 0 ? "" : service.EstimateWords(picked.Select(p => p.s.seconds)));
            UiKit.SetLabel(refGo, count <= 1 ? "Refine 1 step" : $"Refine {count} steps");
            if (count == 0) UiKit.SetLabel(refGo, "Refine steps");
            bool can = service.CanRefine && !service.Refining && count > 0;
            refGo.interactable = can;
            if (UiKit.VariantOf(refGo) != (can ? UiVariant.Primary : UiVariant.MenuSecondary)) UiKit.SetVariant(refGo, can ? UiVariant.Primary : UiVariant.MenuSecondary);
            string why = !refineOn ? "" : service.StatusLine.Length > 0 ? service.StatusLine : service.StartLine;
            SetText(refSelWhy, why);
            refSelWhy.color = service.StatusLine.Length > 0 ? UiKit.Muted : UiKit.Caution;
            if (refSelWhy.gameObject.activeSelf != why.Length > 0) refSelWhy.gameObject.SetActive(why.Length > 0);
            refSelectAll.interactable = refineOn && !service.Refining;
            var toCheck = ToCheck();
            SetText(refToCheckCount, toCheck.Count > 0 ? toCheck.Count.ToString(CultureInfo.InvariantCulture) : "");
            for (int i = 0; i < refToCheckRows.Count; i++)
            {
                var (row, title, check) = refToCheckRows[i];
                bool on = i < toCheck.Count;
                if (row.gameObject.activeSelf != on) row.gameObject.SetActive(on);
                if (!on) continue;
                SetText(title, RefineService.StepTitle(toCheck[i].Tutorial.steps[toCheck[i].Step], toCheck[i].Step));
                check.interactable = refineOn && !service.Refining;
            }
        }

        // The ticked steps as they stand in the list
        List<(Tutorial t, int step, TutorialStep s)> PickedSteps()
        {
            var list = new List<(Tutorial, int, TutorialStep)>();
            foreach (var line in refLines)
                if (line.Step >= 0 && ticked.Contains((line.Tutorial.id, line.Step))) list.Add((line.Tutorial, line.Step, line.Tutorial.steps[line.Step]));
            return list;
        }

        // Every refined step waiting for the teacher's choice, newest tutorial first
        List<RefLine> ToCheck()
        {
            var list = new List<RefLine>();
            foreach (var line in refLines)
                if (line.Step >= 0 && RefineService.ViewOf(line.Tutorial.steps[line.Step], true) == RefineView.Ready) list.Add(line);
            return list;
        }

        // The sidebar's chip
        MenuStatus.Chip RefineChip()
        {
            if (RefineService.Instance.Refining) return new MenuStatus.Chip("Refining", "", UiTone.Accent);
            if (!RefineService.On) return new MenuStatus.Chip("", "", UiTone.Resting);
            if (refLines.Count == 0) ReloadTutorials();
            int n = ToCheck().Count;
            return n > 0 ? new MenuStatus.Chip($"{n} to check", "", UiTone.Accent) : new MenuStatus.Chip("", "", UiTone.Resting);
        }

        // The tab's chip at the header's right
        string RefineHeaderChip(out UiTone tone)
        {
            var service = RefineService.Instance;
            if (service.Refining)
            {
                tone = UiTone.Accent;
                return "Refining";
            }
            if (!RefineService.On)
            {
                tone = UiTone.Resting;
                return RefineOffChip;
            }
            tone = service.CanRefine ? UiTone.Safe : UiTone.Resting;
            return service.CanRefine ? "Lab computer ready" : "Not available";
        }

        RefRowView NewRefRow(int index)
        {
            var size = refList.Shape.Tile;
            var v = new RefRowView { Root = UiKit.Rect(refList.Items, "Row " + index, Vector2.zero, size) };
            v.Line = UiKit.Block(v.Root, "Line", Vector2.zero, new Vector2(size.x, 1f), UiKit.Line, 0f);
            v.Toggle = UiKit.Button(v.Root, "Tick", "", new Vector2(6f, 7f), new Vector2(30f, 30f), UiVariant.Link, () => ToggleRow(index), 12f, 4f);
            v.Box = UiKit.Card(v.Toggle.transform, "Box", new Vector2(5f, 5f), new Vector2(20f, 20f), UiKit.Inset, 5f, UiKit.LineStrong, 1.5f);
            v.Tick = UiKit.Block(v.Toggle.transform, "Ticked", new Vector2(5f, 5f), new Vector2(20f, 20f), UiKit.Accent, 5f);
            var tickMark = UiKit.Shapes(v.Tick.transform, "Mark", new Vector2(3f, 3f), new Vector2(14f, 14f));
            tickMark.raycastTarget = false;
            tickMark.Feather = 0.6f;
            tickMark.Line(new Vector2(2f, 7.5f), new Vector2(5.5f, 11f), 2.2f, UiKit.AccentInk);
            tickMark.Line(new Vector2(5.5f, 11f), new Vector2(12f, 3.5f), 2.2f, UiKit.AccentInk);
            tickMark.Commit();
            v.NumberDisc = UiKit.Shapes(v.Root, "Number Disc", new Vector2(42f, 9f), new Vector2(26f, 26f));
            v.NumberDisc.raycastTarget = false;
            v.Number = UiKit.OneLine(v.Root, "Number", "", new Vector2(42f, 9f), new Vector2(26f, 26f), 12f, UiKit.Text, true, TextAlignmentOptions.Center);
            v.Title = UiKit.OneLine(v.Root, "Title", "", new Vector2(80f, 0f), new Vector2(StepTitleW, RefRowH), 14f, UiKit.Text);
            v.Length = UiKit.OneLine(v.Root, "Length", "", new Vector2(LengthX, 0f), new Vector2(46f, RefRowH), 13f, UiKit.Muted);
            v.Meta = UiKit.OneLine(v.Root, "Meta", "", new Vector2(0f, 22f), new Vector2(size.x, 18f), 12f, UiKit.Muted);
            v.Plain = UiKit.OneLine(v.Root, "Plain", "", new Vector2(LengthX, 0f), new Vector2(size.x - LengthX, RefRowH), 13f, UiKit.Muted);
            v.Bar = UiKit.Block(v.Root, "Bar", new Vector2(80f, 34f), new Vector2(220f, 3f), UiKit.Inset, 1.5f);
            v.BarFill = UiKit.Block(v.Root, "Bar Fill", new Vector2(80f, 34f), new Vector2(0f, 3f), UiKit.Accent, 1.5f);
            v.Check = UiKit.Button(v.Root, "Check", RefineService.CheckLabel, new Vector2(size.x - CheckW, 8f), new Vector2(CheckW, 28f), UiVariant.MenuSecondary,
                () => CheckRow(index), 13f, 8f);
            v.Chip = new MiniChip(v.Root, "State", size.x, (RefRowH - MiniChip.Height) / 2f, true, 12f);
            v.ChipBeforeCheck = new MiniChip(v.Root, "State Check", size.x - CheckW - 6f, (RefRowH - MiniChip.Height) / 2f, true, 12f);
            return v;
        }

        void FillRefRow(RefRowView v, RefLine line)
        {
            bool header = line.Step < 0;
            var tu = line.Tutorial;
            foreach (var g in new Component[] { v.Toggle, v.NumberDisc, v.Number, v.Length, v.Plain, v.Bar, v.BarFill, v.Check })
                if (header && g.gameObject.activeSelf) g.gameObject.SetActive(false);
            if (header)
            {
                if (v.Line.gameObject.activeSelf) v.Line.gameObject.SetActive(false);
                v.Chip.Set("", UiTone.Resting);
                v.ChipBeforeCheck.Set("", UiTone.Resting);
                SetText(v.Title, string.IsNullOrWhiteSpace(tu.title) ? "Untitled tutorial" : tu.title);
                v.Title.fontSize = 15f;
                v.Title.fontStyle = FontStyles.Bold;
                v.Title.rectTransform.anchoredPosition = new Vector2(0f, -2f);
                v.Title.rectTransform.sizeDelta = new Vector2(v.Root.sizeDelta.x, 22f);
                SetText(v.Meta, TutorialLine(tu, DateTime.Now));
                if (!v.Meta.gameObject.activeSelf) v.Meta.gameObject.SetActive(true);
                return;
            }
            if (!v.Line.gameObject.activeSelf) v.Line.gameObject.SetActive(true);
            if (v.Meta.gameObject.activeSelf) v.Meta.gameObject.SetActive(false);
            v.Title.fontSize = 14f;
            v.Title.fontStyle = FontStyles.Normal;
            v.Title.rectTransform.anchoredPosition = new Vector2(80f, 0f);
            v.Title.rectTransform.sizeDelta = new Vector2(StepTitleW, RefRowH);
            var s = tu.steps[line.Step];
            var state = RefineService.Instance.LiveStateOf(tu.id, s.take, s.started_unix) ?? s;
            bool savedRecorded = s.frames > 0 || !string.IsNullOrEmpty(s.framesFile);
            var (word, tone, tickable, check) = RowState(state, savedRecorded, out float progress);
            bool recorded = word.Length > 0;
            SetText(v.Title, RefineService.StepTitle(s, line.Step));
            SetText(v.Number, (line.Step + 1).ToString(CultureInfo.InvariantCulture));
            v.NumberDisc.Clear();
            v.NumberDisc.Disc(new Vector2(13f, 13f), 13f, UiKit.Surface3);
            v.NumberDisc.Commit();
            Show(v.NumberDisc, true);
            Show(v.Number, true);
            Show(v.Toggle, true);
            bool isTicked = ticked.Contains((tu.id, line.Step));
            if (isTicked && !tickable) ticked.Remove((tu.id, line.Step));
            Show(v.Tick, isTicked && tickable);
            v.Box.color = tickable && RefineService.On ? UiKit.LineStrong : new Color(UiKit.LineStrong.r, UiKit.LineStrong.g, UiKit.LineStrong.b, 0.35f);
            v.Toggle.interactable = RefineService.On && tickable && !RefineService.Instance.Refining;
            Show(v.Length, recorded);
            Show(v.Plain, !recorded);
            if (recorded) SetText(v.Length, $"{s.seconds.ToString("0.0", CultureInfo.InvariantCulture)} s");
            else SetText(v.Plain, "Not recorded");
            Show(v.Check, check);
            v.Check.interactable = RefineService.On && !RefineService.Instance.Refining;
            v.Chip.Set(check ? "" : word, tone);
            v.ChipBeforeCheck.Set(check ? word : "", tone);
            Show(v.Bar, progress >= 0f);
            Show(v.BarFill, progress >= 0f && progress * 220f >= 3f);
            if (progress >= 0f) v.BarFill.rectTransform.sizeDelta = new Vector2(Mathf.Round(220f * progress), 3f);
        }

        static void Show(Component c, bool on)
        {
            if (c != null && c.gameObject.activeSelf != on) c.gameObject.SetActive(on);
        }

        // For the tests
        public void TickStepForTest(string tutorialId, int step)
        {
            ReloadTutorials();
            int i = refLines.FindIndex(l => l.Tutorial.id == tutorialId && l.Step == step);
            if (i >= 0) ToggleRow(i);
        }

        // The Refine switch
        void ToggleRefine()
        {
            var service = RefineService.Instance;
            if (service.Refining) return;
            bool on = !RefineService.On;
            MenuSettings.SetRefine(on);
            if (!on)
            {
                ticked.Clear();
                service.ClearStartLine();
                if (RefineChecking) CloseCheck();
            }
            Debug.Log("[XRE] Main menu: Refine turned " + (on ? "on." : "off."));
            refListAt = 0f;
        }

        void ToggleRow(int index)
        {
            if (index < 0 || index >= refLines.Count || !RefineService.On || RefineService.Instance.Refining) return;
            var line = refLines[index];
            if (line.Step < 0 || !RowState(line.Tutorial.steps[line.Step], out _).tickable) return;
            var key = (line.Tutorial.id, line.Step);
            if (!ticked.Remove(key)) ticked.Add(key);
            RefineService.Instance.ClearStartLine();
            refListAt = 0f;
        }

        void SelectAll()
        {
            if (!RefineService.On || RefineService.Instance.Refining) return;
            ReloadTutorials();
            foreach (var tu in refTutorials)
                foreach (int i in Tickable(tu)) ticked.Add((tu.id, i));
            refListAt = 0f;
        }

        static List<int> Tickable(Tutorial t)
        {
            var list = new List<int>();
            if (t == null || t.BuiltIn || t.steps == null) return list;
            for (int i = 0; i < t.steps.Count; i++) if (RowState(t.steps[i], out _).tickable) list.Add(i);
            return list;
        }

        // The tutorial in the tab's editor
        bool OpenInRefineEditor(string tutorialId, bool joining = false)
        {
            if (refineEditor == null || string.IsNullOrEmpty(tutorialId)) return false;
            if (refineEditor.Current != null && refineEditor.Current.id == tutorialId && (!RefineService.Instance.Refining || joining)) refineEditor.Open(TutorialStore.All().Find(x => x.id == tutorialId));
            else if (refineEditor.Current == null || refineEditor.Current.id != tutorialId)
            {
                var tu = TutorialStore.All().Find(x => x.id == tutorialId);
                if (tu == null || !refineEditor.Open(tu)) return false;
            }
            RefineService.Instance.Editor = refineEditor;
            return true;
        }

        // Refine {n} steps
        void Launch()
        {
            if (!RefineService.On || RefineService.Instance.Refining || ticked.Count == 0) return;
            var steps = PickedSteps().Select(p => (p.t.id, p.step)).ToList();
            if (LaunchSteps(steps))
            {
                ticked.Clear();
                Narrator.Announce(RefineService.StartedWords);
            }
            refListAt = 0f;
        }

        // A run of these steps, tutorial by tutorial in the order given
        bool LaunchSteps(List<(string tutorial, int step)> steps)
        {
            var service = RefineService.Instance;
            if (service.Refining || steps == null || steps.Count == 0) return false;
            bool started = false;
            foreach (var group in steps.GroupBy(x => x.tutorial))
            {
                if (!OpenInRefineEditor(group.Key, started)) continue;
                var list = group.Select(x => x.step).ToList();
                if (service.StartRun(refineEditor, list, started)) started = true;
            }
            return started;
        }

        void CheckRow(int index)
        {
            if (index < 0 || index >= refLines.Count || !RefineService.On || RefineService.Instance.Refining) return;
            var line = refLines[index];
            if (line.Step >= 0) OpenCheck(line.Tutorial.id, line.Step);
        }

        void CheckToCheck(int i)
        {
            var list = ToCheck();
            if (i < list.Count && RefineService.On && !RefineService.Instance.Refining) OpenCheck(list[i].Tutorial.id, list[i].Step);
        }

        // Check a step
        public bool OpenCheck(string tutorialId, int step)
        {
            if (!RefineService.On || !OpenInRefineEditor(tutorialId)) return false;
            var ed = refineEditor;
            if (step < 0 || step >= ed.Current.steps.Count || !ed.HasFrames(step)) return false;
            var s = ed.Current.steps[step];
            string path = RefineService.ResultPath(ed.Current.id, s);
            List<RecordedFrame> refined = null;
            try { refined = System.IO.File.Exists(path) ? TutorialStore.ReadFrames(path) : null; }
            catch (Exception e) { Debug.LogWarning("[XRE] Refine: the refined motion could not be read: " + e.Message); }
            if (ed.UsesRefined(step)) refined = ed.FramesOf(step);
            if (refined == null || refined.Count == 0) return false;
            chkTutorial = tutorialId;
            chkStep = step;
            chkFramesRecorded = ed.RecordedFramesOf(step);
            chkFramesRefined = refined;
            chkLength = Mathf.Max(Length(chkFramesRecorded), Length(chkFramesRefined));
            chkT = 0f;
            chkPlaying = true;
            SideView(chkFramesRecorded, out chkOrigin, out chkForward, out chkFloor);
            if (section != Section.Refine) Open(Section.Refine);
            Show(refListCard, false);
            Show(refSwitchCard, false);
            Show(refSelCard, false);
            Show(refToCheckCard, false);
            Show(refCheckView, true);
            FillCheck();
            return true;
        }

        void CloseCheck()
        {
            chkPlaying = false;
            chkStep = -1;
            Show(refCheckView, false);
            Show(refListCard, true);
            Show(refSwitchCard, true);
            Show(refSelCard, true);
            Show(refToCheckCard, true);
            refListAt = 0f;
        }

        void FillCheck()
        {
            var ed = refineEditor;
            if (ed == null || ed.Current == null || chkStep < 0 || chkStep >= ed.Current.steps.Count) return;
            var s = ed.Current.steps[chkStep];
            string title = RefineService.StepTitle(s, chkStep);
            SetText(chkTitle, $"Check “{title}”");
            string when = s.refine_started_unix > 0 ? " · refined " + TaughtWords(DateTimeOffset.FromUnixTimeMilliseconds((long)(s.refine_started_unix * 1000)).ToLocalTime()
                .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), DateTime.Now).Replace("taught ", "") : "";
            SetText(chkSub, RefineService.RunSubtitle(chkStep, ed.Current.steps.Count, string.IsNullOrWhiteSpace(ed.Current.title) ? "Untitled tutorial" : ed.Current.title) + when);
            ReloadTutorials();
            var toCheck = ToCheck();
            int k = toCheck.FindIndex(x => x.Tutorial.id == chkTutorial && x.Step == chkStep);
            SetText(chkCount, toCheck.Count > 0 && k >= 0 ? $"{k + 1} of {toCheck.Count} to check" : "");
            SetText(chkReport, RefineService.ReportWords(s));
            bool used = ed.UsesRefined(chkStep);
            UiKit.SetLabel(chkKeep, used ? RefineService.UseRecordedLabel : RefineService.KeepRecordedLabel);
            Show(chkUse, !used);
            ((RectTransform)chkKeep.transform).anchoredPosition = new Vector2(used ? 0f : 212f, ((RectTransform)chkKeep.transform).anchoredPosition.y);
            DrawCheckFrame();
        }

        void TickCheck()
        {
            if (chkPlaying)
            {
                chkT += Time.unscaledDeltaTime;
                if (chkT >= chkLength)
                {
                    chkT = chkLength;
                    chkPlaying = false;
                }
            }
            DrawCheckFrame();
        }

        void TogglePlayBoth()
        {
            if (chkPlaying) chkPlaying = false;
            else
            {
                if (chkT >= chkLength - 0.01f) chkT = 0f;
                chkPlaying = true;
            }
        }

        // For the tests' pictures
        public void HoldCheckAt(float seconds)
        {
            chkPlaying = false;
            chkT = Mathf.Clamp(seconds, 0f, chkLength);
            DrawCheckFrame();
        }

        void DrawCheckFrame()
        {
            if (chkFramesRecorded == null || chkFramesRefined == null) return;
            DrawFigure(chkRecorded, At(chkFramesRecorded, chkT), new Color(0.62f, 0.68f, 0.75f, 1f));
            DrawFigure(chkRefined, At(chkFramesRefined, chkT), UiKit.Accent);
            float p = chkLength > 0f ? Mathf.Clamp01(chkT / chkLength) : 0f;
            chkFill.rectTransform.sizeDelta = new Vector2(Mathf.Round(TrackW * p), 4f);
            var head = chkHead.rectTransform;
            head.anchoredPosition = new Vector2(56f + TrackW * p - 8f, head.anchoredPosition.y);
            SetText(chkTime, $"{chkT.ToString("0.0", CultureInfo.InvariantCulture)} s\nof {chkLength.ToString("0.0", CultureInfo.InvariantCulture)} s");
            if (chkGlyphPlaying != chkPlaying)
            {
                chkGlyphPlaying = chkPlaying;
                LearnGlyphs.Draw(chkPlayGlyph, chkPlaying ? LearnGlyphs.Kind.Pause : LearnGlyphs.Kind.Play);
            }
        }

        static float Length(List<RecordedFrame> f) => f == null || f.Count == 0 ? 0f : f[f.Count - 1].t - f[0].t;

        // The frame at t seconds from the list's first
        static RecordedFrame At(List<RecordedFrame> f, float t)
        {
            if (f == null || f.Count == 0) return null;
            float want = f[0].t + t;
            int lo = 0, hi = f.Count - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (f[mid].t <= want) lo = mid;
                else hi = mid - 1;
            }
            return f[lo];
        }

        // The side the figure is seen from
        static void SideView(List<RecordedFrame> f, out Vector3 origin, out Vector3 forward, out float floor)
        {
            origin = Vector3.zero;
            forward = Vector3.forward;
            floor = 0f;
            if (f == null || f.Count == 0) return;
            var first = f[0];
            origin = first.Joints[KJ.SpineBase];
            var across = first.Joints[KJ.HipRight] - first.Joints[KJ.HipLeft];
            across.y = 0f;
            if (across.sqrMagnitude > 1e-6f) forward = Vector3.Cross(across.normalized, Vector3.up);
            floor = float.MaxValue;
            foreach (var fr in f)
                foreach (int k in new[] { KJ.FootLeft, KJ.FootRight, KJ.AnkleLeft, KJ.AnkleRight })
                    floor = Mathf.Min(floor, fr.Joints[k].y);
            if (floor == float.MaxValue) floor = 0f;
        }

        const float FigureScale = 120f, FloorY = 270f;

        Vector2 Screen(Vector3 p) =>
            new Vector2(PreviewW / 2f + Vector3.Dot(p - chkOrigin, chkForward) * FigureScale, FloorY - (p.y - chkFloor) * FigureScale);

        // The step's body on the trainer's figure, from the side, over a plain floor line
        void DrawFigure(UiShapes g, RecordedFrame f, Color c)
        {
            g.Clear();
            g.Feather = 0.8f;
            g.Line(new Vector2(24f, FloorY + 2f), new Vector2(PreviewW - 24f, FloorY + 2f), 2f, UiKit.LineStrong, false);
            if (f != null)
            {
                for (int b = 0; b + 1 < KJ.Bones.Length; b += 2)
                {
                    int a = KJ.Bones[b], z = KJ.Bones[b + 1];
                    if (f.States[a] == 0 || f.States[z] == 0) continue;
                    g.Line(Screen(f.Joints[a]), Screen(f.Joints[z]), 9f, c);
                }
                if (f.States[KJ.Head] != 0) g.Disc(Screen(f.Joints[KJ.Head]) + new Vector2(0f, -6f), 15f, c);
            }
            g.Commit();
        }

        // Use refined / Keep recorded, then the next step to check, or the list
        void UseRefinedHere()
        {
            var ed = refineEditor;
            if (ed == null || ed.Current == null || chkStep < 0) return;
            ed.UseRefined(chkStep, RefineService.ResultPath(ed.Current.id, ed.Current.steps[chkStep]));
            AfterChoice();
        }

        void KeepOrBack()
        {
            var ed = refineEditor;
            if (ed == null || ed.Current == null || chkStep < 0) return;
            if (ed.UsesRefined(chkStep)) ed.UseRecorded(chkStep);
            else ed.KeepRecorded(chkStep);
            AfterChoice();
        }

        void AfterChoice()
        {
            var ed = refineEditor;
            tablet.Flow?.RefreshLibrary(tablet.Flow != null && tablet.Flow.Task != null ? tablet.Flow.Task.id : null);
            ReloadTutorials();
            var next = ToCheck();
            if (next.Count > 0) OpenCheck(next[0].Tutorial.id, next[0].Step);
            else CloseCheck();
        }

        // When a run ends with steps refined
        void CheckAfterRun(RefineRun run)
        {
            if (run == null || run.DoneCount == 0) return;
            var first = run.Items.Find(i => i.End == RefineRun.Outcome.Done);
            if (first == null) return;
            RefineService.Instance.CloseRun();
            ReloadTutorials();
            OpenCheck(first.TutorialId, first.Step);
        }
    }
}
