using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // How an object sits in the hands, for recording a lesson and playing it back
    public static class ObjectHolds
    {
        public const int Both = 0, Left = 1, Right = 2;
        public const float GapSeconds = 0.3f;
        public const float BlipSeconds = 0.12f;

        public static int FromGrips(int held) => (held & 3) == 3 ? Both : (held & 1) != 0 ? Left : (held & 2) != 0 ? Right : -1;

        public static bool Frame(int hand, Vector3 left, Vector3 right, Vector3 body, Vector3 up, out Vector3 origin, out Quaternion frame)
        {
            origin = Vector3.zero;
            frame = Quaternion.identity;
            up = up.sqrMagnitude > 1e-8f ? up.normalized : Vector3.up;
            if (hand == Both)
            {
                origin = (left + right) / 2f;
                Vector3 x = Vector3.ProjectOnPlane(right - left, up);
                if (x.magnitude < 0.05f) return false;
                frame = Quaternion.LookRotation(Vector3.Cross(x.normalized, up), up);
                return true;
            }
            if (hand != Left && hand != Right) return false;
            origin = hand == Left ? left : right;
            Vector3 f = Vector3.ProjectOnPlane(origin - body, up);
            if (f.magnitude < 0.05f) return false;
            frame = Quaternion.LookRotation(f.normalized, up);
            return true;
        }

        public static void Relative(Vector3 origin, Quaternion frame, Vector3 p, Quaternion q, out Vector3 handP, out Quaternion handQ)
        {
            var inv = Quaternion.Inverse(frame);
            handP = inv * (p - origin);
            handQ = (inv * q).normalized;
        }

        public static void Absolute(Vector3 origin, Quaternion frame, Vector3 handP, Quaternion handQ, out Vector3 p, out Quaternion q)
        {
            p = origin + frame * handP;
            q = (frame * handQ).normalized;
        }

        public static bool FromWands(ObjectTrackFrame f, int held, Vector3? gripLeft, Vector3? gripRight, Vector3 head, Pose objectInTracking,
            Vector3 leftK, Vector3 rightK, Vector3 neckK, Vector3 upK, bool handsTracked)
        {
            int hand = FromGrips(held);
            if (hand < 0) return false;
            if ((hand == Both && (gripLeft == null || gripRight == null)) || (hand == Left && gripLeft == null) || (hand == Right && gripRight == null)) return false;
            Vector3 l = gripLeft ?? Vector3.zero, r = gripRight ?? Vector3.zero;
            if (!Frame(hand, l, r, head, Vector3.up, out var origin, out var frame)) return false;
            Relative(origin, frame, objectInTracking.position, objectInTracking.rotation, out f.handP, out f.handQ);
            f.hands = true;
            f.hand = hand;
            if (handsTracked && Frame(hand, leftK, rightK, neckK, upK, out var oK, out var fK))
            {
                Absolute(oK, fK, f.handP, f.handQ, out var pU, out var qU);
                f.p = KinectCalibration.ToUnity(pU);
                f.q = qU;
            }
            return true;
        }

        public static bool OnFigure(ObjectTrackFrame a, ObjectTrackFrame b, float share, Vector3 left, Vector3 right, Vector3 neck,
            out Vector3 p, out Quaternion q)
        {
            p = Vector3.zero;
            q = Quaternion.identity;
            int hand;
            Vector3 hp;
            Quaternion hq;
            if (a.hands && b.hands && a.hand == b.hand)
            {
                hand = a.hand;
                hp = Vector3.Lerp(a.handP, b.handP, share);
                hq = Quaternion.Slerp(a.handQ, b.handQ, share);
            }
            else
            {
                var near = share < 0.5f ? a : b;
                if (!near.hands) return false;
                hand = near.hand;
                hp = near.handP;
                hq = near.handQ;
            }
            if (!Frame(hand, left, right, neck, Vector3.up, out var origin, out var frame)) return false;
            Absolute(origin, frame, hp, hq, out p, out q);
            return true;
        }

        // After a recording, one object's frames
        public static void Settle(List<ObjectTrackFrame> f, bool anchorRest)
        {
            if (f == null || f.Count < 2) return;
            int last = -1;
            for (int i = 0; i < f.Count; i++)
            {
                if (!f[i].hands) continue;
                if (last >= 0 && i - last > 1 && f[i].t - f[last].t <= GapSeconds && f[i].hand == f[last].hand)
                {
                    var a = f[last];
                    var b = f[i];
                    for (int k = last + 1; k < i; k++)
                    {
                        float s = b.t - a.t > 1e-5f ? (f[k].t - a.t) / (b.t - a.t) : 0f;
                        f[k].hands = true;
                        f[k].hand = a.hand;
                        f[k].handP = Vector3.Lerp(a.handP, b.handP, s);
                        f[k].handQ = Quaternion.Slerp(a.handQ, b.handQ, s);
                        if (anchorRest)
                        {
                            f[k].p = Vector3.Lerp(a.p, b.p, s);
                            f[k].q = Quaternion.Slerp(a.q, b.q, s);
                        }
                    }
                }
                last = i;
            }
            var runs = Runs(f);
            foreach (var (s0, e0) in runs)
                if (f[e0].t - f[s0].t < BlipSeconds && (e0 - s0) < 3)
                    for (int k = s0; k <= e0; k++) f[k].hands = false;
            if (!anchorRest) return;
            runs = Runs(f);
            if (runs.Count == 0) return;
            Move(f, 0, runs[0].start - 1, runs[0].start - 1, runs[0].start);
            for (int j = 0; j < runs.Count; j++)
            {
                int from = runs[j].end + 1, to = j + 1 < runs.Count ? runs[j + 1].start - 1 : f.Count - 1;
                Move(f, from, to, from, runs[j].end);
            }
        }

        static List<(int start, int end)> Runs(List<ObjectTrackFrame> f)
        {
            var runs = new List<(int, int)>();
            int s = -1;
            for (int i = 0; i <= f.Count; i++)
            {
                bool h = i < f.Count && f[i].hands;
                if (h && s < 0) s = i;
                else if (!h && s >= 0)
                {
                    runs.Add((s, i - 1));
                    s = -1;
                }
            }
            return runs;
        }

        // Frames from..to moved rigidly so that frame `boundary` takes the pose of frame `anchor`
        static void Move(List<ObjectTrackFrame> f, int from, int to, int boundary, int anchor)
        {
            if (from > to || boundary < 0 || boundary >= f.Count || anchor < 0 || anchor >= f.Count) return;
            Vector3 bp = KinectCalibration.ToUnity(f[boundary].p), ap = KinectCalibration.ToUnity(f[anchor].p);
            Quaternion turn = (f[anchor].q * Quaternion.Inverse(f[boundary].q)).normalized;
            for (int k = from; k <= to; k++)
            {
                if (f[k].state == 0) continue;
                Vector3 pk = KinectCalibration.ToUnity(f[k].p);
                f[k].p = KinectCalibration.ToUnity(ap + turn * (pk - bp));
                f[k].q = (turn * f[k].q).normalized;
            }
        }
    }
}
