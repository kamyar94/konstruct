using UnityEngine;
using XRE.GroupProject.Quest3Tracking;

namespace XRE.GroupProject.Quest3
{
    // The Quest's controllers and hands for the step rows
    public static class QuestRowReadings
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook() => RecordedPoses.QuestAt = At;

        // The controllers and hands kept nearest a moment
        public static bool At(double unix, out TrackedPoses poses)
        {
            poses = TrackedPoses.None;
            if (!QuestHeadSender.ReadingsAt(unix, out var r, out _)) return false;
            poses = From(r);
            return true;
        }

        public static TrackedPoses From(QuestReadings r)
        {
            var p = TrackedPoses.None;
            p.Xr = true;
            p.Head = new Pose(r.HeadPosition, Rotation(r.HeadRotation));
            p.Left = Controller(r.LeftController);
            p.Right = Controller(r.RightController);
            p.LeftHand = Hand(r.LeftHand);
            p.RightHand = Hand(r.RightHand);
            return p;
        }

        // Its grip pose when given, Meta's word and Unity's flags as they came
        static DevicePose Controller(QuestControllerReading c) => new DevicePose
        {
            Pose = c.Given ? new Pose(c.Position, Rotation(c.Rotation)) : Pose.identity,
            Tracked = c.UnityTracked,
            State = c.UnityState,
            Meta = c.Meta ?? "",
        };

        // A hand
        static HandPose Hand(QuestHandReading h)
        {
            var hand = HandPose.None;
            hand.Tracked = h.Tracked;
            hand.Confidence = h.Confidence ?? "";
            hand.HighFidelity = h.HighFidelityShare;
            hand.WristTracked = h.Wrist.Given && h.Wrist.Tracked;
            hand.PalmTracked = h.Palm.Given && h.Palm.Tracked;
            if (h.Wrist.Given) hand.Wrist = new Pose(h.Wrist.Position, Rotation(h.Wrist.Rotation));
            Vector3 at = hand.Wrist.position;
            hand.Palm = h.Palm.Given ? h.Palm.Position : at;
            hand.MiddleTip = h.MiddleTip.Given ? h.MiddleTip.Position : at;
            hand.ThumbTip = h.ThumbTip.Given ? h.ThumbTip.Position : at;
            return hand;
        }

        static Quaternion Rotation(Quaternion q) => q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w > 0.5f ? q : Quaternion.identity;
    }
}
