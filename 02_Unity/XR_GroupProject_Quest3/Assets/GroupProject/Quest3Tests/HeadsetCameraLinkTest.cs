using System;
using System.Globalization;
using System.IO;
using System.Text;
using Meta.XR;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;

namespace XRE.GroupProject.Quest3Tests
{
    // Headset camera check over Link, for the Quest 3 project only
    public class HeadsetCameraLinkTest : MonoBehaviour
    {
        public Vector2Int requestedResolution = new Vector2Int(1280, 960);
        public float panelDistance = 1.0f;
        public float panelWidth = 0.8f;
        [Tooltip("Save pictures with the camera's pose and lens for the marker check.")]
        public bool saveFrames = true;
        public float framesPerSecond = 4f;
        public int maxFrames = 160;

        PassthroughCameraAccess pca;
        Material panelMaterial;
        TextMesh status;
        int images, seconds;
        float since, imagesPerSecond;
        bool saidPlaying, saidStopped;
        string frameFolder;
        int saved;
        float lastSave = -10f;
        Texture2D readback;
        static System.Reflection.PropertyInfo spaceId;

        static string QuestSpace()
        {
            if (spaceId == null)
            {
                var type = Type.GetType("XRE.GroupProject.Quest3Tracking.QuestTrackingSpace, XRE.GroupProject.Quest3Tracking");
                spaceId = type?.GetProperty("Id", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (spaceId == null) return "";
            }
            return (spaceId.GetValue(null) as string ?? "").Replace("\\", "/").Replace("\"", "'");
        }

        void Awake()
        {
            var head = new GameObject("Head camera");
            var cam = head.AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.nearClipPlane = 0.05f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.13f, 0.15f);
            var pose = head.AddComponent<TrackedPoseDriver>();
            pose.positionInput = new InputActionProperty(new InputAction("Head position", InputActionType.Value, "<XRHMD>/centerEyePosition", expectedControlType: "Vector3"));
            pose.rotationInput = new InputActionProperty(new InputAction("Head rotation", InputActionType.Value, "<XRHMD>/centerEyeRotation", expectedControlType: "Quaternion"));
            pose.positionInput.action.Enable();
            pose.rotationInput.action.Enable();

            float height = panelWidth * 0.75f;
            var panel = GameObject.CreatePrimitive(PrimitiveType.Quad);
            panel.name = "Camera panel";
            Destroy(panel.GetComponent<Collider>());
            panel.transform.SetParent(head.transform, false);
            panel.transform.localPosition = new Vector3(0f, -0.05f, panelDistance);
            panel.transform.localScale = new Vector3(panelWidth, height, 1f);
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Texture");
            panelMaterial = new Material(shader) { color = new Color(0.25f, 0.25f, 0.25f) };
            panel.GetComponent<MeshRenderer>().sharedMaterial = panelMaterial;

            var text = new GameObject("Status");
            text.transform.SetParent(head.transform, false);
            text.transform.localPosition = new Vector3(-panelWidth / 2f, -0.05f - height / 2f - 0.02f, panelDistance);
            status = text.AddComponent<TextMesh>();
            status.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.GetComponent<MeshRenderer>().sharedMaterial = status.font.material;
            status.fontSize = 48;
            status.characterSize = 0.006f;
            status.anchor = TextAnchor.UpperLeft;
            status.color = Color.white;

            var camera = new GameObject("Headset camera (left)");
            camera.SetActive(false);
            pca = camera.AddComponent<PassthroughCameraAccess>();
            pca.CameraPosition = PassthroughCameraAccess.CameraPositionType.Left;
            pca.RequestedResolution = requestedResolution;
            camera.SetActive(true);
        }

        void Update()
        {
            bool playing = pca != null && pca.enabled && pca.IsPlaying;
            if (playing)
            {
                var texture = pca.GetTexture();
                if (texture != null && panelMaterial.mainTexture != texture)
                {
                    panelMaterial.mainTexture = texture;
                    panelMaterial.color = Color.white;
                }
                if (pca.IsUpdatedThisFrame) images++;
                if (!saidPlaying)
                {
                    saidPlaying = true;
                    Debug.Log($"[HeadsetCameraLinkTest] camera playing at {pca.CurrentResolution.x} x {pca.CurrentResolution.y}");
                }
            }
            else if (!saidStopped && Time.timeSinceLevelLoad > 5f)
            {
                saidStopped = true;
                Debug.Log($"[HeadsetCameraLinkTest] camera not playing after 5 s. Headset {OVRPlugin.GetSystemHeadsetType()}, supported {PassthroughCameraAccess.IsSupported}, component enabled {pca != null && pca.enabled}");
            }

            since += Time.unscaledDeltaTime;
            if (since >= 1f)
            {
                imagesPerSecond = images / since;
                images = 0;
                since = 0f;
                seconds++;
                if (playing && seconds % 10 == 0) Debug.Log($"[HeadsetCameraLinkTest] {imagesPerSecond:0} images/s");
            }

            var line = new StringBuilder();
            line.AppendLine("Headset: " + OVRPlugin.GetSystemHeadsetType());
            line.AppendLine("Camera access supported: " + (PassthroughCameraAccess.IsSupported ? "yes" : "no"));
            line.Append("Camera playing: " + (playing ? "yes" : "no"));
            if (playing) line.Append($"   {pca.CurrentResolution.x} x {pca.CurrentResolution.y}, {imagesPerSecond:0} images/s");
            if (saveFrames) line.Append($"\nSaved for the marker check: {saved} of {maxFrames}");
            status.text = line.ToString();
        }

        void LateUpdate()
        {
            if (!saveFrames || saved >= maxFrames || pca == null || !pca.enabled || !pca.IsPlaying || !pca.IsUpdatedThisFrame) return;
            if (Time.unscaledTime - lastSave < 1f / Mathf.Max(0.5f, framesPerSecond)) return;
            lastSave = Time.unscaledTime;
            try { SaveFrame(); }
            catch (Exception e)
            {
                saveFrames = false;
                Debug.LogWarning("[HeadsetCameraLinkTest] saving pictures stopped: " + e.Message);
            }
        }

        void SaveFrame()
        {
            var size = pca.CurrentResolution;
            byte[] jpg;
            if (pca.GetTexture() is Texture2D tex && tex.isReadable)
            {
                jpg = tex.EncodeToJPG(90);
            }
            else
            {
                var colors = pca.GetColors();
                if (readback == null || readback.width != size.x || readback.height != size.y)
                    readback = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false);
                readback.SetPixelData(colors, 0);
                readback.Apply(false);
                jpg = readback.EncodeToJPG(90);
            }

            if (frameFolder == null)
            {
                frameFolder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "quest_marker_frames", DateTime.Now.ToString("yyyyMMdd_HHmmss")));
                Directory.CreateDirectory(frameFolder);
                Debug.Log("[HeadsetCameraLinkTest] saving pictures for the marker check to " + frameFolder);
            }

            var pose = pca.GetCameraPose();
            var lens = pca.Intrinsics;
            Vector2 sensor = lens.SensorResolution;
            Vector2 scale = new Vector2(size.x / sensor.x, size.y / sensor.y);
            scale /= Mathf.Max(scale.x, scale.y);
            var crop = new Rect(sensor.x * (1f - scale.x) * 0.5f, sensor.y * (1f - scale.y) * 0.5f, sensor.x * scale.x, sensor.y * scale.y);
            var pp = new Vector2(lens.PrincipalPoint.x, sensor.y - lens.PrincipalPoint.y);
            float fx = lens.FocalLength.x * size.x / crop.width;
            float fy = lens.FocalLength.y * size.y / crop.height;
            float cx = (pp.x - crop.x) * size.x / crop.width - 0.5f;
            float cy = size.y - (pp.y - crop.y) * size.y / crop.height - 0.5f;
            Vector3 checkWorld = pose.position + pose.rotation * new Vector3(0.1f, 0.05f, 1f);
            Vector2 checkViewport = pca.WorldToViewportPoint(checkWorld, pose);

            string name = $"frame_{saved:000}.jpg";
            File.WriteAllBytes(Path.Combine(frameFolder, name), jpg);
            var c = CultureInfo.InvariantCulture;
            string json = string.Format(c,
                "{{\"i\":{0},\"file\":\"{1}\",\"t\":{2:R},\"stamp\":\"{3:o}\",\"w\":{4},\"h\":{5},\"K\":[{6:R},{7:R},{8:R},{9:R}]," +
                "\"pos\":[{10:R},{11:R},{12:R}],\"rot\":[{13:R},{14:R},{15:R},{16:R}],\"focal\":[{17:R},{18:R}],\"pp\":[{19:R},{20:R}]," +
                "\"sensor\":[{21},{22}],\"check\":{{\"world\":[{23:R},{24:R},{25:R}],\"viewport\":[{26:R},{27:R}]}},\"space\":\"{28}\"}}",
                saved, name, Time.realtimeSinceStartupAsDouble, pca.Timestamp, size.x, size.y, fx, fy, cx, cy,
                pose.position.x, pose.position.y, pose.position.z, pose.rotation.x, pose.rotation.y, pose.rotation.z, pose.rotation.w,
                lens.FocalLength.x, lens.FocalLength.y, lens.PrincipalPoint.x, lens.PrincipalPoint.y, lens.SensorResolution.x, lens.SensorResolution.y,
                checkWorld.x, checkWorld.y, checkWorld.z, checkViewport.x, checkViewport.y, QuestSpace());
            File.AppendAllText(Path.Combine(frameFolder, "frames.jsonl"), json + "\n");
            saved++;
            if (saved == maxFrames) Debug.Log($"[HeadsetCameraLinkTest] saved {saved} pictures for the marker check");
        }
    }
}
