using UnityEngine;

namespace XRE.GroupProject
{
    // Posture features independent of position, facing and height, for comparing postures
    public static class PoseFeatures
    {
        public const int Count = 12;
        public const int Trunk = 0, ThighLeft = 1, ThighRight = 2, KneeLeft = 3, KneeRight = 4, ArmLeft = 5, ArmRight = 6,
            ElbowLeft = 7, ElbowRight = 8, Pelvis = 9, HandLeft = 10, HandRight = 11;

        public static readonly float[] Weights = { 2.0f, 1.5f, 1.5f, 1.5f, 1.5f, 0.6f, 0.6f, 0.4f, 0.4f, 1.5f, 0.8f, 0.8f };

        // Fills into and valid from Kinect-space joints, their states and the floor plane
        public static int Compute(Vector3[] p, int[] states, Vector4 floor, float[] into, bool[] valid)
        {
            for (int i = 0; i < Count; i++) { into[i] = 0f; valid[i] = false; }
            if (p == null || states == null) return 0;
            var ground = new Ground(floor, p);
            Vector3 up = ground.Up;
            bool Seen(int k) => states[k] > 0;
            int n = 0;
            void Set(int i, float v) { into[i] = v; valid[i] = true; n++; }

            if (Seen(KJ.SpineBase) && Seen(KJ.SpineShoulder))
                Set(Trunk, Vector3.Angle(p[KJ.SpineShoulder] - p[KJ.SpineBase], up) / 90f);
            for (int side = 0; side < 2; side++)
            {
                int hip = side == 0 ? KJ.HipLeft : KJ.HipRight, knee = hip + 1, ankle = hip + 2;
                int shoulder = side == 0 ? KJ.ShoulderLeft : KJ.ShoulderRight, elbow = shoulder + 1, wrist = shoulder + 2;
                if (Seen(hip) && Seen(knee)) Set(side == 0 ? ThighLeft : ThighRight, Vector3.Angle(p[knee] - p[hip], -up) / 90f);
                if (Seen(hip) && Seen(knee) && Seen(ankle))
                    Set(side == 0 ? KneeLeft : KneeRight, (180f - Vector3.Angle(p[hip] - p[knee], p[ankle] - p[knee])) / 90f);
                if (Seen(shoulder) && Seen(elbow)) Set(side == 0 ? ArmLeft : ArmRight, Vector3.Angle(p[elbow] - p[shoulder], -up) / 90f);
                if (Seen(shoulder) && Seen(elbow) && Seen(wrist))
                    Set(side == 0 ? ElbowLeft : ElbowRight, (180f - Vector3.Angle(p[shoulder] - p[elbow], p[wrist] - p[elbow])) / 90f);
            }
            float leg = 0f;
            for (int side = 0; side < 2 && leg <= 0f; side++)
            {
                int hip = side == 0 ? KJ.HipLeft : KJ.HipRight;
                if (Seen(hip) && Seen(hip + 1) && Seen(hip + 2)) leg = (p[hip] - p[hip + 1]).magnitude + (p[hip + 1] - p[hip + 2]).magnitude;
            }
            if (leg > 0.3f && Seen(KJ.SpineBase) && floor.sqrMagnitude > 0f) Set(Pelvis, ground.Height(p[KJ.SpineBase]) / leg);
            float trunk = Seen(KJ.SpineBase) && Seen(KJ.SpineShoulder) ? (p[KJ.SpineShoulder] - p[KJ.SpineBase]).magnitude : 0f;
            if (trunk > 0.2f)
                for (int side = 0; side < 2; side++)
                {
                    int hand = side == 0 ? KJ.HandLeft : KJ.HandRight;
                    if (Seen(hand)) Set(side == 0 ? HandLeft : HandRight, Vector3.Dot(p[hand] - p[KJ.SpineBase], up) / trunk);
                }
            return n;
        }

        // Weighted distance between two postures over the features both have
        public static float Distance(float[] a, bool[] va, float[] b, bool[] vb)
        {
            float sum = 0f, weights = 0f;
            int shared = 0;
            for (int i = 0; i < Count; i++)
            {
                if (!va[i] || !vb[i]) continue;
                float d = a[i] - b[i];
                sum += Weights[i] * d * d;
                weights += Weights[i];
                shared++;
            }
            return shared < 3 || weights <= 0f ? -1f : Mathf.Sqrt(sum / weights);
        }
    }
}
