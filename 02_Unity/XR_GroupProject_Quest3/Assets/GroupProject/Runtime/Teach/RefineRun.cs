using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace XRE.GroupProject
{
    // One press of "Refine {n} steps" on the main menu's Refine tab
    public sealed class RefineRun
    {
        public enum Outcome { Waiting, Done, Failed, Cancelled, Gone }

        public sealed class Item
        {
            public string TutorialId = "", TutorialTitle = "";
            public int StepCount;                         // its tutorial's steps
            public int Step;                              // its index in its tutorial
            public string Title = "", Take = "";
            public double Recorded;                       // the recording's start
            public string WasState = "", WasMessage = "";
            public Outcome End;
            public string Message = "";
            public TutorialStep Shadow = new TutorialStep();
        }

        public readonly List<Item> Items = new List<Item>();
        public double PressedUnix;
        public bool Ended;
        public bool TrackingPaused;
        public bool Hidden;
        public bool Cancelling;                           // Cancel pressed
        public double LastAnswer;
        internal Item Stopping;
        internal string ResumeJob = "";
        internal double ResumeUntil, ResumeNext;
        internal bool ResumeAsking;

        public int Total => Items.Count;
        public int DoneCount => Count(Outcome.Done);
        public int FailedCount => Count(Outcome.Failed) + Count(Outcome.Gone);

        int Count(Outcome o)
        {
            int n = 0;
            foreach (var i in Items) if (i.End == o) n++;
            return n;
        }

        public int CurrentIndex
        {
            get
            {
                for (int i = 0; i < Items.Count; i++) if (Items[i].End == Outcome.Waiting) return i;
                return Items.Count - 1;
            }
        }

        public Item Current => Items.Count > 0 ? Items[CurrentIndex] : null;
    }

    public sealed partial class RefineService
    {
        public const string StartedWords = "Refining. Tracking is paused until it is done.", CheckLabel = "Check", DoneWords = "Refining is done.", StoppedWords = "Refining stopped.", CancelledWords = "Refining cancelled. Tracking is back on.",
                            BackOnWords = "Tracking is back on.", WorkingOutWords = "Working out the time left…",
                            PausedTitle = "Live tracking is paused while the lab computer refines.",
                            PausedLine = "Training resumes by itself when it is done, or if the lab computer stops answering. You can take the headset off meanwhile.",
                            CancelLabel = "Cancel and resume tracking", ResumingLabel = "Resuming tracking…", CancelWord = "Cancel",
                            SayCancelLine = "Say “cancel” in the headset", UseRefinedInsteadLabel = "Use refined instead",
                            StoppedAnswering = "the lab computer stopped answering", PauseRefused = "Live tracking couldn't be paused";

        public const double SilentAfter = 10.0, LeaseSeconds = 30.0;

        public const double ResumeAskSeconds = 0.5, ResumeWaitSeconds = 10.0;

        public static readonly string[] DefaultStages = { "reading", "lining_up", "fitting", "saving" };

        // The clock the menu asks the lab computer by
        public static Func<double> ClockOverride;
        public static double TickClock => ClockOverride != null ? ClockOverride() : Time.unscaledTimeAsDouble;

        public RefineRun Run { get; private set; }
        // A run under way
        public bool Refining => Run != null && !Run.Ended;
        // Why the last press could not start, until the next
        public string StartLine { get; private set; } = "";
        double tickNow;

        public static event Action<RefineRun> RunStarted, RunEnded, RunCancelled;

        public bool StartRun(TutorialEditor editor, IList<int> steps, bool more = false)
        {
            bool joining = more && Refining;
            if ((Refining && !joining) || !CanRefine || !Live || editor == null || editor.Current == null || editor.Recording || steps == null) return false;
            var t = editor.Current;
            if (string.IsNullOrEmpty(t.id)) return false;
            Editor = editor;
            StartLine = "";
            var run = joining ? Run : new RefineRun { PressedUnix = CameraVideo.UnixNow, LastAnswer = tickNow };
            int before = run.Items.Count;
            string title = string.IsNullOrWhiteSpace(t.title) ? "Untitled tutorial" : t.title.Trim();
            Run = run;
            foreach (int i in steps)
            {
                if (i < 0 || i >= t.steps.Count || run.Items.Exists(x => x.TutorialId == t.id && x.Step == i) || !CanSend(t.steps[i], editor.HasFrames(i))) continue;
                var s = t.steps[i];
                var item = new RefineRun.Item
                {
                    TutorialId = t.id, TutorialTitle = title, StepCount = t.steps.Count,
                    Step = i, Title = StepTitle(s, i), Take = s.take, Recorded = s.started_unix, WasState = s.refine_state ?? "", WasMessage = s.refine_message ?? "",
                };
                run.Items.Add(item);
                if (!Send(editor, i)) run.Items.Remove(item);
                else item.Shadow.refine_state = "queued";
            }
            if (joining)
            {
                if (run.Items.Count > before) Debug.Log($"[XRE] Refine: {UiCopy.Plural(run.Items.Count - before, "step")} of {title} joined the run.");
                return run.Items.Count > before;
            }
            if (run.Items.Count == 0)
            {
                Run = null;
                return false;
            }
            Debug.Log($"[XRE] Refine: {UiCopy.Plural(run.Total, "step")} sent from the Refine tab.");
            RunStarted?.Invoke(run);
            return true;
        }

        public static string StepTitle(TutorialStep s, int i) => s == null || string.IsNullOrWhiteSpace(s.title) ? $"Step {i + 1}" : s.title.Trim();

        // A change from the lab computer, mirrored on the run's own copy of the step
        void Mirror(string tutorialId, string take, double recorded, Action<TutorialStep> change)
        {
            var run = Run;
            if (run == null) return;
            foreach (var item in run.Items)
            {
                if (item.TutorialId != tutorialId || item.Take != take || Math.Abs(item.Recorded - recorded) >= 0.01) continue;
                change(item.Shadow);
                run.LastAnswer = tickNow;
            }
        }

        // The step's latest Refine state for the run
        public TutorialStep StateOf(RefineRun run, RefineRun.Item item)
        {
            if (run == null || item == null) return null;
            var held = Held(item.TutorialId, item.Take, item.Recorded, out int index);
            if (held != null)
            {
                item.Step = index;
                return held;
            }
            return item.Shadow;
        }

        void UpdateRun()
        {
            var run = Run;
            if (run == null) return;
            if (run.Ended)
            {
                return;
            }
            if (run.Cancelling)
            {
                WatchResume(run);
                return;
            }
            foreach (var item in run.Items)
            {
                if (item.End != RefineRun.Outcome.Waiting) continue;
                var s = StateOf(run, item);
                switch (s.refine_state ?? "")
                {
                    case "done": item.End = RefineRun.Outcome.Done; break;
                    case "failed":
                        item.End = RefineRun.Outcome.Failed;
                        item.Message = s.refine_message ?? "";
                        break;
                    case "cancelled": item.End = RefineRun.Outcome.Cancelled; break;
                    case "queued":
                    case "running": break;
                    default:
                        if (!sending.Contains(Key(item.TutorialId, item.Take, item.Recorded)))
                        {
                            item.End = RefineRun.Outcome.Failed;
                            item.Message = NoAnswer.TrimEnd('.');
                        }
                        break;
                }
            }
            if (!run.Cancelling && SilentFor(run) >= SilentAfter + LeaseSeconds)
            {
                foreach (var item in run.Items)
                {
                    if (item.End != RefineRun.Outcome.Waiting) continue;
                    item.End = RefineRun.Outcome.Failed;
                    item.Message = StoppedAnswering;
                    Apply(item.TutorialId, item.Take, item.Recorded, x => Failed(x, StoppedAnswering), out _);
                    string id = item.Shadow.refine_job ?? "";
                    jobs.RemoveAll(j => j.id == id && id.Length > 0);
                }
                SaveJobs();
            }
            foreach (var item in run.Items) if (item.End == RefineRun.Outcome.Waiting) return;
            EndRun(run);
        }

        // A step's live Refine state while the run refines it, else null
        public TutorialStep LiveStateOf(string tutorialId, string take, double recorded)
        {
            var run = Run;
            if (run == null || run.Ended || string.IsNullOrEmpty(take)) return null;
            foreach (var item in run.Items)
                if (item.TutorialId == tutorialId && item.Take == take && Math.Abs(item.Recorded - recorded) < 0.01) return StateOf(run, item);
            return null;
        }

        public double SilentFor(RefineRun run) => run == null || run.Ended ? 0 : Math.Max(0, tickNow - run.LastAnswer);

        public string NotAnsweringLine
        {
            get
            {
                double silent = SilentFor(Run);
                if (silent < SilentAfter) return "";
                int n = Mathf.Max(0, Mathf.CeilToInt((float)(SilentAfter + LeaseSeconds - silent)));
                return NotAnsweringWords(n);
            }
        }

        public static string NotAnsweringWords(int seconds) => $"The lab computer isn't answering. Tracking comes back by itself in {seconds.ToString(Inv)} s.";

        void EndRun(RefineRun run)
        {
            run.Ended = true;
            run.Hidden = false;
            run.TrackingPaused = false;
            bool refused = run.DoneCount == 0 && run.Items.TrueForAll(i => i.End == RefineRun.Outcome.Failed && Same(i.Message, PauseRefused));
            if (refused)
            {
                StartLine = CantStartWords(PauseRefused);
                foreach (var item in run.Items)
                    Apply(item.TutorialId, item.Take, item.Recorded, x =>
                    {
                        x.ForgetRefine();
                        x.refine_state = item.WasState;
                        x.refine_message = item.WasMessage;
                    }, out _);
                Run = null;
                Debug.Log("[XRE] Refine: " + StartLine);
                RunEnded?.Invoke(run);
                return;
            }
            bool any = run.DoneCount > 0;
            if (any) Beep.Chime();
            Narrator.Announce(any ? DoneWords : StoppedWords);
            Debug.Log($"[XRE] Refine: done ({run.DoneCount} of {run.Total} refined); tracking back on.");
            RunEnded?.Invoke(run);
        }

        static bool Same(string a, string b) => string.Equals((a ?? "").Trim().TrimEnd('.'), (b ?? "").Trim().TrimEnd('.'), StringComparison.OrdinalIgnoreCase);

        // Cancel and resume tracking
        public void CancelRun()
        {
            var run = Run;
            if (run == null || run.Ended || run.Cancelling) return;
            run.Cancelling = true;
            string running = "";
            foreach (var item in run.Items)
            {
                if (item.End != RefineRun.Outcome.Waiting) continue;
                var s = StateOf(run, item);
                string id = s.refine_job ?? "";
                if (s.refine_state == "running" && id.Length > 0)
                {
                    running = id;
                    continue;
                }
                if (id.Length > 0)
                {
                    jobs.RemoveAll(j => j.id == id);
                    Request("POST", $"/jobs/{id}/cancel", "{}", _ => { }, TimeoutMs);
                }
                Apply(item.TutorialId, item.Take, item.Recorded, x =>
                {
                    x.ForgetRefine();
                    x.refine_state = item.WasState;
                    x.refine_message = item.WasMessage;
                }, out _);
                item.Shadow.refine_state = item.WasState;
                item.End = RefineRun.Outcome.Cancelled;
            }
            SaveJobs();
            if (running.Length == 0)
            {
                Cancelled(run);
                return;
            }
            run.Stopping = run.Items.Find(i => StateOf(run, i).refine_job == running);
            jobs.RemoveAll(j => j.id == running);
            SaveJobs();
            Request("POST", $"/jobs/{running}/cancel", "{}", answer =>
            {
                if (run.Ended) return;
                if (!PausedIn(answer))
                {
                    FinishCancel(run);
                    return;
                }
                run.ResumeJob = running;
                run.ResumeUntil = tickNow + ResumeWaitSeconds;
                run.ResumeNext = tickNow + ResumeAskSeconds;
            }, LongTimeoutMs);
        }

        void WatchResume(RefineRun run)
        {
            if (run.ResumeJob.Length == 0) return;           // the cancel not answered yet
            if (tickNow >= run.ResumeUntil)
            {
                FinishCancel(run);
                return;
            }
            if (run.ResumeAsking || tickNow < run.ResumeNext) return;
            run.ResumeAsking = true;
            run.ResumeNext = tickNow + ResumeAskSeconds;
            Request("GET", "/jobs/" + run.ResumeJob, null, answer =>
            {
                run.ResumeAsking = false;
                if (!run.Ended && answer != null && !PausedIn(answer)) FinishCancel(run);
            }, TimeoutMs);
        }

        static bool PausedIn(string answer) =>
            answer != null && MiniJson.Parse(answer) is Dictionary<string, object> d && d.TryGetValue("tracking_paused", out var v) && v is bool paused && paused;

        // Tracking is back on
        void FinishCancel(RefineRun run)
        {
            if (run.Ended) return;
            var stop = run.Stopping;
            if (stop != null)
            {
                Apply(stop.TutorialId, stop.Take, stop.Recorded, x =>
                {
                    x.refine_state = "cancelled";
                    x.refine_progress = 0f;
                }, out _);
                stop.End = RefineRun.Outcome.Cancelled;
            }
            Cancelled(run);
        }

        void Cancelled(RefineRun run)
        {
            foreach (var item in run.Items) if (item.End == RefineRun.Outcome.Waiting) item.End = RefineRun.Outcome.Cancelled;
            run.Ended = true;
            run.TrackingPaused = false;
            if (Run == run) Run = null;
            Narrator.Announce(CancelledWords);
            MainMenu.SayOnBar(CancelledWords);
            Debug.Log("[XRE] Refine: cancelled; tracking back on.");
            RunCancelled?.Invoke(run);
        }

        public void CloseRun()
        {
            if (Run != null && Run.Ended) Run = null;
        }

        // The laptop's overlay closed to its top bar, and back
        public void HideRun(bool hidden)
        {
            if (Run != null && !Run.Ended) Run.Hidden = hidden;
        }

        public void ClearStartLine() => StartLine = "";

        public static string CantStartWords(string why) => "Refining can't start: " + Reason(why) + ".";

        public static string RunTitle(string step) => $"Refining “{step}”";
        public static string RunSubtitle(int step, int of, string tutorial) => $"Step {step + 1} of {of} in “{tutorial}”";
        public static string RunChip(int k, int of) => $"{k} of {of} steps";

        // The time left from the lab computer's minutes_left
        public static string ScreenTimeLeft(double minutesLeft)
        {
            if (minutesLeft < 0) return WorkingOutWords;
            if (minutesLeft < 2.0) return "about a minute left";
            int minutes = (int)Math.Round(minutesLeft);
            if (minutes < 60) return $"about {minutes.ToString(Inv)} min left";
            return $"about {HoursWords(minutes)} left";
        }

        // "1 h", "1 h 10 min"
        public static string HoursWords(int minutes)
        {
            int h = minutes / 60, m = minutes % 60;
            return m == 0 ? $"{h.ToString(Inv)} h" : $"{h.ToString(Inv)} h {m.ToString(Inv)} min";
        }

        public static string Clock(double unix) =>
            DateTimeOffset.FromUnixTimeMilliseconds((long)(unix * 1000.0)).ToLocalTime().ToString("HH:mm", Inv);

        public static string StartedDoneWords(double startedUnix, double minutesLeft, double now)
        {
            if (startedUnix <= 0) return "";
            return "Started " + Clock(startedUnix) + (minutesLeft >= 0 ? " · done about " + Clock(now + minutesLeft * 60.0) : "");
        }

        // The stage's words
        public static string StageWords(string stageKey, string stageText)
        {
            switch (stageKey ?? "")
            {
                case "waiting": return "Waiting to start";
                case "reading": return "Reading the videos";
                case "masks": return "Finding the person in each video";
                case "detection": return "Finding the joints";
                case "lining_up": return "Lining up the cameras";
                case "waiting_gpu": return "Waiting for the lab computer";
                case "fitting": return "Fitting the body";
                case "saving": return "Saving the result";
            }
            string t = (stageText ?? "").Trim();
            if (t.Length == 0) return "Starting";
            return char.ToUpperInvariant(t[0]) + t.Substring(1);
        }

        public enum StageMark { ToCome, Now, Done }

        // The checklist
        public static List<(string words, StageMark mark)> Stages(TutorialStep s)
        {
            var list = new List<(string, StageMark)>();
            if (s == null) return list;
            var keys = s.refine_stages != null && s.refine_stages.Length > 0 ? s.refine_stages : DefaultStages;
            bool running = s.refine_state == "running", done = s.refine_state == "done";
            if (s.refine_state == "queued")
            {
                list.Add((StageWords("waiting", ""), StageMark.Now));
                foreach (var k in keys) list.Add((StageWords(k, ""), StageMark.ToCome));
                return list;
            }
            string now = running ? s.refine_stage ?? "" : "";
            int at = Array.IndexOf(keys, now);
            if (running && at < 0 && now.Length > 0) list.Add((StageWords(now, s.refine_stage_text), StageMark.Now));
            for (int i = 0; i < keys.Length; i++)
            {
                var mark = done || (at >= 0 && i < at) ? StageMark.Done : i == at ? StageMark.Now : StageMark.ToCome;
                list.Add((StageWords(keys[i], ""), mark));
            }
            return list;
        }

        // The failure card's "“Lift with the legs”
        public static string RunFailedLine(string step, string reason) => $"“{step}”: {Reason(reason)}. Its recording is unchanged.";

        // The lab computer's reason after a colon
        public static string Reason(string message)
        {
            string m = (message ?? "").Trim().TrimEnd('.', ' ');
            if (m.Length == 0) return "something went wrong on the lab computer";
            if (m.Length > 1 && char.IsUpper(m[0]) && char.IsLower(m[1])) m = char.ToLowerInvariant(m[0]) + m.Substring(1);
            return m;
        }

        // The lab computer's estimate
        public double EstimateFixed { get; private set; } = -1;
        public double EstimateLow { get; private set; } = -1;
        public double EstimateHigh { get; private set; } = -1;

        void EstimateFrom(Dictionary<string, object> d)
        {
            if (d == null || !d.TryGetValue("estimate", out var e) || !(e is Dictionary<string, object> est)) return;
            EstimateFixed = Num(est, "fixed_seconds", 0);
            if (est.TryGetValue("seconds_per_second", out var r) && r is List<object> range && range.Count >= 2 && range[0] is double lo && range[1] is double hi)
            {
                EstimateLow = lo;
                EstimateHigh = hi;
            }
        }

        // "About 30 min to 1 h on the lab computer." for steps of these lengths, rounded to 5 min
        public string EstimateWords(IEnumerable<float> lengths) => EstimateWords(lengths, EstimateFixed, EstimateLow, EstimateHigh);

        public static string EstimateWords(IEnumerable<float> lengths, double fixedSeconds, double low, double high)
        {
            if (lengths == null || low < 0 || high < 0) return "";
            double a = 0, b = 0;
            int n = 0;
            foreach (float s in lengths)
            {
                a += Math.Max(0, fixedSeconds) + s * low;
                b += Math.Max(0, fixedSeconds) + s * high;
                n++;
            }
            if (n == 0) return "";
            int lo = RoundTo5(a / 60.0), hi = RoundTo5(b / 60.0);
            string Words(int m) => m >= 60 ? HoursWords(m) : $"{m.ToString(Inv)} min";
            if (lo == hi) return $"About {Words(lo)} on the lab computer.";
            if (hi < 60) return $"About {lo.ToString(Inv)} to {hi.ToString(Inv)} min on the lab computer.";
            return $"About {Words(lo)} to {Words(hi)} on the lab computer.";
        }

        static int RoundTo5(double minutes) => Math.Max(5, (int)Math.Round(minutes / 5.0) * 5);
    }
}
