using System;
using UnityEngine;
using XRE.GroupProject.Anatomy;

namespace XRE.GroupProject
{
    // How hard each muscle group of one body works, as the heat the avatar shows
    public sealed class HeatModel
    {
        public const float Hysteresis = MuscleModel.HysteresisDegrees, EaseSeconds = 0.25f, UpdateSeconds = 0.1f,
            IntensitySpan = 0.04f;
        // The muscle model's own lowest involvement worth counting
        public const float RestingBelow = MuscleModel.RestingBelow;
        public const float KneeGuideSafe = 15f, KneeGuideCaution = 30f;

        public readonly float[] Involvement = new float[HeatRegions.Count];
        public readonly Band[] Bands = new Band[HeatRegions.Count];
        public readonly float[] Target = new float[HeatRegions.Count];
        public readonly float[] Heat = new float[HeatRegions.Count];

        readonly MuscleModel muscles = new MuscleModel();
        readonly PostureInput input = new PostureInput();
        double lastEvaluated = double.NegativeInfinity;

        // The muscle model the heat is read from
        public MuscleModel Muscles => muscles;
        public Band NeckBand => muscles.BandOf(MuscleGroup.Neck, 0);
        public Band TrunkBand => muscles.BandOf(MuscleGroup.ErectorSpinae, 0);
        public Band KneeBand(int side) => muscles.BandOf(MuscleGroup.Quadriceps, side);

        public float Hottest
        {
            get
            {
                float h = 0f;
                for (int i = 0; i < Heat.Length; i++) h = Mathf.Max(h, Heat[i]);
                return h;
            }
        }

        public static float C(float x) => Mathf.Clamp01(x);

        // Whether a group with this involvement and band rests
        public static bool Resting(Band band, float involvement) =>
            float.IsNaN(involvement) || AnatomyColors.IsResting(involvement, band);

        public static float Shade(float involvement) =>
            Mathf.Pow(Mathf.Clamp01((involvement - AnatomyColors.ShadeFrom) / (1f - AnatomyColors.ShadeFrom)), AnatomyColors.ShadeGamma);

        // The ramp position of a group with this band and involvement
        public static float HeatOf(Band band, float involvement)
        {
            if (Resting(band, involvement)) return 0f;
            float i = Mathf.Clamp01(involvement);
            if (band == Band.Good) return HeatPalette.SafeFrom * (0.25f + 0.75f * Shade(i));
            return HeatPalette.Stop(band) - IntensitySpan * (1f - i);
        }

        public static Band KneeGuideBand(float deviation) =>
            deviation <= KneeGuideSafe ? Band.Good : deviation <= KneeGuideCaution ? Band.Warn : Band.Bad;

        public static Band Hold(Func<float, Band> bandOf, float v, Band previous)
        {
            Band now = bandOf(v);
            if (now == previous || previous == Band.Neutral) return now;
            if (bandOf(v - Hysteresis) == previous || bandOf(v + Hysteresis) == previous) return previous;
            return now;
        }

        // Works out the targets 10 times a second and eases the shown heat every call
        public void Update(BodyAngles a, bool holding, BodyAngles guide, double now, float dt)
        {
            if (now - lastEvaluated >= UpdateSeconds || now < lastEvaluated)
            {
                Evaluate(a, holding, guide);
                lastEvaluated = now;
            }
            Ease(dt);
        }

        // No body
        public void Rest(float dt)
        {
            Array.Clear(Target, 0, Target.Length);
            Array.Clear(Involvement, 0, Involvement.Length);
            Array.Clear(Bands, 0, Bands.Length);
            muscles.Reset();
            lastEvaluated = double.NegativeInfinity;
            Ease(dt);
        }

        public void Ease(float dt)
        {
            float k = dt <= 0f ? 0f : 1f - Mathf.Exp(-dt / EaseSeconds);
            for (int i = 0; i < Heat.Length; i++) Heat[i] += (Target[i] - Heat[i]) * k;
        }

        public void Snap() => Array.Copy(Target, Heat, Heat.Length);

        // The involvement, band and target heat of every region from one moment's angles
        public void Evaluate(BodyAngles a, bool holding, BodyAngles guide)
        {
            input.Set(a, guide, holding);
            Evaluate(input);
        }

        // The same from the posture display's input
        public void Evaluate(PostureInput p)
        {
            muscles.Evaluate(p);
            Set(HeatRegion.Rest, 0f, Band.Neutral);
            // Centre regions
            From(HeatRegion.NeckFront, MuscleGroup.Neck, 2);
            From(HeatRegion.LowerBack, MuscleGroup.ErectorSpinae, 2);
            float abs = HeatOf(muscles.BandOf(MuscleGroup.Abdominals, 2), muscles.InvolvementOf(MuscleGroup.Abdominals, 2));
            float obl = HeatOf(muscles.BandOf(MuscleGroup.Obliques, 2), muscles.InvolvementOf(MuscleGroup.Obliques, 2));
            From(HeatRegion.Abdominals, obl > abs ? MuscleGroup.Obliques : MuscleGroup.Abdominals, 2);
            for (int s = 0; s < 2; s++)
            {
                From(HeatRegions.Side(HeatRegion.TrapeziusLeft, s), MuscleGroup.Trapezius, s);
                From(HeatRegions.Side(HeatRegion.DeltoidLeft, s), MuscleGroup.Deltoids, s);
                From(HeatRegions.Side(HeatRegion.ChestLeft, s), MuscleGroup.Pectorals, s);
                From(HeatRegions.Side(HeatRegion.BicepsLeft, s), MuscleGroup.Biceps, s);
                From(HeatRegions.Side(HeatRegion.TricepsLeft, s), MuscleGroup.Triceps, s);
                From(HeatRegions.Side(HeatRegion.ForearmLeft, s), MuscleGroup.Forearms, s);
                From(HeatRegions.Side(HeatRegion.UpperBackLeft, s), MuscleGroup.Latissimus, s);
                From(HeatRegions.Side(HeatRegion.GlutealLeft, s), MuscleGroup.Gluteals, s);
                From(HeatRegions.Side(HeatRegion.HamstringLeft, s), MuscleGroup.Hamstrings, s);
                From(HeatRegions.Side(HeatRegion.QuadricepsLeft, s), MuscleGroup.Quadriceps, s);
                From(HeatRegions.Side(HeatRegion.AdductorLeft, s), MuscleGroup.Adductors, s);
                From(HeatRegions.Side(HeatRegion.CalfLeft, s), MuscleGroup.Calves, s);
                From(HeatRegions.Side(HeatRegion.ShinLeft, s), MuscleGroup.Shins, s);
            }
            for (int s = 0; s < 2; s++)
            {
                int ub = (int)HeatRegions.Side(HeatRegion.UpperBackLeft, s), tr = (int)HeatRegions.Side(HeatRegion.TrapeziusLeft, s);
                Target[ub] = Mathf.Max(Target[ub], Target[tr]);
            }
        }

        // The muscle group whose involvement and band a region shows
        public static MuscleGroup GroupOf(HeatRegion region)
        {
            switch (region)
            {
                case HeatRegion.NeckFront: return MuscleGroup.Neck;
                case HeatRegion.Abdominals: return MuscleGroup.Abdominals;
                case HeatRegion.LowerBack: return MuscleGroup.ErectorSpinae;
                case HeatRegion.TrapeziusLeft: case HeatRegion.TrapeziusRight: return MuscleGroup.Trapezius;
                case HeatRegion.DeltoidLeft: case HeatRegion.DeltoidRight: return MuscleGroup.Deltoids;
                case HeatRegion.ChestLeft: case HeatRegion.ChestRight: return MuscleGroup.Pectorals;
                case HeatRegion.BicepsLeft: case HeatRegion.BicepsRight: return MuscleGroup.Biceps;
                case HeatRegion.TricepsLeft: case HeatRegion.TricepsRight: return MuscleGroup.Triceps;
                case HeatRegion.ForearmLeft: case HeatRegion.ForearmRight: return MuscleGroup.Forearms;
                case HeatRegion.UpperBackLeft: case HeatRegion.UpperBackRight: return MuscleGroup.Latissimus;
                case HeatRegion.GlutealLeft: case HeatRegion.GlutealRight: return MuscleGroup.Gluteals;
                case HeatRegion.HamstringLeft: case HeatRegion.HamstringRight: return MuscleGroup.Hamstrings;
                case HeatRegion.QuadricepsLeft: case HeatRegion.QuadricepsRight: return MuscleGroup.Quadriceps;
                case HeatRegion.AdductorLeft: case HeatRegion.AdductorRight: return MuscleGroup.Adductors;
                case HeatRegion.CalfLeft: case HeatRegion.CalfRight: return MuscleGroup.Calves;
                case HeatRegion.ShinLeft: case HeatRegion.ShinRight: return MuscleGroup.Shins;
                default: return MuscleGroup.Neck;
            }
        }

        // The side of the muscle model a region reads
        public static int SideOf(HeatRegion region) =>
            (int)region < HeatRegions.FirstPaired ? 2 : HeatRegions.IsRight(region) ? 1 : 0;

        void From(HeatRegion region, MuscleGroup group, int side) =>
            Set(region, muscles.InvolvementOf(group, side), muscles.BandOf(group, side));

        void Set(HeatRegion region, float involvement, Band band)
        {
            int i = (int)region;
            Involvement[i] = involvement;
            Bands[i] = Resting(band, involvement) ? Band.Neutral : band;
            Target[i] = HeatOf(band, involvement);
        }
    }
}
