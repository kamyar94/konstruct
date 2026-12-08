using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;

namespace XRE.GroupProject
{
    // Reads text aloud
    [RequireComponent(typeof(AudioSource))]
    public sealed class Narrator : MonoBehaviour
    {
        const string VoiceKey = "xre_voice";
        public const string KokoroEngine = "Kokoro", WindowsEngine = "Windows voice";
        static Narrator instance;
        AudioSource source;
        int request;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly HashSet<string> rendering = new HashSet<string>();
        readonly SpeechPolicy policy = new SpeechPolicy();
        TrainingFlowManager flow;
        bool flowLooked;
        int readingId = -1, loadingId = -1;
        static bool quietPage;
        SpeechSettings settings = new SpeechSettings();
        KokoroClient kokoro;
        string cacheDir;

        public static bool Speaking => instance != null && instance.source != null && instance.source.isPlaying;

        public static string LastEngine { get; private set; } = "";
        public static int LinesSaid { get; private set; }
        public static SpeechSettings Settings => instance != null ? instance.settings : null;
        public static KokoroClient Kokoro => instance != null ? instance.kokoro : null;

        // True only while the person's own Read aloud plays
        public static bool Reading => instance != null && instance.IsReading;

        bool IsReading => readingId >= 0 && readingId == request && (source.isPlaying || loadingId == request);

        public static bool QuietPage => quietPage;

        // What automatic speech held back last, and why
        public static string LastHeldBack => instance != null ? instance.policy.LastHeldBack : "";

        public static bool VoiceOn
        {
            get => PlayerPrefs.GetInt(VoiceKey, 1) == 1;
            set { PlayerPrefs.SetInt(VoiceKey, value ? 1 : 0); if (!value && instance != null) instance.Stop(); }
        }

        public static bool GuideOff
        {
            get => guideOff;
            set
            {
                if (value && !guideOff && instance != null && !instance.IsReading) instance.Stop();
                guideOff = value;
            }
        }

        static bool guideOff;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ForgetGuideSwitch() => guideOff = false;

        // Automatic speech
        public static void Say(string text, bool interrupt = false)
        {
            if (instance == null || !VoiceOn || guideOff) return;
            if (!interrupt && (instance.source.isPlaying || instance.sequence)) return;
            if (!instance.policy.Allow(Plain(text), instance.Context(), Time.unscaledTime, SpatialTyping.Busy, quietPage)) return;
            instance.Speak(text);
        }

        public static void Announce(string text)
        {
            if (instance == null) return;
            instance.Stop();
            instance.Speak(text);
        }

        public static void PageChanged(bool quiet)
        {
            quietPage = quiet;
            if (instance != null) instance.Stop();
        }

        // The moment a phrase belongs to
        string Context()
        {
            if (!flowLooked)
            {
                flowLooked = true;
                flow = FindFirstObjectByType<TrainingFlowManager>();
            }
            return flow == null ? "" : $"{flow.Mode}|{flow.TaskIndex}|{flow.Step}|{flow.Trial}";
        }

        void Update()
        {
            if (!flowLooked) Context();
            if (flow != null && flow.State == TrainingState.Menu) policy.Forget();
        }

        public static void Prepare(IEnumerable<string> phrases)
        {
            var pieces = new List<string>();
            foreach (var p in phrases) pieces.AddRange(SpeechLines.Split(Plain(p)));
            if (instance != null) instance.StartCoroutine(instance.PrepareRoutine(pieces));
        }

        void Awake()
        {
            instance = this;
            flowLooked = false;
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            settings = SpeechSettings.Load(SpeechSettings.DefaultPath);
            cacheDir = CacheFolder(settings.cache);
            if (settings.UseKokoro)
            {
                kokoro = new KokoroClient(settings.url);
                kokoro.StartHealthChecks();
            }
        }

        void OnDestroy()
        {
            kokoro?.Stop();
            if (instance == this) instance = null;
        }

        // The folder for spoken lines
        static string CacheFolder(string wanted)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(wanted))
                {
                    Directory.CreateDirectory(wanted);
                    return wanted;
                }
            }
            catch (Exception) { }
            string dir = Path.Combine(Application.temporaryCachePath, "speech");
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static void SilenceForTyping()
        {
            if (instance != null && instance.source.isPlaying) instance.Stop();
        }

        // Read aloud
        public static void Toggle(string text)
        {
            if (instance == null) return;
            if (instance.IsReading)
            {
                instance.Stop();
                return;
            }
            int before = instance.request;
            instance.Speak(text);
            if (instance.request != before) instance.readingId = instance.request;
        }

        public void Stop()
        {
            request++;
            sequence = false;
            afterSentence = null;
            if (source != null && source.isPlaying) lastLineEnd = Time.unscaledTime;
            readingId = -1;
            if (source != null) source.Stop();
        }

        bool KokoroUsable => kokoro != null && kokoro.State != KokoroClient.Health.Down;

        bool KokoroCached(string plain) => kokoro != null && File.Exists(Path.Combine(cacheDir, KokoroKey(plain) + ".wav"));

        bool sequence;
        string afterSentence;
        float lastLineEnd = -10f;

        // Every line
        public void Speak(string text) => SpeakLine(SpeechLines.Split(Plain(text)), false);

        void SpeakLine(List<string> sentences, bool titleFirst)
        {
            if (sentences.Count == 0) return;
            if (source.isPlaying)
            {
                source.Stop();
                lastLineEnd = Time.unscaledTime;
            }
            afterSentence = null;
            StartCoroutine(SpeakPieces(sentences, ++request, titleFirst));
        }

        // A step
        public static void SayStep(string title, string description)
        {
            if (instance == null || !VoiceOn || guideOff) return;
            string line = string.IsNullOrWhiteSpace(description) ? title : title + ". " + description;
            if (!instance.policy.Allow(Plain(line), instance.Context(), Time.unscaledTime, SpatialTyping.Busy, quietPage)) return;
            var sentences = SpeechLines.Split(Plain(title));
            bool titled = sentences.Count == 1;
            sentences.AddRange(SpeechLines.Split(Plain(description)));
            instance.SpeakLine(sentences, titled);
        }

        // A correction during a try
        public static void SayAfterSentence(string text, bool policy = true)
        {
            if (instance == null || !VoiceOn || guideOff) return;
            if (policy && !instance.policy.Allow(Plain(text), instance.Context(), Time.unscaledTime, SpatialTyping.Busy, quietPage)) return;
            if (instance.sequence) instance.afterSentence = text;
            else instance.Speak(text);
        }

        void SpeakNow(string plain)
        {
            int id = ++request;
            if (kokoro != null && clips.TryGetValue(KokoroKey(plain), out var natural)) { Play(natural, KokoroEngine); return; }
            if (!KokoroUsable && !KokoroCached(plain) && clips.TryGetValue(WindowsKey(plain), out var windows)) { Play(windows, WindowsEngine); return; }
            StartCoroutine(SpeakRoutine(plain, id));
        }

        // A line's sentences one after another
        IEnumerator SpeakPieces(List<string> pieces, int id, bool titleFirst)
        {
            sequence = true;
            while (id == request && Time.unscaledTime < lastLineEnd + SpeechLines.LinePauseSeconds) yield return null;
            for (int i = 0; i < pieces.Count && id == request; i++)
            {
                string piece = pieces[i];
                if (kokoro != null && clips.TryGetValue(KokoroKey(piece), out var natural)) Play(natural, KokoroEngine);
                else if (!KokoroUsable && !KokoroCached(piece) && clips.TryGetValue(WindowsKey(piece), out var windows)) Play(windows, WindowsEngine);
                else yield return SpeakRoutine(piece, id);
                while (id == request && source.isPlaying) yield return null;
                if (afterSentence != null || i == pieces.Count - 1) break;
                float until = Time.unscaledTime + (i == 0 && titleFirst ? SpeechLines.TitlePauseSeconds : SpeechLines.SentencePauseSeconds);
                while (id == request && afterSentence == null && Time.unscaledTime < until) yield return null;
            }
            if (id != request) yield break;
            sequence = false;
            lastLineEnd = Time.unscaledTime;
            if (afterSentence != null)
            {
                string next = afterSentence;
                afterSentence = null;
                SpeakLine(SpeechLines.Split(Plain(next)), false);
            }
        }

        public static string Plain(string text) => Regex.Replace(Regex.Replace(text ?? "", "<[^>]+>", ""), @"\s+", " ").Trim();

        void Play(AudioClip clip, string engine)
        {
            source.Stop();
            source.clip = clip;
            source.Play();
            LastEngine = engine;
            LinesSaid++;
        }

        // Kokoro first
        IEnumerator SpeakRoutine(string text, int id)
        {
            loadingId = id;
            AudioClip natural = null, windows = null;
            bool naturalDone = !KokoroUsable && !KokoroCached(text), windowsStarted = false, windowsDone = false;
            if (!naturalDone) StartCoroutine(LoadKokoro(text, c => { natural = c; naturalDone = true; }));
            float start = Time.unscaledTime, wait = settings.wait_ms / 1000f, backup = settings.backup_after_ms / 1000f;
            while (id == request)
            {
                float waited = Time.unscaledTime - start;
                if (!windowsStarted && (naturalDone || waited >= backup))
                {
                    windowsStarted = true;
                    if (natural == null) StartCoroutine(LoadWindows(text, c => { windows = c; windowsDone = true; }));
                }
                var pick = Pick(natural != null, naturalDone, windows != null, windowsDone, waited, wait);
                if (pick == Choice.Kokoro) { Play(natural, KokoroEngine); break; }
                if (pick == Choice.Windows) { Play(windows, WindowsEngine); break; }
                if (pick == Choice.Nothing) break;
                yield return null;
            }
            if (loadingId == id) loadingId = -1;
        }

        public enum Choice { Wait, Kokoro, Windows, Nothing }

        public static Choice Pick(bool naturalReady, bool naturalDone, bool windowsReady, bool windowsDone, float waited, float wait)
        {
            if (naturalReady) return Choice.Kokoro;
            if (windowsReady && (naturalDone || waited >= wait)) return Choice.Windows;
            if (naturalDone && windowsDone) return Choice.Nothing;
            return Choice.Wait;
        }

        IEnumerator PrepareRoutine(List<string> phrases)
        {
            foreach (var phrase in phrases)
            {
                string plain = Plain(phrase);
                if (plain.Length == 0) continue;
                if (KokoroUsable || KokoroCached(plain))
                {
                    if (!clips.ContainsKey(KokoroKey(plain))) yield return LoadKokoro(plain, null);
                }
                else if (!clips.ContainsKey(WindowsKey(plain))) yield return LoadWindows(plain, null);
            }
        }

        // Kokoro's line
        IEnumerator LoadKokoro(string text, Action<AudioClip> done)
        {
            string key = KokoroKey(text);
            while (rendering.Contains(key)) yield return null;
            if (clips.TryGetValue(key, out var known)) { done?.Invoke(known); yield break; }
            string wav = Path.Combine(cacheDir, key + ".wav"), part = Path.Combine(cacheDir, key + ".part.wav");
            rendering.Add(key);
            try
            {
                if (!File.Exists(wav))
                {
                    if (kokoro == null) { done?.Invoke(null); yield break; }
                    var client = kokoro;
                    string voice = settings.voice;
                    float speed = settings.speed;
                    var job = Task.Run(() =>
                    {
                        var bytes = client.Synthesize(text, voice, speed);
                        if (bytes == null) return false;
                        File.WriteAllBytes(part, bytes);
                        return Rename(part, wav);
                    });
                    while (!job.IsCompleted) yield return null;
                    if (job.IsFaulted || !job.Result) { done?.Invoke(null); yield break; }
                }
                AudioClip clip = null;
                try { clip = LoadWav(File.ReadAllBytes(wav), "speech"); }
                catch (IOException) { }
                if (clip != null) clips[key] = clip;
                done?.Invoke(clip);
            }
            finally
            {
                rendering.Remove(key);
            }
        }

        // The Windows voice's line
        IEnumerator LoadWindows(string text, Action<AudioClip> done)
        {
            string key = WindowsKey(text);
            while (rendering.Contains(key)) yield return null;
            if (clips.TryGetValue(key, out var known)) { done?.Invoke(known); yield break; }
            string txt = Path.Combine(cacheDir, key + ".txt"), wav = Path.Combine(cacheDir, key + ".wav"), part = Path.Combine(cacheDir, key + ".part.wav");
            rendering.Add(key);
            try
            {
                if (!File.Exists(wav))
                {
                    File.WriteAllText(txt, text);
                    var job = Task.Run(() => Render(txt, part) && Rename(part, wav));
                    while (!job.IsCompleted) yield return null;
                    if (!job.Result) { done?.Invoke(null); yield break; }
                }
                AudioClip clip = null;
                try { clip = LoadWav(File.ReadAllBytes(wav), "speech"); }
                catch (IOException) { }
                if (clip != null) clips[key] = clip;
                done?.Invoke(clip);
            }
            finally
            {
                rendering.Remove(key);
            }
        }

        static bool Rename(string from, string to)
        {
            try
            {
                if (!File.Exists(from)) return false;
                if (File.Exists(to)) File.Delete(from);
                else File.Move(from, to);
                return true;
            }
            catch (IOException)
            {
                return File.Exists(to);
            }
        }

        // Stable file names
        string KokoroKey(string text) => KokoroKey(settings.voice, settings.speed, text);

        public static string KokoroKey(string voice, float speed, string text) =>
            "kokoro_" + Hash(voice + "|" + speed.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "|" + text);

        static string WindowsKey(string text) => "say_" + Hash(text);

        static string Hash(string text)
        {
            ulong h = 14695981039346656037UL;
            foreach (char c in text) { h ^= c; h *= 1099511628211UL; }
            return h.ToString("x16");
        }

        // The Windows voice's pace for the trainer
        public const int WindowsRate = -2;

        static bool Render(string txt, string wav)
        {
            try
            {
                string script = "Add-Type -AssemblyName System.Speech; $s = New-Object System.Speech.Synthesis.SpeechSynthesizer; " +
                                $"$s.Rate = {WindowsRate}; $s.SetOutputToWaveFile('{wav}'); $s.Speak([IO.File]::ReadAllText('{txt}')); $s.Dispose()";
                var info = new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -Command \"" + script + "\"")
                {
                    CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden,
                };
                using (var p = Process.Start(info))
                {
                    if (p == null) return false;
                    p.WaitForExit(20000);
                    return p.HasExited && p.ExitCode == 0;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        // 16-bit PCM WAV, as the Windows voice and Kokoro write it
        public static AudioClip LoadWav(byte[] data, string name)
        {
            if (!ReadWav(data, out int channels, out int rate, out float[] samples)) return null;
            var clip = AudioClip.Create(name, samples.Length / channels, channels, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public static bool ReadWav(byte[] data, out int channels, out int rate, out float[] samples)
        {
            channels = 1;
            rate = 22050;
            samples = null;
            if (data == null || data.Length < 44 || data[0] != 'R' || data[8] != 'W') return false;
            int bits = 16, pos = 12;
            while (pos + 8 <= data.Length)
            {
                string chunk = System.Text.Encoding.ASCII.GetString(data, pos, 4);
                long size = BitConverter.ToUInt32(data, pos + 4);
                long left = data.Length - pos - 8;
                if (size > left) size = left;
                if (chunk == "fmt ")
                {
                    channels = Math.Max(1, (int)BitConverter.ToInt16(data, pos + 10));
                    rate = BitConverter.ToInt32(data, pos + 12);
                    bits = BitConverter.ToInt16(data, pos + 22);
                }
                else if (chunk == "data")
                {
                    if (bits != 16) return false;
                    int count = (int)(size / 2);
                    count -= count % channels;
                    samples = new float[count];
                    for (int i = 0; i < count; i++) samples[i] = BitConverter.ToInt16(data, pos + 8 + i * 2) / 32768f;
                    return count > 0;
                }
                pos += 8 + (int)size + (int)(size & 1);
            }
            return false;
        }
    }

    // Decides when automatic speech may speak: no placement or tracking phrases, once per moment
    public sealed class SpeechPolicy
    {
        public const float HintGapSeconds = 8f;

        static readonly Regex Nag = new Regex(@"(cannot see you|can't see you|can not see you|step back onto|stand mark|kinect can see|kinect cannot|cameras cannot see|camera cannot see)",
            RegexOptions.IgnoreCase);

        readonly HashSet<string> said = new HashSet<string>();
        float lastHint = float.NegativeInfinity;

        public string LastHeldBack { get; private set; } = "";

        public static bool IsNag(string text) => !string.IsNullOrEmpty(text) && Nag.IsMatch(text);

        public static bool IsHint(string text) => System.Array.IndexOf(PracticeCoach.Cues, text) >= 0;

        public void Forget()
        {
            if (said.Count == 0) return;
            said.Clear();
            lastHint = float.NegativeInfinity;
        }

        public bool Allow(string text, string context, float now, bool typing) => Allow(text, context, now, typing, false);

        public bool Allow(string text, string context, float now, bool typing, bool quietPage)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            if (typing) return Hold(text, "typing");
            if (quietPage) return Hold(text, "quiet page");
            if (IsNag(text)) return Hold(text, "not spoken");
            bool hint = IsHint(text);
            if (hint && now - lastHint < HintGapSeconds) return Hold(text, "hint too soon");
            if (!said.Add(context + "|" + text)) return Hold(text, "said already");
            if (hint) lastHint = now;
            return true;
        }

        bool Hold(string text, string why)
        {
            LastHeldBack = why + ": " + text;
            return false;
        }
    }
}
