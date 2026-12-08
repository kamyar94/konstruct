using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace XRE.GroupProject.Quest3Tracking
{
    // Identifies which Quest tracking space the head pose and the room link are in
    public static class QuestTrackingSpace
    {
        static string play = "";
        static int moves;
        static readonly List<XRInputSubsystem> running = new List<XRInputSubsystem>();
        static readonly HashSet<XRInputSubsystem> watched = new HashSet<XRInputSubsystem>();

        // The current tracking space
        public static string Id => play.Length == 0 ? "" : play + "/" + moves.ToString(System.Globalization.CultureInfo.InvariantCulture);

        public static int Moves => moves;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void NewPlay()
        {
            play = DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture) + "-"
                   + Guid.NewGuid().ToString("N").Substring(0, 6);
            moves = 0;
            watched.Clear();
        }

        // Starts watching every running XR input subsystem for origin moves
        public static void Watch()
        {
            if (play.Length == 0) NewPlay();
            SubsystemManager.GetSubsystems(running);
            foreach (var s in running)
                if (s.running && watched.Add(s)) s.trackingOriginUpdated += OriginMoved;
        }

        static void OriginMoved(XRInputSubsystem subsystem) => moves++;
    }
}
