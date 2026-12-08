using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using UnityEngine.Windows.Speech;
#endif

namespace XRE.GroupProject
{
    // Voice words on buttons
    public static class VoiceWords
    {
        public const string MenuWord = "menu", HomeWord = "Home", ResetWord = "reset";
        // A button whose top is above this is in the header
        public const float HeaderBottom = 96f;

        // The tablet's buttons that carry a word, by name
        public static readonly string[] MarkedButtons =
            { "Teach", "Learn", "Recentre", "Add Step", "Save", "Corner", "Start", "Stop", "Play", "Done", "Finish", "Next", "Try Again", "Reset", "Tasks", "Home", "Again" };

        sealed class Entry
        {
            public Button Button;
            public TMP_Text Label;
            public Func<string> Word;
            public string[] Also = new string[0];
            public bool Unlisted;
        }

        static readonly List<Entry> entries = new List<Entry>();
        static readonly List<RectTransform> overlays = new List<RectTransform>();
        static readonly Vector3[] corners = new Vector3[4];

        public static bool IsMarked(string buttonName) => Array.IndexOf(MarkedButtons, buttonName) >= 0;

        // A label as a word
        public static string WordOf(string label)
        {
            var parts = (label ?? "").Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            return parts.Length == 0 ? "" : parts.Length == 1 ? parts[0] : parts[0] + " " + parts[1];
        }

        // Words that sound alike
        public static bool Alike(string a, string b)
        {
            a = (a ?? "").Trim().ToLowerInvariant();
            b = (b ?? "").Trim().ToLowerInvariant();
            return a.Length > 0 && b.Length > 0 && (a == b || a.StartsWith(b + " ") || b.StartsWith(a + " "));
        }

        // Every word button under a root, registered for its word
        public static void MarkTablet(Transform tabletRoot)
        {
            if (tabletRoot == null) return;
            foreach (var b in tabletRoot.GetComponentsInChildren<Button>(true))
                if (IsMarked(b.name) && !entries.Exists(e => e.Button == b)) Add(b);
        }

        // A panel opened over the tablet's pages
        public static void AddOverlay(RectTransform overlay)
        {
            if (overlay != null && !overlays.Contains(overlay)) overlays.Add(overlay);
        }

        public static void Add(Button button, Func<string> word = null) => AddShownBy(button, word, null);

        public static void AddShownBy(Button button, Func<string> word, TMP_Text shownBy)
        {
            if (button == null) return;
            entries.RemoveAll(e => e.Button == null || e.Button == button);
            var label = shownBy != null ? shownBy : button.GetComponent<UiSkin>()?.Text ?? button.GetComponentInChildren<TMP_Text>(true);
            entries.Add(new Entry { Button = button, Label = label, Word = word });
        }

        public static void AddUnlisted(Button button)
        {
            Add(button);
            var e = entries.Find(x => x.Button == button);
            if (e != null) e.Unlisted = true;
        }

        // Other words a button answers to while it can be pressed
        public static void Also(Button button, params string[] words)
        {
            if (button == null) return;
            var e = entries.Find(x => x.Button == button);
            if (e == null)
            {
                Add(button);
                e = entries.Find(x => x.Button == button);
            }
            e.Also = words ?? new string[0];
        }

        public static string WordNow(Button button)
        {
            foreach (var e in entries) if (e.Button == button) return Word(e);
            return "";
        }

        static string Word(Entry e) => e.Word != null ? e.Word() ?? "" : WordOf(e.Label != null ? e.Label.text : "");

        // A filled microphone in a size-by-size box
        public static void Draw(UiShapes mark, float size, Color colour)
        {
            float m = size;
            mark.Clear();
            mark.Line(new Vector2(m * 0.5f, m * 0.22f), new Vector2(m * 0.5f, m * 0.46f), m * 0.36f, colour, true);
            mark.Arc(new Vector2(m * 0.5f, m * 0.44f), m * 0.30f, 0f, 180f, m * 0.09f, colour);
            mark.Line(new Vector2(m * 0.5f, m * 0.74f), new Vector2(m * 0.5f, m * 0.9f), m * 0.09f, colour, false);
            mark.Line(new Vector2(m * 0.32f, m * 0.92f), new Vector2(m * 0.68f, m * 0.92f), m * 0.09f, colour, true);
            mark.Commit();
        }

        public static bool Pressable(Button b) => LookSelect.Pressable(b) && !Covered(b);

        // Under an open overlay
        static bool Covered(Button b)
        {
            overlays.RemoveAll(o => o == null);
            foreach (var o in overlays)
            {
                if (!o.gameObject.activeInHierarchy || o.parent == null || b.transform.IsChildOf(o) || !b.transform.IsChildOf(o.parent)) continue;
                var r = (RectTransform)b.transform;
                Vector2 centre = o.InverseTransformPoint(r.TransformPoint(r.rect.center));
                if (o.rect.Contains(centre)) return true;
            }
            return false;
        }

        public static List<string> Listening(bool recordingOrTry)
        {
            var list = new List<string>();
            if (recordingOrTry)
            {
                list.Add("stop");
                list.Add(ResetWord);
                list.Add(VoiceCommands.StopRecording);
                list.AddRange(VoiceCommands.KeepGoingWords);
                return list;
            }
            foreach (var e in entries)
            {
                if (!Pressable(e.Button)) continue;
                string w = Word(e).ToLowerInvariant();
                if (w.Length > 0 && !list.Contains(w)) list.Add(w);
                foreach (var a in e.Also)
                {
                    string x = (a ?? "").Trim().ToLowerInvariant();
                    if (x.Length > 0 && !list.Contains(x)) list.Add(x);
                }
            }
            list.Sort(StringComparer.Ordinal);
            foreach (var kept in new[] { VoiceCommands.StartRecording, MenuWord })
                if (!list.Contains(kept)) list.Add(kept);
            return list;
        }

        public static List<string> PageWords(RectTransform page, IReadOnlyList<string> listened)
        {
            var words = new List<string>();
            if (page == null) return words;
            var found = new List<(bool header, float top, float left, string word)>();
            foreach (var e in entries)
            {
                if (e.Button == null || e.Label == null || e.Unlisted || !e.Button.transform.IsChildOf(page) || !Pressable(e.Button)) continue;
                if (string.IsNullOrWhiteSpace(e.Label.text)) continue;
                string w = Word(e).Trim();
                if (w.Length == 0 || (listened != null && !Has(listened, w.ToLowerInvariant()))) continue;
                ((RectTransform)e.Button.transform).GetWorldCorners(corners);
                var topLeft = page.InverseTransformPoint(corners[1]);
                float top = Mathf.Round(-topLeft.y);
                found.Add((top < HeaderBottom, top, Mathf.Round(topLeft.x), w));
            }
            found.Sort((a, b) => a.header != b.header ? a.header.CompareTo(b.header) : a.top != b.top ? a.top.CompareTo(b.top) : a.left.CompareTo(b.left));
            foreach (var f in found)
                if (!words.Exists(x => string.Equals(x, f.word, StringComparison.OrdinalIgnoreCase))) words.Add(f.word);
            return words;
        }

        static bool Has(IReadOnlyList<string> list, string word)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == word) return true;
            return false;
        }

        // The button a heard word presses
        public static Button Find(string word)
        {
            if (string.Equals(word, MenuWord, StringComparison.OrdinalIgnoreCase)) word = HomeWord;
            foreach (var e in entries)
                if (Pressable(e.Button) && string.Equals(Word(e), word, StringComparison.OrdinalIgnoreCase)) return e.Button;
            foreach (var e in entries)
                if (Pressable(e.Button) && Array.Exists(e.Also, a => string.Equals(a, word, StringComparison.OrdinalIgnoreCase))) return e.Button;
            return null;
        }

        // The page's main word
        public static string MainWord(RectTransform page)
        {
            if (page == null) return "";
            foreach (var e in entries)
                if (e.Button != null && e.Button.transform.IsChildOf(page) && Pressable(e.Button) && UiKit.VariantOf(e.Button) == UiVariant.Primary)
                {
                    string w = Word(e).Trim();
                    if (w.Length > 0) return w;
                }
            return "";
        }

        public static bool Heard(string word)
        {
            var b = Find(word);
            if (b == null) return false;
            string shown = Word(entries.Find(e => e.Button == b));
            Debug.Log($"[XRE] Heard “{shown}”.");
            LookSelect.Click(b);
            VoiceUi.ShowHeard(shown);
            return true;
        }
    }

    // The trainer's one keyword listener
    public sealed class VoiceCommands : MonoBehaviour
    {
        public static VoiceCommands Instance { get; private set; }

        public const string StartRecording = "start recording", StopRecording = "stop recording", KeepGoing = "keep going";
        // An end count called off by any of these
        public static readonly string[] KeepGoingWords = { KeepGoing, "continue", "not yet" };
        public const float CheckSeconds = 0.25f;
        // The words kept at most
        public const int MaxWords = 160;
        public const long SlowMs = 50;

        public bool Ready { get; private set; }
        public bool Wanted { get; private set; }
        // Listening paused from the listening icon
        public bool Paused { get; set; }
        public event Action<string> PhraseHeard;
        public IReadOnlyList<string> Words => words;

        readonly Queue<(string word, bool sure, string how)> heard = new Queue<(string, bool, string)>();
        List<string> words = new List<string>();
        float checkAt, retryAt;
        bool toldReady, toldMissing, fresh;
        TrainingFlowManager flow;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        KeywordRecognizer keywords;
        string[] listening = new string[0];
#endif

        public static VoiceCommands Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("Voice Commands");
            DontDestroyOnLoad(go);
            return go.AddComponent<VoiceCommands>();
        }

        void Awake() => Instance = this;

        void OnDestroy()
        {
            Stop();
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try { keywords?.Dispose(); }
            catch (Exception) { }
            keywords = null;
#endif
            if (Instance == this) Instance = null;
        }

        public static bool WantedOf(bool on, bool paused, bool typing) => on && !paused && !typing;

        public static bool SpeechThere
        {
            get
            {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                try { return PhraseRecognitionSystem.isSupported; }
                catch (Exception) { return false; }
#else
                return false;
#endif
            }
        }

        public void Retry()
        {
            Paused = false;
            fresh = true;
            retryAt = 0f;
            toldReady = toldMissing = false;
            MicLevel.Retry();
            Debug.Log("[XRE] Voice control: looking for the microphone and speech recognition again.");
        }

        public bool RecordingOrTry => flow != null && ((flow.Editor != null && flow.Editor.Recording) || (flow.Mode == TrainingMode.Learn && flow.State == TrainingState.Practice));

        public static bool On()
        {
            var f = Instance != null ? Instance.flow : null;
            if (f == null) f = FindFirstObjectByType<TrainingFlowManager>();
            return f == null || f.Cues == null || f.Cues.voiceControl;
        }

        void Update()
        {
            if (flow == null) flow = FindFirstObjectByType<TrainingFlowManager>();
            if (Time.unscaledTime >= checkAt)
            {
                checkAt = Time.unscaledTime + CheckSeconds;
                words = VoiceWords.Listening(RecordingOrTry);
            }
            Wanted = WantedOf(On(), Paused, SpatialTyping.Busy);
            Listen(Wanted);
            while (true)
            {
                (string word, bool sure, string how) h;
                lock (heard)
                {
                    if (heard.Count == 0) break;
                    h = heard.Dequeue();
                }
                string done = Act(h.word, h.sure, h.how);
                if (done != null) Debug.Log("[XRE] " + done);
            }
        }

        string Act(string w, bool sure, string how)
        {
            if (!sure) return $"Voice: “{w}” heard, not surely ({how}): nothing done.";
            if (!words.Contains(w)) return $"Voice: “{w}” heard ({how}), not a word of this page now: nothing done.";
            if (Array.IndexOf(KeepGoingWords, w) >= 0)
            {
                PhraseHeard?.Invoke(KeepGoing);
                return $"Voice: “{w}” heard ({how}): keep going.";
            }
            if (w == StartRecording || w == StopRecording)
            {
                PhraseHeard?.Invoke(w);
                return $"Voice: “{w}” heard ({how}).";
            }
            if (HeadsetLinkStatus.Active && string.Equals(w, VoiceWords.MenuWord, StringComparison.OrdinalIgnoreCase)) QuestSetup.AskMenuHere();
            return VoiceWords.Heard(w) ? null : $"Voice: “{w}” heard ({how}), but no button for it shows now: nothing done.";
        }

        void Listen(bool want)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (!want)
            {
                Stop();
                return;
            }
            var now = words.ToArray();
            bool same = keywords != null && !fresh && Covered(now, listening) && Rivals(now, listening).Count == 0;
            if (same && keywords.IsRunning && PhraseRecognitionSystem.Status == SpeechSystemStatus.Running) return;
            if (Time.unscaledTime < retryAt || now.Length == 0) return;
            retryAt = Time.unscaledTime + 0.5f;
            try
            {
                if (!PhraseRecognitionSystem.isSupported)
                {
                    Ready = false;
                    if (!toldMissing) Debug.Log("[XRE] Voice control: Windows' speech recognition is not available on this computer.");
                    toldMissing = true;
                    return;
                }
                if (!same)
                {
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    if (keywords != null)
                    {
                        if (keywords.IsRunning) keywords.Stop();
                        keywords.Dispose();
                        keywords = null;
                    }
                    var all = Union(fresh ? null : listening, now, MaxWords);
                    keywords = Make(all);
                    listening = all;
                    fresh = false;
                    if (clock.ElapsedMilliseconds > SlowMs) Debug.Log($"[XRE] Voice control: building the listener for {all.Length} words took {clock.ElapsedMilliseconds} ms.");
                    Debug.Log("[XRE] Voice control: listening for " + string.Join(", ", all) + "; this page's: " + string.Join(", ", now) + ".");
                }
                if (PhraseRecognitionSystem.Status != SpeechSystemStatus.Running) PhraseRecognitionSystem.Restart();
                if (!keywords.IsRunning) keywords.Start();
                Ready = keywords.IsRunning;
                if (Ready && !toldReady) Debug.Log("[XRE] " + MicrophoneLine(SoundDevices.DefaultName(true), SoundDevices.Names(true)));
                toldReady |= Ready;
            }
            catch (Exception e)
            {
                Ready = false;
                try { keywords?.Dispose(); }
                catch (Exception) { }
                keywords = null;
                listening = new string[0];
                Debug.Log("[XRE] Spoken commands are not available: " + e.Message);
            }
#endif
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        // The listener for a set of words
        KeywordRecognizer Make(string[] set)
        {
            var k = new KeywordRecognizer(set, ConfidenceLevel.Low);
            k.OnPhraseRecognized += a =>
            {
                bool sure = a.confidence == ConfidenceLevel.High || a.confidence == ConfidenceLevel.Medium;
                lock (heard) heard.Enqueue((a.text, sure, a.confidence.ToString().ToLowerInvariant()));
            };
            return k;
        }
#endif

        // Which microphone the spoken words are heard on
        public static string MicrophoneLine(string windowsDefault, IList<string> microphones)
        {
            string headset = SoundDevices.HeadsetMicrophone(microphones);
            string line = "Voice control: listening on " + (string.IsNullOrEmpty(windowsDefault) ? "Windows' default microphone" : windowsDefault + ", Windows' default microphone") + ".";
            if (headset != null && !string.Equals(headset, windowsDefault, StringComparison.OrdinalIgnoreCase))
                line += $" The headset's microphone, {headset}, is not the default, so spoken words are not heard on it.";
            return line;
        }

        // Whether every word of a page is among the listener's
        public static bool Covered(string[] page, string[] listener)
        {
            if (listener == null) return page == null || page.Length == 0;
            foreach (var w in page) if (Array.IndexOf(listener, w) < 0) return false;
            return true;
        }

        // Two words one could be taken for the other
        public static bool Rival(string a, string b) =>
            a != null && b != null && a.Length >= 2 && b.Length >= 2 && a != b && string.CompareOrdinal(a, 0, b, 0, 2) == 0;

        // The listener's words, not on the page, that one of the page's words could be taken for
        public static List<string> Rivals(string[] page, string[] listener)
        {
            var list = new List<string>();
            if (page == null || listener == null) return list;
            foreach (var x in listener)
                if (Array.IndexOf(page, x) < 0 && Array.Exists(page, w => Rival(w, x))) list.Add(x);
            return list;
        }

        // The listener's words for a page
        public static string[] Union(string[] listener, string[] page, int max)
        {
            var rivals = Rivals(page, listener);
            var list = new List<string>();
            foreach (var w in listener ?? new string[0]) if (!rivals.Contains(w) && !list.Contains(w)) list.Add(w);
            foreach (var w in page ?? new string[0]) if (!list.Contains(w)) list.Add(w);
            return list.Count > max ? (string[])page.Clone() : list.ToArray();
        }

        // Stops listening and hands the speech system back
        void Stop()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            Ready = false;
            try
            {
                if (keywords != null && keywords.IsRunning) keywords.Stop();
                if (keywords != null && PhraseRecognitionSystem.Status == SpeechSystemStatus.Running) PhraseRecognitionSystem.Shutdown();
            }
            catch (Exception) { }
#endif
        }
    }
}
