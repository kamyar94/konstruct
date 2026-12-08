using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject.Quest3
{
    public sealed class RealRoomView : MonoBehaviour
    {
        public const float OutlineWidth = 0.006f;
        public const float EdgeLineWidth = 0.012f;
        public const float HandOnBoxM = 0.06f;
        public const float DotSize = 0.025f;

        public static readonly Color Tracked = UiKit.Accent, Unseen = UiKit.Caution, Held = UiKit.Safe, Edge = UiKit.Hivis;

        public bool RealShown { get; private set; }
        public bool Waiting { get; private set; }       // no link

        readonly List<GameObject> virtualRoom = new List<GameObject>();
        readonly List<GameObject> steamVrPlaced = new List<GameObject>();
        readonly List<GameObject> alwaysHidden = new List<GameObject>();
        public static bool DrawEdge = false;               // the yellow play-area line
        readonly Dictionary<ObjectView, Outline> outlines = new Dictionary<ObjectView, Outline>();
        readonly Dictionary<ObjectView, Transform> shadows = new Dictionary<ObjectView, Transform>();
        readonly Dictionary<Image, float> panelAlpha = new Dictionary<Image, float>();
        readonly List<ObjectView> virtualViews = new List<ObjectView>();
        Transform trackingSpace, room, realRoom;
        LineRenderer edge;
        int edgeKey;
        float nextScan;
        bool appliedReal, appliedWaiting, first = true;
        static Material unlit, shadowMaterial;

        sealed class Outline
        {
            public GameObject Root;
            public Material Material;
            public Transform LeftDot, RightDot;
            public Vector3 Size;
            public bool? BodyShown;
        }

        // The Quest set keeps the figures' places between runs
        void Awake() => FigurePlatforms.RememberAcrossRuns = FigurePlatforms.ArcAtStepStart = true;

        void OnDestroy() => FigurePlatforms.RememberAcrossRuns = FigurePlatforms.ArcAtStepStart = false;

        // The roots to work on, when the scene builder knows them
        public void Use(Transform cameraOffset, Transform trainingRoom)
        {
            trackingSpace = cameraOffset;
            room = trainingRoom;
            realRoom = cameraOffset != null ? cameraOffset.Find("Real Room") : null;
            nextScan = 0f;
        }

        void LateUpdate() => Tick();

        public void Tick()
        {
            if (Application.isPlaying && GetComponent<RoomScanSurfaces>() == null) gameObject.AddComponent<RoomScanSurfaces>();
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 0.5f;
                Scan();
            }
            bool linked = HeadsetLinkStatus.HasLink;
            bool real = QuestSetup.RealRoom;
            RealShown = real;
            Waiting = !linked;
            if (first || real != appliedReal || Waiting != appliedWaiting)
            {
                first = false;
                appliedReal = real;
                appliedWaiting = Waiting;
                foreach (var g in virtualRoom) if (g != null) g.SetActive(!real && linked);
                foreach (var g in steamVrPlaced) if (g != null) g.SetActive(linked);
                foreach (var g in alwaysHidden) if (g != null) g.SetActive(false);
                SetPanelsSolid(real);
            }
            if (DrawEdge) UpdateEdge(real && linked);
            UpdateRealObjects(real && linked);
            UpdateShadows(real && linked);
            UpdateBoardOutline(linked);
            UpdateTrainingArea(real && linked);
        }

        LineRenderer boardLine;
        public static readonly Vector3[] BoardCornersRoom =
        {
            new Vector3(0f, 0f, 0f), new Vector3(0.5485f, 0f, 0f), new Vector3(0.5485f, 0f, 0.7679f), new Vector3(0f, 0f, 0.7679f),
        };

        void UpdateBoardOutline(bool linked)
        {
            var link = QuestRoomLink.Instance;
            var cam = HeadsetLinkStatus.Camera;
            bool reading = (link != null && link.Pressing) || QuestSetup.CameraWanted;
            bool show = linked && reading && trackingSpace != null
                        && (cam == HeadsetLinkStatus.CameraState.SeesBoard || cam == HeadsetLinkStatus.CameraState.PartOfBoard);
            if (boardLine == null)
            {
                if (!show) return;
                boardLine = FloorLine("Board outline (real room)", 0.012f);
                var pts = new Vector3[4];
                for (int i = 0; i < 4; i++) pts[i] = RoomToUnity(BoardCornersRoom[i], 0.004f);
                boardLine.positionCount = 4;
                boardLine.SetPositions(pts);
            }
            boardLine.gameObject.SetActive(show);
            if (show) SetColour(boardLine.sharedMaterial, cam == HeadsetLinkStatus.CameraState.SeesBoard ? Held : Unseen);
        }

        LineRenderer areaLine;
        int areaKey;

        void UpdateTrainingArea(bool show)
        {
            var area = QuestSetup.TrainingArea;
            show &= area != null && area.Length >= 3 && trackingSpace != null;
            if (areaLine == null)
            {
                if (!show) return;
                areaLine = FloorLine("Training area (real room)", EdgeLineWidth);
                SetColour(areaLine.sharedMaterial, Edge);
            }
            areaLine.gameObject.SetActive(show);
            if (!show) return;
            int key = area.Length;
            foreach (var a in area) key = key * 31 + a.GetHashCode();
            if (key == areaKey) return;
            areaKey = key;
            areaLine.positionCount = area.Length;
            for (int i = 0; i < area.Length; i++) areaLine.SetPosition(i, RoomToUnity(new Vector3(area[i].x, 0f, -area[i].y), 0.003f));
        }

        // A closed line lying on the floor of the room, seen from above either way it faces
        LineRenderer FloorLine(string name, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(trackingSpace, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = true;
            line.widthMultiplier = width;
            line.alignment = LineAlignment.TransformZ;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var m = Unlit(Edge);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            line.sharedMaterial = m;
            line.numCornerVertices = 2;
            return line;
        }

        // A point in the board room in the line's frame
        static Vector3 RoomToUnity(Vector3 room, float up)
        {
            float ux = room.x, uz = -room.z;
            return new Vector3(ux, uz, -(room.y + up));
        }

        void OnDisable()
        {
            foreach (var g in virtualRoom) if (g != null) g.SetActive(true);
            foreach (var g in steamVrPlaced) if (g != null) g.SetActive(true);
            foreach (var g in alwaysHidden) if (g != null) g.SetActive(true);
            SetPanelsSolid(false);
            foreach (var kv in outlines) if (kv.Key != null) ShowBody(kv.Key, true);
        }

        void Scan()
        {
            if (trackingSpace == null)
            {
                var objs = TrainingObjects.Instance;
                if (objs != null) trackingSpace = objs.TrackingSpace;
                if (trackingSpace == null && RoomBoundary.Active != null && RoomBoundary.Active.transform.parent != null)
                    trackingSpace = RoomBoundary.Active.transform.parent.parent;
            }
            if (room == null) room = GameObject.Find("Training Room")?.transform;
            if (realRoom == null && trackingSpace != null) realRoom = trackingSpace.Find("Real Room");
            int before = virtualRoom.Count + steamVrPlaced.Count + alwaysHidden.Count;
            virtualRoom.Clear();
            steamVrPlaced.Clear();
            alwaysHidden.Clear();
            if (room != null)
                foreach (Transform c in room)
                {
                    if (c.name == "Work Cell")
                    {
                        steamVrPlaced.Add(c.gameObject);              // the marks on the real floor
                        var kinect = c.Find("Kinect Marker");
                        if (kinect != null) virtualRoom.Add(kinect.gameObject);
                        continue;
                    }
                    virtualRoom.Add(c.gameObject);
                }
            if (CeilingMounts.Active != null) virtualRoom.Add(CeilingMounts.Active.gameObject);
            if (realRoom != null)
                foreach (Transform c in realRoom)
                {
                    if (c.name.StartsWith("Boundary")) alwaysHidden.Add(c.gameObject);
                    else if (c.name == "Real Objects") steamVrPlaced.Add(c.gameObject);
                    else virtualRoom.Add(c.gameObject);
                }
            if (virtualRoom.Count + steamVrPlaced.Count + alwaysHidden.Count != before) first = true;
            virtualViews.Clear();
            virtualViews.AddRange(FindObjectsByType<ObjectView>(FindObjectsSortMode.None));
            Forget(outlines);
            foreach (var dead in new List<ObjectView>(shadows.Keys))
                if (dead == null) { if (shadows[dead] != null) Destroy(shadows[dead].gameObject); shadows.Remove(dead); }
        }

        void UpdateEdge(bool real)
        {
            var b = RoomBoundary.Active;
            if (b == null) return;
            foreach (var r in b.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = !real;
            if (edge == null)
            {
                var go = new GameObject("Play area edge (real room)");
                go.transform.SetParent(b.transform, false);
                edge = go.AddComponent<LineRenderer>();
                edge.useWorldSpace = false;
                edge.loop = true;
                edge.widthMultiplier = EdgeLineWidth;
                edge.alignment = LineAlignment.TransformZ;
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);     // lies flat
                var m = Unlit(Edge);
                if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
                edge.sharedMaterial = m;
                edge.numCornerVertices = 2;
            }
            edge.enabled = real;
            if (!real) return;
            var corners = b.Corners;
            int key = corners.Count;
            foreach (var c in corners) key = key * 31 + c.GetHashCode();
            if (key == edgeKey) return;
            edgeKey = key;
            edge.positionCount = corners.Count;
            for (int i = 0; i < corners.Count; i++)
            {
                var c = corners[i];
                edge.SetPosition(i, new Vector3(c.x, c.z, -0.004f));
            }
        }

        void UpdateRealObjects(bool real)
        {
            var objs = TrainingObjects.Instance;
            if (objs == null) return;
            foreach (var spec in objs.RealObjects)
            {
                var v = objs.RealView(spec.id);
                if (v == null) continue;
                if (!outlines.TryGetValue(v, out var o) || o.Root == null)
                    outlines[v] = o = BuildOutline(v, spec.Size);
                ShowBody(v, o, !real);
                o.Root.SetActive(real && v.gameObject.activeInHierarchy);
                if (!real) continue;
                var s = ObjectService.Find(spec.id);
                bool inHands = objs.InWearersHands(spec.id);
                bool seen = (s != null && s.Live) || inHands;
                bool left = HandOn(v, o.Size, true, out var lp), right = HandOn(v, o.Size, false, out var rp);
                bool held = inHands || (seen && left && right && OppositeSides(v, lp, rp));
                if (inHands && QuestHands.Instance != null)
                {
                    QuestHands.Instance.Hand(true, out lp);
                    QuestHands.Instance.Hand(false, out rp);
                }
                var colour = held ? Held : seen ? Tracked : Unseen;
                SetColour(o.Material, colour);
                o.LeftDot.gameObject.SetActive(held);
                o.RightDot.gameObject.SetActive(held);
                if (held)
                {
                    o.LeftDot.position = lp;
                    o.RightDot.position = rp;
                }
            }
        }

        static void Forget(Dictionary<ObjectView, Outline> d)
        {
            foreach (var dead in new List<ObjectView>(d.Keys)) if (dead == null) d.Remove(dead);
        }

        static void ShowBody(ObjectView v, Outline o, bool show)
        {
            if (o.BodyShown == show) return;
            o.BodyShown = show;
            ShowBody(v, show);
        }

        static void ShowBody(ObjectView v, bool show)
        {
            foreach (var r in v.GetComponentsInChildren<Renderer>(true))
                if (!r.gameObject.name.StartsWith("Outline")) r.enabled = show;
        }

        // A palm on the box
        static bool HandOn(ObjectView v, Vector3 size, bool left, out Vector3 palm)
        {
            palm = Vector3.zero;
            var hands = QuestHands.Instance;
            if (hands == null || !hands.Hand(left, out palm)) return false;
            Vector3 local = v.transform.InverseTransformPoint(palm) - new Vector3(0f, size.y / 2f, 0f);
            Vector3 half = size / 2f;
            Vector3 outside = new Vector3(Mathf.Max(0f, Mathf.Abs(local.x) - half.x), Mathf.Max(0f, Mathf.Abs(local.y) - half.y), Mathf.Max(0f, Mathf.Abs(local.z) - half.z));
            return outside.magnitude <= HandOnBoxM;
        }

        // Both hands on opposite sides of the box's middle
        static bool OppositeSides(ObjectView v, Vector3 l, Vector3 r)
        {
            Vector3 mid = v.transform.position + v.transform.up * (v.Spec != null ? v.Spec.Size.y / 2f : 0f);
            Vector3 a = Vector3.ProjectOnPlane(l - mid, v.transform.up), b = Vector3.ProjectOnPlane(r - mid, v.transform.up);
            return Vector3.Dot(a, b) < 0f;
        }

        Outline BuildOutline(ObjectView v, Vector3 size)
        {
            var root = new GameObject("Outline (real room)");
            root.transform.SetParent(v.transform, false);
            var mat = new Material(Unlit(Tracked));
            float w = OutlineWidth;
            Vector3 h = size / 2f;
            for (int axis = 0; axis < 3; axis++)
                for (int a = -1; a <= 1; a += 2)
                    for (int b = -1; b <= 1; b += 2)
                    {
                        var e = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        e.name = "Outline edge";
                        Destroy(e.GetComponent<Collider>());
                        e.transform.SetParent(root.transform, false);
                        Vector3 p = axis == 0 ? new Vector3(0f, a * h.y, b * h.z) : axis == 1 ? new Vector3(a * h.x, 0f, b * h.z) : new Vector3(a * h.x, b * h.y, 0f);
                        e.transform.localPosition = p + new Vector3(0f, h.y, 0f);
                        e.transform.localScale = axis == 0 ? new Vector3(size.x + w, w, w) : axis == 1 ? new Vector3(w, size.y + w, w) : new Vector3(w, w, size.z + w);
                        var r = e.GetComponent<MeshRenderer>();
                        r.sharedMaterial = mat;
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
            Transform Dot(string name)
            {
                var d = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                d.name = "Outline " + name;
                Destroy(d.GetComponent<Collider>());
                d.transform.SetParent(root.transform, false);
                d.transform.localScale = Vector3.one * DotSize;
                d.GetComponent<MeshRenderer>().sharedMaterial = Unlit(Held);
                d.SetActive(false);
                return d.transform;
            }
            return new Outline { Root = root, Material = mat, LeftDot = Dot("left palm"), RightDot = Dot("right palm"), Size = size };
        }

        // virtual boxes' shadows

        void UpdateShadows(bool real)
        {
            var objs = TrainingObjects.Instance;
            foreach (var v in virtualViews)
            {
                if (v == null || v.Spec == null || v.Spec.matched || (objs != null && objs.RealView(v.Spec.id) == v)) continue;
                if (!shadows.TryGetValue(v, out var s) || s == null) shadows[v] = s = BuildShadow(v);
                bool show = real && v.gameObject.activeInHierarchy;
                s.gameObject.SetActive(show);
                if (!show) continue;
                Vector3 floorUp = trackingSpace != null ? trackingSpace.up : Vector3.up;
                Vector3 floorPoint = trackingSpace != null ? trackingSpace.position : Vector3.zero;
                Vector3 at = v.transform.position - Vector3.Dot(v.transform.position - floorPoint, floorUp) * floorUp;
                float height = Vector3.Dot(v.transform.position - floorPoint, floorUp);
                s.position = at + floorUp * 0.002f;
                Vector3 along = Vector3.ProjectOnPlane(v.transform.forward, floorUp);
                if (along.sqrMagnitude < 1e-6f) along = Vector3.ProjectOnPlane(v.transform.up, floorUp);
                s.rotation = Quaternion.LookRotation(-floorUp, along);
                var size = v.Spec.Size;
                float grow = 1.25f + Mathf.Clamp01(height) * 0.6f;
                s.localScale = new Vector3(size.x * grow, size.z * grow, 1f);
                var r = s.GetComponent<MeshRenderer>();
                float alpha = Mathf.Lerp(0.45f, 0.1f, Mathf.Clamp01(height / 1.2f));
                if (r.material.HasProperty("_BaseColor")) r.material.SetColor("_BaseColor", new Color(0f, 0f, 0f, alpha));
                r.material.color = new Color(0f, 0f, 0f, alpha);
            }
        }

        Transform BuildShadow(ObjectView v)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Shadow (real room)";
            Destroy(q.GetComponent<Collider>());
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = ShadowMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            q.transform.SetParent(transform, false);
            return q.transform;
        }

        void SetPanelsSolid(bool solid)
        {
            if (!solid)
            {
                foreach (var kv in panelAlpha)
                    if (kv.Key != null) { var c = kv.Key.color; c.a = kv.Value; kv.Key.color = c; }
                panelAlpha.Clear();
                return;
            }
            foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (canvas.renderMode != RenderMode.WorldSpace || !canvas.isRootCanvas) continue;
                var rt = canvas.transform as RectTransform;
                if (rt == null) continue;
                float area = rt.rect.width * rt.rect.height;
                foreach (var img in canvas.GetComponentsInChildren<Image>(true))
                {
                    var c = img.color;
                    if (c.a <= 0.5f || c.a >= 0.999f || panelAlpha.ContainsKey(img)) continue;
                    var r = img.rectTransform.rect;
                    if (r.width * r.height < 0.2f * area) continue;                   // a back, not a chip or a tint
                    panelAlpha[img] = c.a;
                    c.a = 1f;
                    img.color = c;
                }
            }
        }

        static Material Unlit(Color c)
        {
            if (unlit == null) unlit = ObjectView.UnlitMaterial(Color.white, null);
            var m = new Material(unlit);
            SetColour(m, c);
            return m;
        }

        static void SetColour(Material m, Color c)
        {
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        }

        static Material ShadowMaterial()
        {
            if (shadowMaterial != null) return shadowMaterial;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Soft shadow" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) * 0.6f + Mathf.Sqrt(dx * dx + dy * dy) * 0.4f;
                    float a = Mathf.Clamp01(1f - Mathf.SmoothStep(0.55f, 1f, d));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            var m = new Material(shader != null ? shader : Shader.Find("Sprites/Default"));
            m.mainTexture = tex;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_Surface"))
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            SetColour(m, new Color(0f, 0f, 0f, 0.4f));
            return shadowMaterial = m;
        }
    }
}
