using System;
using UnityEngine;
using Kinect = Windows.Kinect;

namespace XRE.GroupProject
{
    public interface IBodySource : IDisposable
    {
        bool IsSynthetic { get; }
        string Status { get; }
        float FramesPerSecond { get; }

        bool Poll(BodySample sample, double now);
    }

    // Reads body frames through the Kinect for Windows SDK 2.0 Unity wrapper
    public sealed class KinectBodySource : IBodySource
    {
        Kinect.KinectSensor sensor;
        Kinect.BodyFrameSource source;
        Kinect.BodyFrameReader reader;
        Kinect.Body[] bodies;
        string status = "Kinect not started";
        int framesThisSecond;
        double secondStart;
        float fps;
        bool failed, disposed;
        double openedAt = double.NaN;

        // The sources not yet disposed
        static readonly System.Collections.Generic.List<KinectBodySource> open = new System.Collections.Generic.List<KinectBodySource>();
        static bool hooked;

        public bool IsSynthetic => false;
        public string Status => status;
        public float FramesPerSecond => fps;

        public static int OpenCount { get { lock (open) return open.Count; } }

        public static bool SensorAllowed => !Application.isBatchMode;

        public KinectBodySource()
        {
            Hook();
            lock (open) open.Add(this);
            if (!SensorAllowed)
            {
                Fail("Kinect not opened in a batch run");
                return;
            }
            try
            {
                sensor = Kinect.KinectSensor.GetDefault();
                if (sensor == null)
                {
                    Fail("No Kinect sensor found");
                    return;
                }
                source = sensor.BodyFrameSource;
                reader = source.OpenReader();
                if (!sensor.IsOpen) sensor.Open();
                status = "Starting the Kinect...";
            }
            catch (Exception e)
            {
                Fail("Kinect wrapper could not start (" + e.GetType().Name + ")");
            }
        }

        void Fail(string why)
        {
            status = why;
            failed = true;
        }

        public bool Poll(BodySample sample, double now)
        {
            if (failed || reader == null) return false;
            if (double.IsNaN(openedAt))
            {
                openedAt = now;
                secondStart = now;
            }
            bool got = false;
            try
            {
                using (Kinect.BodyFrame frame = reader.AcquireLatestFrame())
                {
                    if (frame != null)
                    {
                        if (bodies == null) bodies = new Kinect.Body[source.BodyCount];
                        frame.GetAndRefreshBodyData(bodies);
                        Kinect.Vector4 fp = frame.FloorClipPlane;
                        sample.Floor = new Vector4(fp.X, fp.Y, fp.Z, fp.W);
                        Fill(sample);
                        framesThisSecond++;
                        got = true;
                    }
                }
            }
            catch (Exception e)
            {
                Fail("Kinect read failed (" + e.GetType().Name + ")");
                return false;
            }
            if (now - secondStart >= 1.0)
            {
                fps = (float)(framesThisSecond / (now - secondStart));
                framesThisSecond = 0;
                secondStart = now;
                status = sensor.IsAvailable ? (fps > 0f ? "Kinect streaming" : "Kinect connected, waiting for frames")
                    : now - openedAt < 8.0 ? "Starting the Kinect..."
                    : "Kinect not available. Check the adapter power, the USB 3 port and Kinect Runtime 2.2.";
            }
            return got;
        }

        void Fill(BodySample sample)
        {
            var ids = new System.Collections.Generic.List<ulong>();
            var places = new System.Collections.Generic.List<Vector3>();
            foreach (Kinect.Body b in bodies)
            {
                if (b == null || !b.IsTracked) continue;
                var p = b.Joints[Kinect.JointType.SpineBase].Position;
                ids.Add(b.TrackingId);
                places.Add(new Vector3(p.X, p.Y, p.Z));
            }
            int pick = PickBody(ids, places, followed, PerformerSpot);
            sample.HasBody = pick >= 0;
            if (pick < 0) return;
            followed = ids[pick];
            Kinect.Body chosen = null;
            foreach (Kinect.Body b in bodies) if (b != null && b.IsTracked && b.TrackingId == followed) chosen = b;
            sample.BodyId = chosen.TrackingId;
            sample.Age = Latency;
            var joints = chosen.Joints;
            for (int k = 0; k < KJ.Count; k++)
            {
                Kinect.Joint j = joints[(Kinect.JointType)k];
                sample.Positions[k] = new Vector3(j.Position.X, j.Position.Y, j.Position.Z);
                sample.States[k] = (int)j.TrackingState;
            }
        }

        public const float Latency = 0.07f;

        // Where the performer stands, in Kinect space
        public static Vector3 PerformerSpot = StandSpot.InKinect;
        ulong followed;

        // Index of the body to use
        public static int PickBody(System.Collections.Generic.IList<ulong> ids, System.Collections.Generic.IList<Vector3> spineBases, ulong followed, Vector3 spot)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < ids.Count; i++)
            {
                if (followed != 0 && ids[i] == followed) return i;
                float d = new Vector2(spineBases[i].x - spot.x, spineBases[i].z - spot.z).magnitude;
                if (d < bestDistance) { bestDistance = d; best = i; }
            }
            return best;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            bool last;
            lock (open)
            {
                open.Remove(this);
                last = open.Count == 0;
            }
            try
            {
                if (reader != null) reader.Dispose();
                if (bodies != null) foreach (var b in bodies) b?.Release();
                if (sensor != null && sensor.IsOpen) sensor.Close();
                if (last)
                {
                    source?.Release();
                    sensor?.Release();
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] The Kinect was not let go of cleanly (" + e.GetType().Name + ").");
            }
            reader = null;
            bodies = null;
            source = null;
            sensor = null;
        }

        static void Hook()
        {
            if (hooked) return;
            hooked = true;
            Application.quitting += CloseAll;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.quitting += CloseAll;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += CloseAll;
#endif
        }

        public static void CloseAll()
        {
            KinectBodySource[] all;
            lock (open) all = open.ToArray();
            foreach (var s in all) s.Dispose();
        }
    }

    // The reference lift
    public sealed class DemoBodySource : IBodySource
    {
        public const float CycleSeconds = 8f;
        // Shapes of the lift
        public const float KneeDeep = 120f, ShankDeep = 28f, TrunkStand = 8f, TrunkDeep = 50f, NeckStand = 8f, NeckDeep = 14f;
        // Body lengths in metres, the demonstrator avatar's own
        public const float Shank = 0.38f, Thigh = 0.41f, Spine = 0.50f, UpperArm = 0.25f, Forearm = 0.235f, Hand = 0.07f, HipHalf = 0.12f, ShoulderHalf = 0.21f;
        const float FloorY = -0.85f, StandZ = 2.3f, AnkleHeight = 0.08f;

        // The script, as fractions of the cycle
        const float StandEnd = 0.03f, DownEnd = 0.21f, GripEnd = 0.29f, UpEnd = 0.47f, HoldEnd = 0.53f, Down2End = 0.71f, SetEnd = 0.79f, Up2End = 0.97f;
        public const float DeepAt = (DownEnd + GripEnd) / 2f * CycleSeconds;            // at the bottom, gripping
        public const float HalfwayDownAt = (StandEnd + DownEnd) / 2f * CycleSeconds;    // half way down, empty handed
        public const float CarryingAt = (UpEnd + HoldEnd) / 2f * CycleSeconds;          // standing, carrying
        public const float SetDownAt = (Down2End + SetEnd) / 2f * CycleSeconds;         // at the bottom, setting down

        double lastFrame = double.NegativeInfinity;

        public bool IsSynthetic => true;
        public string Status => "Synthetic lifting motion (demo data)";
        public float FramesPerSecond => 30f;

        public bool Poll(BodySample sample, double now)
        {
            if (now - lastFrame < 1.0 / 30.0) return false;
            lastFrame = now;
            Pose((float)(now % CycleSeconds), sample);
            return true;
        }

        // One cycle of the motion as recorded frames, 30 a second
        public static System.Collections.Generic.List<RecordedFrame> Cycle(float fps = 30f)
        {
            var frames = new System.Collections.Generic.List<RecordedFrame>();
            var s = new BodySample();
            int n = Mathf.RoundToInt(CycleSeconds * fps);
            for (int i = 0; i <= n; i++)
            {
                float t = i / fps;
                Pose(t, s);
                frames.Add(RecordedFrame.From(s, t));
            }
            return frames;
        }

        // Where the lift is at a time
        public static (float depth, bool carrying) Script(float t)
        {
            float k = Mathf.Repeat(t, CycleSeconds) / CycleSeconds;
            float depth =
                k < StandEnd ? 0f :
                k < DownEnd ? Ease(StandEnd, DownEnd, k) :
                k < GripEnd ? 1f :
                k < UpEnd ? 1f - Ease(GripEnd, UpEnd, k) :
                k < HoldEnd ? 0f :
                k < Down2End ? Ease(HoldEnd, Down2End, k) :
                k < SetEnd ? 1f :
                k < Up2End ? 1f - Ease(SetEnd, Up2End, k) : 0f;
            bool carrying = k >= (DownEnd + GripEnd) / 2f && k < (Down2End + SetEnd) / 2f;
            return (depth, carrying);
        }

        static float Ease(float a, float b, float x)
        {
            float u = Mathf.Clamp01((x - a) / (b - a));
            return u * u * (3f - 2f * u);
        }

        public static void Pose(float t, BodySample sample)
        {
            var (depth, carrying) = Script(t);
            Vector3 up = Vector3.up, right = Vector3.right, fwd = new Vector3(0, 0, -1);
            Vector3[] P = sample.Positions;
            int[] S = sample.States;
            for (int i = 0; i < KJ.Count; i++) S[i] = 2;

            float knee = KneeDeep * depth, phiS = ShankDeep * depth, phiT = knee - phiS;
            for (int side = 0; side < 2; side++)
            {
                float sx = side == 0 ? -1f : 1f;
                int hip = side == 0 ? KJ.HipLeft : KJ.HipRight;
                var ankle = new Vector3(HipHalf * sx, FloorY + AnkleHeight, StandZ);
                Vector3 kneeP = ankle + up * (Shank * Cos(phiS)) + fwd * (Shank * Sin(phiS));
                Vector3 hipP = kneeP + up * (Thigh * Cos(phiT)) - fwd * (Thigh * Sin(phiT));
                P[hip] = hipP;
                P[hip + 1] = kneeP;
                P[hip + 2] = ankle;
                P[hip + 3] = ankle + fwd * 0.13f - up * 0.05f;
            }

            float trunk = Mathf.Lerp(TrunkStand, TrunkDeep, depth);
            Vector3 ut = up * Cos(trunk) + fwd * Sin(trunk), ft = fwd * Cos(trunk) - up * Sin(trunk), rt = right;
            P[KJ.SpineBase] = (P[KJ.HipLeft] + P[KJ.HipRight]) * 0.5f + up * 0.04f;
            P[KJ.SpineMid] = P[KJ.SpineBase] + ut * (Spine * 0.52f);
            P[KJ.SpineShoulder] = P[KJ.SpineBase] + ut * Spine;
            float neck = Mathf.Lerp(NeckStand, NeckDeep, depth);
            Vector3 nd = ut * Cos(neck) + ft * Sin(neck);
            P[KJ.Neck] = P[KJ.SpineShoulder] + nd * 0.07f;
            P[KJ.Head] = P[KJ.Neck] + nd * 0.13f;

            for (int side = 0; side < 2; side++)
            {
                float sx = side == 0 ? -1f : 1f;
                int sh = side == 0 ? KJ.ShoulderLeft : KJ.ShoulderRight;
                Vector3 shoulder = P[KJ.SpineShoulder] + rt * (ShoulderHalf * sx) - ut * 0.03f;
                Vector3 hold = HoldInKinect(side);
                Vector3 hang = shoulder - up * 0.62f + rt * (0.05f * sx) + fwd * 0.03f;
                Vector3 carry = shoulder - up * 0.40f + fwd * 0.20f + rt * ((DemoBoxCarry.HalfWidth + DemoBoxCarry.PalmOffset - ShoulderHalf) * sx);
                Vector3 target = carrying ? Vector3.Lerp(carry, hold, Ease(0f, 1f, depth)) : Vector3.Lerp(hang, hold, Ease(0.35f, 1f, depth));
                Vector3 pole = rt * (0.6f * sx) - fwd * 0.5f;
                Vector3 elbowP = Reach(shoulder, target, UpperArm, Forearm + Hand, pole, out Vector3 palm);
                Vector3 fore = (palm - elbowP).normalized;
                P[sh] = shoulder;
                P[sh + 1] = elbowP;
                P[sh + 2] = elbowP + fore * Forearm;
                P[sh + 3] = palm;
                P[side == 0 ? KJ.HandTipLeft : KJ.HandTipRight] = palm + fore * 0.06f;
                P[side == 0 ? KJ.ThumbLeft : KJ.ThumbRight] = palm + fore * 0.02f + fwd * 0.03f;
            }

            if (depth > 0.75f) S[KJ.AnkleLeft] = S[KJ.FootLeft] = S[KJ.AnkleRight] = S[KJ.FootRight] = 1;
            if (depth > 0.9f) S[KJ.HandLeft] = S[KJ.HandRight] = S[KJ.HandTipLeft] = S[KJ.ThumbLeft] = S[KJ.HandTipRight] = S[KJ.ThumbRight] = 1;

            sample.Floor = new Vector4(0f, 1f, 0f, -FloorY);
            sample.BodyId = 1;
            sample.HasBody = true;
        }

        // Where a palm goes on the carton resting in front of the feet, in Kinect space
        public static Vector3 HoldInKinect(int side)
        {
            var g = DemoBoxCarry.Holds[side];
            Vector3 q = g.Point + g.Normal * DemoBoxCarry.PalmOffset;
            return new Vector3(-q.x, FloorY + q.y, StandZ - TrainingRoomLayout.DemoBoxAhead + q.z);
        }

        public static Vector3 Reach(Vector3 root, Vector3 target, float a, float b, Vector3 pole, out Vector3 end)
        {
            Vector3 d = target - root;
            float dist = d.magnitude;
            Vector3 dir = dist > 1e-5f ? d / dist : Vector3.down;
            float r = Mathf.Clamp(dist, Mathf.Abs(a - b) + 0.01f, a + b - 0.002f);
            end = root + dir * r;
            float cosA = Mathf.Clamp((a * a + r * r - b * b) / (2f * a * r), -1f, 1f);
            Vector3 side = Vector3.ProjectOnPlane(pole, dir);
            if (side.sqrMagnitude < 1e-8f) side = Vector3.ProjectOnPlane(Vector3.back, dir);
            return root + dir * (a * cosA) + side.normalized * (a * Mathf.Sqrt(1f - cosA * cosA));
        }

        static float Cos(float deg) => Mathf.Cos(deg * Mathf.Deg2Rad);
        static float Sin(float deg) => Mathf.Sin(deg * Mathf.Deg2Rad);

        public void Dispose() { }
    }
}
