using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace XRE.GroupProject
{
    // 05_Data/Settings/object_markers.json
    [Serializable]
    public sealed class ObjectMarkerSettings
    {
        public string service = "http://127.0.0.1:8480";
        public string python = "D:/Caches/venvs/instanthmr_quest3/Scripts/python.exe";
        public string script = "03_Tools/ObjectMarkers/object_markers.py";
        public string paper = "a4";
        public float polls_per_second = 15f;
        public bool start_when_needed = true;
        public bool watch_always = true;

        public static string DefaultPath => Path.Combine(TutorialStore.DataRoot, "Settings", "object_markers.json");

        public static ObjectMarkerSettings Load(string path = null)
        {
            path ??= DefaultPath;
            try
            {
                if (File.Exists(path)) return JsonUtility.FromJson<ObjectMarkerSettings>(File.ReadAllText(path)) ?? new ObjectMarkerSettings();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] object_markers.json not read: " + e.Message);
            }
            var s = new ObjectMarkerSettings();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, JsonUtility.ToJson(s, true));
            }
            catch (Exception) { }
            return s;
        }

        public static string Resolve(string p)
        {
            if (string.IsNullOrEmpty(p) || Path.IsPathRooted(p)) return p;
            return Path.GetFullPath(Path.Combine(TutorialStore.DataRoot, "..", p));
        }
    }

    // The service's answer to /objects
    [Serializable]
    public sealed class TrackedObjectState
    {
        public string id = "", name = "", state = "unseen";
        public float[] p = new float[3];
        public float[] q = { 0f, 0f, 0f, 1f };           // the turn in the trainer's frame
        public float age_s = -1f, rms_px = -1f, speed;
        public int cameras, markers;
        public int[] seen = new int[0];
        // Where the pose came from
        public string by = "";
        public float correction_cm = -1f;
        // Where it is and why, in words
        public string why = "";
        public bool moving;
        public int room_cameras;
        public int[] quest_markers = new int[0];
        // Moving
        public float[] v = new float[3];
        public int latency_ms = -1, predicted_ms;

        public bool Tracked => state == "tracked";
        public bool Carried => state == "carried";
        public bool Live => Tracked || Carried;
        public bool Shown => state == "tracked" || state == "held" || state == "carried";
        public Vector3 Position => ObjectMarker.V(p);
        public Vector3 Velocity => ObjectMarker.V(v);
        public Quaternion Rotation => q != null && q.Length >= 4 ? new Quaternion(q[0], q[1], q[2], q[3]) : Quaternion.identity;
    }

    [Serializable]
    public sealed class MarkerCameraState
    {
        public string name = "", source = "", state = "", why = "";
        public int index, age_ms = -1;
        public bool placed;
        public int[] markers = new int[0];
        public float fps, focal;
        // For drawing over this camera's picture
        public int[] size = new int[0];
        public List<CameraMark> marks = new List<CameraMark>();
        public List<CameraBox> boxes = new List<CameraBox>();
    }

    [Serializable]
    public sealed class CameraMark
    {
        public int id;
        public float[] uv = new float[0];
    }

    // An object's fitted box in a camera's picture
    [Serializable]
    public sealed class CameraBox
    {
        public string id = "";
        public float[] uv = new float[0];
    }

    // A marker the cameras read, placed on its own when its size is known
    [Serializable]
    public sealed class SeenMarker
    {
        public int id, cameras;
        public float size = -1f, size_seen = -1f, pixels, rms_px = -1f;
        public float[] p = new float[3];
        public float[] q = { 0f, 0f, 0f, 1f };
        public bool placed;
        public string @object = "", face = "";
        // The removed object whose sticker this is
        public string removed_of = "";

        public Vector3 Position => ObjectMarker.V(p);
        public Quaternion Rotation => q != null && q.Length >= 4 ? new Quaternion(q[0], q[1], q[2], q[3]) : Quaternion.identity;
    }

    [Serializable]
    public sealed class ObjectsMessage
    {
        public double t;
        public string status = "";
        public bool active, lease;
        public List<MarkerCameraState> cameras = new List<MarkerCameraState>();
        public List<TrackedObjectState> objects = new List<TrackedObjectState>();
        public List<SeenMarker> markers_seen = new List<SeenMarker>();
    }

    [Serializable]
    public sealed class CodeValue
    {
        public int id;
        public float mm, px;
    }

    // One marker's fit as the menu shows it
    [Serializable]
    public sealed class FitMarkerStatus
    {
        public int id;
        public string side = "", status = "", reason = "", words = "";
        public float mm = -1f, px, deg;
        public string[] cameras = new string[0];
    }

    // A marker the fit did not place, and why
    [Serializable]
    public sealed class FitUnplaced
    {
        public int id;
        public string why = "";
    }

    // The service's fit of an object's markers to where the cameras see them
    [Serializable]
    public sealed class FitResult
    {
        public bool ok;
        public string message = "";
        public int[] seen = new int[0], used = new int[0], relabelled = new int[0];
        public float worst_mm = -1f, worst_deg = -1f;
        public List<CodeValue> sizes_seen_mm = new List<CodeValue>();
        public List<CodeValue> pixels = new List<CodeValue>();
        public List<CodeValue> errors_mm = new List<CodeValue>();
        public List<FitUnplaced> unplaced = new List<FitUnplaced>();
        public List<FitMarkerStatus> status = new List<FitMarkerStatus>();
        public List<ObjectMarker> markers = new List<ObjectMarker>();
    }

    // One side of an object's print pages
    [Serializable]
    public sealed class PageSide
    {
        public string face = "", words = "", line = "";
        public int size_mm, count;
        public int[] codes = new int[0], pages = new int[0];
        public float[] room = new float[2], extent = new float[2], stickers_flat = new float[0], zones_flat = new float[0];
        public float phones_m = -1f, kinect_m = -1f;
        public bool phones_short;
        // The side's sheets as u0, v0, u1, v1 in its own frame
        public float[] sheets_flat = new float[0], sizes_mm = new float[0];
        public int[] tiles = new int[0], sheet_pages = new int[0], marker_pages = new int[0];
        public bool grips = RealObjectRegistry.GripsClear;
    }

    [Serializable]
    public sealed class PagesResult
    {
        public bool ok;
        public string message = "", folder = "", pdf = "";
        public string[] pngs = new string[0];
        public int pages;
        public List<PageSide> sides = new List<PageSide>();
        public List<ObjectMarker> markers = new List<ObjectMarker>();
        public int[] replaced = new int[0];
        public float[] size = new float[0];
        public List<ObjectMarker> registered = new List<ObjectMarker>();
        public string up = "", front = "";
        public bool turned, grips = RealObjectRegistry.GripsClear;
    }

    [Serializable]
    public sealed class SheetResult
    {
        public bool ok;
        public string message = "", pdf = "", png = "";
        public int pages;
    }

    // Reads the object marker service on its own thread, starts it and makes print files
    public static class ObjectService
    {
        static ObjectMarkerSettings settings;
        static Thread thread;
        static volatile bool running;
        static volatile ObjectsMessage latest;
        // The reading thread keeps only the answer's text
        static volatile string latestJson;
        static string parsedJson;
        static readonly object parseGate = new object();
        static double wantedUntil;
        static readonly object gate = new object();
        static volatile bool answering;
        static float startedAt = -100f;
        public const int FailuresDown = 3;
        public const int PollTimeoutMs = 3000;
        static volatile int failures;
        static volatile string lastFailure = "";
        static float loggedSilentAt = -100f;
        static bool limitSet;

        public static ObjectMarkerSettings Settings => settings ??= ObjectMarkerSettings.Load();
        public static ObjectsMessage Latest
        {
            get
            {
                if (preview != null) return preview;
                Parse();
                return latest;
            }
        }

        // Tests only
        static volatile ObjectsMessage preview;
        public static void Preview(ObjectsMessage msg) => preview = msg;

        static void Parse()
        {
            var json = latestJson;
            if (json == null || ReferenceEquals(json, parsedJson)) return;
            lock (parseGate)
            {
                if (ReferenceEquals(json, parsedJson)) return;
                parsedJson = json;
                ObjectsMessage msg = null;
                try { msg = JsonUtility.FromJson<ObjectsMessage>(json); }
                catch (Exception) { }
                if (msg == null) return;
                latest = msg;
                Remember(msg);
            }
        }
        public static bool Answering => preview != null || answering;
        public static string LastFailure => lastFailure;
        // Within 30 s of the trainer starting it itself
        public static bool StartedRecently => Time.unscaledTime - startedAt < 30f;
        public static DateTime LatestAt { get; private set; }

        // Keeps the reading going for the next few seconds
        public static void Want(float seconds = 3f)
        {
            _ = Settings;                       // read on the main thread
            lock (gate) wantedUntil = Math.Max(wantedUntil, NowSeconds + seconds);
            if (!limitSet)
            {
                limitSet = true;
                try
                {
                    if (Uri.TryCreate(Settings.service, UriKind.Absolute, out var u)) ServicePointManager.FindServicePoint(u).ConnectionLimit = 16;
                }
                catch (Exception) { }
            }
            if (!hooked)
            {
                hooked = true;
                Application.quitting += StopAndWait;
                AppDomain.CurrentDomain.DomainUnload += (_, __) => StopAndWait();
            }
            if (thread == null || !thread.IsAlive)
            {
                running = true;
                thread = new Thread(Run) { IsBackground = true, Name = "Object markers" };
                thread.Start();
            }
        }

        static double NowSeconds => (DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds;

        public static TrackedObjectState Find(string id)
        {
            Parse();
            var m = latest;
            if (m == null || m.objects == null) return null;
            foreach (var o in m.objects) if (o.id == id) return o;
            return null;
        }

        // A marker the cameras read in the last two seconds
        public static SeenMarker Seen(int id)
        {
            Parse();
            lock (seenGate)
                return seenAt.TryGetValue(id, out var e) && (DateTime.UtcNow - e.at).TotalSeconds < 2.0 ? e.marker : null;
        }

        // Every marker the cameras read in the last two seconds
        public static List<SeenMarker> SeenRecently()
        {
            Parse();
            var now = DateTime.UtcNow;
            lock (seenGate)
            {
                var list = new List<SeenMarker>();
                foreach (var e in seenAt.Values) if ((now - e.at).TotalSeconds < 2.0) list.Add(e.marker);
                return list;
            }
        }

        static readonly object seenGate = new object();
        static readonly Dictionary<int, (SeenMarker marker, DateTime at)> seenAt = new Dictionary<int, (SeenMarker, DateTime)>();

        static void Remember(ObjectsMessage msg)
        {
            if (msg?.markers_seen == null) return;
            var now = DateTime.UtcNow;
            lock (seenGate)
                foreach (var e in msg.markers_seen) seenAt[e.id] = (e, now);
        }

        // Watches the object's markers for a few seconds and fits them to where the cameras see them
        public static void Fit(string objectId, float seconds, Action<FitResult> done)
        {
            string service = Settings.service;
            Want(seconds + 5f);
            string secs = seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
            new Thread(() =>
            {
                FitResult r;
                try
                {
                    r = JsonUtility.FromJson<FitResult>(Post(service + "/fit?id=" + Uri.EscapeDataString(objectId) + "&seconds=" + secs, (int)(seconds * 1000f) + 15000));
                }
                catch (Exception e)
                {
                    r = new FitResult { ok = false, message = "The marker service does not answer: " + e.Message };
                }
                done?.Invoke(r ?? new FitResult { message = "No answer." });
            }) { IsBackground = true, Name = "Marker fit" }.Start();
        }

        static void Run()
        {
            while (running)
            {
                double now = NowSeconds;
                bool wanted;
                lock (gate) wanted = now < wantedUntil;
                if (!wanted)
                {
                    Thread.Sleep(200);
                    continue;
                }
                try
                {
                    string json = Get(Settings.service + "/objects", PollTimeoutMs);
                    if (!running) break;
                    if (!string.IsNullOrEmpty(json) && json.TrimStart().StartsWith("{"))
                    {
                        latestJson = json;
                        LatestAt = DateTime.UtcNow;
                    }
                    failures = 0;
                    answering = true;
                }
                catch (Exception e)
                {
                    lastFailure = e.Message;
                    failures = failures + 1;
                    if (failures >= FailuresDown) answering = false;
                    Thread.Sleep(500);
                }
                Thread.Sleep((int)(1000f / Mathf.Max(1f, Settings.polls_per_second)));
            }
        }

        public static void Stop() => running = false;

        static bool hooked;

        // Stops the reading and waits for its thread
        static void StopAndWait()
        {
            running = false;
            var t = thread;
            try
            {
                if (t != null && t.IsAlive && t != Thread.CurrentThread) t.Join(2000);
            }
            catch (Exception) { }
        }

        // Uses the given marker settings
        public static void UseSettings(ObjectMarkerSettings s)
        {
            settings = s;
            latest = null;
            latestJson = null;
            parsedJson = null;
            lock (seenGate) seenAt.Clear();
            answering = false;
            startedAt = -100f;
        }

        static string Get(string url, int timeoutMs)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Timeout = req.ReadWriteTimeout = timeoutMs;
            req.Proxy = null;
            using var resp = (HttpWebResponse)req.GetResponse();
            using var r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8);
            return r.ReadToEnd();
        }

        static string Post(string url, int timeoutMs)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "POST";
            req.ContentLength = 0;
            req.Timeout = req.ReadWriteTimeout = timeoutMs;
            req.Proxy = null;
            try
            {
                using var resp = (HttpWebResponse)req.GetResponse();
                using var r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8);
                return r.ReadToEnd();
            }
            catch (WebException e) when (e.Response is HttpWebResponse bad)
            {
                using var r = new StreamReader(bad.GetResponseStream(), Encoding.UTF8);
                return r.ReadToEnd();
            }
        }

        public static bool EnsureRunning()
        {
            if (answering) return true;
            if (!Settings.start_when_needed || Time.unscaledTime - startedAt < 20f) return false;
            if (Listening(Settings.service))
            {
                if (Time.unscaledTime - loggedSilentAt > 60f)
                {
                    loggedSilentAt = Time.unscaledTime;
                    Debug.LogWarning($"[XRE] Object marker service: it runs on {Settings.service} but did not answer ({(string.IsNullOrEmpty(lastFailure) ? "no answer yet" : lastFailure)}); not started again.");
                }
                return false;
            }
            startedAt = Time.unscaledTime;
            string py = ObjectMarkerSettings.Resolve(Settings.python), script = ObjectMarkerSettings.Resolve(Settings.script);
            if (!File.Exists(py) || !File.Exists(script))
            {
                Debug.LogWarning($"[XRE] Object marker service not started: {py} or {script} is missing.");
                return false;
            }
            try
            {
                string port = Uri.TryCreate(Settings.service, UriKind.Absolute, out var u) ? $" --port {u.Port}" : "";
                var psi = new ProcessStartInfo("cmd.exe", $"/c start \"Object markers\" /min \"{py}\" \"{script}\"{port}")
                {
                    UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(script),
                };
                Process.Start(psi);
                Debug.Log("[XRE] Object marker service started.");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] Object marker service not started: " + e.Message);
            }
            Want();
            return false;
        }

        // Whether something listens on the service's port on this computer
        public static bool Listening(string service)
        {
            try
            {
                if (!Uri.TryCreate(service, UriKind.Absolute, out var u)) return true;
                foreach (var ep in IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners())
                    if (ep.Port == u.Port) return true;
                return false;
            }
            catch (Exception)
            {
                return true;
            }
        }

        // The print file of an object, made by the running service or else by its command line
        public static void MakeSheet(string objectId, string paper, Action<SheetResult> done)
        {
            paper = string.IsNullOrEmpty(paper) ? Settings.paper : paper;
            string service = Settings.service;
            string py = ObjectMarkerSettings.Resolve(Settings.python), script = ObjectMarkerSettings.Resolve(Settings.script);
            string objects = ObjectStore.FilePath;
            new Thread(() =>
            {
                SheetResult r = null;
                try
                {
                    r = JsonUtility.FromJson<SheetResult>(Post($"{service}/sheet?id={Uri.EscapeDataString(objectId)}&paper={paper}", 15000));
                }
                catch (Exception) { }
                if (r == null || !r.ok) r = SheetByCommand(py, script, objects, objectId, paper);
                done?.Invoke(r);
            }) { IsBackground = true, Name = "Marker sheet" }.Start();
        }

        public static SheetResult SheetByCommand(string py, string script, string objects, string objectId, string paper)
        {
            try
            {
                var psi = new ProcessStartInfo(py, $"\"{script}\" sheet {objectId} --paper {paper} --objects \"{objects}\"")
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    WorkingDirectory = Path.GetDirectoryName(script),
                };
                using var p = Process.Start(psi);
                string output = p.StandardOutput.ReadToEnd();
                p.WaitForExit(30000);
                foreach (string line in output.Split('\n'))
                    if (line.StartsWith("RESULT ")) return JsonUtility.FromJson<SheetResult>(line.Substring(7).Trim());
                return new SheetResult { ok = false, message = "The print file could not be made." };
            }
            catch (Exception e)
            {
                return new SheetResult { ok = false, message = "The print file could not be made: " + e.Message };
            }
        }

        // An object's print pages made from its size
        public static void MakePages(string objectId, Action<PagesResult> done) => MakePages(objectId, "top", "front", RealObjectRegistry.GripsClear, done);

        public static string PagesQuery(string objectId, string up, string front, bool grips) =>
            $"id={Uri.EscapeDataString(objectId)}&up={Uri.EscapeDataString(up ?? "top")}&front={Uri.EscapeDataString(front ?? "front")}&grips={(grips ? "on" : "off")}";

        public static void MakePages(string objectId, string up, string front, bool grips, Action<PagesResult> done)
        {
            string service = Settings.service;
            string py = ObjectMarkerSettings.Resolve(Settings.python), script = ObjectMarkerSettings.Resolve(Settings.script);
            string objects = ObjectStore.FilePath;
            new Thread(() =>
            {
                PagesResult r = null;
                try
                {
                    r = JsonUtility.FromJson<PagesResult>(Post($"{service}/pages?{PagesQuery(objectId, up, front, grips)}", 30000));
                }
                catch (Exception) { }
                if (r == null || (!r.ok && string.IsNullOrEmpty(r.message))) r = PagesByCommand(py, script, objects, objectId, up, front, grips);
                done?.Invoke(r);
            }) { IsBackground = true, Name = "Print pages" }.Start();
        }

        public static PagesResult PagesByCommand(string py, string script, string objects, string objectId,
            string up = "top", string front = "front", bool grips = RealObjectRegistry.GripsClear)
        {
            try
            {
                var psi = new ProcessStartInfo(py, $"\"{script}\" pages {objectId} --objects \"{objects}\" --up {up ?? "top"} --front {front ?? "front"} --grips {(grips ? "on" : "off")}")
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    WorkingDirectory = Path.GetDirectoryName(script),
                };
                using var p = Process.Start(psi);
                string output = p.StandardOutput.ReadToEnd();
                p.WaitForExit(60000);
                foreach (string line in output.Split('\n'))
                    if (line.StartsWith("RESULT ")) return JsonUtility.FromJson<PagesResult>(line.Substring(7).Trim());
                return new PagesResult { ok = false, message = "The pages could not be made." };
            }
            catch (Exception e)
            {
                return new PagesResult { ok = false, message = "The pages could not be made: " + e.Message };
            }
        }

        // Opens a folder in Explorer, or a file in its program
        public static bool Open(string path)
        {
            if (string.IsNullOrEmpty(path) || !(Directory.Exists(path) || File.Exists(path))) return false;
            if (Application.isBatchMode) return true;
            try
            {
                if (Directory.Exists(path)) Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
                else Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] Not opened: " + e.Message);
                return false;
            }
        }

        public static void Reload()
        {
            string service = Settings.service;
            new Thread(() => { try { Post(service + "/reload", 2000); } catch (Exception) { } }) { IsBackground = true }.Start();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            lock (seenGate) seenAt.Clear();
            running = false;
            thread = null;
            latest = null;
            latestJson = null;
            parsedJson = null;
            settings = null;
            answering = false;
            wantedUntil = 0;
            startedAt = -100f;
        }
    }
}
