using System;

namespace XRE.GroupProject
{
    // Plain data and events between the Quest pages and the Quest pieces, beyond the link itself
    public static class QuestSetup
    {
        public enum OtherWay { None, Corners, Wand2 }

        public const int CornersAll = 4;
        public const float WaveAll = 10f;

        // The Calibrate press began
        public static event Action Calibrating;
        public static event Action MeasureWandOnBox;
        public static event Action<OtherWay> StartWay;
        public static event Action StopWay;
        // Status's "Test the headset camera"
        public static event Action TestCamera;
        // The panel's Real room switch
        public static event Action<bool> RealRoomChanged;

        public static void AskCalibrating() => Calibrating?.Invoke();
        public static void AskMeasureWandOnBox() => MeasureWandOnBox?.Invoke();
        public static void AskStartWay(OtherWay way) => StartWay?.Invoke(way);
        public static void AskStopWay() => StopWay?.Invoke();
        public static void AskTestCamera() => TestCamera?.Invoke();

        // B or Y on a Quest controller
        public static event Action Back;
        public static void AskBack() => Back?.Invoke();

        // The voice word "Menu"
        public static event Action MenuHere;
        public static void AskMenuHere() => MenuHere?.Invoke();

        public static float CameraWantedUntil { get; private set; } = -1f;
        public static bool CameraWanted => UnityEngine.Time.unscaledTime < CameraWantedUntil;

        public static void WantCamera(float seconds) =>
            CameraWantedUntil = Math.Max(CameraWantedUntil, UnityEngine.Time.unscaledTime + Math.Max(0f, seconds));

        public static bool RealRoom { get; private set; } = true;

        public static bool SoundHereToo { get; private set; }
        public static event Action<bool> SoundHereTooChanged;

        public static void SetSoundHereToo(bool on)
        {
            if (on == SoundHereToo) return;
            SoundHereToo = on;
            Bump();
            SoundHereTooChanged?.Invoke(on);
        }

        public static bool HeadsetPanelShown { get; set; }

        const string RealRoomKey = "xre_quest_real_room";

        public static void ChooseRealRoom(bool on)
        {
            SetRealRoom(on);
            if (UnityEngine.Application.isBatchMode) return;
            try
            {
                UnityEngine.PlayerPrefs.SetInt(RealRoomKey, on ? 1 : 0);
                UnityEngine.PlayerPrefs.Save();
            }
            catch (Exception) { }
        }

        static bool RememberedRealRoom()
        {
            if (UnityEngine.Application.isBatchMode) return true;
            try { return UnityEngine.PlayerPrefs.GetInt(RealRoomKey, 1) != 0; }
            catch (Exception) { return true; }
        }

        public static void SetRealRoom(bool on)
        {
            if (RealRoom == on) return;
            RealRoom = on;
            Bump();
            RealRoomChanged?.Invoke(on);
        }

        // The other way running, and how far it has come
        public static OtherWay Way { get; private set; }
        public static int CornersDone { get; private set; }
        public static float WaveSeconds { get; private set; }
        public static string WayMessage { get; private set; } = "";

        public static void SetWay(OtherWay way, int cornersDone, float waveSeconds, string message = "")
        {
            Way = way;
            CornersDone = Math.Max(0, Math.Min(CornersAll, cornersDone));
            WaveSeconds = Math.Max(0f, Math.Min(WaveAll, waveSeconds));
            WayMessage = message ?? "";
            Bump();
        }

        public static bool HeadTracked { get; private set; }
        public static int Hands { get; private set; }
        public static float CameraFps { get; private set; }

        public static void SetHeadset(bool tracked, int hands, float cameraFps)
        {
            hands = Math.Max(0, Math.Min(2, hands));
            if (tracked == HeadTracked && hands == Hands && Math.Abs(cameraFps - CameraFps) < 0.5f) return;
            HeadTracked = tracked;
            Hands = hands;
            CameraFps = cameraFps;
            Bump();
        }

        // The headset camera's own words while it gives no picture
        public static string CameraMessage { get; private set; } = "";

        public static void SetCameraMessage(string message)
        {
            message = message ?? "";
            if (message == CameraMessage) return;
            CameraMessage = message;
            Bump();
        }

        public static string WandOnBoxKey { get; private set; } = "";

        public static void SetWandOnBoxKey(string key)
        {
            key = key ?? "";
            if (key == WandOnBoxKey) return;
            WandOnBoxKey = key;
            Bump();
        }

        // The headset reader's reason for giving no headset
        public static string ReaderReason { get; private set; } = "";

        public static void SetReaderReason(string reason)
        {
            reason = reason ?? "";
            if (reason == ReaderReason) return;
            ReaderReason = reason;
            Bump();
        }

        // Where the headset camera's picture shows the board
        public static UnityEngine.Vector2[] BoardPoints { get; private set; } = new UnityEngine.Vector2[0];
        public static UnityEngine.Vector2[] BoardOutline { get; private set; } = new UnityEngine.Vector2[0];

        public static void SetBoardInPicture(UnityEngine.Vector2[] points, UnityEngine.Vector2[] outline)
        {
            BoardPoints = points ?? new UnityEngine.Vector2[0];
            BoardOutline = outline ?? new UnityEngine.Vector2[0];
            Bump();
        }

        // The three letter-size anchor boards
        public const int AnchorsAll = 3;
        public static bool[] AnchorsLearned { get; private set; } = new bool[AnchorsAll];
        public static UnityEngine.Vector2[] AnchorPlaces { get; private set; } = new UnityEngine.Vector2[AnchorsAll];
        public static int AnchorsLearnedCount { get { int n = 0; foreach (bool b in AnchorsLearned) if (b) n++; return n; } }

        public static void SetAnchors(bool[] learned, UnityEngine.Vector2[] places)
        {
            AnchorsLearned = learned != null && learned.Length == AnchorsAll ? learned : new bool[AnchorsAll];
            AnchorPlaces = places != null && places.Length == AnchorsAll ? places : new UnityEngine.Vector2[AnchorsAll];
            Bump();
        }

        public static UnityEngine.Vector2[] TrainingArea { get; private set; } = new UnityEngine.Vector2[0];

        public static void SetTrainingArea(UnityEngine.Vector2[] outline)
        {
            TrainingArea = outline ?? new UnityEngine.Vector2[0];
            Bump();
        }

        // The headset's own boundary in the board room
        public static UnityEngine.Vector2[] Boundary { get; private set; }

        public static void SetBoundary(UnityEngine.Vector2[] outline)
        {
            if (SameOutline(outline, Boundary)) return;
            Boundary = outline;
            Bump();
        }

        public static bool? HeadsetHasBoundary { get; private set; }

        public static void SetHeadsetBoundary(bool? on)
        {
            if (HeadsetHasBoundary == on) return;
            HeadsetHasBoundary = on;
            Bump();
        }

        public static bool BoundarySet => Boundary != null || HeadsetHasBoundary == true;

        public static bool BoundaryMissing => Boundary == null && HeadsetHasBoundary == false;

        // As the Status dot and Room's card show it
        public static bool? BoundaryKnown => BoundarySet ? true : BoundaryMissing ? false : (bool?)null;

        static bool SameOutline(UnityEngine.Vector2[] a, UnityEngine.Vector2[] b)
        {
            if (a == null || b == null) return a == b;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        public static int Controllers { get; private set; }

        public static void SetControllers(int tracked)
        {
            tracked = Math.Max(0, Math.Min(2, tracked));
            if (tracked == Controllers) return;
            Controllers = tracked;
            Bump();
        }

        public static string TrainingAreaWhy { get; private set; } = "";

        public static void SetTrainingAreaWhy(string message)
        {
            message = message ?? "";
            if (message == TrainingAreaWhy) return;
            TrainingAreaWhy = message;
            Bump();
        }

        public static int[] HeadsetMarkers { get; private set; } = new int[0];

        public static void SetHeadsetMarkers(int[] codes)
        {
            var c = codes ?? new int[0];
            Array.Sort(c = (int[])c.Clone());
            if (c.Length == HeadsetMarkers.Length)
            {
                bool same = true;
                for (int i = 0; i < c.Length && same; i++) same = c[i] == HeadsetMarkers[i];
                if (same) return;
            }
            HeadsetMarkers = c;
            Bump();
        }

        public static int Version { get; private set; }
        public static event Action Changed;

        static void Bump()
        {
            Version++;
            Changed?.Invoke();
        }

        // Back to nothing known
        public static void Reset()
        {
            HeadsetMarkers = new int[0];
            TrainingAreaWhy = "";
            RealRoom = true;
            Way = OtherWay.None;
            CornersDone = 0;
            WaveSeconds = 0f;
            WayMessage = "";
            HeadTracked = false;
            Hands = 0;
            CameraFps = 0f;
            WandOnBoxKey = "";
            ReaderReason = "";
            CameraMessage = "";
            BoardPoints = new UnityEngine.Vector2[0];
            BoardOutline = new UnityEngine.Vector2[0];
            AnchorsLearned = new bool[AnchorsAll];
            AnchorPlaces = new UnityEngine.Vector2[AnchorsAll];
            TrainingArea = new UnityEngine.Vector2[0];
            Boundary = null;
            HeadsetHasBoundary = null;
            Controllers = 0;
            HeadsetPanelShown = false;
            SoundHereToo = false;
            CameraWantedUntil = -1f;
            Bump();
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void NewPlay()
        {
            Calibrating = MeasureWandOnBox = StopWay = TestCamera = Back = MenuHere = null;
            StartWay = null;
            RealRoomChanged = null;
            SoundHereTooChanged = null;
            Changed = null;
            Reset();
            RealRoom = RememberedRealRoom();
        }
    }
}
