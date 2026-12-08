using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The Quest version, while the main menu shows on the laptop
    public sealed class SetupSign : MonoBehaviour
    {
        public const string Title = "Lift Trainer", Line = "Setting up on the laptop";
        public const float Width = 640f, Height = 300f, Scale = 0.0012f, Distance = 1.6f, FollowDegrees = 25f, BarWidth = 240f, BarHeight = 6f;
        // An unnamed layer nothing else uses
        public const int Layer = 27;

        static SetupSign instance;
        Canvas canvas;
        RectTransform root;
        Image barFill;
        bool placed;
        Camera narrowed;
        int maskBefore;

        public static SetupSign Instance => instance;
        public bool Shown => canvas != null && canvas.enabled;
        public float Progress { get; private set; }

        public static SetupSign Ensure()
        {
            if (instance != null) return instance;
            instance = new GameObject("Setting Up Sign").AddComponent<SetupSign>();
            return instance;
        }

        void Awake()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            root = (RectTransform)transform;
            root.sizeDelta = new Vector2(Width, Height);
            root.localScale = Vector3.one * Scale;
            UiKit.Card(root, "Panel", Vector2.zero, new Vector2(Width, Height), UiKit.Surface, 28f);
            var title = UiKit.OneLine(root, "Title", Title, new Vector2(0f, 92f), new Vector2(Width, 52f), 40f, UiKit.Text, true);
            title.alignment = TextAlignmentOptions.Center;
            var line = UiKit.OneLine(root, "Line", Line, new Vector2(0f, 150f), new Vector2(Width, 32f), 24f, UiKit.Muted);
            line.alignment = TextAlignmentOptions.Center;
            UiKit.Block(root, "Bar", new Vector2((Width - BarWidth) / 2f, 206f), new Vector2(BarWidth, BarHeight), UiKit.Line, BarHeight / 2f);
            barFill = UiKit.Block(root, "Bar Fill", new Vector2((Width - BarWidth) / 2f, 206f), new Vector2(0f, BarHeight), UiKit.Accent, BarHeight / 2f);
            foreach (var g in GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            foreach (var t in GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            canvas.enabled = false;
        }

        void OnDestroy()
        {
            Widen();
            if (instance == this) instance = null;
        }

        void Narrow(Camera cam)
        {
            if (narrowed == cam) return;
            Widen();
            if (cam == null) return;
            narrowed = cam;
            maskBefore = cam.cullingMask;
            cam.cullingMask = 1 << Layer;
        }

        void Widen()
        {
            if (narrowed != null) narrowed.cullingMask = maskBefore;
            narrowed = null;
        }

        void LateUpdate()
        {
            var menu = MainMenu.Active;
            bool show = false && HeadsetLinkStatus.Active && menu != null && menu.Visible && !QuestSetup.HeadsetPanelShown;
            if (canvas.enabled != show)
            {
                canvas.enabled = show;
                placed = false;
            }
            if (!show)
            {
                Widen();
                return;
            }
            Progress = menu.SetupProgress;
            barFill.rectTransform.sizeDelta = new Vector2(Mathf.Max(BarHeight, BarWidth * Progress), BarHeight);
            var cam = Camera.main;
            if (cam == null) return;
            Narrow(cam);
            Follow(cam.transform);
        }

        // In front of the headset at eye height
        void Follow(Transform head)
        {
            var flat = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (flat.sqrMagnitude < 1e-4f) flat = Vector3.ProjectOnPlane(head.up, Vector3.up);
            flat.Normalize();
            Vector3 want = head.position + flat * Distance;
            Vector3 toSign = Vector3.ProjectOnPlane(transform.position - head.position, Vector3.up);
            bool away = !placed || Vector3.Angle(toSign, flat) > FollowDegrees || Mathf.Abs(toSign.magnitude - Distance) > 0.5f;
            if (!placed) transform.position = want;
            else if (away) transform.position = Vector3.Lerp(transform.position, want, 1f - Mathf.Exp(-4f * Time.unscaledDeltaTime));
            placed = true;
            var face = transform.position - head.position;
            face.y = 0f;
            if (face.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(face, Vector3.up);
        }
    }
}
