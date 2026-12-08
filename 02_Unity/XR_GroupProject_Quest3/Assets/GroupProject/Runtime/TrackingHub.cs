using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace XRE.GroupProject
{
    // The trainer's link to the tracking parts that run outside it
    public sealed class TrackingHub : MonoBehaviour
    {
        public enum PartState { Stopped, Starting, Running, Stopping, NotAnswering }

        public sealed class PartStatus
        {
            public TrackingPart Part;
            public volatile bool Answering;
            public volatile bool ProcessFound;
            public volatile bool Busy;
            public volatile bool Stopping;
            public double StartedAt = double.NegativeInfinity;
            // The last start's own message when it could not run, else ""
            public volatile string Note = "";

            public bool HasCheck => Part != null && !string.IsNullOrEmpty(Part.check);

            // A state set by a test for its pictures
            public PartState? Forced;

            public PartState State =>
                Forced.HasValue ? Forced.Value
                : Busy ? (Stopping ? PartState.Stopping : PartState.Starting)
                : Answering ? PartState.Running
                : ProcessFound ? (!HasCheck ? PartState.Running : Now - StartedAt < 180.0 ? PartState.Starting : PartState.NotAnswering)
                : PartState.Stopped;

            public double SecondsSinceStart => double.IsNegativeInfinity(StartedAt) ? double.NaN : Now - StartedAt;
        }

        public static TrackingHub Instance { get; private set; }
        public static bool AllowProcesses = true;

        // What the open page needs
        [NonSerialized] public float ViewsRate;
        [NonSerialized] public bool StateWanted;
        [NonSerialized] public bool PartsWanted;       // whether each part runs
        [NonSerialized] public bool CamerasWanted;
        [NonSerialized] public int[] PictureIndices = new int[0];
        [NonSerialized] public bool BoardPictures;
        // The camera service's "readable" banner on the board pictures
        [NonSerialized] public bool BoardBanner;

        public TrackingSettings Settings { get; private set; }
        public IReadOnlyList<PartStatus> Parts => parts;

        readonly List<PartStatus> parts = new List<PartStatus>();
        readonly object gate = new object();
        readonly List<Thread> threads = new List<Thread>();
        volatile bool running;
        volatile int generation;
        volatile bool listNow;

        ViewsMessage views;
        double viewsAt = double.NegativeInfinity, stateAt = double.NegativeInfinity, leaseSentAt = double.NegativeInfinity;
        CameraServiceState cameraState;
        int leaseCode;
        string message = "";
        double messageAt = double.NegativeInfinity;

        sealed class Picture
        {
            public byte[] Bytes;
            public int Version, Shown;
            public double FetchedAt = double.NegativeInfinity, MissingAt = double.NegativeInfinity;
            public Texture2D Texture;
        }
        readonly Dictionary<int, Picture> pictures = new Dictionary<int, Picture>();

        // Board reading
        volatile bool boardRunning;
        string boardStatus = "";
        BoardResult boardResult;
        readonly List<string> boardMoved = new List<string>();

        static double Now => DateTime.UtcNow.Ticks / 1e7;

        void Awake()
        {
            Instance = this;
            if (!quitHooked)
            {
                quitHooked = true;
                Application.quitting += StopHelpers;
            }
            TrackingSettings.FindRoot();
            Settings = TrackingSettings.Load(TrackingSettings.DefaultPath);
            foreach (var p in Settings.parts) parts.Add(new PartStatus { Part = p });
            foreach (var address in new[] { Settings.skeletons, Settings.cameras })
            {
                try { ServicePointManager.FindServicePoint(new Uri(address)).ConnectionLimit = 16; }
                catch (Exception) { }
            }
        }

        void OnEnable()
        {
            running = true;
            int gen = ++generation;
            Spawn("Tracking views", () => ViewsLoop(gen));
            Spawn("Tracking state", () => StateLoop(gen));
            Spawn("Tracking parts", () => PartsLoop(gen));
            Spawn("Tracking pictures", () => PicturesLoop(gen));
            Spawn("Tracking processes", () => ProcessLoop(gen));
        }

        void Spawn(string name, ThreadStart loop)
        {
            var t = new Thread(loop) { IsBackground = true, Name = name };
            threads.Add(t);
            t.Start();
        }

        void OnDisable()
        {
            running = false;
            threads.Clear();
            StopHelpers();
        }

        void OnDestroy()
        {
            foreach (var p in pictures.Values) if (p.Texture != null) Destroy(p.Texture);
            pictures.Clear();
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            lock (gate)
            {
                foreach (var kv in pictures)
                {
                    var p = kv.Value;
                    if (p.Bytes == null || p.Version == p.Shown) continue;
                    if (p.Texture == null) p.Texture = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "Camera " + kv.Key, wrapMode = TextureWrapMode.Clamp };
                    if (!p.Texture.LoadImage(p.Bytes, false)) p.MissingAt = Now;
                    p.Shown = p.Version;
                }
            }
        }

        // what the pages read

        public ViewsMessage Views { get { lock (gate) return views; } }
        public bool ViewsAnswering { get { lock (gate) return Now - viewsAt < 2.0; } }
        public CameraServiceState CameraState { get { if (PreviewState != null) return PreviewState; lock (gate) return Now - stateAt < 3.0 ? cameraState : null; } }

        public static CameraServiceState PreviewState;
        public static Func<int, Texture2D> PreviewPicture;
        public bool LeaseRefused { get { lock (gate) return leaseCode == 404; } }

        // The latest message from an action, for a few seconds
        public string Message { get { lock (gate) return Now - messageAt < 12.0 ? message : ""; } }

        public PartStatus PartFor(string key)
        {
            foreach (var p in parts) if (p.Part.key == key) return p;
            return null;
        }

        public bool PartRunning(string key) => PartFor(key)?.Answering ?? false;

        // The camera's latest picture, or null
        public Texture2D PictureOf(int index, out bool missing)
        {
            if (PreviewPicture != null)
            {
                var p = PreviewState != null ? PreviewPicture(index) : null;
                missing = p == null;
                return p;
            }
            lock (gate)
            {
                missing = true;
                if (!pictures.TryGetValue(index, out var p)) return null;
                missing = p.MissingAt > p.FetchedAt && Now - p.MissingAt < 3.0;
                bool fresh = Now - p.FetchedAt < 3.0;
                return fresh && p.Texture != null && p.Shown > 0 ? p.Texture : null;
            }
        }

        public bool BoardRunning => boardRunning;
        public string BoardStatus { get { lock (gate) return boardStatus; } }
        public BoardResult BoardResult { get { if (PreviewBoard != null) return PreviewBoard; lock (gate) return boardResult; } }
        // For the tests' pictures
        public static BoardResult PreviewBoard;
        public string[] BoardMoved { get { lock (gate) return boardMoved.ToArray(); } }

        void Say(string text)
        {
            lock (gate)
            {
                message = text;
                messageAt = Now;
            }
        }

        bool Live(int gen) => running && gen == generation;

        void ViewsLoop(int gen)
        {
            double last = double.NegativeInfinity;
            while (Live(gen))
            {
                float rate = ViewsRate;
                if (rate <= 0f || Now - last < 1.0 / rate) { Thread.Sleep(15); continue; }
                last = Now;
                if (Get(TrackingSettings.Join(Settings.skeletons, "/views"), 800, out int code, out byte[] body) && code == 200)
                {
                    var m = ViewsMessage.Parse(Encoding.UTF8.GetString(body));
                    if (m != null) lock (gate) { views = m; viewsAt = Now; }
                }
                else Thread.Sleep(500);
            }
        }

        void StateLoop(int gen)
        {
            double stateTried = double.NegativeInfinity;
            while (Live(gen))
            {
                if ((StateWanted || CamerasWanted) && Now - stateTried >= 1.0)
                {
                    stateTried = Now;
                    if (Get(TrackingSettings.Join(Settings.cameras, "/state"), 800, out int code, out byte[] body) && code == 200)
                    {
                        var s = CameraServiceState.Parse(Encoding.UTF8.GetString(body));
                        lock (gate) { cameraState = s; stateAt = Now; }
                    }
                }
                float lease = Mathf.Max(5f, Settings.lease_seconds);
                if (CamerasWanted && Now - leaseSentAt >= lease / 3f)
                {
                    leaseSentAt = Now;
                    string url = TrackingSettings.Join(Settings.cameras, $"/wanted?seconds={lease:0}&by=trainer");
                    Send("POST", url, 800, out int code, out _);
                    lock (gate) leaseCode = code;
                }
                Thread.Sleep(50);
            }
        }

        void PartsLoop(int gen)
        {
            double partsAt = double.NegativeInfinity;
            while (Live(gen))
            {
                if ((PartsWanted || startingAll) && Now - partsAt >= 2.0)
                {
                    partsAt = Now;
                    var checks = new List<Thread>();
                    foreach (var p in parts)
                    {
                        if (!p.HasCheck)
                        {
                            p.Answering = false;
                            continue;
                        }
                        var part = p;
                        var t = new Thread(() => part.Answering = Get(part.Part.check, 1000, out int code, out _) && code == 200) { IsBackground = true, Name = "Tracking check " + p.Part.key };
                        checks.Add(t);
                        t.Start();
                    }
                    foreach (var t in checks) t.Join(2500);
                }
                Thread.Sleep(50);
            }
        }

        void PicturesLoop(int gen)
        {
            while (Live(gen))
            {
                int[] wanted = PictureIndices;
                float every = 1f / Mathf.Max(0.5f, Settings.pictures_per_second);
                bool fetched = false;
                foreach (int index in wanted)
                {
                    Picture p;
                    lock (gate)
                    {
                        if (!pictures.TryGetValue(index, out p)) pictures[index] = p = new Picture();
                        if (Now - Math.Max(p.FetchedAt, p.MissingAt) < every) continue;
                    }
                    fetched = true;
                    string url = TrackingSettings.Join(Settings.cameras, BoardPictures ? $"/camera/{index}/board.jpg?w=480&crop=1" + (BoardBanner ? "" : "&banner=0") : $"/camera/{index}.jpg?w={Settings.picture_width}");
                    bool ok = Get(url, 1500, out int code, out byte[] body) && code == 200 && body != null && body.Length > 0;
                    lock (gate)
                    {
                        if (ok)
                        {
                            p.Bytes = body;
                            p.Version++;
                            p.FetchedAt = Now;
                        }
                        else p.MissingAt = Now;
                    }
                }
                Thread.Sleep(fetched ? 5 : 20);
            }
        }

        public static bool Get(string url, int timeoutMs, out int code, out byte[] body) => Send("GET", url, timeoutMs, out code, out body);

        static bool Send(string method, string url, int timeoutMs, out int code, out byte[] body)
        {
            code = 0;
            body = null;
            try
            {
                var request = (HttpWebRequest)WebRequest.Create(url);
                request.Method = method;
                request.Timeout = timeoutMs;
                request.ReadWriteTimeout = timeoutMs;
                request.Proxy = null;
                if (method == "POST") request.ContentLength = 0;
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var stream = response.GetResponseStream())
                using (var copy = new MemoryStream())
                {
                    stream.CopyTo(copy);
                    body = copy.ToArray();
                    code = (int)response.StatusCode;
                    return true;
                }
            }
            catch (WebException e) when (e.Response is HttpWebResponse r)
            {
                code = (int)r.StatusCode;
                r.Close();
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        static string MessageOf(byte[] body, string otherwise)
        {
            try
            {
                var m = JsonUtility.FromJson<ServiceAnswer>(Encoding.UTF8.GetString(body));
                return m != null && !string.IsNullOrEmpty(m.message) ? m.message : otherwise;
            }
            catch (Exception) { return otherwise; }
        }

        [Serializable]
        sealed class ServiceAnswer
        {
            public bool ok;
            public string message = "";
        }

        public bool PlaceAgain(string camera)
        {
            if (string.IsNullOrEmpty(camera) || camera == "all") return false;
            if (!BoardResult.MayPlacePhoneAgain(BoardResult, camera, DateTime.Now))
            {
                Say(camera + " keeps its placement: read the board with all of it in the Kinect's view, then place it again.");
                return false;
            }
            string name = camera;
            Run(() =>
            {
                string url = TrackingSettings.Join(Settings.skeletons, "/place_again?name=" + Uri.EscapeDataString(name));
                bool ok = Send("POST", url, 3000, out int code, out byte[] body) && code == 200;
                Say(ok ? MessageOf(body, "Placing again.") : "The skeleton service did not answer.");
            });
            return true;
        }

        public void PlaceHeadsetAgain()
        {
            Run(() =>
            {
                bool ok = Send("POST", TrackingSettings.Join(Settings.skeletons, "/place_vr_again"), 3000, out int code, out byte[] body) && code == 200;
                Say(ok ? MessageOf(body, "Placing the headset and wands again.") : "The skeleton service did not answer.");
            });
        }

        static void Run(Action action) => ThreadPool.QueueUserWorkItem(_ =>
        {
            try { action(); }
            catch (Exception e) { Debug.LogWarning("[XRE] Tracking action failed: " + e.Message); }
        });

        // starting and stopping the parts

        public void StartPart(PartStatus p)
        {
            if (p == null || p.Busy || !AllowProcesses) return;
            p.Busy = true;
            p.Stopping = false;
            Run(() =>
            {
                try
                {
                    string error = StartNow(p.Part);
                    p.Note = error ?? "";
                    p.StartedAt = error == null ? Now : double.NegativeInfinity;
                    Say(error ?? $"Starting the {p.Part.name.ToLowerInvariant()}.");
                    Thread.Sleep(2500);
                }
                finally
                {
                    p.Busy = false;
                    listNow = true;
                }
            });
        }

        public void StopPart(PartStatus p)
        {
            if (p == null || p.Busy || !AllowProcesses) return;
            p.Busy = true;
            p.Stopping = true;
            Run(() =>
            {
                try
                {
                    StopNow(p.Part);
                    p.StartedAt = double.NegativeInfinity;
                    p.ProcessFound = false;
                    p.Answering = false;
                    p.Note = "";
                    Say($"Stopped the {p.Part.name.ToLowerInvariant()}.");
                }
                finally
                {
                    p.Busy = false;
                    p.Stopping = false;
                    listNow = true;
                }
            });
        }

        public void StartAll() => StartAllInOrder();

        // Start all, in ServicePlan's order
        volatile bool startingAll;
        volatile int startingStage = -1;

        public bool StartingAll => startingAll;
        public int StartingStage => startingStage;

        public void StartAllInOrder()
        {
            if (startingAll || !AllowProcesses) return;
            startingAll = true;
            listNow = true;
            Run(() =>
            {
                try
                {
                    Say("Starting the services that are not running.");
                    for (int stage = 0; stage < ServicePlan.StageNames.Length; stage++)
                    {
                        var found = ListProcesses(Settings.parts);
                        if (found != null) for (int i = 0; i < parts.Count; i++) parts[i].ProcessFound = found[i];
                        foreach (var p in parts)
                            p.Answering = p.HasCheck && Get(p.Part.check, 1000, out int code, out _) && code == 200;
                        var now = new List<PartStatus>();
                        foreach (var p in parts) if (ServicePlan.Stage(p.Part.key) == stage && !p.Busy && ServicePlan.NeedsStart(p.State) && ServicePlan.Shown(p.Part.key)) now.Add(p);
                        if (now.Count == 0) continue;
                        startingStage = stage;
                        foreach (var p in now) StartPart(p);
                        double until = Now + ServicePlan.StageWait(stage);
                        while (Now < until && running)
                        {
                            Thread.Sleep(500);
                            listNow = true;
                            bool all = true;
                            foreach (var p in now) all &= p.Answering || (!p.HasCheck && p.ProcessFound) || (!p.Busy && p.Note.Length > 0);
                            if (all) break;
                        }
                    }
                }
                finally
                {
                    startingStage = -1;
                    startingAll = false;
                    listNow = true;
                }
            });
        }

        public void StopAll()
        {
            foreach (var p in parts) if (p.Answering || p.ProcessFound) StopPart(p);
        }

        // The command that starts a part in its own minimised window
        public static string StartCommand(TrackingPart part)
        {
            string exe = TrackingSettings.Resolve(part.exe);
            if (string.IsNullOrEmpty(exe)) return null;
            string title = part.name.Replace("\"", "");
            bool script = exe.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase) || exe.EndsWith(".bat", StringComparison.OrdinalIgnoreCase);
            string args = string.IsNullOrEmpty(part.args) ? "" : " " + part.args;
            return script ? $"/c start \"{title}\" /min cmd /c \"\"{exe}\"{args}\"" : $"/c start \"{title}\" /min \"{exe}\"{args}";
        }

        public static string StartNow(TrackingPart part)
        {
            string exe = TrackingSettings.Resolve(part.exe);
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) return $"Cannot start the {part.name.ToLowerInvariant()}: {exe} not found.";
            string cwd = TrackingSettings.Resolve(part.cwd);
            var info = new ProcessStartInfo("cmd.exe", StartCommand(part))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = string.IsNullOrEmpty(cwd) || !Directory.Exists(cwd) ? Path.GetDirectoryName(exe) : cwd,
            };
            using (var p = Process.Start(info)) p?.WaitForExit(5000);
            return null;
        }

        public static string StopCommand(TrackingPart part)
        {
            if (part == null || string.IsNullOrWhiteSpace(part.stop_first)) return null;
            string stop = part.stop_first.Trim();
            bool file = stop.Trim('"').EndsWith(".cmd", StringComparison.OrdinalIgnoreCase) || stop.Trim('"').EndsWith(".bat", StringComparison.OrdinalIgnoreCase);
            return file ? "/c \"\"" + TrackingSettings.Resolve(stop.Trim('"')) + "\"\"" : "/c " + stop;
        }

        public static void StopNow(TrackingPart part)
        {
            string stopFirst = StopCommand(part);
            if (stopFirst != null) RunHidden("cmd.exe", stopFirst, 15000, out _);
            if (string.IsNullOrEmpty(part.match)) return;
            string script = "$m = '" + part.match.Replace("'", "''") + "'; " +
                            "Get-CimInstance Win32_Process | Where-Object { $_.ProcessId -ne $PID -and $_.CommandLine -and " +
                            "$_.CommandLine.IndexOf($m, [StringComparison]::OrdinalIgnoreCase) -ge 0 } | " +
                            "ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }";
            PowerShell(script, 20000, out _);
        }

        void ProcessLoop(int gen)
        {
            double last = double.NegativeInfinity;
            while (Live(gen))
            {
                if (!AllowProcesses || !(PartsWanted || startingAll) || (!listNow && Now - last < 5.0)) { Thread.Sleep(100); continue; }
                listNow = false;
                last = Now;
                var found = ListProcesses(Settings.parts);
                if (found == null) continue;
                for (int i = 0; i < parts.Count; i++) parts[i].ProcessFound = found[i];
            }
        }

        // Which parts have a process running, by a piece of their command line
        public static bool[] ListProcesses(TrackingPart[] list)
        {
            var sb = new StringBuilder("$m = @(");
            for (int i = 0; i < list.Length; i++) sb.Append(i == 0 ? "" : ", ").Append('\'').Append((list[i].match ?? "").Replace("'", "''")).Append('\'');
            sb.Append("); Get-CimInstance Win32_Process | Where-Object { $_.ProcessId -ne $PID -and $_.CommandLine } | ForEach-Object { ")
              .Append("$c = $_.CommandLine; for ($i = 0; $i -lt $m.Count; $i++) { if ($m[$i] -and $c.IndexOf($m[$i], [StringComparison]::OrdinalIgnoreCase) -ge 0) { \"$i\" } } }");
            if (!PowerShell(sb.ToString(), 20000, out string output)) return null;
            var found = new bool[list.Length];
            foreach (var line in output.Split('\n'))
                if (int.TryParse(line.Trim(), out int i) && i >= 0 && i < found.Length) found[i] = true;
            return found;
        }

        static bool PowerShell(string script, int timeoutMs, out string output)
        {
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            return RunHidden("powershell.exe", "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + encoded, timeoutMs, out output);
        }

        static readonly List<Process> helpers = new List<Process>();
        static bool quitHooked;

        public static void StopHelpers()
        {
            Process[] now;
            lock (helpers) now = helpers.ToArray();
            foreach (var p in now)
            {
                try { if (!p.HasExited) p.Kill(); }
                catch (Exception) { }
            }
        }

        static bool RunHidden(string exe, string args, int timeoutMs, out string output)
        {
            output = "";
            try
            {
                var info = new ProcessStartInfo(exe, args)
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                };
                using (var p = Process.Start(info))
                {
                    if (p == null) return false;
                    lock (helpers) helpers.Add(p);
                    try
                    {
                        var text = new StringBuilder();
                        var outputDone = new ManualResetEvent(false);
                        p.OutputDataReceived += (_, e) =>
                        {
                            if (e.Data != null) lock (text) text.Append(e.Data).Append('\n');
                            else outputDone.Set();
                        };
                        p.ErrorDataReceived += (_, e) => { };
                        p.BeginOutputReadLine();
                        p.BeginErrorReadLine();
                        if (!p.WaitForExit(timeoutMs))
                        {
                            try { p.Kill(); } catch (Exception) { }
                            return false;
                        }
                        outputDone.WaitOne(2000);
                        lock (text) output = text.ToString();
                        return true;
                    }
                    finally
                    {
                        lock (helpers) helpers.Remove(p);
                    }
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        // Reads the board with every camera
        public bool BoardFailed { get; private set; }

        public void ReadBoard()
        {
            if (boardRunning)
            {
                UnityEngine.Debug.Log("[XRE] Board: already reading.");
                return;
            }
            if (!AllowProcesses) return;
            boardRunning = true;
            BoardFailed = false;
            lock (gate)
            {
                boardResult = null;
                boardMoved.Clear();
                boardStatus = "Reading the board with every camera...";
            }
            UnityEngine.Debug.Log("[XRE] Board: reading the board with every camera (board_verticals.py).");
            Run(() =>
            {
                try { BoardJob(); }
                finally { boardRunning = false; }
            });
        }

        void SetBoard(string text)
        {
            lock (gate) boardStatus = text;
            UnityEngine.Debug.Log("[XRE] Board: " + text);
        }

        void FailBoard(string text)
        {
            BoardFailed = true;
            SetBoard(text);
        }

        void BoardJob()
        {
            string python = TrackingSettings.Resolve(Settings.tools_python), script = TrackingSettings.Resolve(Settings.board_script);
            if (!File.Exists(python) || !File.Exists(script))
            {
                FailBoard("The board tool was not found: " + (!File.Exists(python) ? python : script));
                return;
            }
            BoardResult result = null;
            string lastLine = "";
            var errors = new List<string>();
            int exit = 0;
            try
            {
                var info = new ProcessStartInfo(python, "-u \"" + script + "\"")
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    WorkingDirectory = Path.GetDirectoryName(script),
                };
                info.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
                using (var p = Process.Start(info))
                {
                    var lines = new object();
                    p.OutputDataReceived += (_, e) =>
                    {
                        if (e.Data == null) return;
                        lock (lines)
                        {
                            if (BoardResult.TryParseLine(e.Data, out var r)) result = r;
                            else if (e.Data.Trim().Length > 0)
                            {
                                lastLine = e.Data.Trim();
                                SetBoard(lastLine);
                            }
                        }
                    };
                    p.ErrorDataReceived += (_, e) =>
                    {
                        if (string.IsNullOrWhiteSpace(e.Data)) return;
                        lock (lines)
                        {
                            errors.Add(e.Data.Trim());
                            if (errors.Count > 8) errors.RemoveAt(0);
                        }
                    };
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    if (!p.WaitForExit(300000))
                    {
                        try { p.Kill(); } catch (Exception) { }
                        FailBoard("The board reading took longer than 5 minutes and was stopped.");
                        return;
                    }
                    p.WaitForExit();
                    exit = p.ExitCode;
                }
            }
            catch (Exception e)
            {
                FailBoard("The board tool did not run: " + e.Message);
                return;
            }
            if (errors.Count > 0) UnityEngine.Debug.LogWarning("[XRE] Board tool's errors (exit " + exit + "):\n" + string.Join("\n", errors));
            if (result == null)
            {
                string why = errors.Count > 0 ? errors[errors.Count - 1] : lastLine;
                FailBoard("The board reading ended without a result" + (why.Length > 0 ? ": " + why : " (exit " + exit + ")."));
                return;
            }
            var moved = result.PhonesToPlaceAgain();
            lock (gate)
            {
                boardResult = result;
                boardMoved.Clear();
                boardMoved.AddRange(moved);
            }
            SetBoard(result.Line());
        }
    }
}
