using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using UnityEngine;

namespace XRE.GroupProject
{
    // Where a step is with Refine, for its row and its page
    public enum RefineView { None, NoVideos, Waiting, Refining, Ready, Used, Kept, Failed, Stopped }

    public sealed partial class RefineService
    {
        public const string Url = "http://127.0.0.1:8495";
        public const double PollSeconds = 5.0;
        public const int TimeoutMs = 5000, LongTimeoutMs = 30000;
        public const float TimeLeftAfter = 0.10f;
        public const string NoAnswer = "the lab computer does not answer.", NotReady = "the lab computer is not ready.";
        public const string UseRefinedLabel = "Use refined", KeepRecordedLabel = "Keep recorded", PlayRefinedLabel = "Play refined",
            PlayRecordedLabel = "Play recorded", StopLabel = "Stop refining", RefineStepLabel = "Refine this step", TryAgainLabel = "Try again",
            UseRecordedLabel = "Use recorded instead", RefineStepsLabel = "Refine steps", ReadyTitle = "Refined motion is ready", RefiningTitle = "Refining";

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static RefineService instance;

        public static RefineService Instance => instance ??= new RefineService();
        // For the tests
        public static void Reset() => instance = null;

        // For the tests
        public static Func<string, string, string, string> Http;

        // Refine switched on in the main menu
        public static bool On => MenuSettings.RefineOn;

        // Asking the lab computer at all
        public static bool Live => On && (Http != null || LiveInTests || (!Application.isBatchMode && TrackingHub.AllowProcesses));

        // For the check against the lab computer itself
        public static bool LiveInTests;

        // The tutorial open in Teach
        public TutorialEditor Editor;

        public bool Answered { get; private set; }
        public bool Available { get; private set; }
        public string Why { get; private set; } = "";
        public bool CanRefine => On && Answered && Available;
        public string StatusLine => StatusWords(Answered, Available, Why);

        [Serializable]
        sealed class Job
        {
            public string id = "", tutorial = "", take = "";
            public double recorded_unix, started_unix;
            [NonSerialized] public bool busy;
            [NonSerialized] public double next;
        }

        [Serializable]
        sealed class JobList
        {
            public List<Job> jobs = new List<Job>();
        }

        readonly List<Job> jobs = new List<Job>();
        readonly Queue<Action> answers = new Queue<Action>();
        readonly HashSet<string> sending = new HashSet<string>();
        bool loaded, statusBusy;
        double statusNext;

        public int JobsWaitedFor => jobs.Count;
        static string JobsPath => Path.Combine(TutorialStore.DataRoot, "Refine", "jobs.json");

        // A step's refined CSV, by its recording, until the teacher chooses
        public static string ResultPath(string tutorialId, string take, double recordedUnix) =>
            Path.Combine(TutorialStore.DataRoot, "Refine", CameraVideo.Clean(tutorialId), $"{CameraVideo.Clean(take)}_{Math.Floor(recordedUnix).ToString("0", Inv)}.csv");

        public static string ResultPath(string tutorialId, TutorialStep s) => s == null ? "" : ResultPath(tutorialId, s.take, s.started_unix);

        static string Key(string tutorialId, string take, double recordedUnix) => tutorialId + "|" + take + "|" + recordedUnix.ToString("R", Inv);

        // The step whose recording this is
        static bool Same(TutorialStep s, string take, double recordedUnix) =>
            s != null && !string.IsNullOrEmpty(take) && s.take == take && Math.Abs(s.started_unix - recordedUnix) < 0.01;

        public void Tick(double now)
        {
            tickNow = now;
            if (!Live)
            {
                if (!On && Answered)
                {
                    Answered = false;
                    Available = false;
                    Why = "";
                }
                return;
            }
            Drain();
            if (!loaded) LoadJobs();
            Adopt();
            if (!statusBusy && now >= statusNext)
            {
                statusBusy = true;
                statusNext = now + PollSeconds;
                Request("GET", "/status", null, OnStatus, TimeoutMs);
            }
            foreach (var job in jobs.ToArray())
            {
                if (job.busy || now < job.next) continue;
                job.busy = true;
                job.next = now + PollSeconds;
                var j = job;
                Request("GET", "/jobs/" + j.id, null, a =>
                {
                    j.busy = false;
                    OnJob(j, a);
                }, TimeoutMs);
            }
            // A press's run
            UpdateRun();
        }

        // The tutorial open in Teach
        void Adopt()
        {
            var ed = Editor;
            if (ed == null || ed.Current == null || string.IsNullOrEmpty(ed.Current.id)) return;
            string tutorial = ed.Current.id;
            for (int i = 0; i < ed.Current.steps.Count; i++)
            {
                var s = ed.Current.steps[i];
                if ((s.refine_state != "queued" && s.refine_state != "running") || !ed.HasFrames(i)) continue;
                string id = s.refine_job ?? "";
                if (id.Length == 0)
                {
                    if (!sending.Contains(Key(tutorial, s.take, s.started_unix))) s.refine_state = "";
                    continue;
                }
                if (jobs.Exists(j => j.id == id)) continue;
                jobs.Add(new Job { id = id, tutorial = tutorial, take = s.take, recorded_unix = s.started_unix, started_unix = s.refine_started_unix });
                SaveJobs();
            }
        }

        void Drain()
        {
            while (true)
            {
                Action a;
                lock (answers)
                {
                    if (answers.Count == 0) return;
                    a = answers.Dequeue();
                }
                try { a(); }
                catch (Exception e) { Debug.LogWarning("[XRE] Refine: an answer was not taken: " + e.Message); }
            }
        }

        void OnStatus(string answer)
        {
            statusBusy = false;
            var d = MiniJson.Parse(answer) as Dictionary<string, object>;
            Answered = d != null;
            Available = d != null && d.TryGetValue("available", out var a) && a is bool on && on;
            Why = Str(d, "why").Trim();
            EstimateFrom(d);
        }

        // Whether a step can be sent
        public static bool CanSend(TutorialStep s, bool recorded)
        {
            if (s == null || !recorded || string.IsNullOrEmpty(s.take)) return false;
            var v = ViewOf(s, true);
            return v == RefineView.None || v == RefineView.Failed || v == RefineView.Stopped;
        }

        // Sends every recorded step that is not refined yet
        public int SendAll(TutorialEditor editor)
        {
            if (editor == null || editor.Current == null) return 0;
            int n = 0;
            for (int i = 0; i < editor.Current.steps.Count; i++)
                if (Send(editor, i)) n++;
            return n;
        }

        // Sends a step
        public bool Send(TutorialEditor editor, int step)
        {
            if (!Live || editor == null || editor.Current == null || editor.Recording || step < 0 || step >= editor.Current.steps.Count) return false;
            if (!loaded) LoadJobs();
            var t = editor.Current;
            var s = t.steps[step];
            if (string.IsNullOrEmpty(t.id) || !CanSend(s, editor.HasFrames(step))) return false;
            Editor = editor;
            string body = JobBody(s, TutorialStore.FramesCsv(editor.RecordedFramesOf(step)), t.id, step);
            string wasState = s.refine_state ?? "", wasMessage = s.refine_message ?? "", tutorial = t.id, take = s.take;
            double recorded = s.started_unix;
            s.ForgetRefine();
            s.refine_state = "queued";
            sending.Add(Key(tutorial, take, recorded));
            Request("POST", "/jobs", body, a => OnSent(tutorial, take, recorded, wasState, wasMessage, a), LongTimeoutMs);
            return true;
        }

        void OnSent(string tutorial, string take, double recorded, string wasState, string wasMessage, string answer)
        {
            sending.Remove(Key(tutorial, take, recorded));
            var d = MiniJson.Parse(answer) as Dictionary<string, object>;
            var held = Held(tutorial, take, recorded, out _);
            if (d == null)
            {
                if (held != null && held.refine_state == "queued" && string.IsNullOrEmpty(held.refine_job))
                {
                    held.refine_state = wasState;
                    held.refine_message = wasMessage;
                }
                Debug.Log("[XRE] Refine: the lab computer did not answer; the step was not sent.");
                return;
            }
            string id = d.TryGetValue("ok", out var ok) && ok is bool yes && yes ? Str(d, "id") : "";
            if (id.Length == 0)
            {
                string message = Str(d, "message");
                Apply(tutorial, take, recorded, s => Failed(s, message), out _);
                return;
            }
            if (held != null && held.refine_state != "queued")
            {
                Request("POST", $"/jobs/{id}/cancel", "{}", _ => { }, TimeoutMs);
                return;
            }
            bool found = Apply(tutorial, take, recorded, s =>
            {
                s.refine_job = id;
                s.refine_state = "queued";
            }, out _);
            if (!found)
            {
                Request("POST", $"/jobs/{id}/cancel", "{}", _ => { }, TimeoutMs);
                return;
            }
            jobs.Add(new Job { id = id, tutorial = tutorial, take = take, recorded_unix = recorded });
            SaveJobs();
            Debug.Log($"[XRE] Refine: {take} sent as job {id}.");
        }

        // Stop refining
        public void Stop(TutorialEditor editor, int step)
        {
            if (editor == null || editor.Current == null || step < 0 || step >= editor.Current.steps.Count) return;
            Editor = editor;
            if (!loaded) LoadJobs();
            var s = editor.Current.steps[step];
            string id = s.refine_job ?? "";
            jobs.RemoveAll(j => j.id == id && id.Length > 0);
            SaveJobs();
            if (id.Length > 0 && Live) Request("POST", $"/jobs/{id}/cancel", "{}", _ => { }, TimeoutMs);
            Apply(editor.Current.id, s.take, s.started_unix, x =>
            {
                x.refine_state = "cancelled";
                x.refine_progress = 0f;
            }, out _);
        }

        // The JSON for POST /jobs
        public static string JobBody(TutorialStep s, string csv, string tutorialId, int step)
        {
            double rowsStart = s.kept_from_unix > 0 ? s.kept_from_unix : s.started_unix;
            var b = new StringBuilder((csv ?? "").Length + 256);
            b.Append("{\"recording\":").Append(Quote(s.take))
             .Append(",\"live_step_csv\":").Append(Quote(csv))
             .Append(",\"rows_start_unix\":").Append(rowsStart.ToString("0.###", Inv))
             .Append(",\"tutorial\":").Append(Quote(tutorialId))
             .Append(",\"step\":").Append((step + 1).ToString(Inv)).Append('}');
            return b.ToString();
        }

        static string Quote(string s)
        {
            var b = new StringBuilder((s ?? "").Length + 2);
            b.Append('"');
            foreach (char c in s ?? "")
            {
                switch (c)
                {
                    case '"': b.Append("\\\""); break;
                    case '\\': b.Append("\\\\"); break;
                    case '\n': b.Append("\\n"); break;
                    case '\r': b.Append("\\r"); break;
                    case '\t': b.Append("\\t"); break;
                    default:
                        if (c < 0x20) b.Append("\\u").Append(((int)c).ToString("x4", Inv));
                        else b.Append(c);
                        break;
                }
            }
            return b.Append('"').ToString();
        }

        // a job's answer

        void OnJob(Job job, string answer)
        {
            if (!jobs.Contains(job)) return;
            var d = MiniJson.Parse(answer) as Dictionary<string, object>;
            if (d == null) return;                                   // not answered
            string state = Str(d, "state");
            switch (state)
            {
                case "queued":
                    int place = (int)Num(d, "place", 0);
                    var waitStages = StagesOf(d);
                    double waitLeft = Num(d, "minutes_left", -1);
                    Update(job, s =>
                    {
                        s.refine_state = "queued";
                        s.refine_place = place;
                        s.refine_minutes_left = (float)waitLeft;
                        if (waitStages != null) s.refine_stages = waitStages;
                    });
                    TrackingPausedFrom(job, d);
                    break;
                case "running":
                    if (job.started_unix <= 0)
                    {
                        job.started_unix = StartedOf(d, CameraVideo.UnixNow);
                        SaveJobs();
                    }
                    double started = job.started_unix;
                    float progress = Mathf.Clamp01((float)Num(d, "progress", 0));
                    string stage = Str(d, "stage_key"), stageText = Str(d, "stage");
                    var stages = StagesOf(d);
                    double left = Num(d, "minutes_left", -1);
                    Update(job, s =>
                    {
                        s.refine_state = "running";
                        s.refine_started_unix = started;
                        s.refine_progress = Mathf.Max(s.refine_progress, progress);
                        s.refine_stage = stage;
                        s.refine_stage_text = stageText;
                        s.refine_minutes_left = (float)left;
                        if (stages != null) s.refine_stages = stages;
                    });
                    TrackingPausedFrom(job, d);
                    break;
                case "done":
                    FetchResult(job, d);
                    break;
                case "failed":
                    string message = Str(d, "message");
                    Finish(job, s => Failed(s, message));
                    break;
                case "cancelled":
                    Finish(job, s => s.refine_state = "cancelled");
                    break;
                default:
                    if (state.Length == 0 && d.TryGetValue("ok", out var ok) && ok is bool yes && !yes)
                    {
                        string why = Str(d, "message");
                        Finish(job, s => Failed(s, why));
                    }
                    break;
            }
        }

        void FetchResult(Job job, Dictionary<string, object> d)
        {
            job.busy = true;
            var report = d.TryGetValue("report", out var r) ? r as Dictionary<string, object> : null;
            Request("GET", $"/jobs/{job.id}/result", null, csv =>
            {
                job.busy = false;
                if (!jobs.Contains(job) || string.IsNullOrEmpty(csv) || !csv.StartsWith("t,")) return;
                if (!Apply(job.tutorial, job.take, job.recorded_unix, _ => { }, out _))
                {
                    jobs.Remove(job);
                    SaveJobs();
                    return;
                }
                string path = ResultPath(job.tutorial, job.take, job.recorded_unix);
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllText(path, csv, new UTF8Encoding(false));
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[XRE] Refine: the refined step could not be kept: " + e.Message);
                    return;
                }
                bool found = Apply(job.tutorial, job.take, job.recorded_unix, s =>
                {
                    s.refine_state = "done";
                    s.refine_choice = "";
                    s.refine_message = "";
                    s.refine_progress = 1f;
                    s.refine_rows = (int)Num(report, "rows", 0);
                    s.refine_replaced = (int)Num(report, "replaced", 0);
                    s.refine_median_cm = (float)Num(report, "live_median_cm", -1);
                    s.refine_p95_cm = (float)Num(report, "live_p95_cm", -1);
                    s.refine_head_median_cm = (float)Num(report, "head_median_cm", -1);
                    s.refine_head_p95_cm = (float)Num(report, "head_p95_cm", -1);
                }, out int index);
                jobs.Remove(job);
                SaveJobs();
                if (found && index >= 0)
                {
                    MainMenu.SayOnBar(ReadyBarWords(index + 1));
                    Debug.Log($"[XRE] Refine: step {index + 1} ({job.take}) is refined.");
                }
            }, LongTimeoutMs);
        }

        // A change from the lab computer
        void Update(Job job, Action<TutorialStep> change)
        {
            if (Apply(job.tutorial, job.take, job.recorded_unix, change, out _)) return;
            jobs.Remove(job);
            SaveJobs();
            Request("POST", $"/jobs/{job.id}/cancel", "{}", _ => { }, TimeoutMs);
        }

        // The job's end
        void Finish(Job job, Action<TutorialStep> change)
        {
            Apply(job.tutorial, job.take, job.recorded_unix, change, out _);
            jobs.Remove(job);
            SaveJobs();
        }

        static void Failed(TutorialStep s, string message)
        {
            s.refine_state = "failed";
            s.refine_message = message ?? "";
            s.refine_progress = 0f;
        }

        // The stages this job goes through, in order, or null when not given
        static string[] StagesOf(Dictionary<string, object> d)
        {
            if (d == null || !d.TryGetValue("stages", out var v) || !(v is List<object> list) || list.Count == 0) return null;
            var keys = new List<string>();
            foreach (var o in list) if (o is string k && k.Length > 0) keys.Add(k);
            return keys.Count > 0 ? keys.ToArray() : null;
        }

        // Whether live tracking is paused for the run's job, as the lab computer says
        void TrackingPausedFrom(Job job, Dictionary<string, object> d)
        {
            var run = Run;
            if (run == null || run.Ended || !d.TryGetValue("tracking_paused", out var v) || !(v is bool paused)) return;
            var now = run.Current;
            if (now != null && now.TutorialId == job.tutorial && now.Take == job.take && Math.Abs(now.Recorded - job.recorded_unix) < 0.01) run.TrackingPaused = paused;
        }

        // When the job started running
        static double StartedOf(Dictionary<string, object> d, double now)
        {
            double at = Num(d, "started_at", 0);
            if (at > 1e9 && at <= now + 60.0) return Math.Min(at, now);
            if (d.TryGetValue("started_at", out var sa) && sa is string startedAt
                && DateTime.TryParseExact(startedAt, "yyyy-MM-dd HH:mm:ss", Inv, DateTimeStyles.AssumeLocal, out var startedWhen))
            {
                double unix = new DateTimeOffset(startedWhen).ToUnixTimeMilliseconds() / 1000.0;
                if (unix > 1e9 && unix <= now + 60.0) return Math.Min(unix, now);
            }
            if (d.TryGetValue("times", out var t) && t is Dictionary<string, object> times && times.TryGetValue("started", out var s) && s is string text
                && DateTime.TryParseExact(text, "yyyy-MM-dd HH:mm:ss", Inv, DateTimeStyles.AssumeLocal, out var when))
            {
                double unix = new DateTimeOffset(when).ToUnixTimeMilliseconds() / 1000.0;
                if (unix > 1e9 && unix <= now + 60.0) return Math.Min(unix, now);
            }
            return now;
        }

        // The step with this recording in the tutorial open in Teach, or null
        TutorialStep Held(string tutorialId, string take, double recorded, out int index)
        {
            index = -1;
            var ed = Editor;
            if (ed == null || ed.Current == null || ed.Current.id != tutorialId || string.IsNullOrEmpty(take)) return null;
            for (int i = 0; i < ed.Current.steps.Count; i++)
            {
                if (!Same(ed.Current.steps[i], take, recorded) || !ed.HasFrames(i)) continue;
                index = i;
                return ed.Current.steps[i];
            }
            return null;
        }

        // A change to the step with this recording
        bool Apply(string tutorialId, string take, double recorded, Action<TutorialStep> change, out int index)
        {
            var held = Held(tutorialId, take, recorded, out index);
            if (held != null) change(held);
            // The run's own copy of the step
            Mirror(tutorialId, take, recorded, change);
            bool onDisk = false;
            if (!string.IsNullOrEmpty(tutorialId) && Path.GetFileName(tutorialId) == tutorialId && !string.IsNullOrEmpty(take))
            {
                foreach (string root in new[] { TutorialStore.DraftsRoot, TutorialStore.TutorialsRoot })
                {
                    string json = Path.Combine(root, tutorialId, "tutorial.json");
                    try
                    {
                        if (!File.Exists(json)) continue;
                        var t = JsonUtility.FromJson<Tutorial>(File.ReadAllText(json));
                        int i = t != null && t.steps != null ? t.steps.FindIndex(x => Same(x, take, recorded)) : -1;
                        if (i < 0) continue;
                        onDisk = true;
                        if (index < 0) index = i;
                        var step = t.steps[i];
                        string before = JsonUtility.ToJson(step);
                        change(step);
                        if (JsonUtility.ToJson(step) != before) File.WriteAllText(json, JsonUtility.ToJson(t, true));
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"[XRE] Refine: {json} was not updated: {e.Message}");
                    }
                }
            }
            return held != null || onDisk;
        }

        // the jobs waited for, on disk

        void LoadJobs()
        {
            loaded = true;
            jobs.Clear();
            try
            {
                if (!File.Exists(JobsPath)) return;
                var list = JsonUtility.FromJson<JobList>(File.ReadAllText(JobsPath));
                if (list != null && list.jobs != null)
                    foreach (var j in list.jobs)
                        if (j != null && !string.IsNullOrEmpty(j.id) && !jobs.Exists(x => x.id == j.id)) jobs.Add(j);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] Refine: the jobs waited for were not read: " + e.Message);
            }
        }

        void SaveJobs()
        {
            if (!loaded) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(JobsPath));
                File.WriteAllText(JobsPath, JsonUtility.ToJson(new JobList { jobs = new List<Job>(jobs) }, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] Refine: the jobs waited for were not kept: " + e.Message);
            }
        }

        void Request(string method, string path, string body, Action<string> answered, int timeoutMs)
        {
            if (!Live)
            {
                answered(null);
                return;
            }
            if (Http != null)
            {
                string a;
                try { a = Http(method, path, body); }
                catch (Exception) { a = null; }
                answered(a);
                return;
            }
            string url = Url + path;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string a = Fetch(method, url, body, timeoutMs);
                lock (answers) answers.Enqueue(() => answered(a));
            });
        }

        // On a worker thread
        static string Fetch(string method, string url, string body, int timeoutMs)
        {
            try
            {
                var request = (HttpWebRequest)WebRequest.Create(url);
                request.Method = method;
                request.Timeout = timeoutMs;
                request.ReadWriteTimeout = timeoutMs;
                request.Proxy = null;
                if (body != null)
                {
                    byte[] data = Encoding.UTF8.GetBytes(body);
                    request.ContentType = "application/json";
                    request.ContentLength = data.Length;
                    using (var s = request.GetRequestStream()) s.Write(data, 0, data.Length);
                }
                else if (method == "POST") request.ContentLength = 0;
                using (var response = request.GetResponse()) return Read(response);
            }
            catch (WebException e)
            {
                try
                {
                    if (e.Response != null)
                        using (var r = e.Response) return Read(r);
                }
                catch (Exception) { }
                return null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        static string Read(WebResponse r)
        {
            using (var s = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) return s.ReadToEnd();
        }

        static string Str(Dictionary<string, object> d, string key) => d != null && d.TryGetValue(key, out var v) && v is string s ? s : "";

        static double Num(Dictionary<string, object> d, string key, double missing) =>
            d != null && d.TryGetValue(key, out var v) && v is double x && !double.IsNaN(x) ? x : missing;

        public static RefineView ViewOf(TutorialStep s, bool recorded)
        {
            if (s == null || !recorded) return RefineView.None;
            switch (s.refine_state ?? "")
            {
                case "queued": return RefineView.Waiting;
                case "running": return RefineView.Refining;
                case "done": return s.refine_choice == "used" ? RefineView.Used : s.refine_choice == "kept" ? RefineView.Kept : RefineView.Ready;
                case "failed": return RefineView.Failed;
                case "cancelled": return RefineView.Stopped;
            }
            return string.IsNullOrEmpty(s.take) ? RefineView.NoVideos : RefineView.None;
        }

        // What a step's row adds after "{s} s"
        public static string MetaWords(RefineView v, int place, float progress, double startedUnix, double now)
        {
            switch (v)
            {
                case RefineView.Waiting: return " · " + WaitingWords(place);
                case RefineView.Refining: return " · " + RefiningWords(progress, startedUnix, now);
                case RefineView.Ready: return " · Refined: check it";
                case RefineView.Used: return " · Refined";
                case RefineView.Failed: return " · Refining failed";
                case RefineView.Stopped: return " · Refining stopped";
                case RefineView.NoVideos: return " · No videos to refine";
                default: return "";
            }
        }

        // A step row's words
        public static string RowWords(TutorialStep s, bool recorded, double now)
        {
            if (s == null) return "";
            var v = ViewOf(s, recorded);
            return v == RefineView.Refining ? " · Refining " + PercentWords(s.refine_progress) : MetaWords(s, recorded, now);
        }

        public static string MetaWords(TutorialStep s, bool recorded, double now) =>
            s == null ? "" : MetaWords(ViewOf(s, recorded), s.refine_place, s.refine_progress, s.refine_started_unix, now);

        public static Color MetaColour(RefineView v) =>
            v == RefineView.Refining || v == RefineView.Ready ? UiKit.Accent : v == RefineView.Used ? UiKit.Safe : v == RefineView.Failed ? UiKit.Caution : UiKit.Muted;

        // Place 1 is next in line
        public static string WaitingWords(int place) => place > 1 ? $"Waiting, {(place - 1).ToString(Inv)} ahead" : "Waiting, next";

        public static string RefiningWords(float progress, double startedUnix, double now)
        {
            string left = TimeLeftWords(progress, startedUnix, now);
            return "Refining " + PercentWords(progress) + (left.Length > 0 ? ", " + left : "");
        }

        public static string PercentWords(float progress) => Mathf.Min(99, Mathf.FloorToInt(Mathf.Clamp01(progress) * 100f + 0.001f)).ToString(Inv) + "%";

        // "about 18 min left"
        public static string TimeLeftWords(float progress, double startedUnix, double now)
        {
            if (progress <= TimeLeftAfter || progress >= 1f || startedUnix <= 0 || now <= startedUnix) return "";
            double left = (now - startedUnix) * (1.0 - progress) / progress;
            int minutes = Math.Max(1, (int)Math.Round(left / 60.0));
            return $"about {minutes.ToString(Inv)} min left";
        }

        // A running job's stage, in the trainer's words
        public static string StageWords(string stageKey) => StageWords(stageKey, "");

        public static string ReportWords(int rows, int replaced, float medianCm, float p95Cm, float headCm)
        {
            int share = rows > 0 ? Mathf.RoundToInt(100f * replaced / rows) : 0;
            string s = $"Changes {share.ToString(Inv)} % of the step";
            s += medianCm >= 0f && p95Cm >= 0f ? $": by {medianCm.ToString("0.0", Inv)} cm typically, up to {p95Cm.ToString("0.0", Inv)} cm." : ".";
            if (headCm >= 0f) s += $" Its head stays within {headCm.ToString("0.0", Inv)} cm of the headset's.";
            return s;
        }

        public static string ReportWords(TutorialStep s) => s == null ? "" :
            ReportWords(s.refine_rows, s.refine_replaced, s.refine_median_cm, s.refine_p95_cm, s.refine_head_p95_cm >= 0f ? s.refine_head_p95_cm : s.refine_head_median_cm);

        public static string FailedWords(string message)
        {
            string m = (message ?? "").Trim().TrimEnd('.', ' ');
            if (m.Length == 0) m = "something went wrong on the lab computer";
            else if (m.Length > 1 && char.IsUpper(m[0]) && char.IsLower(m[1])) m = char.ToLowerInvariant(m[0]) + m.Substring(1);
            return "Refining failed: " + m + ".";
        }

        // The tutorial page's line while refining cannot be used
        public static string StatusWords(bool answered, bool available, string why)
        {
            if (answered && available) return "";
            string reason = !answered ? NoAnswer : string.IsNullOrWhiteSpace(why) ? NotReady : why.Trim();
            if (!reason.EndsWith(".")) reason += ".";
            return "Refining is not available now: " + reason;
        }

        public static string SendingWords(int n) => $"Refining {UiCopy.Plural(n, "step")}.";

        // The laptop's bottom bar when a step is refined
        public static string ReadyBarWords(int stepNumber) => $"Step {stepNumber.ToString(Inv)} is refined: check it in the headset.";
    }
}
