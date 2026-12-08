using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // The real sensors hang from the hall's ceiling rail grid
    public sealed class CeilingMounts : MonoBehaviour
    {
        public const float RailHeight = 4.2f, Spacing = 1f, RollSeconds = 0.4f, ArmReach = 0.75f, PulledUp = 0.3f;
        public const float Link = 0.08f;
        const float RailWidth = 0.08f, RailDepth = 0.12f, TubeRadius = 0.02f, ArmRadius = 0.012f;
        static readonly Color RailColour = new Color32(0x3D, 0x4A, 0x5A, 0xFF), CarriageColour = new Color32(0x9A, 0xA9, 0xBA, 0xFF),
            RodColour = new Color32(0x66, 0x76, 0x8A, 0xFF);

        public static CeilingMounts Active { get; private set; }

        sealed class Mount
        {
            public Transform Root, Carriage, Arm, Head, Collar;
            public Transform[] Tubes;
            public Vector3 From, To;     // the carriage's roll, along the ceiling
            public float RollStart = float.NegativeInfinity;
            public bool Placed;
        }

        readonly Dictionary<string, Mount> mounts = new Dictionary<string, Mount>();
        readonly HashSet<string> seen = new HashSet<string>();
        Material rail, carriage, rod, collar;
        Mesh cylinder, cube;

        public int Count => mounts.Count;
        // The grid's extent along the floor
        public static Vector2 GridMin => new Vector2(Mathf.Ceil(TrainingRoomLayout.RoomLeft + 0.25f), Mathf.Ceil(TrainingRoomLayout.RoomBack + 0.25f));
        public static Vector2 GridMax => new Vector2(Mathf.Floor(TrainingRoomLayout.RoomRight - 0.25f), Mathf.Floor(TrainingRoomLayout.RoomFront - 0.25f));

        public static CeilingMounts Ensure(Transform trainingLayer)
        {
            if (Active != null) return Active;
            var go = new GameObject("Ceiling Rails");
            go.transform.SetParent(trainingLayer, false);
            return go.AddComponent<CeilingMounts>();
        }

        void Awake() => Active = this;

        void OnDestroy()
        {
            if (Active == this) Active = null;
        }

        void Start()
        {
            cylinder = RoomMeshes.Cylinder(1f, 1f, 12);
            cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var stands = CameraStands.Active;
            var metal = stands != null && stands.MetalMaterial != null ? stands.MetalMaterial : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            rail = Tinted(metal, RailColour);
            carriage = Tinted(metal, CarriageColour);
            rod = Tinted(metal, RodColour);
            collar = stands != null && stands.RingMaterial != null ? stands.RingMaterial : metal;
            BuildGrid();
        }

        static Material Tinted(Material source, Color colour)
        {
            var m = new Material(source);
            m.SetColor("_BaseColor", colour);
            return m;
        }

        // The rails
        void BuildGrid()
        {
            Vector2 min = GridMin, max = GridMax;
            var grid = new GameObject("Rail Grid").transform;
            grid.SetParent(transform, false);
            for (float x = min.x; x <= max.x + 1e-3f; x += Spacing)
            {
                var t = Part("Rail X " + x.ToString("0"), cube, grid, rail);
                t.position = new Vector3(x, RailHeight + RailDepth / 2f, (min.y + max.y) / 2f);
                t.localScale = new Vector3(RailWidth, RailDepth, max.y - min.y + RailWidth);
            }
            for (float z = min.y; z <= max.y + 1e-3f; z += Spacing)
            {
                var t = Part("Rail Z " + z.ToString("0"), cube, grid, rail);
                t.position = new Vector3((min.x + max.x) / 2f, RailHeight + RailDepth / 2f, z);
                t.localScale = new Vector3(max.x - min.x + RailWidth, RailDepth, RailWidth);
            }
        }

        Transform Part(string name, Mesh mesh, Transform parent, Material material)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        Mount Make(string name)
        {
            var root = new GameObject("Mount " + name).transform;
            root.SetParent(transform, false);
            var m = new Mount
            {
                Root = root,
                Carriage = Part("Carriage", cube, root, carriage),
                Tubes = new[] { Part("Rod Tube 1", cylinder, root, rod), Part("Rod Tube 2", cylinder, root, rod), Part("Rod Tube 3", cylinder, root, rod) },
                Arm = Part("Arm", cylinder, root, rod),
                Head = Part("Link", cylinder, root, rod),
                Collar = Part("Collar", cylinder, root, collar),
            };
            m.Carriage.localScale = new Vector3(0.24f, 0.10f, 0.12f);
            m.Collar.localScale = new Vector3(0.032f, 0.012f, 0.032f);
            return m;
        }

        // The rail crossing nearest above a point, inside the grid
        public static Vector3 NearestCrossing(Vector3 p)
        {
            Vector2 min = GridMin, max = GridMax;
            float x = Mathf.Clamp(Mathf.Round(p.x / Spacing) * Spacing, min.x, max.x);
            float z = Mathf.Clamp(Mathf.Round(p.z / Spacing) * Spacing, min.y, max.y);
            return new Vector3(x, RailHeight, z);
        }

        public static Vector3 Roll(Vector3 from, Vector3 to, float elapsed, float seconds)
        {
            if (seconds <= 0f || elapsed >= seconds) return to;
            float t = Mathf.Clamp01(elapsed / seconds);
            return Vector3.Lerp(from, to, t * t * (3f - 2f * t));
        }

        // The mount's joints from the carriage to the sensor's collar
        public static void Joints(Vector3 carriage, Vector3 collarPoint, bool placed, out Vector3 rodBottom, out Vector3 armEnd, out Vector3 headEnd)
        {
            if (!placed)
            {
                rodBottom = armEnd = headEnd = carriage + Vector3.down * PulledUp;
                return;
            }
            float y = Mathf.Min(collarPoint.y + Link, carriage.y - 0.05f);
            rodBottom = new Vector3(carriage.x, y, carriage.z);
            armEnd = new Vector3(collarPoint.x, y, collarPoint.z);
            headEnd = collarPoint;
        }

        // The three tubes of a telescoping rod from 'top' down to 'bottom'
        public static (Vector3 a, Vector3 b)[] Tubes(Vector3 top, Vector3 bottom)
        {
            var list = new (Vector3, Vector3)[3];
            Vector3 d = bottom - top;
            for (int i = 0; i < 3; i++)
            {
                float s = Mathf.Max(0f, i / 3f - 0.03f), e = (i + 1) / 3f;
                list[i] = (top + d * s, top + d * e);
            }
            return list;
        }

        // The floor parts the mounts replace
        public static readonly string[] FloorParts = { "Leg", "Column", "Head", "Floor Ring", "Stand", "Stand Feet" };

        public static bool IsFloorPart(string name) => System.Array.IndexOf(FloorParts, name) >= 0;

        static void HideFloorParts(Transform root)
        {
            if (root == null) return;
            foreach (Transform t in root)
                if (IsFloorPart(t.name) && t.gameObject.activeSelf) t.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            seen.Clear();
            var twin = KinectTwin.Active;
            if (twin != null) HideFloorParts(twin.transform);
            if (twin != null && twin.Shown && twin.Sensor != null)
                Hang(KinectTwin.MemoryName, twin.Sensor.position + twin.Sensor.up * 0.04f, twin.Placed);
            var stands = CameraStands.Active;
            if (stands != null)
            {
                foreach (var s in stands.Stands)
                {
                    HideFloorParts(s.Root);
                    if (s.Body != null && s.Root != null && s.Root.gameObject.activeInHierarchy)
                        Hang("Camera " + s.Place.Name, s.Body.position + s.Body.up * 0.035f, !s.Dimmed);
                }
                foreach (var kv in stands.BaseStations)
                    if (kv.Value != null && kv.Value.gameObject.activeInHierarchy)
                        Hang("Base " + kv.Key, kv.Value.position + kv.Value.up * 0.05f, true);
            }
            foreach (var kv in mounts)
            {
                bool on = seen.Contains(kv.Key);
                if (kv.Value.Root.gameObject.activeSelf != on) kv.Value.Root.gameObject.SetActive(on);
            }
        }

        void Hang(string name, Vector3 collarPoint, bool placed)
        {
            seen.Add(name);
            float now = Time.unscaledTime;
            bool fresh = !mounts.TryGetValue(name, out var m);
            if (fresh) mounts[name] = m = Make(name);
            Vector3 target = NearestCrossing(collarPoint);
            Vector3 at = Roll(m.From, m.To, now - m.RollStart, RollSeconds);
            if (fresh || !m.Root.gameObject.activeSelf)
            {
                m.From = m.To = target;
                m.RollStart = float.NegativeInfinity;
                at = target;
            }
            else if ((target - m.To).sqrMagnitude > 1e-6f)
            {
                m.From = at;
                m.To = target;
                m.RollStart = now;
            }
            m.Placed = placed;
            Joints(at, collarPoint, placed, out Vector3 rodBottom, out Vector3 armEnd, out Vector3 headEnd);
            m.Carriage.position = at + new Vector3(0f, -0.05f, 0f);
            Vector3 top = at - new Vector3(0f, 0.10f, 0f);
            var tubes = Tubes(top, rodBottom);
            for (int i = 0; i < 3; i++) Stretch(m.Tubes[i], tubes[i].a, tubes[i].b, TubeRadius * (1f - 0.22f * i));
            m.Arm.gameObject.SetActive(placed);
            m.Head.gameObject.SetActive(placed);
            m.Collar.gameObject.SetActive(placed);
            if (!placed) return;
            Stretch(m.Arm, rodBottom, armEnd, ArmRadius);
            Stretch(m.Head, armEnd, headEnd + Vector3.up * 0.006f, ArmRadius);
            m.Collar.position = headEnd;
            m.Collar.rotation = Quaternion.identity;
        }

        // A unit cylinder from a to b with the given radius
        static void Stretch(Transform t, Vector3 a, Vector3 b, float radius)
        {
            Vector3 d = b - a;
            float length = d.magnitude;
            t.position = (a + b) / 2f;
            t.rotation = length > 1e-5f ? Quaternion.FromToRotation(Vector3.up, d / length) : Quaternion.identity;
            t.localScale = new Vector3(radius, Mathf.Max(length, 1e-4f), radius);
        }
    }
}
