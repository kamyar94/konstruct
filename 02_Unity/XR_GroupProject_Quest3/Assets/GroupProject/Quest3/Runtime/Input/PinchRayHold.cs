using UnityEngine;

namespace XRE.GroupProject.Quest3
{
    // Locks a hand's target through a pinch
    public sealed class PinchRayHold
    {
        public const float LookbackSeconds = 0.12f, KeepSeconds = 0.4f, DragMetres = 0.06f;
        const int Size = 64;

        readonly float[] times = new float[Size];
        readonly Vector3[] froms = new Vector3[Size], dirs = new Vector3[Size];
        int next, count;
        bool held, freed;
        Vector3 heldFrom, heldDir, heldPalm;

        public bool Held => held && !freed;

        public void Next(float time, ref Vector3 from, ref Vector3 dir, Vector3 palm, bool closing)
        {
            times[next] = time;
            froms[next] = from;
            dirs[next] = dir;
            next = (next + 1) % Size;
            if (count < Size) count++;
            if (!closing)
            {
                held = freed = false;
                return;
            }
            if (!held)
            {
                held = true;
                freed = false;
                Before(time - LookbackSeconds, out heldFrom, out heldDir);
                heldPalm = palm;
            }
            if (!freed && Vector3.Distance(palm, heldPalm) > DragMetres) freed = true;     // a drag
            if (freed) return;
            from = heldFrom;
            dir = heldDir;
        }

        void Before(float time, out Vector3 from, out Vector3 dir)
        {
            int best = -1;
            for (int k = 1; k <= count; k++)
            {
                int i = (next - k + Size) % Size;
                best = i;
                if (times[i] <= time) break;
            }
            from = best >= 0 ? froms[best] : Vector3.zero;
            dir = best >= 0 ? dirs[best] : Vector3.forward;
        }

        public void Reset()
        {
            count = 0;
            held = freed = false;
        }

        // A pinch forming
        public static bool Closing(bool runtimePinch, float strength, float tipGap) =>
            runtimePinch || strength > 0.25f || tipGap >= 0f && tipGap < 0.04f;
    }
}
