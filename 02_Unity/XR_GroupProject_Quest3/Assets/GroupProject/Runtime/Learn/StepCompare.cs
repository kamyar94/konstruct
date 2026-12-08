using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using XRE.GroupProject.Anatomy;

namespace XRE.GroupProject
{
    // The joints a try is compared on, in the order they are named
    public enum CompareJoint { Back, Knees, Neck, Arms }

    // A recording's angles frame by frame
    public sealed class AngleSeries
    {
        public const int JointCount = 4;

        public readonly float[] T;
        public readonly float[][] Values;
        public readonly float[] Pelvis;

        public int Count => T.Length;
        public float Duration => T.Length > 0 ? T[T.Length - 1] : 0f;

        public AngleSeries(float[] t, float[][] values, float[] pelvis = null)
        {
            T = t ?? new float[0];
            Values = values ?? new float[JointCount][];
            for (int j = 0; j < JointCount; j++)
                if (Values[j] == null || Values[j].Length != T.Length) Values[j] = Enumerable.Repeat(float.NaN, T.Length).ToArray();
            Pelvis = pelvis != null && pelvis.Length == T.Length ? pelvis : Enumerable.Repeat(float.NaN, T.Length).ToArray();
        }

        public float[] Of(CompareJoint j) => Values[(int)j];

        public static AngleSeries Of(IList<RecordedFrame> frames)
        {
            int n = frames?.Count ?? 0;
            var t = new float[n];
            var v = new float[JointCount][];
            for (int j = 0; j < JointCount; j++) v[j] = new float[n];
            var pelvis = new float[n];
            var angles = new BodyAngles();
            var quality = new JointQuality[KJ.Count];
            for (int i = 0; i < n; i++)
            {
                var f = frames[i];
                t[i] = f.t;
                for (int k = 0; k < KJ.Count; k++) quality[k] = f.States[k] == 0 ? JointQuality.Lost : JointQuality.Ok;
                var ground = new Ground(f.Floor, f.Joints);
                JointAngles.Compute(f.Joints, quality, ground.Up, angles);
                v[(int)CompareJoint.Back][i] = angles.TrunkFlexion.Valid ? angles.TrunkFlexion.Value : float.NaN;
                v[(int)CompareJoint.Knees][i] = angles.PeakKnee();
                v[(int)CompareJoint.Neck][i] = angles.NeckFlexion.Valid ? angles.NeckFlexion.Value : float.NaN;
                v[(int)CompareJoint.Arms][i] = Larger(angles.UpperArmFlexion[0], angles.UpperArmFlexion[1]);
                pelvis[i] = f.States[KJ.SpineBase] != 0 ? ground.Height(f.Joints[KJ.SpineBase]) : float.NaN;
            }
            return new AngleSeries(t, v, pelvis);
        }

        static float Larger(Angle a, Angle b)
        {
            if (a.Valid && b.Valid) return Mathf.Max(a.Value, b.Value);
            return a.Valid ? a.Value : b.Valid ? b.Value : float.NaN;
        }

        // The joint's angle at a fractional frame, between the two frames around it
        public float At(CompareJoint j, float index) => StepCompare.Lerp(Of(j), index);
    }

    // One joint of a try against the correct way
    public sealed class JointDifference
    {
        public CompareJoint Joint;
        public bool Has;                      // the try saw the joint
        public bool HasCorrect;
        public float Value = float.NaN, Correct = float.NaN, Excess = float.NaN;
        public float At;                      // seconds into the try
        public float Beyond = float.NaN;
        public float BeyondAt;
        public string Phase = "";
    }

    // A moment of the timeline where the try is furthest from the correct way
    public struct TimelineMark
    {
        public float At;
        public CompareJoint Joint;
        public float Difference;
        public bool High;

        public UiTone Tone => High ? UiTone.High : UiTone.Caution;
    }

    // A try compared with the correct way
    public sealed class StepComparison
    {
        public readonly JointDifference[] Joints = new JointDifference[AngleSeries.JointCount];
        public CompareJoint Picked;
        public bool Noticeable;
        public bool HasCorrect;
        public bool Tracked;
        public float Duration;
        public string Sentence = "", Second;
        public bool SecondGood;
        public UiTone Tone = UiTone.Resting;
        public string StartSentence = "";
        public readonly List<TimelineMark> Marks = new List<TimelineMark>();

        public JointDifference this[CompareJoint j] => Joints[(int)j];

        public IEnumerable<string> Sentences
        {
            get
            {
                if (!string.IsNullOrEmpty(Sentence)) yield return Sentence;
                if (!string.IsNullOrEmpty(Second)) yield return Second;
            }
        }
    }

    // A try against the correct way, as plain arithmetic
    public static class StepCompare
    {
        public const float NoticeDegrees = 10f;
        public const float KneeCloseDegrees = 15f;
        public const float HighDifference = 30f;
        public const float SameDegrees = 3f;
        public const float MarkSpacingSeconds = 0.6f;
        public const int MaxMarks = 5;
        const float PhaseSpeed = 0.08f;

        public static readonly CompareJoint[] Order = { CompareJoint.Back, CompareJoint.Knees, CompareJoint.Neck, CompareJoint.Arms };

        // How a joint's peak is named in a try's record and on screen
        public static string NameOf(CompareJoint j) =>
            j == CompareJoint.Back ? "Back bend" : j == CompareJoint.Knees ? "Knee bend" : j == CompareJoint.Neck ? "Neck bend" : "Arm lift";

        // Whether bending further than the correct way is what counts
        public static bool MoreIsWorse(CompareJoint j) => j != CompareJoint.Knees;

        // The fractional frame shown at a time into a recording
        public static float IndexAtTime(IList<float> times, float t)
        {
            int n = times?.Count ?? 0;
            if (n == 0) return 0f;
            if (t <= times[0]) return 0f;
            if (t >= times[n - 1]) return n - 1;
            int lo = 0, hi = n - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (times[mid] <= t) lo = mid; else hi = mid;
            }
            float span = times[hi] - times[lo];
            return lo + (span > 1e-5f ? Mathf.Clamp01((t - times[lo]) / span) : 0f);
        }

        public static float IndexAtTime(IList<RecordedFrame> frames, float t) => IndexAtTime(TimesOf(frames), t);

        public static float[] TimesOf(IList<RecordedFrame> frames)
        {
            int n = frames?.Count ?? 0;
            var t = new float[n];
            for (int i = 0; i < n; i++) t[i] = frames[i].t;
            return t;
        }

        public static float TimeAtIndex(IList<float> times, float index)
        {
            int n = times?.Count ?? 0;
            if (n == 0) return 0f;
            int i = Mathf.Clamp(Mathf.FloorToInt(index), 0, n - 1), j = Mathf.Min(i + 1, n - 1);
            return Mathf.Lerp(times[i], times[j], Mathf.Clamp01(index - i));
        }

        public static float TimeAtIndex(IList<RecordedFrame> frames, float index)
        {
            int n = frames?.Count ?? 0;
            if (n == 0) return 0f;
            int i = Mathf.Clamp(Mathf.FloorToInt(index), 0, n - 1), j = Mathf.Min(i + 1, n - 1);
            return Mathf.Lerp(frames[i].t, frames[j].t, Mathf.Clamp01(index - i));
        }

        // A value at a fractional frame, between the frames around it
        public static float Lerp(float[] values, float index)
        {
            int n = values?.Length ?? 0;
            if (n == 0) return float.NaN;
            int i = Mathf.Clamp(Mathf.FloorToInt(index), 0, n - 1), j = Mathf.Min(i + 1, n - 1);
            float a = values[i], b = values[j], f = Mathf.Clamp01(index - i);
            if (float.IsNaN(a)) return f >= 0.5f || i == j ? b : float.NaN;
            if (float.IsNaN(b)) return f < 0.5f ? a : float.NaN;
            return Mathf.Lerp(a, b, f);
        }

        // For each of the try's frames, the correct way's frame at the same point of the step
        public static float[] Align(IList<RecordedFrame> tryFrames, IList<RecordedFrame> correct)
        {
            int n = tryFrames?.Count ?? 0;
            var map = new float[n];
            if (n == 0 || correct == null || correct.Count == 0) return map;
            var tracker = new PaceTracker(correct, FramesPerSecond(correct));
            var x = new float[PoseFeatures.Count];
            var valid = new bool[PoseFeatures.Count];
            for (int i = 0; i < n; i++)
            {
                var f = tryFrames[i];
                PoseFeatures.Compute(f.Joints, f.States, f.Floor, x, valid);
                float dt = i == 0 ? 1f / 30f : Mathf.Clamp(f.t - tryFrames[i - 1].t, 0.001f, 0.5f);
                tracker.Update(x, valid, dt);
                map[i] = Mathf.Clamp(tracker.Index, i > 0 ? map[i - 1] : 0f, correct.Count - 1);
            }
            return map;
        }

        // The correct way's frame matched to a fractional frame of the try
        public static float AlignedIndex(float[] align, float tryIndex)
        {
            if (align == null || align.Length == 0) return tryIndex;
            int i = Mathf.Clamp(Mathf.FloorToInt(tryIndex), 0, align.Length - 1), j = Mathf.Min(i + 1, align.Length - 1);
            return Mathf.Lerp(align[i], align[j], Mathf.Clamp01(tryIndex - i));
        }

        static float FramesPerSecond(IList<RecordedFrame> frames)
        {
            if (frames.Count < 2) return 30f;
            float span = frames[frames.Count - 1].t - frames[0].t;
            return span > 0.1f ? (frames.Count - 1) / span : 30f;
        }

        public static StepComparison Compare(IList<RecordedFrame> tryFrames, IList<RecordedFrame> correct, StepComparison last = null)
        {
            var align = Align(tryFrames, correct);
            return Compare(AngleSeries.Of(tryFrames), AngleSeries.Of(correct), align, last);
        }

        public static StepComparison Compare(AngleSeries tri, AngleSeries correct, float[] align, StepComparison last = null)
        {
            var c = new StepComparison { Duration = tri != null ? tri.Duration : 0f };
            bool hasCorrect = correct != null && correct.Count > 0;
            for (int j = 0; j < AngleSeries.JointCount; j++) c.Joints[j] = Difference(tri, hasCorrect ? correct : null, align, (CompareJoint)j);
            c.Tracked = c.Joints.Any(d => d.Has);
            c.HasCorrect = c.Joints.Any(d => d.HasCorrect);
            Pick(c);
            Write(c, last);
            Mark(c, tri, hasCorrect ? correct : null, align);
            return c;
        }

        static JointDifference Difference(AngleSeries tri, AngleSeries correct, float[] align, CompareJoint joint)
        {
            var d = new JointDifference { Joint = joint };
            if (tri == null || tri.Count == 0) return d;
            var v = tri.Of(joint);
            int peak = -1, far = -1, beyond = -1;
            float farDiff = float.NegativeInfinity, beyondDiff = float.NegativeInfinity;
            for (int i = 0; i < tri.Count; i++)
            {
                if (float.IsNaN(v[i])) continue;
                if (peak < 0 || v[i] > v[peak]) peak = i;
                if (correct == null) continue;
                float cv = correct.At(joint, AlignedIndex(align, i));
                if (float.IsNaN(cv)) continue;
                float diff = v[i] - cv, abs = Mathf.Abs(diff);
                if (abs > farDiff) { farDiff = abs; far = i; }
                float past = MoreIsWorse(joint) ? diff : abs;
                if (past > beyondDiff) { beyondDiff = past; beyond = i; }
            }
            if (peak < 0) return d;
            d.Has = true;
            int at = MoreIsWorse(joint) || far < 0 ? peak : far;
            d.Value = v[at];
            d.At = tri.T[at];
            d.Phase = PhaseAt(tri, at);
            if (correct != null)
            {
                float cv = correct.At(joint, AlignedIndex(align, at));
                if (!float.IsNaN(cv))
                {
                    d.HasCorrect = true;
                    d.Correct = cv;
                    d.Excess = MoreIsWorse(joint) ? d.Value - cv : Mathf.Abs(d.Value - cv);
                }
                if (beyond >= 0)
                {
                    d.Beyond = Mathf.Max(0f, beyondDiff);
                    d.BeyondAt = tri.T[beyond];
                }
            }
            return d;
        }

        static string PhaseAt(AngleSeries s, int i)
        {
            if (s.Count < 3) return "";
            int a = i, b = i;
            while (a > 0 && s.T[i] - s.T[a] < 0.15f) a--;
            while (b < s.Count - 1 && s.T[b] - s.T[i] < 0.15f) b++;
            float pa = s.Pelvis[a], pb = s.Pelvis[b], dt = s.T[b] - s.T[a];
            if (float.IsNaN(pa) || float.IsNaN(pb) || dt < 0.05f) return "";
            float speed = (pb - pa) / dt;
            if (speed < -PhaseSpeed) return "as you went down";
            if (speed > PhaseSpeed) return "as you lifted";
            float low = float.PositiveInfinity, high = float.NegativeInfinity;
            foreach (float p in s.Pelvis)
                if (!float.IsNaN(p)) { low = Mathf.Min(low, p); high = Mathf.Max(high, p); }
            float here = s.Pelvis[i];
            return !float.IsNaN(here) && high - low > 0.15f && here - low < 0.05f ? "at the bottom" : "";
        }

        static void Pick(StepComparison c)
        {
            bool Notices(CompareJoint j) => c[j].HasCorrect && c[j].Excess >= NoticeDegrees;
            if (Notices(CompareJoint.Back)) { c.Picked = CompareJoint.Back; c.Noticeable = true; return; }
            if (Notices(CompareJoint.Knees)) { c.Picked = CompareJoint.Knees; c.Noticeable = true; return; }
            CompareJoint? other = null;
            foreach (var j in new[] { CompareJoint.Neck, CompareJoint.Arms })
                if (Notices(j) && (other == null || c[j].Excess > c[other.Value].Excess)) other = j;
            if (other != null) { c.Picked = other.Value; c.Noticeable = true; return; }
            c.Noticeable = false;
            c.Picked = Order.FirstOrDefault(j => c[j].Has);
        }

        static string Deg(float v) => UiCopy.Degrees(v);

        public static string ForSpeech(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            text = System.Text.RegularExpressions.Regex.Replace(text, @"(\d)°", "$1 degrees");
            return System.Text.RegularExpressions.Regex.Replace(text, @"(\d) s\b", "$1 seconds");
        }
        static string Sec(float s) => $"{s:0.0} s";

        static void Write(StepComparison c, StepComparison last)
        {
            if (!c.Tracked)
            {
                c.Sentence = "Your body was not tracked during this try.";
                c.StartSentence = "Last time your body was not tracked.";
                c.Tone = UiTone.Resting;
                return;
            }
            var d = c[c.Picked];
            string core = c.Picked == CompareJoint.Knees && d.HasCorrect
                ? $"Knee bend was {Deg(d.Value)} at {Sec(d.At)}"
                : $"{NameOf(c.Picked)} peaked at {Deg(d.Value)} at {Sec(d.At)}";
            if (d.HasCorrect) core += $" (correct {Deg(d.Correct)})";
            string versus = Versus(d, last);
            c.Sentence = core + (versus.Length > 0 ? ": " + versus : "") + ".";
            c.Tone = ToneOf(c);
            c.StartSentence = StartLine(c);
            WriteSecond(c);
        }

        static string Versus(JointDifference d, StepComparison last)
        {
            if (last == null || !last.Tracked) return "";
            var before = last[d.Joint];
            if (before == null || !before.Has) return "";
            float now, then;
            if (d.HasCorrect && before.HasCorrect) { now = d.Excess; then = before.Excess; }
            else if (MoreIsWorse(d.Joint)) { now = d.Value; then = before.Value; }
            else return "";
            string word = now < then - SameDegrees ? "better than" : now > then + SameDegrees ? "worse than" : "the same as";
            return $"{word} last time ({Deg(before.Value)})";
        }

        // The tone of the step end's card
        static UiTone ToneOf(StepComparison c)
        {
            var d = c[c.Picked];
            if (!c.Noticeable) return UiTone.Safe;
            switch (c.Picked)
            {
                case CompareJoint.Back: return UiKit.ToneOf(JointAngles.TrunkFlexionBand(d.Value));
                case CompareJoint.Knees: return UiKit.ToneOf(MuscleModel.KneeMatchBand(d.Value, d.Correct));
                case CompareJoint.Neck: return UiKit.ToneOf(JointAngles.NeckBand(d.Value));
                default: return UiKit.ToneOf(JointAngles.UpperArmFlexionBand(d.Value));
            }
        }

        // What the next try's step start says about this try
        static string StartLine(StepComparison c)
        {
            var d = c[c.Picked];
            string phase = d.Phase.Length > 0 ? " " + d.Phase : "";
            if (!c.HasCorrect)
            {
                return c.Picked == CompareJoint.Arms ? $"Last time your arms rose to {Deg(d.Value)} at most."
                    : $"Last time your {Subject(c.Picked)} bent to {Deg(d.Value)} at most.";
            }
            if (!c.Noticeable) return "Last time you stayed close to the correct way all through.";
            switch (c.Picked)
            {
                case CompareJoint.Back:
                    return $"Last time your back bent to {Deg(d.Value)}{phase}; the correct way keeps it near {Deg(d.Correct)}.";
                case CompareJoint.Knees:
                    return d.Value < d.Correct
                        ? $"Last time your knees bent only to {Deg(d.Value)}{phase}; the correct way bends them to {Deg(d.Correct)}."
                        : $"Last time your knees bent to {Deg(d.Value)}{phase}; the correct way bends them to {Deg(d.Correct)}.";
                case CompareJoint.Neck:
                    return $"Last time your neck bent to {Deg(d.Value)}{phase}; the correct way keeps it near {Deg(d.Correct)}.";
                default:
                    return $"Last time your arms rose to {Deg(d.Value)}{phase}; the correct way keeps them near {Deg(d.Correct)}.";
            }
        }

        static string Subject(CompareJoint j) => j == CompareJoint.Back ? "back" : j == CompareJoint.Knees ? "knees" : "neck";

        // The second sentence
        static void WriteSecond(StepComparison c)
        {
            c.Second = null;
            c.SecondGood = false;
            if (c.Picked == CompareJoint.Knees)
            {
                var back = c[CompareJoint.Back];
                if (!back.HasCorrect || float.IsNaN(back.Beyond)) return;
                if (back.Beyond < NoticeDegrees)
                {
                    c.Second = $"Back bend within {Deg(Mathf.Max(1f, back.Beyond))} of the correct way all through.";
                    c.SecondGood = true;
                }
                else c.Second = $"Back bend up to {Deg(back.Beyond)} past the correct way at {Sec(back.BeyondAt)}.";
                return;
            }
            var knees = c[CompareJoint.Knees];
            if (!knees.HasCorrect || float.IsNaN(knees.Beyond)) return;
            if (knees.Beyond <= KneeCloseDegrees)
            {
                c.Second = $"Knees within {Deg(Mathf.Max(1f, knees.Beyond))} of the correct way all through.";
                c.SecondGood = true;
            }
            else c.Second = $"Knees up to {Deg(knees.Beyond)} from the correct way at {Sec(knees.BeyondAt)}.";
        }

        // The moments the try is furthest from the correct way
        static void Mark(StepComparison c, AngleSeries tri, AngleSeries correct, float[] align)
        {
            c.Marks.Clear();
            if (tri == null || correct == null || tri.Count == 0) return;
            var back = tri.Of(CompareJoint.Back);
            var knees = tri.Of(CompareJoint.Knees);
            float[] score = new float[tri.Count];
            var marks = new TimelineMark?[tri.Count];
            for (int i = 0; i < tri.Count; i++)
            {
                float k = AlignedIndex(align, i);
                TimelineMark? best = null;
                float cb = correct.At(CompareJoint.Back, k);
                if (!float.IsNaN(back[i]) && !float.IsNaN(cb) && back[i] - cb >= NoticeDegrees)
                    best = new TimelineMark { At = tri.T[i], Joint = CompareJoint.Back, Difference = back[i] - cb, High = JointAngles.TrunkFlexionBand(back[i]) == Band.Bad };
                float ck = correct.At(CompareJoint.Knees, k);
                if (!float.IsNaN(knees[i]) && !float.IsNaN(ck) && Mathf.Abs(knees[i] - ck) > KneeCloseDegrees)
                {
                    float diff = Mathf.Abs(knees[i] - ck);
                    if (best == null || diff > best.Value.Difference)
                        best = new TimelineMark { At = tri.T[i], Joint = CompareJoint.Knees, Difference = diff, High = diff > HighDifference };
                }
                marks[i] = best;
                score[i] = best?.Difference ?? 0f;
            }
            foreach (int i in Enumerable.Range(0, tri.Count).Where(i => marks[i] != null).OrderByDescending(i => score[i]))
            {
                var m = marks[i].Value;
                if (c.Marks.Any(o => Mathf.Abs(o.At - m.At) < MarkSpacingSeconds)) continue;
                c.Marks.Add(m);
                if (c.Marks.Count >= MaxMarks) break;
            }
            c.Marks.Sort((a, b) => a.At.CompareTo(b.At));
        }
    }

    // A try's figures for its record
    public static class TryAnalysis
    {
        public const int MuscleCount = 3;

        public static List<JointPeak> Peaks(StepComparison c)
        {
            var list = new List<JointPeak>();
            if (c == null) return list;
            foreach (var j in StepCompare.Order)
            {
                var d = c[j];
                if (d == null || !d.Has) continue;
                list.Add(new JointPeak { joint = StepCompare.NameOf(j), degrees = Round(d.Value), at = Round(d.At, 100f), hasCorrect = d.HasCorrect, correct = d.HasCorrect ? Round(d.Correct) : 0f });
            }
            return list;
        }

        static float Round(float v, float per = 10f) => Mathf.Round(v * per) / per;

        // Seconds in each band of the back bend and the knees, from the frames
        public static void Bands(AngleSeries s, BandSeconds back, BandSeconds knees, BandSeconds backAndKnees = null)
        {
            if (s == null) return;
            var b = s.Of(CompareJoint.Back);
            var k = s.Of(CompareJoint.Knees);
            for (int i = 1; i < s.Count; i++)
            {
                float dt = Mathf.Clamp(s.T[i] - s.T[i - 1], 0f, 0.2f);
                if (!float.IsNaN(b[i])) back.Add(JointAngles.TrunkFlexionBand(b[i]), dt);
                if (!float.IsNaN(k[i])) knees.Add(JointAngles.KneeBand(k[i]), dt);
                if (backAndKnees != null && !float.IsNaN(b[i]) && !float.IsNaN(k[i]))
                    backAndKnees.Add(Worse(JointAngles.TrunkFlexionBand(b[i]), JointAngles.KneeBand(k[i])), dt);
            }
            RoundSeconds(back);
            RoundSeconds(knees);
            if (backAndKnees != null) RoundSeconds(backAndKnees);
        }

        static Band Worse(Band a, Band b) => (int)a >= (int)b ? a : b;

        static void RoundSeconds(BandSeconds s)
        {
            s.safe = Mathf.Round(s.safe * 100f) / 100f;
            s.caution = Mathf.Round(s.caution * 100f) / 100f;
            s.high = Mathf.Round(s.high * 100f) / 100f;
        }

        // The muscle groups that worked hardest on average over the try, hardest first
        public static List<string> Muscles(IList<RecordedFrame> frames, bool holding = false, int count = MuscleCount)
        {
            var result = new List<string>();
            if (frames == null || frames.Count == 0) return result;
            var model = new MuscleModel { Hysteresis = false };
            var input = new PostureInput();
            var angles = new BodyAngles();
            var quality = new JointQuality[KJ.Count];
            var sum = new float[MuscleModel.GroupCount];
            int seen = 0;
            foreach (var f in frames)
            {
                for (int k = 0; k < KJ.Count; k++) quality[k] = f.States[k] == 0 ? JointQuality.Lost : JointQuality.Ok;
                JointAngles.Compute(f.Joints, quality, new Ground(f.Floor, f.Joints).Up, angles);
                if (!angles.TrunkFlexion.Valid) continue;
                input.Set(angles, null, holding);
                model.Evaluate(input);
                for (int g = 0; g < MuscleModel.GroupCount; g++) sum[g] += Mathf.Max(model.Involvement[0, g], model.Involvement[1, g]);
                seen++;
            }
            if (seen == 0) return result;
            foreach (int g in Enumerable.Range(0, MuscleModel.GroupCount).Where(g => sum[g] / seen >= MuscleModel.RestingBelow).OrderByDescending(g => sum[g]).Take(count))
                result.Add(MuscleModel.Of((MuscleGroup)g).Label);
            return result;
        }
    }
}
