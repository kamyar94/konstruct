using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // In the headset
    public sealed partial class MainMenu
    {
        public const float TopBarH = 64f, BottomBarH = 88f, ControlW = 100f, ControlH = 44f, ControlGap = 10f, NormalMargin = 8f;
        public static readonly Color BarColour = new Color(14f / 255f, 20f / 255f, 27f / 255f, 0.94f), BarLine = new Color(24f / 255f, 33f / 255f, 43f / 255f, 1f);
        // The training's own controls on the laptop
        public static readonly string[] LaptopControls = { "Teach", "Learn", "Start", "Stop" };

        Image backdrop, inVrBackdrop;
        RectTransform inVrCard, viewBar, topBar, bottomBar, normalFrame;
        readonly List<Button> viewSwitch = new List<Button>();
        readonly List<Button> controls = new List<Button>();
        RawImage normalView;
        Button viewBack;
        LaptopView laptop;
        MiniChip stateChip;
        TextMeshProUGUI tabletLine, fixLine, handsLine;

        // The bottom bar's line after a figure is placed, for PlacedSeconds
        public const float PlacedSeconds = 5f;
        static string placedLine = "";
        static float placedUntil = float.NegativeInfinity;
        public static string PlacedLine => Time.unscaledTime < placedUntil ? placedLine : "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void HookPlaced()
        {
            placedLine = "";
            placedUntil = float.NegativeInfinity;
            FigurePlatform.Placed -= OnPlaced;
            FigurePlatform.Placed += OnPlaced;
        }

        // Any short line for the bottom bar for PlacedSeconds
        public static void SayOnBar(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            placedLine = line;
            placedUntil = Time.unscaledTime + PlacedSeconds;
        }

        // A try's end count on the laptop
        public const string EndingChip = "Ending";
        public static string EndingLine(int trial, string count) => $"Try {trial}. Ending in {count}.";

        public static void OnPlaced(FigurePlatform p, string what)
        {
            if (string.IsNullOrEmpty(what)) return;
            placedLine = (p != null ? p.Who : "The figure") + " " + what + ".";
            placedUntil = Time.unscaledTime + PlacedSeconds;
        }

        public LaptopView Laptop => laptop;
        public int ViewShown { get; private set; } = -1;
        public LaptopView.Mode LaptopMode => LaptopView.Parse(MenuSettings.Current.laptop_view);
        public IReadOnlyList<Button> Controls => controls;
        public RectTransform TopBar => topBar;
        public RectTransform BottomBar => bottomBar;

        // The page over the whole window, its bars across it and the rest centred
        void BuildHeadsetPage(RectTransform rt)
        {
            inVr = new GameObject("In The Headset", typeof(RectTransform)).GetComponent<RectTransform>();
            inVr.SetParent(rt, false);
            inVr.anchorMin = Vector2.zero;
            inVr.anchorMax = Vector2.one;
            inVr.offsetMin = inVr.offsetMax = Vector2.zero;
            inVrBackdrop = inVr.gameObject.AddComponent<Image>();
            inVrBackdrop.color = UiKit.Backdrop;
            laptop = gameObject.GetComponent<LaptopView>() ?? gameObject.AddComponent<LaptopView>();

            // No view's card, centred between the bars
            const float cw = 500f, ch = 380f;
            var card = UiKit.Card(inVr, "Card", Vector2.zero, new Vector2(cw, ch), UiKit.Surface, 24f).rectTransform;
            Centre(card, new Vector2(0f, (BottomBarH - TopBarH) / 2f));
            inVrCard = card;
            DrawHeadset(UiKit.Shapes(card, "Headset", new Vector2((cw - 208f) / 2f, 40f), new Vector2(208f, 120f)));
            var title = UiKit.OneLine(card, "Title", "In the headset", new Vector2(30f, 184f), new Vector2(cw - 60f, 44f), 30f, UiKit.Text, true);
            title.alignment = TextAlignmentOptions.Center;
            var off = UiKit.Paragraph(card, "Off", "The picture is off, so the headset runs at its best.", new Vector2(40f, 244f), new Vector2(cw - 80f, 44f), 14f, UiKit.Muted, TextAlignmentOptions.Top);
            off.lineSpacing = 0f;
            var choose = UiKit.OneLine(card, "Choose", "Choose a view above to watch.", new Vector2(40f, 300f), new Vector2(cw - 80f, 22f), 14f, UiKit.Muted);
            choose.alignment = TextAlignmentOptions.Center;

            normalFrame = new GameObject("Normal Frame", typeof(RectTransform)).GetComponent<RectTransform>();
            normalFrame.SetParent(inVr, false);
            normalFrame.anchorMin = Vector2.zero;
            normalFrame.anchorMax = Vector2.one;
            normalFrame.offsetMin = new Vector2(NormalMargin, BottomBarH + NormalMargin);
            normalFrame.offsetMax = new Vector2(-NormalMargin, -(TopBarH + NormalMargin));
            var fit = UiKit.Block(normalFrame, "Normal Fit", Vector2.zero, new Vector2(1138f, 640f), Color.white, 12f).rectTransform;
            fit.anchorMin = fit.anchorMax = fit.pivot = new Vector2(0.5f, 0.5f);
            fit.anchoredPosition = Vector2.zero;
            var aspect = fit.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            aspect.aspectRatio = 16f / 9f;
            fit.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            normalView = UiKit.Rect(fit, "Normal View", Vector2.zero, new Vector2(1138f, 640f)).gameObject.AddComponent<RawImage>();
            normalView.raycastTarget = false;
            UiKit.Fill(normalView.rectTransform);
            normalFrame.gameObject.SetActive(false);

            BuildTopBar();
            BuildBottomBar();
            // Views for the Quest
            BuildQuestViews();
            inVr.gameObject.SetActive(false);
        }

        static void Centre(RectTransform r, Vector2 offsetDown)
        {
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(offsetDown.x, -offsetDown.y);
        }

        // A bar across the window at its top or bottom, with its line
        RectTransform Bar(string name, bool top, float height)
        {
            var bar = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            bar.SetParent(inVr, false);
            bar.anchorMin = new Vector2(0f, top ? 1f : 0f);
            bar.anchorMax = new Vector2(1f, top ? 1f : 0f);
            bar.pivot = new Vector2(0.5f, top ? 1f : 0f);
            bar.sizeDelta = new Vector2(0f, height);
            bar.anchoredPosition = Vector2.zero;
            var img = bar.gameObject.AddComponent<Image>();
            img.color = BarColour;
            var line = new GameObject("Line", typeof(RectTransform)).GetComponent<RectTransform>();
            line.SetParent(bar, false);
            line.anchorMin = new Vector2(0f, top ? 0f : 1f);
            line.anchorMax = new Vector2(1f, top ? 0f : 1f);
            line.pivot = new Vector2(0.5f, top ? 0f : 1f);
            line.sizeDelta = new Vector2(0f, 1f);
            line.anchoredPosition = Vector2.zero;
            line.gameObject.AddComponent<Image>().color = BarLine;
            return bar;
        }

        // A group pinned to a bar's left, centre or right
        static RectTransform Pin(RectTransform bar, string name, float side, Vector2 size, float inset)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(bar, false);
            r.anchorMin = r.anchorMax = new Vector2(side, 0.5f);
            r.pivot = new Vector2(side, 0.5f);
            r.sizeDelta = size;
            r.anchoredPosition = new Vector2(side == 0f ? inset : side == 1f ? -inset : 0f, 0f);
            return r;
        }

        void BuildTopBar()
        {
            topBar = Bar("Top Bar", true, TopBarH);
            var left = Pin(topBar, "Title Group", 0f, new Vector2(380f, TopBarH), 24f);
            var mark = UiKit.Block(left, "Mark", new Vector2(0f, (TopBarH - 28f) / 2f), new Vector2(28f, 28f), UiKit.Accent, 8f);
            DrawHeadset(UiKit.Shapes(mark.transform, "Headset", new Vector2(4f, 7f), new Vector2(20f, 14f)));
            UiKit.OneLine(left, "Title", "In the headset", new Vector2(40f, 12f), new Vector2(340f, 22f), 16f, UiKit.Text, true);
            inVrSession = UiKit.OneLine(left, "Session", "", new Vector2(40f, 34f), new Vector2(340f, 18f), 12f, UiKit.Muted);
            var words = LaptopView.Words;
            var widths = new float[words.Length];
            float total = 6f;
            for (int i = 0; i < words.Length; i++)
            {
                widths[i] = Mathf.Ceil(UiKit.TextWidth(words[i], 14f, true)) + 36f;
                total += widths[i];
            }
            viewBar = Pin(topBar, "Laptop View", 0.5f, new Vector2(total, 40f), 0f);
            UiKit.Card(viewBar, "Track", Vector2.zero, new Vector2(total, 40f), UiKit.Surface2, 11f, UiKit.Line, 1f);
            float x = 3f;
            for (int i = 0; i < words.Length; i++)
            {
                int index = i;
                viewSwitch.Add(UiKit.Button(viewBar, words[i], words[i], new Vector2(x, 3f), new Vector2(widths[i], 34f), UiVariant.Switch, () => ChooseLaptopView(index), 13f, 8f));
                x += widths[i];
            }
            var right = Pin(topBar, "Back Group", 1f, new Vector2(160f, 38f), 24f);
            viewBack = UiKit.Button(right, "Back To Setup", "Back to setup", Vector2.zero, new Vector2(160f, 38f), UiVariant.MenuSecondary, ShowMenu, 14f, 10f);
        }

        void BuildBottomBar()
        {
            bottomBar = Bar("Bottom Bar", false, BottomBarH);
            var left = Pin(bottomBar, "State Group", 0f, new Vector2(380f, BottomBarH), 24f);
            stateChip = new MiniChip(left, "State", 0f, 16f, false, 12f);
            tabletLine = UiKit.OneLine(left, "Tablet", "", new Vector2(0f, 50f), new Vector2(380f, 20f), 13f, Text2);
            float w = LaptopControls.Length * ControlW + (LaptopControls.Length - 1) * ControlGap;
            var centre = Pin(bottomBar, "Laptop Controls", 0.5f, new Vector2(w, ControlH), 0f);
            System.Action[] acts = { LaptopTeach, LaptopLearn, () => HandsFreeRecording.Instance?.RequestStartAsked(), () => HandsFreeRecording.Instance?.RequestStop() };
            for (int i = 0; i < LaptopControls.Length; i++)
            {
                var act = acts[i];
                var b = UiKit.Button(centre, LaptopControls[i], LaptopControls[i], new Vector2(i * (ControlW + ControlGap), 0f), new Vector2(ControlW, ControlH),
                    UiVariant.MenuSecondary, () => { act(); RefreshControls(); }, 15f, 10f);
                UiKit.SemiBold(b.GetComponent<UiSkin>().Text);
                controls.Add(b);
            }
            var right = Pin(bottomBar, "Fix Group", 1f, new Vector2(380f, BottomBarH), 24f);
            fixLine = UiKit.OneLine(right, "Fix", "", new Vector2(0f, 24f), new Vector2(380f, 20f), 13f, UiKit.Muted, false, TextAlignmentOptions.MidlineRight);
            handsLine = UiKit.OneLine(right, "Hands Free", "", new Vector2(0f, 46f), new Vector2(380f, 18f), 12f, UiKit.Muted, false, TextAlignmentOptions.MidlineRight);
        }

        void ChooseLaptopView(int i)
        {
            MenuSettings.SetLaptopView(LaptopView.Key((LaptopView.Mode)i));
            ApplyLaptopView();
        }

        // The view as chosen
        void ApplyLaptopView()
        {
            if (laptop == null) return;
            var mode = Quest ? QuestLaptopMode() : LaptopMode;
            laptop.Enter(mode);
            bool through = LaptopView.ShowsScene(mode);
            if (backdrop != null) backdrop.enabled = !through;
            if (inVrBackdrop != null) inVrBackdrop.enabled = !through;
            if (inVrCard != null) inVrCard.gameObject.SetActive(mode == LaptopView.Mode.None);
            normalFrame.gameObject.SetActive(mode == LaptopView.Mode.Normal);
            normalView.texture = laptop.Picture;
            LayNormal();
            for (int i = 0; i < viewSwitch.Count; i++)
            {
                var v = i == (int)mode ? UiVariant.Picked : UiVariant.Switch;
                if (UiKit.VariantOf(viewSwitch[i]) != v) UiKit.SetVariant(viewSwitch[i], v);
            }
            ViewShown = (int)mode;
            ApplyQuestView();
        }

        // Normal's picture lays itself out
        void LayNormal() { }

        void LeaveLaptopView()
        {
            if (laptop != null) laptop.Leave();
            if (backdrop != null) backdrop.enabled = true;
            if (inVrBackdrop != null) inVrBackdrop.enabled = true;
            if (inVrCard != null) inVrCard.gameObject.SetActive(true);
            if (normalFrame != null) normalFrame.gameObject.SetActive(false);
        }

        // Teach from the laptop
        void LaptopTeach()
        {
            var flow = tablet.Flow;
            if (flow != null && flow.State == TrainingState.Menu) flow.StartTeach();
        }

        // Learn from the laptop
        void LaptopLearn()
        {
            var flow = tablet.Flow;
            if (flow == null || flow.State != TrainingState.Menu) return;
            if (flow.Trainee == null || chosenTaskIndex < 0) { tablet.ShowTraining(chosenTaskIndex); return; }
            flow.SelectTask(chosenTaskIndex);
            flow.StartLearn();
        }

        // A choice of a few words on a track, as Learn and Teach are
        System.Collections.Generic.List<Button> Track(Transform parent, string name, Vector2 at, Vector2 size, string[] words, System.Action<int> choose, float font)
        {
            var track = UiKit.Card(parent, name, at, size, UiKit.Surface2, 11f, UiKit.Line, 1f).transform;
            var list = new System.Collections.Generic.List<Button>();
            float part = (size.x - 6f) / words.Length;
            for (int i = 0; i < words.Length; i++)
            {
                int index = i;
                list.Add(UiKit.Button(track, words[i], words[i], new Vector2(3f + i * part, 3f), new Vector2(part, size.y - 6f), UiVariant.Switch, () => choose(index), font, 8f));
            }
            return list;
        }

        static void SetTrack(System.Collections.Generic.List<Button> track, int chosen)
        {
            if (track == null) return;
            for (int i = 0; i < track.Count; i++)
            {
                var v = i == chosen ? UiVariant.Picked : UiVariant.Switch;
                if (UiKit.VariantOf(track[i]) != v) UiKit.SetVariant(track[i], v);
            }
        }

        public static bool[] ControlsUsable(TrainingState state, bool canStart, bool canStop) =>
            new[] { state == TrainingState.Menu, state == TrainingState.Menu, canStart, canStop };

        // The bottom bar's chip
        public static (string word, UiTone tone) StateChip(bool recording, float recordedSeconds, bool trying, bool ready)
        {
            if (recording)
            {
                int s = Mathf.FloorToInt(recordedSeconds);
                return ($"Recording {s / 60}:{s % 60:00}", UiTone.High);
            }
            if (trying) return ("Trying", UiTone.Accent);
            return ready ? ("Ready", UiTone.Safe) : ("Not ready", UiTone.Caution);
        }

        // The hands-free line
        public static string HandsFreeLine(bool lookOn, float lookSeconds, bool voiceOn, bool voiceListening) =>
            "Look to select: " + (lookOn ? LookSelect.Words(lookSeconds) : "off") + " · Voice: " + (!voiceOn ? "off" : voiceListening ? "listening" : "not available");

        void RefreshControls()
        {
            if (controls.Count == 0) return;
            var flow = tablet.Flow;
            var hf = HandsFreeRecording.Instance;
            bool canStart = hf != null && hf.CanStart, canStop = hf != null && hf.CanStop;
            var on = ControlsUsable(flow != null ? flow.State : TrainingState.Menu, canStart, canStop);
            bool running = canStop && !canStart;
            for (int i = 0; i < controls.Count; i++)
            {
                bool usable = on[i] && (!running || i == 3);
                if (controls[i].interactable != usable) controls[i].interactable = usable;
                var v = (i == 2 && usable) || (i == 3 && usable) ? UiVariant.Primary : UiVariant.MenuSecondary;
                if (UiKit.VariantOf(controls[i]) != v) UiKit.SetVariant(controls[i], v);
            }
            bool recording = flow != null && flow.Editor != null && flow.Editor.Recording;
            bool trying = flow != null && flow.Mode == TrainingMode.Learn && flow.State == TrainingState.Practice;
            var (word, tone) = StateChip(recording, recording ? flow.Editor.RecordedSeconds : 0f, trying, readiness.Ready);
            bool ending = trying && hf != null && hf.EndingTry;
            if (ending) (word, tone) = (EndingChip, UiTone.Accent);
            stateChip.Set(word, tone);
            tabletLine.text = ending ? EndingLine(flow.Trial, hf.CountWord)
                : Time.unscaledTime < placedUntil && placedLine.Length > 0 ? placedLine : "Tablet: " + tablet.LaptopLine();
            var first = readiness.Fixes != null && readiness.Fixes.Count > 0 ? readiness.Fixes[0].Text : "";
            fixLine.text = first.Length > 0 ? UiCopy.MenuText(first) : "Everything is set.";
            fixLine.color = first.Length > 0 ? UiKit.Caution : UiKit.Muted;
            var cues = flow != null ? flow.Cues : null;
            var vc = VoiceCommands.Instance;
            handsLine.text = HandsFreeLine(cues == null || cues.lookSelect, cues != null ? cues.lookSeconds : LookSelect.DefaultSeconds,
                cues == null || cues.voiceControl, vc != null && vc.Ready);
            LayNormal();
        }
    }
}
