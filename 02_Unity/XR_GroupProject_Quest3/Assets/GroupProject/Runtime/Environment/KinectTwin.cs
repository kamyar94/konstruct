using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;

namespace XRE.GroupProject
{
    // Remembers each sensor's last real place in tracking space so it can be drawn greyed
    public static class TwinMemory
    {
        [Serializable]
        sealed class Entry
        {
            public string name = "";
            public float[] p = new float[3];
            public float[] q = new float[4];
            public string setup = "";
            public string saved = "";
        }

        [Serializable]
        sealed class File
        {
            public List<Entry> sensors = new List<Entry>();
        }

        public static string OverridePath;
        public static string DefaultPath => OverridePath ?? Path.Combine(TutorialStore.DataRoot, "Calibration", "twin_last.json");

        static File file;
        static string loadedFrom;
        static float lastSave = float.NegativeInfinity;
        static bool dirty;

        static File Data()
        {
            string path = DefaultPath;
            if (file != null && loadedFrom == path) return file;
            loadedFrom = path;
            file = new File();
            try
            {
                if (System.IO.File.Exists(path)) file = JsonUtility.FromJson<File>(System.IO.File.ReadAllText(path)) ?? new File();
            }
            catch (Exception e) { Debug.LogWarning("[XRE] The sensors' last places could not be read: " + e.Message); }
            file.sensors ??= new List<Entry>();
            return file;
        }

        // The room setup the poses belong to
        public static string SetupOverride;
        static string Setup => SetupOverride ?? (SteamVrReader.Active != null ? SteamVrReader.Active.BoundsSetup : "");

        public static List<string> Names()
        {
            var names = new List<string>();
            foreach (var e in Data().sensors) names.Add(e.name);
            return names;
        }

        // The sensor's last placed pose under the current room setup
        public static bool TryGet(string name, out Pose pose)
        {
            pose = default;
            var e = Data().sensors.Find(x => x.name == name);
            if (e == null || e.p == null || e.p.Length < 3 || e.q == null || e.q.Length < 4) return false;
            string now = Setup;
            if (now.Length > 0 && e.setup.Length > 0 && now != e.setup) return false;
            pose = new Pose(new Vector3(e.p[0], e.p[1], e.p[2]), new Quaternion(e.q[0], e.q[1], e.q[2], e.q[3]).normalized);
            return true;
        }

        // Keeps a placed pose
        public static void Remember(string name, Pose pose)
        {
            var data = Data();
            var e = data.sensors.Find(x => x.name == name);
            if (e != null && TryGet(name, out Pose was) && (was.position - pose.position).magnitude < 0.005f && Quaternion.Angle(was.rotation, pose.rotation) < 0.5f)
            {
                if (dirty) Flush(false);
                return;
            }
            if (e == null) data.sensors.Add(e = new Entry { name = name });
            e.p = new[] { pose.position.x, pose.position.y, pose.position.z };
            e.q = new[] { pose.rotation.x, pose.rotation.y, pose.rotation.z, pose.rotation.w };
            e.setup = Setup;
            e.saved = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            dirty = true;
            Flush(false);
        }

        public static void Flush(bool now)
        {
            if (!dirty || (!now && Time.unscaledTime - lastSave < 3f)) return;
            if (Application.isBatchMode && OverridePath == null) { dirty = false; return; }
            lastSave = Time.unscaledTime;
            dirty = false;
            try
            {
                string path = DefaultPath;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                System.IO.File.WriteAllText(path, JsonUtility.ToJson(Data(), true));
            }
            catch (Exception e) { Debug.LogWarning("[XRE] The sensors' last places could not be saved: " + e.Message); }
        }

        public static void Reset()
        {
            file = null;
            loadedFrom = null;
            dirty = false;
        }
    }

    // The real Kinect in the room's real layer
    public sealed class KinectTwin : MonoBehaviour
    {
        public const string NotPlacedText = "Not placed", MemoryName = "Kinect";
        // Placed relative to the Kinect, but not in the room's space
        public const string NotInRoomText = "Not in your room yet";
        public const string NotInRoomTag = NotInRoomText + "\n<size=72%>Calibrate on the main menu</size>";

        [SerializeField] Transform sensor;     // Kinect space
        [SerializeField] Transform pole;
        [SerializeField] TextMeshPro tag;
        [SerializeField] Material dim;
        [SerializeField] TMP_FontAsset font;
        [SerializeField] Material plate;

        RoomAligner aligner;
        readonly List<(Renderer r, Material m)> looks = new List<(Renderer, Material)>();
        bool dimmed, shown = true;

        public static KinectTwin Active { get; private set; }
        public bool Placed { get; private set; }
        public bool Shown => shown;
        public Transform Sensor => sensor;
        public Pose Pose { get; private set; }

        public static Vector3 LensOnSensor => KinectCalibration.ToUnity(CameraPlaces.ColourOffset) + new Vector3(0f, 0f, 0.037f);

        void Awake()
        {
            Active = this;
            if (sensor == null) sensor = transform.Find("Sensor");
            if (pole == null) pole = transform.Find("Stand");
            foreach (var r in GetComponentsInChildren<Renderer>(true)) looks.Add((r, r.sharedMaterial));
            if (tag == null) tag = GetComponentInChildren<TextMeshPro>(true);
            if (tag == null) tag = MakeTag();
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
        }

        TextMeshPro MakeTag()
        {
            var go = new GameObject("Not Placed Tag", typeof(TextMeshPro));
            go.transform.SetParent(transform, false);
            var t = go.GetComponent<TextMeshPro>();
            if (font != null) t.font = font;
            t.text = NotInRoomTag;
            t.fontSize = 1.1f;
            t.fontStyle = FontStyles.Bold;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.color = new Color(1f, 0.78f, 0.35f, 1f);
            t.rectTransform.sizeDelta = new Vector2(0.64f, 0.16f);
            var back = GameObject.CreatePrimitive(PrimitiveType.Cube);
            back.name = "Plate";
            Destroy(back.GetComponent<Collider>());
            back.transform.SetParent(go.transform, false);
            back.transform.localPosition = new Vector3(0f, 0f, 0.004f);
            back.transform.localScale = new Vector3(0.60f, 0.15f, 0.004f);
            var r = back.GetComponent<MeshRenderer>();
            if (plate != null) r.sharedMaterial = plate;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);
            return t;
        }

        void Start() => aligner = FindFirstObjectByType<RoomAligner>();

        public enum Look { Placed, NotPlaced, Hidden }

        // What the twin shows for the current calibration
        public static Look Decide(KinectCalibration current, out Pose pose)
        {
            if (current != null)
            {
                pose = new Pose(current.translation, current.rotation);
                return Look.Placed;
            }
            return TwinMemory.TryGet(MemoryName, out pose) ? Look.NotPlaced : Look.Hidden;
        }

        void LateUpdate()
        {
            var look = Decide(aligner != null ? aligner.CurrentCalibration : null, out Pose pose);
            Placed = look == Look.Placed;
            Show(look != Look.Hidden);
            if (look != Look.Hidden)
            {
                Pose = pose;
                Lay(pose);
                Dim(look == Look.NotPlaced);
                if (Placed) TwinMemory.Remember(MemoryName, pose);
            }
            FaceTag();
        }

        void Show(bool on)
        {
            if (shown == on) return;
            shown = on;
            foreach (Transform c in transform)
                c.gameObject.SetActive(on && !(CeilingMounts.Active != null && CeilingMounts.IsFloorPart(c.name)));
        }

        // The sensor at the pose, the pole from the floor up to it
        void Lay(Pose pose)
        {
            if (sensor != null)
            {
                sensor.localPosition = pose.position;
                sensor.localRotation = pose.rotation;
            }
            if (pole != null)
            {
                float h = Mathf.Max(0.05f, pose.position.y - 0.04f);
                pole.localPosition = new Vector3(pose.position.x, h / 2f, pose.position.z);
                pole.localRotation = Quaternion.identity;
                pole.localScale = new Vector3(pole.localScale.x, h, pole.localScale.z);
            }
            if (tag != null) tag.transform.localPosition = pose.position + new Vector3(0f, 0.17f, 0f);
        }

        void Dim(bool on)
        {
            if (dimmed == on && (tag == null || tag.gameObject.activeSelf == on)) return;
            dimmed = on;
            foreach (var (r, m) in looks) if (r != null) r.sharedMaterial = on && dim != null ? dim : m;
            if (tag != null)
            {
                tag.text = NotInRoomTag;
                tag.gameObject.SetActive(on);
            }
        }

        void FaceTag()
        {
            Camera cam = Camera.main;
            if (tag == null || cam == null || !tag.gameObject.activeInHierarchy) return;
            Vector3 away = tag.transform.position - cam.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude > 1e-6f) tag.transform.rotation = Quaternion.LookRotation(away, Vector3.up);
        }
    }
}
