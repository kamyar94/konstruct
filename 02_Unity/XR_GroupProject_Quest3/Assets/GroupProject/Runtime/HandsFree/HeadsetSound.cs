using System;
using UnityEngine;

namespace XRE.GroupProject
{
    // The trainer's sound plays in the headset, whatever Windows' default output is
    public sealed class HeadsetSound : MonoBehaviour
    {
        public const string WindowsDefault = "windows";
        public const float ListenerCheckSeconds = 1f, RetrySeconds = 10f;

        public static HeadsetSound Instance { get; private set; }
        public static string PlaysOn { get; private set; } = "";
        public static bool Moved => Instance != null && Instance.output != null && Instance.output.Running;

        volatile SoundOut output;
        static volatile bool hereToo;
        AudioListener listener;
        float checkAt, retryAt;
        bool configChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Application.isBatchMode) return;
            Ensure();
        }

        public static HeadsetSound Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("Headset Sound");
            DontDestroyOnLoad(go);
            return go.AddComponent<HeadsetSound>();
        }

        // The output the trainer's sound goes to
        public static string Choose(string setting, System.Collections.Generic.IList<string> outputs)
        {
            setting = (setting ?? "").Trim();
            if (string.Equals(setting, WindowsDefault, StringComparison.OrdinalIgnoreCase)) return null;
            if (setting.Length > 0 && outputs != null)
                foreach (var n in outputs)
                    if (n.IndexOf(setting, StringComparison.OrdinalIgnoreCase) >= 0) return n;
            return SoundDevices.HeadsetOutput(outputs);
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            AudioSettings.OnAudioConfigurationChanged += OnAudioChanged;
        }

        void Start() => Route();

        void OnAudioChanged(bool deviceWasChanged)
        {
            if (deviceWasChanged) configChanged = true;
        }

        // Moves the sound to the chosen output when it is not Windows' default, else leaves it there
        void Route()
        {
            Close();
            string windows = SoundDevices.DefaultName(false);
            string chosen = Choose(MenuSettings.Current.sound_out, SoundDevices.Names(false));
            if (chosen == null || string.Equals(chosen, windows, StringComparison.OrdinalIgnoreCase))
            {
                PlaysOn = windows;
                Debug.Log($"[XRE] Sound: the trainer's sound plays on {(windows.Length > 0 ? windows : "the computer's default output")}, Windows' default output.");
                return;
            }
            int channels = Channels(AudioSettings.speakerMode);
            var o = SoundOut.Open(chosen, AudioSettings.outputSampleRate, channels, out string why);
            if (o == null)
            {
                PlaysOn = windows;
                retryAt = Time.unscaledTime + RetrySeconds;
                Debug.Log($"[XRE] Sound: {chosen} did not open ({why}); the trainer's sound plays on {windows}, Windows' default output.");
                return;
            }
            output = o;
            PlaysOn = chosen;
            Debug.Log($"[XRE] Sound: the trainer's sound plays on {chosen}, the headset's headphones (Windows' default output is {windows}).");
            Tap();
        }

        static int Channels(AudioSpeakerMode mode)
        {
            switch (mode)
            {
                case AudioSpeakerMode.Mono: return 1;
                case AudioSpeakerMode.Quad: return 4;
                case AudioSpeakerMode.Surround: return 5;
                case AudioSpeakerMode.Mode5point1: return 6;
                case AudioSpeakerMode.Mode7point1: return 8;
                default: return 2;
            }
        }

        void Tap()
        {
            var l = FindFirstObjectByType<AudioListener>();
            if (l == listener && (l == null || l.GetComponent<HeadsetSoundTap>() != null)) return;
            listener = l;
            if (l != null && l.GetComponent<HeadsetSoundTap>() == null) l.gameObject.AddComponent<HeadsetSoundTap>();
        }

        void Update()
        {
            if (hereToo != QuestSetup.SoundHereToo)
            {
                hereToo = QuestSetup.SoundHereToo;
                Debug.Log(hereToo ? "[XRE] Sound: the trainer's sound plays on the laptop too." : "[XRE] Sound: the trainer's sound plays in the headset only.");
            }
            if (configChanged)
            {
                configChanged = false;
                Route();
                return;
            }
            var o = output;
            if (o != null && !o.Running)
            {
                Debug.Log($"[XRE] Sound: {o.Name} stopped ({o.Problem}); the trainer's sound plays on Windows' default output.");
                Close();
                PlaysOn = SoundDevices.DefaultName(false);
                retryAt = Time.unscaledTime + RetrySeconds;
            }
            if (output == null && retryAt > 0f && Time.unscaledTime >= retryAt)
            {
                retryAt = 0f;
                Route();
            }
            if (output != null && Time.unscaledTime >= checkAt)
            {
                checkAt = Time.unscaledTime + ListenerCheckSeconds;
                Tap();
            }
        }

        // From the tap on the audio thread
        public static bool Take(float[] data, int channels)
        {
            var o = Instance != null ? Instance.output : null;
            if (o == null || !o.Running) return false;
            o.Write(data, channels);
            if (!hereToo) Array.Clear(data, 0, data.Length);
            return true;
        }

        void Close()
        {
            var o = output;
            output = null;
            o?.Dispose();
        }

        void OnDestroy()
        {
            AudioSettings.OnAudioConfigurationChanged -= OnAudioChanged;
            Close();
            if (Instance == this) Instance = null;
        }

        void OnApplicationQuit() => Close();
    }

    // On the audio listener
    public sealed class HeadsetSoundTap : MonoBehaviour
    {
        void OnAudioFilterRead(float[] data, int channels) => HeadsetSound.Take(data, channels);
    }
}
