using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace XRE.GroupProject
{
    // Converts object poses between Kinect space, tracking space and a figure on the stage
    public static class ObjectFrames
    {
        // The pose in tracking space through the Kinect calibration
        public static Pose ToTracking(KinectCalibration cal, Vector3 kinect, Quaternion turn) =>
            new Pose(cal.ToTracking(kinect), (cal.rotation * turn).normalized);

        // The pose in tracking space back in the Kinect's space
        public static void FromTracking(KinectCalibration cal, Pose tracking, out Vector3 kinect, out Quaternion turn)
        {
            Quaternion inv = Quaternion.Inverse(cal.rotation);
            kinect = KinectCalibration.ToUnity(inv * (tracking.position - cal.translation));
            turn = (inv * tracking.rotation).normalized;
        }

        // Without a calibration
        public static Pose ViaSensor(Transform sensor, Vector3 kinect, Quaternion turn) =>
            new Pose(sensor.position + sensor.rotation * KinectCalibration.ToUnity(kinect), (sensor.rotation * turn).normalized);

        public static void FromSensor(Transform sensor, Pose world, out Vector3 kinect, out Quaternion turn)
        {
            Quaternion inv = Quaternion.Inverse(sensor.rotation);
            kinect = KinectCalibration.ToUnity(inv * (world.position - sensor.position));
            turn = (inv * world.rotation).normalized;
        }

        // The pose in a figure's own frame, as SkeletonView places its joints
        public static void ToFigure(Vector3 kinect, Quaternion turn, Vector3 spineBase, Ground g, bool mirror,
            out Vector3 local, out Quaternion rotation, out Vector3 scale)
        {
            Vector3 ez = Vec.Norm(Vec.Reject(Vector3.forward, g.Up));
            Vector3 ex = Vec.Norm(Vec.Reject(Vec.Reject(Vector3.right, g.Up), ez));
            Vector3 Map(Vector3 d, bool point)
            {
                Vector3 q = point ? d - spineBase : d;
                float x = Vector3.Dot(q, ex);
                float y = point ? g.Height(d) : Vector3.Dot(q, g.Up);
                return new Vector3(mirror ? x : -x, y, Vector3.Dot(q, ez));
            }
            // An axis of the object in the Kinect's own space
            Vector3 Axis(Vector3 a) => KinectCalibration.ToUnity(turn * a);
            local = Map(kinect, true);
            rotation = Quaternion.LookRotation(Map(Axis(Vector3.forward), false), Map(Axis(Vector3.up), false));
            scale = mirror ? new Vector3(-1f, 1f, 1f) : Vector3.one;
        }

        // A frame on the hands
        public static bool HandFrame(Vector3 leftKinect, Vector3 rightKinect, Vector3 upKinect, out Vector3 centre, out Quaternion frame)
        {
            Vector3 l = KinectCalibration.ToUnity(leftKinect), r = KinectCalibration.ToUnity(rightKinect), up = KinectCalibration.ToUnity(upKinect).normalized;
            centre = (l + r) / 2f;
            Vector3 x = Vec.Reject(r - l, up);
            frame = Quaternion.identity;
            if (x.magnitude < 0.05f) return false;
            x.Normalize();
            frame = Quaternion.LookRotation(Vector3.Cross(x, up), up);
            return true;
        }
    }

    // A physical object in the room or on a figure
    public sealed class ObjectView : MonoBehaviour
    {
        public enum Look { Solid, Held, Lost, Guide }

        static readonly Dictionary<int, Texture2D> markerTextures = new Dictionary<int, Texture2D>();
        static Material unlitTemplate;

        ObjectSpec spec;
        Transform body, markersRoot, grabRoot;
        readonly List<Renderer> bodyRenderers = new List<Renderer>();
        Material bodyMaterial;
        Color baseColour;
        Look look = (Look)(-1);
        bool showGrab = true;

        public ObjectSpec Spec => spec;
        public Collider Collider { get; private set; }

        public static ObjectView Create(Transform parent, ObjectSpec spec, string name = null)
        {
            var go = new GameObject(name ?? ("Object " + spec.name));
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<ObjectView>();
            v.Build(spec);
            return v;
        }

        public void Build(ObjectSpec s)
        {
            spec = s;
            for (int i = transform.childCount - 1; i >= 0; i--) Kill(transform.GetChild(i).gameObject);
            bodyRenderers.Clear();
            var kind = ObjectLibrary.Get(s.kind);
            Vector3 size = s.Size;
            body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            baseColour = ColourOf(kind.Material);
            bodyMaterial = LitMaterial(baseColour, kind.Material == "steel" ? 0.6f : 0.15f, kind.Material == "steel" ? 0.7f : 0f);
            GameObject shape;
            if (kind.Key == "rod")
            {
                shape = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                shape.transform.SetParent(body, false);
                shape.transform.localPosition = new Vector3(0f, size.y / 2f, 0f);
                shape.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                shape.transform.localScale = new Vector3(size.y, size.x / 2f, size.z);
            }
            else if (kind.Key == "drum")
            {
                shape = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                shape.transform.SetParent(body, false);
                shape.transform.localPosition = new Vector3(0f, size.y / 2f, 0f);
                shape.transform.localScale = new Vector3(size.x, size.y / 2f, size.z);
            }
            else
            {
                shape = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shape.transform.SetParent(body, false);
                shape.transform.localPosition = new Vector3(0f, size.y / 2f, 0f);
                shape.transform.localScale = size;
            }
            shape.name = "Shape";
            Kill(shape.GetComponent<Collider>());
            var r = shape.GetComponent<Renderer>();
            r.sharedMaterial = bodyMaterial;
            bodyRenderers.Add(r);
            if (kind.Key == "crate")
                foreach (float x in new[] { -1f, 1f })
                    AddBox(body, "Handle", new Vector3(x * (size.x / 2f + 0.001f), size.y * 0.8f, 0f), new Vector3(0.004f, 0.035f, Mathf.Min(0.12f, size.z * 0.4f)), LitMaterial(new Color(0.08f, 0.08f, 0.09f), 0.1f, 0f));
            var box = gameObject.GetComponent<BoxCollider>();
            if (box == null) box = gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, size.y / 2f, 0f);
            box.size = size;
            Collider = box;

            markersRoot = new GameObject("Markers").transform;
            markersRoot.SetParent(transform, false);
            foreach (var m in s.markers) AddMarker(m);
            grabRoot = new GameObject("Grab Points").transform;
            grabRoot.SetParent(transform, false);
            RebuildGrab();
            look = (Look)(-1);
            SetLook(Look.Solid);
        }

        void AddMarker(ObjectMarker m)
        {
            Vector3 n = m.Normal.normalized, up = m.Up.normalized;
            float side = m.size * (1f + 2f * ObjectLibrary.Quiet);
            if (m.face == "flag")
            {
                if (markersRoot.Find("Flag " + m.Center) == null)
                {
                    var card = AddBox(markersRoot, "Flag " + m.Center, m.Center, new Vector3(side, side, 0.003f), LitMaterial(new Color(0.85f, 0.85f, 0.82f), 0.1f, 0f));
                    var stem = AddBox(card.parent, "Flag Stem", new Vector3(m.Center.x, m.Center.y - side / 2f, 0f), new Vector3(0.01f, 0.02f, 0.01f), card.GetComponent<Renderer>().sharedMaterial);
                    stem.name = "Flag Stem";
                }
            }
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Marker " + m.id;
            Kill(quad.GetComponent<Collider>());
            quad.transform.SetParent(markersRoot, false);
            quad.transform.localPosition = m.Center + n * (m.face == "flag" ? 0.0025f : 0.0015f);
            quad.transform.localRotation = Quaternion.LookRotation(-n, up);
            quad.transform.localScale = new Vector3(side, side, 1f);
            quad.GetComponent<Renderer>().sharedMaterial = MarkerMaterial(m.id);
        }

        public void RebuildGrab()
        {
            if (grabRoot == null || spec == null) return;
            for (int i = grabRoot.childCount - 1; i >= 0; i--) Kill(grabRoot.GetChild(i).gameObject);
            var mat = UnlitMaterial(UiKit.Accent, null);
            foreach (var g in spec.grab)
            {
                var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                dot.name = "Grab " + g.name;
                Kill(dot.GetComponent<Collider>());
                dot.transform.SetParent(grabRoot, false);
                dot.transform.localPosition = g.Point;
                dot.transform.localScale = Vector3.one * 0.035f;
                dot.GetComponent<Renderer>().sharedMaterial = mat;
                var stick = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                stick.name = "Hand Direction";
                Kill(stick.GetComponent<Collider>());
                stick.transform.SetParent(dot.transform, false);
                Vector3 n = g.Normal.sqrMagnitude > 0.01f ? g.Normal.normalized : Vector3.up;
                stick.transform.localRotation = Quaternion.FromToRotation(Vector3.up, n);
                stick.transform.localPosition = n * 1.6f;
                stick.transform.localScale = new Vector3(0.25f, 1.6f, 0.25f);
                stick.GetComponent<Renderer>().sharedMaterial = mat;
            }
            grabRoot.gameObject.SetActive(showGrab);
        }

        public bool ShowGrabPoints
        {
            get => showGrab;
            set
            {
                showGrab = value;
                if (grabRoot != null) grabRoot.gameObject.SetActive(value);
            }
        }

        public bool ShowMarkers
        {
            get => markersRoot != null && markersRoot.gameObject.activeSelf;
            set { if (markersRoot != null) markersRoot.gameObject.SetActive(value); }
        }

        // The look for the object's state
        public void SetLook(Look l)
        {
            if (l == look || bodyMaterial == null) return;
            look = l;
            Color c = l switch
            {
                Look.Held => Color.Lerp(baseColour, UiKit.Resting, 0.35f),
                Look.Lost => Color.Lerp(baseColour, UiKit.Backdrop, 0.65f),
                Look.Guide => Color.Lerp(baseColour, UiKit.Reference, 0.45f),
                _ => baseColour,
            };
            bodyMaterial.color = c;
            if (bodyMaterial.HasProperty("_BaseColor")) bodyMaterial.SetColor("_BaseColor", c);
        }

        // Places the object at a pose in its parent's space
        public void SetLocal(Vector3 position, Quaternion rotation, Vector3 scale)
        {
            transform.localPosition = position;
            transform.localRotation = rotation;
            transform.localScale = scale;
        }

        static Color ColourOf(string material) => material switch
        {
            "plastic" => UiKit.Hex("#2E6FA8"),
            "wood" => UiKit.Hex("#B88A57"),
            "steel" => UiKit.Hex("#8E979F"),
            "cloth" => UiKit.Hex("#C9B98F"),
            _ => UiKit.Hex("#A8814F"),
        };

        static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        static Transform AddBox(Transform parent, string name, Vector3 centre, Vector3 size, Material mat)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.name = name;
            Kill(b.GetComponent<Collider>());
            b.transform.SetParent(parent, false);
            b.transform.localPosition = centre;
            b.transform.localScale = size;
            b.GetComponent<Renderer>().sharedMaterial = mat;
            return b.transform;
        }

        public static Material LitMaterial(Color c, float smoothness, float metallic)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(shader != null ? shader : Shader.Find("Standard")) { color = c };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            return m;
        }

        public static Material UnlitMaterial(Color c, Texture tex)
        {
            if (unlitTemplate == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                unlitTemplate = new Material(shader != null ? shader : Shader.Find("Unlit/Texture"));
            }
            var m = new Material(unlitTemplate) { color = c };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (tex != null)
            {
                m.mainTexture = tex;
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            }
            return m;
        }

        // The marker's printed picture
        static Material MarkerMaterial(int id) => UnlitMaterial(Color.white, MarkerTexture(id));

        public static Texture2D MarkerTexture(int id)
        {
            if (markerTextures.TryGetValue(id, out var t) && t != null) return t;
            string path = ObjectStore.MarkerPicture(id);
            t = new Texture2D(2, 2, TextureFormat.RGB24, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Marker " + id };
            bool loaded = false;
            try
            {
                if (File.Exists(path)) loaded = t.LoadImage(File.ReadAllBytes(path));
            }
            catch (System.Exception) { }
            if (!loaded)
            {
                t.Reinitialize(8, 8);
                var px = new Color32[64];
                for (int y = 0; y < 8; y++)
                    for (int x = 0; x < 8; x++)
                        px[y * 8 + x] = x == 0 || y == 0 || x == 7 || y == 7 ? new Color32(255, 255, 255, 255) : new Color32(20, 22, 26, 255);
                t.SetPixels32(px);
                t.Apply();
                return t;                       // not cached
            }
            markerTextures[id] = t;
            return t;
        }

        // Forgets the loaded marker pictures
        public static void ForgetMarkerPictures() => markerTextures.Clear();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            markerTextures.Clear();
            unlitTemplate = null;
        }
    }
}
