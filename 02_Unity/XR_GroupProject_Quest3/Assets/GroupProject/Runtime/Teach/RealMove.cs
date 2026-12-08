using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // A real move, as the countdowns of a recording read it
    public sealed class RealMove
    {
        public const float Window = 0.5f;
        public const int DefaultCm = 9, MinCm = 5, MaxCm = 15;
        public const float LimbDegreesAtDefault = 12f, TrunkDegreesAtDefault = 8f;

        public static int Clamp(int cm) => cm <= 0 ? DefaultCm : Mathf.Clamp(cm, MinCm, MaxCm);
        public static float Metres(int cm) => Clamp(cm) / 100f;
        public static float LimbDegrees(int cm) => LimbDegreesAtDefault * Clamp(cm) / DefaultCm;
        public static float TrunkDegrees(int cm) => TrunkDegreesAtDefault * Clamp(cm) / DefaultCm;

        static readonly int[] Ends = { KJ.HandLeft, KJ.HandRight, KJ.ElbowLeft, KJ.ElbowRight, KJ.KneeLeft, KJ.KneeRight, KJ.FootLeft, KJ.FootRight };
        static readonly string[] EndNames = { "left hand", "right hand", "left elbow", "right elbow", "left knee", "right knee", "left foot", "right foot" };
        static readonly string[] LimbNames = { "left elbow", "right elbow", "left knee", "right knee", "left shoulder", "right shoulder", "left hip", "right hip" };

        struct Snap
        {
            public double T;
            public Vector3[] Ends;
            public float[] Limbs;
            public float Neck, Trunk;
        }

        readonly List<Snap> snaps = new List<Snap>();

        // The knob's value, in centimetres
        public int Cm = DefaultCm;
        public bool Moving { get; private set; }
        public double LastMoveAt { get; private set; } = double.NegativeInfinity;
        public string What { get; private set; } = "";

        public void Clear()
        {
            snaps.Clear();
            Moving = false;
            LastMoveAt = double.NegativeInfinity;
            What = "";
        }

        static float AngleAt(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 u = a - b, v = c - b;
            return u.sqrMagnitude < 1e-8f || v.sqrMagnitude < 1e-8f ? 0f : Vector3.Angle(u, v);
        }

        static float Between(Vector3 u, Vector3 v) => u.sqrMagnitude < 1e-8f || v.sqrMagnitude < 1e-8f ? 0f : Vector3.Angle(u, v);

        static Snap Take(double t, Vector3[] p, Vector3 up)
        {
            var s = new Snap { T = t, Ends = new Vector3[Ends.Length], Limbs = new float[8] };
            for (int i = 0; i < Ends.Length; i++) s.Ends[i] = p[Ends[i]];
            Vector3 trunk = p[KJ.SpineShoulder] - p[KJ.SpineBase];
            s.Limbs[0] = AngleAt(p[KJ.ShoulderLeft], p[KJ.ElbowLeft], p[KJ.WristLeft]);
            s.Limbs[1] = AngleAt(p[KJ.ShoulderRight], p[KJ.ElbowRight], p[KJ.WristRight]);
            s.Limbs[2] = AngleAt(p[KJ.HipLeft], p[KJ.KneeLeft], p[KJ.AnkleLeft]);
            s.Limbs[3] = AngleAt(p[KJ.HipRight], p[KJ.KneeRight], p[KJ.AnkleRight]);
            s.Limbs[4] = Between(-trunk, p[KJ.ElbowLeft] - p[KJ.ShoulderLeft]);
            s.Limbs[5] = Between(-trunk, p[KJ.ElbowRight] - p[KJ.ShoulderRight]);
            s.Limbs[6] = Between(-trunk, p[KJ.KneeLeft] - p[KJ.HipLeft]);
            s.Limbs[7] = Between(-trunk, p[KJ.KneeRight] - p[KJ.HipRight]);
            s.Neck = Between(trunk, p[KJ.Head] - p[KJ.SpineShoulder]);
            s.Trunk = Between(trunk, up.sqrMagnitude > 1e-8f ? up : Vector3.up);
            return s;
        }

        // One reading of the joints at time t, with the floor's up
        public bool Add(double t, Vector3[] joints, Vector3 up)
        {
            if (joints == null || joints.Length < KJ.Count) return Moving;
            var now = Take(t, joints, up);
            int before = -1;
            for (int i = snaps.Count - 1; i >= 0; i--)
                if (t - snaps[i].T >= Window - 1e-6) { before = i; break; }
            Moving = false;
            if (before >= 0)
            {
                var was = snaps[before];
                float metres = Metres(Cm), limb = LimbDegrees(Cm), trunk = TrunkDegrees(Cm);
                for (int i = 0; i < Ends.Length && !Moving; i++)
                    if ((now.Ends[i] - was.Ends[i]).magnitude > metres) { Moving = true; What = EndNames[i]; }
                for (int i = 0; i < now.Limbs.Length && !Moving; i++)
                    if (Mathf.Abs(now.Limbs[i] - was.Limbs[i]) > limb) { Moving = true; What = LimbNames[i]; }
                if (!Moving && Mathf.Abs(now.Neck - was.Neck) > trunk) { Moving = true; What = "neck"; }
                if (!Moving && Mathf.Abs(now.Trunk - was.Trunk) > trunk) { Moving = true; What = "back"; }
                if (before > 0) snaps.RemoveRange(0, before);
            }
            if (Moving) LastMoveAt = t;
            snaps.Add(now);
            return Moving;
        }

        public double StillFor(double t) => double.IsNegativeInfinity(LastMoveAt) ? double.PositiveInfinity : t - LastMoveAt;
    }
}
