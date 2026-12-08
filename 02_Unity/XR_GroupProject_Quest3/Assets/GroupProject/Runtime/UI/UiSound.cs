using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace XRE.GroupProject
{
    // Quiet hover and click sounds for panels and a short pulse on the pointing wand
    public static class UiSound
    {
        public const float HoverVolume = 0.126f, ClickVolume = 0.25f;
        public const float HoverPulse = 0.15f, HoverPulseSeconds = 0.03f, ClickPulse = 0.3f, ClickPulseSeconds = 0.05f;

        static AudioClip hover, click;
        static bool loaded;
        static AudioSource source;

        public static bool Enabled = true;

        // A hover only sounds
        public static void Hover(PointerEventData e)
        {
            Play(true);
        }

        public static void Click(PointerEventData e)
        {
            Play(false);
            Pulse(e, ClickPulse, ClickPulseSeconds);
        }

        static void Play(bool isHover)
        {
            if (!Enabled || !Application.isPlaying) return;
            if (!loaded)
            {
                loaded = true;
                hover = Resources.Load<AudioClip>("UI/Button_14_hover");
                click = Resources.Load<AudioClip>("UI/Button_22_click");
            }
            var clip = isHover ? hover : click;
            if (clip == null) return;
            if (source == null)
            {
                var go = new GameObject("UI Sound");
                source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
            }
            source.PlayOneShot(clip, isHover ? HoverVolume : ClickVolume);
        }

        static void Pulse(PointerEventData e, float amplitude, float seconds)
        {
            if (e is TrackedDeviceEventData tracked && tracked.interactor is XRBaseInputInteractor interactor)
                interactor.SendHapticImpulse(amplitude, seconds);
        }
    }
}
