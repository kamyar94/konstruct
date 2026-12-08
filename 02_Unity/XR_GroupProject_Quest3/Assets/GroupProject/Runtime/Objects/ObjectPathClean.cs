using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace XRE.GroupProject
{
    // A recorded object's path cleaned when the recording is kept, so playback shows it moving as it really did
    public static class ObjectPathClean
    {
        public const float JumpMetres = 0.15f, GapSeconds = 0.5f;

        public struct Summary
        {
            public int Jumps, Filled, Carried, Lost;
            public override string ToString() => $"{Jumps} jumps put back, {Filled} readings filled, {Carried} carried, {Lost} marked lost";
            public bool Any => Jumps + Filled + Carried + Lost > 0;
        }

        public static Summary Clean(List<ObjectTrackFrame> frames)
        {
            var sum = new Summary();
            if (frames == null || frames.Count < 2) return sum;
            foreach (var group in frames.Where(f => f != null).GroupBy(f => f.id))
            {
                var path = group.OrderBy(f => f.t).ToList();
                RemoveJumps(path, ref sum);
                FillGaps(path, ref sum);
            }
            return sum;
        }

        static bool Seen(ObjectTrackFrame f) => f.state == 1;

        static void RemoveJumps(List<ObjectTrackFrame> path, ref Summary sum)
        {
            for (int i = 1; i + 1 < path.Count; i++)
            {
                ObjectTrackFrame a = path[i - 1], f = path[i], b = path[i + 1];
                if (!Seen(a) || !Seen(f) || !Seen(b)) continue;
                if ((f.p - a.p).magnitude <= JumpMetres || (f.p - b.p).magnitude <= JumpMetres || (b.p - a.p).magnitude > JumpMetres) continue;
                float share = b.t > a.t ? Mathf.Clamp01((f.t - a.t) / (b.t - a.t)) : 0.5f;
                f.p = Vector3.Lerp(a.p, b.p, share);
                f.q = Quaternion.Slerp(a.q, b.q, share);
                sum.Jumps++;
            }
        }

        static void FillGaps(List<ObjectTrackFrame> path, ref Summary sum)
        {
            int i = 0;
            while (i < path.Count)
            {
                if (Seen(path[i])) { i++; continue; }
                int start = i;
                while (i < path.Count && !Seen(path[i])) i++;
                int before = start - 1, after = i;            // the readings on either side
                if (before < 0) continue;                     // not seen yet
                var a = path[before];
                if (after < path.Count)
                {
                    var b = path[after];
                    if (a.hands && b.hands)
                    {
                        for (int k = start; k < after; k++) Carry(path[k], a, b);
                        sum.Carried += after - start;
                        continue;
                    }
                    if (b.t - a.t <= GapSeconds + 1e-4f)
                    {
                        Vector3 va = Speed(path, before, -1), vb = Speed(path, after, +1);
                        for (int k = start; k < after; k++) Fill(path[k], a, b, va, vb);
                        sum.Filled += after - start;
                        continue;
                    }
                }
                for (int k = start; k < after; k++)
                {
                    var f = path[k];
                    if (f.state == 2 && f.p == a.p) continue;
                    f.state = 2;
                    f.p = a.p;
                    f.q = a.q;
                    sum.Lost++;
                }
            }
        }

        // The speed at a reading, from the seen reading beside it on one side
        static Vector3 Speed(List<ObjectTrackFrame> path, int at, int side)
        {
            int j = at + side;
            if (j < 0 || j >= path.Count || !Seen(path[j])) return Vector3.zero;
            float dt = Mathf.Abs(path[at].t - path[j].t);
            return dt > 1e-4f ? (path[at].p - path[j].p) * (side < 0 ? 1f : -1f) / dt : Vector3.zero;
        }

        // A smooth fill between two readings
        static void Fill(ObjectTrackFrame f, ObjectTrackFrame a, ObjectTrackFrame b, Vector3 va, Vector3 vb)
        {
            float span = Mathf.Max(1e-4f, b.t - a.t), s = Mathf.Clamp01((f.t - a.t) / span);
            float s2 = s * s, s3 = s2 * s;
            float h00 = 2f * s3 - 3f * s2 + 1f, h10 = s3 - 2f * s2 + s, h01 = -2f * s3 + 3f * s2, h11 = s3 - s2;
            f.p = h00 * a.p + h10 * span * va + h01 * b.p + h11 * span * vb;
            f.q = Quaternion.Slerp(a.q, b.q, s * s * (3f - 2f * s));
            f.state = 1;
        }

        // Carried in both hands
        static void Carry(ObjectTrackFrame f, ObjectTrackFrame a, ObjectTrackFrame b)
        {
            float span = Mathf.Max(1e-4f, b.t - a.t), s = Mathf.Clamp01((f.t - a.t) / span);
            f.hands = true;
            f.hand = ObjectHolds.Both;
            f.handP = Vector3.Lerp(a.handP, b.handP, s);
            f.handQ = Quaternion.Slerp(a.handQ, b.handQ, s);
            Vector3 midA = (a.left + a.right) / 2f, midB = (b.left + b.right) / 2f, mid = (f.left + f.right) / 2f;
            Vector3 offset = Vector3.Lerp(a.p - midA, b.p - midB, s);
            bool handsKnown = (f.left - f.right).sqrMagnitude > 1e-8f;
            f.p = handsKnown ? mid + offset : Vector3.Lerp(a.p, b.p, s);
            f.q = Quaternion.Slerp(a.q, b.q, s);
            f.state = 1;
        }
    }
}
