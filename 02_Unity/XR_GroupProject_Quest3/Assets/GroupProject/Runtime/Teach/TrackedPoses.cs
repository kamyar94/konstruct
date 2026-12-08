using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace XRE.GroupProject
{
    // A controller in Unity's tracking space, with how it is tracked
    public struct DevicePose
    {
        public Pose Pose;
        public bool Tracked;
        public int State;
        public string Meta;

        public static readonly DevicePose None = new DevicePose { Pose = Pose.identity, Meta = "" };
        public bool HasPosition => (State & (int)InputTrackingState.Position) != 0;
        public bool HasRotation => (State & (int)InputTrackingState.Rotation) != 0;
    }

    // A bare hand from the headset's hand tracking, in Unity's tracking space
    public struct HandPose
    {
        public bool Tracked, WristTracked, PalmTracked;
        public string Confidence;
        public float HighFidelity;
        public Pose Wrist;
        public Vector3 Palm, MiddleTip, ThumbTip;

        public static readonly HandPose None = new HandPose { Wrist = Pose.identity, Confidence = "" };
    }

    // The headset, the controllers and the hands at one moment
    public struct TrackedPoses
    {
        public bool Xr;
        public Pose Head;
        public DevicePose Left, Right;
        public HandPose LeftHand, RightHand;

        public static TrackedPoses None => new TrackedPoses
        {
            Head = Pose.identity, Left = DevicePose.None, Right = DevicePose.None, LeftHand = HandPose.None, RightHand = HandPose.None,
        };
    }

    // The headset's devices each frame for the last few seconds, so a step row takes them at its body's own moment
    public sealed class PoseHistory
    {
        public const double KeepSeconds = 3.0;

        readonly List<double> times = new List<double>();
        readonly List<TrackedPoses> poses = new List<TrackedPoses>();

        public int Count => times.Count;

        public void Clear()
        {
            times.Clear();
            poses.Clear();
        }

        // The devices at a moment
        public void Add(double t, TrackedPoses p)
        {
            int n = times.Count;
            if (n > 0 && t <= times[n - 1])
            {
                times[n - 1] = t;
                poses[n - 1] = p;
                return;
            }
            times.Add(t);
            poses.Add(p);
            int drop = 0;
            while (drop < times.Count - 2 && times[drop + 1] < t - KeepSeconds) drop++;
            if (drop > 0)
            {
                times.RemoveRange(0, drop);
                poses.RemoveRange(0, drop);
            }
        }

        // The devices at moment t
        public TrackedPoses At(double t)
        {
            int n = times.Count;
            if (n == 0) return TrackedPoses.None;
            if (t <= times[0]) return poses[0];
            if (t >= times[n - 1]) return poses[n - 1];
            int lo = 0, hi = n - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (times[mid] <= t) lo = mid;
                else hi = mid;
            }
            float w = (float)((t - times[lo]) / (times[hi] - times[lo]));
            return Blend(poses[lo], poses[hi], w);
        }

        static TrackedPoses Blend(TrackedPoses a, TrackedPoses b, float w)
        {
            var r = w < 0.5f ? a : b;
            if (a.Xr && b.Xr) r.Head = Blend(a.Head, b.Head, w);
            r.Left = Blend(a.Left, b.Left, w, r.Left);
            r.Right = Blend(a.Right, b.Right, w, r.Right);
            r.LeftHand = Blend(a.LeftHand, b.LeftHand, w, r.LeftHand);
            r.RightHand = Blend(a.RightHand, b.RightHand, w, r.RightHand);
            return r;
        }

        static Pose Blend(Pose a, Pose b, float w) => new Pose(Vector3.Lerp(a.position, b.position, w), Quaternion.Slerp(a.rotation, b.rotation, w));

        static DevicePose Blend(DevicePose a, DevicePose b, float w, DevicePose near)
        {
            var r = near;
            if (a.HasPosition && b.HasPosition) r.Pose.position = Vector3.Lerp(a.Pose.position, b.Pose.position, w);
            if (a.HasRotation && b.HasRotation) r.Pose.rotation = Quaternion.Slerp(a.Pose.rotation, b.Pose.rotation, w);
            return r;
        }

        static HandPose Blend(HandPose a, HandPose b, float w, HandPose near)
        {
            if (!a.Tracked || !b.Tracked) return near;
            var r = near;
            r.Wrist = Blend(a.Wrist, b.Wrist, w);
            r.Palm = Vector3.Lerp(a.Palm, b.Palm, w);
            r.MiddleTip = Vector3.Lerp(a.MiddleTip, b.MiddleTip, w);
            r.ThumbTip = Vector3.Lerp(a.ThumbTip, b.ThumbTip, w);
            r.HighFidelity = Mathf.Lerp(a.HighFidelity, b.HighFidelity, w);
            return r;
        }
    }

    // What a step row keeps of the headset's devices
    public static class RecordedPoses
    {
        // The Quest's controllers and hands at a moment on the laptop's clock
        public delegate bool QuestReader(double unix, out TrackedPoses poses);
        public static QuestReader QuestAt;

        static readonly List<InputDevice> devices = new List<InputDevice>();

        public static TrackedPoses Read(bool xr, Pose head) => new TrackedPoses
        {
            Xr = xr, Head = xr ? head : Pose.identity,
            Left = Controller(true), Right = Controller(false), LeftHand = HandPose.None, RightHand = HandPose.None,
        };

        // own with the controllers and hands the Quest's sender kept nearest unix, when it kept one
        public static TrackedPoses AtMoment(TrackedPoses own, double unix)
        {
            var reader = QuestAt;
            if (reader == null) return own;
            TrackedPoses quest;
            try
            {
                if (!reader(unix, out quest)) return own;
            }
            catch (System.Exception)
            {
                return own;
            }
            own.Left = quest.Left;
            own.Right = quest.Right;
            own.LeftHand = quest.LeftHand;
            own.RightHand = quest.RightHand;
            return own;
        }

        // The controller held in that hand from Unity's XR input, or none
        public static DevicePose Controller(bool left)
        {
            devices.Clear();
            var side = left ? InputDeviceCharacteristics.Left : InputDeviceCharacteristics.Right;
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller | InputDeviceCharacteristics.HeldInHand | side, devices);
            foreach (var d in devices)
            {
                if (!d.isValid) continue;
                bool hasP = d.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 p);
                bool hasQ = d.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion q);
                if (!hasP && !hasQ) continue;
                var r = DevicePose.None;
                r.State = d.TryGetFeatureValue(CommonUsages.trackingState, out InputTrackingState state) ? (int)state
                    : (hasP ? (int)InputTrackingState.Position : 0) | (hasQ ? (int)InputTrackingState.Rotation : 0);
                if (hasP) r.Pose.position = p;
                if (hasQ && q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w > 0.5f) r.Pose.rotation = q;
                r.Tracked = d.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && tracked;
                return r;
            }
            return DevicePose.None;
        }
    }
}
