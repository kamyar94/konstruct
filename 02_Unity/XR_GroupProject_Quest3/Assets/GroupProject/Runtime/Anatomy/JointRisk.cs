using System;
using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject.Anatomy
{
    // The twelve joints the posture display follows, each with its own angle and band
    public enum JointId { Back, Neck, UpperArmL, UpperArmR, ElbowL, ElbowR, WristL, WristR, KneeL, KneeR, AnkleL, AnkleR }

    // One of the twelve
    public sealed class JointKind
    {
        public JointId Id;
        public string Name;
        public int Side = -1;                          // 0 left, 1 right, -1 the body's middle
        public AngleDial.Spec Spec;
        public Func<PostureInput, float> Get, GuideOf;
        public Driver Drives;
        public MuscleGroup[] Groups;
        public bool Noisy;

        public string SideLetter => Side == 0 ? "L" : Side == 1 ? "R" : "";

        // The pictogram and bands for a posture
        public AngleDial.Spec SpecFor(PostureInput p) =>
            Spec == AngleDial.Elbow && (p == null || !p.Holding) ? AngleDial.ElbowRelaxed : Spec;

        // Whether this joint drives a muscle group on a side
        public bool DrivesMuscle(MuscleGroup g, int side)
        {
            bool group = Groups != null ? Array.IndexOf(Groups, g) >= 0 : (MuscleModel.Of(g).Drivers & Drives) != 0;
            return group && (Side < 0 || side == Side || side == 2);
        }
    }

    public static class Joints
    {
        public const int Count = 12;

        public static readonly JointKind[] All =
        {
            new JointKind { Id = JointId.Back, Name = "Back bend", Spec = AngleDial.BackBend, Get = p => p.TrunkFlexion, GuideOf = p => p.GuideTrunk, Drives = Driver.TrunkFlexion | Driver.SideBendOrTwist },
            new JointKind { Id = JointId.Neck, Name = "Neck", Spec = AngleDial.Neck, Get = p => p.NeckFlexion, GuideOf = p => p.GuideNeck, Drives = Driver.NeckFlexion },
            new JointKind { Id = JointId.UpperArmL, Name = "Arm", Side = 0, Spec = AngleDial.UpperArm, Get = p => p.UpperArmFlexion[0], GuideOf = p => p.GuideUpperArm[0], Drives = Driver.UpperArmFlexion },
            new JointKind { Id = JointId.UpperArmR, Name = "Arm", Side = 1, Spec = AngleDial.UpperArm, Get = p => p.UpperArmFlexion[1], GuideOf = p => p.GuideUpperArm[1], Drives = Driver.UpperArmFlexion },
            new JointKind { Id = JointId.ElbowL, Name = "Elbow", Side = 0, Spec = AngleDial.Elbow, Get = p => p.ElbowFlexion[0], GuideOf = p => p.GuideElbow[0], Drives = Driver.ElbowFlexion },
            new JointKind { Id = JointId.ElbowR, Name = "Elbow", Side = 1, Spec = AngleDial.Elbow, Get = p => p.ElbowFlexion[1], GuideOf = p => p.GuideElbow[1], Drives = Driver.ElbowFlexion },
            new JointKind { Id = JointId.WristL, Name = "Wrist", Side = 0, Spec = AngleDial.Wrist, Get = p => p.WristDeviation[0], GuideOf = p => p.GuideWrist[0], Groups = new[] { MuscleGroup.Forearms }, Noisy = true },
            new JointKind { Id = JointId.WristR, Name = "Wrist", Side = 1, Spec = AngleDial.Wrist, Get = p => p.WristDeviation[1], GuideOf = p => p.GuideWrist[1], Groups = new[] { MuscleGroup.Forearms }, Noisy = true },
            new JointKind { Id = JointId.KneeL, Name = "Knee", Side = 0, Spec = AngleDial.Knee, Get = p => p.KneeFlexion[0], GuideOf = p => p.GuideKnee[0], Drives = Driver.KneeFlexion },
            new JointKind { Id = JointId.KneeR, Name = "Knee", Side = 1, Spec = AngleDial.Knee, Get = p => p.KneeFlexion[1], GuideOf = p => p.GuideKnee[1], Drives = Driver.KneeFlexion },
            new JointKind { Id = JointId.AnkleL, Name = "Ankle", Side = 0, Spec = AngleDial.Ankle, Get = p => p.AnkleFlexion[0], GuideOf = p => p.GuideAnkle[0], Groups = new[] { MuscleGroup.Calves, MuscleGroup.Shins } },
            new JointKind { Id = JointId.AnkleR, Name = "Ankle", Side = 1, Spec = AngleDial.Ankle, Get = p => p.AnkleFlexion[1], GuideOf = p => p.GuideAnkle[1], Groups = new[] { MuscleGroup.Calves, MuscleGroup.Shins } },
        };

        public static JointKind Of(JointId id) => All[(int)id];
    }

    // Which five of the twelve joints the display shows and in what order, riskiest on top
    public sealed class JointRanking
    {
        public const int Shown = 5;
        public const float Dwell = 1f, QuickDwell = 0.5f, BandSettle = 0.3f, Margin = 0.15f, RiseGlow = 1.4f;
        public const float ProximityWeight = 0.8f, ProximitySpan = 30f, RiseWeight = 0.5f, RiseFull = 40f, RisingShown = 15f;
        public const float RateEase = 0.25f, NoisyEase = 0.35f, HoldSeconds = 2f, HeldPenalty = 0.5f;

        readonly float[] value = new float[Joints.Count], rate = new float[Joints.Count], score = new float[Joints.Count];
        readonly double[] lastSeen = new double[Joints.Count], since = new double[Joints.Count], roseUntil = new double[Joints.Count];
        readonly Band[] band = new Band[Joints.Count], settledBand = new Band[Joints.Count], pendingBand = new Band[Joints.Count];
        readonly double[] pendingSince = new double[Joints.Count];
        readonly bool[] rising = new bool[Joints.Count], held = new bool[Joints.Count];
        readonly List<JointId> order = new List<JointId>(Shown);
        readonly List<JointId> sorted = new List<JointId>(Joints.Count), want = new List<JointId>(Shown);
        double now = double.NegativeInfinity, lastChange = double.NegativeInfinity;
        Comparison<JointId> byScore;

        public JointRanking()
        {
            byScore = (a, b) => { int c = score[(int)b].CompareTo(score[(int)a]); return c != 0 ? c : ((int)a).CompareTo((int)b); };
            Reset();
        }

        // The joints shown, top to bottom
        public IReadOnlyList<JointId> Order => order;
        public int SlotOf(JointId id) => order.IndexOf(id);
        public bool IsShown(JointId id) => order.Contains(id);
        public float Value(JointId id) => value[(int)id];
        public float Rate(JointId id) => rate[(int)id];
        public float Score(JointId id) => score[(int)id];
        public Band BandOf(JointId id) => band[(int)id];
        public bool Rising(JointId id) => rising[(int)id];
        public bool Held(JointId id) => held[(int)id];
        public float Glow(JointId id, double at) => Mathf.Clamp01((float)((roseUntil[(int)id] - at) / RiseGlow));

        public void Reset()
        {
            for (int i = 0; i < Joints.Count; i++)
            {
                value[i] = float.NaN;
                rate[i] = 0f;
                score[i] = -1f;
                band[i] = settledBand[i] = pendingBand[i] = Band.Neutral;
                rising[i] = held[i] = false;
                lastSeen[i] = since[i] = roseUntil[i] = pendingSince[i] = double.NegativeInfinity;
            }
            order.Clear();
            now = lastChange = double.NegativeInfinity;
        }

        // Reads the posture at time t, scores every joint and updates the ranking
        public void Update(PostureInput p, double t, bool guides = true)
        {
            float dt = double.IsNegativeInfinity(now) ? 0f : (float)Math.Max(0.0, Math.Min(0.5, t - now));
            now = t;
            bool any = false;
            for (int i = 0; i < Joints.Count; i++)
            {
                var j = Joints.All[i];
                float raw = p != null && p.HasBody ? j.Get(p) : float.NaN;
                float before = value[i];
                if (!float.IsNaN(raw))
                {
                    lastSeen[i] = t;
                    held[i] = false;
                    value[i] = float.IsNaN(before) || dt <= 0f || !j.Noisy ? raw : Mathf.Lerp(before, raw, 1f - Mathf.Exp(-dt / NoisyEase));
                }
                else if (!float.IsNaN(before) && j.Noisy && t - lastSeen[i] <= HoldSeconds && p != null && p.HasBody) held[i] = true;
                else
                {
                    value[i] = float.NaN;
                    held[i] = false;
                }
                float v = value[i];
                if (!float.IsNaN(before) && !float.IsNaN(v) && dt > 0f && !held[i])
                    rate[i] = Mathf.Lerp(rate[i], (v - before) / dt, 1f - Mathf.Exp(-dt / RateEase));
                else if (float.IsNaN(v) || held[i]) rate[i] = 0f;
                float g = guides && p != null ? j.GuideOf(p) : float.NaN;
                if (float.IsNaN(v))
                {
                    score[i] = -1f;
                    band[i] = Band.Neutral;
                    rising[i] = false;
                    continue;
                }
                any = true;
                score[i] = ScoreOf(j.SpecFor(p), v, g, rate[i], out band[i], out rising[i]) - (held[i] ? HeldPenalty : 0f);
                if (held[i]) rising[i] = false;
                Settle(i, t);
            }
            if (any) Rank(t);
        }

        void Settle(int i, double t)
        {
            if (band[i] == settledBand[i] || settledBand[i] == Band.Neutral)
            {
                settledBand[i] = band[i];
                pendingBand[i] = band[i];
                return;
            }
            if (band[i] != pendingBand[i])
            {
                pendingBand[i] = band[i];
                pendingSince[i] = t;
            }
            else if (t - pendingSince[i] >= BandSettle) settledBand[i] = band[i];
        }

        public Band SettledBandOf(JointId id) => settledBand[(int)id];

        // Whether the cards stand against the bands
        bool OutOfBandOrder()
        {
            for (int a = 0; a < order.Count; a++)
                for (int b = a + 1; b < order.Count; b++)
                    if (Level(settledBand[(int)order[b]]) > Level(settledBand[(int)order[a]])) return true;
            int weakest = Level(settledBand[(int)order[0]]);
            foreach (var id in order) weakest = Math.Min(weakest, Level(settledBand[(int)id]));
            for (int i = 0; i < Joints.Count; i++)
                if (!order.Contains((JointId)i) && Level(settledBand[i]) > weakest) return true;
            return false;
        }

        void Rank(double t)
        {
            sorted.Clear();
            for (int i = 0; i < Joints.Count; i++) sorted.Add((JointId)i);
            sorted.Sort(byScore);
            if (order.Count == 0)
            {
                for (int i = 0; i < Shown; i++)
                {
                    order.Add(sorted[i]);
                    since[(int)sorted[i]] = t;
                }
                lastChange = t;
                return;
            }
            bool quick = OutOfBandOrder();
            float wait = quick ? QuickDwell : Dwell;
            if (t - lastChange < wait) return;
            bool changed = false;
            foreach (var cand in sorted)
            {
                if (order.Contains(cand)) continue;
                int weakest = 0;
                for (int k = 1; k < order.Count; k++) if (score[(int)order[k]] < score[(int)order[weakest]]) weakest = k;
                var out_ = order[weakest];
                if (score[(int)cand] > score[(int)out_] + Margin && t - since[(int)out_] >= wait)
                {
                    order[weakest] = cand;
                    since[(int)cand] = t;
                    roseUntil[(int)cand] = t + RiseGlow;
                    changed = true;
                }
                else break;
            }
            want.Clear();
            want.AddRange(order);
            want.Sort(byScore);
            bool differs = false;
            for (int k = 0; k < want.Count; k++)
                if (want[k] != order[k] && score[(int)want[k]] > score[(int)order[k]] + Margin) { differs = true; break; }
            if (differs)
            {
                for (int k = 0; k < want.Count; k++)
                    if (k < order.IndexOf(want[k])) roseUntil[(int)want[k]] = t + RiseGlow;
                order.Clear();
                order.AddRange(want);
                changed = true;
            }
            if (changed) lastChange = t;
        }

        static int Level(Band b) => b == Band.Good ? 1 : b == Band.Warn ? 2 : b == Band.Bad ? 3 : 0;

        // The score of one angle
        public static float ScoreOf(AngleDial.Spec spec, float v, float guide, float rate, out Band b, out bool risingNow)
        {
            v = Mathf.Clamp(v, spec.Min, spec.Max);
            b = AngleDial.BandOf(spec, v, guide);
            int level = Level(b);
            float distWorse = float.PositiveInfinity, dirWorse = 0f, distBetter = float.PositiveInfinity, dirBetter = 0f;
            if (spec.KneeRule && !float.IsNaN(guide))
            {
                float d = Mathf.Abs(v - guide), away = v >= guide ? 1f : -1f;
                if (d <= 15f) { distWorse = 15f - d; dirWorse = away; }
                else if (d <= 30f) { distWorse = 30f - d; dirWorse = away; distBetter = d - 15f; dirBetter = -away; }
                else { distBetter = d - 30f; dirBetter = -away; }
            }
            else
            {
                foreach (var (from, to, bb) in spec.Bands)
                {
                    int l = Level(bb);
                    if (l == level) continue;
                    float d = v < from ? from - v : v > to ? v - to : 0f;
                    float dir = v < from ? 1f : -1f;
                    if (l > level && d < distWorse) { distWorse = d; dirWorse = dir; }
                    if (l < level && d < distBetter) { distBetter = d; dirBetter = dir; }
                }
            }
            float proximity, toward;
            if (!float.IsPositiveInfinity(distWorse))
            {
                proximity = 1f - Mathf.Min(distWorse, ProximitySpan) / ProximitySpan;
                toward = Mathf.Max(0f, rate * dirWorse);
            }
            else if (level == 3)
            {
                proximity = float.IsPositiveInfinity(distBetter) ? 1f : Mathf.Min(distBetter, ProximitySpan) / ProximitySpan;
                toward = float.IsPositiveInfinity(distBetter) ? 0f : Mathf.Max(0f, -rate * dirBetter);
            }
            else
            {
                proximity = 0f;
                toward = 0f;
            }
            risingNow = toward > RisingShown;
            return level + ProximityWeight * proximity + RiseWeight * Mathf.Min(1f, toward / RiseFull);
        }
    }
}
