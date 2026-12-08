using UnityEngine;

namespace XRE.GroupProject
{
    // A one-euro filter for a point in space
    public sealed class OneEuroPoint
    {
        public float MinCutoff, Beta, DerivativeCutoff;
        Vector3 value, speed;
        double lastT = double.NaN;

        public OneEuroPoint(float minCutoffHz, float beta, float derivativeCutoffHz)
        {
            MinCutoff = minCutoffHz;
            Beta = beta;
            DerivativeCutoff = derivativeCutoffHz;
        }

        public bool Started => !double.IsNaN(lastT);
        public Vector3 Value => value;

        public void Reset() => lastT = double.NaN;

        static float Alpha(float cutoffHz, float dt)
        {
            float tau = 1f / (2f * Mathf.PI * Mathf.Max(1e-4f, cutoffHz));
            return 1f / (1f + tau / dt);
        }

        public Vector3 Next(Vector3 x, double t)
        {
            if (double.IsNaN(lastT))
            {
                lastT = t;
                value = x;
                speed = Vector3.zero;
                return value;
            }
            float dt = (float)(t - lastT);
            if (dt <= 1e-5f) return value;
            if (dt > 0.5f)
            {
                lastT = t;
                value = x;
                speed = Vector3.zero;
                return value;
            }
            lastT = t;
            Vector3 rawSpeed = (x - value) / dt;
            speed = Vector3.Lerp(speed, rawSpeed, Alpha(DerivativeCutoff, dt));
            float cutoff = MinCutoff + Beta * speed.magnitude;
            value = Vector3.Lerp(value, x, Alpha(cutoff, dt));
            return value;
        }
    }
}
