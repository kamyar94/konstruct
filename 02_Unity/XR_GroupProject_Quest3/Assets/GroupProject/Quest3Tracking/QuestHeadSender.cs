using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Hands;
using UnityEngine.XR.OpenXR;

namespace XRE.GroupProject.Quest3Tracking
{
    // Sends the Quest's head, controllers and hands to the headset reader as one UDP datagram per frame
    public sealed class QuestHeadSender : MonoBehaviour
    {
        public const int Port = 8453;
        const int CheckEveryFrames = 30;

        // The words in the datagram
        public const string Tracked = "tracked", Predicted = "predicted", Valid = "valid", None = "none", Unknown = "unknown",
                            Inferred = "inferred", High = "high", Low = "low";

        public static QuestHeadSender Active { get; private set; }

        public static QuestReadings Latest { get; private set; }

        public static int LatestFrame { get; private set; } = -1;

        public static double LatestUnix { get; private set; }

        // How long the readings are kept for ReadingsAt
        public const double HistorySeconds = 3.0;

        // The laptop's clock in Unix seconds, the clock LatestUnix and ReadingsAt use
        public static double UnixNow() => (DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds;

        const int HistoryCapacity = 512;
        static readonly QuestReadings[] history = new QuestReadings[HistoryCapacity];
        static readonly double[] historyAt = new double[HistoryCapacity];
        static int first, count;

        // Keeps a reading taken at a moment
        public static void Remember(double unix, QuestReadings readings)
        {
            while (count > 0 && (unix - historyAt[first] > HistorySeconds || count == HistoryCapacity))
            {
                first = (first + 1) % HistoryCapacity;
                count--;
            }
            int i = (first + count) % HistoryCapacity;
            history[i] = readings;
            historyAt[i] = unix;
            count++;
        }

        // Forgets the kept readings
        public static void ForgetHistory()
        {
            first = count = 0;
            Latest = default;
            LatestFrame = -1;
            LatestUnix = 0;
        }

        // The reading taken nearest a moment, when one is within 'within' seconds of it
        public static bool ReadingsAt(double unix, out QuestReadings readings, out double takenUnix, double within = 0.1)
        {
            readings = default;
            takenUnix = 0;
            double best = double.MaxValue;
            for (int k = 0; k < count; k++)
            {
                int i = (first + k) % HistoryCapacity;
                double gap = Math.Abs(historyAt[i] - unix);
                if (gap < best)
                {
                    best = gap;
                    readings = history[i];
                    takenUnix = historyAt[i];
                }
            }
            if (best <= within) return true;
            readings = default;
            takenUnix = 0;
            return false;
        }

        // For tests without a headset
        public static Func<bool, string> SimulatedMeta;

        // For tests without a headset
        public static Func<bool, ulong?> SimulatedAim;

        // Datagrams sent this Play
        public int Sent { get; private set; }

        // What the sender is doing, in a few words
        public string State { get; private set; } = "Starting.";

        readonly IPEndPoint reader = new IPEndPoint(IPAddress.Loopback, Port);
        UdpClient udp;
        string runtime = "";
        int frames;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (Active != null) return;
            var go = new GameObject("Quest head sender") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<QuestHeadSender>();
        }

        void Awake()
        {
            Active = this;
            ForgetHistory();
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
            udp?.Dispose();
            udp = null;
        }

        // Whether an OpenXR runtime name is Meta's
        public static bool IsMetaRuntime(string name) =>
            !string.IsNullOrEmpty(name)
            && (name.IndexOf("Oculus", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("Meta", StringComparison.OrdinalIgnoreCase) >= 0);

        // After this frame's XR input, so the poses sent are the ones the frame used
        void LateUpdate()
        {
            if (frames++ % CheckEveryFrames == 0)
            {
                QuestTrackingSpace.Watch();
                runtime = OpenXRRuntime.name ?? "";
            }
            if (!IsMetaRuntime(runtime))
            {
                State = runtime.Length == 0 ? "Not sending: no OpenXR runtime is running." : "Not sending: the OpenXR runtime is " + runtime + ".";
                return;
            }
            var head = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
            if (!head.isValid) head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            Vector3 p = default;
            Quaternion q = Quaternion.identity;
            bool posed = head.isValid
                && (head.TryGetFeatureValue(CommonUsages.centerEyePosition, out p) || head.TryGetFeatureValue(CommonUsages.devicePosition, out p))
                && (head.TryGetFeatureValue(CommonUsages.centerEyeRotation, out q) || head.TryGetFeatureValue(CommonUsages.deviceRotation, out q));
            if (!posed || !Finite(p) || !Finite(q))
            {
                State = "Not sending: the Quest's head has no pose yet.";
                return;
            }
            if (head.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && !tracked)
            {
                State = "Not sending: the Quest's head isn't tracked.";
                return;
            }
            string worn = head.TryGetFeatureValue(CommonUsages.userPresence, out bool present) ? (present ? "true" : "false") : "null";
            var body = Read(p, q);
            Latest = body;
            LatestFrame = Time.frameCount;
            LatestUnix = UnixNow();
            Remember(LatestUnix, body);
            Send(Message(p, q, worn, QuestTrackingSpace.Id, runtime, head.name, body));
        }

        public static QuestReadings Read(Vector3 headPosition, Quaternion headRotation) => new QuestReadings
        {
            HeadPosition = headPosition,
            HeadRotation = headRotation,
            LeftController = ReadController(true),
            RightController = ReadController(false),
            LeftHand = ReadHand(true),
            RightHand = ReadHand(false),
        };

        static readonly List<InputDevice> devices = new List<InputDevice>();

        // The Quest controller on that side
        public static QuestControllerReading ReadController(bool left)
        {
            var r = new QuestControllerReading { Meta = Unknown, Unity = None };
            devices.Clear();
            var side = left ? InputDeviceCharacteristics.Left : InputDeviceCharacteristics.Right;
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller | InputDeviceCharacteristics.HeldInHand | side, devices);
            foreach (var d in devices)
            {
                if (!d.isValid || (d.characteristics & InputDeviceCharacteristics.HandTracking) != 0) continue;
                if (!d.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 p) || !d.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion q)) continue;
                if (!Finite(p) || !Finite(q)) continue;
                bool isTracked = d.TryGetFeatureValue(CommonUsages.isTracked, out bool t) && t;
                d.TryGetFeatureValue(CommonUsages.trackingState, out InputTrackingState state);
                r.Given = true;
                r.Position = p;
                r.Rotation = q;
                r.Unity = UnityAnswer(isTracked, state);
                r.UnityTracked = isTracked;
                r.UnityState = (int)state;
                break;
            }
            if (r.Given) r.Meta = SimulatedMeta != null ? SimulatedMeta(left) : MetaAnswer(left);
            return r;
        }

        // Meta's words for a position
        public static string MetaPosition(bool valid, bool tracked) => tracked ? Tracked : valid ? Predicted : None;

        // Unity's words for a device
        public static string UnityAnswer(bool isTracked, InputTrackingState state) =>
            isTracked ? Tracked : (state & InputTrackingState.Position) != 0 ? Valid : None;

        static string MetaAnswer(bool left)
        {
            try
            {
                if (!OVRPlugin.initialized) return Unknown;
                var node = left ? OVRPlugin.Node.ControllerLeft : OVRPlugin.Node.ControllerRight;
                return MetaPosition(OVRPlugin.GetNodePositionValid(node), OVRPlugin.GetNodePositionTracked(node));
            }
            catch (Exception)
            {
                return Unknown;                                    // Meta's plugin not loaded
            }
        }

        static readonly List<XRHandSubsystem> handSystems = new List<XRHandSubsystem>();
        static XRHandSubsystem handSystem;

        // The bare hand on that side
        public static QuestHandReading ReadHand(bool left)
        {
            var r = new QuestHandReading { Confidence = Confidence(SimulatedAim != null ? SimulatedAim(left) : AimFlags(left)) };
            var hands = HandSubsystem();
            if (hands == null) return r;
            var hand = left ? hands.leftHand : hands.rightHand;
            r.Tracked = hand.isTracked;
            if (!r.Tracked) return r;
            r.Wrist = Joint(hand.GetJoint(XRHandJointID.Wrist));
            r.Palm = Joint(hand.GetJoint(XRHandJointID.Palm));
            r.MiddleTip = Joint(hand.GetJoint(XRHandJointID.MiddleTip));
            r.ThumbTip = Joint(hand.GetJoint(XRHandJointID.ThumbTip));
            int all = 0, high = 0;
            for (int j = XRHandJointID.BeginMarker.ToIndex(); j < XRHandJointID.EndMarker.ToIndex(); j++)
            {
                all++;
                if (HighFidelity(hand.GetJoint(XRHandJointIDUtility.FromIndex(j)).trackingState)) high++;
            }
            r.HighFidelityShare = all > 0 ? (float)high / all : 0f;
            return r;
        }

        // Meta's hand-tracking confidence from its aim flags
        public static string Confidence(ulong? aimFlags) =>
            aimFlags == null ? null : (aimFlags.Value & (ulong)MetaAimFlags.Valid) != 0 ? High : Low;

        // The joint is actively tracked by the runtime, not inferred
        public static bool HighFidelity(XRHandJointTrackingState s)
        {
            const XRHandJointTrackingState both = XRHandJointTrackingState.Pose | XRHandJointTrackingState.HighFidelityPose;
            return (s & both) == both;
        }

        static QuestJointReading Joint(XRHandJoint joint)
        {
            var r = new QuestJointReading();
            if (joint.TryGetPose(out Pose pose) && Finite(pose.position) && Finite(pose.rotation))
            {
                r.Given = true;
                r.Position = pose.position;
                r.Rotation = pose.rotation;
                r.Tracked = HighFidelity(joint.trackingState);
            }
            return r;
        }

        static ulong? AimFlags(bool left)
        {
            var aim = left ? MetaAimHand.left : MetaAimHand.right;
            if (aim == null || !aim.added || aim.aimFlags == null) return null;
            return (uint)aim.aimFlags.ReadValue();
        }

        static XRHandSubsystem HandSubsystem()
        {
            if (handSystem != null && handSystem.running) return handSystem;
            handSystem = null;
            handSystems.Clear();
            SubsystemManager.GetSubsystems(handSystems);
            foreach (var s in handSystems)
                if (s.running) { handSystem = s; break; }
            return handSystem;
        }

        // The datagram's text for the head alone
        public static string Message(Vector3 p, Quaternion q, string worn, string space, string runtime, string device) =>
            Message(p, q, worn, space, runtime, device, null);

        // The datagram's text
        public static string Message(Vector3 p, Quaternion q, string worn, string space, string runtime, string device, QuestReadings? body)
        {
            var s = new StringBuilder(body.HasValue ? 1024 : 320);
            s.Append("{\"p\":");
            Vec(s, p);
            s.Append(",\"q\":");
            Quat(s, q);
            s.Append(",\"worn\":").Append(worn)
             .Append(",\"space\":").Append(Quote(space)).Append(",\"runtime\":").Append(Quote(runtime))
             .Append(",\"device\":").Append(Quote(device));
            if (body.HasValue)
            {
                var b = body.Value;
                s.Append(",\"controllers\":{\"left\":");
                Controller(s, b.LeftController);
                s.Append(",\"right\":");
                Controller(s, b.RightController);
                s.Append("},\"hands\":{\"left\":");
                Hand(s, b.LeftHand);
                s.Append(",\"right\":");
                Hand(s, b.RightHand);
                s.Append('}');
            }
            return s.Append('}').ToString();
        }

        static void Controller(StringBuilder s, QuestControllerReading c)
        {
            if (!c.Given || !Finite(c.Position) || !Finite(c.Rotation))
            {
                s.Append("null");
                return;
            }
            s.Append("{\"p\":");
            Vec(s, c.Position);
            s.Append(",\"q\":");
            Quat(s, c.Rotation);
            s.Append(",\"pos\":").Append(Quote(c.Meta ?? Unknown)).Append(",\"unity\":").Append(Quote(c.Unity ?? None)).Append('}');
        }

        static void Hand(StringBuilder s, QuestHandReading h)
        {
            s.Append("{\"tracked\":").Append(h.Tracked ? "true" : "false")
             .Append(",\"confidence\":").Append(h.Confidence == null ? "null" : Quote(h.Confidence))
             .Append(",\"wrist\":");
            JointText(s, h.Tracked ? h.Wrist : default);
            s.Append(",\"palm\":");
            JointText(s, h.Tracked ? h.Palm : default);
            s.Append('}');
        }

        static void JointText(StringBuilder s, QuestJointReading j)
        {
            if (!j.Given || !Finite(j.Position) || !Finite(j.Rotation))
            {
                s.Append("null");
                return;
            }
            s.Append("{\"p\":");
            Vec(s, j.Position);
            s.Append(",\"q\":");
            Quat(s, j.Rotation);
            s.Append(",\"pose\":").Append(Quote(j.Tracked ? Tracked : Inferred)).Append('}');
        }

        static void Vec(StringBuilder s, Vector3 v)
        {
            var c = CultureInfo.InvariantCulture;
            s.Append('[').Append(v.x.ToString("R", c)).Append(',').Append(v.y.ToString("R", c)).Append(',').Append(v.z.ToString("R", c)).Append(']');
        }

        static void Quat(StringBuilder s, Quaternion q)
        {
            var c = CultureInfo.InvariantCulture;
            s.Append('[').Append(q.x.ToString("R", c)).Append(',').Append(q.y.ToString("R", c)).Append(',').Append(q.z.ToString("R", c))
             .Append(',').Append(q.w.ToString("R", c)).Append(']');
        }

        static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);

        static bool Finite(Quaternion q) => float.IsFinite(q.x) && float.IsFinite(q.y) && float.IsFinite(q.z) && float.IsFinite(q.w);

        static string Quote(string s)
        {
            var b = new StringBuilder((s ?? "").Length + 2).Append('"');
            foreach (char ch in s ?? "")
            {
                if (ch == '"' || ch == '\\') b.Append('\\').Append(ch);
                else if (ch < ' ') b.Append(' ');
                else b.Append(ch);
            }
            return b.Append('"').ToString();
        }

        void Send(string message)
        {
            try
            {
                udp ??= new UdpClient(AddressFamily.InterNetwork);
                byte[] data = Encoding.UTF8.GetBytes(message);
                udp.Send(data, data.Length, reader);
                Sent++;
                State = "Sending the Quest's head, controllers and hands to the headset reader.";
            }
            catch (SocketException e)
            {
                State = "Not sent (" + e.SocketErrorCode + "): is the headset reader running?";
                udp?.Dispose();
                udp = null;
            }
            catch (ObjectDisposedException)
            {
                udp = null;
            }
        }
    }

    // One frame's head, controllers and hands from the Quest, in Unity's tracking space and axes
    public struct QuestReadings
    {
        public Vector3 HeadPosition;
        public Quaternion HeadRotation;
        public QuestControllerReading LeftController, RightController;
        public QuestHandReading LeftHand, RightHand;
    }

    // A Quest controller
    public struct QuestControllerReading
    {
        public bool Given;
        public Vector3 Position;
        public Quaternion Rotation;
        public string Meta;
        public string Unity;
        // Unity's own flags as they came
        public bool UnityTracked;
        public int UnityState;
    }

    // A bare hand
    public struct QuestHandReading
    {
        public bool Tracked;
        public string Confidence;
        public QuestJointReading Wrist, Palm;
        public QuestJointReading MiddleTip, ThumbTip;
        public float HighFidelityShare;
    }

    // A hand joint's pose when Given
    public struct QuestJointReading
    {
        public bool Given;
        public Vector3 Position;
        public Quaternion Rotation;
        public bool Tracked;
    }
}
