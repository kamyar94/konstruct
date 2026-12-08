using System;
using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject.Anatomy
{
    // The muscle groups shown on the anatomy figures and the avatar
    public enum MuscleGroup
    {
        Neck, Trapezius, Deltoids, Pectorals, Biceps, Triceps, Forearms, Abdominals, Obliques, Latissimus,
        ErectorSpinae, Gluteals, Quadriceps, Hamstrings, Adductors, Calves, Shins,
    }

    // The parts of the skeleton that light up under strain
    public enum BoneRegion { CervicalSpine, LumbarSpine, Shoulder, Elbow, Hip, Knee }

    // What makes a muscle group work
    [Flags]
    public enum Driver
    {
        None = 0, TrunkFlexion = 1, SideBendOrTwist = 2, NeckFlexion = 4, UpperArmFlexion = 8, ElbowFlexion = 16,
        HipFlexion = 32, KneeFlexion = 64, Holding = 128,
    }

    // One row of the muscle table
    public sealed class MuscleLink
    {
        public MuscleGroup Group;
        public string ArtName, Label;
        public Driver Drivers;
        public int[] LeftJoints, RightJoints;
    }

    // The learner's posture as the anatomy view needs it
    public sealed class PostureInput
    {
        public bool HasBody, Holding;
        public float TrunkFlexion = float.NaN, TrunkSideBend = float.NaN, TrunkTwist = float.NaN, NeckFlexion = float.NaN;
        public readonly float[] UpperArmFlexion = { float.NaN, float.NaN }, ElbowFlexion = { float.NaN, float.NaN },
            HipFlexion = { float.NaN, float.NaN }, KneeFlexion = { float.NaN, float.NaN },
            WristDeviation = { float.NaN, float.NaN }, AnkleFlexion = { float.NaN, float.NaN };
        // The guide's angles, NaN without a guide
        public float GuideTrunk = float.NaN, GuideNeck = float.NaN, GuideArm = float.NaN;
        public readonly float[] GuideKnee = { float.NaN, float.NaN }, GuideUpperArm = { float.NaN, float.NaN },
            GuideElbow = { float.NaN, float.NaN }, GuideWrist = { float.NaN, float.NaN }, GuideAnkle = { float.NaN, float.NaN };

        public bool HasGuide => !float.IsNaN(GuideKnee[0]) || !float.IsNaN(GuideKnee[1]) || !float.IsNaN(GuideTrunk);

        public void Clear()
        {
            HasBody = Holding = false;
            TrunkFlexion = TrunkSideBend = TrunkTwist = NeckFlexion = float.NaN;
            GuideTrunk = GuideNeck = GuideArm = float.NaN;
            for (int s = 0; s < 2; s++)
                UpperArmFlexion[s] = ElbowFlexion[s] = HipFlexion[s] = KneeFlexion[s] = WristDeviation[s] = AnkleFlexion[s] =
                    GuideKnee[s] = GuideUpperArm[s] = GuideElbow[s] = GuideWrist[s] = GuideAnkle[s] = float.NaN;
        }

        // Fills from the learner's angles and, when there is one, the guide's
        public void Set(BodyAngles body, BodyAngles guide, bool holding)
        {
            Clear();
            Holding = holding;
            if (body != null)
            {
                HasBody = true;
                TrunkFlexion = V(body.TrunkFlexion);
                TrunkSideBend = V(body.TrunkSideBend);
                TrunkTwist = V(body.TrunkTwist);
                NeckFlexion = V(body.NeckFlexion);
                for (int s = 0; s < 2; s++)
                {
                    UpperArmFlexion[s] = V(body.UpperArmFlexion[s]);
                    ElbowFlexion[s] = V(body.ElbowFlexion[s]);
                    HipFlexion[s] = V(body.HipFlexion[s]);
                    KneeFlexion[s] = V(body.KneeFlexion[s]);
                    WristDeviation[s] = V(body.WristDeviation[s]);
                    AnkleFlexion[s] = V(body.AnkleFlexion[s]);
                }
            }
            if (guide != null)
            {
                GuideTrunk = V(guide.TrunkFlexion);
                GuideNeck = V(guide.NeckFlexion);
                GuideArm = Larger(V(guide.UpperArmFlexion[0]), V(guide.UpperArmFlexion[1]));
                for (int s = 0; s < 2; s++)
                {
                    GuideKnee[s] = V(guide.KneeFlexion[s]);
                    GuideUpperArm[s] = V(guide.UpperArmFlexion[s]);
                    GuideElbow[s] = V(guide.ElbowFlexion[s]);
                    GuideWrist[s] = V(guide.WristDeviation[s]);
                    GuideAnkle[s] = V(guide.AnkleFlexion[s]);
                }
            }
        }

        public void CopyFrom(PostureInput o)
        {
            HasBody = o.HasBody; Holding = o.Holding;
            TrunkFlexion = o.TrunkFlexion; TrunkSideBend = o.TrunkSideBend; TrunkTwist = o.TrunkTwist; NeckFlexion = o.NeckFlexion;
            GuideTrunk = o.GuideTrunk; GuideNeck = o.GuideNeck; GuideArm = o.GuideArm;
            for (int s = 0; s < 2; s++)
            {
                UpperArmFlexion[s] = o.UpperArmFlexion[s]; ElbowFlexion[s] = o.ElbowFlexion[s];
                HipFlexion[s] = o.HipFlexion[s]; KneeFlexion[s] = o.KneeFlexion[s]; GuideKnee[s] = o.GuideKnee[s];
                WristDeviation[s] = o.WristDeviation[s]; AnkleFlexion[s] = o.AnkleFlexion[s];
                GuideUpperArm[s] = o.GuideUpperArm[s]; GuideElbow[s] = o.GuideElbow[s]; GuideWrist[s] = o.GuideWrist[s]; GuideAnkle[s] = o.GuideAnkle[s];
            }
        }

        public float UpperArms => Larger(UpperArmFlexion[0], UpperArmFlexion[1]);

        static float V(Angle a) => a.Valid ? a.Value : float.NaN;

        static float Larger(float a, float b) => float.IsNaN(a) ? b : float.IsNaN(b) ? a : Mathf.Max(a, b);

        // Typical moments of a lift, for the previews and the checks
        public static PostureInput Moment(string name)
        {
            var p = new PostureInput();
            switch (name)
            {
                case "standing":
                    Fill(p, false, 5, 1, 2, 8, 10, 12, 15, 18, 6, 6, 6, 8);
                    Limbs(p, 6, 7, 2, 3);
                    Guide(p, 4, 8, 10, 5, 5);
                    break;
                case "squat":
                    Fill(p, true, 18, 2, 3, 14, 34, 30, 72, 70, 88, 86, 96, 92);
                    Limbs(p, 12, 14, 24, 26);
                    Guide(p, 20, 12, 30, 90, 90);
                    break;
                case "stoop":
                    Fill(p, true, 72, 4, 6, 34, 62, 58, 32, 30, 78, 76, 10, 12);
                    Limbs(p, 22, 18, 5, 6);
                    Guide(p, 20, 12, 30, 90, 90);
                    break;
                case "none":
                    break;
                default:
                    throw new ArgumentException("Unknown moment " + name);
            }
            return p;
        }

        static void Fill(PostureInput p, bool held, float trunk, float side, float twist, float neck, float armL, float armR,
            float elbowL, float elbowR, float hipL, float hipR, float kneeL, float kneeR)
        {
            p.HasBody = true;
            p.Holding = held;
            p.TrunkFlexion = trunk; p.TrunkSideBend = side; p.TrunkTwist = twist; p.NeckFlexion = neck;
            p.UpperArmFlexion[0] = armL; p.UpperArmFlexion[1] = armR;
            p.ElbowFlexion[0] = elbowL; p.ElbowFlexion[1] = elbowR;
            p.HipFlexion[0] = hipL; p.HipFlexion[1] = hipR;
            p.KneeFlexion[0] = kneeL; p.KneeFlexion[1] = kneeR;
        }

        static void Limbs(PostureInput p, float wristL, float wristR, float ankleL, float ankleR)
        {
            p.WristDeviation[0] = wristL; p.WristDeviation[1] = wristR;
            p.AnkleFlexion[0] = ankleL; p.AnkleFlexion[1] = ankleR;
        }

        static void Guide(PostureInput p, float trunk, float neck, float arm, float kneeL, float kneeR)
        {
            p.GuideTrunk = trunk; p.GuideNeck = neck; p.GuideArm = arm;
            p.GuideUpperArm[0] = p.GuideUpperArm[1] = arm;
            p.GuideKnee[0] = kneeL; p.GuideKnee[1] = kneeR;
        }
    }

    // Computes muscle involvement and risk band per group from joint angles and REBA bands
    public sealed class MuscleModel
    {
        public static readonly int GroupCount = Enum.GetValues(typeof(MuscleGroup)).Length;
        public static readonly int RegionCount = Enum.GetValues(typeof(BoneRegion)).Length;

        // Below this involvement a muscle is drawn resting
        public const float RestingBelow = 0.15f;
        public const float HysteresisDegrees = 3f;

        static int[] J(params int[] j) => j;

        public static readonly MuscleLink[] Table =
        {
            Link(MuscleGroup.Neck, "neck", "Neck", Driver.NeckFlexion, J(KJ.Neck, KJ.Head), J(KJ.Neck, KJ.Head)),
            Link(MuscleGroup.Trapezius, "trapezius", "Trapezius", Driver.NeckFlexion | Driver.UpperArmFlexion | Driver.Holding,
                J(KJ.Neck, KJ.SpineShoulder, KJ.ShoulderLeft), J(KJ.Neck, KJ.SpineShoulder, KJ.ShoulderRight)),
            Link(MuscleGroup.Deltoids, "deltoids", "Shoulders", Driver.UpperArmFlexion, J(KJ.ShoulderLeft), J(KJ.ShoulderRight)),
            Link(MuscleGroup.Pectorals, "pectorals", "Chest", Driver.UpperArmFlexion | Driver.Holding, J(KJ.ShoulderLeft), J(KJ.ShoulderRight)),
            Link(MuscleGroup.Biceps, "biceps", "Biceps", Driver.ElbowFlexion | Driver.Holding, J(KJ.ElbowLeft), J(KJ.ElbowRight)),
            Link(MuscleGroup.Triceps, "triceps", "Triceps", Driver.Holding, J(KJ.ElbowLeft), J(KJ.ElbowRight)),
            Link(MuscleGroup.Forearms, "forearms", "Forearms", Driver.ElbowFlexion | Driver.Holding, J(KJ.ElbowLeft, KJ.WristLeft), J(KJ.ElbowRight, KJ.WristRight)),
            Link(MuscleGroup.Abdominals, "abdominals", "Abdominals", Driver.TrunkFlexion | Driver.SideBendOrTwist, J(KJ.SpineMid, KJ.SpineBase), J(KJ.SpineMid, KJ.SpineBase)),
            Link(MuscleGroup.Obliques, "obliques", "Obliques", Driver.TrunkFlexion | Driver.SideBendOrTwist, J(KJ.SpineMid, KJ.SpineBase), J(KJ.SpineMid, KJ.SpineBase)),
            Link(MuscleGroup.Latissimus, "latissimus", "Upper back", Driver.UpperArmFlexion | Driver.Holding, J(KJ.ShoulderLeft, KJ.SpineMid), J(KJ.ShoulderRight, KJ.SpineMid)),
            Link(MuscleGroup.ErectorSpinae, "erectors", "Lower back", Driver.TrunkFlexion | Driver.SideBendOrTwist, J(KJ.SpineBase, KJ.SpineMid), J(KJ.SpineBase, KJ.SpineMid)),
            Link(MuscleGroup.Gluteals, "gluteals", "Gluteals", Driver.HipFlexion | Driver.TrunkFlexion | Driver.KneeFlexion, J(KJ.HipLeft), J(KJ.HipRight)),
            Link(MuscleGroup.Quadriceps, "quadriceps", "Quadriceps", Driver.KneeFlexion, J(KJ.KneeLeft), J(KJ.KneeRight)),
            Link(MuscleGroup.Hamstrings, "hamstrings", "Hamstrings", Driver.HipFlexion | Driver.TrunkFlexion | Driver.KneeFlexion, J(KJ.HipLeft, KJ.KneeLeft), J(KJ.HipRight, KJ.KneeRight)),
            Link(MuscleGroup.Adductors, "adductors", "Adductors", Driver.KneeFlexion, J(KJ.HipLeft, KJ.KneeLeft), J(KJ.HipRight, KJ.KneeRight)),
            Link(MuscleGroup.Calves, "calves", "Calves", Driver.KneeFlexion | Driver.Holding, J(KJ.KneeLeft, KJ.AnkleLeft), J(KJ.KneeRight, KJ.AnkleRight)),
            Link(MuscleGroup.Shins, "shins", "Shins", Driver.KneeFlexion, J(KJ.KneeLeft, KJ.AnkleLeft), J(KJ.KneeRight, KJ.AnkleRight)),
        };

        static MuscleLink Link(MuscleGroup g, string art, string label, Driver d, int[] left, int[] right) =>
            new MuscleLink { Group = g, ArtName = art, Label = label, Drivers = d, LeftJoints = left, RightJoints = right };

        public static MuscleLink Of(MuscleGroup g) => Table[(int)g];

        public static bool TryParseArtName(string name, out MuscleGroup g)
        {
            foreach (var link in Table)
                if (string.Equals(link.ArtName, name, StringComparison.OrdinalIgnoreCase)) { g = link.Group; return true; }
            g = default;
            return false;
        }

        static readonly string[] RegionArtNames = { "neck", "lumbar", "shoulder", "elbow", "hip", "knee" };

        public static bool TryParseRegion(string name, out BoneRegion r)
        {
            for (int i = 0; i < RegionArtNames.Length; i++)
                if (string.Equals(RegionArtNames[i], name, StringComparison.OrdinalIgnoreCase)) { r = (BoneRegion)i; return true; }
            r = default;
            return false;
        }

        public static bool IsCentreRegion(BoneRegion r) => r == BoneRegion.CervicalSpine || r == BoneRegion.LumbarSpine;

        public readonly float[,] Involvement = new float[3, GroupCount];
        public readonly Band[,] Bands = new Band[3, GroupCount];
        public readonly Band[,] RegionBands = new Band[3, RegionCount];

        public bool Hysteresis = true;

        readonly Dictionary<int, Band> latched = new Dictionary<int, Band>();

        public void Reset() => latched.Clear();

        public float InvolvementOf(MuscleGroup g, int side) => Involvement[side, (int)g];
        public Band BandOf(MuscleGroup g, int side) => Bands[side, (int)g];
        public Band RegionBandOf(BoneRegion r, int side) => RegionBands[side, (int)r];

        public void Evaluate(PostureInput p)
        {
            Array.Clear(Involvement, 0, Involvement.Length);
            Array.Clear(Bands, 0, Bands.Length);
            Array.Clear(RegionBands, 0, RegionBands.Length);
            if (p == null || !p.HasBody) return;
            float held = p.Holding ? 1f : 0f;
            float trunk = p.TrunkFlexion, neck = p.NeckFlexion;
            float st = Larger(Abs(p.TrunkSideBend), Abs(p.TrunkTwist));

            Band tbFlex = Latch(0, trunk, JointAngles.TrunkFlexionBand);
            Band side = Latch(1, p.TrunkSideBend, JointAngles.SideOrTwistBand);
            Band twist = Latch(2, p.TrunkTwist, JointAngles.SideOrTwistBand);
            Band tb = Worst(tbFlex, Worst(side, twist));
            Band stb = Worst(side, twist);
            Band nb = Latch(3, neck, JointAngles.NeckBand);

            for (int s = 0; s < 2; s++)
            {
                float arm = p.UpperArmFlexion[s], elbow = p.ElbowFlexion[s], hip = p.HipFlexion[s], knee = p.KneeFlexion[s];
                Band ab = Latch(10 + s, arm, JointAngles.UpperArmFlexionBand);
                Band eb = Latch(12 + s, elbow, JointAngles.ElbowBand);
                Band kb = KneeBand(s, knee, p.GuideKnee[s]);

                Set(s, MuscleGroup.Neck, C(Abs(neck) / 45f), nb);
                Set(s, MuscleGroup.Trapezius, Mathf.Max(C(neck / 45f), Mathf.Max(C(arm / 120f), 0.4f * held)), Worst(nb, ab));
                Set(s, MuscleGroup.Deltoids, C(arm / 90f), ab);
                Set(s, MuscleGroup.Pectorals, Mathf.Clamp01(C(arm / 120f) + 0.2f * held), ab);
                Set(s, MuscleGroup.Biceps, (held > 0f ? 1f : 0.5f) * C(elbow / 110f), eb);
                Set(s, MuscleGroup.Triceps, 0.25f * held, Band.Good);
                Set(s, MuscleGroup.Forearms, held > 0f ? 0.6f : 0.5f * C(elbow / 150f), eb);
                float core = C(0.35f * C(trunk / 60f) + Z(st) / 30f);
                Set(s, MuscleGroup.Abdominals, core, stb);
                Set(s, MuscleGroup.Obliques, core, stb);
                Set(s, MuscleGroup.Latissimus, Mathf.Max(C(arm / 120f), 0.35f * held), ab);
                Set(s, MuscleGroup.ErectorSpinae, C(trunk / 60f), tb);
                Set(s, MuscleGroup.Gluteals, C(hip / 90f), Worst(tbFlex, kb));
                Set(s, MuscleGroup.Hamstrings, C(hip / 90f), Worst(tbFlex, kb));
                Set(s, MuscleGroup.Quadriceps, C(knee / 90f), kb);
                Set(s, MuscleGroup.Adductors, 0.5f * C(knee / 90f), kb);
                Set(s, MuscleGroup.Calves, Mathf.Clamp01(0.5f * C(knee / 90f) + 0.15f * held), Band.Good);
                Set(s, MuscleGroup.Shins, 0.4f * C(knee / 90f), Band.Good);

                RegionBands[s, (int)BoneRegion.Shoulder] = arm > 20f ? ab : Band.Neutral;
                RegionBands[s, (int)BoneRegion.Elbow] = elbow > 20f && held > 0f ? eb : Band.Neutral;
                RegionBands[s, (int)BoneRegion.Hip] = hip > 20f ? Worst(tbFlex, kb) : Band.Neutral;
                RegionBands[s, (int)BoneRegion.Knee] = knee > 15f ? kb : Band.Neutral;
            }
            for (int g = 0; g < GroupCount; g++)
            {
                Involvement[2, g] = (Involvement[0, g] + Involvement[1, g]) * 0.5f;
                Bands[2, g] = Worst(Bands[0, g], Bands[1, g]);
            }
            for (int r = 0; r < RegionCount; r++) RegionBands[2, r] = Worst(RegionBands[0, r], RegionBands[1, r]);
            RegionBands[2, (int)BoneRegion.CervicalSpine] = Abs(neck) > 10f ? nb : Band.Neutral;
            RegionBands[2, (int)BoneRegion.LumbarSpine] = trunk > 10f || st > 5f ? tb : Band.Neutral;
            for (int s = 0; s < 2; s++)
            {
                RegionBands[s, (int)BoneRegion.CervicalSpine] = RegionBands[2, (int)BoneRegion.CervicalSpine];
                RegionBands[s, (int)BoneRegion.LumbarSpine] = RegionBands[2, (int)BoneRegion.LumbarSpine];
            }
        }

        void Set(int s, MuscleGroup g, float involvement, Band band)
        {
            Involvement[s, (int)g] = float.IsNaN(involvement) ? 0f : Mathf.Clamp01(involvement);
            Bands[s, (int)g] = band;
        }

        Band KneeBand(int s, float knee, float guide)
        {
            if (float.IsNaN(guide))
            {
                latched.Remove(22 + s);
                return Latch(20 + s, knee, JointAngles.KneeBand);
            }
            latched.Remove(20 + s);
            return Latch(22 + s, knee, v => KneeMatchBand(v, guide));
        }

        public static Band KneeMatchBand(float knee, float guide)
        {
            float d = Mathf.Abs(knee - guide);
            return d <= 15f ? Band.Good : d <= 30f ? Band.Warn : Band.Bad;
        }

        Band Latch(int key, float value, Func<float, Band> band)
        {
            if (float.IsNaN(value)) { latched.Remove(key); return Band.Neutral; }
            Band now = band(value);
            if (!Hysteresis) return now;
            if (!latched.TryGetValue(key, out var last) || last == Band.Neutral || now == last)
            {
                latched[key] = now;
                return now;
            }
            if (band(value - HysteresisDegrees) == now && band(value + HysteresisDegrees) == now) latched[key] = now;
            return latched[key];
        }

        static float C(float x) => float.IsNaN(x) ? 0f : Mathf.Clamp01(x);
        static float Z(float x) => float.IsNaN(x) ? 0f : x;
        static float Abs(float x) => float.IsNaN(x) ? float.NaN : Mathf.Abs(x);
        static float Larger(float a, float b) => float.IsNaN(a) ? b : float.IsNaN(b) ? a : Mathf.Max(a, b);
        public static Band Worst(Band a, Band b) => a > b ? a : b;
    }

    // The colours of the anatomy view and the risk heat scale
    public static class AnatomyColors
    {
        // A colour from "#RRGGBB" in the standard red, green and blue colour space
        public static Color Hex(string hex)
        {
            int v = Convert.ToInt32(hex.TrimStart('#'), 16);
            return new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f, 1f);
        }

        public static readonly Color Backdrop = Hex("#0B1016"), Surface = Hex("#121921"), Surface2 = Hex("#19222C"),
            Surface3 = Hex("#212C38"), SurfaceHover = Hex("#283545"), Inset = Hex("#0E141B"), Line = Hex("#263240"),
            LineStrong = Hex("#344354"), Text = Hex("#E5ECF2"), Muted = Hex("#9AA9BA"), Faint = Hex("#66768A"),
            Accent = Hex("#4FD6FF"), AccentSoft = Hex("#223F4E"), AccentInk = Hex("#04202B"),
            Resting = Hex("#3B4A63"), Safe = Hex("#3FCF8E"), Caution = Hex("#F5B942"), High = Hex("#FF6B6B"),
            BodyBase = Hex("#4A5462"), Tissue = Hex("#1A222C"), Separation = Hex("#121921"), Bone = Hex("#D5DCE5"), BoneShade = Hex("#9AA6B4"),
            Reference = Hex("#DFF4FF"), CautionChipFill = Hex("#38372F"), CautionChipBorder = Hex("#7C6636"),
            RestingChipFill = Hex("#1E2834");

        // Anatomy shading
        public const float ShadeFrom = 0.25f, DimShare = 0.42f, ShadeGamma = 1.3f;

        public static Color Tone(Band b) => b == Band.Good ? Safe : b == Band.Warn ? Caution : b == Band.Bad ? High : Resting;

        // Whether a muscle is drawn in the resting colour
        public static bool IsResting(float involvement, Band band) => band == Band.Neutral || !(involvement >= ShadeFrom);

        // A muscle's colour
        public static Color Muscle(float involvement, Band band)
        {
            if (IsResting(involvement, band)) return Resting;
            Color tone = Tone(band);
            float t = Mathf.Pow(Mathf.Clamp01((involvement - ShadeFrom) / (1f - ShadeFrom)), ShadeGamma);
            Color dim = new Color(tone.r * DimShare, tone.g * DimShare, tone.b * DimShare, 1f);
            return Color.Lerp(dim, tone, t);
        }

        // Brightness of a colour as seen, for checks of contrast
        public static float Luminance(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        // A bone region's colour
        public static Color BoneTint(Band band) => band == Band.Neutral ? Bone : Color.Lerp(Bone, Tone(band), 0.8f);

        // Heat of a body part for the avatar's weight map
        public static float Heat(float involvement, Band band)
        {
            if (involvement < MuscleModel.RestingBelow || band == Band.Neutral) return 0f;
            float stop = band == Band.Good ? 1f / 3f : band == Band.Warn ? 2f / 3f : 1f;
            return stop - 0.12f * (1f - Mathf.Clamp01(involvement));
        }

        // The continuous heat ramp
        public static Color Ramp(float heat)
        {
            float x = Mathf.Clamp01(heat) * 3f;
            int i = Mathf.Min(2, Mathf.FloorToInt(x));
            Color a = i == 0 ? Resting : i == 1 ? Safe : Caution, b = i == 0 ? Safe : i == 1 ? Caution : High;
            return Color.Lerp(a, b, x - i);
        }
    }
}
