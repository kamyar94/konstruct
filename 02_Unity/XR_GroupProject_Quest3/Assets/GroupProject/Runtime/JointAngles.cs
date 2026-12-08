using UnityEngine;

namespace XRE.GroupProject
{
    public enum Band { Neutral, Good, Warn, Bad }

    public struct Angle
    {
        public float Value;   // degrees
        public JointQuality Quality;
        public bool Valid => Quality != JointQuality.Lost;

        public Angle(float value, JointQuality quality)
        {
            Value = value;
            Quality = quality;
        }
    }

    // Joint angles of one body
    public sealed class BodyAngles
    {
        public Angle TrunkFlexion, TrunkSideBend, TrunkTwist, NeckFlexion;
        public readonly Angle[] UpperArmFlexion = new Angle[2], UpperArmAbduction = new Angle[2],
            ElbowFlexion = new Angle[2], HipFlexion = new Angle[2], KneeFlexion = new Angle[2];
        public readonly Angle[] WristDeviation = new Angle[2], AnkleFlexion = new Angle[2];

        // Larger of the two knee angles that are valid, or NaN
        public float PeakKnee()
        {
            float v = float.NaN;
            foreach (var k in KneeFlexion)
                if (k.Valid && (float.IsNaN(v) || k.Value > v)) v = k.Value;
            return v;
        }
    }

    // Angle definitions and REBA colour bands
    public static class JointAngles
    {
        public static void Compute(Vector3[] P, JointQuality[] Q, Vector3 U, BodyAngles a)
        {
            Vector3 Rh = Vec.Norm(Vec.Reject(P[KJ.HipRight] - P[KJ.HipLeft], U));
            Vector3 F = Vector3.Cross(U, Rh);
            Vector3 T = P[KJ.SpineShoulder] - P[KJ.SpineBase];
            Vector3 Ut = Vec.Norm(T), Rt = Vec.Norm(Vec.Reject(Rh, Ut)), Ft = Vector3.Cross(Ut, Rt);
            JointQuality trunkQ = Worst(Q, KJ.SpineBase, KJ.SpineMid, KJ.SpineShoulder, KJ.HipLeft, KJ.HipRight);
            Vector3 shoulders = Vec.Norm(Vec.Reject(P[KJ.ShoulderRight] - P[KJ.ShoulderLeft], U));
            Vector3 N = P[KJ.Head] - P[KJ.Neck];

            a.TrunkFlexion = new Angle(Vec.Atan2Deg(Vector3.Dot(T, F), Vector3.Dot(T, U)), trunkQ);
            a.TrunkSideBend = new Angle(Vec.Atan2Deg(Vector3.Dot(T, Rh), Vector3.Dot(T, U)), trunkQ);   // + toward the right
            a.TrunkTwist = new Angle(Vec.Atan2Deg(Vector3.Dot(Vector3.Cross(Rh, shoulders), U), Vector3.Dot(Rh, shoulders)),
                Worst(Q, KJ.ShoulderLeft, KJ.ShoulderRight, KJ.HipLeft, KJ.HipRight));                         // + shoulders turned left
            a.NeckFlexion = new Angle(Vec.Atan2Deg(Vector3.Dot(N, Ft), Vector3.Dot(N, Ut)), Worst(Q, KJ.Neck, KJ.Head, KJ.SpineShoulder));

            for (int s = 0; s < 2; s++)
            {
                bool left = s == 0;
                float sgn = left ? -1f : 1f;
                int sh = left ? KJ.ShoulderLeft : KJ.ShoulderRight, el = left ? KJ.ElbowLeft : KJ.ElbowRight;
                int wr = left ? KJ.WristLeft : KJ.WristRight, hp = left ? KJ.HipLeft : KJ.HipRight;
                int kn = left ? KJ.KneeLeft : KJ.KneeRight, an = left ? KJ.AnkleLeft : KJ.AnkleRight;
                Vector3 A = P[el] - P[sh];
                a.UpperArmFlexion[s] = new Angle(Vec.Atan2Deg(Vector3.Dot(A, Ft), -Vector3.Dot(A, Ut)), Worst(Q, sh, el, KJ.SpineShoulder, KJ.SpineBase));
                a.UpperArmAbduction[s] = new Angle(Mathf.Asin(Mathf.Clamp(Vector3.Dot(Vec.Norm(A), Rt * sgn), -1f, 1f)) * Mathf.Rad2Deg,
                    Worst(Q, sh, el, KJ.SpineShoulder));
                a.ElbowFlexion[s] = new Angle(180f - Vec.Between(P[sh] - P[el], P[wr] - P[el]), Worst(Q, sh, el, wr));
                Vector3 Th = P[kn] - P[hp];
                a.HipFlexion[s] = new Angle(Vec.Atan2Deg(Vector3.Dot(Th, Ft), -Vector3.Dot(Th, Ut)), Worst(Q, hp, kn, KJ.SpineBase, KJ.SpineShoulder));
                a.KneeFlexion[s] = new Angle(180f - Vec.Between(P[hp] - P[kn], P[an] - P[kn]), Worst(Q, hp, kn, an));
                int hd = left ? KJ.HandLeft : KJ.HandRight, tip = left ? KJ.HandTipLeft : KJ.HandTipRight;
                int end = Q.Length > tip && Q[tip] == JointQuality.Ok ? tip : hd;
                a.WristDeviation[s] = new Angle(Vec.Between(P[wr] - P[el], P[end] - P[wr]), Worst(Q, el, wr, end));
                int ft = left ? KJ.FootLeft : KJ.FootRight;
                Vector3 shank = P[kn] - P[an], foot = Vec.Norm(Vec.Reject(P[ft] - P[an], U));
                a.AnkleFlexion[s] = new Angle(Vec.Atan2Deg(Vector3.Dot(shank, foot), Vector3.Dot(shank, U)), Worst(Q, kn, an, ft));
            }
        }

        public static void ImplausibleJoints(Vector3[] P, Vector3 U, bool[] bad)
        {
            System.Array.Clear(bad, 0, bad.Length);
            Vector3 Rh = Vec.Norm(Vec.Reject(P[KJ.HipRight] - P[KJ.HipLeft], U));
            Vector3 F = Vector3.Cross(U, Rh);
            for (int s = 0; s < 2; s++)
            {
                int hp = s == 0 ? KJ.HipLeft : KJ.HipRight;
                int kn = hp + 1, an = hp + 2, ft = hp + 3;
                float flex = 180f - Vec.Between(P[hp] - P[kn], P[an] - P[kn]);
                float bendDirection = ForwardTilt(P[kn] - P[hp], F, U) - ForwardTilt(P[an] - P[kn], F, U);   // negative = bending backwards
                if (flex > 150f || (flex > 20f && bendDirection < -10f)) bad[kn] = bad[an] = bad[ft] = true;
            }
            for (int s = 0; s < 2; s++)
            {
                int sh = s == 0 ? KJ.ShoulderLeft : KJ.ShoulderRight;
                int el = sh + 1, wr = sh + 2, hd = sh + 3;
                int tip = s == 0 ? KJ.HandTipLeft : KJ.HandTipRight, th = s == 0 ? KJ.ThumbLeft : KJ.ThumbRight;
                if (180f - Vec.Between(P[sh] - P[el], P[wr] - P[el]) > 160f) bad[wr] = bad[hd] = bad[tip] = bad[th] = true;
            }
        }

        static float ForwardTilt(Vector3 v, Vector3 F, Vector3 U) => Vec.Atan2Deg(Vector3.Dot(v, F), -Vector3.Dot(v, U));

        static JointQuality Worst(JointQuality[] q, params int[] ids)
        {
            var worst = JointQuality.Ok;
            foreach (int i in ids)
                if (q[i] > worst) worst = q[i];
            return worst;
        }

        // REBA segment bands
        public static Band TrunkFlexionBand(float v) => v > 60f ? Band.Bad : v > 20f || v < -20f ? Band.Warn : Band.Good;
        public static Band SideOrTwistBand(float v) => Mathf.Abs(v) > 10f ? Band.Warn : Band.Good;
        public static Band NeckBand(float v) => v > 20f || v < -5f ? Band.Warn : Band.Good;
        public static Band UpperArmFlexionBand(float v) => v > 90f ? Band.Bad : v > 45f ? Band.Warn : Band.Good;
        public static Band AbductionBand(float v) => v > 20f ? Band.Warn : Band.Good;
        public static Band ElbowBand(float v) => v >= 60f && v <= 100f ? Band.Good : Band.Warn;
        public static Band KneeBand(float v) => v > 60f ? Band.Bad : v > 30f ? Band.Warn : Band.Good;
        public static Band WristBand(float v) => Mathf.Abs(v) > 15f ? Band.Warn : Band.Good;
        // The ankle is not in REBA
        public static Band AnkleBand(float v) => v > 40f ? Band.Bad : v > 30f || v < -15f ? Band.Warn : Band.Good;
        // The elbow by REBA's lower arm while the hands carry a load
        public static Band ElbowCardBand(float v, bool holding) => holding ? ElbowBand(v) : v > 100f ? Band.Warn : Band.Good;

        static Band If(Angle r, Band b) => r.Valid ? b : Band.Neutral;
        static Band Max(Band a, Band b) => a > b ? a : b;

        public static Band TrunkBand(BodyAngles a) =>
            Max(If(a.TrunkFlexion, TrunkFlexionBand(a.TrunkFlexion.Value)),
                Max(If(a.TrunkSideBend, SideOrTwistBand(a.TrunkSideBend.Value)), If(a.TrunkTwist, SideOrTwistBand(a.TrunkTwist.Value))));

        public static Band KneeBandOf(Angle r) => If(r, KneeBand(r.Value));

        // Colour band of each joint
        public static void JointBands(BodyAngles a, Band[] b)
        {
            System.Array.Clear(b, 0, b.Length);
            b[KJ.SpineBase] = b[KJ.SpineMid] = b[KJ.SpineShoulder] = TrunkBand(a);
            b[KJ.Neck] = b[KJ.Head] = If(a.NeckFlexion, NeckBand(a.NeckFlexion.Value));
            for (int s = 0; s < 2; s++)
            {
                int sh = s == 0 ? KJ.ShoulderLeft : KJ.ShoulderRight;
                b[sh] = Max(If(a.UpperArmFlexion[s], UpperArmFlexionBand(a.UpperArmFlexion[s].Value)),
                    If(a.UpperArmAbduction[s], AbductionBand(a.UpperArmAbduction[s].Value)));
                b[sh + 1] = If(a.ElbowFlexion[s], ElbowBand(a.ElbowFlexion[s].Value));
                b[s == 0 ? KJ.KneeLeft : KJ.KneeRight] = KneeBandOf(a.KneeFlexion[s]);
            }
        }

        // Colour of a bone
        public static Band BoneBand(int i, int j, Band[] b)
        {
            bool Has(int x, int y) => (i == x && j == y) || (i == y && j == x);
            if (Has(KJ.Head, KJ.Neck) || Has(KJ.Neck, KJ.SpineShoulder)) return b[KJ.Neck];
            if (Has(KJ.SpineShoulder, KJ.SpineMid) || Has(KJ.SpineMid, KJ.SpineBase)) return b[KJ.SpineBase];
            if (Has(KJ.ShoulderLeft, KJ.ElbowLeft)) return b[KJ.ShoulderLeft];
            if (Has(KJ.ShoulderRight, KJ.ElbowRight)) return b[KJ.ShoulderRight];
            if (Has(KJ.ElbowLeft, KJ.WristLeft)) return b[KJ.ElbowLeft];
            if (Has(KJ.ElbowRight, KJ.WristRight)) return b[KJ.ElbowRight];
            if (Has(KJ.KneeLeft, KJ.AnkleLeft)) return b[KJ.KneeLeft];
            if (Has(KJ.KneeRight, KJ.AnkleRight)) return b[KJ.KneeRight];
            return Band.Neutral;
        }
    }

    public static class BandColors
    {
        public static readonly Color Good = Hex(0x3fcf8e), Warn = Hex(0xf5b942), Bad = Hex(0xff6262),
            Neutral = Hex(0xc7d0dc), Held = Hex(0xc9b8ff);

        public static Color Of(Band b) => b == Band.Good ? Good : b == Band.Warn ? Warn : b == Band.Bad ? Bad : Neutral;

        public static string HexOf(Band b) =>
            b == Band.Good ? "#3fcf8e" : b == Band.Warn ? "#f5b942" : b == Band.Bad ? "#ff6262" : "#c7d0dc";

        static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);
    }
}
