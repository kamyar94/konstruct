using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using UnityEngine;

namespace XRE.GroupProject
{
    // The trainer's voice, from 05_Data/Settings/speech.json
    [Serializable]
    public sealed class SpeechSettings
    {
        public string engine = "kokoro";
        public string url = "http://127.0.0.1:8456";
        public string voice = "af_heart";
        public float speed = 0.85f;                // slower than Kokoro's own pace
        public int wait_ms = 1500;
        public int backup_after_ms = 400;
        public string cache = "D:/Caches/ITE_Quest3/speech";

        // Tests point this at their own file
        public static string OverridePath;

        public static string DefaultPath =>
            OverridePath ?? Path.Combine(ProjectPaths.Data, "Settings", "speech.json");

        public bool UseKokoro => string.Equals(engine, "kokoro", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(url);

        public string VoiceName
        {
            get
            {
                string v = string.IsNullOrWhiteSpace(voice) ? "af_heart" : voice.Trim();
                int cut = v.IndexOf('_');
                if (cut >= 0 && cut < v.Length - 1) v = v.Substring(cut + 1);
                return char.ToUpperInvariant(v[0]) + v.Substring(1).Replace('_', ' ');
            }
        }

        public static SpeechSettings Load(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    var s = JsonUtility.FromJson<SpeechSettings>(File.ReadAllText(path));
                    if (s != null)
                    {
                        if (string.IsNullOrWhiteSpace(s.voice)) s.voice = "af_heart";
                        if (s.speed <= 0.1f || s.speed > 3f) s.speed = 0.85f;
                        return s;
                    }
                }
            }
            catch (Exception) { }
            return new SpeechSettings();
        }
    }

    // Talks to the Kokoro speech service
    public sealed class KokoroClient
    {
        public enum Health { Unknown, Up, Down }

        readonly string url;
        volatile Health health = Health.Unknown;
        volatile bool running;
        Thread thread;

        public KokoroClient(string url)
        {
            this.url = (url ?? "").TrimEnd('/');
            try { ServicePointManager.FindServicePoint(new Uri(this.url)).ConnectionLimit = 8; }
            catch (Exception) { }
        }

        public Health State => health;
        public string Url => url;

        public void StartHealthChecks(float seconds = 5f)
        {
            if (running) return;
            running = true;
            thread = new Thread(() =>
            {
                while (running)
                {
                    health = Get(url + "/health", 1500, out string body) && body.Contains("healthy") ? Health.Up : Health.Down;
                    for (int i = 0; i < seconds * 10 && running; i++) Thread.Sleep(100);
                }
            }) { IsBackground = true, Name = "Kokoro health" };
            thread.Start();
        }

        public void Stop() => running = false;

        public void MarkDown() => health = Health.Down;

        public static string RequestBody(string text, string voice, float speed) =>
            "{\"model\":\"kokoro\",\"input\":" + Quote(text) + ",\"voice\":" + Quote(voice) +
            ",\"response_format\":\"wav\",\"speed\":" + speed.ToString("0.0##", CultureInfo.InvariantCulture) + "}";

        static string Quote(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s ?? "")
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }

        // The spoken text as WAV bytes
        public byte[] Synthesize(string text, string voice, float speed, int timeoutMs = 8000)
        {
            try
            {
                var request = (HttpWebRequest)WebRequest.Create(url + "/v1/audio/speech");
                request.Method = "POST";
                request.ContentType = "application/json";
                request.Timeout = timeoutMs;
                request.ReadWriteTimeout = timeoutMs;
                request.Proxy = null;
                request.ServicePoint.Expect100Continue = false;
                byte[] body = Encoding.UTF8.GetBytes(RequestBody(text, voice, speed));
                request.ContentLength = body.Length;
                using (var s = request.GetRequestStream()) s.Write(body, 0, body.Length);
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var stream = response.GetResponseStream())
                using (var copy = new MemoryStream())
                {
                    stream.CopyTo(copy);
                    var wav = copy.ToArray();
                    bool ok = response.StatusCode == HttpStatusCode.OK && wav.Length > 44 && wav[0] == 'R' && wav[8] == 'W';
                    if (ok) health = Health.Up;
                    return ok ? wav : null;
                }
            }
            catch (Exception)
            {
                health = Health.Down;
                return null;
            }
        }

        static bool Get(string address, int timeoutMs, out string body)
        {
            body = "";
            try
            {
                var request = (HttpWebRequest)WebRequest.Create(address);
                request.Timeout = timeoutMs;
                request.ReadWriteTimeout = timeoutMs;
                request.Proxy = null;
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream()))
                {
                    body = reader.ReadToEnd();
                    return response.StatusCode == HttpStatusCode.OK;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
