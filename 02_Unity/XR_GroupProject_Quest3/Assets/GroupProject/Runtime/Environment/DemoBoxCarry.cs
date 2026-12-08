using UnityEngine;

namespace XRE.GroupProject
{
    // The demonstrator's carton
    [DefaultExecutionOrder(100)]   // after the avatar is posed for the frame
    public sealed class DemoBoxCarry : MonoBehaviour
    {
        // The carton's frame
        public static readonly float HalfWidth = TrainingRoomLayout.DemoBoxSize.x / 2f;
        public static readonly GrabPoint[] Holds =
        {
            new GrabPoint { name = "Left hand", Point = Vector3.Scale(new Vector3(0.5f, 0.85f, 0.2f), TrainingRoomLayout.DemoBoxSize), Normal = Vector3.right },
            new GrabPoint { name = "Right hand", Point = Vector3.Scale(new Vector3(-0.5f, 0.85f, 0.2f), TrainingRoomLayout.DemoBoxSize), Normal = Vector3.left },
        };
        public const float PalmOffset = 0.035f, WristAbove = 0.07f;

        [SerializeField] Animator hands;

        readonly CartonGrip grip = new CartonGrip();
        Renderer[] renderers;
        bool started;
        float floorHeight;

        public bool Carrying => grip.Carrying;
        public CartonGrip Grip => grip;
        public Vector3 HandTarget(int side) => CartonGrip.HandOn(grip.Position, grip.Rotation, side);

        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
            var figure = GetComponentInParent<SkeletonView>(true);
            if (figure != null) figure.AnchorAtFeet = true;
            if (hands == null && figure != null) hands = figure.GetComponentInChildren<Animator>(true);
        }

        void OnEnable() => PutBack();

        // Puts the carton back on its place in front of the feet, resting
        public void PutBack()
        {
            if (!started) floorHeight = transform.localPosition.y;
            var home = new Vector3(0f, floorHeight, -TrainingRoomLayout.DemoBoxAhead);   // the figure faces along its -z
            grip.Reset(home, Quaternion.identity, home.y);
            grip.WaitForHandsToLeave();
            transform.localPosition = home;
            transform.localRotation = Quaternion.identity;
            started = true;
        }

        void LateUpdate()
        {
            if (!started) return;
            Transform parent = transform.parent;
            Transform left = hands != null ? hands.GetBoneTransform(HumanBodyBones.LeftHand) : null;
            Transform right = hands != null ? hands.GetBoneTransform(HumanBodyBones.RightHand) : null;
            bool shown = parent != null && left != null && right != null && hands.gameObject.activeInHierarchy;
            foreach (var part in renderers) if (part.enabled != shown) part.enabled = shown;
            if (!shown) return;
            grip.Step(parent.InverseTransformPoint(left.position), parent.InverseTransformPoint(right.position), Time.deltaTime);
            transform.localPosition = grip.Position;
            transform.localRotation = grip.Rotation;
        }
    }

    // The carton's hold by contact, frame by frame, in the demonstrator's space
    public sealed class CartonGrip
    {
        public const float Capture = 0.12f, SettleSeconds = 0.2f, Lifted = 0.08f, Rise = 0.01f, Leave = 0.2f, OnFloor = 0.05f, StillSpeed = 0.05f;

        public Vector3 Position { get; private set; }
        public Quaternion Rotation { get; private set; } = Quaternion.identity;
        public bool Carrying { get; private set; }
        public float GripDistance { get; private set; }
        public int Grips { get; private set; }
        public int SetDowns { get; private set; }

        float floor, settle = 1f, lowestHands = float.PositiveInfinity, lastHandsY = float.NaN;
        bool lifted, waitForLeave;
        Vector3 settleFromPos;
        Quaternion settleFromRot = Quaternion.identity;

        // The carton is not taken until both hands have been away from its holds
        public void WaitForHandsToLeave() => waitForLeave = !Carrying;

        public void Reset(Vector3 position, Quaternion rotation, float floorHeight)
        {
            Position = position;
            Rotation = rotation;
            floor = floorHeight;
            Carrying = lifted = waitForLeave = false;
            settle = 1f;
            lowestHands = float.PositiveInfinity;
            lastHandsY = float.NaN;
            GripDistance = float.NaN;
            Grips = SetDowns = 0;
        }

        public static Vector3 HandOn(Vector3 position, Quaternion rotation, int side)
        {
            var g = DemoBoxCarry.Holds[side];
            return position + rotation * (g.Point + g.Normal * DemoBoxCarry.PalmOffset) + Vector3.up * DemoBoxCarry.WristAbove;
        }

        // The carton's place and turn for hands at left and right
        public (Vector3 position, Quaternion rotation) InHands(Vector3 left, Vector3 right)
        {
            Vector3 across = Vector3.ProjectOnPlane(left - right, Vector3.up);
            Quaternion turn = across.sqrMagnitude > 1e-8f ? Quaternion.FromToRotation(Vector3.right, across.normalized) : Rotation;
            Vector3 heldMiddle = (HandOn(Vector3.zero, Quaternion.identity, 0) + HandOn(Vector3.zero, Quaternion.identity, 1)) / 2f;
            Vector3 p = (left + right) / 2f - turn * heldMiddle;
            p.y = Mathf.Max(p.y, floor);
            return (p, turn);
        }

        public void Step(Vector3 left, Vector3 right, float dt)
        {
            float handsY = (left.y + right.y) / 2f;
            bool still = float.IsNaN(lastHandsY) || dt <= 0f || (handsY - lastHandsY) / dt > -StillSpeed;
            lastHandsY = handsY;
            if (!Carrying)
            {
                float dl = (left - HandOn(Position, Rotation, 0)).magnitude, dr = (right - HandOn(Position, Rotation, 1)).magnitude;
                if (waitForLeave)
                {
                    if (dl > Leave && dr > Leave) waitForLeave = false;
                    return;
                }
                if (dl > Capture || dr > Capture || !still) return;
                Carrying = true;
                lifted = false;
                GripDistance = Mathf.Max(dl, dr);
                Grips++;
                settle = 0f;
                settleFromPos = Position;
                settleFromRot = Rotation;
                lowestHands = handsY;
            }
            bool onFloor = Position.y <= floor + OnFloor;
            if (lifted && onFloor && settle >= 1f && handsY > lowestHands + Rise)
            {
                Carrying = false;
                waitForLeave = true;
                SetDowns++;
                Position = new Vector3(Position.x, floor, Position.z);
                Vector3 ahead = Vector3.ProjectOnPlane(Rotation * Vector3.forward, Vector3.up);
                Rotation = ahead.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(ahead.normalized, Vector3.up) : Quaternion.identity;
                return;
            }
            var (p, q) = InHands(left, right);
            if (settle < 1f)
            {
                settle = Mathf.Min(1f, settle + (SettleSeconds > 0f ? dt / SettleSeconds : 1f));
                float s = settle * settle * (3f - 2f * settle);
                p = Vector3.Lerp(settleFromPos, p, s);
                q = Quaternion.Slerp(settleFromRot, q, s);
                p.y = Mathf.Max(p.y, floor);
            }
            Position = p;
            Rotation = q;
            if (Position.y > floor + Lifted) lifted = true;
            if (Position.y <= floor + OnFloor) lowestHands = Mathf.Min(lowestHands, handsY);
            else lowestHands = float.PositiveInfinity;
        }
    }
}
