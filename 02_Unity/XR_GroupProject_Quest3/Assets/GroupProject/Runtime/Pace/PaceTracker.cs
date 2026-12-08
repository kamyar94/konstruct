using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // How far through a recorded movement the trainee is, from their posture
    public sealed class PaceTracker
    {
        public const float Forget = 0.85f;
        public const float HoldCost = 0.03f;
        public const float RushCost = 0.06f;
        public const float AheadSeconds = 2.5f;
        public const float BehindSeconds = 0.4f;
        public const float MaxSpeed = 3f;
        public const float SmoothSeconds = 0.15f;

        readonly List<float[]> reference = new List<float[]>();
        readonly List<bool[]> referenceValid = new List<bool[]>();
        readonly float fps;
        float[] cost, next;
        int lo, hi;
        bool started;

        public float Index { get; private set; }
        public int Reached { get; private set; }
        public int Frames => reference.Count;
        public float Progress => reference.Count > 1 ? Mathf.Clamp01(Index / (reference.Count - 1)) : 0f;
        public bool Finished => reference.Count > 0 && Reached >= reference.Count - 1;
        public float Distance { get; private set; } = -1f;

        public PaceTracker(IList<RecordedFrame> frames, float fps = 30f)
        {
            this.fps = Mathf.Max(1f, fps);
            foreach (var f in frames)
            {
                var x = new float[PoseFeatures.Count];
                var v = new bool[PoseFeatures.Count];
                PoseFeatures.Compute(f.Joints, f.States, f.Floor, x, v);
                reference.Add(x);
                referenceValid.Add(v);
            }
            cost = new float[reference.Count];
            next = new float[reference.Count];
            Reset();
        }

        public void Reset()
        {
            Index = 0f;
            Reached = 0;
            started = false;
            Distance = -1f;
            for (int k = 0; k < cost.Length; k++) cost[k] = next[k] = float.PositiveInfinity;
        }

        public float Update(float[] x, bool[] valid, float dt)
        {
            int n = reference.Count;
            if (n == 0) return 0f;
            int ahead = Mathf.CeilToInt(AheadSeconds * fps), behind = Mathf.CeilToInt(BehindSeconds * fps);
            int newLo = Mathf.Max(0, Reached - behind), newHi = Mathf.Min(n - 1, Reached + ahead);
            for (int k = newLo; k <= newHi; k++)
            {
                float d = PoseFeatures.Distance(x, valid, reference[k], referenceValid[k]);
                if (d < 0f) d = 0.5f;   // too few joints seen to compare
                float best;
                if (!started) best = k * RushCost;
                else
                {
                    float hold = k >= lo && k <= hi ? Forget * (cost[k] + HoldCost) : float.PositiveInfinity;
                    float together = k - 1 >= lo && k - 1 <= hi ? Forget * cost[k - 1] : float.PositiveInfinity;
                    float rush = k > newLo ? next[k - 1] + RushCost : float.PositiveInfinity;
                    best = Mathf.Min(hold, Mathf.Min(together, rush));
                    if (float.IsPositiveInfinity(best)) best = (k - Reached) * RushCost;
                }
                next[k] = d + best;
            }
            started = true;
            for (int k = lo; k <= hi; k++) if (k < newLo || k > newHi) cost[k] = float.PositiveInfinity;
            int arg = newLo;
            for (int k = newLo; k <= newHi; k++)
            {
                cost[k] = next[k];
                if (next[k] < next[arg]) arg = k;
            }
            lo = newLo;
            hi = newHi;
            Distance = PoseFeatures.Distance(x, valid, reference[arg], referenceValid[arg]);
            if (arg > Reached) Reached = arg;
            float step = Mathf.Max(0f, Reached - Index);
            float k2 = 1f - Mathf.Exp(-Mathf.Max(dt, 0.001f) / SmoothSeconds);
            Index += Mathf.Min(step * k2 + (step > 0f ? 0.001f : 0f), MaxSpeed * fps * Mathf.Max(dt, 0.001f));
            Index = Mathf.Min(Index, Reached);
            return Progress;
        }
    }
}
