using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Hands;
using UnityEngine.XR.OpenXR.Input;
using Pose = UnityEngine.Pose;

namespace XRE.GroupProject.Quest3
{
    // The setup menu in the headset, over the real room
    [DefaultExecutionOrder(-20)]
    public sealed class HeadsetMenuPanel : MonoBehaviour
    {
        public const float Width = 1.2f, Distance = 1.0f, BelowEyes = 0f, Border = 0.02f;
        public const float BarWidth = 0.36f, BarHeight = 0.035f, BarGap = 0.05f;
        public const float StepUp = 0.12f, StepSeconds = 0.5f, CardAbove = 0.07f;
        // The reading's words where the wearer looks
        public const float GazeDistance = 1.2f, GazeBelow = 0.25f, GazeTopDegrees = 12f, GazeMaxWidth = 0.5f, RingOuter = 0.1f;
        public const float GazeShowRead = 2f, GazeShowNotRead = 4f, GazeFade = 0.3f;
        public const float GazeOffMenu = 0.05f, GazeGiveWaySeconds = 0.2f;
        public const string ReadWords = "The board is read. The menu is back in front of you.";
        const int CardFontSize = 64;
        const float CardCharacterSize = 0.0045f, GazeCharacterSize = CardCharacterSize * GazeDistance / Distance;
        const float GazePadX = 0.02f, GazePadY = 0.016f, LineHeightEm = 1.15f;
        public const float PokeHover = 0.08f, PokePress = 0.008f, PokeRelease = 0.02f, PokeBehind = 0.05f;
        public const float PinchPress = 0.8f, PinchRelease = 0.6f, TriggerPress = 0.6f, TriggerRelease = 0.4f;
        public const float PinchCloseMetres = 0.02f, PinchOpenMetres = 0.035f, SteadyMetres = 0.03f;
        public const float BarZoneWidth = 0.46f, BarZoneHeight = 0.1f;
        public const float TwoFingerDepth = 0.015f, TwoFingerGap = 0.035f, ScrollPerMetre = 60f;

        // What each hand did this frame, for the hands log
        public struct HandState
        {
            public bool Counts, Aim, IndexPinch, Pinched, TwoFingers, RayOnPanel, PokeNear, Pointing, OtherClick, EdgeGrab;
            public float Strength, Gap, Depth;
            public Vector2 PokeUv, RayUv;
        }
        public readonly HandState[] Hands = new HandState[2];
        readonly OneEuro[] rayFrom = { new OneEuro(0.8f, 0.8f), new OneEuro(0.8f, 0.8f) }, rayDir = { new OneEuro(0.35f, 0.6f), new OneEuro(0.35f, 0.6f) };
        readonly PinchRayHold[] holds = { new PinchRayHold(), new PinchRayHold() };
        readonly bool[] swiping = new bool[2];
        readonly float[] swipeY = new float[2];

        // Index and middle fingertips together on the panel
        public static bool TwoFingers(float indexDepth, float middleDepth, float tipsApart) =>
            indexDepth < PokeHover && middleDepth < TwoFingerDepth && middleDepth > -PokeBehind && tipsApart < TwoFingerGap;
        public const float RayLength = 3f, ScrollPerSecond = 6f, BuzzAmplitude = 0.4f, BuzzSeconds = 0.03f;
        public const string CalibrateWords = "Look at the board and hold still";
        public const int RightRay = 0, LeftRay = 1, RightPoke = 2, LeftPoke = 3, RightPinch = 4, LeftPinch = 5;
        const int UiLayer = 5;
        static readonly Color Cyan = new Color(0.22f, 0.78f, 0.96f), BackColour = new Color(0.055f, 0.067f, 0.086f),
            BarColour = new Color(0.36f, 0.39f, 0.44f), BarLit = new Color(0.62f, 0.66f, 0.72f);

        public delegate bool PointerSink(int pointer, Vector2 uv, bool pressed, float scroll);

        // The menu's picture
        public static Func<Texture> Picture;
        public static Func<bool> Wanted;
        public static PointerSink Point;
        // The panel is up in the headset
        public static bool Shown { get; private set; }
        // This panel is up
        public bool Up => up;
        bool up;
        public static event Action<bool> ShownChanged;
        public static event Action PutOnNow;

        public static HeadsetMenuPanel Instance { get; private set; }

        [SerializeField] Camera head;
        [SerializeField] Transform room, leftController, rightController;
        [Tooltip("While the panel is up, the headset shows only the real room, the panel and the rays.")]
        [SerializeField] bool hideSceneWhileShown = true;

        Transform root, picture, back, bar, card, calibrateRing;
        TextMesh cardWords;
        Transform gazeWords, gazeBack;
        TextMesh gazeText;
        Material gazeBackMaterial;
        string gazeShown, gazeAfter = "";
        bool gazeAfterOn;
        float gazeLeft, gazeBelowNow = GazeBelow, gazeAlpha = 1f, gazeGiveWay = 1f;
        bool gazeOnMenu;
        int gazeLines;
        static Font textFont;
        static Shader worldText;
        readonly List<Material> textMaterials = new List<Material>();
        Material pictureMaterial, barMaterial;
        Mesh calibrateRingMesh;
        readonly LineRenderer[] lines = new LineRenderer[6];
        // Each ray's look this frame
        readonly PointerLook[] looks = new PointerLook[6];
        readonly bool[] lookShown = new bool[6], lookOnTarget = new bool[6], lookLocked = new bool[6];
        readonly Vector3[] lookFrom = new Vector3[6], lookDir = new Vector3[6], lookHit = new Vector3[6];
        readonly float[] lookProgress = new float[6];
        readonly Vector3[] liveFrom = new Vector3[2];
        readonly float[] handProgress = new float[2];
        float handClock;
        readonly Transform[] rings = new Transform[6];
        readonly bool[] inside = new bool[6], down = new bool[6], dragging = new bool[6], handHeld = new bool[2];
        readonly Vector2[] pressUv = new Vector2[6];
        Vector3 grabOnPanel;
        Vector3 grabPointStart;
        Vector3 followStart;
        Vector3 controllerGrab;
        float grabReach;                  // the ray's length to the point picked up
        bool followByAim;
        bool carryByHand;
        readonly OneEuro carryPoint = new OneEuro(1.2f, 1.0f);
        public const float TurnSeconds = 0.15f;
        Transform barZone;
        InputAction[] trigger, grip, stick, aimPos, aimRot, pinch, indexPinch, aimTracked, haptic;
        InputAction menuButton;
        int lastSide;                 // 0 right, 1 left
        int grabbedBy = -1;
        bool stepping;                    // Calibrate is reading the board
        float stepOffset, stepFrom, stepTo, stepT = 1f;     // the glide up and back
        public const float StillSeconds = 1.5f, StillMetres = 0.003f, StillDegrees = 0.5f, MovedMetres = 0.15f, MovedDegrees = 20f, WornSeconds = 0.8f;
        public const float SettleSeconds = 5f;
        enum Wear { Watching, Resting, Moving, Worn }
        Wear wear = Wear.Worn;
        float wearSince, wornFor;
        Vector3 wearPosition;
        Quaternion wearTurn;
        int savedMask;
        bool maskSaved;
        public const float JumpMetres = 0.2f, JumpDegrees = 30f, JumpSpeed = 4f, JumpTurnSpeed = 720f;
        public const float OriginMoveSeconds = 0.5f, OriginMoveMetres = 0.05f, OriginMoveDegrees = 5f;
        bool placedTracked;
        bool headKnown;                 // last frame's head is known
        Vector3 headWas;
        Quaternion headTurnWas;
        int originMovesSeen = -1;
        float originMovedAt = -10f;
        bool frontAfterMove;            // the tracking origin moved
        // For tests
        public static Func<bool> SimulatedHeadTracked;
        // For tests
        public static Func<float> SimulatedFrameSeconds;
        // For tests
        public static Func<bool> SimulatedPressing;
        public static Func<float> SimulatedRingFill;
        // For tests
        public static Func<int> SimulatedOriginMoves;
        static float FrameSeconds => SimulatedFrameSeconds != null ? SimulatedFrameSeconds() : Time.unscaledDeltaTime;

        // Statics outlive a Play when the domain is not reloaded
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Shown = false;
            Instance = null;
            SimulatedHeadTracked = null;
            SimulatedFrameSeconds = null;
            SimulatedPressing = null;
            SimulatedRingFill = null;
            SimulatedOriginMoves = null;
        }
        readonly List<Material> made = new List<Material>();

        // The picture's quad
        public Transform Panel => picture;
        public Transform Bar => bar;
        public Transform BarZone => barZone;
        public bool SteppedAside => stepping;

        public void Setup(Camera headCamera, Transform questRoom, Transform left, Transform right)
        {
            head = headCamera;
            room = questRoom;
            leftController = left;
            rightController = right;
        }

        void Awake() => Init();

        void Init()
        {
            Instance = this;
            if (trigger != null) return;
            QuestSetup.MenuHere -= OnMenuHere;
            QuestSetup.MenuHere += OnMenuHere;
            trigger = Pair("{Trigger}");
            grip = Pair("{GripButton}", InputActionType.Button);
            stick = Pair("{Primary2DAxis}");
            haptic = Pair("{Haptic}", InputActionType.PassThrough);
            aimPos = Pair("devicePosition", InputActionType.Value, "<MetaAimHand>");
            aimRot = Pair("deviceRotation", InputActionType.Value, "<MetaAimHand>");
            pinch = Pair("pinchStrengthIndex", InputActionType.Value, "<MetaAimHand>");
            indexPinch = Pair("indexPressed", InputActionType.Button, "<MetaAimHand>");
            aimTracked = Pair("isTracked", InputActionType.Button, "<MetaAimHand>");
            menuButton = new InputAction(type: InputActionType.Button, binding: "<XRController>{LeftHand}/{MenuButton}");
            menuButton.Enable();
        }

        // [0] right, [1] left
        static InputAction[] Pair(string control, InputActionType type = InputActionType.Value, string device = "<XRController>")
        {
            var a = new InputAction[2];
            for (int i = 0; i < 2; i++)
            {
                a[i] = new InputAction(type: type, binding: $"{device}{(i == 0 ? "{RightHand}" : "{LeftHand}")}/{control}");
                a[i].Enable();
            }
            return a;
        }

        void OnMenuHere() { if (up) Recall(); }

        void OnDestroy()
        {
            QuestSetup.MenuHere -= OnMenuHere;
            if (Instance == this) Instance = null;
            SetShown(false);
            foreach (var set in new[] { trigger, grip, stick, haptic, aimPos, aimRot, pinch, indexPinch, aimTracked })
                if (set != null) foreach (var a in set) a?.Dispose();
            menuButton?.Dispose();
            foreach (var m in made) Gone(m);
            Gone(calibrateRingMesh);
            if (calibrateRing != null) Gone(calibrateRing.gameObject);
            if (gazeWords != null) Gone(gazeWords.gameObject);
            foreach (var look in looks) look?.Destroy();
            if (root != null) Gone(root.gameObject);
        }

        void OnDisable() => SetShown(false);

        void LateUpdate() => Refresh();

        // One frame of the panel
        public void Refresh()
        {
            Init();
            Texture shownPicture = Picture != null ? Picture() : null;
            bool want = shownPicture != null && Wanted != null && Wanted() && head != null;
            if (want != up) SetShown(want);
            if (!up) return;
            if (pictureMaterial.mainTexture != shownPicture) pictureMaterial.mainTexture = shownPicture;
            float aspect = shownPicture.width > 0 ? (float)shownPicture.height / shownPicture.width : 10f / 16f;
            Size(Width * aspect);

            handClock += Mathf.Max(0f, FrameSeconds);
            if (menuButton.WasPressedThisFrame()) Recall();
            KeepInTheRoom();
            PutOn();
            Calibrating();
            if (stepping)
            {
                for (int i = 0; i < 6; i++) Leave(i);
                UpdateLooks();
                return;
            }
            if (trigger[0].WasPressedThisFrame()) lastSide = 0;
            else if (trigger[1].WasPressedThisFrame()) lastSide = 1;

            for (int i = 0; i < 2; i++)
                Hands[i] = new HandState { Counts = QuestHands.Instance != null && QuestHands.Instance.Tracked(i == 1), Gap = -1f, Depth = float.NaN };
            bool nearRight = grabbedBy == RightPinch ? Away(RightPoke) : Poke(RightPoke, false);
            bool nearLeft = grabbedBy == LeftPinch ? Away(LeftPoke) : Poke(LeftPoke, true);
            ControllerRays();
            HandsFrame(nearRight, nearLeft);
            Carry();
            barMaterial.color = grabbedBy >= 0 || BarPointed() ? BarLit : BarColour;
            UpdateLooks();
        }

        // Each ray's look from this frame's state, then the state cleared for the next frame
        void UpdateLooks()
        {
            float dt = FrameSeconds;
            Vector3 eye = head.transform.position;
            for (int id = 0; id < 6; id++)
            {
                var look = looks[id];
                if (look == null) continue;
                look.Frame(lookShown[id], lookFrom[id], lookDir[id], lookOnTarget[id], lookHit[id], picture.forward, eye, lookProgress[id], lookLocked[id], dt);
                lookShown[id] = lookOnTarget[id] = lookLocked[id] = false;
                lookProgress[id] = 0f;
            }
        }

        public PointerLook Look(int id) => looks[id];

        // Brings the menu in front of the wearer
        public void Recall()
        {
            grabbedBy = -1;
            PlaceInFrontNow();
        }

        bool Away(int id)
        {
            Leave(id);
            return false;
        }

        void SetShown(bool on)
        {
            if (up == on && (!on || root != null && root.gameObject.activeSelf)) return;
            if (on)
            {
                if (root == null) Make();
                PlaceInFront();
                placedTracked = HeadTracked();
                headKnown = false;
                WatchWear();
                root.gameObject.SetActive(true);
                if (QuestPanelPointer.Instance != null) QuestPanelPointer.Instance.Paused = true;
                if (QuestPassthrough.Instance != null) QuestPassthrough.Instance.SetOn(true);
                if (hideSceneWhileShown && head != null && !maskSaved)
                {
                    savedMask = head.cullingMask;
                    maskSaved = true;
                    head.cullingMask = 1 << UiLayer;
                }
            }
            else
            {
                for (int i = 0; i < 6; i++) Leave(i);
                grabbedBy = -1;
                stepping = false;
                stepOffset = stepFrom = stepTo = 0f;
                stepT = 1f;
                if (root != null) root.gameObject.SetActive(false);
                if (card != null) card.gameObject.SetActive(false);
                if (calibrateRing != null) calibrateRing.gameObject.SetActive(false);
                if (gazeWords != null) gazeWords.gameObject.SetActive(false);
                gazeAfterOn = false;
                foreach (var look in looks) look?.Hide();
                if (QuestPanelPointer.Instance != null) QuestPanelPointer.Instance.Paused = false;
                if (up && QuestPassthrough.Instance != null) QuestPassthrough.Instance.SetOn(QuestSetup.RealRoom);
                if (maskSaved && head != null) head.cullingMask = savedMask;
                maskSaved = false;
            }
            if (up != on)
            {
                up = on;
                Shown = on;
                if (Application.isPlaying) Debug.Log(on ? "[HeadsetMenu] The setup menu is up in the headset." : "[HeadsetMenu] The setup menu closed in the headset.");
                ShownChanged?.Invoke(on);
            }
        }

        Material NewMaterial(Shader shader, Color colour)
        {
            var m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", colour);
            m.color = colour;
            made.Add(m);
            return m;
        }

        static Shader Unlit => Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");

        Transform Quad(string name, Transform parent, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Gone(go.GetComponent<Collider>());
            go.layer = UiLayer;
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            return go.transform;
        }

        void Make()
        {
            root = new GameObject("Headset Menu").transform;
            root.gameObject.layer = UiLayer;
            root.SetParent(room != null ? room : transform, false);
            pictureMaterial = NewMaterial(Unlit, Color.white);
            picture = Quad("Menu Picture", root, pictureMaterial);
            back = Quad("Menu Back", root, NewMaterial(Unlit, BackColour));
            back.localPosition = new Vector3(0f, 0f, 0.004f);
            barMaterial = NewMaterial(Unlit, BarColour);
            bar = Quad("Menu Bar", root, barMaterial);
            barZone = new GameObject("Menu Bar Zone").transform;     // where a ray catches the bar
            barZone.SetParent(root, false);
            Size(Width * 10f / 16f);

            looks[RightRay] = new PointerLook(root.parent, UiLayer, "Right Controller", true);
            looks[LeftRay] = new PointerLook(root.parent, UiLayer, "Left Controller", true);
            looks[RightPinch] = new PointerLook(root.parent, UiLayer, "Right Hand", false);
            looks[LeftPinch] = new PointerLook(root.parent, UiLayer, "Left Hand", false);
            var ringMaterial = NewMaterial(Unlit, Color.white);
            var ringMesh = Ring(0.7f, 1f, 1f, 32);
            for (int i = 0; i < 6; i++)
            {
                var r = new GameObject("Menu Ring " + i);
                r.layer = UiLayer;
                r.transform.SetParent(root.parent, false);
                r.AddComponent<MeshFilter>().sharedMesh = ringMesh;
                r.AddComponent<MeshRenderer>().sharedMaterial = ringMaterial;
                r.SetActive(false);
                rings[i] = r.transform;
            }
            MakeCalibrateCard();
        }

        void Size(float height)
        {
            picture.localScale = new Vector3(Width, height, 1f);
            back.localScale = new Vector3(Width + 2f * Border, height + 2f * Border, 1f);
            bar.localScale = new Vector3(BarWidth, BarHeight, 1f);
            bar.localPosition = new Vector3(0f, -(height * 0.5f + Border + BarGap), 0f);
            barZone.localScale = new Vector3(BarZoneWidth, BarZoneHeight, 1f);
            barZone.localPosition = bar.localPosition;
        }

        // A white dash and a gap, repeated along the hand ray
        Texture2D Dashes()
        {
            var t = new Texture2D(8, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            for (int x = 0; x < 8; x++) t.SetPixel(x, 0, x < 4 ? Color.white : Color.clear);
            t.Apply();
            return t;
        }

        public static Mesh Ring(float inner, float outer, float fill, int segments, Mesh into = null)
        {
            var mesh = into ?? new Mesh { name = "Ring" };
            mesh.Clear();
            int n = Mathf.Max(1, Mathf.CeilToInt(segments * Mathf.Clamp01(fill)));
            var v = new Vector3[(n + 1) * 2];
            var tris = new int[n * 6];
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.PI * 0.5f - 2f * Mathf.PI * Mathf.Clamp01(fill) * i / n;
                var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                v[i * 2] = d * inner;
                v[i * 2 + 1] = d * outer;
                if (i == n) break;
                int k = i * 6, b = i * 2;
                tris[k] = b; tris[k + 1] = b + 1; tris[k + 2] = b + 3;
                tris[k + 3] = b; tris[k + 4] = b + 3; tris[k + 5] = b + 2;
            }
            mesh.vertices = v;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        void MakeCalibrateCard()
        {
            card = new GameObject("Calibrate Card").transform;      // on the menu's top edge, moving with it
            card.gameObject.layer = UiLayer;
            card.SetParent(root, false);
            var cardBack = Quad("Card Back", card, NewMaterial(Unlit, BackColour));
            cardBack.localScale = new Vector3(Width - 0.1f, 0.1f, 1f);
            cardBack.localPosition = new Vector3(0f, 0f, 0.002f);
            var text = Words("Card Words", card, CardCharacterSize);
            text.text = CalibrateWords;
            cardWords = text;
            card.gameObject.SetActive(false);

            calibrateRingMesh = Ring(0.085f, 0.1f, 0f, 64);
            var r = new GameObject("Calibrate Ring");
            r.layer = UiLayer;
            r.transform.SetParent(root.parent, false);
            r.AddComponent<MeshFilter>().sharedMesh = calibrateRingMesh;
            r.AddComponent<MeshRenderer>().sharedMaterial = NewMaterial(Unlit, Cyan);
            r.SetActive(false);
            calibrateRing = r.transform;

            gazeWords = new GameObject("Calibrate Gaze Words").transform;
            gazeWords.gameObject.layer = UiLayer;
            gazeWords.SetParent(root.parent, false);
            gazeBackMaterial = FadingMaterial(BackColour);
            gazeBack = Quad("Gaze Words Back", gazeWords, gazeBackMaterial);
            gazeBack.localPosition = new Vector3(0f, 0f, 0.002f);
            gazeText = Words("Gaze Words", gazeWords, GazeCharacterSize);
            gazeWords.gameObject.SetActive(false);
        }

        // White words centred on their place, in the built-in font
        TextMesh Words(string name, Transform parent, float characterSize)
        {
            var text = new GameObject(name).AddComponent<TextMesh>();
            text.gameObject.layer = UiLayer;
            text.transform.SetParent(parent, false);
            if (textFont == null) textFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.font = textFont;
            if (textFont != null)
            {
                if (worldText == null) worldText = Resources.Load<Shader>("XREWorldText");
                var m = worldText != null ? new Material(worldText) { mainTexture = textFont.material.mainTexture } : new Material(textFont.material);
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                made.Add(m);
                textMaterials.Add(m);
                text.GetComponent<MeshRenderer>().sharedMaterial = m;
            }
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = CardFontSize;
            text.characterSize = characterSize;
            text.color = Color.white;
            return text;
        }

        // The panel's unlit colour, see-through as its alpha falls
        Material FadingMaterial(Color colour)
        {
            var m = NewMaterial(Unlit, colour);
            if (m.HasProperty("_Surface"))
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 10;   // behind its words
            return m;
        }

        static void Gone(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        // Puts the panel in front of the eyes, upright and facing the wearer
        public void PlaceInFront()
        {
            if (root == null || head == null) return;
            var h = head.transform;
            Vector3 forward = Flat(h.forward, h.up);
            root.position = h.position + forward * Distance - Vector3.up * BelowEyes;
            root.rotation = Quaternion.LookRotation(forward, Vector3.up);
        }

        static Vector3 Flat(Vector3 forward, Vector3 fallback)
        {
            Vector3 f = Vector3.ProjectOnPlane(forward, Vector3.up);
            if (f.sqrMagnitude < 1e-4f) f = Vector3.ProjectOnPlane(fallback, Vector3.up);
            return f.sqrMagnitude < 1e-8f ? Vector3.forward : f.normalized;
        }

        void WatchWear()
        {
            wear = Wear.Watching;
            wearSince = Time.unscaledTime;
            wornFor = 0f;
            wearPosition = head.transform.localPosition;          // the headset's own tracking
            wearTurn = head.transform.localRotation;
        }

        static readonly System.Collections.Generic.List<UnityEngine.XR.InputDevice> heads = new System.Collections.Generic.List<UnityEngine.XR.InputDevice>();

        static bool HeadTracked()
        {
            if (SimulatedHeadTracked != null) return SimulatedHeadTracked();
            heads.Clear();
            UnityEngine.XR.InputDevices.GetDevicesAtXRNode(UnityEngine.XR.XRNode.Head, heads);
            foreach (var d in heads)
                if (d.isValid && d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked, out bool t) && t) return true;
            return false;
        }

        // The head is held as a head is, for a worn headset
        public static bool HeldLikeAHead(Quaternion turn)
        {
            Vector3 e = turn.eulerAngles;
            float pitch = Mathf.DeltaAngle(0f, e.x), roll = Mathf.DeltaAngle(0f, e.z);
            return Mathf.Abs(roll) < 25f && pitch > -30f && pitch < 45f;
        }

        // The headset's tracking jumped
        public static bool TrackingJumped(Vector3 was, Quaternion turnWas, Vector3 now, Quaternion turnNow, float dt, bool originMovedLately)
        {
            float moved = Vector3.Distance(was, now), turned = Quaternion.Angle(turnWas, turnNow);
            if (originMovedLately && (moved > OriginMoveMetres || turned > OriginMoveDegrees)) return true;
            dt = Mathf.Max(dt, 1e-3f);
            return moved > JumpMetres && moved / dt > JumpSpeed || turned > JumpDegrees && turned / dt > JumpTurnSpeed;
        }

        // A pose carried along with the head's jump
        public static Pose AlongWithTheJump(Pose p, Vector3 headWas, Quaternion headTurnWas, Vector3 headNow, Quaternion headTurnNow)
        {
            Vector3 f0 = Flat(headTurnWas * Vector3.forward, headTurnWas * Vector3.up), f1 = Flat(headTurnNow * Vector3.forward, headTurnNow * Vector3.up);
            Quaternion turn = Quaternion.AngleAxis(Vector3.SignedAngle(f0, f1, Vector3.up), Vector3.up);
            return new Pose(headNow + turn * (p.position - headWas), turn * p.rotation);
        }

        // The menu belongs to the real room around the wearer
        void KeepInTheRoom()
        {
            var space = root.parent;
            int moves = SimulatedOriginMoves != null ? SimulatedOriginMoves() : XRE.GroupProject.Quest3Tracking.QuestTrackingSpace.Moves;
            if (moves != originMovesSeen)
            {
                if (originMovesSeen >= 0)
                {
                    originMovedAt = Time.unscaledTime;
                    frontAfterMove = true;
                }
                originMovesSeen = moves;
            }
            if (!HeadTracked())
            {
                headKnown = false;
                return;
            }
            var h = head.transform;
            Vector3 headNow = space != null ? space.InverseTransformPoint(h.position) : h.position;
            Quaternion turnNow = space != null ? Quaternion.Inverse(space.rotation) * h.rotation : h.rotation;
            if (frontAfterMove)
            {
                frontAfterMove = false;
                if (grabbedBy < 0 && placedTracked)
                {
                    PlaceInFrontNow();
                    if (Application.isPlaying) Debug.Log("[HeadsetMenu] The headset's view was recentred: the menu is in front of the wearer.");
                }
            }
            if (!placedTracked)
            {
                placedTracked = true;
                if (grabbedBy < 0)
                {
                    PlaceInFrontNow();
                    if (Application.isPlaying) Debug.Log("[HeadsetMenu] The headset is tracked: the menu is in front of the wearer.");
                }
            }
            else if (headKnown && TrackingJumped(headWas, headTurnWas, headNow, turnNow, FrameSeconds, Time.unscaledTime - originMovedAt < OriginMoveSeconds))
            {
                var p = AlongWithTheJump(new Pose(root.localPosition, root.localRotation), headWas, headTurnWas, headNow, turnNow);
                root.localPosition = p.position;
                root.localRotation = p.rotation;
                if (wear != Wear.Worn)
                {
                    wearPosition = h.localPosition;
                    wearTurn = h.localRotation;
                }
                if (Application.isPlaying)
                    Debug.Log($"[HeadsetMenu] The headset's tracking jumped ({Vector3.Distance(headWas, headNow):0.00} m, {Quaternion.Angle(headTurnWas, turnNow):0} degrees): the menu stays where it was around the wearer.");
            }
            headKnown = true;
            headWas = headNow;
            headTurnWas = turnNow;
        }

        void PutOn()
        {
            if (wear == Wear.Worn || head == null) return;
            var h = head.transform;
            float moved = Vector3.Distance(h.localPosition, wearPosition), turned = Quaternion.Angle(h.localRotation, wearTurn);
            if (wear == Wear.Watching && !HeadTracked())
            {
                wearSince = Time.unscaledTime;
                wearPosition = h.localPosition;
                wearTurn = h.localRotation;
                return;
            }
            if (wear == Wear.Watching && Time.unscaledTime - wearSince < SettleSeconds)
            {
                wearPosition = h.localPosition;
                wearTurn = h.localRotation;
                return;
            }
            switch (wear)
            {
                case Wear.Watching:
                    if (moved > StillMetres || turned > StillDegrees) wear = Wear.Worn;
                    else if (Time.unscaledTime - wearSince >= SettleSeconds + StillSeconds) wear = Wear.Resting;
                    break;
                case Wear.Resting:
                    if (moved > MovedMetres || turned > MovedDegrees) wear = Wear.Moving;
                    break;
                case Wear.Moving:
                    wornFor = HeldLikeAHead(h.localRotation) ? wornFor + Time.unscaledDeltaTime : 0f;
                    if (wornFor >= WornSeconds)
                    {
                        wear = Wear.Worn;
                        if (grabbedBy < 0) PlaceInFrontNow();
                        Debug.Log("[HeadsetMenu] The headset was put on: the menu is in front of the wearer.");
                        PutOnNow?.Invoke();
                    }
                    break;
            }
        }

        // While the headset reads the board for Calibrate
        void Calibrating()
        {
            bool pressing = SimulatedPressing != null ? SimulatedPressing() : QuestRoomLink.Instance != null && QuestRoomLink.Instance.Pressing;
            if (pressing && !stepping)
            {
                stepping = true;
                grabbedBy = -1;
                Glide(StepUp);
                if (Application.isPlaying) Debug.Log("[HeadsetMenu] Calibrate: the menu rises a little and shows the reading.");
            }
            else if (!pressing && stepping)
            {
                stepping = false;
                Glide(0f);
                StartAfterWords();
                if (Application.isPlaying) Debug.Log("[HeadsetMenu] Calibrate ended: the menu glides back to where it was.");
            }
            if (textFont != null)
                foreach (var m in textMaterials)
                    if (m.mainTexture != textFont.material.mainTexture) m.mainTexture = textFont.material.mainTexture;
            GazeWords(pressing);
            stepT = Mathf.Clamp01(stepT + Mathf.Max(0f, FrameSeconds) / StepSeconds);
            float want = Mathf.Lerp(stepFrom, stepTo, Mathf.SmoothStep(0f, 1f, stepT));
            if (want != stepOffset)
            {
                root.position += Vector3.up * (want - stepOffset);
                stepOffset = want;
            }
            card.gameObject.SetActive(stepping);
            if (!stepping)
            {
                calibrateRing.gameObject.SetActive(false);
                return;
            }
            card.localPosition = new Vector3(0f, picture.localScale.y * 0.5f + Border + CardAbove, -0.006f);
            card.localRotation = Quaternion.identity;
            string note = HeadsetLinkStatus.PressMessage;
            string words = string.IsNullOrEmpty(note) ? CalibrateWords : note;
            if (cardWords.text != words) cardWords.text = words;
            var feed = QuestCameraFeed.Instance;
            float fill = SimulatedRingFill != null ? SimulatedRingFill()
                : feed != null && feed.SaveFolder != null ? feed.Saved / (QuestRoomLink.PressSeconds * QuestRoomLink.PressFramesPerSecond) : 0f;
            calibrateRing.gameObject.SetActive(fill > 0f);
            if (fill <= 0f) return;
            var h = head.transform;
            calibrateRing.SetPositionAndRotation(h.position + h.forward * 1.2f, Quaternion.LookRotation(h.forward, Vector3.up));
            Ring(0.085f, 0.1f, Mathf.Clamp01(fill), 64, calibrateRingMesh);
        }

        void Glide(float to)
        {
            stepFrom = stepOffset;
            stepTo = to;
            stepT = 0f;
        }

        // The reading ended
        void StartAfterWords()
        {
            bool? read = HeadsetLinkStatus.HeadsetReadBoard;
            string note = HeadsetLinkStatus.PressMessage;
            gazeAfterOn = read == true || read == false && !string.IsNullOrEmpty(note);
            gazeAfter = read == true ? ReadWords : note;
            gazeLeft = read == true ? GazeShowRead : GazeShowNotRead;
        }

        // The reading's words under the gaze ring
        void GazeWords(bool pressing)
        {
            if (gazeWords == null) return;
            string words = null;
            gazeAlpha = 1f;
            if (pressing)
            {
                string note = HeadsetLinkStatus.PressMessage;
                words = string.IsNullOrEmpty(note) ? CalibrateWords : note;
                gazeAfterOn = false;
            }
            else if (gazeAfterOn)
            {
                gazeLeft -= Mathf.Max(0f, FrameSeconds);
                if (gazeLeft <= -GazeFade) gazeAfterOn = false;
                else
                {
                    words = gazeAfter;
                    gazeAlpha = gazeLeft >= 0f ? 1f : Mathf.Clamp01(1f + gazeLeft / GazeFade);
                }
            }
            if (words == null)
            {
                gazeGiveWay = 1f;
                gazeOnMenu = false;
                if (gazeWords.gameObject.activeSelf) gazeWords.gameObject.SetActive(false);
                return;
            }
            float outside = GazeOutsideMenu();
            if (outside <= 0f) gazeOnMenu = true;
            else if (outside >= GazeOffMenu) gazeOnMenu = false;
            gazeGiveWay = Mathf.MoveTowards(gazeGiveWay, gazeOnMenu ? 1f : 0f, Mathf.Max(0f, FrameSeconds) / GazeGiveWaySeconds);
            gazeAlpha *= 1f - gazeGiveWay;
            if (gazeAlpha <= 0f)
            {
                if (gazeWords.gameObject.activeSelf) gazeWords.gameObject.SetActive(false);
                return;
            }
            if (words != gazeShown) LayOutGazeWords(words);
            gazeText.color = new Color(1f, 1f, 1f, gazeAlpha);
            var back = new Color(BackColour.r, BackColour.g, BackColour.b, gazeAlpha);
            if (gazeBackMaterial.HasProperty("_BaseColor")) gazeBackMaterial.SetColor("_BaseColor", back);
            gazeBackMaterial.color = back;
            var h = head.transform;
            gazeWords.SetPositionAndRotation(h.position + h.forward * GazeDistance - h.up * gazeBelowNow, Quaternion.LookRotation(h.forward, h.up));
            if (!gazeWords.gameObject.activeSelf) gazeWords.gameObject.SetActive(true);
        }

        float GazeOutsideMenu()
        {
            var h = head.transform;
            Vector3 normal = root.forward;
            float facing = Vector3.Dot(h.forward, normal);
            if (Mathf.Abs(facing) < 1e-4f) return float.PositiveInfinity;
            float t = Vector3.Dot(root.position - h.position, normal) / facing;
            if (t <= 0f) return float.PositiveInfinity;
            Vector3 at = root.InverseTransformPoint(h.position + h.forward * t);
            Vector2 frame = FrameHalfSize;
            float d = OutsideRect(at, picture.localPosition, frame);
            if (card.gameObject.activeSelf)
                d = Mathf.Min(d, OutsideRect(at, card.localPosition, new Vector2((Width - 0.1f) * 0.5f, 0.05f)));
            return d;
        }

        static float OutsideRect(Vector3 p, Vector3 centre, Vector2 half)
        {
            float dx = Mathf.Max(Mathf.Abs(p.x - centre.x) - half.x, 0f), dy = Mathf.Max(Mathf.Abs(p.y - centre.y) - half.y, 0f);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        // Half the menu's frame, in metres
        public Vector2 FrameHalfSize => picture != null ? new Vector2(picture.localScale.x * 0.5f + Border, picture.localScale.y * 0.5f + Border) : Vector2.zero;
        public bool GazeOnMenu => gazeOnMenu;

        void LayOutGazeWords(string words)
        {
            gazeShown = words;
            gazeText.text = WrapForGaze(words, gazeText.font, out float width, out gazeLines);
            float height = gazeLines * GazeLineHeight + 2f * GazePadY;
            gazeBack.localScale = new Vector3(Mathf.Min(GazeMaxWidth, width + 2f * GazePadX), height, 1f);
            float topBelow = Mathf.Max(GazeDistance * Mathf.Tan(GazeTopDegrees * Mathf.Deg2Rad), RingOuter + 0.005f);
            gazeBelowNow = Mathf.Max(GazeBelow, topBelow + height * 0.5f);
        }

        static float GazeLineHeight => CardFontSize * LineHeightEm * GazeCharacterSize * 0.1f;

        // The words wrapped for the gaze card
        public static string WrapForGaze(string words, Font font, out float width, out int lines)
        {
            words = (words ?? "").Trim();
            float max = GazeMaxWidth - 2f * GazePadX;
            width = GazeTextWidth(font, words);
            lines = 1;
            if (width <= max) return words;
            var parts = words.Split(' ');
            int best = -1;
            float bestWidth = float.MaxValue;
            for (int i = 1; i < parts.Length; i++)
            {
                float a = GazeTextWidth(font, string.Join(" ", parts, 0, i)), b = GazeTextWidth(font, string.Join(" ", parts, i, parts.Length - i));
                if (Mathf.Max(a, b) < bestWidth)
                {
                    bestWidth = Mathf.Max(a, b);
                    best = i;
                }
            }
            if (best > 0 && bestWidth <= max)
            {
                width = bestWidth;
                lines = 2;
                return string.Join(" ", parts, 0, best) + "\n" + string.Join(" ", parts, best, parts.Length - best);
            }
            var sb = new System.Text.StringBuilder();
            string line = "";
            width = 0f;
            lines = 0;
            foreach (var p in parts)
            {
                string longer = line.Length == 0 ? p : line + " " + p;
                if (line.Length > 0 && GazeTextWidth(font, longer) > max)
                {
                    sb.Append(line).Append('\n');
                    width = Mathf.Max(width, GazeTextWidth(font, line));
                    lines++;
                    line = p;
                }
                else line = longer;
            }
            sb.Append(line);
            width = Mathf.Max(width, GazeTextWidth(font, line));
            lines++;
            return sb.ToString();
        }

        // A line's width in metres as the gaze words draw it
        static float GazeTextWidth(Font font, string s)
        {
            float px = 0f;
            if (font != null) font.RequestCharactersInTexture(s, CardFontSize);
            foreach (char c in s)
                px += font != null && font.GetCharacterInfo(c, out var info, CardFontSize) ? info.advance : CardFontSize * 0.5f;
            return px * GazeCharacterSize * 0.1f;
        }

        // The reading's words under the gaze ring
        public Transform GazeWordsPlace => gazeWords;
        public bool GazeWordsShown => gazeWords != null && gazeWords.gameObject.activeSelf;
        // The gaze words as shown, their back's size, line count and opacity
        public string GazeWordsText => gazeText != null ? gazeText.text.Replace('\n', ' ') : "";
        public Vector2 GazeBackSize => gazeBack != null ? (Vector2)gazeBack.localScale : Vector2.zero;
        public int GazeLines => gazeLines;
        public float GazeAlpha => gazeAlpha;
        public bool CalibrateRingShown => calibrateRing != null && calibrateRing.gameObject.activeSelf;
        // The fonts the card and the gaze words draw with
        public Font CardFont => cardWords != null ? cardWords.font : null;
        public Font GazeFont => gazeText != null ? gazeText.font : null;
        // The gaze words' and the card's text materials
        public IReadOnlyList<Material> TextMaterials => textMaterials;

        void PlaceInFrontNow()
        {
            PlaceInFront();
            if (root != null) root.position += Vector3.up * stepOffset;
        }

        public float StepOffset => stepOffset;
        // The card on the menu's top edge while Calibrate reads the board
        public Transform Card => card;
        public string CardWords => cardWords != null ? cardWords.text : "";

        // Where a ray meets a quad and the distance along the ray
        public static bool RayToUv(Transform quad, Vector3 origin, Vector3 direction, out Vector2 uv, out float distance)
        {
            uv = default;
            distance = 0f;
            Vector3 normal = -quad.forward;
            float facing = Vector3.Dot(direction, normal);
            if (facing >= -1e-4f) return false;
            distance = Vector3.Dot(quad.position - origin, normal) / facing;
            if (distance < 0f) return false;
            uv = UvOf(quad, origin + direction * distance);
            return Inside(uv);
        }

        // A fingertip over a quad
        public static bool PokeToUv(Transform quad, Vector3 tip, out Vector2 uv, out float depth)
        {
            depth = Vector3.Dot(tip - quad.position, -quad.forward);
            uv = UvOf(quad, tip);
            return Inside(uv);
        }

        static Vector2 UvOf(Transform quad, Vector3 world)
        {
            Vector3 local = quad.InverseTransformPoint(world);
            return new Vector2(local.x + 0.5f, local.y + 0.5f);
        }

        static bool Inside(Vector2 uv) => uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1f;

        bool Send(int id, Vector2 uv, bool pressed, float scroll, Vector3 at, string who)
        {
            bool pressNow = pressed && !down[id];
            if (pressNow)
            {
                pressUv[id] = uv;
                dragging[id] = false;
            }
            else if (pressed && !dragging[id])
            {
                Vector2 kept = Steady(pressUv[id], uv, new Vector2(picture.localScale.x, picture.localScale.y), SteadyMetres);
                if (kept == pressUv[id]) uv = kept; else dragging[id] = true;
            }
            inside[id] = true;
            down[id] = pressed;
            bool onControl = Point != null && Point(id, uv, pressed, scroll);
            ShowRing(id, at, pressed ? 0.006f : 0.009f, pressed);
            if (pressNow && looks[id] != null) looks[id].Pulse();
            if (pressNow) Debug.Log($"[HeadsetMenu] {who} pressed at ({uv.x:0.00}, {uv.y:0.00}): {(onControl ? "a control" : "nothing there")}.");
            return pressNow && onControl;
        }

        // A press point kept while the pointer stays within slop metres of it
        public static Vector2 Steady(Vector2 pressUv, Vector2 nowUv, Vector2 sizeMetres, float slop)
        {
            Vector2 moved = Vector2.Scale(nowUv - pressUv, sizeMetres);
            return moved.magnitude <= slop ? pressUv : nowUv;
        }

        // A pinch, from three signals
        public static bool PinchState(bool wasDown, float strength, bool runtimePinch, float tipGap)
        {
            bool gap = tipGap >= 0f;
            if (wasDown) return runtimePinch || strength > PinchRelease || gap && tipGap < PinchOpenMetres;
            return runtimePinch || strength > PinchPress || gap && tipGap < PinchCloseMetres;
        }

        // A fingertip press
        public static bool PokeState(bool wasDown, float depth) =>
            wasDown ? depth < PokeRelease : depth < PokePress && depth > -PokeBehind;

        void ShowRing(int id, Vector3 at, float radius, bool pressed)
        {
            if (looks[id] != null)
            {
                lookOnTarget[id] = true;
                lookHit[id] = at;
                return;
            }
            var r = rings[id];
            if (r == null) return;
            r.gameObject.SetActive(true);
            r.SetPositionAndRotation(at - picture.forward * 0.002f, picture.rotation);
            r.localScale = Vector3.one * radius;
            var mr = r.GetComponent<MeshRenderer>();
            if (pressed != (mr.sharedMaterial.color == Cyan)) mr.sharedMaterial.color = pressed ? Cyan : Color.white;
        }

        void Leave(int id)
        {
            if (inside[id]) Point?.Invoke(id, Vector2.negativeInfinity, false, 0f);
            inside[id] = false;
            down[id] = false;
            if (rings[id] != null) rings[id].gameObject.SetActive(false);
            if (lines[id] != null) lines[id].enabled = false;
        }

        void Buzz(int side)
        {
            try { OpenXRInput.SendHapticImpulse(haptic[side], BuzzAmplitude, BuzzSeconds); }
            catch (Exception) { }
        }

        static string Side(int side) => side == 0 ? "right" : "left";

        // Only the ray of the controller pressed last
        void ControllerRays()
        {
            int side = lastSide;
            if (!QuestHands.ControllerTracked(side == 1) && QuestHands.ControllerTracked(side == 0)) side = 1 - side;
            int id = side == 0 ? RightRay : LeftRay, other = side == 0 ? LeftRay : RightRay;
            Leave(other);
            var controller = side == 0 ? rightController : leftController;
            if (controller == null || !QuestHands.ControllerTracked(side == 1))
            {
                Leave(id);
                return;
            }
            Vector3 o = controller.position, d = controller.forward;
            lookProgress[id] = Mathf.Clamp01(trigger[side].ReadValue<float>() / TriggerPress);
            bool onPicture = RayToUv(picture, o, d, out Vector2 uv, out float dist);
            bool onBar = RayToUv(barZone, o, d, out _, out float barDist);
            DrawRay(id, o, d, onPicture ? dist : onBar ? barDist : RayLength);
            if (grabbedBy < 0 && (onPicture || onBar) && grip[side].WasPressedThisFrame())
            {
                Vector3 caught = o + d * (onPicture ? dist : barDist);
                carryByHand = false;
                controllerGrab = Quaternion.Inverse(controller.rotation) * (caught - controller.position);
                StartCarry(id, caught, Side(side) + " controller");
                return;
            }
            if (!onPicture || grabbedBy == id)
            {
                if (inside[id]) Leave(id);
                if (onBar) ShowRing(id, o + d * barDist, 0.009f, false);
                if (lines[id] != null) lines[id].enabled = true;
                return;
            }
            float t = trigger[side].ReadValue<float>();
            bool pressed = down[id] ? t > TriggerRelease : t > TriggerPress;
            float scroll = stick[side].ReadValue<Vector2>().y * ScrollPerSecond * Time.unscaledDeltaTime;
            if (Send(id, uv, pressed, scroll, o + d * dist, Side(side) + " controller")) Buzz(side);
        }

        // A fingertip within reach of the picture
        bool Poke(int id, bool left)
        {
            var hands = QuestHands.Instance;
            if (hands == null || !hands.Tracked(left) || !hands.JointInScene(left, XRHandJointID.IndexTip, out Vector3 tip))
            {
                Leave(id);
                return false;
            }
            bool over = PokeToUv(picture, tip, out Vector2 uv, out float depth);
            bool beside = uv.x < -0.02f || uv.x > 1.02f || uv.y < -0.02f || uv.y > 1.02f;
            bool away = down[id] ? beside || depth > PokeHover : !over || depth > PokeHover || depth < -PokeBehind;
            int side = left ? 1 : 0;
            Hands[side].Depth = depth;
            Hands[side].PokeUv = uv;
            if (away)
            {
                Leave(id);
                swiping[side] = false;
                return false;
            }
            Hands[side].PokeNear = true;
            if (hands.JointInScene(left, XRHandJointID.MiddleTip, out Vector3 middle))
            {
                PokeToUv(picture, middle, out Vector2 middleUv, out float middleDepth);
                if (TwoFingers(depth, middleDepth, Vector3.Distance(tip, middle)))
                {
                    Hands[side].TwoFingers = true;
                    Vector2 at = (uv + middleUv) * 0.5f;
                    float scroll = swiping[side] ? -(at.y - swipeY[side]) * picture.localScale.y * ScrollPerMetre : 0f;
                    if (!swiping[side]) Debug.Log($"[HeadsetMenu] {(left ? "left" : "right")} hand: two fingers scroll.");
                    swiping[side] = true;
                    swipeY[side] = at.y;
                    if (down[id]) Leave(id);
                    inside[id] = true;
                    down[id] = false;
                    Point?.Invoke(id, new Vector2(Mathf.Clamp01(at.x), Mathf.Clamp01(at.y)), false, scroll);
                    ShowRing(id, (tip + middle) * 0.5f + picture.forward * Mathf.Max(0f, depth), 0.014f, false);
                    return true;
                }
            }
            swiping[side] = false;
            bool pressed = PokeState(down[id], depth);
            Vector3 onPanel = tip + picture.forward * depth;
            Send(id, new Vector2(Mathf.Clamp01(uv.x), Mathf.Clamp01(uv.y)), pressed, 0f, onPanel, (left ? "left" : "right") + " fingertip");
            ShowRing(id, onPanel, pressed ? 0.006f : Mathf.Lerp(0.006f, 0.02f, Mathf.Clamp01(depth / PokeHover)), pressed);
            return true;
        }

        // The hand's pointer
        bool HandAim(int side, bool left, out Vector3 origin, out Vector3 direction)
        {
            origin = direction = default;
            var hands = QuestHands.Instance;
            if (hands == null || !hands.Tracked(left)) return false;
            var space = room != null ? room : transform;
            bool finger = hands.JointInScene(left, XRHandJointID.IndexProximal, out Vector3 knuckle)
                          && hands.JointInScene(left, XRHandJointID.IndexTip, out Vector3 tip)
                          && HandGestures.ShoulderRay(HandGestures.Shoulder(head.transform.position, head.transform.forward, left), knuckle, tip, out origin, out direction);
            bool aim = aimTracked[side].ReadValue<float>() > 0.5f;
            Hands[side].Aim = aim;
            if (!finger)
            {
                if (!aim) return false;
                direction = space.rotation * aimRot[side].ReadValue<Quaternion>() * Vector3.forward;
                if (!hands.JointInScene(left, XRHandJointID.Palm, out origin)) origin = space.TransformPoint(aimPos[side].ReadValue<Vector3>());
            }
            if (!hands.JointInScene(left, XRHandJointID.Palm, out Vector3 palmAt)) palmAt = origin;
            float dt = Mathf.Max(1e-3f, Time.unscaledDeltaTime);
            origin = rayFrom[side].Next(origin, dt);
            direction = rayDir[side].Next(direction, dt).normalized;
            liveFrom[side] = origin;
            bool ownClosing = ClosingNow(side, out float progress);
            bool closing = handHeld[side] || ownClosing;
            int o = 1 - side;
            if (now[side].Ray && now[side].OnPicture && !now[o].OnPicture && !now[o].NearEdge && grabbedBy < 0 && ClosingNow(o, out float otherProgress))
            {
                closing = true;
                progress = Mathf.Max(progress, otherProgress);
            }
            handProgress[side] = progress;
            holds[side].Next(handClock, ref origin, ref direction, palmAt, closing);
            return true;
        }

        bool ClosingNow(int side, out float progress)
        {
            float gap = -1f;
            var hands = QuestHands.Instance;
            bool left = side == 1;
            if (hands != null && hands.JointInScene(left, XRHandJointID.ThumbTip, out Vector3 thumb) && hands.JointInScene(left, XRHandJointID.IndexTip, out Vector3 index))
                gap = Vector3.Distance(thumb, index);
            float strength = pinch[side].ReadValue<float>();
            progress = PointerLook.PinchProgress(strength, gap);
            return hands != null && hands.Tracked(left) && PinchRayHold.Closing(indexPinch[side].ReadValue<float>() > 0.5f, strength, gap);
        }

        bool Pinched(int side, bool left, bool wasDown)
        {
            float gap = -1f;
            var hands = QuestHands.Instance;
            if (hands != null && hands.JointInScene(left, XRHandJointID.ThumbTip, out Vector3 thumb) && hands.JointInScene(left, XRHandJointID.IndexTip, out Vector3 index))
                gap = Vector3.Distance(thumb, index);
            float strength = pinch[side].ReadValue<float>();
            bool runtime = indexPinch[side].ReadValue<float>() > 0.5f;
            bool now = PinchState(wasDown, strength, runtime, gap);
            Hands[side].Strength = strength;
            Hands[side].IndexPinch = runtime;
            Hands[side].Gap = gap;
            Hands[side].Pinched = now;
            return now;
        }

        // Where the thumb and index meet
        bool PinchPoint(bool left, out Vector3 at)
        {
            at = default;
            var hands = QuestHands.Instance;
            if (hands == null || !hands.JointInScene(left, XRHandJointID.ThumbTip, out Vector3 thumb) || !hands.JointInScene(left, XRHandJointID.IndexTip, out Vector3 index)) return false;
            at = (thumb + index) * 0.5f;
            return true;
        }

        // The menu's edge band
        bool NearEdge(Vector3 at) =>
            HandGestures.InEdgeBand(at, picture.position, picture.right, picture.up, new Vector2(picture.localScale.x, picture.localScale.y) * 0.5f);

        bool RayEdge(Vector3 o, Vector3 d, out float distance) =>
            HandGestures.RayOnEdge(o, d, picture.position, picture.right, picture.up, new Vector2(picture.localScale.x, picture.localScale.y) * 0.5f, out distance);

        struct HandNow
        {
            public bool Counts, Ray, OnPicture, OnBar, OnEdge, Pinched, WasPinched, PinchNear, NearEdge;
            public Vector3 From, Dir, PinchAt;
            public Vector2 Uv;
            public float Dist, BarDist, EdgeDist;
        }
        readonly HandNow[] now = new HandNow[2];

        void HandsFrame(bool pokeNearRight, bool pokeNearLeft)
        {
            var hands = QuestHands.Instance;
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 1;
                int id = side == 0 ? RightPinch : LeftPinch;
                var n = new HandNow { Counts = hands != null && hands.Tracked(left) };
                bool pokeNear = side == 0 ? pokeNearRight : pokeNearLeft;
                if (n.Counts && grabbedBy != id && !pokeNear && HandAim(side, left, out n.From, out n.Dir))
                {
                    n.Ray = true;
                    n.OnPicture = RayToUv(picture, n.From, n.Dir, out n.Uv, out n.Dist);
                    n.OnBar = RayToUv(barZone, n.From, n.Dir, out _, out n.BarDist);
                    if (n.OnPicture && !InsideMargin(n.Uv)) { n.OnEdge = true; n.EdgeDist = n.Dist; }
                    else if (!n.OnPicture) n.OnEdge = RayEdge(n.From, n.Dir, out n.EdgeDist);
                }
                else if (!pokeNear)
                {
                    rayFrom[side].Reset();
                    rayDir[side].Reset();
                    holds[side].Reset();
                }
                n.WasPinched = handHeld[side];
                n.Pinched = n.Counts && grabbedBy != id && Pinched(side, left, n.WasPinched);
                if (grabbedBy != id) handHeld[side] = n.Pinched;
                n.PinchNear = n.Counts && PinchPoint(left, out n.PinchAt);
                n.NearEdge = n.PinchNear && NearEdge(n.PinchAt);
                now[side] = n;
                Hands[side].RayOnPanel = n.OnPicture;
                Hands[side].RayUv = n.Uv;
            }
            for (int side = 0; side < 2; side++)
            {
                int id = side == 0 ? RightPinch : LeftPinch;
                var n = now[side];
                var other = now[1 - side];
                if (grabbedBy == id || !n.Counts)
                {
                    Leave(id);
                    continue;
                }
                if (grabbedBy < 0 && n.Pinched && !n.WasPinched && (n.NearEdge || n.Ray && (n.OnBar || n.OnEdge)))
                {
                    bool byHand = n.NearEdge;
                    carryByHand = byHand;
                    Vector3 caught = n.PinchAt;
                    if (!byHand)
                    {
                        grabReach = n.OnEdge ? n.EdgeDist : n.BarDist;
                        caught = n.From + n.Dir * grabReach;
                        carryPoint.Reset();
                        followByAim = !FingerFollow(side == 1, grabReach, out followStart);
                        if (followByAim && !AimFollow(side, grabReach, out followStart)) followStart = caught;
                    }
                    else followStart = n.PinchAt;
                    StartCarry(id, caught, Side(side) + (byHand ? " hand, at the edge" : " hand's ray, at the edge"));
                    Hands[side].EdgeGrab = true;
                    continue;
                }
                if (!n.Ray)
                {
                    Leave(id);
                    continue;
                }
                DrawRay(id, liveFrom[side], n.Dir, n.OnPicture ? n.Dist : n.OnBar ? n.BarDist : n.OnEdge ? n.EdgeDist : RayLength * 0.5f);
                lookProgress[id] = handProgress[side];
                lookLocked[id] = holds[side].Held;
                if (!n.OnPicture || !InsideMargin(n.Uv))
                {
                    if (inside[id]) Leave(id);
                    if (n.OnBar) ShowRing(id, n.From + n.Dir * n.BarDist, 0.012f, false);
                    else if (n.OnEdge) ShowRing(id, n.From + n.Dir * n.EdgeDist, 0.012f, false);
                    if (lines[id] != null) lines[id].enabled = true;
                    continue;
                }
                bool own = n.Pinched && (down[id] || !n.WasPinched);
                bool otherCarrying = grabbedBy == (side == 0 ? LeftPinch : RightPinch);
                bool byOther = !own && HandGestures.OtherHandClicks(true, other.Pinched, other.WasPinched, down[id], other.Ray && other.OnPicture, otherCarrying || other.NearEdge);
                Hands[side].Pointing = !n.Pinched;
                Hands[1 - side].OtherClick |= byOther;
                bool pressed = own || byOther;
                SetRayColour(id, pressed);
                Vector2 uv = down[id] ? n.Uv : SnapToControl(n.Uv, Vector3.Distance(head.transform.position, n.From + n.Dir * n.Dist));
                Vector3 onPanel = uv == n.Uv ? n.From + n.Dir * n.Dist : picture.TransformPoint(new Vector3(uv.x - 0.5f, uv.y - 0.5f, 0f));
                Send(id, uv, pressed, 0f, onPanel, Side(side) + (byOther ? " hand, clicked by the other hand's pinch" : " hand"));
            }
        }

        // Within the window, away from its edge band
        bool InsideMargin(Vector2 uv)
        {
            float mx = HandGestures.EdgeInside / Mathf.Max(0.01f, picture.localScale.x), my = HandGestures.EdgeInside / Mathf.Max(0.01f, picture.localScale.y);
            return uv.x >= mx && uv.x <= 1f - mx && uv.y >= my && uv.y <= 1f - my;
        }

        void SetRayColour(int id, bool pressed)
        {
            var l = lines[id];
            if (l == null) return;
            Color c = pressed ? Cyan : Color.white;
            l.startColor = new Color(c.r, c.g, c.b, 0.9f);
            l.endColor = new Color(c.r, c.g, c.b, 0.5f);
        }

        void DrawRay(int id, Vector3 o, Vector3 d, float length)
        {
            if (looks[id] != null)
            {
                lookShown[id] = true;
                lookFrom[id] = o;
                lookDir[id] = d;
                return;
            }
            var l = lines[id];
            if (l == null) return;
            l.enabled = true;
            l.SetPosition(0, o);
            l.SetPosition(1, o + d * length);
        }

        bool BarPointed()
        {
            foreach (int id in new[] { RightRay, LeftRay, RightPinch, LeftPinch })
                if (lookShown[id] && RayToUv(barZone, lookFrom[id], lookDir[id], out _, out _)) return true;
            return false;
        }

        void StartCarry(int id, Vector3 caught, string who)
        {
            grabbedBy = id;
            grabOnPanel = root.InverseTransformPoint(caught);
            grabPointStart = caught;
            Leave(id);
            Debug.Log($"[HeadsetMenu] The {who} moves the menu.");
        }

        // Meta's aim at the ray's reach
        bool AimFollow(int side, float reach, out Vector3 at)
        {
            at = default;
            if (aimTracked[side].ReadValue<float>() <= 0.5f) return false;
            var space = room != null ? room : transform;
            Vector3 from = space.TransformPoint(aimPos[side].ReadValue<Vector3>());
            Vector3 dir = space.rotation * aimRot[side].ReadValue<Quaternion>() * Vector3.forward;
            at = carryPoint.Next(from + dir * reach, Mathf.Max(1e-3f, Time.unscaledDeltaTime));
            return true;
        }

        // For hand rays
        public static Func<Vector2, bool> ControlAt;
        public const float SnapDegrees = 0.8f;

        public Vector2 SnapToControl(Vector2 uv, float distance)
        {
            if (ControlAt == null || picture == null || ControlAt(uv)) return uv;
            float reach = Mathf.Max(0f, distance) * Mathf.Tan(SnapDegrees * Mathf.Deg2Rad);
            Vector2 best = uv, bestWay = Vector2.zero;
            float bestT = float.MaxValue;
            var perMetre = new Vector2(1f / picture.localScale.x, 1f / picture.localScale.y);
            for (int k = 0; k < 16; k++)
            {
                float a = k * Mathf.PI / 8f;
                var way = Vector2.Scale(new Vector2(Mathf.Cos(a), Mathf.Sin(a)), perMetre);   // uv per metre this way
                var far = uv + way * reach;
                if (far.x < 0f || far.x > 1f || far.y < 0f || far.y > 1f || !ControlAt(far)) continue;
                float lo = 0f, hi = 1f;
                for (int i = 0; i < 10; i++)
                {
                    float mid = (lo + hi) * 0.5f;
                    if (ControlAt(uv + (far - uv) * mid)) hi = mid; else lo = mid;
                }
                if (hi < bestT)
                {
                    bestT = hi;
                    best = uv + (far - uv) * hi;
                    bestWay = way;
                }
            }
            if (bestT == float.MaxValue) return uv;
            float ring = PointerLook.CursorRadius(distance);
            if (ControlAt(best + bestWay * (2f * ring))) return best + bestWay * ring;
            float inside = 0f, outside = 2f * ring;     // metres from the edge
            for (int i = 0; i < 10; i++)
            {
                float mid = (inside + outside) * 0.5f;
                if (ControlAt(best + bestWay * mid)) inside = mid; else outside = mid;
            }
            return best + bestWay * (inside * 0.5f);
        }

        // The hand's pointer at its reach
        bool FingerFollow(bool left, float reach, out Vector3 at)
        {
            at = default;
            var hands = QuestHands.Instance;
            if (hands == null || !hands.JointInScene(left, XRHandJointID.IndexProximal, out Vector3 knuckle) || !hands.JointInScene(left, XRHandJointID.IndexTip, out Vector3 tip)
                || !HandGestures.ShoulderRay(HandGestures.Shoulder(head.transform.position, head.transform.forward, left), knuckle, tip, out Vector3 from, out Vector3 dir)) return false;
            at = from + dir * reach;
            return true;
        }

        void LetGo(string why)
        {
            if (grabbedBy == RightPinch || grabbedBy == LeftPinch)
            {
                int side = grabbedBy == RightPinch ? 0 : 1;
                rayFrom[side].Reset();
                rayDir[side].Reset();
                holds[side].Reset();
            }
            grabbedBy = -1;
            Debug.Log("[HeadsetMenu] The menu is let go" + why + ".");
        }

        void Carry()
        {
            if (grabbedBy < 0) return;
            Vector3 target;
            if (grabbedBy == RightRay || grabbedBy == LeftRay)
            {
                int side = grabbedBy == RightRay ? 0 : 1;
                var c = side == 0 ? rightController : leftController;
                if (c == null || !grip[side].IsPressed())
                {
                    LetGo("");
                    return;
                }
                target = c.position + c.rotation * controllerGrab;
            }
            else
            {
                int side = grabbedBy == RightPinch ? 0 : 1;
                bool left = side == 1;
                Vector3 at = default;
                bool holding = Pinched(side, left, true);
                if (holding && carryByHand) holding = PinchPoint(left, out at);
                else if (holding)
                {
                    bool byAim = !FingerFollow(left, grabReach, out at);
                    if (byAim && !AimFollow(side, grabReach, out at)) holding = false;
                    else if (byAim != followByAim)
                    {
                        followByAim = byAim;
                        followStart = at - (root.TransformPoint(grabOnPanel) - grabPointStart);
                    }
                }
                handHeld[side] = holding;
                if (!holding)
                {
                    LetGo("");
                    return;
                }
                target = grabPointStart + (at - followStart);
            }
            HoldAt(target, FrameSeconds);
        }

        // The carried panel with its picked-up point at target
        public void HoldAt(Vector3 target, float dt)
        {
            Quaternion face = root.rotation;
            Vector3 t = Vector3.ProjectOnPlane(target - head.transform.position, Vector3.up);
            float reach = t.magnitude, side = grabOnPanel.x;
            if (reach > Mathf.Abs(side) + 0.05f)
                face = Quaternion.Euler(0f, (Mathf.Atan2(t.x, t.z) - Mathf.Asin(side / reach)) * Mathf.Rad2Deg, 0f);
            float k = dt >= TurnSeconds * 10f ? 1f : 1f - Mathf.Exp(-Mathf.Clamp(dt, 0f, 0.1f) / TurnSeconds);
            root.rotation = Quaternion.Slerp(root.rotation, face, k);
            root.position += target - root.TransformPoint(grabOnPanel);
        }

        public Vector3 GrabbedPoint => root != null ? root.TransformPoint(grabOnPanel) : Vector3.zero;
        public bool Carrying => grabbedBy >= 0;
    }
}
