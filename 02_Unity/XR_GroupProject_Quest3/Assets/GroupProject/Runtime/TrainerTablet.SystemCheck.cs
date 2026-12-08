using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The System check page, opened from the home page's status row
    public sealed partial class TrainerTablet
    {
        const float CheckTop = 120f, CheckPitch = 164f, CheckHeight = 150f, CheckActionX = 904f - 22f - 210f;

        sealed class CheckRowView
        {
            public Image Outer, Fill;
            public TMP_Text Title, Line;
            public UiChip Chip;
            public Button Action, Extra;
            public UiShapes Level;
            public bool ExtraShown;
        }

        readonly CheckRowView[] checkRows = new CheckRowView[3];
        readonly VoiceCheck voiceCheck = new VoiceCheck();
        readonly KeywordListen listen = new KeywordListen();
        CheckVerdict listenResult;
        bool listenRan, runningAll, levelShown;
        Button runAllButton;
        Coroutine runAll;
        float checkRefresh = float.NegativeInfinity;

        public VoiceCheck VoiceTest => voiceCheck;
        public KeywordListen ListenTest => listen;

        void BuildSystemCheck()
        {
            var rt = NewPage(Page.SystemCheck, "System check", menu != null ? null : "Back", SetupHome, out _);
            checkRows[0] = CheckRowAt(rt, 0, "Posture model", "Run test", () => sensors?.RunTest());
            checkRows[1] = CheckRowAt(rt, 1, "The trainer's voice", "Say a line", () => voiceCheck.Begin(Time.unscaledTime));
            checkRows[2] = CheckRowAt(rt, 2, "Listening", "Listen", BeginListen);
            var posture = checkRows[0];
            posture.Extra = UiKit.Button(posture.Fill.transform.parent, "Keep Picture", "Keep picture", new Vector2(CheckActionX, 81f), new Vector2(210f, 64f),
                UiVariant.Secondary, KeepReferencePicture, UiKit.SizeLabel);
            posture.Extra.gameObject.SetActive(false);
            var level = checkRows[2].Level;
            level.gameObject.AddComponent<Canvas>();
            runAllButton = Primary(rt, "Run All", "Run all checks", RunAllChecks);
            var ticker = rt.gameObject.AddComponent<UiTicker>();
            ticker.Tick = TickSystemCheck;
            ticker.Hidden = LeaveSystemCheck;
        }

        CheckRowView CheckRowAt(RectTransform rt, int i, string title, string action, UnityEngine.Events.UnityAction onClick)
        {
            var card = UiKit.Card(rt, title, new Vector2(48f, CheckTop + CheckPitch * i), new Vector2(904f, CheckHeight), UiKit.Surface2, 18f, UiKit.Surface2, UiKit.BorderWidth);
            var row = new CheckRowView { Outer = card, Fill = card.transform.Find("Fill").GetComponent<Image>() };
            row.Title = UiKit.OneLine(card.transform, "Title", title, new Vector2(22f, 18f), new Vector2(400f, 40f), UiKit.SizeBody, UiKit.Text, true);
            float w = Mathf.Min(400f, Mathf.Ceil(row.Title.GetPreferredValues(title).x) + 4f);
            row.Title.rectTransform.sizeDelta = new Vector2(w, 40f);
            row.Chip = new UiChip(card.transform, "Chip", new Vector2(22f + w + 16f, 18f), 40f);
            row.Line = UiKit.Paragraph(card.transform, "Line", "", new Vector2(22f, 64f), new Vector2(CheckActionX - 16f - 22f, 60f), 24f, UiKit.Muted);
            row.Line.lineSpacing = 0f;
            row.Line.maxVisibleLines = 2;
            row.Level = UiKit.Shapes(card.transform, "Level", new Vector2(22f, 126f), new Vector2(CheckActionX - 16f - 22f, 8f));
            row.Level.gameObject.SetActive(false);
            row.Action = UiKit.Button(card.transform, "Action", action, new Vector2(CheckActionX, (CheckHeight - 72f) / 2f), new Vector2(210f, 72f), UiVariant.Secondary, onClick);
            return row;
        }

        void LeaveSystemCheck()
        {
            if (listen.Now == KeywordListen.Outcome.Listening) listen.Stop();
            if (runAll != null) StopCoroutine(runAll);
            runAll = null;
            runningAll = false;
        }

        void BeginListen()
        {
            listen.Begin(Time.unscaledTime);
            if (listen.Now != KeywordListen.Outcome.Listening)
            {
                listenRan = true;
                listenResult = SystemChecks.Listen(listen.Now, "");
            }
        }

        void KeepReferencePicture()
        {
            string camera = PersonCamera();
            if (camera.Length > 0) sensors?.KeepReference(camera);
        }

        string PersonCamera()
        {
            if (sensors == null || !sensors.Answering) return "";
            foreach (var r in sensors.Rows) if (r.Detected && !r.IsKinectBody) return r.Name;
            return "";
        }

        void RunAllChecks()
        {
            if (runningAll) return;
            runAll = StartCoroutine(RunAll());
        }

        IEnumerator RunAll()
        {
            runningAll = true;
            try
            {
                if (sensors != null)
                {
                    sensors.RunTest();
                    float until = Time.unscaledTime + 25f;
                    while (sensors.TestRunning && Time.unscaledTime < until) yield return null;
                }
                voiceCheck.Begin(Time.unscaledTime);
                while (voiceCheck.Running) yield return null;
                while (Narrator.Speaking) yield return null;
                BeginListen();
                while (listen.Now == KeywordListen.Outcome.Listening) yield return null;
            }
            finally
            {
                runningAll = false;
                runAll = null;
            }
        }

        void TickSystemCheck()
        {
            WantSensors();
            float now = Time.unscaledTime;
            voiceCheck.Tick(now);
            if (listen.Tick(now))
            {
                listenRan = true;
                listenResult = SystemChecks.Listen(listen.Now, listen.Heard, listen.Microphone);
            }
            DrawLevel(now);
            if (now - checkRefresh < 0.1f) return;
            checkRefresh = now;

            bool testing = sensors != null && sensors.TestRunning;
            var posture = PostureVerdict();
            if (testing) posture = new CheckVerdict("Testing", UiTone.Accent, posture.Line);
            string kept = sensors != null ? sensors.KeepMessage : "";
            if (kept.Length > 0) posture.Line = UiCopy.Clean(kept);
            ShowCheck(checkRows[0], posture);
            ShowCheck(checkRows[1], VoiceVerdict());
            ShowCheck(checkRows[2], ListenVerdict());

            bool listening = listen.Now == KeywordListen.Outcome.Listening;
            var row = checkRows[0];
            row.Action.interactable = !testing && !runningAll && sensors != null;
            UiKit.SetLabel(row.Action, testing ? "Testing" : "Run test");
            bool extra = PersonCamera().Length > 0;
            if (extra != row.ExtraShown)
            {
                row.ExtraShown = extra;
                row.Extra.gameObject.SetActive(extra);
                UiKit.Place((RectTransform)row.Action.transform, new Vector2(CheckActionX, extra ? 5f : (CheckHeight - 72f) / 2f), new Vector2(210f, extra ? 64f : 72f));
            }
            if (extra)
            {
                row.Extra.interactable = !sensors.Keeping;
                UiKit.SetLabel(row.Extra, sensors.Keeping ? "Keeping" : "Keep picture");
            }
            checkRows[1].Action.interactable = !voiceCheck.Running && !runningAll;
            checkRows[2].Action.interactable = !listening && !runningAll;
            UiKit.SetLabel(checkRows[2].Action, listening ? "Listening" : "Listen");
            runAllButton.interactable = !runningAll && !testing && !voiceCheck.Running && !listening;
        }

        static void ShowCheck(CheckRowView row, CheckVerdict v)
        {
            row.Chip.Set(v.Chip, v.Tone);
            SetText(row.Line, v.Line);
            row.Fill.color = v.Warns ? UiKit.CautionFill : UiKit.Surface2;
            row.Outer.color = v.Warns ? UiKit.CautionBorder : UiKit.Surface2;
        }

        // The level bar under the listening row's line while it listens
        void DrawLevel(float now)
        {
            var g = checkRows[2].Level;
            bool on = listen.Now == KeywordListen.Outcome.Listening;
            if (on != levelShown)
            {
                levelShown = on;
                g.gameObject.SetActive(on);
            }
            if (!on) return;
            float width = g.rectTransform.sizeDelta.x, share = listen.Level >= 0f ? listen.Level : listen.SecondsLeft(now) / KeywordListen.Seconds;
            g.Clear();
            g.Line(new Vector2(4f, 4f), new Vector2(width - 4f, 4f), 8f, UiKit.Line);
            if (share > 0.01f) g.Line(new Vector2(4f, 4f), new Vector2(4f + (width - 8f) * Mathf.Clamp01(share), 4f), 8f, UiKit.Accent);
            g.Commit();
        }

        CheckVerdict PostureVerdict() =>
            sensors == null ? SystemChecks.Posture(false, false, null, null, false)
                : SystemChecks.Posture(sensors.Known, sensors.Answering, sensors.Rows, sensors.LastTest, sensors.TestUnanswered);

        CheckVerdict VoiceVerdict() =>
            voiceCheck.Running ? new CheckVerdict("Saying", UiTone.Accent, $"Saying “{VoiceCheck.Line}”")
            : voiceCheck.HasResult ? voiceCheck.Result
            : new CheckVerdict("Not checked", UiTone.Resting, SystemChecks.VoiceIdle);

        CheckVerdict ListenVerdict() =>
            listen.Now == KeywordListen.Outcome.Listening ? SystemChecks.Listen(KeywordListen.Outcome.Listening, "")
            : listenRan ? listenResult : SystemChecks.Listen(KeywordListen.Outcome.Idle, "");

        bool VoiceReady
        {
            get
            {
                var settings = Narrator.Settings;
                if (settings == null) return false;
                if (!settings.UseKokoro) return true;
                var kokoro = Narrator.Kokoro;
                return kokoro != null && kokoro.State == KokoroClient.Health.Up;
            }
        }

        bool ModelReady => sensors != null && sensors.Fresh && sensors.Answering && (sensors.LastTest == null || sensors.LastTest.ModelOk);

        // The failed checks, each as one sentence
        List<string> CheckProblems()
        {
            var list = new List<string>();
            if (sensors != null && sensors.Fresh && !sensors.Answering) list.Add("The posture service is not answering.");
            else if (sensors != null && sensors.LastTest != null && !sensors.LastTest.ModelOk) list.Add("The posture model test failed.");
            var settings = Narrator.Settings;
            var kokoro = Narrator.Kokoro;
            bool voiceDown = settings != null && settings.UseKokoro && kokoro != null && kokoro.State == KokoroClient.Health.Down;
            if (voiceDown) list.Add("The voice service is off.");
            else if (voiceCheck.HasResult && voiceCheck.Result.Problem.Length > 0 && voiceCheck.Result.Problem != "The voice service is off.") list.Add(voiceCheck.Result.Problem);
            if (listenRan && listenResult.Problem.Length > 0) list.Add(listenResult.Problem);
            return list;
        }
    }
}
