using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using UnityEngine.Windows.Speech;
#endif

namespace XRE.GroupProject
{
    // One check's result on the System check page
    public struct CheckVerdict
    {
        public string Chip, Line, Problem;
        public UiTone Tone;

        public CheckVerdict(string chip, UiTone tone, string line, string problem = "")
        {
            Chip = chip;
            Tone = tone;
            Line = line;
            Problem = problem ?? "";
        }

        public bool Warns => Tone == UiTone.Caution || Tone == UiTone.High;
    }

    // Works out the three System check results: posture model, trainer's voice and listening
    public static class SystemChecks
    {
        public const string StartService = "Start it on the Cameras and tracking page.";
        public const float SlowBelowFps = 15f, SlowOverMs = 250f;

        static string Seconds(float s, string format) => s.ToString(format, CultureInfo.InvariantCulture);

        public static string Frames(float fps)
        {
            int n = Mathf.RoundToInt(fps);
            return n == 1 ? "1 frame a second" : $"{n} frames a second";
        }

        public static CheckVerdict Posture(bool known, bool answering, IList<SensorRow> rows, SelfTest test, bool testUnanswered)
        {
            if (!known) return new CheckVerdict("Checking", UiTone.Resting, "Asking the posture service on the lab computer.");
            if (!answering)
                return new CheckVerdict("Not answering", UiTone.Caution,
                    "The posture service on the lab computer is not answering. " + StartService, "The posture service is not answering.");
            bool body = false;
            float fps = 0f, kinectFps = -1f;
            if (rows != null)
                foreach (var r in rows)
                {
                    if (!r.Detected) continue;
                    body = true;
                    if (r.IsKinectBody) kinectFps = r.Fps;
                    fps = Mathf.Max(fps, r.Fps);
                }
            if (kinectFps >= 0f) fps = kinectFps;
            float delay = test != null ? test.DelayMs : -1f;
            string line = body
                ? "Answers and finds your body: " + Frames(fps) + (delay >= 0f ? $", {Mathf.RoundToInt(delay)} ms behind." : ".")
                : "Answers, but finds nobody in view yet.";
            if (test != null)
                line += test.ModelOk
                    ? $" Last test: {Mathf.Max(0, test.JointsFound)} of 25 joints in {Seconds(test.TotalMs / 1000f, "0.00")} s" + (test.Gpu.Length > 0 ? " on the graphics card." : ".")
                    : " Last test: " + UiCopy.Clean(test.ModelMessage.Length > 0 ? test.ModelMessage : test.Message);
            else if (testUnanswered) line += " Last test: no answer.";
            if (test != null && !test.ModelOk) return new CheckVerdict("Test failed", UiTone.Caution, line, "The posture model test failed.");
            bool slow = body && (fps < SlowBelowFps || delay > SlowOverMs);
            return slow ? new CheckVerdict("Slow", UiTone.Caution, line) : new CheckVerdict("Ready", UiTone.Safe, line);
        }

        public const string VoiceIdle = "Says “" + VoiceCheck.Line + "” and times it from the press.";

        public static CheckVerdict Voice(string engine, float seconds, bool kokoroSet, bool kokoroDown, float waitSeconds, string playsOn)
        {
            var v = Voice(engine, seconds, kokoroSet, kokoroDown, waitSeconds);
            if (!string.IsNullOrEmpty(playsOn)) v.Line += $" It plays on {SoundDevices.Short(playsOn)}.";
            return v;
        }

        public static CheckVerdict Voice(string engine, float seconds, bool kokoroSet, bool kokoroDown, float waitSeconds)
        {
            if (engine == Narrator.KokoroEngine && !kokoroDown)
                return new CheckVerdict("Ready", UiTone.Safe, $"Said “{VoiceCheck.Line}” in the trainer's voice, {Seconds(seconds, "0.0")} s after the press.");
            if (engine == Narrator.KokoroEngine)
                return new CheckVerdict("Service off", UiTone.Caution,
                    "Said it from the kept copy; the voice service does not answer. Start the voice service on the Cameras and tracking page.",
                    "The voice service is off.");
            if (engine == Narrator.WindowsEngine && kokoroSet)
                return new CheckVerdict("Windows voice", UiTone.Caution,
                    $"The voice service did not answer within {Seconds(waitSeconds, "0.#")} s, so the Windows voice spoke. Start the voice service on the Cameras and tracking page.",
                    "The voice service is off.");
            if (engine == Narrator.WindowsEngine)
                return new CheckVerdict("Windows voice", UiTone.Resting, "Said it in the Windows voice, as the trainer is set to.");
            return new CheckVerdict("Silent", UiTone.Caution, $"Nothing was said within {Seconds(seconds, "0")} s. Check that the sound goes to the headset.",
                "The trainer's voice did not speak.");
        }

        public static CheckVerdict Listen(KeywordListen.Outcome outcome, string heard, string microphone = "")
        {
            switch (outcome)
            {
                case KeywordListen.Outcome.NoSound:
                    return new CheckVerdict("No sound", UiTone.Caution,
                        $"No sound came from {(string.IsNullOrEmpty(microphone) ? "the microphone" : SoundDevices.Short(microphone))}, the microphone speech listens to (Windows' default). Wear the headset, or make another microphone the default in Windows' Sound settings.",
                        "The microphone sends no sound.");
                case KeywordListen.Outcome.Listening:
                    return new CheckVerdict("Listening", UiTone.Accent, $"Listening: say “{HandsFreeRecording.StartPhrase}”.");
                case KeywordListen.Outcome.Heard:
                    return new CheckVerdict("Ready", UiTone.Safe, $"Heard “{heard}”.");
                case KeywordListen.Outcome.NothingHeard:
                    return new CheckVerdict("Not heard", UiTone.Caution, $"Heard nothing in {Seconds(KeywordListen.Seconds, "0")} s. Try again, closer to the headset's microphone.",
                        "The listening check heard nothing.");
                case KeywordListen.Outcome.NotAvailable:
                    return new CheckVerdict("Not available", UiTone.Caution,
                        "Listening is off on this computer. Turn on speech recognition in Windows Settings, Time and language, Speech.",
                        "Listening is off on this computer.");
                default:
                    return new CheckVerdict("Not checked", UiTone.Resting, $"Press Listen and say “{HandsFreeRecording.StartPhrase}”.");
            }
        }
    }

    public sealed class VoiceCheck
    {
        public const string Line = "This is the trainer's voice.";
        public const float GiveUpSeconds = 12f;

        int before;
        float pressedAt;

        public bool Running { get; private set; }
        public bool HasResult { get; private set; }
        public CheckVerdict Result { get; private set; }

        public void Begin(float now)
        {
            pressedAt = now;
            before = Narrator.LinesSaid;
            Running = true;
            Narrator.Announce(Line);
        }

        public bool Tick(float now)
        {
            if (!Running) return false;
            bool said = Narrator.LinesSaid != before;
            if (!said && now - pressedAt < GiveUpSeconds && Narrator.Settings != null) return false;
            var settings = Narrator.Settings;
            var kokoro = Narrator.Kokoro;
            Result = SystemChecks.Voice(said ? Narrator.LastEngine : "", now - pressedAt, settings != null && settings.UseKokoro,
                kokoro != null && kokoro.State == KokoroClient.Health.Down, settings != null ? settings.wait_ms / 1000f : 1.5f, HeadsetSound.PlaysOn);
            Running = false;
            HasResult = true;
            return true;
        }
    }

    // Listens once for a spoken keyword for up to Seconds, with the microphone level meanwhile
    public sealed class KeywordListen
    {
        public enum Outcome { Idle, Listening, Heard, NothingHeard, NotAvailable, NoSound }

        public const float Seconds = 5f;

        public static Func<bool> Present;

        float until;
        AudioClip mic;
        string micName;
        bool soundCame;
        readonly float[] samples = new float[512];

        // The microphone listened to
        public string Microphone => micName ?? "";
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        KeywordRecognizer recognizer;
        volatile string heardText;
#endif

        public Outcome Now { get; private set; } = Outcome.Idle;
        public string Heard { get; private set; } = "";
        // The microphone's level from 0 to 1, or -1 without a microphone to read
        public float Level { get; private set; } = -1f;
        public float SecondsLeft(float now) => Now == Outcome.Listening ? Mathf.Max(0f, until - now) : 0f;

        public static bool RecogniserThere()
        {
            if (Present != null) return Present();
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try { return PhraseRecognitionSystem.isSupported; }
            catch (Exception) { return false; }
#else
            return false;
#endif
        }

        public void Begin(float now, string phrase = HandsFreeRecording.StartPhrase)
        {
            Release();
            Heard = "";
            Level = -1f;
            if (!RecogniserThere())
            {
                Now = Outcome.NotAvailable;
                return;
            }
            until = now + Seconds;
            Now = Outcome.Listening;
            if (Present != null) return;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            heardText = null;
            try
            {
                recognizer = new KeywordRecognizer(new[] { phrase }, ConfidenceLevel.Medium);
                recognizer.OnPhraseRecognized += a => heardText = a.text;
                if (PhraseRecognitionSystem.Status != SpeechSystemStatus.Running) PhraseRecognitionSystem.Restart();
                recognizer.Start();
                if (!recognizer.IsRunning) throw new InvalidOperationException("the recogniser did not start");
            }
            catch (Exception e)
            {
                Debug.Log("[XRE] Listening check: speech recognition is not available: " + e.Message);
                Release();
                Now = Outcome.NotAvailable;
                return;
            }
            OpenMicrophone();
#else
            Now = Outcome.NotAvailable;
#endif
        }

        public bool Tick(float now)
        {
            if (Now != Outcome.Listening) return false;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            string h = heardText;
            if (!string.IsNullOrEmpty(h))
            {
                Heard = h;
                Now = Outcome.Heard;
                Release();
                return true;
            }
#endif
            if (now >= until)
            {
                Now = mic != null && !soundCame ? Outcome.NoSound : Outcome.NothingHeard;
                Release();
                return true;
            }
            Level = MicrophoneLevel();
            return false;
        }

        public void Stop()
        {
            if (Now == Outcome.Listening) Now = Outcome.Idle;
            Release();
        }

        void Release()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (recognizer != null)
            {
                try
                {
                    if (recognizer.IsRunning) recognizer.Stop();
                    recognizer.Dispose();
                    if (PhraseRecognitionSystem.Status == SpeechSystemStatus.Running) PhraseRecognitionSystem.Shutdown();
                }
                catch (Exception) { }
                recognizer = null;
            }
#endif
            if (mic != null)
            {
                try { UnityEngine.Microphone.End(micDevice); }
                catch (Exception) { }
                mic = null;
            }
        }

        string micDevice;

        void OpenMicrophone()
        {
            micDevice = MicLevel.SpeechMicrophone();
            micName = micDevice ?? SoundDevices.DefaultName(true);
            soundCame = false;
            try { mic = UnityEngine.Microphone.devices.Length > 0 ? UnityEngine.Microphone.Start(micDevice, true, 1, 16000) : null; }
            catch (Exception) { mic = null; }
        }

        // The level of the last 32 ms, from -50 dB to 0 dB
        float MicrophoneLevel()
        {
            if (mic == null) return -1f;
            int at;
            try { at = UnityEngine.Microphone.GetPosition(micDevice); }
            catch (Exception) { return -1f; }
            if (at < samples.Length) return Level < 0f ? 0f : Level;
            mic.GetData(samples, at - samples.Length);
            double sum = 0;
            foreach (float s in samples) sum += s * s;
            float rms = (float)Math.Sqrt(sum / samples.Length);
            if (rms > 1e-6f) soundCame = true;
            float db = 20f * Mathf.Log10(Mathf.Max(rms, 1e-5f));
            float level = Mathf.Clamp01((db + 50f) / 50f);
            return Level < 0f ? level : Mathf.Lerp(Level, level, 0.5f);
        }
    }
}
