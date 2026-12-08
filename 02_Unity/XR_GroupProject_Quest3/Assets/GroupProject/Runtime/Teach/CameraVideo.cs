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
    // The cameras' videos of a teaching step
    public static class CameraVideo
    {
        public const int TimeoutMs = 2000;

        public static double UnixNow => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;

        // A step's recording on the camera service
        public static string RecordingId(string tutorialId, int step) => $"{Clean(string.IsNullOrWhiteSpace(tutorialId) ? "lesson" : tutorialId)}_step{step + 1:00}";

        public static string Clean(string s)
        {
            var b = new StringBuilder();
            foreach (char c in s ?? "") b.Append(char.IsLetterOrDigit(c) && c < 128 || c == '-' || c == '_' ? c : '_');
            return b.ToString();
        }

        public static void Start(string tutorialId, int step, string label)
        {
            string asked = RecordingId(tutorialId, step);
            lock (gate) used.Remove(asked);
            Send($"/record/start?tutorial={Uri.EscapeDataString(Clean(tutorialId))}&step={step + 1}&by=trainer&label={Uri.EscapeDataString(label ?? "")}",
                answer => Answered(asked, answer));
        }

        static readonly Dictionary<string, string> used = new Dictionary<string, string>();
        static readonly object gate = new object();

        // The take its last start actually used
        public static string UsedId(string asked)
        {
            if (string.IsNullOrEmpty(asked)) return asked ?? "";
            lock (gate) return used.TryGetValue(asked, out var id) ? id : asked;
        }

        // The answer to a start or a stop
        public static void Answered(string asked, string answer, bool overwrite = true)
        {
            if (!(MiniJson.Parse(answer ?? "") is Dictionary<string, object> d) || !d.TryGetValue("id", out var v) || !(v is string id) || id.Length == 0) return;
            string key = d.TryGetValue("asked_id", out var a) && a is string ask && ask.Length > 0 ? ask : asked;
            if (key == Clean(id)) return;
            lock (gate)
            {
                if (overwrite || !used.ContainsKey(key)) used[key] = Clean(id);
            }
        }

        // A take thrown away
        public static void Forget(string asked)
        {
            if (string.IsNullOrEmpty(asked)) return;
            lock (gate) used.Remove(asked);
        }

        public static void Stop(string id, double stepStart, double stepEnd) =>
            Send($"/record/stop?id={Uri.EscapeDataString(Clean(id))}&step_start={stepStart.ToString("0.000", CultureInfo.InvariantCulture)}&step_end={stepEnd.ToString("0.000", CultureInfo.InvariantCulture)}",
                answer => Answered(id, answer, false));

        // A take thrown away
        public static void Discard(string id) => Send($"/record/discard?id={Uri.EscapeDataString(Clean(id))}");

        // For the tests
        public static Action<string> Sent;
        public static Func<string, string> Reply;

        static void Send(string path, Action<string> answered = null)
        {
            if (string.IsNullOrEmpty(path) || path.Contains("id=&") || path.EndsWith("id=") || path.Contains("tutorial=&")) return;
            if (Sent != null)
            {
                Sent(path);
                if (Reply != null) answered?.Invoke(Reply(path));
                return;
            }
            if (Application.isBatchMode || !TrackingHub.AllowProcesses) return;
            string cameras = TrackingHub.Instance != null && TrackingHub.Instance.Settings != null ? TrackingHub.Instance.Settings.cameras : "http://127.0.0.1:8444";
            string url = TrackingSettings.Join(cameras, path);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    var request = (HttpWebRequest)WebRequest.Create(url);
                    request.Method = "POST";
                    request.Timeout = TimeoutMs;
                    request.ReadWriteTimeout = TimeoutMs;
                    request.Proxy = null;
                    request.ContentLength = 0;
                    using (var response = (HttpWebResponse)request.GetResponse())
                    using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                    {
                        string body = reader.ReadToEnd();
                        answered?.Invoke(body);
                    }
                }
                catch (Exception)
                {
                }
            });
        }
    }
}
