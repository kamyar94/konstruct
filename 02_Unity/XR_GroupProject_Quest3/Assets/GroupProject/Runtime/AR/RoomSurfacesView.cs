using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Threading;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace XRE.GroupProject
{
    // A level surface of the room the Kinect sees, in tracking space
    public sealed class RoomPlane
    {
        public string Kind = "";          // floor, low, table, high
        public float HeightM;
        public Vector3 Centre, Normal;
        public Vector3[] Outline = new Vector3[0];
        public float AreaM2;

        // Whether a point of tracking space lies over the surface
        public bool Over(Vector3 p)
        {
            bool inside = false;
            for (int i = 0, j = Outline.Length - 1; i < Outline.Length; j = i++)
            {
                Vector3 a = Outline[i], b = Outline[j];
                if ((a.z > p.z) != (b.z > p.z) && p.x < (b.x - a.x) * (p.z - a.z) / (b.z - a.z + 1e-9f) + a.x) inside = !inside;
            }
            return inside;
        }

        // The surface's height under a point
        public float YAt(Vector3 p) => Mathf.Abs(Normal.y) < 1e-3f ? Centre.y : Centre.y - (Normal.x * (p.x - Centre.x) + Normal.z * (p.z - Centre.z)) / Normal.y;
    }

    // The room's surfaces from the Kinect's depth
    public sealed class RoomSurfacesView : MonoBehaviour
    {
        public static RoomSurfacesView Instance { get; private set; }

        ArSettings settings;
        Transform space;
        Material material;
        GameObject meshObject;
        Mesh mesh;
        Thread thread;
        volatile bool running;
        volatile Fetched pending;
        Fetched shown;
        KinectCalibration shownWith;
        Process process;
        float nextStart;
        readonly List<LineRenderer> outlines = new List<LineRenderer>();
        Material lineMaterial;

        sealed class Fetched
        {
            public long Frame;
            public float[] Vertices;
            public int[] Indices;
            public Vector3 FloorNormal;     // Kinect space
            public float FloorD;
            public Dictionary<string, object> Surfaces;
        }

        public bool Showing => meshObject != null && meshObject.activeSelf;
        // Whether the mesh is drawn
        public bool Visible { get; set; } = true;
        public bool FloorKnown { get; private set; }
        // The floor the Kinect sees
        public float FloorHeight { get; private set; }
        public float FloorTiltDeg { get; private set; }
        public float SensorHeightM { get; private set; }
        public List<RoomPlane> Planes { get; } = new List<RoomPlane>();
        public int Triangles { get; private set; }
        public string Status { get; private set; } = "";

        public void Init(Transform trackingSpace, ArSettings s, Material projected)
        {
            space = trackingSpace;
            settings = s;
            material = projected;
        }

        void OnEnable()
        {
            Instance = this;
            settings ??= ArSettings.Load();
            running = true;
            thread = new Thread(Fetch) { IsBackground = true, Name = "Room surfaces" };
            thread.Start();
        }

        void OnDisable()
        {
            running = false;
            thread = null;
            if (Instance == this) Instance = null;
            if (meshObject != null) Destroy(meshObject);
            if (mesh != null) Destroy(mesh);
            foreach (var l in outlines) if (l != null) Destroy(l.gameObject);
            outlines.Clear();
            if (colliderRoot != null) Destroy(colliderRoot.gameObject);
            colliderRoot = null;
            colliders.Clear();
            if (lineMaterial != null) Destroy(lineMaterial);
            meshObject = null;
            mesh = null;
            shown = null;
            try
            {
                if (process != null && !process.HasExited) process.Kill();
            }
            catch (Exception) { }
            process = null;
        }

        // The highest level surface under a point of tracking space, or null
        public RoomPlane SurfaceBelow(Vector3 tracking)
        {
            RoomPlane best = null;
            foreach (var p in Planes)
                if (p.Kind != "floor" && p.Over(tracking) && p.YAt(tracking) <= tracking.y + 0.02f && (best == null || p.YAt(tracking) > best.YAt(tracking))) best = p;
            return best;
        }

        void Fetch()
        {
            string url = settings.surfaces_url.TrimEnd('/');
            int sleep = (int)(1000f * Mathf.Max(0.5f, settings.surfaces_seconds));
            long lastFrame = -1;
            while (running)
            {
                try
                {
                    byte[] bin = Get($"{url}/mesh.bin", 3000);
                    var f = Parse(bin);
                    if (f != null && f.Frame != lastFrame)
                    {
                        f.Surfaces = MiniJson.Parse(System.Text.Encoding.UTF8.GetString(Get($"{url}/surfaces.json", 3000))) as Dictionary<string, object>;
                        lastFrame = f.Frame;
                        pending = f;
                    }
                    Status = "";
                }
                catch (WebException e) when (e.Response is HttpWebResponse r && (int)r.StatusCode == 503)
                {
                    Status = "The Kinect's surfaces are being read.";
                }
                catch (Exception)
                {
                    Status = "The room surface reader does not answer.";
                    needStart = true;
                }
                Thread.Sleep(sleep);
            }
        }

        volatile bool needStart;

        static byte[] Get(string url, int timeout)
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

        // mesh.bin
        static Fetched Parse(byte[] b)
        {
            if (b == null || b.Length < 64 || b[0] != 'R' || b[1] != 'S' || b[2] != 'M' || b[3] != '1') return null;
            int nv = BitConverter.ToInt32(b, 4), ni = BitConverter.ToInt32(b, 8);
            if (nv < 0 || ni < 0 || b.Length < 64 + nv * 12 + ni * 4) return null;
            var f = new Fetched
            {
                Frame = BitConverter.ToUInt32(b, 12),
                FloorNormal = new Vector3(BitConverter.ToSingle(b, 24), BitConverter.ToSingle(b, 28), BitConverter.ToSingle(b, 32)),
                FloorD = BitConverter.ToSingle(b, 36),
                Vertices = new float[nv * 3],
                Indices = new int[ni],
            };
            Buffer.BlockCopy(b, 64, f.Vertices, 0, nv * 12);
            Buffer.BlockCopy(b, 64 + nv * 12, f.Indices, 0, ni * 4);
            return f;
        }

        void StartReader()
        {
            if (Time.unscaledTime < nextStart || !settings.surfaces_start) return;
            nextStart = Time.unscaledTime + 15f;
            if (process != null && !process.HasExited) return;
            string exe = ObjectMarkerSettings.Resolve(settings.surfaces_exe);
            if (!File.Exists(exe))
            {
                Debug.LogWarning($"[XRE] Room surface reader not started: {exe} is missing.");
                return;
            }
            try
            {
                var uri = new Uri(settings.surfaces_url);
                int me = Process.GetCurrentProcess().Id;
                process = Process.Start(new ProcessStartInfo(exe, $"--port {uri.Port} --parent {me}")
                {
                    UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(exe),
                });
                Debug.Log("[XRE] Room surface reader started.");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] Room surface reader not started: " + e.Message);
            }
        }

        void Update()
        {
            if (needStart)
            {
                needStart = false;
                StartReader();
            }
            var cal = TrainingObjects.Instance != null ? TrainingObjects.Instance.Calibration : null;
            var f = pending;
            if (f != null)
            {
                pending = null;
                shown = f;
                shownWith = null;
            }
            if (shown == null) return;
            if (cal == null)
            {
                if (meshObject != null) meshObject.SetActive(false);
                FloorKnown = false;
                Status = "The Kinect's surfaces wait for the room to be lined up with the Kinect.";
                return;
            }
            if (shownWith != cal || meshObject == null)
            {
                shownWith = cal;
                Build(shown, cal);
            }
            bool draw = Visible && material != null && Triangles > 0;
            if (meshObject.activeSelf != draw) meshObject.SetActive(draw);
        }

        void Build(Fetched f, KinectCalibration cal)
        {
            if (meshObject == null)
            {
                meshObject = new GameObject("Room Surfaces");
                meshObject.transform.SetParent(space, false);
                mesh = new Mesh { name = "Room Surfaces" };
                meshObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = meshObject.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            int nv = f.Vertices.Length / 3;
            var v = new Vector3[nv];
            for (int i = 0; i < nv; i++) v[i] = cal.ToTracking(new Vector3(f.Vertices[3 * i], f.Vertices[3 * i + 1], f.Vertices[3 * i + 2]));
            mesh.Clear();
            mesh.indexFormat = nv > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = v;
            mesh.triangles = f.Indices;
            mesh.RecalculateBounds();
            Triangles = f.Indices.Length / 3;
            Vector3 n = (cal.rotation * KinectCalibration.ToUnity(f.FloorNormal)).normalized;
            Vector3 p0 = cal.ToTracking(-f.FloorD * f.FloorNormal);
            FloorKnown = f.FloorNormal.sqrMagnitude > 0.5f && Mathf.Abs(n.y) > 0.7f;
            if (FloorKnown)
            {
                if (n.y < 0f) n = -n;
                FloorHeight = p0.y - (n.x * (0f - p0.x) + n.z * (0f - p0.z)) / n.y;
                FloorTiltDeg = Vector3.Angle(n, Vector3.up);
                SensorHeightM = f.FloorD;
            }
            Planes.Clear();
            if (f.Surfaces != null && f.Surfaces.TryGetValue("planes", out var list) && list is List<object> items)
                foreach (var o in items)
                {
                    if (!(o is Dictionary<string, object> d)) continue;
                    var p = new RoomPlane
                    {
                        Kind = d.TryGetValue("kind", out var k) ? k as string ?? "" : "",
                        HeightM = d.TryGetValue("height_m", out var h) ? Convert.ToSingle(h) : 0f,
                        AreaM2 = d.TryGetValue("area_m2", out var a) ? Convert.ToSingle(a) : 0f,
                        Centre = cal.ToTracking(Vec(d, "centre")),
                        Normal = (cal.rotation * KinectCalibration.ToUnity(Vec(d, "normal"))).normalized,
                    };
                    if (p.Normal.y < 0f) p.Normal = -p.Normal;
                    if (d.TryGetValue("outline", out var ol) && ol is List<object> pts)
                    {
                        var outline = new List<Vector3>();
                        foreach (var q in pts)
                            if (q is List<object> c && c.Count == 3) outline.Add(cal.ToTracking(new Vector3(Convert.ToSingle(c[0]), Convert.ToSingle(c[1]), Convert.ToSingle(c[2]))));
                        p.Outline = outline.ToArray();
                    }
                    Planes.Add(p);
                }
            DrawOutlines();
            Colliders();
            if (Time.unscaledTime >= nextLog)
            {
                nextLog = Time.unscaledTime + 60f;
                Debug.Log($"[XRE] Room surfaces from the Kinect: {Triangles} triangles, {Planes.Count} level surfaces; " +
                          (FloorKnown ? $"the Kinect's floor is {FloorHeight * 100f:0.0} cm from SteamVR's floor under the room's middle, tilted {FloorTiltDeg:0.0} deg; the Kinect {SensorHeightM:0.000} m above it." : "no floor seen."));
            }
        }

        float nextLog;

        static Vector3 Vec(Dictionary<string, object> d, string key)
        {
            if (!d.TryGetValue(key, out var o) || !(o is List<object> l) || l.Count != 3) return Vector3.zero;
            return new Vector3(Convert.ToSingle(l[0]), Convert.ToSingle(l[1]), Convert.ToSingle(l[2]));
        }

        // Things put down rest on the level surfaces, lying along the surface's longer way
        void Colliders()
        {
            if (colliderRoot == null)
            {
                colliderRoot = new GameObject("Room Surface Colliders").transform;
                colliderRoot.SetParent(space, false);
            }
            int k = 0;
            foreach (var p in Planes)
            {
                if (p.Kind == "floor" || p.Outline.Length < 3) continue;
                if (k >= colliders.Count)
                {
                    var go = new GameObject("Room Surface");
                    go.transform.SetParent(colliderRoot, false);
                    colliders.Add(go.AddComponent<BoxCollider>());
                }
                var c = colliders[k++];
                Vector3 up = p.Normal;
                Vector3 mean = Vector3.zero;
                foreach (var q in p.Outline) mean += q;
                mean /= p.Outline.Length;
                Vector3 a = Vector3.ProjectOnPlane(Vector3.right, up).normalized, b = Vector3.Cross(up, a);
                float xx = 0f, xy = 0f, yy = 0f;
                foreach (var q in p.Outline)
                {
                    float u = Vector3.Dot(q - mean, a), v = Vector3.Dot(q - mean, b);
                    xx += u * u; xy += u * v; yy += v * v;
                }
                float angle = 0.5f * Mathf.Atan2(2f * xy, xx - yy);
                Vector3 along = Mathf.Cos(angle) * a + Mathf.Sin(angle) * b, across = Vector3.Cross(up, along);
                float minA = float.MaxValue, maxA = float.MinValue, minB = float.MaxValue, maxB = float.MinValue;
                foreach (var q in p.Outline)
                {
                    float u = Vector3.Dot(q - mean, along), v = Vector3.Dot(q - mean, across);
                    minA = Mathf.Min(minA, u); maxA = Mathf.Max(maxA, u); minB = Mathf.Min(minB, v); maxB = Mathf.Max(maxB, v);
                }
                var t = c.transform;
                t.localRotation = Quaternion.LookRotation(across, up);
                t.localPosition = mean + along * ((minA + maxA) / 2f) + across * ((minB + maxB) / 2f) - up * 0.015f;
                c.size = new Vector3(maxA - minA, 0.03f, maxB - minB);
                c.gameObject.SetActive(true);
            }
            for (; k < colliders.Count; k++) colliders[k].gameObject.SetActive(false);
        }

        Transform colliderRoot;
        readonly List<BoxCollider> colliders = new List<BoxCollider>();

        void DrawOutlines()
        {
            int needed = settings.surfaces_outline ? Planes.FindAll(p => p.Kind != "floor").Count : 0;
            while (outlines.Count < needed)
            {
                if (lineMaterial == null)
                {
                    var sh = Shader.Find("Sprites/Default");
                    if (sh == null) break;
                    lineMaterial = new Material(sh) { name = "Room Surface Outline" };
                }
                var go = new GameObject("Room Surface Outline");
                go.transform.SetParent(space, false);
                var l = go.AddComponent<LineRenderer>();
                l.useWorldSpace = false;
                l.loop = true;
                l.widthMultiplier = 0.004f;
                l.sharedMaterial = lineMaterial;
                l.startColor = l.endColor = new Color(1f, 1f, 1f, 0.25f);
                l.shadowCastingMode = ShadowCastingMode.Off;
                outlines.Add(l);
            }
            int k = 0;
            foreach (var p in Planes)
            {
                if (p.Kind == "floor" || k >= outlines.Count) continue;
                var l = outlines[k++];
                l.positionCount = p.Outline.Length;
                for (int i = 0; i < p.Outline.Length; i++) l.SetPosition(i, p.Outline[i] + p.Normal * 0.003f);
                l.gameObject.SetActive(true);
            }
            for (; k < outlines.Count; k++) outlines[k].gameObject.SetActive(false);
        }
    }
}
