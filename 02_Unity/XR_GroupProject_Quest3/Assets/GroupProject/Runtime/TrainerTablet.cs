using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The one panel of the trainer
    public sealed partial class TrainerTablet : MonoBehaviour
    {
        [SerializeField] RectTransform area;          // 1000 x 760 canvas units
        [SerializeField] TrainingFlowManager flow;
        [SerializeField] RoomAligner aligner;
        [SerializeField] VirtualKeyboard keyboard;
        [SerializeField] Sprite rounded;              // kept for the scene builder
        [SerializeField] Sprite circle;

        // Tablet pages; new pages go at the end because scenes keep pages by number
        public enum Page { Home, Tasks, Demo, Practice, Feedback, Retry, TeachTutorial, TeachStep, Tracking, Cameras, BodyViews, Calibration, Trainees, History, Calibrate, Calibrating, ShowMeHow, SystemCheck, Feeds, Settings, RecycleBin, TaskComplete }

        const float W = 1000f, H = 760f;
        const int TaskRows = 5, StepRows = 6;
        public const string WaitingForBody = "Waiting for your body. The cameras and the Kinect are looking for you.";
        public const string RetryMessage = "Put the box back on its mark and stand up straight.";

        // A practice dial
        sealed class DialCard
        {
            public const float RedrawDegrees = 0.25f;

            public readonly JointPictogram.Spec Spec;
            public UiShapes Graphic;
            public TMP_Text Value, Guide;
            public float Shown = float.NaN;
            public float? GuideNow;
            public UiTone Tone = UiTone.Safe;
            public readonly System.Func<float, UiTone> ToneAt;
            float drawnValue = float.NaN, drawnGuide = float.NaN;
            UiTone drawnTone;
            bool drawn;
            int shownText = int.MinValue, guideText = int.MinValue;

            public DialCard(JointPictogram.Spec spec)
            {
                Spec = spec;
                ToneAt = x => JointPictogram.ToneOf(Spec, x, GuideNow);
            }

            public void Forget()
            {
                Shown = float.NaN;
                drawn = false;
                shownText = guideText = int.MinValue;
            }

            static bool Moved(float now, float before) => DialMoved(now, before);

            public bool NeedsDrawing => !drawn || Moved(Shown, drawnValue) || Moved(GuideNow ?? float.NaN, drawnGuide) || (!float.IsNaN(Shown) && Tone != drawnTone);

            public void Draw()
            {
                bool has = !float.IsNaN(Shown);
                JointPictogram.Draw(Graphic, Spec, has ? Shown : (float?)null, GuideNow, Tone);
                drawn = true;
                drawnValue = Shown;
                drawnGuide = GuideNow ?? float.NaN;
                drawnTone = Tone;
            }

            // The value and guide words, written only when the whole degrees change
            public void WriteTexts()
            {
                int value = float.IsNaN(Shown) ? int.MinValue + 1 : Mathf.RoundToInt(Shown) * 8 + (int)Tone;
                if (value != shownText)
                {
                    shownText = value;
                    if (float.IsNaN(Shown))
                    {
                        Value.text = "–";
                        Value.color = UiKit.Faint;
                    }
                    else
                    {
                        Value.text = UiCopy.Live(UiCopy.Degrees(Shown));
                        Value.color = UiKit.ToneColor(Tone);
                    }
                }
                int guide = GuideNow.HasValue ? Mathf.RoundToInt(GuideNow.Value) : int.MinValue + 1;
                if (guide != guideText)
                {
                    guideText = guide;
                    Guide.text = GuideNow.HasValue ? $"guide {UiCopy.Degrees(GuideNow.Value)}" : Spec.ZeroText;
                }
            }
        }

        readonly Dictionary<Page, RectTransform> pages = new Dictionary<Page, RectTransform>();
        Page page = Page.Home;
        bool built;
        float lastRefresh = float.NegativeInfinity;
        int taskPage;
        SpatialTyping typing;

        TMP_InputField nameField;
        readonly Dictionary<Page, ListeningChip> listeningChips = new Dictionary<Page, ListeningChip>();
        UiChip bodyChip;
        TMP_Text setupText;                    // the status line's sentence
        UiSwitchRow helpRow, voiceRow;
        readonly List<Button> taskButtons = new List<Button>(), taskDots = new List<Button>();
        readonly List<TMP_Text> taskTitles = new List<TMP_Text>(), taskMetas = new List<TMP_Text>();
        Button previousPage, nextPage;
        TMP_Text tasksPageText, tasksEmpty;
        RowMenu taskMenu;
        Tutorial editingTask;
        TMP_Text retryNote;
        Tutorial offerAskedFor;
        int offerAskedStep = -1;
        TMP_Text practiceHeader, practiceStatus;
        readonly DialCard[] dials = new DialCard[3];
        PaceProgressView paceView;
        UiSegments paceSwitch;
        public static readonly string[] PaceLabels = { "Follow my pace", "Real time" };
        public PaceProgressView PaceView => paceView;
        TMP_Text retryHeader;
        Button retryStart, retryWatch;
        TMP_InputField titleField, descField, stepTitleField, stepDescField;
        readonly List<Button> stepButtons = new List<Button>();
        readonly List<TMP_Text> stepTitles = new List<TMP_Text>(), stepMetas = new List<TMP_Text>();
        Button addStep, stepBack, recButton, pauseButton, stopButton, playButton, deleteStep, stepDone;
        SpeakerButton stepSpeaker;
        TextMeshProUGUI recWord;
        public const float RecSize = 168f, RecTop = 324f, StepRowTop = 540f;
        TMP_Text teachStatus, stepHeader, timerText, stepStatus;
        UiSwitchRow handsFreeRow;
        MovingMeansCard movingMeans;
        public MovingMeansCard MovingMeans => movingMeans;
        Image recLight;
        int timerMode = -1, timerTenths;
        bool pageAnnounced;

        public Page Current => page;
        public string HeaderText => page == Page.Demo ? demoHeader.text : page == Page.Practice ? practiceHeader.text : page == Page.Feedback ? feedbackHeader.text : page.ToString();
        public string FeedbackText => feedbackText;

        void Start()
        {
            Build();
            if (flow != null) flow.StateChanged += _ => Sync();
            Sync();
        }

        void Sync()
        {
            if (!built || flow == null) return;
            switch (flow.State)
            {
                case TrainingState.Menu: Show(page == Page.Tasks || page == Page.Trainees || page == Page.History || page == Page.TaskComplete || page == Page.RecycleBin || IsTrackingPage(page) ? page : Page.Home); break;
                case TrainingState.Demonstration: Show(flow.Mode == TrainingMode.Teach ? (page == Page.TeachStep ? Page.TeachStep : Page.TeachTutorial) : Page.Demo); break;
                case TrainingState.Practice: Show(Page.Practice); break;
                case TrainingState.Feedback: Show(Page.Feedback); break;
                default: Show(Page.Retry); break;
            }
        }

        // Pages that say nothing by themselves
        public static bool QuietPageOf(Page p) => p != Page.Demo && p != Page.Practice && p != Page.Feedback;

        // For pages and overlays made outside the tablet
        public static event System.Action<TrainerTablet> Built;
        public event System.Action<Page> PageShown;
        public event System.Action ObjectsRequested;
        public RectTransform PageArea => area;
        public TrainingFlowManager Flow => flow;
        Button objectsButton, resetFigures;
        ObjectPages objectPages;

        public void Show(Page p)
        {
            if (menu != null && IsSetupPage(p))
            {
                ShowSetup(p);
                return;
            }
            if (objectPages != null) objectPages.Close();
            bool changed = p != page;
            page = p;
            if (changed || !pageAnnounced) Narrator.PageChanged(QuietPageOf(p));
            pageAnnounced = true;
            foreach (var kv in pages)
            {
                if (menu != null && IsSetupPage(kv.Key)) continue;
                bool on = kv.Key == p;
                if (kv.Value.gameObject.activeSelf != on) kv.Value.gameObject.SetActive(on);
                if (on && changed) kv.Value.GetComponent<UiFade>().Play();
            }
            if (keyboard != null && keyboard.gameObject.activeSelf) keyboard.Close();
            if (typing != null) typing.Close();
            Fill();
            lastRefresh = float.NegativeInfinity;
            PageShown?.Invoke(p);
        }

        // Content that changes when a page opens
        void Fill()
        {
            switch (page)
            {
                case Page.Home:
                    nameField.SetTextWithoutNotify(flow.PersonName);
                    FillTraineeRow();
                    break;
                case Page.Tasks:
                    FillTasks();
                    break;
                case Page.Demo:
                    FillStepStart();
                    break;
                case Page.Practice:
                    practiceHeader.text = PracticeTitle(flow.Step, flow.Task.steps.Count, flow.Trial);
                    foreach (var d in dials) d.Forget();
                    UpdatePracticeCues();
                    break;
                case Page.Feedback:
                    FillStepEnd();
                    break;
                case Page.TaskComplete:
                    FillTaskComplete();
                    break;
                case Page.Trainees:
                    FillTrainees();
                    break;
                case Page.History:
                    FillHistory();
                    break;
                case Page.RecycleBin:
                    FillBin();
                    break;
                case Page.Retry:
                    retryHeader.text = $"Trial {flow.Trial + 1}";
                    UiKit.SetLabel(retryStart, $"Start trial {flow.Trial + 1}");
                    break;
                case Page.TeachTutorial:
                    var ed = flow.Editor;
                    if (ed != null && editingTask != null && ed.Open(editingTask)) editingTask = null;
                    if (ed == null || ed.Current == null) break;
                    titleField.SetTextWithoutNotify(ed.Current.title);
                    descField.SetTextWithoutNotify(ed.Current.description);
                    FillSteps();
                    OfferDraft();
                    break;
                case Page.TeachStep:
                    var e = flow.Editor;
                    if (e == null || e.Current == null) break;
                    e.Select(e.Selected);
                    timerMode = -1;
                    stepHeader.text = $"Step {e.Selected + 1} of {e.Current.steps.Count}";
                    stepTitleField.SetTextWithoutNotify(e.Current.steps[e.Selected].title);
                    stepDescField.SetTextWithoutNotify(e.Current.steps[e.Selected].description);
                    if (objectsButton != null) objectsButton.gameObject.SetActive(objectPages != null || ObjectsRequested != null);
                    SetObjectCount(StepObjectCount());
                    break;
                case Page.Tracking:
                case Page.Cameras:
                case Page.BodyViews:
                case Page.Calibration:
                    FillTracking(page);
                    break;
            }
        }

        void FillTasks()
        {
            taskMenu.Close();
            int count = flow.Library.Count, pagesCount = Mathf.Max(1, (count + TaskRows - 1) / TaskRows);
            taskPage = Mathf.Clamp(taskPage, 0, pagesCount - 1);
            for (int i = 0; i < TaskRows; i++)
            {
                int index = taskPage * TaskRows + i;
                if (index >= count) continue;
                var t = flow.Library[index];
                taskTitles[i].text = string.IsNullOrWhiteSpace(t.title) ? "Untitled task" : t.title;
                taskMetas[i].text = UiCopy.TaskMeta(t.BuiltIn, t.author, t.steps.Count);
                taskDots[i].gameObject.SetActive(!t.BuiltIn);
            }
            LayTasks(-1, 0f);
            bool paged = pagesCount > 1;
            previousPage.gameObject.SetActive(paged);
            nextPage.gameObject.SetActive(paged);
            previousPage.interactable = taskPage > 0;
            nextPage.interactable = taskPage < pagesCount - 1;
            tasksPageText.text = paged ? $"{taskPage + 1} of {pagesCount}" : "";
            tasksEmpty.gameObject.SetActive(count == 0);
        }

        void FillSteps()
        {
            var ed = flow.Editor;
            int n = ed.Current.steps.Count;
            for (int i = 0; i < StepRows; i++)
            {
                bool show = i < n;
                stepButtons[i].gameObject.SetActive(show);
                if (!show) continue;
                stepTitles[i].text = string.IsNullOrWhiteSpace(ed.Current.steps[i].title) ? $"Step {i + 1}" : ed.Current.steps[i].title;
                // "12.3 s", and " · Refined" while its refined motion is in use
                SetStepMeta(ed, i);
            }
            bool room = n < TutorialEditor.MaxSteps;
            addStep.gameObject.SetActive(room);
            if (room) UiKit.Place((RectTransform)addStep.transform, StepCell(n), new Vector2(444f, 72f));
        }

        static Vector2 StepCell(int i) => new Vector2(48f + (i % 2) * 460f, 352f + (i / 2) * 84f);

        void Update()
        {
            if (!built || flow == null) return;
            UpdateTracking();
            TickTrim();
            var ed = flow.Editor;
            if (page == Page.TeachStep && ed != null) UpdateRecorder(ed);
            if (page == Page.Practice)
            {
                UpdateDials(Time.unscaledDeltaTime);
                UpdatePace();
            }
            if (page == Page.Feedback || page == Page.Demo) UpdateTimeline();
            if (page == Page.Practice || page == Page.Demo) UpdateCount();
            if (Time.unscaledTime - lastRefresh < 0.1f) return;
            lastRefresh = Time.unscaledTime;
            UpdateFrame();
            var learner = flow.Learner;
            switch (page)
            {
                case Page.Home:
                    var (word, tone) = QuestBodyChip(BodyChip(learner));
                    bodyChip.Set(word, tone);
                    UpdateHomeHeader();
                    RefreshSetup(learner);
                    UpdateRecycleBin();
                    break;
                case Page.Settings:
                    UpdateSettings();
                    break;
                case Page.Demo:
                    UpdateStepStart();
                    break;
                case Page.Retry:
                    RefreshWatch(retryWatch);
                    SetNote(retryNote, -1);
                    break;
                case Page.Practice:
                    foreach (var d in dials) d.WriteTexts();
                    bool lost = learner == null || !learner.HasBody;
                    if (practiceStatus.gameObject.activeSelf != lost) practiceStatus.gameObject.SetActive(lost);
                    UpdatePracticeCues();
                    break;
                case Page.History:
                    UpdateHistory();
                    break;
                case Page.TeachTutorial:
                    UpdateTeachStatus(ed);
                    break;
                case Page.TeachStep:
                    var hands = HandsFreeRecording.Instance;
                    handsFreeRow.Set(hands != null && hands.Armed);
                    var offer = ed != null && !ed.Recording ? TrainingObjects.Instance?.OfferForStep() : null;
                    string under = ReadyLine(timerMode, stepStatusOwn, offer != null ? offer.name : null);
                    string added = TrainingObjects.Instance != null ? TrainingObjects.Instance.JustAdded : "";
                    if (added.Length > 0) under = added;
                    if (ed != null && stepStatus.text != under) stepStatus.text = under;
                    SetObjectCount(StepObjectCount());
                    break;
            }
        }

        public static string ReadLabel => Narrator.Reading ? "Stop reading" : "Read aloud";

        void UpdateRecorder(TutorialEditor ed)
        {
            bool rec = ed.RecorderState == StepRecorder.Mode.Recording, paused = ed.RecorderState == StepRecorder.Mode.Paused;
            float pulse = 0.775f + 0.225f * Mathf.Cos(Time.unscaledTime * Mathf.PI * 2f);
            var c = rec ? UiKit.Record : paused ? UiKit.Caution : UiKit.RecordIdle;
            if (rec) c.a = pulse;
            recLight.color = c;
            var hf = HandsFreeRecording.Instance;
            bool counting = hf != null && hf.Now == HandsFreeRecording.Phase.Countdown;
            int mode = ed.Recording ? 1 : counting ? 3 : ed.HasFrames(ed.Selected) ? 2 : 0;
            bool refined = mode == 2 && ed.UsesRefined(ed.Selected);
            int tenths = mode == 1 ? Mathf.FloorToInt(ed.RecordedSeconds * 10f) : mode == 2 ? Mathf.RoundToInt(ed.StepSeconds(ed.Selected) * 10f) + (refined ? 1000000 : 0)
                : mode == 3 ? hf.CountWord.GetHashCode() : 0;
            if (mode != timerMode || tenths != timerTenths)
            {
                timerMode = mode;
                timerTenths = tenths;
                var (line1, line2) = StepState(mode, ed.RecordedSeconds, ed.StepSeconds(ed.Selected), hf != null ? hf.CountWord : "", StepObjectNames(), refined);
                timerText.text = line1;
                timerText.color = mode == 1 ? UiKit.High : UiKit.Text;
                stepStatusOwn = line2;
            }
            recWord.text = ed.Recording || counting ? "Stop" : "Start";
            recButton.interactable = true;
            pauseButton.interactable = ed.Recording;
            stopButton.interactable = ed.Recording;
            playButton.interactable = !ed.Recording && !counting && ed.HasFrames(ed.Selected);
            objectsButton.interactable = !ed.Recording && !counting;
            stepBack.interactable = !ed.Recording && !counting;
            stepDone.interactable = !ed.Recording && !counting;
            deleteStep.interactable = !ed.Recording && !counting && ed.Current != null && ed.Current.steps.Count > 1;
            UiKit.SetLabel(pauseButton, paused ? "Resume" : "Pause");
        }

        // The live body, as a chip
        public static (string word, UiTone tone) BodyChip(SkeletonView learner)
        {
            if (learner == null) return ("Looking for you", UiTone.Caution);
            if (learner.Source != SkeletonView.SourceKind.Kinect) return ("Reference motion", UiTone.Resting);
            switch (learner.TrackingBand)
            {
                case Band.Good: return ("Tracking you", UiTone.Safe);
                case Band.Warn: return ("Looking for you", UiTone.Caution);
                case Band.Bad: return ("Body tracking is off", UiTone.High);
                default: return ("Looking for you", UiTone.Caution);
            }
        }

        // The status row at the bottom of the home page
        void RefreshSetup(SkeletonView learner) => RefreshStatusRow();

        // Calibrate on the home page
        public void CalibrateAll() => OpenCalibrate();

        public static bool DialMoved(float now, float before) =>
            float.IsNaN(now) != float.IsNaN(before) || (!float.IsNaN(now) && Mathf.Abs(now - before) >= DialCard.RedrawDegrees);

        SkeletonView Guide => flow.Ghost != null && flow.Ghost.isActiveAndEnabled && flow.Ghost.HasBody ? flow.Ghost : null;

        static float? AngleOf(SkeletonView v, int dial)
        {
            if (v == null || !v.HasBody) return null;
            var a = dial == 0 ? v.Angles.TrunkFlexion : v.Angles.KneeFlexion[dial - 1];
            return a.Valid ? a.Value : (float?)null;
        }

        // The dials follow every frame, eased so they glide rather than jump
        void UpdateDials(float dt)
        {
            var learner = flow.Learner;
            var guide = Guide;
            float k = 1f - Mathf.Exp(-Mathf.Max(0f, dt) / 0.1f);
            for (int i = 0; i < dials.Length; i++)
            {
                var d = dials[i];
                float? v = AngleOf(learner, i);
                d.GuideNow = AngleOf(guide, i);
                if (v.HasValue) d.Shown = float.IsNaN(d.Shown) ? v.Value : Mathf.Lerp(d.Shown, v.Value, k);
                else d.Shown = float.NaN;
                if (!float.IsNaN(d.Shown)) d.Tone = UiCopy.Steady(d.Tone, d.Shown, d.ToneAt);
                if (d.NeedsDrawing) d.Draw();
            }
        }

        public static Band MatchBand(float value, float guide)
        {
            float d = Mathf.Abs(value - guide);
            return d <= 15f ? Band.Good : d <= 30f ? Band.Warn : Band.Bad;
        }

        void Build()
        {
            if (built || area == null) return;
            built = true;
            UiKit.Rounded = UiSprites.Rounded;
            var own = area.gameObject.GetComponent<Image>();
            if (own != null) own.enabled = false;
            UiKit.Frame(area, 12f, UiKit.RadiusPanel, UiKit.Surface);
            AddBackPlate();
            QuietCarryBar();
            BuildFrame();
            if (MainMenu.WantedHere) menu = MainMenu.Create(this);

            BuildHome();
            BuildSettings();
            BuildTasks();
            BuildDemo();
            BuildPractice();
            BuildFeedback();
            BuildRetry();
            BuildTaskComplete();
            BuildTrainees();
            BuildHistory();
            BuildTeachTutorial();
            BuildTeachStep();
            BuildTracking();
            BuildRecycleBin();
            VoiceWords.MarkTablet(area);
            VoiceUi.Attach(area);
            typing = GetComponent<SpatialTyping>();
            if (typing == null) typing = gameObject.AddComponent<SpatialTyping>();
            if (typing.Ready) typing.Attach(area);
            else if (keyboard != null) keyboard.Attach(area);
            foreach (var kv in pages) kv.Value.gameObject.SetActive(kv.Key == page);
            var screen = area.GetComponentInParent<Canvas>();
            UiKit.GammaVertexColours(screen != null ? (Component)screen.rootCanvas : area);
            var objects = FindFirstObjectByType<TrainingObjects>();
            if (objects != null) objectPages = ObjectPages.Create(area, objects);
            if (objectPages != null) VoiceWords.AddOverlay((RectTransform)objectPages.transform);
            BuildNotice();
            if (menu != null) menu.TabletBuilt();
            Built?.Invoke(this);
        }

        // A thin dark plate behind the panel, in the material of its carry bar
        void AddBackPlate()
        {
            if (!Application.isPlaying) return;
            if (transform.parent != null && transform.parent.Find("Back Plate") != null) return;
            Material like = null;
            var bar = transform.parent != null ? transform.parent.Find("Handle Bar") : null;
            if (bar != null && bar.TryGetComponent<Renderer>(out var r)) like = r.sharedMaterial;
            UiKit.BackPlate(area, like);
        }

        void QuietCarryBar()
        {
            if (!Application.isPlaying || transform.parent == null) return;
            var bar = transform.parent.Find("Handle Bar");
            if (bar == null || !bar.TryGetComponent<Renderer>(out var r) || r.sharedMaterial == null) return;
            var m = new Material(r.sharedMaterial) { name = "Tablet Carry Bar" };
            m.color = UiKit.LineStrong;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", UiKit.LineStrong);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.45f);
            r.sharedMaterial = m;
        }

        RectTransform NewPage(Page p, string title, string corner, UnityEngine.Events.UnityAction cornerAction, out TMP_Text header)
        {
            var rt = UiKit.Rect(AreaFor(p), p + " Page", Vector2.zero, new Vector2(W, H));
            UiKit.Fill(rt);
            rt.gameObject.AddComponent<UiFade>();
            pages[p] = rt;
            bool tasks = TasksBesideHome(p) && corner == "Home";
            float cornerLeft = tasks ? 808f - TasksWidth - VoiceUi.IconGap : 808f;
            float iconRight = corner != null || p == Page.TeachStep ? cornerLeft - VoiceUi.IconGap : 952f;
            header = UiKit.Title(rt, "Header", title, new Vector2(48f, 32f), new Vector2(iconRight - VoiceUi.IconSize - VoiceUi.TitleGap - 48f, 64f));
            if (corner != null) UiKit.Button(rt, "Corner", corner, new Vector2(808f, 32f), new Vector2(144f, 64f), UiVariant.Quiet, cornerAction);
            if (tasks)
            {
                var b = LearnGlyphs.Button(rt, "Tasks", "Tasks", new Vector2(cornerLeft, 32f), new Vector2(TasksWidth, 64f), UiVariant.Quiet, BackToTasks, LearnGlyphs.Kind.List);
                VoiceWords.Also(b, "back to tasks");
            }
            listeningChips[p] = VoiceUi.Chip(rt, new Vector2(iconRight, 32f));
            listeningChips[p].Title = header;
            listeningChips[p].MainWordOnly = tasks;
            return rt;
        }

        public const float TasksWidth = 152f;
        public static bool TasksBesideHome(Page p) => p == Page.Demo || p == Page.Practice || p == Page.Feedback || p == Page.Retry;

        // Tasks on a step's page
        void BackToTasks()
        {
            if (flow == null) return;
            flow.BackToMenu();
            Show(Page.Tasks);
        }

        static Button Primary(RectTransform rt, string name, string label, UnityEngine.Events.UnityAction onClick) =>
            UiKit.Button(rt, name, label, new Vector2(48f, 632f), new Vector2(904f, UiKit.PrimaryHeight), UiVariant.Primary, onClick);

        void BuildHome()
        {
            var rt = NewPage(Page.Home, UiCopy.TrainerName, null, null, out var title);
            title.fontSize = HomeTitleSize;
            UiKit.Place(title.rectTransform, new Vector2(48f, 32f), new Vector2(HomeTitleWidth, 64f));
            homeTitle = title;
            Gear(rt);
            if (listeningChips.TryGetValue(Page.Home, out var listening) && listening != null)
            {
                listening.TopRight = HomeListeningTopRight;
                listening.Title = null;
            }
            bodyChip = new UiChip(rt, "Live Body", new Vector2(HomeBodyChipRight, 40f), 48f, true);
            bodyChip.Set("Looking for you", UiTone.Caution);
            UiKit.FieldLabel(rt, "Your name", new Vector2(48f, 120f), 400f);
            nameField = UiKit.Input(rt, "Name", "Type your name", HomeName.position, HomeName.size, UiKit.SizeBody, false);
            nameField.onValueChanged.AddListener(v => flow.PersonName = v.Trim());
            nameField.gameObject.SetActive(false);
            BuildTraineeRow(rt);
            CompactTile(UiParts.Tile(rt, "Teach", "Teach", "Record a task in steps", HomeTeach.position, HomeTeach.size, UiParts.TeachIcon, () => flow.StartTeach()));
            CompactTile(UiParts.Tile(rt, "Learn", "Learn", "Practise a recorded task", HomeLearn.position, HomeLearn.size, UiParts.LearnIcon,
                () => Show(Page.Trainees)));
            // System check, its dot in the status colour, and Reset figures, the same as in Settings
            SystemCheckButton(rt, HomeSystemCheck);
            resetFigures = ResetFiguresButton(rt, HomeResetFigures);
            BuildRecycleBinButton(rt);
            if (menu != null)
            {
                UiKit.Button(rt, "Back To Setup", "Back to setup", HomeBackToSetup.position, HomeBackToSetup.size, UiVariant.Secondary, () => menu.ShowMenu());
            }
            else
            {
                UiKit.Button(rt, "Calibrate", "Calibrate", HomeCalibrate.position, HomeCalibrate.size, UiVariant.Secondary, CalibrateAll);
                UiKit.Button(rt, "Tracking", "Cameras and tracking", HomeTracking.position, HomeTracking.size, UiVariant.Secondary, () => Show(Page.Tracking));
            }
            // The status line
            BuildStatusRow(rt);
        }

        void BuildTasks()
        {
            var rt = NewPage(Page.Tasks, "Choose a task", "Back", () => Show(Page.Trainees), out _);
            for (int i = 0; i < TaskRows; i++)
            {
                int row = i;
                var b = UiParts.Row(rt, "Task " + i, new Vector2(48f, TaskTop + i * TaskPitch), new Vector2(904f, TaskHeight), () => StartTask(row), out var title, out var meta);
                // The words stop short of the three dots at the right
                UiKit.Place(title.rectTransform, new Vector2(28f, 6f), new Vector2(DotsLeft - 16f - 28f, TaskHeight / 2f + 2f));
                UiKit.Place(meta.rectTransform, new Vector2(28f, TaskHeight / 2f + 6f), new Vector2(DotsLeft - 16f - 28f, TaskHeight / 2f - 10f));
                taskDots.Add(RowMenu.Dots(b.transform, new Vector2(DotsLeft, (TaskHeight - RowMenu.DotsSize) / 2f), () => OpenTaskMenu(row)));
                taskButtons.Add(b);
                taskTitles.Add(title);
                taskMetas.Add(meta);
            }
            previousPage = UiKit.Button(rt, "Previous Page", "Previous", new Vector2(48f, 632f), new Vector2(200f, 64f), UiVariant.Secondary, () => { taskPage--; Fill(); });
            tasksPageText = UiKit.OneLine(rt, "Page", "", new Vector2(264f, 632f), new Vector2(472f, 64f), UiKit.SizeLabel, UiKit.Muted, false, TextAlignmentOptions.Center);
            nextPage = UiKit.Button(rt, "Next Page", "Next", new Vector2(752f, 632f), new Vector2(200f, 64f), UiVariant.Secondary, () => { taskPage++; Fill(); });
            tasksEmpty = UiKit.Paragraph(rt, "Empty", "No tasks yet. Record one with Teach.", new Vector2(48f, 300f), new Vector2(904f, 80f), 28f, UiKit.Muted, TextAlignmentOptions.Center);
            tasksEmpty.gameObject.SetActive(false);
            taskMenu = new RowMenu(rt);
        }

        const float TaskTop = 120f, TaskPitch = 100f, TaskHeight = 88f, TaskRowsEnd = 620f;

        // The task rows from the top
        void LayTasks(int at, float cardHeight)
        {
            int count = flow.Library.Count;
            bool room = at >= 0 && cardHeight > 0f;
            float extra = room ? Mathf.Max(0f, cardHeight - TaskHeight) : 0f;
            for (int i = 0; i < TaskRows; i++)
            {
                float y = TaskTop + i * TaskPitch + (room && i > at ? extra : 0f);
                UiKit.Place((RectTransform)taskButtons[i].transform, new Vector2(48f, y), new Vector2(904f, TaskHeight));
                bool show = taskPage * TaskRows + i < count && !(room && i == at) && y + TaskHeight <= TaskRowsEnd;
                if (taskButtons[i].gameObject.activeSelf != show) taskButtons[i].gameObject.SetActive(show);
            }
        }

        void StartTask(int row)
        {
            flow.SelectTask(taskPage * TaskRows + row);
            flow.StartLearn();
        }

        // a training's three dots

        void OpenTaskMenu(int row)
        {
            int index = taskPage * TaskRows + row;
            if (index < 0 || index >= flow.Library.Count) return;
            var t = flow.Library[index];
            if (t.BuiltIn) return;
            taskMenu.Open(taskDots[row], () => EditTask(t), () => AskRemoveTask(t, row));
        }

        void EditTask(Tutorial t)
        {
            if (t == null || t.BuiltIn || flow.State != TrainingState.Menu || flow.Editor == null) return;
            editingTask = t;
            flow.StartTeach();
            editingTask = null;
        }

        void AskRemoveTask(Tutorial t, int row)
        {
            string title = string.IsNullOrWhiteSpace(t.title) ? "Untitled task" : t.title.Trim();
            taskMenu.Confirm((RectTransform)taskButtons[row].transform, BinText.Question(title), BinText.TrainingLine(title, t.steps.Count),
                () => RemoveTask(t), h => LayTasks(row, h));
        }

        void RemoveTask(Tutorial t)
        {
            try { RecycleBin.Remove(t); }
            catch (System.Exception e) { Notice($"{t.title} could not be removed: {UiCopy.Clean(e.Message)}"); }
            flow.RefreshLibrary(null);
            FillTasks();
        }

        void BuildPractice()
        {
            var rt = NewPage(Page.Practice, "", "Home", () => flow.BackToMenu(), out practiceHeader);
            paceView = new PaceProgressView(rt, "Task Progress", new Vector2(48f, 112f), new Vector2(488f, 96f));
            paceSwitch = new UiSegments(rt, "Pace", new Vector2(552f, 128f), new Vector2(400f, 64f), PaceLabels,
                new[] { "Follow My Pace", "Real Time" }, i => { flow.Pace = i == 0 ? PaceMode.FollowMyPace : PaceMode.RealTime; paceSwitch.Select(i); }, UiKit.MinTextSize);
            BuildPracticeCues(rt);
            dials[0] = DialCardAt(rt, JointPictogram.Back, "Back bend", new Vector2(48f, DialTop));
            dials[1] = DialCardAt(rt, JointPictogram.Knee, "Left knee", new Vector2(355f, DialTop));
            dials[2] = DialCardAt(rt, JointPictogram.Knee, "Right knee", new Vector2(662f, DialTop));
            practiceStatus = UiKit.Label(rt, "Status", WaitingForBody, new Vector2(48f, PracticeStatusTop), new Vector2(904f, 32f), UiKit.SizeLabel, TextAlignmentOptions.TopLeft);
            practiceStatus.color = UiKit.Caution;
            LearnGlyphs.Button(rt, "Reset", "Reset", new Vector2(48f, TryRowTop), new Vector2(ResetWidth, TryRowHeight), UiVariant.Secondary,
                () => flow.ResetTry(), LearnGlyphs.Kind.Restart);
            UiKit.Button(rt, "Stop", "Stop", new Vector2(48f + ResetWidth + 16f, TryRowTop), new Vector2(StopWidth, TryRowHeight), UiVariant.Primary, () => flow.Next());
            // The start count after Reset, as on the heads-up display
            BuildCount(Page.Practice, rt);
        }

        // The progress card and the pace switch follow the guide's playback
        void UpdatePace()
        {
            if (paceView == null) return;
            paceSwitch.Select(flow.Pace == PaceMode.FollowMyPace ? 0 : 1);
            var guide = flow.GuidePlayback;
            if (guide == null)
            {
                paceView.Set(0f, "Task", "The guide is the reference motion", false);
                return;
            }
            var (step, mode) = PaceProgressView.Lines(guide);
            paceView.Set(guide.Progress, step, mode, guide.Finished);
        }

        // A compact dial card under the trial's switches
        DialCard DialCardAt(RectTransform parent, JointPictogram.Spec spec, string name, Vector2 at)
        {
            var card = UiKit.Card(parent, name + " Card", at, new Vector2(290f, DialHeight), UiKit.Surface2);
            var d = new DialCard(spec);
            d.Graphic = UiKit.Shapes(card.transform, "Pictogram", new Vector2(12f, (DialHeight - 112f) / 2f), new Vector2(112f, 112f));
            d.Graphic.gameObject.AddComponent<Canvas>();
            d.Draw();
            UiKit.OneLine(card.transform, "Name", name, new Vector2(136f, 14f), new Vector2(142f, 30f), UiKit.SizeLabel, UiKit.Muted);
            d.Value = UiKit.OneLine(card.transform, "Value", "–", new Vector2(136f, 46f), new Vector2(146f, 60f), 52f, UiKit.Faint, true);
            d.Guide = UiKit.OneLine(card.transform, "Guide", spec.ZeroText, new Vector2(136f, 108f), new Vector2(146f, 28f), UiKit.SizeCaption, UiKit.Muted);
            return d;
        }

        void BuildRetry()
        {
            var rt = NewPage(Page.Retry, "", "Home", () => flow.BackToMenu(), out retryHeader);
            var t = UiKit.Paragraph(rt, "Body", RetryMessage, new Vector2(48f, 160f), new Vector2(904f, 160f), UiKit.SizeHeading, UiKit.Text);
            t.fontStyle = FontStyles.Normal;
            retryNote = UiKit.OneLine(rt, "Object Note", "", new Vector2(48f, 492f), new Vector2(904f, 32f), UiKit.SizeCaption, UiKit.Muted);
            retryWatch = LearnGlyphs.Button(rt, "Whole Task", WatchLabel, new Vector2(48f, 536f), new Vector2(WholeTaskWidth, WholeTaskHeight), UiVariant.Secondary,
                ToggleWatch, LearnGlyphs.Kind.Play);
            retryStart = Primary(rt, "Start", "Start", () => flow.Next());
        }

        // "Whole task", and Stop while it plays
        public const string WatchLabel = "Whole task", WatchStopLabel = "Stop";

        void RecordPressed()
        {
            var ed = flow.Editor;
            if (ed == null) return;
            var hf = HandsFreeRecording.Instance;
            if (ed.Recording || (hf != null && hf.Now == HandsFreeRecording.Phase.Countdown))
            {
                if (hf == null || !hf.RequestStop()) ed.StopRecording();
                return;
            }
            StartRecordingAsked();
        }

        public void StartRecordingAsked()
        {
            var ed = flow != null ? flow.Editor : null;
            if (ed == null || ed.Recording || BoxAsked) return;
            var hf = HandsFreeRecording.Instance;
            if (hf != null && hf.Now != HandsFreeRecording.Phase.Idle) return;
            void Start()
            {
                boxNotice = false;
                if (hf == null || !hf.RequestStart()) ed.StartRecording();
            }
            var objects = TrainingObjects.Instance;
            WatchTrims(ed);
            var teacher = flow.Learner;
            var near = objects != null && teacher != null && teacher.HasBody ? objects.BoxToAddAtStart(teacher.SteadyPosition(KJ.SpineBase)) : null;
            var offer = near ?? (objects != null ? objects.OfferForStep() : null);
            if (offer != null && (offerAskedFor != ed.Current || offerAskedStep != ed.Selected))
            {
                offerAskedFor = ed.Current;
                offerAskedStep = ed.Selected;
                Confirm(near != null ? NearWords(offer.name) : OfferWords(offer.name),
                    "Add " + offer.name, () => { objects.AddAtStart(offer); Start(); },
                    NoBoxLabel, Start, AddItWords, NoBoxWords);
                boxNotice = true;
                return;
            }
            Start();
        }

        bool boxNotice;
        public bool BoxAsked => boxNotice && NoticeShown;

        TutorialEditor trimsOf;
        void WatchTrims(TutorialEditor ed)
        {
            if (ed == null || ed == trimsOf) return;
            if (trimsOf != null) trimsOf.RecordingStopped -= OnRecordingStoppedForTrim;
            trimsOf = ed;
            ed.RecordingStopped += OnRecordingStoppedForTrim;
        }

        void OnRecordingStoppedForTrim(int step, bool kept)
        {
            if (kept && trimsOf != null && trimsOf.LastTrim.Any) AskTrim(trimsOf.LastTrim);
        }

        // The box question's notice
        public static string NearWords(string name) =>
            $"{name} is next to you. Add it to this step?\n{UiKit.Tinted(SayAddItLine, MainMenu.Text2)}";

        public static string OfferWords(string name) =>
            $"{name} is set up but not in this step. Add it before recording?\n{UiKit.Tinted(SayAddItLine, MainMenu.Text2)}";

        // The step page's state in two lines
        public static (string line1, string line2) StepState(int mode, float recordedSeconds, float stepSeconds, string count, string with = "", bool refined = false)
        {
            switch (mode)
            {
                case 1:
                    int s = Mathf.FloorToInt(recordedSeconds);
                    return ("Recording", $"{s / 60}:{s % 60:00}");
                case 3: return (count.Length > 0 ? "Starting in " + count : "Starting", "Hold the start pose");
                case 2:
                    if (refined)
                        return ("Ready", string.IsNullOrEmpty(with) ? $"{stepSeconds:0.0} s, refined. Start records it again." : $"{stepSeconds:0.0} s with {with}, refined. Start records it again.");
                    return ("Ready", string.IsNullOrEmpty(with) ? $"{stepSeconds:0.0} s recorded. Start records it again." : $"{stepSeconds:0.0} s recorded with {with}. Start records it again.");
                default: return ("Ready", "Not recording yet. Set the box, then Start.");
            }
        }

        void SetNote(TMP_Text note, int step)
        {
            var objects = TrainingObjects.Instance;
            string text = "";
            if (objects != null && flow.Task != null)
            {
                var preview = TaskPreview.Of(flow);
                int shown = preview != null && preview.Playing ? preview.Step : step;
                text = shown >= 0 ? objects.PlaybackNote(flow.Task, shown)
                    : objects.TaskHasObjects(flow.Task) || flow.Task.BuiltIn ? "" : "This task was recorded without an object.";
            }
            if (note.text != text) note.text = text;
        }

        void ToggleWatch()
        {
            TaskPreview.Of(flow).Toggle();
            WatchChanged(false);
        }

        void WatchChanged(bool playing)
        {
            if (demoWatch != null) RefreshWatch(demoWatch);
            if (retryWatch != null) RefreshWatch(retryWatch);
        }

        void OnEnable() => TaskPreview.Changed += WatchChanged;
        void OnDisable() => TaskPreview.Changed -= WatchChanged;

        void RefreshWatch(Button button)
        {
            var preview = flow != null ? TaskPreview.Of(flow) : null;
            bool show = preview != null && (preview.CanPlay || preview.Playing);
            if (button.gameObject.activeSelf != show) button.gameObject.SetActive(show);
            if (show) LearnGlyphs.Set(button, preview.Playing ? WatchStopLabel : WatchLabel, preview.Playing ? LearnGlyphs.Kind.Stop : LearnGlyphs.Kind.Play);
        }

        void BuildTeachTutorial()
        {
            var rt = NewPage(Page.TeachTutorial, "New tutorial", "Back", () => flow.BackToMenu(), out _);
            titleField = UiKit.Input(rt, "Title", "Tutorial title", new Vector2(48f, 120f), new Vector2(904f, 72f), UiKit.SizeBody, false);
            titleField.onValueChanged.AddListener(v => flow.Editor?.SetTitle(v));
            descField = UiKit.Input(rt, "Description", "What the learner will practise", new Vector2(48f, 204f), new Vector2(904f, 96f), UiKit.SizeLabel, true);
            descField.onValueChanged.AddListener(v => flow.Editor?.SetDescription(v));
            UiKit.OneLine(rt, "Steps Label", "Steps", new Vector2(48f, 312f), new Vector2(300f, 32f), UiKit.SizeLabel, UiKit.Muted);
            for (int i = 0; i < StepRows; i++)
            {
                int row = i;
                var b = UiParts.Row(rt, "Step " + i, StepCell(i), new Vector2(444f, 72f), () => OpenStep(row), out var title, out var meta, 72f, 28f, UiKit.SizeCaption);
                UiKit.Badge(b.transform, (i + 1).ToString(), new Vector2(16f, 16f));
                stepButtons.Add(b);
                stepTitles.Add(title);
                stepMetas.Add(meta);
            }
            addStep = UiKit.Button(rt, "Add Step", "Add step", StepCell(1), new Vector2(444f, 72f), UiVariant.Quiet,
                () => { if (flow.Editor != null && flow.Editor.AddStep()) OpenStep(flow.Editor.Selected); });
            teachStatus = UiKit.OneLine(rt, "Status", "", new Vector2(48f, 596f), new Vector2(904f, 30f), UiKit.SizeCaption, UiKit.Muted);
            // Save, the page's width
            Primary(rt, "Save", "Save", () =>
            {
                if (flow.Editor != null && flow.Editor.Save()) SavedForRefine();
                FillSteps();
            });
        }

        void OpenStep(int index)
        {
            if (flow.Editor == null) return;
            flow.Editor.Select(index);
            Show(Page.TeachStep);
        }

        void BuildTeachStep()
        {
            var rt = NewPage(Page.TeachStep, "", null, null, out stepHeader);
            stepHeader.rectTransform.sizeDelta = new Vector2(744f, 64f);
            stepBack = UiKit.Button(rt, "Corner", "Back", new Vector2(808f, 32f), new Vector2(144f, 64f), UiVariant.Quiet,
                () => { if (flow.Editor == null || !flow.Editor.Recording) Show(Page.TeachTutorial); });
            stepTitleField = UiKit.Input(rt, "Step Title", "Step title", new Vector2(48f, TeachTitleTop), new Vector2(904f, 72f), UiKit.SizeBody, false);
            stepTitleField.onValueChanged.AddListener(v => flow.Editor?.SetStepTitle(v));
            stepDescField = UiKit.Input(rt, "Step Description", "What to do in this step", new Vector2(48f, TeachDescTop), new Vector2(StepDescWidth, TeachDescHeight), UiKit.SizeLabel, true);
            stepDescField.onValueChanged.AddListener(v => flow.Editor?.SetStepDescription(v));
            stepSpeaker = SpeakerButton.Build(rt, "Read", new Vector2(952f - SpeakerButton.Size, TeachDescTop + (TeachDescHeight - SpeakerButton.Size) / 2f),
                () => stepTitleField.text + ". " + stepDescField.text);

            recButton = UiKit.Button(rt, "Record", "", new Vector2(48f, RecTop), new Vector2(RecSize, RecSize), UiVariant.Secondary, RecordPressed, 0f, RecSize / 2f);
            var ring = UiKit.Shapes(recButton.transform, "Ring", Vector2.zero, new Vector2(RecSize, RecSize));
            ring.Ring(new Vector2(RecSize / 2f, RecSize / 2f), RecSize / 2f - 4f, 4f, UiKit.LineStrong);
            ring.Commit();
            recLight = UiKit.Circle(recButton.transform, "Light", new Vector2((RecSize - 100f) / 2f, (RecSize - 100f) / 2f), 100f, UiKit.RecordIdle);
            recWord = UiKit.OneLine(rt, "Record Word", "Start", new Vector2(48f, RecTop + RecSize + 4f), new Vector2(RecSize, 36f), 26f, UiKit.Text, true, TextAlignmentOptions.Center);
            VoiceWords.AddShownBy(recButton, () => recWord.text, recWord);
            const float stateWidth = StateWidth;
            timerText = UiKit.OneLine(rt, "Timer", "Ready", new Vector2(240f, RecTop + 8f), new Vector2(stateWidth, 64f), 52f, UiKit.Text, true);
            timerText.enableAutoSizing = true;
            timerText.fontSizeMin = 40f;
            timerText.fontSizeMax = 52f;
            movingMeans = MovingMeansCard.Build(rt, "Moving Means Card", new Vector2(MovingMeansLeft, MovingMeansTop));
            handsFreeRow = new UiSwitchRow(rt, "Hands Free", "Hands-free", new Vector2(728f, 350f), new Vector2(224f, 72f),
                () => { var hf = HandsFreeRecording.Instance; if (hf != null) hf.SetArmed(!hf.Armed); });
            stepStatus = UiKit.Paragraph(rt, "Status", "", new Vector2(240f, RecTop + 76f), new Vector2(stateWidth, 96f), 24f, UiKit.Muted);
            stepStatus.lineSpacing = 0f;
            stepStatus.maxVisibleLines = 3;
            pauseButton = UiKit.Button(rt, "Pause", "Pause", new Vector2(48f, 516f), new Vector2(290f, 72f), UiVariant.Secondary, () => flow.Editor?.TogglePause());
            pauseButton.gameObject.SetActive(false);
            handsFreeRow.Button.gameObject.SetActive(false);
            stopButton = UiKit.Button(rt, "Stop Hidden", "Stop", new Vector2(355f, 516f), new Vector2(290f, 72f), UiVariant.Secondary, () => flow.Editor?.StopRecording());
            stopButton.gameObject.SetActive(false);
            playButton = UiKit.Button(rt, "Play", "Play", new Vector2(48f, StepRowTop), new Vector2(StepRowWidth, 72f), UiVariant.Secondary, () => flow.Editor?.PlayStep());
            objectsButton = UiKit.Button(rt, "Objects", "Objects", new Vector2(952f - StepRowWidth, StepRowTop), new Vector2(StepRowWidth, 72f), UiVariant.Secondary,
                () =>
                {
                    if (flow.Editor != null && flow.Editor.Recording) return;
                    if (objectPages != null) objectPages.Open(() => Show(Page.TeachStep));
                    else ObjectsRequested?.Invoke();
                });
            BuildObjectsCount();
            deleteStep = UiKit.Button(rt, "Delete", "Delete step", new Vector2(48f, 632f), new Vector2(290f, 88f), UiVariant.QuietDanger,
                () => { flow.Editor?.DeleteStep(); Show(Page.TeachTutorial); });
            stepDone = UiKit.Button(rt, "Done", "Done", new Vector2(355f, 632f), new Vector2(597f, 88f), UiVariant.Primary,
                () => { if (flow.Editor != null && !flow.Editor.Recording) Show(Page.TeachTutorial); });
        }

        // The step page's parts
        public const float TeachTitleTop = 112f, TeachDescTop = 196f, TeachDescHeight = 80f, StepDescWidth = 904f - SpeakerButton.Size - 16f;
        public const float StepRowWidth = 444f, MovingMeansLeft = 952f - MovingMeansCard.Width, MovingMeansTop = 288f, StateWidth = 290f;
        public const float CountPillHeight = 36f, ObjectsGlyphSize = 28f;
        UiShapes objectsGlyph;
        Image objectsPill;
        TMP_Text objectsCount;
        int shownCount = -1;

        public SpeakerButton StepSpeaker => stepSpeaker;

        // The line under "Ready"
        public static string ReadyLine(int mode, string own, string offered) =>
            (mode == 0 || mode == 2) && !string.IsNullOrEmpty(offered) ? TrainingObjects.OfferWords(offered) : own;

        // The step's objects by name, "" with none
        static string StepObjectNames()
        {
            var objects = TrainingObjects.Instance;
            if (objects == null || !objects.Teaching || objects.Current.Count == 0) return "";
            var names = System.Linq.Enumerable.ToList(System.Linq.Enumerable.Select(objects.Current, o => o.name));
            return names.Count == 1 ? names[0] : string.Join(", ", names.GetRange(0, names.Count - 1)) + " and " + names[names.Count - 1];
        }

        // The number of objects in the step being taught
        static int StepObjectCount()
        {
            var objects = TrainingObjects.Instance;
            return objects != null && objects.Teaching ? objects.Current.Count : 0;
        }

        // The Objects button's count pill
        public static string ObjectCountWords(int n) => Mathf.Max(0, n).ToString(CultureInfo.InvariantCulture);
        public static float CountPillWidth(string number) => Mathf.Max(CountPillHeight, 20f + 13f * (number ?? "").Length);
        public string ObjectCountShown => objectsCount != null ? objectsCount.text : "";

        void BuildObjectsCount()
        {
            var skin = objectsButton.GetComponent<UiSkin>();
            var label = skin.Text;
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = label.rectTransform.pivot = new Vector2(0f, 1f);
            label.margin = Vector4.zero;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            objectsGlyph = UiKit.Shapes(objectsButton.transform, "Glyph", Vector2.zero, new Vector2(ObjectsGlyphSize, ObjectsGlyphSize));
            MenuIcons.Draw(objectsGlyph, "objects", Color.white);
            skin.Tinted.Add(objectsGlyph);
            objectsPill = UiKit.Block(objectsButton.transform, "Count", Vector2.zero, new Vector2(CountPillHeight, CountPillHeight), UiKit.Inset, CountPillHeight / 2f);
            objectsCount = UiKit.OneLine(objectsPill.transform, "Number", "", Vector2.zero, new Vector2(CountPillHeight, CountPillHeight), UiKit.SizeCaption, UiKit.AccentHover, true, TextAlignmentOptions.Center);
            UiKit.Fill(objectsCount.rectTransform);
            skin.Refresh(true);
            SetObjectCount(0);
        }

        void SetObjectCount(int n)
        {
            if (objectsCount == null || n == shownCount) return;
            shownCount = n;
            objectsCount.text = ObjectCountWords(n);
            float pill = CountPillWidth(objectsCount.text), h = 72f;
            var label = objectsButton.GetComponent<UiSkin>().Text;
            float textW = Mathf.Ceil(label.GetPreferredValues(label.text).x);
            float group = ObjectsGlyphSize + 10f + textW + 12f + pill, x = Mathf.Round((StepRowWidth - group) / 2f);
            UiKit.Place(objectsGlyph.rectTransform, new Vector2(x, (h - ObjectsGlyphSize) / 2f), new Vector2(ObjectsGlyphSize, ObjectsGlyphSize));
            UiKit.Place(label.rectTransform, new Vector2(x + ObjectsGlyphSize + 10f, 0f), new Vector2(textW + 4f, h));
            UiKit.Place(objectsPill.rectTransform, new Vector2(x + ObjectsGlyphSize + 10f + textW + 12f, (h - CountPillHeight) / 2f), new Vector2(pill, CountPillHeight));
        }
    }
}
