using UnityEngine;

namespace XRE.GroupProject.Quest3
{
    // The One Euro filter for a 3D value
    public sealed class OneEuro
    {
        public float MinCutoff, Beta, DerivativeCutoff;
        Vector3 value, rate;
        bool started;

        public OneEuro(float minCutoff = 1f, float beta = 1.5f, float derivativeCutoff = 1f)
        {
            MinCutoff = minCutoff;
            Beta = beta;
            DerivativeCutoff = derivativeCutoff;
        }

        static float Alpha(float cutoff, float dt)
        {
            float tau = 1f / (2f * Mathf.PI * Mathf.Max(1e-4f, cutoff));
            return 1f / (1f + tau / Mathf.Max(1e-5f, dt));
        }

        public Vector3 Next(Vector3 x, float dt)
        {
            if (!started || dt <= 0f)
            {
                started = true;
                value = x;
                rate = Vector3.zero;
                return x;
            }
            Vector3 dx = (x - value) / dt;
            rate = Vector3.Lerp(rate, dx, Alpha(DerivativeCutoff, dt));
            float cutoff = MinCutoff + Beta * rate.magnitude;
            value = Vector3.Lerp(value, x, Alpha(cutoff, dt));
            return value;
        }

        public void Reset() => started = false;
    }
}
