using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace XRE.GroupProject.Quest3
{
    // What the Quest rig tells the laptop menu and the panel
    [DefaultExecutionOrder(-55)]
    public sealed class QuestStatus : MonoBehaviour
    {
        public const float ReaderHoldSeconds = 1f, TestCameraSeconds = 30f;

        public const float BoundarySeconds = 2f;

        float readerAt = -10f, boundaryAt;
        static readonly List<XRInputSubsystem> inputs = new List<XRInputSubsystem>();
        static readonly List<Vector3> boundaryPoints = new List<Vector3>();

        // The headset's play area in the board room
        static Vector2[] BoundaryInBoardRoom()
        {
            var rig = QuestRig.Instance;
            inputs.Clear();
            SubsystemManager.GetSubsystems(inputs);
            foreach (var input in inputs)
            {
                boundaryPoints.Clear();
                if (!input.running || !input.TryGetBoundaryPoints(boundaryPoints) || boundaryPoints.Count < 3) continue;
                var outline = new Vector2[boundaryPoints.Count];
                for (int i = 0; i < outline.Length; i++)
                {
                    Vector3 p = boundaryPoints[i];
                    if (rig != null) p = rig.TrackingSpace.InverseTransformPoint(rig.QuestRoom.TransformPoint(p));
                    outline[i] = new Vector2(p.x, p.z);
                }
                return outline;
            }
            return null;
        }

        // Two outlines alike to within a centimetre
        public static bool SameOutline(Vector2[] a, Vector2[] b)
        {
            if (a == null || b == null) return a == b;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if ((a[i] - b[i]).sqrMagnitude > 1e-4f) return false;
            return true;
        }
        int lastVersion = -1;
        static readonly List<InputDevice> heads = new List<InputDevice>();

        void Awake()
        {
            HeadsetLinkStatus.Active = true;
            QuestSetup.RealRoomChanged += FollowRealRoom;
            QuestSetup.TestCamera += TestCamera;
        }

        void Start() => FollowRealRoom(QuestSetup.RealRoom);

        void OnDestroy()
        {
            QuestSetup.RealRoomChanged -= FollowRealRoom;
            QuestSetup.TestCamera -= TestCamera;
        }

        static void FollowRealRoom(bool on)
        {
            if (QuestPassthrough.Instance != null) QuestPassthrough.Instance.SetOn(on);
        }

        static void TestCamera()
        {
            var feed = QuestCameraFeed.Instance;
            if (feed != null) feed.Want(TestCameraSeconds);
        }

        static bool HeadTracked()
        {
            heads.Clear();
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.HeadMounted, heads);
            foreach (var d in heads)
                if (d.isValid && d.TryGetFeatureValue(CommonUsages.isTracked, out bool t) && t) return true;
            return false;
        }

        void Update()
        {
            var feed = QuestCameraFeed.Instance;
            var hands = QuestHands.Instance;
            if (feed != null && QuestSetup.CameraWanted) feed.Want(QuestSetup.CameraWantedUntil - Time.unscaledTime);
            QuestSetup.SetHeadset(HeadTracked(), hands != null ? hands.Seen : 0, feed != null ? feed.ImagesPerSecond : 0f);
            QuestSetup.SetControllers((QuestHands.ControllerTracked(true) ? 1 : 0) + (QuestHands.ControllerTracked(false) ? 1 : 0));
            if (Time.unscaledTime >= boundaryAt)
            {
                boundaryAt = Time.unscaledTime + BoundarySeconds;
                var outline = BoundaryInBoardRoom();
                if (!SameOutline(outline, QuestSetup.Boundary)) QuestSetup.SetBoundary(outline);
            }
            QuestSetup.SetCameraMessage(feed == null ? "No headset camera in this scene."
                                        : feed.HasLatest && feed.State == "playing" ? "" : feed.Message);

            var state = HeadsetLinkStatus.Camera;
            if (HeadsetLinkStatus.Version != lastVersion
                && (state == HeadsetLinkStatus.CameraState.PartOfBoard || state == HeadsetLinkStatus.CameraState.SeesBoard))
                readerAt = Time.unscaledTime;
            if (Time.unscaledTime - readerAt > ReaderHoldSeconds)
            {
                if (feed == null || !feed.Held) HeadsetLinkStatus.SetCamera(HeadsetLinkStatus.CameraState.Off, 0, null);
                else if (!feed.HasLatest) HeadsetLinkStatus.SetCamera(HeadsetLinkStatus.CameraState.Waiting, 0, null);
                else HeadsetLinkStatus.SetCamera(HeadsetLinkStatus.CameraState.NoBoard, 0, feed.Latest.Texture);
            }
            else if (feed != null && feed.HasLatest && HeadsetLinkStatus.CameraPicture != feed.Latest.Texture)
            {
                HeadsetLinkStatus.SetCamera(HeadsetLinkStatus.Camera, HeadsetLinkStatus.BoardPoints, feed.Latest.Texture);
            }
            lastVersion = HeadsetLinkStatus.Version;
        }
    }
}
