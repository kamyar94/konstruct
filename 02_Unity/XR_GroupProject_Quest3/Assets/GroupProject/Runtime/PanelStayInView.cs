using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace XRE.GroupProject
{
    // Stay in view, for the floating tablet
    [RequireComponent(typeof(PanelHandle))]
    public sealed class PanelStayInView : MonoBehaviour
    {
        public const float Margin = 0.05f, Depth = 0.06f, LowestEdge = 0.3f, HeadClear = 0.45f, BodyRadius = 0.3f, BoundaryInset = 0.1f;
        public const float FigureHeight = 2.0f, FigureMargin = 0.1f, WingGap = 0.016f;
        public const float FrameEdge = 0.012f, BelowFace = 0.064f, AboveFace = 0.075f;

        PanelHandle handle;
        RectTransform face;
        Vector2 faceSize;
        float heading;
        bool hasHeading, gliding, failed;
        CanvasPlacement.Spot spot;
        Vector3 glideHead, glideFrom, glideTo;
        float glideStart, glideSeconds, outFor, pausedUntil = float.NegativeInfinity, failedHeading;
        Vector3 failedHead;
        float raysAt = float.NegativeInfinity;
        XRRayInteractor[] rays = new XRRayInteractor[0];
        Transform rig;
        TrainingFlowManager flow;

        public bool On
        {
            get
            {
                if (DesktopStage.Instance != null) return false;
                if (flow == null) flow = FindFirstObjectByType<TrainingFlowManager>();
                var cues = flow != null ? flow.Cues : null;
                return cues == null || cues.stayInView;
            }
        }

        public bool Gliding => gliding;
        public CanvasPlacement.Spot Spot => spot;
        public Vector3 GlideTarget => glideTo;
        public Vector2 FaceSize => faceSize;
        // The box the obstacles are checked against
        public Vector2 BoxSize => faceSize + new Vector2(2f * FrameEdge, BelowFace + AboveFace);
        public static float BoxLift => (AboveFace - BelowFace) / 2f;
        public string Blocked { get; private set; } = "";
        public string Chosen { get; private set; } = "";
        public List<Vector3> LastArc { get; private set; }
        public Vector3 LastEye { get; private set; }
        public Vector3 LastLook { get; private set; }

        void Awake()
        {
            handle = GetComponent<PanelHandle>();
            var canvas = GetComponentInChildren<Canvas>(true);
            face = canvas != null ? (RectTransform)canvas.transform : null;
            faceSize = face != null ? Vector2.Scale(face.rect.size, new Vector2(face.lossyScale.x, face.lossyScale.y)) : TrainingRoomLayout.TabletSize;
            Vector3 c = TrainingRoomLayout.TabletCentre;
            spot = CanvasPlacement.SpotOf(Vector3.zero, 0f, c);
            handle.Released += OnReleased;
        }

        void OnDestroy()
        {
            if (handle != null) handle.Released -= OnReleased;
        }

        void OnReleased()
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (!hasHeading) Heading(cam.transform, 0f);
            spot = CanvasPlacement.SpotOf(cam.transform.position, heading, FaceCentre());
            gliding = false;
            failed = false;
            outFor = 0f;
        }

        public Vector3 FaceCentre() => face != null ? face.TransformPoint(face.rect.center) : transform.position;

        void Heading(Transform head, float dt)
        {
            float yaw = CanvasPlacement.Yaw(head.forward);
            heading = hasHeading ? CanvasPlacement.SmoothHeading(heading, yaw, dt) : yaw;
            hasHeading = true;
        }

        bool Pointed()
        {
            if (Time.unscaledTime - raysAt > 2f)
            {
                raysAt = Time.unscaledTime;
                rays = FindObjectsByType<XRRayInteractor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            }
            Transform tablet = face != null ? face : transform;
            foreach (var ray in rays)
                if (ray != null && ray.isActiveAndEnabled && ray.TryGetCurrentUIRaycastResult(out var hit) && hit.gameObject != null
                    && (hit.gameObject.transform.IsChildOf(transform) || hit.gameObject.transform.IsChildOf(tablet)))
                    return true;
            return false;
        }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            var cam = Camera.main;
            if (cam == null) return;
            Heading(cam.transform, dt);
            if (!On) { gliding = false; outFor = 0f; return; }
            if (handle.Held || Pointed() || LookSelect.FillingOn(transform) || LookSelect.FillingOn(transform.parent))
            {
                pausedUntil = Time.unscaledTime + CanvasPlacement.PauseAfterSeconds;
                gliding = false;
                outFor = 0f;
                return;
            }
            if (Time.unscaledTime < pausedUntil) return;
            Vector3 head = cam.transform.position;
            if (gliding)
            {
                float k = CanvasPlacement.Ease((Time.unscaledTime - glideStart) / glideSeconds);
                Vector3 centre = CanvasPlacement.OnArc(glideHead, glideFrom, glideTo, k);
                Vector3 bar = BarFor(centre, head, cam.transform.forward, out Quaternion turn);
                transform.SetPositionAndRotation(bar, turn);
                if (k >= 1f) gliding = false;
                return;
            }
            outFor = CanvasPlacement.InDeadZone(head, heading, spot, FaceCentre()) ? 0f : outFor + dt;
            if (outFor < CanvasPlacement.OutsideSeconds) return;
            if (failed && Mathf.Abs(Mathf.DeltaAngle(failedHeading, heading)) < CanvasPlacement.RetryDegrees
                && new Vector2(head.x - failedHead.x, head.z - failedHead.z).magnitude < CanvasPlacement.RetryMetres) return;
            Vector3 from = FaceCentre();
            Vector3 look = cam.transform.forward;
            bool clearWay = CanvasPlacement.Plan(head, heading, spot, from, c => Clear(c, head, look), out Vector3 to, out var arc, out var chosen);
            string why = Blocked;
            if (!clearWay)
            {
                to = CanvasPlacement.Fallback(head, heading, spot, c => Clear(c, head, look), c => Clear(c, head, look, false), out chosen);
                arc = CanvasPlacement.Arc(head, from, to);
            }
            Chosen = CanvasPlacement.Describe(spot, chosen);
            LastArc = arc;
            LastEye = head;
            LastLook = look;
            if (!clearWay) Debug.Log($"[XRE] Stay in view: no clear spot near its own ({why}); gliding to {Chosen} all the same.");
            else if (Chosen != "its spot") Debug.Log($"[XRE] Stay in view: its spot is blocked ({why}); gliding to {Chosen}.");
            gliding = true;
            failed = !clearWay;
            failedHeading = heading;
            failedHead = head;
            glideHead = head;
            glideFrom = from;
            glideTo = to;
            glideStart = Time.unscaledTime;
            glideSeconds = CanvasPlacement.GlideSeconds(CanvasPlacement.ArcDegrees(head, from, to));
        }

        // The bar's place and turn for a face centre, the face turned to the eye there
        Vector3 BarFor(Vector3 centre, Vector3 eye, Vector3 look, out Quaternion turn)
        {
            Vector3 local = face != null ? face.localPosition + face.localRotation * Vector3.Scale(face.rect.center, face.localScale) : Vector3.zero;
            Vector3 at = transform.position;
            turn = transform.rotation;
            for (int i = 0; i < 3; i++)
            {
                turn = handle.FacingFrom(at, eye, look);
                at = centre - turn * local;
            }
            return at;
        }

        // The tablet at a face centre, facing the eye, clear of everything listed above
        bool Clear(Vector3 centre, Vector3 eye, Vector3 look, bool inBoundary = true)
        {
            BarFor(centre, eye, look, out Quaternion turn);
            Quaternion faceTurn = face != null ? turn * face.localRotation : turn;
            Vector2 size = BoxSize;
            Vector3 middle = centre + faceTurn * Vector3.up * BoxLift;
            var wing = HudWing.Instance;
            if (wing != null && wing.Shown)
            {
                float extra = wing.WidthMetres + WingGap;
                middle += faceTurn * Vector3.right * (wing.Side * extra / 2f);
                size.x += extra;
            }
            return ClearOfRoom(middle, faceTurn, size, eye, inBoundary);
        }

        // Points across the face at a centre and turn
        public static List<Vector3> FaceGrid(Vector3 centre, Quaternion turn, Vector2 size, int across = 5, int down = 4)
        {
            var points = new List<Vector3>();
            for (int i = 0; i < across; i++)
                for (int j = 0; j < down; j++)
                    points.Add(centre + turn * new Vector3((i / (float)(across - 1) - 0.5f) * size.x, (j / (float)(down - 1) - 0.5f) * size.y, 0f));
            return points;
        }

        // The face's turn at a face centre, facing the eye there
        public Quaternion FaceTurnAt(Vector3 centre, Vector3 eye, Vector3 look)
        {
            BarFor(centre, eye, look, out Quaternion turn);
            return face != null ? turn * face.localRotation : turn;
        }

        public bool ClearOfRoom(Vector3 centre, Quaternion turn, Vector2 size, Vector3 eye, bool inBoundary = true)
        {
            var points = FaceGrid(centre, turn, size);
            foreach (var p in points) if (p.y < LowestEdge) return Block("the floor");
            foreach (var p in points)
            {
                if ((p - eye).magnitude < HeadClear) return Block("the head");
                if (p.y < eye.y && new Vector2(p.x - eye.x, p.z - eye.z).magnitude < BodyRadius) return Block("the body");
            }
            var platforms = FigurePlatforms.Instance;
            if (platforms != null)
                foreach (var f in platforms.Platforms)
                {
                    if (f == null || !f.isActiveAndEnabled) continue;
                    Vector3 at = f.transform.position;
                    float r = PlatformMath.RimRadius * f.Size + FigureMargin, top = at.y + FigureHeight * f.Size;
                    foreach (var p in points)
                        if (p.y <= top && new Vector2(p.x - at.x, p.z - at.z).magnitude < r) return Block("a figure platform");
                }
            var boundary = inBoundary && !QuestBoundary.Known ? RoomBoundary.Active : null;
            var questPoly = inBoundary && QuestBoundary.Known ? QuestBoundary.WorldCorners() : null;
            if (questPoly != null || (boundary != null && boundary.Corners != null && boundary.Corners.Count >= 3))
            {
                var poly = questPoly ?? new List<Vector3>();
                if (questPoly == null) foreach (var c in boundary.Corners) poly.Add(boundary.transform.TransformPoint(c));
                foreach (var p in points)
                    if (!RealRoom.Contains(poly, p) || RealRoom.DistanceToEdge(poly, p) < BoundaryInset) return Block("the room's boundary");
            }
            if (rig == null)
            {
                var origin = FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
                rig = origin != null ? origin.transform : null;
            }
            var half = new Vector3(size.x / 2f + Margin, size.y / 2f + Margin, Depth / 2f + Margin);
            foreach (var c in Physics.OverlapBox(centre, half, turn, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c == null || c.transform.IsChildOf(transform) || (rig != null && c.transform.IsChildOf(rig))) continue;
                if (HudWing.Instance != null && c.transform.IsChildOf(HudWing.Instance.transform)) continue;
                return Block(c.name);
            }
            return true;
        }

        bool Block(string what)
        {
            Blocked = what;
            return false;
        }
    }
}
