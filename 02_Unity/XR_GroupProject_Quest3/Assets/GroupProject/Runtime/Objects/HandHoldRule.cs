using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // One grab, hold and release rule for real and virtual objects, with hand smoothing
    public sealed class HandHoldRule
    {
        public const float DefaultShare = 0.20f, DefaultOutsideSeconds = 0.4f;
        public const float GrabSeconds = 0.3f, LostSeconds = 0.5f;
        public float Share { get; set; } = DefaultShare;
        public float OutsideSeconds { get; set; } = DefaultOutsideSeconds;
        public const float MinCutoffHz = 4f, BetaPerMs = 0.5f, DerivativeCutoffHz = 1f;

        public enum Phase { Free, Grabbing, Held }

        public struct Hand
        {
            public bool Seen;
            public Vector3 P;
            public Hand(Vector3 p) { Seen = true; P = p; }
            public static readonly Hand Lost = default;
        }

        // A grab point in the object's frame
        public struct Point
        {
            public Vector3 P, N;
            public Point(Vector3 p, Vector3 n) { P = p; N = n; }
        }

        public Phase Now { get; private set; } = Phase.Free;
        // Which hands grip and at which grab points
        public int LeftAt { get; private set; } = -1;
        public int RightAt { get; private set; } = -1;
        public int Hands => (LeftAt >= 0 ? 1 : 0) + (RightAt >= 0 ? 1 : 0);
        public float S { get; private set; }
        public float T => Share * S;
        public float GripDistance { get; private set; }
        // Why it last let go
        public string LetGoBecause { get; private set; } = "";

        double since = double.NaN, outsideSince = double.NaN, lostSince = double.NaN;
        readonly HandJumps jumps = new HandJumps();
        Vector3 lastLeft, lastRight;
        bool hasLast;
        public HandJumps Jumps => jumps;
        Vector3 leftLocal, rightLocal, oneOffset;
        Quaternion oneTurn;
        Pose inFrame;

        // The size that matters for a grip
        public static float SizeTwo(Point a, Point b) => (a.P - b.P).magnitude;
        public static float SizeOne(Point g, Vector3 size)
        {
            Vector3 n = g.N.sqrMagnitude > 1e-8f ? g.N.normalized : Vector3.right;
            return Mathf.Abs(n.x) * size.x + Mathf.Abs(n.y) * size.y + Mathf.Abs(n.z) * size.z;
        }

        // An object's S as its grab points give it
        public static float SizeOf(IList<Point> grabs, Vector3 size)
        {
            if (grabs == null || grabs.Count == 0) return 0f;
            return grabs.Count >= 2 ? SizeTwo(grabs[0], grabs[1]) : SizeOne(grabs[0], size);
        }

        static Pose Mul(Pose a, Pose b) => new Pose(a.position + a.rotation * b.position, a.rotation * b.rotation);
        static Pose Inv(Pose a)
        {
            var r = Quaternion.Inverse(a.rotation);
            return new Pose(r * -a.position, r);
        }

        // The frame between two hands
        public static Pose Frame(Vector3 left, Vector3 right)
        {
            Vector3 x = right - left;
            x = x.sqrMagnitude > 1e-8f ? x.normalized : Vector3.right;
            Vector3 y = Vector3.up - Vector3.Dot(Vector3.up, x) * x;
            y = y.sqrMagnitude > 1e-6f ? y.normalized : Vector3.forward;
            return new Pose((left + right) * 0.5f, Quaternion.LookRotation(Vector3.Cross(x, y), y));
        }

        public void Release(string because)
        {
            Now = Phase.Free;
            LeftAt = RightAt = -1;
            since = outsideSince = lostSince = double.NaN;
            LetGoBecause = because;
        }

        bool Find(Hand left, Hand right, Pose obj, IList<Point> grabs, Vector3 size, out int li, out int ri, out float s)
        {
            li = ri = -1;
            s = 0f;
            if (grabs == null || grabs.Count == 0) return false;
            Vector3 W(int i) => obj.position + obj.rotation * grabs[i].P;
            if (left.Seen && right.Seen && grabs.Count >= 2)
            {
                float best = float.PositiveInfinity;
                for (int i = 0; i < grabs.Count; i++)
                    for (int j = 0; j < grabs.Count; j++)
                    {
                        if (i == j) continue;
                        float sz = SizeTwo(grabs[i], grabs[j]), t = Share * sz;
                        float a = (left.P - W(i)).magnitude, b = (right.P - W(j)).magnitude;
                        if (a <= t && b <= t && a + b < best)
                        {
                            best = a + b;
                            li = i;
                            ri = j;
                            s = sz;
                        }
                    }
                if (li >= 0) return true;
            }
            bool oneHanded = grabs.Count == 1, onlyOne = left.Seen != right.Seen;
            if (!oneHanded && !onlyOne) return false;
            float closest = float.PositiveInfinity;
            for (int h = 0; h < 2; h++)
            {
                var hand = h == 0 ? left : right;
                if (!hand.Seen) continue;
                for (int i = 0; i < grabs.Count; i++)
                {
                    float sz = SizeOne(grabs[i], size), d = (hand.P - W(i)).magnitude;
                    if (d <= Share * sz && d < closest)
                    {
                        closest = d;
                        li = h == 0 ? i : -1;
                        ri = h == 1 ? i : -1;
                        s = sz;
                    }
                }
            }
            return li >= 0 || ri >= 0;
        }

        // One step at time t
        public Phase Step(double t, Hand left, Hand right, Pose obj, IList<Point> grabs, Vector3 size, out Pose target)
        {
            target = obj;
            jumps.Next(ref left, ref right);
            if (Now != Phase.Held)
            {
                bool found = Find(left, right, obj, grabs, size, out int li, out int ri, out float s);
                if (!found)
                {
                    Now = Phase.Free;
                    LeftAt = RightAt = -1;
                    since = double.NaN;
                    return Now;
                }
                if (Now == Phase.Free || li != LeftAt || ri != RightAt)
                {
                    Now = Phase.Grabbing;
                    LeftAt = li;
                    RightAt = ri;
                    since = t;
                }
                if (t - since + 1e-6 < GrabSeconds) return Now;
                Now = Phase.Held;
                S = s;
                var inv = Inv(obj);
                if (LeftAt >= 0) leftLocal = inv.position + inv.rotation * left.P;
                if (RightAt >= 0) rightLocal = inv.position + inv.rotation * right.P;
                if (Hands == 2)
                {
                    GripDistance = (right.P - left.P).magnitude;
                    inFrame = Mul(Inv(Frame(left.P, right.P)), obj);
                }
                else
                {
                    var hand = LeftAt >= 0 ? left : right;
                    oneOffset = obj.position - hand.P;
                    oneTurn = obj.rotation;
                }
                outsideSince = lostSince = double.NaN;
                LetGoBecause = "";
                hasLast = false;
                return Now;
            }

            bool lost = (LeftAt >= 0 && !left.Seen) || (RightAt >= 0 && !right.Seen);
            if (lost)
            {
                if (double.IsNaN(lostSince)) lostSince = t;
                if (t - lostSince > LostSeconds - 1e-6) Release("lost");
                return Now;
            }
            lostSince = double.NaN;

            var objInv = Inv(obj);
            Vector3 lp = hasLast ? lastLeft : left.P, rp = hasLast ? lastRight : right.P;
            string outside = null;
            if (LeftAt >= 0 && ((objInv.position + objInv.rotation * lp) - leftLocal).magnitude > T) outside = "left hand";
            if (outside == null && RightAt >= 0 && ((objInv.position + objInv.rotation * rp) - rightLocal).magnitude > T) outside = "right hand";
            lastLeft = left.P;
            lastRight = right.P;
            hasLast = true;
            if (outside == null && Hands == 2 && Mathf.Abs((right.P - left.P).magnitude - GripDistance) > Share * GripDistance) outside = "apart";
            if (outside != null)
            {
                if (double.IsNaN(outsideSince)) outsideSince = t;
                if (t - outsideSince > OutsideSeconds + 1e-6)
                {
                    Release(outside);
                    return Now;
                }
            }
            else outsideSince = double.NaN;

            target = Hands == 2 ? Mul(Frame(left.P, right.P), inFrame) : new Pose((LeftAt >= 0 ? left.P : right.P) + oneOffset, oneTurn);
            return Now;
        }
    }

    // Filters jumps in the cameras' hand readings: puts back swaps, holds back single large steps
    public sealed class HandJumps
    {
        public const float StepMetres = 0.15f;

        bool hasLeft, hasRight, pendingLeft, pendingRight;
        Vector3 lastLeft, lastRight, heldLeft, heldRight;

        public int Swaps { get; private set; }
        public int HeldBack { get; private set; }

        public void Next(ref HandHoldRule.Hand left, ref HandHoldRule.Hand right)
        {
            if (left.Seen && right.Seen && hasLeft && hasRight)
            {
                float own = (left.P - lastLeft).magnitude + (right.P - lastRight).magnitude;
                float crossed = (left.P - lastRight).magnitude + (right.P - lastLeft).magnitude;
                float step = Mathf.Max((left.P - lastLeft).magnitude, (right.P - lastRight).magnitude);
                if (crossed < own && step > StepMetres)
                {
                    var p = left.P;
                    left.P = right.P;
                    right.P = p;
                    Swaps++;
                }
            }
            left = One(left, ref hasLeft, ref lastLeft, ref pendingLeft, ref heldLeft);
            right = One(right, ref hasRight, ref lastRight, ref pendingRight, ref heldRight);
        }

        HandHoldRule.Hand One(HandHoldRule.Hand h, ref bool has, ref Vector3 last, ref bool pending, ref Vector3 held)
        {
            if (!h.Seen)
            {
                pending = false;
                return h;
            }
            if (!has || (h.P - last).magnitude <= StepMetres || (pending && (h.P - held).magnitude <= StepMetres))
            {
                has = true;
                last = h.P;
                pending = false;
                return h;
            }
            pending = true;
            held = h.P;
            HeldBack++;
            return new HandHoldRule.Hand(last);
        }
    }
}
