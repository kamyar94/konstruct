using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Threading;
using UnityEngine;
using UnityEngine.InputSystem;

namespace XRE.GroupProject
{
    // 05_Data/Settings/ar.json
    [Serializable]
    public sealed class ArSettings
    {
        public bool swap_eyes;                    // each eye shows the other side's camera
        public float gain = 1.0f;
        public float give_up_seconds = 8f;
        public string room_camera = "Kinect colour";
        public int room_camera_width = 960;
        public float room_camera_fps = 15f;
        // The headset's cameras through the camera reader, a process of its own
        public string reader_python = "D:/Caches/venvs/instanthmr_quest3/Scripts/python.exe";
        public string reader_script = "03_Tools/HeadsetCamera/headset_camera_reader.py";
        public bool full_size = true;
        public string capture_pose = "exposure";
        public float keep_seconds = 8f;
        // The surfaces the pictures are projected onto
        public string floor = "steamvr";
        public float floor_size_m = 16f;
        public float backdrop_m = 3.5f;
        public bool kinect_surfaces = true;
        public string surfaces_url = "http://127.0.0.1:18496";
        public string surfaces_exe = "03_Tools/RoomSurfaces/bin/RoomSurfaces.exe";
        public bool surfaces_start = true;
        public float surfaces_seconds = 2f;
        public bool surfaces_outline;
        public float blind_band_rad = 0.66f;
        public float edge_soft_rad = 0.04f;
        public float unseen_brightness = 0.03f;   // what neither camera saw
        // A steady brightness and colour
        public bool auto_gain = true;
        public float target_brightness = 0.45f;
        public float gain_min = 0.85f;
        public float gain_max = 1.5f;
        public float white_balance = 0.5f;
        public bool skip_flashes = true;
        // Frame times in the log every this many seconds
        public float timing_log_seconds = 10f;
        public float compare_seconds;

        public static string DefaultPath => Path.Combine(TutorialStore.DataRoot, "Settings", "ar.json");

        public static ArSettings Load()
        {
            try
            {
                if (File.Exists(DefaultPath)) return JsonUtility.FromJson<ArSettings>(File.ReadAllText(DefaultPath)) ?? new ArSettings();
                Directory.CreateDirectory(Path.GetDirectoryName(DefaultPath));
                File.WriteAllText(DefaultPath, JsonUtility.ToJson(new ArSettings(), true));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] ar.json not read: " + e.Message);
            }
            return new ArSettings();
        }
    }

    // The real room in the headset
    public sealed class PassthroughView : MonoBehaviour
    {
        static readonly int IdY = Shader.PropertyToID("_PicY"), IdU = Shader.PropertyToID("_PicU"), IdV = Shader.PropertyToID("_PicV"),
            IdW2C0 = Shader.PropertyToID("_WorldToCam0"), IdW2C1 = Shader.PropertyToID("_WorldToCam1"),
            IdLens0 = Shader.PropertyToID("_Lens0"), IdLens1 = Shader.PropertyToID("_Lens1"),
            IdValid0 = Shader.PropertyToID("_Valid0"), IdValid1 = Shader.PropertyToID("_Valid1"),
            IdSize = Shader.PropertyToID("_PicSize"), IdEyes = Shader.PropertyToID("_EyeCamera"),
            IdColour = Shader.PropertyToID("_Colour"), IdShift = Shader.PropertyToID("_UVShift"), IdDepth = Shader.PropertyToID("_DepthScale");

        ArSettings settings;
        HeadsetCameraReader cam;
        Transform space;
        Material mat;
        GameObject floor, backdrop;
        RoomSurfacesView surfaces;
        float lastPicture = -100f, lastSmooth = -1f;
        float gainSmooth = 1f;
        Vector2 uvSmooth;
        readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();

        public HeadsetCameraReader Camera => cam;
        public RoomSurfacesView Surfaces => surfaces;
        public Material Material => mat;
        public bool Showing { get; private set; }
        // Hidden on purpose
        public bool Suppressed { get; set; }
        public bool Waiting => cam != null && cam.Status == HeadsetCamera.State.Running && Time.unscaledTime - lastPicture > settings.keep_seconds;
        public float PictureAge => Time.unscaledTime - lastPicture;
        public float FloorHeight { get; private set; }
        public float Gain => gainSmooth * settings.gain;
        // The main thread's time for the pass-through this frame
        public float MainThreadMs { get; private set; }

        public void Init(Transform trackingSpace, ArSettings s)
        {
            space = trackingSpace;
            settings = s;
        }

        void OnEnable()
        {
            settings ??= ArSettings.Load();
            cam = new HeadsetCameraReader(settings);
            cam.Start();
        }

        // The material and the surfaces, made on the first frame
        bool Build()
        {
            if (mat != null) return true;
            if (shaderMissing) return false;
            var shader = Resources.Load<Shader>("PassthroughProjected");
            if (shader == null) shader = Shader.Find("XRE/PassthroughProjected");
            if (shader == null)
            {
                shaderMissing = true;
                Debug.LogWarning("[XRE] The pass-through shader is missing.");
                return false;
            }
            mat = new Material(shader) { name = "Headset Cameras Projected" };
            floor = Surface("Real Floor", ArProjection.FloorMesh(settings.floor_size_m), space);
            var rest = floor.AddComponent<BoxCollider>();
            rest.size = new Vector3(settings.floor_size_m, 0.04f, settings.floor_size_m);
            rest.center = new Vector3(0f, -0.02f, 0f);
            backdrop = Surface("Room Backdrop", ArProjection.SphereMesh(), null);
            if (settings.kinect_surfaces)
            {
                surfaces = gameObject.AddComponent<RoomSurfacesView>();
                surfaces.Init(space, settings, mat);
            }
            return true;
        }

        bool shaderMissing;

        GameObject Surface(string name, Mesh mesh, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.SetActive(false);
            return go;
        }

        void OnDisable()
        {
            cam?.Dispose();
            cam = null;
            if (surfaces != null) Destroy(surfaces);
            surfaces = null;
            if (floor != null) Destroy(floor);
            if (backdrop != null) Destroy(backdrop);
            if (mat != null) Destroy(mat);
            mat = null;
            Showing = false;
        }

        void LateUpdate()
        {
            if (cam == null || !Build()) return;
            watch.Restart();
            if (!Suppressed && cam.Upload())
            {
                lastPicture = Time.unscaledTime;
                Steady();
            }
            Showing = cam.Status == HeadsetCamera.State.Running && cam.PlaneY != null && Time.unscaledTime - lastPicture < settings.keep_seconds;
            bool draw = Showing && !Suppressed;
            if (floor.activeSelf != draw) floor.SetActive(draw);
            if (backdrop.activeSelf != draw) backdrop.SetActive(draw);
            if (surfaces != null) surfaces.Visible = draw;
            if (draw) Apply();
            MainThreadMs = (float)watch.Elapsed.TotalMilliseconds;
        }

        // A slow gain towards the target brightness and part of the colour cast taken out
        void Steady()
        {
            float now = Time.unscaledTime, dt = lastSmooth < 0f ? 10f : now - lastSmooth;
            lastSmooth = now;
            float k = 1f - Mathf.Exp(-dt / 1.5f);
            float luma = Mathf.Max(0.02f, 0.5f * (cam.Luma0 + cam.Luma1));
            float want = settings.auto_gain ? Mathf.Clamp(Mathf.Sqrt(settings.target_brightness / luma), settings.gain_min, settings.gain_max) : 1f;
            gainSmooth = Mathf.Lerp(gainSmooth, want, k);
            uvSmooth = Vector2.Lerp(uvSmooth, cam.MeanUV, k);
        }

        void Apply()
        {
            var eye = UnityEngine.Camera.main;
            Matrix4x4 toWorld = space != null ? space.localToWorldMatrix : Matrix4x4.identity;
            mat.SetTexture(IdY, cam.PlaneY);
            mat.SetTexture(IdU, cam.PlaneU);
            mat.SetTexture(IdV, cam.PlaneV);
            mat.SetMatrix(IdW2C0, ArProjection.WorldToCamera(cam.CameraPose(0), toWorld));
            mat.SetMatrix(IdW2C1, ArProjection.WorldToCamera(cam.CameraPose(1), toWorld));
            mat.SetVector(IdLens0, new Vector4(cam.Focal[0].x, cam.Focal[0].y, cam.Centre[0].x, cam.Centre[0].y));
            mat.SetVector(IdLens1, new Vector4(cam.Focal[1].x, cam.Focal[1].y, cam.Centre[1].x, cam.Centre[1].y));
            mat.SetVector(IdValid0, ArProjection.Valid(0, settings.blind_band_rad));
            mat.SetVector(IdValid1, ArProjection.Valid(1, settings.blind_band_rad));
            mat.SetVector(IdSize, new Vector4(cam.Width, cam.Height / 2f, cam.Height, 0f));
            // The left eye shows the left camera, the right eye the right one
            mat.SetVector(IdEyes, settings.swap_eyes ? new Vector4(0f, 1f, 0f, 0f) : new Vector4(1f, 0f, 0f, 0f));
            float g = Gain;
            mat.SetVector(IdColour, new Vector4(g, g, g, settings.unseen_brightness));
            mat.SetVector(IdShift, new Vector4(uvSmooth.x * settings.white_balance, uvSmooth.y * settings.white_balance, Mathf.Max(1e-3f, settings.edge_soft_rad), 0f));
            mat.SetFloat(IdDepth, Mathf.Max(1e-6f, (eye != null ? eye.nearClipPlane : 0.05f) * 0.002f));
            FloorHeight = settings.floor == "kinect" && surfaces != null && surfaces.FloorKnown ? surfaces.FloorHeight : 0f;
            floor.transform.localPosition = new Vector3(0f, FloorHeight, 0f);
            if (eye != null)
            {
                backdrop.transform.position = eye.transform.position;
                backdrop.transform.rotation = Quaternion.identity;
                backdrop.transform.localScale = Vector3.one * Mathf.Max(1f, settings.backdrop_m);
            }
        }
    }

    // AR on a screen
    [DefaultExecutionOrder(1000)]
    public sealed class RoomCameraView : MonoBehaviour
    {
        ArSettings settings;
        Transform quad;
        Material mat;
        Texture2D picture;
        Thread thread;
        volatile bool running;
        volatile byte[] jpeg;
        volatile int index = -1;
        string camerasUrl;
        float lastPicture = -100f;
        bool on = true;
        (Matrix4x4 R, Vector3 t, float focal, bool ok) placement;
        float nextPlacement;

        public bool Showing { get; private set; }
        public string CameraName => settings != null ? settings.room_camera : "";

        void OnEnable()
        {
            settings ??= ArSettings.Load();
            camerasUrl = TrackingSettings.Load(TrackingSettings.DefaultPath).cameras;
            var shader = Resources.Load<Shader>("Passthrough");
            if (shader == null) shader = Shader.Find("XRE/Passthrough");
            if (shader != null)
            {
                mat = new Material(shader) { name = "Room Camera" };
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = "Room Camera Picture";
                Destroy(q.GetComponent<Collider>());
                q.GetComponent<Renderer>().sharedMaterial = mat;
                q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                quad = q.transform;
                q.SetActive(false);
            }
            running = true;
            thread = new Thread(Fetch) { IsBackground = true, Name = "Room camera" };
            thread.Start();
        }

        void OnDisable()
        {
            running = false;
            thread = null;
            if (quad != null) Destroy(quad.gameObject);
            Showing = false;
        }

        void Fetch()
        {
            string wantName = settings.room_camera;
            int width = settings.room_camera_width;
            int sleep = (int)(1000f / Mathf.Max(1f, settings.room_camera_fps));
            DateTime nextState = DateTime.MinValue;
            while (running)
            {
                try
                {
                    if (DateTime.UtcNow >= nextState)
                    {
                        nextState = DateTime.UtcNow.AddSeconds(3);
                        var state = MiniJson.Parse(Get($"{camerasUrl}/state", 2000)) as Dictionary<string, object>;
                        int found = -1;
                        if (state != null && state.TryGetValue("cams", out var cams) && cams is List<object> list)
                            for (int i = 0; i < list.Count; i++)
                                if (list[i] is Dictionary<string, object> c && ((c.TryGetValue("device", out var d) && d as string == wantName) || (c.TryGetValue("name", out var n) && n as string == wantName)))
                                    found = i + 1;
                        index = found;
                    }
                    if (index > 0) jpeg = GetBytes($"{camerasUrl}/camera/{index}.jpg?w={width}&t={DateTime.UtcNow.Ticks}", 2000);
                }
                catch (Exception)
                {
                    Thread.Sleep(500);
                }
                Thread.Sleep(sleep);
            }
        }

        static string Get(string url, int timeout) => System.Text.Encoding.UTF8.GetString(GetBytes(url, timeout));

        static byte[] GetBytes(string url, int timeout)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Timeout = req.ReadWriteTimeout = timeout;
            req.Proxy = null;
            using var resp = (HttpWebResponse)req.GetResponse();
            using var s = resp.GetResponseStream();
            using var m = new MemoryStream();
            s.CopyTo(m);
            return m.ToArray();
        }

        void LateUpdate()
        {
            var k = Keyboard.current;
            if (k != null && k.vKey.wasPressedThisFrame && !SpatialTyping.Busy) on = !on;
            var data = jpeg;
            if (data != null)
            {
                jpeg = null;
                if (picture == null) picture = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "Room Camera", wrapMode = TextureWrapMode.Clamp };
                if (picture.LoadImage(data)) lastPicture = Time.unscaledTime;
            }
            if (Time.unscaledTime >= nextPlacement)
            {
                nextPlacement = Time.unscaledTime + 3f;
                placement = ReadPlacement(settings.room_camera, picture != null ? picture.width : settings.room_camera_width);
            }
            var cam = Camera.main;
            Showing = on && quad != null && picture != null && Time.unscaledTime - lastPicture < 2f && placement.ok && cam != null && !DesktopView.HeadsetRunning;
            if (quad != null && quad.gameObject.activeSelf != Showing) quad.gameObject.SetActive(Showing);
            if (!Showing) return;
            if (!PlaceCamera(cam)) return;
            float h = picture.height, w = picture.width;
            cam.fieldOfView = 2f * Mathf.Atan(h / 2f / placement.focal) * Mathf.Rad2Deg;
            float d = Mathf.Min(cam.farClipPlane * 0.9f, 40f);
            quad.SetParent(cam.transform, false);
            quad.localPosition = new Vector3(0f, 0f, d);
            quad.localRotation = Quaternion.identity;
            quad.localScale = new Vector3(d * w / placement.focal, d * h / placement.focal, 1f);
            mat.SetTexture("_BaseMap", picture);
            mat.SetFloat("_Layout", 0f);
            mat.SetFloat("_FlipY", 0f);
            mat.SetFloat("_Gain", settings.gain);
        }

        // The room camera into the scene, through the Kinect's place in the scene
        bool PlaceCamera(Camera cam)
        {
            Vector3 fwdK = placement.R.GetColumn(2), downK = placement.R.GetColumn(1);
            var objects = TrainingObjects.Instance;
            var cal = objects != null ? objects.Calibration : null;
            var space = objects != null ? objects.TrackingSpace : null;
            var look = Quaternion.LookRotation(KinectCalibration.ToUnity(fwdK), KinectCalibration.ToUnity(-downK));
            if (cal != null && space != null)
            {
                var p = ObjectFrames.ToTracking(cal, placement.t, look);
                cam.transform.SetPositionAndRotation(space.TransformPoint(p.position), space.rotation * p.rotation);
                return true;
            }
            var sensor = objects != null ? objects.Sensor : null;
            if (sensor == null) return false;
            var q = ObjectFrames.ViaSensor(sensor, placement.t, look);
            cam.transform.SetPositionAndRotation(q.position, q.rotation);
            return true;
        }

        // The camera's place in the Kinect's space and its focal length for a picture this wide
        public static (Matrix4x4 R, Vector3 t, float focal, bool ok) ReadPlacement(string name, int width)
        {
            var fail = (Matrix4x4.identity, Vector3.zero, 0f, false);
            var entry = Newest(name, Path.Combine(TutorialStore.DataRoot, "InstantHMR_Test", "phone_placement.json"), @"E:\XRE_InstantHMR_Quest3\data\phone_placement.json");
            var vert = Newest(name, Path.Combine(TutorialStore.DataRoot, "InstantHMR_Test", "verticals_2026-11-08.json"), @"E:\XRE_InstantHMR_Quest3\data\verticals_2026-11-08.json");
            if (entry == null || !entry.TryGetValue("R", out var r) || !entry.TryGetValue("t", out var t)) return fail;
            if (!(r is List<object> rows) || rows.Count != 3 || !(t is List<object> tl) || tl.Count != 3) return fail;
            var R = Matrix4x4.identity;
            for (int i = 0; i < 3; i++)
            {
                if (!(rows[i] is List<object> row) || row.Count != 3) return fail;
                for (int j = 0; j < 3; j++) R[i, j] = Convert.ToSingle(row[j]);
            }
            var tv = new Vector3(Convert.ToSingle(tl[0]), Convert.ToSingle(tl[1]), Convert.ToSingle(tl[2]));
            bool kinect = name.StartsWith("Kinect");
            float focal = 0f, at = kinect ? 960f : 720f;
            if (vert != null)
            {
                if (kinect && vert.TryGetValue("focal_kinect", out var fk) && fk != null) focal = Convert.ToSingle(fk);
                else if (vert.TryGetValue("focal", out var f) && f != null) focal = Convert.ToSingle(f);
            }
            if (focal <= 0f) focal = 529.3f;
            return (R, tv, focal * width / at, true);
        }

        static Dictionary<string, object> Newest(string name, params string[] paths)
        {
            Dictionary<string, object> best = null;
            string bestSaved = "";
            foreach (var p in paths)
            {
                try
                {
                    if (!File.Exists(p) || !(MiniJson.Parse(File.ReadAllText(p)) is Dictionary<string, object> all)) continue;
                    if (!all.TryGetValue(name, out var e) || !(e is Dictionary<string, object> d)) continue;
                    string saved = d.TryGetValue("saved", out var s) ? s as string ?? "" : "";
                    if (best == null || string.CompareOrdinal(saved, bestSaved) > 0) { best = d; bestSaved = saved; }
                }
                catch (Exception) { }
            }
            return best;
        }
    }

    public sealed class ArScene : MonoBehaviour
    {
        public enum View { Starting, HeadsetCameras, RoomCamera, VirtualRoom }

        [SerializeField] Transform room;
        [SerializeField] Transform trackingSpace;

        public static ArScene Instance { get; private set; }
        public View Current { get; private set; } = View.Starting;
        // A line for the tablet
        public string Status { get; private set; } = "";

        ArSettings settings;
        PassthroughView passthrough;
        ArFrameTiming timing;
        RoomCameraView roomCamera;
        readonly List<GameObject> hidden = new List<GameObject>();
        float started;
        bool roomShown = true;
        CameraClearFlags clearFlags;
        Color clearColour;

        void Awake()
        {
            Instance = this;
            settings = ArSettings.Load();
            if (room == null) room = GameObject.Find("Training Room")?.transform;
            if (trackingSpace == null)
            {
                var origin = FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
                if (origin != null) trackingSpace = origin.CameraFloorOffsetObject != null ? origin.CameraFloorOffsetObject.transform : origin.transform;
            }
            CollectHidden();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            SeenMarkersView.Always = false;
        }

        void Start()
        {
            started = Time.unscaledTime;
            SeenMarkersView.Always = true;
        }

        // The parts of the virtual room that the real room replaces
        void CollectHidden()
        {
            hidden.Clear();
            if (room != null)
                foreach (Transform c in room)
                {
                    if (c.name == "Work Cell")
                    {
                        var kinect = c.Find("Kinect Marker");
                        if (kinect != null) hidden.Add(kinect.gameObject);
                        continue;
                    }
                    hidden.Add(c.gameObject);
                }
            var real = trackingSpace != null ? trackingSpace.Find("Real Room") : null;
            if (real != null)
                foreach (Transform c in real)
                    if (!c.name.StartsWith("Boundary")) hidden.Add(c.gameObject);
        }

        void Update()
        {
            bool headset = DesktopView.HeadsetRunning;
            if (headset && passthrough == null)
            {
                passthrough = gameObject.AddComponent<PassthroughView>();
                passthrough.Init(trackingSpace, settings);
                timing = gameObject.AddComponent<ArFrameTiming>();
                timing.Init(settings, passthrough);
            }
            if (passthrough != null && settings.compare_seconds > 0f)
                passthrough.Suppressed = (int)(Time.unscaledTime / settings.compare_seconds) % 2 == 1;
            if (!headset && roomCamera == null) roomCamera = gameObject.AddComponent<RoomCameraView>();
            if (passthrough != null && passthrough.enabled != headset) passthrough.enabled = headset;
            if (roomCamera != null && roomCamera.enabled == headset) roomCamera.enabled = !headset;
            View next;
            if (headset && passthrough != null && passthrough.Showing) next = View.HeadsetCameras;
            else if (!headset && roomCamera != null && roomCamera.Showing) next = View.RoomCamera;
            else next = Time.unscaledTime - started < settings.give_up_seconds ? View.Starting : View.VirtualRoom;
            Current = next;
            ShowRoom(next == View.VirtualRoom || next == View.Starting);
            Status = next switch
            {
                View.HeadsetCameras => HeadsetLine(),
                View.RoomCamera => $"The {roomCamera.CameraName} shows the room.",
                View.Starting => passthrough != null && passthrough.Waiting ? "The headset's cameras start when the headset is worn." : "Starting the cameras.",
                _ => headset ? HeadsetReason() : "No room camera answers, so the virtual room is shown.",
            };
            SnapFloorMarks();
        }

        Transform workCell, boundaryTape;
        float marksAt;

        void SnapFloorMarks()
        {
            float want = passthrough != null && passthrough.Showing ? passthrough.FloorHeight : 0f;
            if (Mathf.Abs(want - marksAt) < 0.003f) return;
            if (workCell == null && room != null) workCell = room.Find("Work Cell");
            if (boundaryTape == null && trackingSpace != null) boundaryTape = trackingSpace.Find("Real Room/Boundary");
            Vector3 up = trackingSpace != null ? trackingSpace.up : Vector3.up;
            float d = want - marksAt;
            if (workCell != null) workCell.position += up * d;
            if (boundaryTape != null) boundaryTape.position += up * d;
            marksAt = want;
        }

        // The cameras showing the room, with how far behind the picture is and what it lies on
        string HeadsetLine()
        {
            var cam = passthrough != null ? passthrough.Camera : null;
            float age = cam != null ? cam.MedianAgeMs : -1f;
            string on = passthrough != null && passthrough.Surfaces != null && passthrough.Surfaces.Showing ? "the floor and the surfaces the Kinect sees" : "the floor";
            return (age > 0f ? $"The headset's cameras show the room, {age:0} ms behind" : "The headset's cameras show the room") + $", laid on {on}.";
        }

        string HeadsetReason()
        {
            var cam = passthrough != null ? passthrough.Camera : null;
            if (passthrough != null && passthrough.Waiting) return "The headset's cameras send no picture: they start when the headset is worn. The virtual room is shown meanwhile.";
            string why = cam != null && !string.IsNullOrEmpty(cam.Message) ? cam.Message + " " : "";
            return why + "The virtual room is shown.";
        }

        void ShowRoom(bool show)
        {
            if (show == roomShown) return;
            roomShown = show;
            foreach (var g in hidden) if (g != null) g.SetActive(show);
            var cam = Camera.main;
            if (cam == null) return;
            if (!show)
            {
                clearFlags = cam.clearFlags;
                clearColour = cam.backgroundColor;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
            }
            else
            {
                cam.clearFlags = clearFlags;
                cam.backgroundColor = clearColour;
            }
        }
    }
}
