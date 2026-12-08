using System;
using UnityEngine;

namespace XRE.GroupProject.Quest3
{
    // Recentres the training on the wearer on put-on, first board link and Meta recentre
    public sealed class QuestRecentre : MonoBehaviour
    {
        public const float OutOfFocusSeconds = 1f;
        public const float SameRecentreSeconds = 1f;
        public const string MetaRecentreWhy = "The wearer recentred the headset (the Meta button held)";

        // For tests
        public static Func<bool> SimulatedFocused, SimulatedLinked;
        public static Action SimulatedRecentre;

        // For tests
        public static Func<int?> SimulatedMetaRecentres;
        public static Func<int> SimulatedOriginMoves;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            SimulatedFocused = SimulatedLinked = null;
            SimulatedRecentre = null;
            SimulatedMetaRecentres = null;
            SimulatedOriginMoves = null;
        }

        bool focusedWas = true, linkSeen;
        float unfocusedSince = 0f;
        int? metaWas;                         // Meta's count when last read in focus
        int movesWas = -1;
        float lastAt = float.NegativeInfinity;
        RoomAligner aligner;
        float findAt;

        public int Recentres { get; private set; }
        public string LastReason { get; private set; } = "";

        public int MetaRecentres { get; private set; }

        void OnEnable() => HeadsetMenuPanel.PutOnNow += PutOn;
        void OnDisable() => HeadsetMenuPanel.PutOnNow -= PutOn;

        // Called when the setup menu sees the headset lifted from rest and held like a head
        public void PutOn() => Recentre("The headset was put on", true, Time.unscaledTime);

        void Update() => Tick(Time.unscaledTime);

        // One frame
        public void Tick(float now)
        {
            bool focused = SimulatedFocused != null ? SimulatedFocused() : QuestSession.FocusedNow;
            bool putOn = focused && !focusedWas && now - unfocusedSince >= OutOfFocusSeconds;
            if (!focused && focusedWas) unfocusedSince = now;
            focusedWas = focused;

            bool meta = false;
            int? count = SimulatedMetaRecentres != null ? SimulatedMetaRecentres() : MetaRecentreCount();
            if (focused && count.HasValue)
            {
                if (metaWas.HasValue && count.Value > metaWas.Value) meta = true;
                metaWas = count;
            }
            int moves = SimulatedOriginMoves != null ? SimulatedOriginMoves() : Quest3Tracking.QuestTrackingSpace.Moves;
            if (movesWas >= 0 && moves > movesWas) meta = true;
            movesWas = moves;

            if (putOn) Recentre("The headset is on and in focus", true, now);
            if (meta && now - lastAt >= SameRecentreSeconds)
            {
                MetaRecentres++;
                Recentre(MetaRecentreWhy, true, now);
            }

            bool linked = SimulatedLinked != null ? SimulatedLinked() : HeadsetLinkStatus.HasLink;
            if (linked && !linkSeen)
            {
                linkSeen = true;
                Recentre("The headset linked itself to the room", false, now);
            }
        }

        static int? MetaRecentreCount()
        {
            try
            {
                if (!OVRPlugin.initialized) return null;
                return OVRPlugin.GetLocalTrackingSpaceRecenterCount();
            }
            catch (Exception)
            {
                return null;
            }
        }

        void Recentre(string why, bool menuInFront, float now)
        {
            Recentres++;
            LastReason = why;
            lastAt = now;
            if (SimulatedRecentre != null) SimulatedRecentre();
            else
            {
                if (aligner == null && Time.unscaledTime >= findAt)
                {
                    findAt = Time.unscaledTime + 1f;
                    aligner = FindFirstObjectByType<RoomAligner>();
                }
                if (aligner != null) aligner.RecentreOnUser();
            }
            var menu = HeadsetMenuPanel.Instance;
            if (menuInFront && menu != null && menu.Up) menu.Recall();
            if (Application.isPlaying)
                Debug.Log($"[QuestRecentre] {why}: the room is centred on the wearer{(menuInFront && menu != null && menu.Up ? ", the menu in front" : "")}.");
        }
    }
}
