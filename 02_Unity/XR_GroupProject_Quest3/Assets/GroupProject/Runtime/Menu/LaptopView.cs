using UnityEngine;
using UnityEngine.XR;

namespace XRE.GroupProject
{
    // What the laptop's screen shows while the trainee is in the headset, kept in main_menu.json
    public sealed class LaptopView : MonoBehaviour
    {
        public enum Mode { None, BothEyes, LeftEye, RightEye, Normal }

        public static readonly string[] Words = { "No view", "Both eyes", "Left eye", "Right eye", "Normal" };
        public const int NormalWidth = 960, NormalHeight = 540;
        public const float NormalFov = 70f, FollowSeconds = 0.35f;

        Camera spectator;
        RenderTexture picture;
        GameViewRenderMode before;
        bool applied;

        public Mode Now { get; private set; }
        public bool InHeadset => applied;
        // The picture of the Normal view
        public Texture Picture => Now == Mode.Normal && applied ? picture : null;

        public static Mode Parse(string s)
        {
            switch (s)
            {
                case "both": return Mode.BothEyes;
                case "left": return Mode.LeftEye;
                case "right": return Mode.RightEye;
                case "normal": return Mode.Normal;
                default: return Mode.None;
            }
        }

        public static string Key(Mode m) => m == Mode.BothEyes ? "both" : m == Mode.LeftEye ? "left" : m == Mode.RightEye ? "right" : m == Mode.Normal ? "normal" : "none";

        // The headset's mirror for a mode
        public static GameViewRenderMode MirrorOf(Mode m) =>
            m == Mode.BothEyes ? GameViewRenderMode.BothEyes : m == Mode.RightEye ? GameViewRenderMode.RightEye : GameViewRenderMode.LeftEye;

        // A mirror mode that is never off
        public static GameViewRenderMode Safe(GameViewRenderMode m) => m == GameViewRenderMode.None ? GameViewRenderMode.LeftEye : m;

        // Whether the headset's picture shows through the menu's page
        public static bool ShowsScene(Mode m) => m == Mode.BothEyes || m == Mode.LeftEye || m == Mode.RightEye;

        public void Enter(Mode m)
        {
            if (!applied)
            {
                before = XRSettings.gameViewRenderMode;
                applied = true;
            }
            Now = m;
            try { XRSettings.gameViewRenderMode = Safe(MirrorOf(m)); }
            catch (System.Exception e) { Debug.LogWarning("[XRE] The headset's mirror could not be set: " + e.Message); }
            SetNormal(m == Mode.Normal);
            Debug.Log($"[XRE] Laptop view: {Words[(int)m]}.");
        }

        public void Leave()
        {
            if (!applied) return;
            applied = false;
            SetNormal(false);
            try { XRSettings.gameViewRenderMode = Safe(before); }
            catch (System.Exception) { }
        }

        void SetNormal(bool on)
        {
            if (on && spectator == null)
            {
                picture = new RenderTexture(NormalWidth, NormalHeight, 24) { name = "Laptop Normal View" };
                var go = new GameObject("Laptop View Camera");
                go.transform.SetParent(transform, false);
                spectator = go.AddComponent<Camera>();
                spectator.stereoTargetEye = StereoTargetEyeMask.None;
                spectator.targetTexture = picture;
                spectator.fieldOfView = NormalFov;
                spectator.nearClipPlane = 0.05f;
                spectator.cullingMask = SpectatorMask(spectator.cullingMask);
                var head = Camera.main;
                if (head != null) spectator.transform.SetPositionAndRotation(head.transform.position, Level(head.transform.forward));
            }
            if (spectator != null) spectator.gameObject.SetActive(on);
        }

        // What the laptop's view of the scene draws
        public static int SpectatorMask(int mask) => mask & ~(1 << 5) & ~(1 << RealSurfacesView.Layer);

        // A view along a direction with no roll
        public static Quaternion Level(Vector3 forward)
        {
            if (forward.sqrMagnitude < 1e-8f) return Quaternion.identity;
            if (Mathf.Abs(Vector3.Dot(forward.normalized, Vector3.up)) > 0.995f)
                return Quaternion.LookRotation(forward, Vector3.forward);
            return Quaternion.LookRotation(forward, Vector3.up);
        }

        // One step of the steadied follow
        public static float Share(float dt) => 1f - Mathf.Exp(-dt / FollowSeconds);

        void LateUpdate()
        {
            if (spectator == null || !spectator.gameObject.activeSelf) return;
            var head = Camera.main;
            if (head == null || head == spectator) return;
            float k = Share(Time.unscaledDeltaTime);
            var t = spectator.transform;
            t.position = Vector3.Lerp(t.position, head.transform.position, k);
            t.rotation = Quaternion.Slerp(t.rotation, Level(head.transform.forward), k);
        }

        void OnDestroy()
        {
            Leave();
            if (picture != null) Destroy(picture);
        }
    }
}
