using UnityEngine;

namespace XRE.GroupProject
{
    // The setup pages on the main menu
    public sealed partial class TrainerTablet
    {
        MainMenu menu;
        Page setupPage = Page.Home;

        public MainMenu Menu => menu;
        public bool Hosted => menu != null;

        // The pages that set the tracking up
        public static bool IsSetupPage(Page p) => IsTrackingPage(p);

        public Page SetupPage => menu != null ? (menu.Visible ? setupPage : Page.Home) : page;

        // Where the setup pages are drawn
        public RectTransform SetupRoot => menu != null ? menu.PageArea : area;

        // The area a page is built in
        RectTransform AreaFor(Page p) => menu != null && IsSetupPage(p) ? menu.PageArea : area;

        // A setup page shown on the main menu, which turns to its section
        void ShowSetup(Page p)
        {
            bool fallbackPage = p == Page.Calibrating || p == Page.Calibration;
            if (menu.OwnsCalibrate && (p == Page.Calibrate || (fallbackPage && !MenuSettings.CalibrateFallbackViews)))
            {
                menu.Open(MainMenu.Section.Calibrate);
                return;
            }
            bool changed = p != setupPage;
            setupPage = p;
            foreach (var kv in pages)
            {
                if (!IsSetupPage(kv.Key)) continue;
                bool on = kv.Key == p;
                if (kv.Value.gameObject.activeSelf != on) kv.Value.gameObject.SetActive(on);
                if (on && changed) kv.Value.GetComponent<UiFade>().Play();
            }
            menu.Showing(p);
            FillTracking(p);
            trackingRefresh = float.NegativeInfinity;
            PageShown?.Invoke(p);
        }

        // Every setup page closed
        public void HideSetupPages()
        {
            if (menu == null) return;
            setupPage = Page.Home;
            foreach (var kv in pages)
                if (IsSetupPage(kv.Key) && kv.Value.gameObject.activeSelf) kv.Value.gameObject.SetActive(false);
        }

        // Back from a setup page to where setting up starts
        void SetupHome()
        {
            if (menu != null) menu.OpenSectionHome();
            else Show(Page.Home);
        }

        // The home page's status, for the main menu's chips
        public string StatusWord => homeStatus.Chip ?? "";
        public UiTone StatusTone => homeStatus.Tone;
        public string StatusSentence => setupText != null ? setupText.text : "";
        public VrCalibration Calibration => calib;
        public CheckVerdict PostureCheck => PostureVerdict();
        public CheckVerdict VoiceCheckNow => VoiceVerdict();
        public CheckVerdict ListenCheckNow => ListenVerdict();
        public RoomLink RoomLinkNow => LinkNow();

        // The system check's actions, for the main menu's Status cards
        public void RunChecks() => RunAllChecks();
        public void TestPosture() => sensors?.RunTest();
        public void TestVoice() => voiceCheck.Begin(Time.unscaledTime);
        public void TestListening() => BeginListen();

        public void UseTrainee(TraineeProfile p)
        {
            if (p == null || flow == null) return;
            chosenTrainee = p;
            flow.ChooseTrainee(p);
            flow.RefreshLibrary(null);
        }

        // Into the headset
        public void ShowTraining(int taskIndex)
        {
            if (flow == null) return;
            if (flow.State != TrainingState.Menu) return;
            if (flow.Trainee == null)
            {
                Show(Page.Home);
                return;
            }
            if (taskIndex >= 0) flow.SelectTask(taskIndex);
            taskPage = Mathf.Max(0, taskIndex) / TaskRows;
            Show(Page.Tasks);
        }
    }
}
