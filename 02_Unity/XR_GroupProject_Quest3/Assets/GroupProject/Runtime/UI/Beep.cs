using UnityEngine;

namespace XRE.GroupProject
{
    // The countdowns' beeps, made in code
    public static class Beep
    {
        public const int Rate = 44100;
        public const float CountHz = 880f, EndHz = 1320f, CountSeconds = 0.12f, EndSeconds = 0.28f, Volume = 0.35f;

        static AudioClip count, end;
        static AudioSource source;

        // A tone with a soft start and end, so it does not click
        public static float[] Tone(float hz, float seconds, int rate = Rate)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds * rate));
            var data = new float[n];
            int fade = Mathf.Max(1, Mathf.RoundToInt(0.005f * rate));
            for (int i = 0; i < n; i++)
            {
                float env = Mathf.Min(1f, Mathf.Min(i, n - 1 - i) / (float)fade);
                data[i] = Volume * env * Mathf.Sin(2f * Mathf.PI * hz * i / rate);
            }
            return data;
        }

        static AudioClip Clip(string name, float hz, float seconds)
        {
            var data = Tone(hz, seconds);
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioSource Source()
        {
            if (source != null) return source;
            var go = new GameObject("Countdown Beeps") { hideFlags = HideFlags.DontSave };
            Object.DontDestroyOnLoad(go);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            return source;
        }

        public static void Count()
        {
            if (!Application.isPlaying) return;
            count ??= Clip("Count Beep", CountHz, CountSeconds);
            Source().PlayOneShot(count);
        }

        // Refining done
        public const float ChimeLowHz = 659.25f, ChimeHighHz = 987.77f, ChimeNoteSeconds = 0.22f;
        static AudioClip chime;

        public static void Chime()
        {
            if (!Application.isPlaying) return;
            if (chime == null)
            {
                var low = Tone(ChimeLowHz, ChimeNoteSeconds);
                var high = Tone(ChimeHighHz, ChimeNoteSeconds * 1.6f);
                var data = new float[low.Length + high.Length];
                low.CopyTo(data, 0);
                high.CopyTo(data, low.Length);
                chime = AudioClip.Create("Refine Chime", data.Length, 1, Rate, false);
                chime.SetData(data, 0);
            }
            Source().PlayOneShot(chime);
        }

        public static void End()
        {
            if (!Application.isPlaying) return;
            end ??= Clip("End Beep", EndHz, EndSeconds);
            Source().PlayOneShot(end);
        }
    }
}
