using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // The trainee's body measured from the live body, and a recorded body refitted to it
    public sealed class BodyFit
    {
        public const int Keep = 150, Enough = 20;
        static readonly int[] KeyBones = { KJ.SpineMid, KJ.SpineShoulder, KJ.KneeLeft, KJ.AnkleLeft, KJ.KneeRight, KJ.AnkleRight,
            KJ.ElbowLeft, KJ.WristLeft, KJ.ElbowRight, KJ.WristRight };

        readonly List<float>[] samples = new List<float>[KJ.Count];
        readonly float[] lengths = new float[KJ.Count];
        bool dirty = true;

        public BodyFit()
        {
            for (int k = 0; k < KJ.Count; k++) samples[k] = new List<float>();
        }

        public bool Ready
        {
            get
            {
                foreach (int k in KeyBones) if (samples[k].Count < Enough) return false;
                return true;
            }
        }

        public void Clear()
        {
            foreach (var s in samples) s.Clear();
            dirty = true;
        }

        public void Add(Vector3[] p, int[] states)
        {
            for (int k = 0; k < KJ.Count; k++)
            {
                int parent = KJ.Parent[k];
                if (parent < 0 || states[k] < 2 || states[parent] < 2) continue;
                var s = samples[k];
                s.Add((p[k] - p[parent]).magnitude);
                if (s.Count > Keep) s.RemoveAt(0);
                dirty = true;
            }
        }

        public float[] Lengths
        {
            get
            {
                if (!dirty) return lengths;
                for (int k = 0; k < KJ.Count; k++) lengths[k] = samples[k].Count >= Enough ? Median(samples[k]) : -1f;
                dirty = false;
                return lengths;
            }
        }

        // From the spine base up to the head and down one leg
        public static float Span(float[] lengths)
        {
            float trunk = 0f;
            foreach (int k in new[] { KJ.SpineMid, KJ.SpineShoulder, KJ.Neck, KJ.Head })
            {
                if (lengths[k] <= 0f) return -1f;
                trunk += lengths[k];
            }
            float left = lengths[KJ.KneeLeft] > 0f && lengths[KJ.AnkleLeft] > 0f ? lengths[KJ.KneeLeft] + lengths[KJ.AnkleLeft] : -1f;
            float right = lengths[KJ.KneeRight] > 0f && lengths[KJ.AnkleRight] > 0f ? lengths[KJ.KneeRight] + lengths[KJ.AnkleRight] : -1f;
            float leg = left > 0f && right > 0f ? (left + right) / 2f : Mathf.Max(left, right);
            return leg > 0f ? trunk + leg : -1f;
        }

        // A recording's bone lengths
        public static float[] RecordedLengths(IList<RecordedFrame> frames)
        {
            var fit = new BodyFit();
            foreach (var f in frames) fit.Add(f.Joints, f.States);
            var copy = new float[KJ.Count];
            for (int k = 0; k < KJ.Count; k++) copy[k] = fit.samples[k].Count > 0 ? Median(fit.samples[k]) : -1f;
            return copy;
        }

        // A recorded body refitted to other lengths
        public static void Retarget(Vector3[] source, Vector4 floor, float[] from, float[] to, Vector3[] result)
        {
            var ratios = new List<float>();
            for (int k = 0; k < KJ.Count; k++)
                if (from[k] > 0.01f && to[k] > 0.01f) ratios.Add(to[k] / from[k]);
            float ratio = ratios.Count > 0 ? Median(ratios) : 1f;
            result[KJ.SpineBase] = source[KJ.SpineBase];
            foreach (int k in KJ.Order)
            {
                int parent = KJ.Parent[k];
                if (parent < 0) continue;
                Vector3 bone = source[k] - source[parent];
                float length = to[k] > 0.01f ? to[k] : bone.magnitude * ratio;
                result[k] = result[parent] + (bone.sqrMagnitude > 1e-8f ? bone.normalized * length : Vector3.zero);
            }
            var ground = new Ground(floor, source);
            float Lowest(Vector3[] p) => Mathf.Min(Mathf.Min(ground.Height(p[KJ.FootLeft]), ground.Height(p[KJ.FootRight])),
                Mathf.Min(ground.Height(p[KJ.AnkleLeft]), ground.Height(p[KJ.AnkleRight])));
            Vector3 lift = ground.Up * (Lowest(source) - Lowest(result));
            for (int k = 0; k < KJ.Count; k++) result[k] += lift;
        }

        static float Median(List<float> values)
        {
            var sorted = new List<float>(values);
            sorted.Sort();
            int n = sorted.Count;
            return n == 0 ? -1f : n % 2 == 1 ? sorted[n / 2] : (sorted[n / 2 - 1] + sorted[n / 2]) / 2f;
        }
    }
}
