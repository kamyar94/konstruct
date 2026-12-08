using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Meta.XR;
using Unity.Collections;
using UnityEngine;
using XRE.GroupProject.Quest3Tracking;

namespace XRE.GroupProject.Quest3
{
    // One picture from the Quest's left colour camera, with the camera's pose and lens at that picture
    public struct QuestCameraFrame
    {
        public int Index;
        public Texture Texture;            // the camera's texture
        public int Width, Height;
        // Lens in pixels of the picture as seen upright
        public float Fx, Fy, Cx, Cy;
        public Pose PoseTracking;          // the camera in Unity's tracking space
        public DateTime Timestamp;
        public double Time;
        public string Space;               // QuestTrackingSpace.Id
        public bool Still;
        public int Number => Index;
    }

    [DefaultExecutionOrder(100)]
    public sealed class QuestCameraFeed : MonoBehaviour
    {
        public const float StillMetres = 0.02f, StillDegrees = 2f;
        public const float RetrySeconds = 3f;

        // For tests
        public static Func<bool> SimulatedSessionReady;
        // For tests
        public static Func<float> SimulatedTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            SimulatedSessionReady = null;
            SimulatedTime = null;
        }

        static float Now => SimulatedTime != null ? SimulatedTime() : Time.unscaledTime;

        public static bool SessionReady() => SimulatedSessionReady != null ? SimulatedSessionReady() : QuestSession.FocusedNow;

        [SerializeField] Vector2Int resolution = new Vector2Int(1280, 960);
        [Tooltip("Pictures a second handed over at most (FrameReady, Latest).")]
        [SerializeField] float maxRate = 15f;

        public static QuestCameraFeed Instance { get; private set; }

        public string State { get; private set; } = "off";
        // What State means, in plain words for the menu
        public string Message { get; private set; } = "The headset camera is off.";
        public float ImagesPerSecond { get; private set; }
        public bool HasLatest { get; private set; }
        public QuestCameraFrame Latest { get; private set; }
        public float MaxRate { get => maxRate; set => maxRate = Mathf.Max(0.5f, value); }
        public event Action<QuestCameraFrame> FrameReady;

        readonly HashSet<object> owners = new HashSet<object>();
        PassthroughCameraAccess pca;
        GameObject pcaObject;
        float startedAt, lastHanded = -10f, rateSince;
        int rateCount, index;
        float retryAt;
        bool wasReady;
        int failures;
        Pose lastPose;
        bool hasLastPose;
        Texture2D readback;

        string saveFolder;
        int saved, saveMax;
        float saveEvery, lastSaved = -10f;

        // The feed, made on first use
        public static QuestCameraFeed Ensure()
        {
            if (Instance != null) return Instance;
            var found = FindFirstObjectByType<QuestCameraFeed>();
            return found != null ? found : new GameObject("Quest Camera Feed").AddComponent<QuestCameraFeed>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            StopSaving();
        }

        // Holds the camera on for this owner
        public void Request(object owner)
        {
            if (owner == null) return;
            owners.Add(owner);
            Run(true);
        }

        // Lets go of the camera for this owner
        public void Release(object owner)
        {
            if (owner != null) owners.Remove(owner);
            if (owners.Count == 0) Run(false);
        }

        public bool Held => owners.Count > 0;

        float wantedUntil = -1f;
        static readonly object Lease = new object();

        // Keeps the camera on for this many seconds more
        public void Want(float seconds)
        {
            wantedUntil = Mathf.Max(wantedUntil, Now + Mathf.Max(0f, seconds));
            Request(Lease);
        }

        // The latest picture handed over, when there is one
        public bool TryLatest(out QuestCameraFrame frame)
        {
            frame = Latest;
            return HasLatest && pca != null;
        }

        void Run(bool on)
        {
            if (on && pca == null)
            {
                if (SessionReady() && Now >= retryAt) StartCamera();
                else if (State == "off") Set("starting", WaitingWords);
            }
            else if (!on && State != "off")
            {
                StopCamera();
                Set("off", "The headset camera is off.");
            }
        }

        const string WaitingWords = "The headset camera starts once the headset is on and in Link.";

        void StartCamera()
        {
            pcaObject = new GameObject("Headset camera (left)");
            pcaObject.transform.SetParent(transform, false);
            pcaObject.SetActive(false);
            pca = pcaObject.AddComponent<PassthroughCameraAccess>();
            pca.CameraPosition = PassthroughCameraAccess.CameraPositionType.Left;
            pca.RequestedResolution = resolution;
            pcaObject.SetActive(true);
            startedAt = Now;
            wasReady = true;
            hasLastPose = false;
            Set("starting", "The headset camera is starting.");
        }

        void StopCamera()
        {
            if (pcaObject != null)
            {
                pcaObject.SetActive(false);
                if (Application.isPlaying) Destroy(pcaObject);
                else DestroyImmediate(pcaObject);
            }
            pca = null;
            pcaObject = null;
            HasLatest = false;
            ImagesPerSecond = 0f;
        }

        // Meta's camera component while the feed has one
        public PassthroughCameraAccess CameraAccess => pca;
        public int Failures => failures;

        void Set(string state, string message)
        {
            State = state;
            Message = message;
        }

        void LateUpdate() => Tick();

        // One frame of the feed
        public void Tick()
        {
            float now = Now;
            if (wantedUntil >= 0f && now >= wantedUntil)
            {
                wantedUntil = -1f;
                Release(Lease);
            }
            bool ready = SessionReady();
            bool regained = ready && !wasReady;
            wasReady = ready;
            if (!Held) return;

            if (pca != null && !pca.enabled)
            {
                StopCamera();
                failures++;
                retryAt = now + RetrySeconds;
                Set("failed", "The headset camera did not start: is the headset on in Link, with passthrough over Link on? Trying again.");
                if (Application.isPlaying)
                    Debug.LogWarning($"[QuestCameraFeed] The headset camera did not start (try {failures}): trying again in {RetrySeconds:0} s.");
            }
            if (pca != null && regained && !pca.IsPlaying)
                StopCamera();                     // the headset is back in focus
            if (pca == null)
            {
                if (regained) retryAt = now;
                if (ready && now >= retryAt)
                {
                    if (Application.isPlaying)
                        Debug.Log(failures > 0 ? $"[QuestCameraFeed] Trying the headset camera again (after {failures} that did not start)."
                                               : "[QuestCameraFeed] The headset is in focus: starting the headset camera.");
                    StartCamera();
                }
                else if (!ready && State != "failed") Set("starting", WaitingWords);
                return;
            }
            if (!pca.IsPlaying)
            {
                if (now - startedAt > 5f)
                    Set(PassthroughCameraAccess.IsSupported ? "starting" : "unsupported",
                        PassthroughCameraAccess.IsSupported ? "The headset camera is still starting." : "This headset has no camera access (Quest 3 or 3S over Link).");
                return;
            }
            if (OVRPlugin.GetSystemHeadsetType() == OVRPlugin.SystemHeadset.None)
                Set("test pattern", "No headset session: the picture is Meta's test pattern. Is the Meta XR feature on, and the headset in Link?");
            else
                Set("playing", "The headset camera is on.");

            if (!pca.IsUpdatedThisFrame) return;
            rateCount++;
            if (now - rateSince >= 1f)
            {
                ImagesPerSecond = rateCount / (now - rateSince);
                rateCount = 0;
                rateSince = now;
            }
            bool hand = now - lastHanded >= 1f / Mathf.Max(0.5f, maxRate);
            bool save = saveFolder != null && saved < saveMax && now - lastSaved >= saveEvery;
            if (!hand && !save) return;

            var frame = MakeFrame();
            if (hand)
            {
                lastHanded = now;
                Latest = frame;
                HasLatest = true;
                FrameReady?.Invoke(frame);
            }
            if (save)
            {
                lastSaved = now;
                try { SaveFrame(frame); }
                catch (Exception e)
                {
                    Debug.LogWarning("[QuestCameraFeed] saving pictures stopped: " + e.Message);
                    StopSaving();
                }
            }
        }

        QuestCameraFrame MakeFrame()
        {
            var size = pca.CurrentResolution;
            var pose = pca.GetCameraPose();
            Lens(pca.Intrinsics, size, out float fx, out float fy, out float cx, out float cy);
            bool still = hasLastPose && Vector3.Distance(pose.position, lastPose.position) < StillMetres
                         && Quaternion.Angle(pose.rotation, lastPose.rotation) < StillDegrees;
            lastPose = pose;
            hasLastPose = true;
            return new QuestCameraFrame
            {
                Index = index++, Texture = pca.GetTexture(), Width = size.x, Height = size.y, Fx = fx, Fy = fy, Cx = cx, Cy = cy,
                PoseTracking = pose, Timestamp = pca.Timestamp, Time = UnityEngine.Time.realtimeSinceStartupAsDouble,
                Space = QuestTrackingSpace.Id, Still = still,
            };
        }

        public static void Lens(PassthroughCameraAccess.CameraIntrinsics lens, Vector2Int size, out float fx, out float fy, out float cx, out float cy)
        {
            Vector2 sensor = lens.SensorResolution;
            var scale = new Vector2(size.x / sensor.x, size.y / sensor.y);
            scale /= Mathf.Max(scale.x, scale.y);
            var crop = new Rect(sensor.x * (1f - scale.x) * 0.5f, sensor.y * (1f - scale.y) * 0.5f, sensor.x * scale.x, sensor.y * scale.y);
            var pp = new Vector2(lens.PrincipalPoint.x, sensor.y - lens.PrincipalPoint.y);
            fx = lens.FocalLength.x * size.x / crop.width;
            fy = lens.FocalLength.y * size.y / crop.height;
            cx = (pp.x - crop.x) * size.x / crop.width - 0.5f;
            cy = size.y - (pp.y - crop.y) * size.y / crop.height - 0.5f;
        }

        // The latest picture as a JPG
        public byte[] EncodeJpg(int quality = 90)
        {
            if (pca == null || !pca.IsPlaying) return null;
            if (pca.GetTexture() is Texture2D tex && tex.isReadable) return tex.EncodeToJPG(quality);
            var size = pca.CurrentResolution;
            if (readback == null || readback.width != size.x || readback.height != size.y)
                readback = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false);
            readback.SetPixelData(pca.GetColors(), 0);
            readback.Apply(false);
            return readback.EncodeToJPG(quality);
        }

        // The latest picture's pixels
        public NativeArray<Color32> Colors() => pca != null && pca.IsPlaying ? pca.GetColors() : default;

        // Saves pictures to folder for the Python tools
        public void StartSaving(string folder, float fps = 4f, int max = 160)
        {
            Directory.CreateDirectory(folder);
            saveFolder = folder;
            saved = 0;
            saveMax = Mathf.Max(1, max);
            saveEvery = 1f / Mathf.Max(0.5f, fps);
            lastSaved = -10f;
        }

        public void StopSaving() => saveFolder = null;
        public int Saved => saved;
        public string SaveFolder => saveFolder;

        void SaveFrame(QuestCameraFrame f)
        {
            byte[] jpg = EncodeJpg(90);
            if (jpg == null) return;
            string name = $"frame_{saved:000}.jpg";
            File.WriteAllBytes(Path.Combine(saveFolder, name), jpg);
            var lens = pca.Intrinsics;
            Vector3 checkWorld = f.PoseTracking.position + f.PoseTracking.rotation * new Vector3(0.1f, 0.05f, 1f);
            Vector2 checkViewport = pca.WorldToViewportPoint(checkWorld, f.PoseTracking);
            var c = CultureInfo.InvariantCulture;
            string json = string.Format(c,
                "{{\"i\":{0},\"file\":\"{1}\",\"t\":{2:R},\"stamp\":\"{3:o}\",\"w\":{4},\"h\":{5},\"K\":[{6:R},{7:R},{8:R},{9:R}]," +
                "\"pos\":[{10:R},{11:R},{12:R}],\"rot\":[{13:R},{14:R},{15:R},{16:R}],\"focal\":[{17:R},{18:R}],\"pp\":[{19:R},{20:R}]," +
                "\"sensor\":[{21},{22}],\"check\":{{\"world\":[{23:R},{24:R},{25:R}],\"viewport\":[{26:R},{27:R}]}},\"space\":\"{28}\"}}",
                saved, name, f.Time, f.Timestamp, f.Width, f.Height, f.Fx, f.Fy, f.Cx, f.Cy,
                f.PoseTracking.position.x, f.PoseTracking.position.y, f.PoseTracking.position.z,
                f.PoseTracking.rotation.x, f.PoseTracking.rotation.y, f.PoseTracking.rotation.z, f.PoseTracking.rotation.w,
                lens.FocalLength.x, lens.FocalLength.y, lens.PrincipalPoint.x, lens.PrincipalPoint.y, lens.SensorResolution.x, lens.SensorResolution.y,
                checkWorld.x, checkWorld.y, checkWorld.z, checkViewport.x, checkViewport.y, (f.Space ?? "").Replace("\\", "/").Replace("\"", "'"));
            File.AppendAllText(Path.Combine(saveFolder, "frames.jsonl"), json + "\n");
            saved++;
        }
    }
}
