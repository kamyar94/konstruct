using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Threading;
using TMPro;
using UnityEngine;

namespace XRE.GroupProject
{
    // The room's camera stands, drawn where the cameras really are
    public sealed class CameraStands : MonoBehaviour
    {
        public enum ConeMode { OnSetupPages, Always, Never }

        [SerializeField] Material metal, phone, ring, dim, cone, tagMaterial;
        [SerializeField] TMP_FontAsset font;
        [SerializeField] TrainerTablet tablet;
        [SerializeField] RoomAligner aligner;
        [SerializeField] Transform board;
        [SerializeField] Material boardMaterial;
        [SerializeField] ConeMode cones = ConeMode.OnSetupPages;
        [SerializeField] float pollSeconds = 3f;
        [SerializeField] float boardFreshHours = 6f;
        [SerializeField] float coneLength = 0.45f;

        public const string PlaceAgainText = KinectTwin.NotPlacedText;

        public sealed class Stand
        {
            public CameraPlace Place;
            public Pose Pose;
            public Transform Root, Body, Cone;
            public TextMeshPro Tag;
            public bool Dimmed;
            internal readonly List<(Renderer r, Material m)> Looks = new List<(Renderer, Material)>();
        }

        sealed class Snapshot
        {
            public List<CameraPlace> Service;
            public Dictionary<string, CameraPlace> Placement;
            public Dictionary<string, bool> CameraState;
            public Vector3[] Board;
            public string BoardSaved = "";
            public Dictionary<string, Pose> Bases;
        }

        public static CameraStands Active { get; private set; }

        readonly List<Stand> stands = new List<Stand>();
        readonly Dictionary<string, CameraPlace> lastSeen = new Dictionary<string, CameraPlace>();
        readonly object gate = new object();
        Snapshot pending;
        volatile bool running, pollNow;
        double fastUntil;
        Thread worker;
        KinectCalibration drawnWith;
        Quaternion drawnRotation;
        Vector3 drawnTranslation;
        Vector3[] boardKinect;
        string boardSaved = "";
        bool boardWasRunning, conesShown = true;
        static Mesh legMesh, columnMesh, cubeMesh, ringMesh, lensMesh, rimMesh, glassMesh;
        readonly Dictionary<string, Transform> bases = new Dictionary<string, Transform>();

        public IReadOnlyDictionary<string, Transform> BaseStations => bases;
        public Material MetalMaterial => metal;
        public Material RingMaterial => ring;    // hi-vis
        public Material ConeMaterial => cone;    // unlit, see-through, both faces

        public IReadOnlyList<Stand> Stands => stands;
        // Where the places came from
        public string From { get; private set; } = "measured";
        public bool ConesShown => conesShown;
        public bool BoardShown => board != null && board.gameObject.activeSelf;
        public string BoardSaved => boardSaved;
        public int Updates { get; private set; }

        void Awake() => Active = this;

        void Start()
        {
            if (tablet == null) tablet = FindFirstObjectByType<TrainerTablet>();
            if (aligner == null) aligner = FindFirstObjectByType<RoomAligner>();
            ShowRemembered();
            TrackingSettings.FindRoot();
            var settings = TrackingSettings.Load(TrackingSettings.DefaultPath);
            string skeletons = settings.skeletons, cameras = settings.cameras;
            var reader = settings.Part("devices");
            string devices = reader != null && !string.IsNullOrEmpty(reader.check) ? reader.check : "http://127.0.0.1:8453/devices";
            string[] placementPaths = Resolve(settings.phone_placement), boardPaths = Resolve(settings.board_reading);
            running = true;
            worker = new Thread(() => Poll(skeletons, cameras, devices, placementPaths, boardPaths)) { IsBackground = true, Name = "Camera stands" };
            worker.Start();
        }

        void OnDestroy()
        {
            running = false;
            if (Active == this) Active = null;
        }

        static string[] Resolve(string[] paths)
        {
            var list = new List<string>();
            if (paths != null) foreach (string p in paths) if (!string.IsNullOrWhiteSpace(p)) list.Add(TrackingSettings.Resolve(p));
            return list.ToArray();
        }

        public void RefreshSoon(float seconds = 20f)
        {
            fastUntil = Now + seconds;
            pollNow = true;
        }

        static double Now => DateTime.UtcNow.Ticks / 1e7;

        void Poll(string skeletons, string cameras, string devices, string[] placementPaths, string[] boardPaths)
        {
            while (running)
            {
                var snap = new Snapshot();
                string bodies = Get(TrackingSettings.Join(skeletons, "/bodies"), 2500);
                snap.Service = bodies != null ? CameraPlaces.ParseBodies(bodies) : null;
                string state = Get(TrackingSettings.Join(cameras, "/state"), 1500);
                snap.CameraState = state != null ? CameraPlaces.ParseCameraState(state) : null;
                string placement = Newest(placementPaths);
                snap.Placement = placement != null ? CameraPlaces.ParsePlacement(placement) : null;
                Vector3 offset = CameraPlaces.ColourOffset;
                if (snap.Placement != null)
                    foreach (var c in snap.Placement.Values)
                        if (c.IsKinect) offset = c.Centre;
                string reading = Newest(boardPaths);
                if (reading != null && CameraPlaces.BoardCorners(reading, offset, out Vector3[] corners, out string saved))
                {
                    snap.Board = corners;
                    snap.BoardSaved = saved;
                }
                string tracked = Get(devices, 1500);
                snap.Bases = tracked != null ? CameraPlaces.ParseBaseStations(tracked) : null;
                lock (gate) pending = snap;
                double wait = Now < fastUntil ? 1.0 : Math.Max(0.5, pollSeconds);
                for (double until = Now + wait; running && !pollNow && Now < until;) Thread.Sleep(50);
                pollNow = false;
            }
        }

        static string Get(string address, int timeoutMs)
        {
            try
            {
                var request = (HttpWebRequest)WebRequest.Create(address);
                request.Timeout = timeoutMs;
                request.ReadWriteTimeout = timeoutMs;
                request.Proxy = null;
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream()))
                    return response.StatusCode == HttpStatusCode.OK ? reader.ReadToEnd() : null;
            }
            catch (Exception) { return null; }
        }

        // The text of the newest of the files
        static string Newest(string[] paths)
        {
            string best = null;
            DateTime bestTime = DateTime.MinValue;
            foreach (string p in paths)
            {
                try
                {
                    if (!File.Exists(p)) continue;
                    DateTime t = File.GetLastWriteTimeUtc(p);
                    if (best != null && t <= bestTime) continue;
                    best = File.ReadAllText(p);
                    bestTime = t;
                }
                catch (Exception) { }
            }
            return best;
        }

        KinectCalibration Calibration => aligner != null ? aligner.CurrentCalibration : null;

        void Update()
        {
            Snapshot snap;
            lock (gate)
            {
                snap = pending;
                pending = null;
            }
            if (snap != null) Apply(snap);

            var cal = Calibration;
            if (!ReferenceEquals(cal, drawnWith) || (cal != null && (cal.rotation != drawnRotation || cal.translation != drawnTranslation)))
            {
                PoseAll();
                DrawBoard();
            }

            bool boardRunning = tablet != null && tablet.Hub != null && tablet.Hub.BoardRunning;
            if (boardWasRunning && !boardRunning)
            {
                var r = tablet.Hub.BoardResult;
                RefreshSoon(r != null && r.PhonesToPlaceAgain().Count > 0 ? (float)MainMenu.PlacingSeconds : 20f);
            }
            boardWasRunning = boardRunning;

            var page = tablet != null ? tablet.SetupPage : TrainerTablet.Page.Home;
            bool showCones = cones == ConeMode.Always || (cones == ConeMode.OnSetupPages && (page == TrainerTablet.Page.Calibration || page == TrainerTablet.Page.Cameras));
            if (showCones != conesShown)
            {
                conesShown = showCones;
                foreach (var s in stands) if (s.Cone != null) s.Cone.gameObject.SetActive(showCones);
            }
            if (board != null)
            {
                bool showBoard = page == TrainerTablet.Page.Calibration && BoardFresh(boardSaved, DateTime.Now, boardFreshHours) && boardKinect != null && cal != null;
                if (board.gameObject.activeSelf != showBoard) board.gameObject.SetActive(showBoard);
            }
        }

        void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            foreach (var s in stands)
            {
                if (s.Tag == null || !s.Tag.gameObject.activeInHierarchy) continue;
                Vector3 away = s.Tag.transform.position - cam.transform.position;
                away.y = 0f;
                if (away.sqrMagnitude > 1e-6f) s.Tag.transform.rotation = Quaternion.LookRotation(away, Vector3.up);
            }
        }

        // Whether a board reading saved at 'saved' is recent enough to show
        public static bool BoardFresh(string saved, DateTime now, float hours) =>
            CameraPlaces.ParseSaved(saved, out DateTime t) && (now - t).TotalHours <= hours && (now - t).TotalMinutes > -10;

        void Apply(Snapshot snap)
        {
            Updates++;
            if (snap.Service != null)
                foreach (var c in snap.Service)
                    if (c.State == CameraPlace.Look.Placed && c.HasPose) lastSeen[c.Name] = c;
            var chosen = CameraPlaces.Choose(snap.Service, snap.Placement, snap.CameraState, lastSeen);
            if (chosen != null)
            {
                From = snap.Service != null ? "service" : "file";
                Show(chosen);
            }
            if (snap.Bases != null) ShowBases(snap.Bases);
            if (snap.Board != null)
            {
                bool changed = boardKinect == null || snap.BoardSaved != boardSaved;
                boardKinect = snap.Board;
                boardSaved = snap.BoardSaved;
                if (changed) DrawBoard();
            }
        }

        // Shows these cameras' stands
        public void Show(IList<CameraPlace> places)
        {
            var keep = new HashSet<string>();
            foreach (var p in places) keep.Add(p.Name);
            for (int i = stands.Count - 1; i >= 0; i--)
            {
                if (keep.Contains(stands[i].Place.Name) && stands[i].Place.HasPose) continue;
                Remove(stands[i]);
                stands.RemoveAt(i);
            }
            foreach (var p in places)
            {
                var s = stands.Find(x => x.Place.Name == p.Name);
                if (s == null)
                {
                    s = Make(p.Name);
                    stands.Add(s);
                }
                s.Place = p;
            }
            PoseAll();
        }

        void PoseAll()
        {
            var cal = Calibration;
            drawnWith = cal;
            if (cal != null)
            {
                drawnRotation = cal.rotation;
                drawnTranslation = cal.translation;
            }
            foreach (var s in stands)
            {
                if (cal != null && s.Place.HasPose)
                {
                    var pose = CameraPlaces.ToTracking(cal, s.Place.Centre, s.Place.Forward, s.Place.Down);
                    Lay(s, pose);
                    if (s.Place.State == CameraPlace.Look.Placed) TwinMemory.Remember(s.Place.Name, pose);
                }
                else if (TwinMemory.TryGet(s.Place.Name, out Pose last)) Lay(s, last, true);
                else
                {
                    s.Dimmed = true;
                    s.Root.gameObject.SetActive(false);
                }
            }
        }

        void ShowRemembered()
        {
            if (!Application.isPlaying) return;
            foreach (var s in stands) Remove(s);
            stands.Clear();
            for (int i = transform.childCount - 1; i >= 0; i--) Kill(transform.GetChild(i).gameObject);
            bases.Clear();
            From = "remembered";
            foreach (string name in TwinMemory.Names())
            {
                if (name == KinectTwin.MemoryName || !TwinMemory.TryGet(name, out Pose last)) continue;
                var s = Make(name);
                stands.Add(s);
                Lay(s, last, true);
            }
        }

        public void DrawFallback()
        {
            foreach (var s in stands) Remove(s);
            stands.Clear();
            for (int i = transform.childCount - 1; i >= 0; i--) Kill(transform.GetChild(i).gameObject);
            From = "measured";
            foreach (var (place, pose) in CameraPlaces.Fallback())
            {
                var s = Make(place.Name);
                s.Place = place;
                stands.Add(s);
                Lay(s, pose);
            }
        }

        static void Shapes()
        {
            if (legMesh == null) legMesh = RoomMeshes.Cylinder(0.009f, 1f, 8);
            if (columnMesh == null) columnMesh = RoomMeshes.Cylinder(0.012f, 1f, 10);
            if (cubeMesh == null) cubeMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            if (ringMesh == null) ringMesh = RoomMeshes.RoundedRectBand(0.42f, 0.42f, 0.42f, new[] { 0f, 0.04f }, null, 0.004f, 16);
            if (lensMesh == null) lensMesh = RoomMeshes.Cylinder(0.026f, 0.05f, 24);
            if (rimMesh == null) rimMesh = RoomMeshes.Cylinder(0.031f, 0.006f, 24);
            if (glassMesh == null) glassMesh = RoomMeshes.Cylinder(0.022f, 0.006f, 24);
        }

        Transform CameraBody(Stand s, Transform parent)
        {
            var body = new GameObject("Camera").transform;
            body.SetParent(parent, false);
            var box = Part(s, "Camera Body", cubeMesh, phone, body).transform;
            box.localPosition = new Vector3(0f, 0f, -0.035f);
            box.localScale = new Vector3(0.11f, 0.075f, 0.06f);
            var along = Quaternion.Euler(90f, 0f, 0f);         // the cylinders' axis along z
            var lens = Part(s, "Lens", lensMesh, metal, body).transform;
            lens.localPosition = new Vector3(0f, 0f, 0.02f);
            lens.localRotation = along;
            var rim = Part(s, "Lens Rim", rimMesh, ring, body).transform;
            rim.localPosition = new Vector3(0f, 0f, 0.044f);
            rim.localRotation = along;
            var glass = Part(s, "Lens Glass", glassMesh, phone, body).transform;
            glass.localPosition = new Vector3(0f, 0f, 0.047f);
            glass.localRotation = along;
            return body;
        }

        void ShowBases(Dictionary<string, Pose> seen)
        {
            Shapes();
            foreach (var kv in seen)
            {
                if (!bases.TryGetValue(kv.Key, out var t) || t == null)
                {
                    t = new GameObject("Base Station " + kv.Key).transform;
                    t.SetParent(transform, false);
                    var stand = new Stand();
                    var box = Part(stand, "Body", cubeMesh, metal, t).transform;
                    box.localScale = new Vector3(0.085f, 0.085f, 0.06f);
                    var face = Part(stand, "Face", cubeMesh, phone, t).transform;
                    face.localPosition = new Vector3(0f, 0f, 0.031f);
                    face.localScale = new Vector3(0.075f, 0.075f, 0.004f);
                    var light = Part(stand, "Light", cubeMesh, ring, t).transform;
                    light.localPosition = new Vector3(0f, 0.034f, 0.0335f);
                    light.localScale = new Vector3(0.012f, 0.004f, 0.002f);
                    bases[kv.Key] = t;
                }
                t.localPosition = kv.Value.position;
                t.localRotation = kv.Value.rotation;
                if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            }
            foreach (var kv in bases)
                if (kv.Value != null && !seen.ContainsKey(kv.Key) && kv.Value.gameObject.activeSelf) kv.Value.gameObject.SetActive(false);
        }

        Stand Make(string name)
        {
            Shapes();
            var s = new Stand { Place = new CameraPlace { Name = name } };
            s.Root = new GameObject(name).transform;
            s.Root.SetParent(transform, false);
            for (int i = 0; i < 3; i++) Part(s, "Leg", legMesh, metal, s.Root);
            Part(s, "Column", columnMesh, metal, s.Root);
            Part(s, "Head", cubeMesh, metal, s.Root);
            Part(s, "Floor Ring", ringMesh, ring, s.Root);
            s.Body = CameraBody(s, s.Root);
            var coneGo = new GameObject("View Cone", typeof(MeshFilter), typeof(MeshRenderer));
            coneGo.transform.SetParent(s.Root, false);
            var cr = coneGo.GetComponent<MeshRenderer>();
            cr.sharedMaterial = cone;
            cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cr.receiveShadows = false;
            s.Cone = coneGo.transform;
            coneGo.SetActive(conesShown);

            var tagGo = new GameObject("Place Again Tag", typeof(TextMeshPro));
            tagGo.transform.SetParent(s.Root, false);
            var tag = tagGo.GetComponent<TextMeshPro>();
            if (font != null) tag.font = font;
            if (tagMaterial != null) tag.fontSharedMaterial = tagMaterial;
            tag.text = PlaceAgainText;
            tag.fontSize = 1.1f;
            tag.fontStyle = FontStyles.Bold;
            tag.alignment = TextAlignmentOptions.Center;
            tag.textWrappingMode = TextWrappingModes.NoWrap;
            tag.color = new Color(1f, 0.78f, 0.35f, 1f);
            tag.rectTransform.sizeDelta = new Vector2(0.42f, 0.09f);
            var plate = new GameObject("Plate", typeof(MeshFilter), typeof(MeshRenderer));
            plate.transform.SetParent(tagGo.transform, false);
            plate.transform.localPosition = new Vector3(0f, 0f, 0.004f);
            plate.transform.localScale = new Vector3(0.36f, 0.085f, 0.004f);
            plate.GetComponent<MeshFilter>().sharedMesh = cubeMesh;
            var pr = plate.GetComponent<MeshRenderer>();
            pr.sharedMaterial = phone;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            s.Tag = tag;
            tagGo.SetActive(false);
            return s;
        }

        GameObject Part(Stand s, string name, Mesh mesh, Material material, Transform parent)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            s.Looks.Add((r, material));
            return go;
        }

        void Remove(Stand s)
        {
            if (s.Root != null) Kill(s.Root.gameObject);
            if (s.Cone != null)
            {
                var f = s.Cone.GetComponent<MeshFilter>();
                if (f != null && f.sharedMesh != null) Kill(f.sharedMesh);
            }
        }

        static void Kill(UnityEngine.Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        // Puts a stand's parts in place for a camera at 'pose'
        void Lay(Stand s, Pose pose, bool notPlaced = false)
        {
            s.Pose = pose;
            bool hidden = s.Place.State == CameraPlace.Look.Hidden;
            s.Root.gameObject.SetActive(!hidden);
            if (hidden) return;
            Vector3 at = pose.position;
            float height = Mathf.Max(0.3f, at.y);
            var foot = new Vector3(at.x, 0f, at.z);
            Vector3 ahead = pose.rotation * Vector3.forward;
            ahead.y = 0f;
            float yaw = ahead.sqrMagnitude > 1e-6f ? Mathf.Atan2(ahead.x, ahead.z) : 0f;
            float hub = Mathf.Min(0.62f, height * 0.4f);
            int leg = 0;
            foreach (Transform t in s.Root)
            {
                switch (t.name)
                {
                    case "Leg":
                        float a = yaw + (90f + 120f * leg++) * Mathf.Deg2Rad;
                        RoomMeshes.Span(t, foot + new Vector3(0f, hub, 0f), foot + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 0.36f);
                        break;
                    case "Column":
                        RoomMeshes.Span(t, foot + new Vector3(0f, hub - 0.05f, 0f), foot + new Vector3(0f, Mathf.Max(hub, height - 0.09f), 0f));
                        break;
                    case "Head":
                        t.localPosition = foot + new Vector3(0f, height - 0.08f, 0f);
                        t.localRotation = Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f);
                        t.localScale = new Vector3(0.045f, 0.035f, 0.045f);
                        break;
                    case "Floor Ring":
                        t.localPosition = foot;
                        t.localRotation = Quaternion.identity;
                        break;
                    case "Camera":
                        t.localPosition = at;
                        t.localRotation = pose.rotation;
                        break;
                    case "View Cone":
                        t.localPosition = at;
                        t.localRotation = pose.rotation;
                        var f = t.GetComponent<MeshFilter>();
                        if (f.sharedMesh != null) Kill(f.sharedMesh);
                        f.sharedMesh = ConeMesh(CameraPlaces.HalfAngles(s.Place.Fx, s.Place.Fy, s.Place.Width, s.Place.Height), coneLength);
                        break;
                    case "Place Again Tag":
                        t.localPosition = at + new Vector3(0f, 0.17f, 0f);
                        break;
                }
            }
            if (CeilingMounts.Active != null)
                foreach (Transform t in s.Root)
                    if (CeilingMounts.IsFloorPart(t.name) && t.gameObject.activeSelf) t.gameObject.SetActive(false);
            bool dimmed = notPlaced || s.Place.State == CameraPlace.Look.PlaceAgain;
            s.Dimmed = dimmed;
            foreach (var (r, m) in s.Looks) r.sharedMaterial = dimmed && dim != null ? dim : m;
            if (s.Tag != null)
            {
                bool notInRoom = notPlaced && s.Place.State != CameraPlace.Look.PlaceAgain;
                s.Tag.text = notInRoom ? KinectTwin.NotInRoomTag : PlaceAgainText;
                s.Tag.rectTransform.sizeDelta = notInRoom ? new Vector2(0.64f, 0.16f) : new Vector2(0.42f, 0.09f);
                var plate = s.Tag.transform.Find("Plate");
                if (plate != null) plate.localScale = notInRoom ? new Vector3(0.60f, 0.15f, 0.004f) : new Vector3(0.36f, 0.085f, 0.004f);
                s.Tag.gameObject.SetActive(dimmed);
            }
        }

        public static Mesh ConeMesh(Vector2 halfAngles, float length)
        {
            float x = Mathf.Tan(halfAngles.x) * length, y = Mathf.Tan(halfAngles.y) * length;
            var far = new[] { new Vector3(-x, -y, length), new Vector3(x, -y, length), new Vector3(x, y, length), new Vector3(-x, y, length) };
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < 4; i++)
            {
                int b = verts.Count;
                verts.Add(Vector3.zero);
                verts.Add(far[i]);
                verts.Add(far[(i + 1) % 4]);
                tris.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 1 });
            }
            var mesh = new Mesh { name = "View Cone" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // The board's outline on the floor where the last reading found it, in tracking space
        void DrawBoard()
        {
            var cal = Calibration;
            if (board == null || boardKinect == null || cal == null) return;
            var corners = new List<Vector3>();
            foreach (var c in boardKinect)
            {
                Vector3 p = cal.ToTracking(c);
                corners.Add(new Vector3(p.x, 0f, p.z));
            }
            if (RealRoom.SignedArea(corners) < 0f) corners.Reverse();
            Transform outline = board.Find("Outline");
            if (outline == null)
            {
                outline = new GameObject("Outline", typeof(MeshFilter), typeof(MeshRenderer)).transform;
                outline.SetParent(board, false);
                outline.GetComponent<MeshRenderer>().sharedMaterial = boardMaterial;
            }
            var filter = outline.GetComponent<MeshFilter>();
            if (filter.sharedMesh != null && Application.isPlaying) Destroy(filter.sharedMesh);
            filter.sharedMesh = RoomMeshes.PolygonBand(corners, -0.03f, 0f, 0.005f);
        }
    }
}
