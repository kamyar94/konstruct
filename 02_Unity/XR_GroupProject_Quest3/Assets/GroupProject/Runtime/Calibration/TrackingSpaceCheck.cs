using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // Checks that Unity's tracking space matches SteamVR's by comparing headset poses over time
    public sealed class TrackingSpaceCheck : MonoBehaviour
    {
        public const float WarnMetres = 0.02f, WarnDegrees = 1f, Seconds = 6f;
        const float StillMetresPerSecond = 0.05f, StillDegreesPerSecond = 6f;

        readonly List<(double t, Pose pose)> unity = new List<(double, Pose)>();
        Transform head;
        float runUntil = -1f;
        bool waiting = true;

        public bool Done { get; private set; }
        public bool Matches { get; private set; }
        public float Metres { get; private set; } = float.NaN;
        public float Degrees { get; private set; } = float.NaN;
        public int Pairs { get; private set; }
        public string Line { get; private set; } = "";
        public bool Waiting { get; private set; }
        public string Reason { get; private set; } = "";

        public const string QuestWaitingLine = "Checked once the headset is linked: look at the box.";
        string linkKey = "";

        public static TrackingSpaceCheck Active { get; private set; }

        void Awake() => Active = this;

        void OnDestroy()
        {
            if (Active == this) Active = null;
        }

        public void Init(Transform headset) => head = headset;

        public void Run()
        {
            waiting = true;
            Done = false;
        }

        void Update()
        {
            var reader = SteamVrReader.Active;
            if (HeadsetLinkStatus.Active && !QuestReady(reader)) return;
            if (head == null || reader == null || !DesktopView.XrRunning || head.localPosition.y < 0.3f) return;
            if (waiting)
            {
                if (!reader.Answering) return;
                waiting = false;
                unity.Clear();
                runUntil = Time.unscaledTime + Seconds;
                reader.Want(this, 30f);
                Line = "Comparing Unity's tracking space with SteamVR's.";
            }
            if (runUntil < 0f) return;
            unity.Add((SteamVrReader.Now, HeadPose(head, HeadsetLinkStatus.Active)));
            if (Time.unscaledTime < runUntil) return;
            runUntil = -1f;
            reader.Want(this, 0f);
            var readings = reader.Between(unity[0].t - 0.1, unity[unity.Count - 1].t + 0.1);
            bool quest = HeadsetLinkStatus.Active;
            var pairs = Pair(unity, quest ? InUse(readings) : readings);
            Done = true;
            if (quest && pairs.Count < 10 && LatestReason(readings, out string reason))
            {
                Matches = false;
                Pairs = pairs.Count;
                Waiting = true;
                Reason = reason;
                Line = reason;
                return;
            }
            if (!Compare(pairs, out float metres, out float degrees))
            {
                Matches = false;
                Pairs = pairs.Count;
                Line = quest ? "Tracking space not checked: hold your head still, and it is checked again." : "Tracking space not checked: hold your head still and check again.";
                return;
            }
            Metres = metres;
            Degrees = degrees;
            Pairs = pairs.Count;
            Matches = metres <= WarnMetres && degrees <= WarnDegrees;
            if (quest)
                Line = Matches
                    ? $"The headset's room matches SteamVR's through the link ({metres * 100f:0.0} cm, {degrees:0.0}°)."
                    : $"The headset and SteamVR disagree by {metres * 100f:0.0} cm: look at the box, or calibrate again.";
            else
                Line = Matches
                    ? $"Tracking space matches SteamVR's ({metres * 100f:0.0} cm, {degrees:0.0}°)."
                    : $"Tracking space is {metres * 100f:0.0} cm, {degrees:0.0}° off SteamVR's: the twins will be off by that much.";
            Debug.Log($"[XRE] Tracking space check: {metres * 100f:0.00} cm, {degrees:0.00} degrees over {pairs.Count} still moments.");
        }

        public static List<(Pose unity, Pose steamvr)> Pair(List<(double t, Pose pose)> unity, List<SteamVrReader.Reading> readings)
        {
            var pairs = new List<(Pose, Pose)>();
            if (unity.Count < 2 || readings.Count == 0) return pairs;
            int j = 0;
            for (int i = 1; i < unity.Count; i++)
            {
                var (t, pose) = unity[i];
                double dt = t - unity[i - 1].t;
                if (dt <= 0) continue;
                float speed = (pose.position - unity[i - 1].pose.position).magnitude / (float)dt;
                float turn = Quaternion.Angle(pose.rotation, unity[i - 1].pose.rotation) / (float)dt;
                if (speed > StillMetresPerSecond || turn > StillDegreesPerSecond) continue;
                while (j + 1 < readings.Count && System.Math.Abs(readings[j + 1].Time - t) <= System.Math.Abs(readings[j].Time - t)) j++;
                if (System.Math.Abs(readings[j].Time - t) > 0.025) continue;
                if (!readings[j].Devices.TryGetValue("hmd", out var hmd)) continue;
                pairs.Add((pose, SteamVrSpace.ToTrackingPose(hmd)));
            }
            return pairs;
        }

        bool QuestReady(SteamVrReader reader)
        {
            if (!HeadsetLinkStatus.HasLink || HeadsetLinkStatus.Blending)
            {
                if (HeadsetLinkStatus.HasLink)
                {
                    if (runUntil >= 0f) { runUntil = -1f; waiting = true; if (reader != null) reader.Want(this, 0f); }
                    return false;
                }
                if (!Waiting || Line != QuestWaitingLine)
                {
                    Waiting = true;
                    Reason = "";
                    Matches = false;
                    Done = false;
                    Line = QuestWaitingLine;
                    runUntil = -1f;
                    waiting = true;
                    if (reader != null) reader.Want(this, 0f);
                }
                linkKey = "";
                return false;
            }
            var c = HeadsetLinkStatus.Current;
            string key = c.Space + "|" + c.At + "|" + c.By + "|" + c.T.ToString("F4");
            if (key != linkKey)
            {
                linkKey = key;
                Waiting = false;
                Reason = "";
                Run();
            }
            return true;
        }

        // The head's pose as the check compares it
        public static Pose HeadPose(Transform head, bool quest)
        {
            if (!quest || head.parent == null || head.parent.name != "Quest Room" || head.parent.parent == null)
                return new Pose(head.localPosition, head.localRotation);
            var offset = head.parent.parent;
            return new Pose(offset.InverseTransformPoint(head.position), Quaternion.Inverse(offset.rotation) * head.rotation);
        }

        // The readings that give the Quest's head
        public static List<SteamVrReader.Reading> InUse(List<SteamVrReader.Reading> readings)
        {
            var list = new List<SteamVrReader.Reading>(readings.Count);
            foreach (var r in readings)
                if (string.IsNullOrEmpty(r.HeadsetState) || r.HeadsetState == "in use") list.Add(r);
            return list;
        }

        // The device whose ToTrackingPose is the given pose
        public static SteamVrSpace.Device DeviceAt(Pose p)
        {
            var m = Matrix4x4.Rotate(p.rotation);
            Vector3 right = m.GetColumn(0), up = m.GetColumn(1), forward = m.GetColumn(2);
            Vector3 cx = new Vector3(right.x, right.y, -right.z), cy = new Vector3(up.x, up.y, -up.z), cz = -new Vector3(forward.x, forward.y, -forward.z);
            return new SteamVrSpace.Device
            {
                P = new Vector3(p.position.x, p.position.y, -p.position.z),
                R = new[] { cx.x, cy.x, cz.x, cx.y, cy.y, cz.y, cx.z, cy.z, cz.z },
            };
        }

        // The reader's newest reason for giving no head
        static bool LatestReason(List<SteamVrReader.Reading> readings, out string reason)
        {
            reason = "";
            for (int i = readings.Count - 1; i >= 0; i--)
            {
                var r = readings[i];
                if (string.IsNullOrEmpty(r.HeadsetState)) continue;
                if (r.HeadsetState == "in use") return false;
                reason = string.IsNullOrEmpty(r.HeadsetMessage) ? "The headset reader gives no head: " + r.HeadsetState + "." : r.HeadsetMessage;
                return true;
            }
            return false;
        }

        // The median distance and angle between the paired poses
        public static bool Compare(IList<(Pose unity, Pose steamvr)> pairs, out float metres, out float degrees)
        {
            metres = degrees = float.NaN;
            if (pairs == null || pairs.Count < 10) return false;
            var d = new List<float>();
            var a = new List<float>();
            foreach (var (u, s) in pairs)
            {
                d.Add((u.position - s.position).magnitude);
                a.Add(Quaternion.Angle(u.rotation, s.rotation));
            }
            d.Sort();
            a.Sort();
            metres = d[d.Count / 2];
            degrees = a[a.Count / 2];
            return true;
        }
    }
}
