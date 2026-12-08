using UnityEngine;
using UnityEngine.XR;

namespace XRE.GroupProject
{
    // Hands only
    public sealed class HandsOnlyMode : MonoBehaviour
    {
        public enum Choice { Auto, On, Off }

        public static HandsOnlyMode Instance { get; private set; }
        public static bool Active { get; private set; }
        public static bool WandsLying { get; private set; }
        public static bool WandsDown { get; private set; } = true;

        public static bool Down(WandLying w) => w == null || w.Lying || !w.Seen;

        readonly WandLying left = new WandLying(), right = new WandLying();

        public static Choice Chosen => Parse(MenuSettings.Current.hands_only);

        public static Choice Parse(string s) => s == "on" ? Choice.On : s == "off" ? Choice.Off : Choice.Auto;
        public static string Word(Choice c) => c == Choice.On ? "on" : c == Choice.Off ? "off" : "auto";

        public static bool Decide(Choice c, bool bothLying) => c == Choice.On || (c == Choice.Auto && bothLying);

        public static void Choose(Choice c)
        {
            MenuSettings.SetHandsOnly(Word(c));
            if (Instance != null) Instance.Apply();
        }

        public static HandsOnlyMode Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("Hands Only");
            return go.AddComponent<HandsOnlyMode>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            Active = WandsLying = false;
            WandsDown = true;
            FusedBodySource.SkipDevices = false;
        }

        static void Read(XRNode node, WandLying w, double t)
        {
            var d = InputDevices.GetDeviceAtXRNode(node);
            bool tracked = d.isValid && d.TryGetFeatureValue(CommonUsages.isTracked, out bool on) && on;
            Vector3 p = Vector3.zero;
            Quaternion r = Quaternion.identity;
            if (tracked)
            {
                tracked = d.TryGetFeatureValue(CommonUsages.devicePosition, out p) && d.TryGetFeatureValue(CommonUsages.deviceRotation, out r);
            }
            w.Step(t, tracked, p, r);
        }

        void Update()
        {
            double t = Time.unscaledTimeAsDouble;
            Read(XRNode.LeftHand, left, t);
            Read(XRNode.RightHand, right, t);
            WandsLying = left.Lying && right.Lying;
            WandsDown = Down(left) && Down(right);
            Apply();
        }

        void Apply()
        {
            bool on = Decide(Chosen, WandsLying);
            if (on != Active) Debug.Log(on ? "[XRE] Hands only: the hands come from the cameras." : "[XRE] Wands in use again.");
            Active = on;
            FusedBodySource.SkipDevices = on;
        }
    }

    // One wand lying on the floor: below FloorHeight and still; stops lying when moved or lifted
    public sealed class WandLying
    {
        public const float FloorHeight = 0.15f, LiftHeight = 0.30f, StillMetres = 0.015f, StillDegrees = 3f, StillSeconds = 1.5f, PickMetres = 0.05f;

        public bool Lying { get; private set; }
        public bool Seen { get; private set; }
        public Vector3 LastPosition { get; private set; }
        public Quaternion LastRotation { get; private set; } = Quaternion.identity;

        Vector3 anchor;
        Quaternion anchorTurn = Quaternion.identity;
        double anchorSince = double.NaN;

        public void Step(double t, bool tracked, Vector3 p, Quaternion r)
        {
            if (!tracked) return;
            Seen = true;
            LastPosition = p;
            LastRotation = r;
            if (Lying)
            {
                if ((p - anchor).magnitude > PickMetres || p.y > LiftHeight)
                {
                    Lying = false;
                    anchorSince = double.NaN;
                }
                return;
            }
            if (p.y > FloorHeight)
            {
                anchorSince = double.NaN;
                return;
            }
            if (double.IsNaN(anchorSince) || (p - anchor).magnitude > StillMetres || Quaternion.Angle(r, anchorTurn) > StillDegrees)
            {
                anchor = p;
                anchorTurn = r;
                anchorSince = t;
                return;
            }
            if (t - anchorSince + 1e-6 >= StillSeconds) Lying = true;
        }
    }
}
