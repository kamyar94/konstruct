using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace XRE.GroupProject.Quest3
{
    // The Quest set's link files and tools
    public static class LinkFiles
    {
        public static string Calibration => Path.Combine(ProjectPaths.Data, "Calibration");
        public static string LinkFile => Path.Combine(Calibration, "quest_to_board.json");
        public static string AnchorsFile => Path.Combine(Calibration, "quest_anchors.json");
        public static string AnchorsSeenFile => Path.Combine(Calibration, "quest_anchors_seen.json");
        public static string PressFolder => Path.Combine(Calibration, "HeadsetPress");
        public static string Tools => Path.Combine(ProjectPaths.Root, "03_Tools", "HeadsetCamera");
        public static string BoardRead => Path.Combine(Tools, "quest_board_read.py");
        public static string LinkFit => Path.Combine(Tools, "quest_link_fit.py");
        public static string Python => ObjectMarkerSettings.Resolve(ObjectService.Settings.python);

        static readonly CultureInfo C = CultureInfo.InvariantCulture;

        public static string Num(double v) => double.IsNaN(v) || double.IsInfinity(v) ? "null" : v.ToString("R", C);
        public static string Arr(params double[] v)
        {
            var sb = new StringBuilder("[");
            for (int i = 0; i < v.Length; i++) sb.Append(i == 0 ? "" : ",").Append(Num(v[i]));
            return sb.Append(']').ToString();
        }
        public static string Str(string s) => "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ") + "\"";
        public static string Rows(double[] r) => $"[{Arr(r[0], r[1], r[2])},{Arr(r[3], r[4], r[5])},{Arr(r[6], r[7], r[8])}]";

        public const int ReplaceTries = 20;
        public const int ReplaceWaitMs = 100;

        // Writes the file whole
        public static void WriteAtomically(string path, string text, int tries = ReplaceTries)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, text);
            for (int k = 0; ; k++)
            {
                try
                {
                    if (File.Exists(path)) File.Replace(tmp, path, null);
                    else File.Move(tmp, path);
                    return;
                }
                catch (Exception e) when ((e is UnauthorizedAccessException || e is IOException) && k < tries - 1)
                {
                    Thread.Sleep(ReplaceWaitMs);
                }
            }
        }

        static readonly object saveGate = new object();
        static long saveIssued, saveWritten;

        // The link file's content for a link into the board room
        public static string LinkJson(Rigid roomLink, string by, double rmsM, string space, string at = null)
        {
            var link = AnchorRules.BoardRoom.Inverse() * roomLink;
            return "{\n \"axes\": \"right-handed\",\n \"to\": \"board\",\n \"R\": " + Rows(link.R) + ",\n \"t\": " + Arr(link.T) +
                ",\n \"at\": " + Str(at ?? DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", C)) + ",\n \"by\": " + Str(by) +
                ",\n \"rms_m\": " + Num(rmsM) + ",\n \"space\": " + Str(space) + "\n}\n";
        }

        // The link file as a HeadsetLinkStatus link into the board room
        public static bool ReadLink(string path, out HeadsetLinkStatus.Link link)
        {
            link = default;
            try
            {
                if (!File.Exists(path) || !(MiniJson.Parse(File.ReadAllText(path)) is Dictionary<string, object> d)) return false;
                if (!(d.TryGetValue("axes", out var axes) && axes as string == "right-handed")) return false;
                if (!(d.TryGetValue("to", out var toBoard) && toBoard as string == "board")) return false;
                if (!(d.TryGetValue("R", out var ro) && ro is List<object> rows && rows.Count == 3)) return false;
                var r = new float[9];
                for (int i = 0; i < 3; i++)
                {
                    if (!(rows[i] is List<object> row) || row.Count != 3) return false;
                    for (int j = 0; j < 3; j++) r[i * 3 + j] = Convert.ToSingle(row[j], C);
                }
                if (!(d.TryGetValue("t", out var to) && to is List<object> t && t.Count == 3)) return false;
                var room = AnchorRules.BoardRoom * Rigid.From(r, new Vector3(Convert.ToSingle(t[0], C), Convert.ToSingle(t[1], C), Convert.ToSingle(t[2], C)));
                link = new HeadsetLinkStatus.Link
                {
                    R = room.RowsF(),
                    T = room.TF,
                    At = d.TryGetValue("at", out var at) ? at as string ?? "" : "",
                    By = d.TryGetValue("by", out var by) ? by as string ?? "" : "",
                    RmsM = d.TryGetValue("rms_m", out var rms) && rms is double rv ? (float)rv : -1f,
                    Space = d.TryGetValue("space", out var sp) ? sp as string ?? "" : "",
                };
                return link.Valid;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static Rigid ToRigid(HeadsetLinkStatus.Link l) => Rigid.From(l.R, l.T);

        public static HeadsetLinkStatus.Link FromRigid(Rigid r, string by, double rmsM, string space, string at = null) => new HeadsetLinkStatus.Link
        {
            R = r.RowsF(), T = r.TF, By = by, RmsM = double.IsNaN(rmsM) ? -1f : (float)rmsM, Space = space,
            At = at ?? DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", C),
        };

        // Saves a link made in Unity to the link file and its log, and hands it to HeadsetLinkStatus
        public static void SaveLink(Rigid link, string by, double rmsM, string space)
        {
            string at = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", C);
            string file = LinkFile, log = Path.Combine(Calibration, "quest_link_log.jsonl");   // main-thread paths
            string json = LinkJson(link, by, rmsM, space, at);
            long seq = Interlocked.Increment(ref saveIssued);
            HeadsetLinkStatus.SetLink(FromRigid(link, by, rmsM, space, at));
            new Thread(() =>
            {
                lock (saveGate)
                {
                    if (seq < saveWritten) return;
                    try
                    {
                        WriteAtomically(file, json);
                        saveWritten = seq;
                        File.AppendAllText(log, json.Replace("\n", "") + "\n");
                    }
                    catch (Exception e)
                    {
                        string why = e.Message;
                        LinkMainThread.Post(() => Debug.LogWarning("[XRE] The headset's link could not be saved: " + why));
                    }
                }
            }) { IsBackground = true, Name = "Quest link save" }.Start();
        }

        public static void RunTool(string script, string args, Action<Dictionary<string, object>, string> done)
        {
            string py = Python;
            new Thread(() =>
            {
                Dictionary<string, object> result = null;
                string text = "";
                try
                {
                    var psi = new ProcessStartInfo(py, $"\"{script}\" {args}")
                    {
                        UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                        WorkingDirectory = Path.GetDirectoryName(script),
                    };
                    using (var p = Process.Start(psi))
                    {
                        string output = p.StandardOutput.ReadToEnd();
                        text = p.StandardError.ReadToEnd();
                        p.WaitForExit(60000);
                        foreach (var line in output.Split('\n'))
                            if (line.StartsWith("RESULT ")) result = MiniJson.Parse(line.Substring(7).Trim()) as Dictionary<string, object>;
                    }
                }
                catch (Exception e)
                {
                    text = e.Message;
                }
                LinkMainThread.Post(() => done(result, text));
            }) { IsBackground = true, Name = "Quest link tool" }.Start();
        }

        public static double D(Dictionary<string, object> d, string key, double fallback = double.NaN) =>
            d != null && d.TryGetValue(key, out var v) && v is double x ? x : fallback;

        public static string S(Dictionary<string, object> d, string key) => d != null && d.TryGetValue(key, out var v) ? v as string ?? "" : "";

        public static bool B(Dictionary<string, object> d, string key) => d != null && d.TryGetValue(key, out var v) && v is bool b && b;

        public static double[] Vec(object o)
        {
            if (!(o is List<object> l) || l.Count != 3) return null;
            var v = new double[3];
            for (int i = 0; i < 3; i++)
            {
                if (!(l[i] is double x)) return null;
                v[i] = x;
            }
            return v;
        }

        public static double[] RowsOf(object o)
        {
            if (!(o is List<object> l) || l.Count != 3) return null;
            var r = new double[9];
            for (int i = 0; i < 3; i++)
            {
                var row = Vec(l[i]);
                if (row == null) return null;
                for (int j = 0; j < 3; j++) r[i * 3 + j] = row[j];
            }
            return r;
        }
    }

    // Work handed back to Unity's main thread
    public static class LinkMainThread
    {
        static readonly ConcurrentQueue<Action> queue = new ConcurrentQueue<Action>();

        public static void Post(Action a) => queue.Enqueue(a);

        // Called each frame by QuestRoomLink
        public static void Pump()
        {
            for (int i = 0; i < 64 && queue.TryDequeue(out var a); i++)
            {
                try { a(); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }
    }

    // Keeps one quest_board_read.py process running and exchanges one JSON line per request
    public sealed class LinkReader : IDisposable
    {
        Process process;
        Thread readThread;
        int nextId;
        readonly Dictionary<int, Action<Dictionary<string, object>>> waiting = new Dictionary<int, Action<Dictionary<string, object>>>();
        readonly object gate = new object();
        double startedAt = double.NegativeInfinity;

        public bool Running { get { lock (gate) return process != null && !process.HasExited; } }
        public int Waiting { get { lock (gate) return waiting.Count; } }

        public bool Ask(string members, Action<Dictionary<string, object>> answer)
        {
            if (!EnsureStarted()) return false;
            int id;
            lock (gate)
            {
                id = ++nextId;
                waiting[id] = answer;
            }
            try
            {
                process.StandardInput.WriteLine("{" + members + ",\"id\":" + id + "}");
                process.StandardInput.Flush();
                return true;
            }
            catch (Exception)
            {
                lock (gate) waiting.Remove(id);
                Stop();
                return false;
            }
        }

        bool EnsureStarted()
        {
            if (Running) return true;
            double now = Time.realtimeSinceStartupAsDouble;
            if (now - startedAt < 5.0) return false;              // at most one start every 5 s
            startedAt = now;
            try
            {
                var psi = new ProcessStartInfo(LinkFiles.Python, $"-u \"{LinkFiles.BoardRead}\" serve")
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true,
                    RedirectStandardError = true, WorkingDirectory = LinkFiles.Tools,
                };
                var p = Process.Start(psi);
                p.ErrorDataReceived += (_, e) => { };
                p.BeginErrorReadLine();
                lock (gate) process = p;
                readThread = new Thread(() => ReadLoop(p)) { IsBackground = true, Name = "Quest board reader" };
                readThread.Start();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] The headset camera's reader did not start: " + e.Message);
                return false;
            }
        }

        void ReadLoop(Process p)
        {
            try
            {
                string line;
                while ((line = p.StandardOutput.ReadLine()) != null)
                {
                    if (!(MiniJson.Parse(line) is Dictionary<string, object> d)) continue;
                    int id = d.TryGetValue("id", out var v) && v is double x ? (int)x : -1;
                    Action<Dictionary<string, object>> a = null;
                    lock (gate)
                        if (waiting.TryGetValue(id, out a)) waiting.Remove(id);
                    if (a != null) LinkMainThread.Post(() => a(d));
                }
            }
            catch (Exception) { }
            List<Action<Dictionary<string, object>>> orphans;
            lock (gate)
            {
                orphans = new List<Action<Dictionary<string, object>>>(waiting.Values);
                waiting.Clear();
            }
            foreach (var a in orphans) LinkMainThread.Post(() => a(null));
        }

        public void Stop()
        {
            Process p;
            lock (gate)
            {
                p = process;
                process = null;
            }
            if (p == null) return;
            try
            {
                if (!p.HasExited)
                {
                    try { p.StandardInput.WriteLine("{\"cmd\":\"quit\"}"); p.StandardInput.Flush(); } catch (Exception) { }
                    if (!p.WaitForExit(500)) p.Kill();
                }
            }
            catch (Exception) { }
            p.Dispose();
        }

        public void Dispose() => Stop();
    }
}
