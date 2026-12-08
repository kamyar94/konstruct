using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // Draws the walkable area's edge as floor tape along SteamVR's boundary in tracking space
    public sealed class RoomBoundary : MonoBehaviour
    {
        [SerializeField] Material stripeMaterial;
        [SerializeField] Material cornerMaterial;
        [SerializeField] float stripeWidth = 0.05f;
        [SerializeField] float cornerArm = 0.30f;
        [SerializeField] bool readRoomSetup = true;
        [SerializeField] List<Vector3> corners = new List<Vector3>(RealRoom.BoundaryTracking);

        MeshFilter stripe, brackets;
        int boundsSeen;

        public static RoomBoundary Active { get; private set; }

        // Floor corners in tracking space
        public IReadOnlyList<Vector3> Corners => corners;
        public bool FromRoomSetup { get; private set; }

        void Awake() => Active = this;

        void Start()
        {
            if (!readRoomSetup || HeadsetLinkStatus.Active) return;
            List<Vector3> read = RealRoom.ReadBoundaryFile(RealRoom.FindChaperoneFile());
            if (read == null) return;
            FromRoomSetup = true;
            if (!SameOutline(read, corners))
            {
                corners = read;
                Build();
                Debug.Log($"[XRE] Room boundary from SteamVR's room setup: {read.Count} corners, {Mathf.Abs(RealRoom.SignedArea(read)):0.00} square metres.");
            }
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
        }

        void Update()
        {
            var reader = SteamVrReader.Active;
            if (!readRoomSetup || HeadsetLinkStatus.Active || reader == null || reader.BoundsVersion == boundsSeen) return;
            boundsSeen = reader.BoundsVersion;
            var live = reader.Bounds();
            if (live == null || SameOutline(live, corners)) return;
            FromRoomSetup = true;
            SetCorners(live);
            Debug.Log($"[XRE] Room boundary from SteamVR (headset reader): {live.Count} corners, {Mathf.Abs(RealRoom.SignedArea(live)):0.00} square metres, set up {reader.BoundsSetup}.");
        }

        static bool SameOutline(IList<Vector3> a, IList<Vector3> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
                if ((RealRoom.Flat(a[i]) - RealRoom.Flat(b[i])).magnitude > 0.01f) return false;
            return true;
        }

        public void SetCorners(IList<Vector3> points)
        {
            corners = new List<Vector3>(points);
            Build();
        }

        public void Build()
        {
            if (corners == null || corners.Count < 3) return;
            stripe = Part("Stripe", stripe, stripeMaterial);
            brackets = Part("Corner Brackets", brackets, cornerMaterial);
            Replace(stripe, RoomMeshes.PolygonBand(corners, 0f, stripeWidth, 0.003f));
            Replace(brackets, RoomMeshes.CornerBrackets(corners, stripeWidth, cornerArm, 0.0036f));
        }

        MeshFilter Part(string name, MeshFilter existing, Material material)
        {
            if (existing != null) return existing;
            Transform t = transform.Find(name);
            if (t == null)
            {
                t = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
                t.SetParent(transform, false);
            }
            var r = t.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return t.GetComponent<MeshFilter>();
        }

        static void Replace(MeshFilter filter, Mesh mesh)
        {
            Mesh old = filter.sharedMesh;
            filter.sharedMesh = mesh;
            if (old != null && Application.isPlaying) Destroy(old);
        }

        // Whether a world point lies over the real walkable area
        public bool ContainsWorld(Vector3 world) => corners.Count >= 3 && RealRoom.Contains(corners, transform.InverseTransformPoint(world));

        // Distance on the floor from a world point to the real boundary
        public float EdgeDistanceWorld(Vector3 world) => RealRoom.DistanceToEdge(corners, transform.InverseTransformPoint(world));
    }
}
