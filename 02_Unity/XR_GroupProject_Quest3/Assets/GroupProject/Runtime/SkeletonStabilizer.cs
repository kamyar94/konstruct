using UnityEngine;

namespace XRE.GroupProject
{
    // Cleans the Kinect skeleton before angles and avatars use it
    public sealed class SkeletonStabilizer
    {
        public const double HoldSeconds = 1.0;
        public const double LegHoldSeconds = 3.0;
        public const int LengthSamples = 15;
        public const float MaxJump = 0.25f;
        public const int JumpConfirmFrames = 4;

        readonly float[] length = new float[KJ.Count];
        readonly int[] lengthN = new int[KJ.Count];
        readonly Vector3[] offset = new Vector3[KJ.Count];
        readonly bool[] hasOffset = new bool[KJ.Count];
        readonly double[] goodAt = new double[KJ.Count];
        readonly int[] jumpFrames = new int[KJ.Count];
        readonly Vector3[] pending = new Vector3[KJ.Count];
        readonly bool[] bad = new bool[KJ.Count];
        ulong bodyId;
        bool started;

        public void Reset(ulong id)
        {
            bodyId = id;
            started = true;
            System.Array.Clear(length, 0, KJ.Count);
            System.Array.Clear(lengthN, 0, KJ.Count);
            System.Array.Clear(hasOffset, 0, KJ.Count);
            System.Array.Clear(jumpFrames, 0, KJ.Count);
            for (int k = 0; k < KJ.Count; k++) goodAt[k] = double.NegativeInfinity;
        }

        static bool IsLeg(int k) => (k >= KJ.KneeLeft && k <= KJ.FootLeft) || (k >= KJ.KneeRight && k <= KJ.FootRight);

        public void Update(ulong id, Vector3[] P, int[] S, Vector3 up, double now, Vector3[] outP, JointQuality[] outQ)
        {
            if (!started || id != bodyId) Reset(id);
            JointAngles.ImplausibleJoints(P, up, bad);

            for (int k = 0; k < KJ.Count; k++)
            {
                int p = KJ.Parent[k];
                if (p < 0 || !Tracked(S, k) || !Tracked(S, p)) continue;
                float l = (P[k] - P[p]).magnitude;
                if (lengthN[k] < LengthSamples)
                {
                    length[k] = (length[k] * lengthN[k] + l) / (lengthN[k] + 1);
                    lengthN[k]++;
                }
                else if (Mathf.Abs(l - length[k]) < 0.25f * length[k]) length[k] += 0.02f * (l - length[k]);
            }

            foreach (int k in KJ.Order)
            {
                int p = KJ.Parent[k];
                if (p < 0)
                {
                    outP[k] = P[k];
                    outQ[k] = S[k] == 0 ? JointQuality.Lost : S[k] == 2 ? JointQuality.Ok : JointQuality.Inferred;
                    continue;
                }
                bool parentUsable = outQ[p] != JointQuality.Lost;
                Vector3 raw = P[k] - outP[p];
                bool candidate = S[k] != 0 && !bad[k] && parentUsable && Plausible(k, raw) && !Jumped(k, raw);
                if (candidate)
                {
                    outP[k] = P[k];
                    outQ[k] = S[k] == 2 ? JointQuality.Ok : JointQuality.Inferred;
                }
                else if (hasOffset[k] && parentUsable && now - goodAt[k] < (IsLeg(k) ? LegHoldSeconds : HoldSeconds))
                {
                    outP[k] = outP[p] + offset[k];
                    outQ[k] = JointQuality.Held;
                }
                else
                {
                    outP[k] = hasOffset[k] ? outP[p] + offset[k] : P[k];
                    outQ[k] = JointQuality.Lost;
                }
                if (outQ[k] != JointQuality.Lost && lengthN[k] >= LengthSamples)
                {
                    Vector3 d = outP[k] - outP[p];
                    float l = d.magnitude;
                    if (l > 1e-6f) outP[k] = outP[p] + d * (length[k] / l);
                }
                if (outQ[k] == JointQuality.Ok || outQ[k] == JointQuality.Inferred)
                {
                    offset[k] = outP[k] - outP[p];
                    hasOffset[k] = true;
                    goodAt[k] = now;
                }
            }
        }

        bool Tracked(int[] S, int k) => S[k] == 2 && !bad[k];

        // An inferred bone far from its learned length is a bad guess
        bool Plausible(int k, Vector3 raw)
        {
            if (lengthN[k] < LengthSamples) return true;
            float l = raw.magnitude;
            return l > 0.6f * length[k] && l < 1.4f * length[k];
        }

        bool Jumped(int k, Vector3 raw)
        {
            if (!hasOffset[k] || (raw - offset[k]).magnitude <= MaxJump)
            {
                jumpFrames[k] = 0;
                return false;
            }
            jumpFrames[k] = jumpFrames[k] > 0 && (raw - pending[k]).magnitude <= MaxJump * 0.5f ? jumpFrames[k] + 1 : 1;
            pending[k] = raw;
            if (jumpFrames[k] < JumpConfirmFrames) return true;
            jumpFrames[k] = 0;
            return false;
        }
    }
}
