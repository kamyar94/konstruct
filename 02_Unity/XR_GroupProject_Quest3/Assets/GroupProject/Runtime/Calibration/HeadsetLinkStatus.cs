using System;
using System.Globalization;
using UnityEngine;

namespace XRE.GroupProject
{
    // The Quest set's link between the headset's room and the room
    public static class HeadsetLinkStatus
    {
        // The link's state, as the laptop's chip shows it
        public enum LinkState
        {
            LookAtBox,
            Linked,
            Check,
        }

        // The headset camera's view of the board, for the live picture on Calibrate
        public enum CameraState { Off, Waiting, NoBoard, PartOfBoard, SeesBoard }

        // The chip beside "Calibrate" and on the Calibration card
        public enum ChipKind { Linked, LinkedAgo, LookAtBox, Check }

        public struct Link
        {
            public float[] R;
            public Vector3 T;          // right-handed, metres
            public string At;          // "yyyy-MM-dd HH:mm:ss"
            public string By;
            public float RmsM;         // its error, metres
            public string Space;       // the headset room it holds for

            public bool Valid => R != null && R.Length == 9 && IsFinite(T) && IsRotation(R);
        }

        public const int BoardPointsAll = 24;          // the board's inner corners
        public const float LinkedFreshSeconds = 60f;

        public static bool Active { get; set; }        // the Quest set is running
        public static string Space { get; private set; } = "";   // the current headset room
        public static Link Current { get; private set; }
        public static LinkState State { get; private set; } = LinkState.LookAtBox;
        public static DateTime RenewedAt { get; private set; } = DateTime.MinValue;   // the link made or renewed
        public static int Refusals { get; private set; }                               // board views refused in a row

        public static bool? HeadsetReadBoard { get; private set; }
        public static float BoardDifferenceM { get; private set; } = -1f;
        public static string PressMessage { get; private set; } = "";

        public static bool WandOnBox { get; private set; }
        public static string WandOnBoxAt { get; private set; } = "";
        public static string WandOnBoxMessage { get; private set; } = "";

        public static CameraState Camera { get; private set; } = CameraState.Off;
        public static int BoardPoints { get; private set; }
        public static Texture CameraPicture { get; private set; }

        public static int Version { get; private set; }
        public static event Action Changed;

        // The applied link is blending in a renewal
        public static bool Blending { get; private set; }

        public static void SetBlending(bool blending)
        {
            if (blending == Blending) return;
            Blending = blending;
            Bump();
        }


        // A link for the current headset room
        public static bool HasLink => Active && Current.Valid && !string.IsNullOrEmpty(Space) && Current.Space == Space;

        public static void SetSpace(string space)
        {
            space = space ?? "";
            if (space == Space) return;
            Space = space;
            Refusals = 0;
            State = HasLink ? LinkState.Linked : LinkState.LookAtBox;
            Bump();
        }

        // A link made or renewed
        public static void SetLink(Link link, DateTime? when = null)
        {
            if (!link.Valid) return;
            Current = link;
            RenewedAt = when ?? DateTime.Now;
            Refusals = 0;
            State = HasLink ? LinkState.Linked : LinkState.LookAtBox;
            Bump();
        }

        // The link held as it is and renewed
        public static void Renewed(DateTime? when = null)
        {
            if (!HasLink) return;
            RenewedAt = when ?? DateTime.Now;
            Refusals = 0;
            State = LinkState.Linked;
            Bump();
        }

        public static void Refused(int inARowForCheck = 3)
        {
            Refusals++;
            if (HasLink && Refusals >= inARowForCheck) State = LinkState.Check;
            Bump();
        }

        public static void ClearLink()
        {
            Current = default;
            Refusals = 0;
            State = LinkState.LookAtBox;
            Bump();
        }

        // Marks the start of a press
        public static void BeginPress()
        {
            HeadsetReadBoard = null;
            BoardDifferenceM = -1f;
            PressMessage = "The headset is reading the board.";
            Bump();
        }

        // A line while the press runs
        public static void PressNote(string message)
        {
            if (HeadsetReadBoard != null || PressMessage == (message ?? "")) return;
            PressMessage = message ?? "";
            Bump();
        }

        // The link is live and fresh
        public static bool FreshLink(float seconds) =>
            HasLink && (DateTime.Now - RenewedAt).TotalSeconds <= seconds && (Current.RmsM < 0f || Current.RmsM <= 0.02f);

        // "to the board" / "to anchor board A"
        public static string ToWhat(string by) =>
            (by ?? "").StartsWith("anchor", StringComparison.Ordinal) ? "to anchor board " + by.Substring(by.Length - 1) : "to the board";

        public static void SetPress(bool read, float boardDifferenceM, string message)
        {
            HeadsetReadBoard = read;
            BoardDifferenceM = boardDifferenceM;
            PressMessage = message ?? "";
            Bump();
        }

        public static void SetWandOnBox(bool on, string at, string message)
        {
            WandOnBox = on;
            WandOnBoxAt = at ?? "";
            WandOnBoxMessage = message ?? "";
            Bump();
        }

        public static bool[] AnchorsSeen { get; private set; } = new bool[3];
        public static string AnchorsSeenLine { get; private set; } = "";

        public static void SetAnchorsSeen(bool[] seen, string line)
        {
            line = line ?? "";
            seen = seen != null && seen.Length == 3 ? seen : new bool[3];
            if (line == AnchorsSeenLine && seen[0] == AnchorsSeen[0] && seen[1] == AnchorsSeen[1] && seen[2] == AnchorsSeen[2]) return;
            AnchorsSeen = (bool[])seen.Clone();
            AnchorsSeenLine = line;
            Bump();
        }

        // Each board's learning, for the Anchor boards card's progress bars
        public enum AnchorWait { None, TooFar, NoFreshReading }
        public static int[] AnchorViews { get; private set; } = new int[3];
        public static int[] AnchorViewsNeeded { get; private set; } = { 5, 5, 5 };
        public static bool[] AnchorLearning { get; private set; } = new bool[3];
        public static AnchorWait[] AnchorWaits { get; private set; } = new AnchorWait[3];

        public static void SetAnchorsLearning(int[] views, int[] needed, bool[] learning, AnchorWait[] waits)
        {
            if (views == null || needed == null || learning == null || waits == null || views.Length != 3 || needed.Length != 3
                || learning.Length != 3 || waits.Length != 3) return;
            bool same = true;
            for (int i = 0; i < 3; i++)
                same &= views[i] == AnchorViews[i] && needed[i] == AnchorViewsNeeded[i] && learning[i] == AnchorLearning[i] && waits[i] == AnchorWaits[i];
            if (same) return;
            AnchorViews = (int[])views.Clone();
            AnchorViewsNeeded = (int[])needed.Clone();
            AnchorLearning = (bool[])learning.Clone();
            AnchorWaits = (AnchorWait[])waits.Clone();
            Bump();
        }

        public static void SetCamera(CameraState state, int boardPoints, Texture picture)
        {
            if (state == Camera && boardPoints == BoardPoints && picture == CameraPicture) return;
            Camera = state;
            BoardPoints = Math.Max(0, Math.Min(BoardPointsAll, boardPoints));
            CameraPicture = picture;
            Bump();
        }

        // Back to nothing known
        public static void Reset()
        {
            Active = false;
            Space = "";
            Current = default;
            State = LinkState.LookAtBox;
            RenewedAt = DateTime.MinValue;
            Refusals = 0;
            HeadsetReadBoard = null;
            BoardDifferenceM = -1f;
            PressMessage = "";
            WandOnBox = false;
            WandOnBoxAt = "";
            WandOnBoxMessage = "";
            Camera = CameraState.Off;
            BoardPoints = 0;
            CameraPicture = null;
            Blending = false;
            AnchorsSeen = new bool[3];
            AnchorsSeenLine = "";
            AnchorViews = new int[3];
            AnchorViewsNeeded = new[] { 5, 5, 5 };
            AnchorLearning = new bool[3];
            AnchorWaits = new AnchorWait[3];
            Bump();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void NewPlay()
        {
            Changed = null;
            Reset();
        }

        static void Bump()
        {
            Version++;
            Changed?.Invoke();
        }

        public static string Chip(out ChipKind kind) => Chip(DateTime.Now, out kind);

        public static string Chip(DateTime now, out ChipKind kind)
        {
            if (!HasLink)
            {
                kind = ChipKind.LookAtBox;
                return "Look at the board";
            }
            if (State == LinkState.Check)
            {
                kind = ChipKind.Check;
                return "Check the link";
            }
            double age = (now - RenewedAt).TotalSeconds;
            if (age < LinkedFreshSeconds)
            {
                kind = ChipKind.Linked;
                return "Linked";
            }
            kind = ChipKind.LinkedAgo;
            int minutes = (int)Math.Floor(age / 60.0);
            return minutes < 60 ? $"Linked {minutes} min ago" : "Linked at " + RenewedAt.ToString("HH:mm", CultureInfo.InvariantCulture);
        }

        // The Calibration card's line
        public static string CardLine() => CardLine(DateTime.Now);

        public static string CardLine(DateTime now)
        {
            if (!HasLink) return "Look at the board: the headset links itself as soon as it sees it.";
            if (State == LinkState.Check) return "The board's views disagreed: an anchor board may have moved. Look at the board, or calibrate again.";
            string ago = Ago(now - RenewedAt);
            return Current.By != null && Current.By.StartsWith("anchor ", StringComparison.Ordinal)
                ? $"Headset linked, renewed from {Current.By} {ago}."
                : $"Headset linked to the board {ago}.";
        }

        static string Ago(TimeSpan span)
        {
            double s = Math.Max(0.0, span.TotalSeconds);
            if (s < 60) return $"{(int)s} s ago";
            if (s < 3600) return $"{(int)(s / 60)} min ago";
            return $"{(int)(s / 3600)} h ago";
        }

        // The link in Unity's axes
        public static bool TryUnityLink(out Pose questRoomInSteamVr)
        {
            questRoomInSteamVr = Pose.identity;
            if (!HasLink) return false;
            questRoomInSteamVr = ToUnity(Current);
            return true;
        }

        public static Pose ToUnity(Link link)
        {
            var r = link.R;
            var m = Matrix4x4.identity;
            float[] f = { 1f, 1f, -1f };
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++) m[i, j] = f[i] * f[j] * r[i * 3 + j];
            var rotation = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1));
            return new Pose(new Vector3(link.T.x, link.T.y, -link.T.z), rotation);
        }

        public static Link FromUnity(Pose questRoomInSteamVr, string at, string by, float rmsM, string space)
        {
            var m = Matrix4x4.Rotate(questRoomInSteamVr.rotation);
            float[] f = { 1f, 1f, -1f };
            var r = new float[9];
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++) r[i * 3 + j] = f[i] * f[j] * m[i, j];
            var p = questRoomInSteamVr.position;
            return new Link { R = r, T = new Vector3(p.x, p.y, -p.z), At = at, By = by, RmsM = rmsM, Space = space };
        }

        public static bool TryQuestToSteamVr(Vector3 quest, out Vector3 steamvr)
        {
            steamvr = quest;
            if (!TryUnityLink(out var l)) return false;
            steamvr = l.position + l.rotation * quest;
            return true;
        }

        public static bool TrySteamVrToQuest(Vector3 steamvr, out Vector3 quest)
        {
            quest = steamvr;
            if (!TryUnityLink(out var l)) return false;
            quest = Quaternion.Inverse(l.rotation) * (steamvr - l.position);
            return true;
        }

        static bool IsFinite(Vector3 v) => !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));

        static bool IsRotation(float[] r)
        {
            for (int i = 0; i < 9; i++)
                if (float.IsNaN(r[i]) || float.IsInfinity(r[i])) return false;
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                {
                    float dot = r[i * 3] * r[j * 3] + r[i * 3 + 1] * r[j * 3 + 1] + r[i * 3 + 2] * r[j * 3 + 2];
                    if (Math.Abs(dot - (i == j ? 1f : 0f)) > 2e-3f) return false;
                }
            float det = r[0] * (r[4] * r[8] - r[5] * r[7]) - r[1] * (r[3] * r[8] - r[5] * r[6]) + r[2] * (r[3] * r[7] - r[4] * r[6]);
            return det > 0.99f;
        }
    }
}
