using System;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace XRE.GroupProject
{
    // The knob on the STAND mark, in the headset scene
    public sealed class StandKnob : MonoBehaviour
    {
        public const float BallHeight = 1.05f, BallRadius = 0.055f, StemRadius = 0.008f, PickRadius = 0.11f, StemPick = 0.05f;
        public const float HideMetres = 0.30f, ShowMetres = 0.45f;
        public const float GrowSeconds = 0.15f, HoverScale = 1.2f;
        public const float ArrowAhead = 0.88f, ArrowWidth = 0.22f, ArrowLength = 0.16f, ArrowNotch = 0.05f, ArrowLift = 0.006f;
        public const float HintWidth = 600f, HintHeight = 92f, HintSize = 56f, HintPad = 16f, HintAbove = 0.16f;
        public const string HintText = "Go to STAND";
        const float AgainSeconds = 0.5f;

        public static StandKnob Active { get; private set; }
        public static event Action Went;

        RoomAligner aligner;
        float nextAlignerSearch;
        StandKnobInteractable pick;
        Transform post, ball, arrow;
        Renderer ballRenderer, stemRenderer, arrowRenderer;
        Collider[] picks;
        Canvas hintCanvas;
        Image hintPill;
        TMP_Text hintLabel;
        float grow, arrowGrow, lastGoAt = float.NegativeInfinity;
        bool shown, hovered;

        public bool Shown => shown;
        public bool ArrowShown => arrowGrow > 0.01f;
        public bool HintShown => hintCanvas != null && hintCanvas.gameObject.activeSelf;
        public string Hint => hintLabel != null ? hintLabel.text : "";
        public int Goes { get; private set; }
        public Vector3 Ahead => SpotForward;

        public static StandKnob Build(Transform standPoint)
        {
            if (standPoint == null) return null;
            var existing = standPoint.GetComponentInChildren<StandKnob>(true);
            if (existing != null) return existing;
            var go = new GameObject("Stand Knob");
            go.transform.SetParent(standPoint, false);
            return go.AddComponent<StandKnob>();
        }

        void Awake()
        {
            BuildParts();
            pick = gameObject.AddComponent<StandKnobInteractable>();
            pick.Knob = this;
            post.gameObject.SetActive(false);
            arrow.gameObject.SetActive(false);
        }

        void OnEnable() => Active = this;

        void OnDisable()
        {
            if (Active == this) Active = null;
        }

        // Only the headset scene has the knob
        void Start()
        {
            if (IteScene.Current != IteScene.Kind.VR) gameObject.SetActive(false);
        }

        internal bool Owns(Collider c)
        {
            if (c == null || picks == null) return false;
            foreach (var p in picks) if (p == c) return true;
            return false;
        }

        // Brings the person onto the mark
        public bool Go()
        {
            float now = Time.unscaledTime;
            if (now - lastGoAt < AgainSeconds) return false;
            lastGoAt = now;
            if (aligner == null) aligner = FindFirstObjectByType<RoomAligner>();
            if (aligner != null) aligner.RecentreOnUser();
            else MoveOnto(transform.parent != null ? transform.parent : transform);
            Goes++;
            Went?.Invoke();
            return true;
        }

        static void MoveOnto(Transform spot)
        {
            var origin = FindFirstObjectByType<XROrigin>();
            var cam = Camera.main;
            if (origin == null || cam == null) return;
            Vector3 f = Vector3.ProjectOnPlane(spot.forward, Vector3.up);
            if (f.sqrMagnitude > 1e-6f) origin.MatchOriginUpCameraForward(Vector3.up, f.normalized);
            origin.MoveCameraToWorldLocation(new Vector3(spot.position.x, cam.transform.position.y, spot.position.z));
        }

        void Update()
        {
            var cam = Camera.main;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            Vector3 spot = SpotPosition;
            float d = cam != null ? StandKnobMath.FloorDistance(cam.transform.position, spot) : 0f;
            shown = cam != null && StandKnobMath.Shown(shown, d);
            Vector3 ahead = SpotForward;

            grow = Mathf.MoveTowards(grow, shown ? 1f : 0f, dt / GrowSeconds);
            arrowGrow = Mathf.MoveTowards(arrowGrow, shown ? 1f : 0f, dt / GrowSeconds);
            if (picks != null) foreach (var p in picks) if (p != null && p.enabled != shown) p.enabled = shown;
            hovered = shown && pick != null && pick.isHovered;

            bool postOn = grow > 0.001f;
            if (post.gameObject.activeSelf != postOn) post.gameObject.SetActive(postOn);
            post.localScale = Vector3.one * Smooth(grow);
            ball.localScale = Vector3.one * (BallRadius * 2f * (hovered ? HoverScale : 1f));
            SetColour(ballRenderer, hovered ? UiKit.AccentHover : UiKit.Accent, hovered ? 1f : 0.55f);
            bool arrowOn = arrowGrow > 0.001f;
            if (arrow.gameObject.activeSelf != arrowOn) arrow.gameObject.SetActive(arrowOn);
            arrow.localScale = Vector3.one * Smooth(arrowGrow);
            arrow.SetPositionAndRotation(spot + ahead * ArrowAhead + Vector3.up * ArrowLift, Quaternion.LookRotation(ahead, Vector3.up));
            UpdateHint(cam);
        }

        Vector3 SpotPosition => transform.position;
        Vector3 SpotForward
        {
            get
            {
                if (aligner == null && Time.unscaledTime >= nextAlignerSearch)
                {
                    aligner = FindFirstObjectByType<RoomAligner>();
                    nextAlignerSearch = Time.unscaledTime + 1f;
                }
                Vector3 f = aligner != null ? aligner.TrainingForward : transform.forward;
                f.y = 0f;
                return f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward;
            }
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);

        void UpdateHint(Camera cam)
        {
            bool on = hovered && cam != null;
            if (hintCanvas.gameObject.activeSelf != on) hintCanvas.gameObject.SetActive(on);
            if (!on) return;
            if (hintCanvas.worldCamera == null || !hintCanvas.worldCamera.isActiveAndEnabled) hintCanvas.worldCamera = cam;
            Vector3 at = transform.position + Vector3.up * (BallHeight + HintAbove);
            Vector3 look = at - cam.transform.position;
            float dist = look.magnitude;
            float s = Mathf.Clamp(dist / FigurePlatform.PlateDistance, FigurePlatform.PlateScaleMin, FigurePlatform.PlateScaleMax) * 0.001f;
            var rt = (RectTransform)hintCanvas.transform;
            look.y = 0f;
            rt.SetPositionAndRotation(at, look.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(look.normalized, Vector3.up) : Quaternion.identity);
            Vector3 ps = rt.parent != null ? rt.parent.lossyScale : Vector3.one;
            rt.localScale = new Vector3(s / Mathf.Max(1e-6f, ps.x), s / Mathf.Max(1e-6f, ps.y), s / Mathf.Max(1e-6f, ps.z));
        }

        void BuildParts()
        {
            if (post != null) return;
            post = Child(transform, "Post");
            var stem = Shape(post, "Stem", PrimitiveType.Cylinder, UiKit.Muted, 0f);
            stem.localPosition = new Vector3(0f, BallHeight / 2f, 0f);
            stem.localScale = new Vector3(StemRadius * 2f, BallHeight / 2f, StemRadius * 2f);
            stemRenderer = stem.GetComponent<Renderer>();
            ball = Shape(post, "Ball", PrimitiveType.Sphere, UiKit.Accent, 0.55f);
            ball.localPosition = new Vector3(0f, BallHeight, 0f);
            ball.localScale = Vector3.one * BallRadius * 2f;
            ballRenderer = ball.GetComponent<Renderer>();

            arrow = Child(transform, "Face Arrow");
            arrow.localPosition = new Vector3(0f, ArrowLift, ArrowAhead);
            var mf = arrow.gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = ArrowMesh();
            arrowRenderer = arrow.gameObject.AddComponent<MeshRenderer>();
            arrowRenderer.sharedMaterial = NewMaterial("Arrow");
            arrowRenderer.shadowCastingMode = ShadowCastingMode.Off;
            SetColour(arrowRenderer, UiKit.Accent, 0.55f);

            var ballPick = post.gameObject.AddComponent<SphereCollider>();
            ballPick.center = new Vector3(0f, BallHeight, 0f);
            ballPick.radius = PickRadius;
            var stemPick = Child(post, "Stem Pick").gameObject.AddComponent<CapsuleCollider>();
            stemPick.center = new Vector3(0f, BallHeight / 2f, 0f);
            stemPick.height = BallHeight;
            stemPick.radius = StemPick;
            Rect m = TrainingRoomLayout.StandMark;
            var floorPick = Child(transform, "Mark Pick").gameObject.AddComponent<BoxCollider>();
            floorPick.center = new Vector3(m.center.x, 0.012f, m.center.y);
            floorPick.size = new Vector3(m.width, 0.024f, m.height);
            picks = new Collider[] { ballPick, stemPick, floorPick };

            BuildHint();
        }

        void BuildHint()
        {
            var go = new GameObject("Stand Knob Hint", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            hintCanvas = go.AddComponent<Canvas>();
            hintCanvas.renderMode = RenderMode.WorldSpace;
            hintCanvas.vertexColorAlwaysGammaSpace = true;
            var rt = (RectTransform)go.transform;
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(HintWidth, HintHeight);
            rt.localScale = Vector3.one * 0.001f;
            hintPill = UiKit.Block(rt, "Hint", Vector2.zero, new Vector2(HintWidth, HintHeight), UiKit.Surface, HintHeight / 2f);
            hintLabel = UiKit.OneLine(hintPill.transform, "Text", HintText, Vector2.zero, new Vector2(HintWidth, HintHeight), HintSize, UiKit.Text, false,
                TextAlignmentOptions.Center);
            UiKit.Fill(hintLabel.rectTransform);
            hintLabel.margin = new Vector4(24f, 0f, 24f, 0f);
            float w = Mathf.Min(HintWidth, hintLabel.GetPreferredValues(HintText).x + HintPad);
            var prt = hintPill.rectTransform;
            prt.anchoredPosition = new Vector2((HintWidth - w) / 2f, prt.anchoredPosition.y);
            prt.sizeDelta = new Vector2(w, HintHeight);
            hintCanvas.worldCamera = Camera.main;
            go.SetActive(false);
        }

        static Transform Child(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static Transform Shape(Transform parent, string name, PrimitiveType type, Color colour, float glow)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = PrimitiveMesh(type);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = NewMaterial(name);
            r.shadowCastingMode = ShadowCastingMode.Off;
            SetColour(r, colour, glow);
            return go.transform;
        }

        static Mesh sphereMesh, cylinderMesh, arrowMesh;

        static Mesh PrimitiveMesh(PrimitiveType type)
        {
            Mesh cached = type == PrimitiveType.Sphere ? sphereMesh : cylinderMesh;
            if (cached != null) return cached;
            var tmp = GameObject.CreatePrimitive(type);
            cached = tmp.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(tmp);
            if (type == PrimitiveType.Sphere) sphereMesh = cached;
            else cylinderMesh = cached;
            return cached;
        }

        // A flat arrowhead with a notch at its back, pointing along +z, seen from above
        static Mesh ArrowMesh()
        {
            if (arrowMesh != null) return arrowMesh;
            float w = ArrowWidth / 2f, l = ArrowLength / 2f;
            arrowMesh = new Mesh { name = "Stand Knob Arrow", hideFlags = HideFlags.DontSave };
            arrowMesh.vertices = new[] { new Vector3(0f, 0f, l), new Vector3(w, 0f, -l), new Vector3(0f, 0f, -l + ArrowNotch), new Vector3(-w, 0f, -l) };
            arrowMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            arrowMesh.RecalculateNormals();
            arrowMesh.RecalculateBounds();
            return arrowMesh;
        }

        static Material NewMaterial(string name)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(shader != null ? shader : Shader.Find("Standard")) { name = "Stand Knob " + name };
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.3f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            return m;
        }

        // The part's colour, shining by glow so it reads the same in shade and light
        static void SetColour(Renderer r, Color c, float glow)
        {
            if (r == null) return;
            var m = r.sharedMaterial;
            if (m == null) return;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (!m.HasProperty("_EmissionColor")) return;
            if (glow > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                m.SetColor("_EmissionColor", c * glow);
            }
            else
            {
                m.DisableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
            }
        }

        void OnDestroy()
        {
            foreach (var r in new[] { ballRenderer, stemRenderer, arrowRenderer })
                if (r != null && r.sharedMaterial != null) Destroy(r.sharedMaterial);
        }
    }

    // Lets the wands' rays interact with the STAND knob: grip, trigger and teleport release
    public sealed class StandKnobInteractable : XRBaseInteractable
    {
        public StandKnob Knob;

        protected override void Awake()
        {
            interactionLayers = InteractionLayerMask.GetMask("Default", "Teleport");
            base.Awake();
        }

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            if (!(args.interactorObject is XRRayInteractor)) Press(args.interactorObject);
        }

        protected override void OnSelectExited(SelectExitEventArgs args)
        {
            base.OnSelectExited(args);
            if (args.isCanceled || !(args.interactorObject is XRRayInteractor ray) || Knob == null) return;
            if (ray.TryGetCurrent3DRaycastHit(out var hit) && Knob.Owns(hit.collider)) Press(ray);
        }

        public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase updatePhase)
        {
            base.ProcessInteractable(updatePhase);
            if (updatePhase != XRInteractionUpdateOrder.UpdatePhase.Dynamic) return;
            foreach (var who in interactorsHovering)
                if (who is XRBaseInputInteractor input && !(who is XRRayInteractor) && input.activateInput != null &&
                    input.activateInput.ReadWasPerformedThisFrame())
                {
                    Press(input);
                    break;
                }
        }

        void Press(object who)
        {
            if (Knob != null && Knob.Go()) Pulse(who, UiSound.ClickPulse, UiSound.ClickPulseSeconds);
        }

        static void Pulse(object who, float amplitude, float seconds)
        {
            if (who is XRBaseInputInteractor input) input.SendHapticImpulse(amplitude, seconds);
        }
    }

    // When the STAND knob shows and how far the head looks away from the Kinect
    public static class StandKnobMath
    {
        public static float FloorDistance(Vector3 head, Vector3 spot)
        {
            float dx = head.x - spot.x, dz = head.z - spot.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        // Shown beyond ShowMetres
        public static bool Shown(bool wasShown, float floorDistance) =>
            floorDistance > (wasShown ? StandKnob.HideMetres : StandKnob.ShowMetres);

        // The angle along the floor between where the head looks and the spot's forward, in degrees
        public static float FacingOff(Vector3 headForward, Vector3 spotForward)
        {
            Vector3 a = Vector3.ProjectOnPlane(headForward, Vector3.up), b = Vector3.ProjectOnPlane(spotForward, Vector3.up);
            if (a.sqrMagnitude < 1e-4f || b.sqrMagnitude < 1e-4f) return 0f;
            return Vector3.Angle(a, b);
        }
    }
}
