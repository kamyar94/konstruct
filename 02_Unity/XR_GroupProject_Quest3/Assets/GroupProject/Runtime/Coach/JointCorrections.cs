using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace XRE.GroupProject
{
    // The joints the spoken corrections follow, from JointRisk's twelve
    public enum CorrectionJoint { Back, Neck, Arm, Elbow, Knee }

    // One correction to say
    public sealed class JointCorrection
    {
        public CorrectionJoint Joint;
        public int Side = -1;
        public bool Both;
        public int Direction;
        public float Deviation;
        public int Threshold;
        public string Phrase = "";

        // How far beyond the threshold the joint is
        public float Beyond => Mathf.Abs(Deviation) - Threshold;
    }

    // What the rule reads each frame of a try
    public struct CorrectionInput
    {
        public double Now;
        public float TrialSeconds;
        public bool On;
        public bool Speaking;
        public bool GuideWaits;
        public BodyAngles You;
        public BodyAngles Teaching;
    }

    // When a joint is spoken about, and with what words
    public sealed class JointCorrectionRule
    {
        public const int MinThreshold = 10, MaxThreshold = 45, ThresholdStep = 5, DefaultThreshold = 20;
        public const float HoldSeconds = 0.6f, GapSeconds = 1.5f, RepeatSeconds = 8f, BackWithin = 5f, WarmUpSeconds = 1f;
        public const int MostTimes = 3;
        public const float StartingSeconds = 1f;

        // The followed angles
        public const int Slots = 8;
        static readonly CorrectionJoint[] SlotJoint =
            { CorrectionJoint.Back, CorrectionJoint.Neck, CorrectionJoint.Arm, CorrectionJoint.Arm, CorrectionJoint.Elbow, CorrectionJoint.Elbow, CorrectionJoint.Knee, CorrectionJoint.Knee };
        static readonly int[] SlotSide = { -1, -1, 0, 1, 0, 1, 0, 1 };

        readonly int[] dir = new int[Slots];
        readonly double[] since = new double[Slots];
        readonly float[] dev = new float[Slots];
        readonly double[] lastSaid = new double[Slots * 2];
        readonly int[] times = new int[Slots * 2];
        double quietUntil;
        int threshold = DefaultThreshold;

        public JointCorrectionRule() => Reset();

        public int Threshold
        {
            get => threshold;
            set => threshold = ClampThreshold(value);
        }

        public void Reset()
        {
            for (int s = 0; s < Slots; s++)
            {
                dir[s] = 0;
                since[s] = double.NegativeInfinity;
                dev[s] = 0f;
            }
            for (int k = 0; k < lastSaid.Length; k++)
            {
                lastSaid[k] = double.NegativeInfinity;
                times[k] = 0;
            }
            quietUntil = double.NegativeInfinity;
        }

        public int TimesSaid(int slot) => times[slot * 2] + times[slot * 2 + 1];

        // A threshold on the knob
        public static int ClampThreshold(int degrees)
        {
            if (degrees <= 0) return DefaultThreshold;
            int stepped = Mathf.RoundToInt(degrees / (float)ThresholdStep) * ThresholdStep;
            return Mathf.Clamp(stepped, MinThreshold, MaxThreshold);
        }

        // The knob turned by a number of steps, held at its ends
        public static int StepThreshold(int degrees, int steps) => ClampThreshold(ClampThreshold(degrees) + steps * ThresholdStep);

        // The angle a slot follows in a body
        public static Angle AngleOf(BodyAngles a, int slot)
        {
            switch (slot)
            {
                case 0: return a.TrunkFlexion;
                case 1: return a.NeckFlexion;
                case 2: case 3: return a.UpperArmFlexion[slot - 2];
                case 4: case 5: return a.ElbowFlexion[slot - 4];
                default: return a.KneeFlexion[slot - 6];
            }
        }

        // The slot of a joint and side
        public static int SlotOf(CorrectionJoint joint, int side)
        {
            switch (joint)
            {
                case CorrectionJoint.Back: return 0;
                case CorrectionJoint.Neck: return 1;
                case CorrectionJoint.Arm: return 2 + Mathf.Clamp(side, 0, 1);
                case CorrectionJoint.Elbow: return 4 + Mathf.Clamp(side, 0, 1);
                default: return 6 + Mathf.Clamp(side, 0, 1);
            }
        }

        public static bool Correctable(Angle a) => a.Quality != JointQuality.Held && a.Quality != JointQuality.Lost && !float.IsNaN(a.Value);

        // One frame of a try
        public JointCorrection Update(CorrectionInput f)
        {
            double now = f.Now;
            if (f.Speaking) quietUntil = Math.Max(quietUntil, now + GapSeconds);
            bool compare = f.On && !f.GuideWaits && f.TrialSeconds >= WarmUpSeconds && f.You != null && f.Teaching != null;
            for (int s = 0; s < Slots; s++)
            {
                if (!compare)
                {
                    dir[s] = 0;
                    continue;
                }
                Angle you = AngleOf(f.You, s), teach = AngleOf(f.Teaching, s);
                if (!Correctable(you) || !teach.Valid || float.IsNaN(teach.Value))
                {
                    dir[s] = 0;
                    continue;
                }
                float d = you.Value - teach.Value;
                dev[s] = d;
                if (dir[s] != 0 && (Mathf.Abs(d) < threshold - BackWithin || (d > 0f ? 1 : -1) != dir[s])) dir[s] = 0;
                if (dir[s] == 0 && Mathf.Abs(d) > threshold)
                {
                    dir[s] = d > 0f ? 1 : -1;
                    since[s] = now;
                }
            }
            if (!compare || now < quietUntil) return null;

            JointCorrection best = null;
            int bestSlot = -1;
            for (int s = 0; s < Slots; s++)
            {
                if (!Due(s, now)) continue;
                int other = Pair(s);
                bool both = other >= 0 && dir[other] == dir[s] && Due(other, now);
                if (both && other < s) continue;
                float d = both && Mathf.Abs(dev[other]) > Mathf.Abs(dev[s]) ? dev[other] : dev[s];
                var c = new JointCorrection
                {
                    Joint = SlotJoint[s], Side = both ? -1 : SlotSide[s], Both = both, Direction = dir[s], Deviation = d, Threshold = threshold,
                };
                if (best == null || c.Beyond > best.Beyond)
                {
                    best = c;
                    bestSlot = s;
                }
            }
            if (best == null) return null;
            best.Phrase = Phrase(best.Joint, best.Side, best.Both, best.Direction);
            Said(bestSlot, now);
            if (best.Both) Said(Pair(bestSlot), now);
            quietUntil = now + StartingSeconds + GapSeconds;
            return best;
        }

        bool Due(int s, double now)
        {
            if (dir[s] == 0 || now - since[s] < HoldSeconds - 1e-6) return false;
            int key = Key(s, dir[s]);
            return times[key] < MostTimes && now - lastSaid[key] >= RepeatSeconds - 1e-6;
        }

        void Said(int s, double now)
        {
            int key = Key(s, dir[s]);
            lastSaid[key] = now;
            times[key]++;
        }

        static int Key(int slot, int direction) => slot * 2 + (direction > 0 ? 1 : 0);

        // The other side of a paired joint, or -1 for the back and the neck
        static int Pair(int s) => s < 2 ? -1 : s % 2 == 0 ? s + 1 : s - 1;

        // The phrase for a joint, a side or both sides, and a direction
        public static string Phrase(CorrectionJoint joint, int side, bool both, int direction)
        {
            bool more = direction > 0;
            string s = side == 0 ? "left" : "right";
            switch (joint)
            {
                case CorrectionJoint.Back: return more ? "Keep your back straighter." : "Lean forward a little more.";
                case CorrectionJoint.Neck: return more ? "Lift your head." : "Look down a little more.";
                case CorrectionJoint.Arm:
                    if (both) return more ? "Lower your arms." : "Raise your arms.";
                    return more ? $"Lower your {s} arm." : $"Raise your {s} arm.";
                case CorrectionJoint.Elbow:
                    if (both) return more ? "Straighten your elbows." : "Bend your elbows more.";
                    return more ? $"Straighten your {s} elbow." : $"Bend your {s} elbow more.";
                default:
                    if (both) return more ? "Straighten your knees." : "Bend your knees more.";
                    return more ? $"Straighten your {s} knee." : $"Bend your {s} knee more.";
            }
        }

        public static IReadOnlyList<string> AllPhrases
        {
            get
            {
                var all = new List<string>();
                foreach (var d in new[] { 1, -1 })
                {
                    all.Add(Phrase(CorrectionJoint.Back, -1, false, d));
                    all.Add(Phrase(CorrectionJoint.Neck, -1, false, d));
                    foreach (var j in new[] { CorrectionJoint.Arm, CorrectionJoint.Elbow, CorrectionJoint.Knee })
                    {
                        all.Add(Phrase(j, 0, false, d));
                        all.Add(Phrase(j, 1, false, d));
                        all.Add(Phrase(j, -1, true, d));
                    }
                }
                return all;
            }
        }

        // A spoken correction as the try's record keeps it
        public static SpokenCorrection Record(JointCorrection c, float at, int step) => new SpokenCorrection
        {
            at = (float)Math.Round(at, 2),
            step = step,
            joint = c.Joint.ToString().ToLowerInvariant(),
            side = c.Joint == CorrectionJoint.Back || c.Joint == CorrectionJoint.Neck ? "" : c.Both ? "both" : c.Side == 0 ? "left" : "right",
            direction = c.Direction > 0 ? "more bent" : "less bent",
            degrees = (float)Math.Round(c.Deviation, 1),
            threshold = c.Threshold,
            phrase = c.Phrase ?? "",
        };

        public static string Summary(IList<SpokenCorrection> said)
        {
            if (said == null || said.Count == 0) return "";
            var groups = said
                .Select((c, i) => (subject: Subject(c), i))
                .GroupBy(x => x.subject)
                .Select(g => (subject: g.Key, count: g.Count(), first: g.Min(x => x.i)))
                .OrderByDescending(g => g.count).ThenBy(g => g.first)
                .Select(g => g.subject + " " + TimesWord(g.count));
            return $"{UiCopy.Plural(said.Count, "correction")} spoken: {string.Join(", ", groups)}.";
        }

        // How a record names its joint
        static string Subject(SpokenCorrection c)
        {
            string joint = string.IsNullOrEmpty(c.joint) ? "joint" : c.joint;
            if (c.side == "both") return joint + "s";
            return string.IsNullOrEmpty(c.side) ? joint : c.side + " " + joint;
        }

        static string TimesWord(int n) => n == 1 ? "once" : n == 2 ? "twice" : n + " times";
    }

    // Whether the guide waits for the trainee
    public sealed class GuideWaitWatch
    {
        public const float WaitSeconds = 0.5f, MoveFrames = 0.25f;

        float lastIndex = float.NaN;
        double movedAt;

        public void Reset() => lastIndex = float.NaN;

        public bool Step(float index, bool followMyPace, bool finished, double now)
        {
            if (!followMyPace)
            {
                lastIndex = float.NaN;
                return false;
            }
            if (finished) return true;
            if (float.IsNaN(lastIndex) || index - lastIndex >= MoveFrames)
            {
                lastIndex = index;
                movedAt = now;
            }
            return now - movedAt >= WaitSeconds;
        }
    }

    // The spoken joint corrections during a Learn try
    [DisallowMultipleComponent]
    public sealed class JointCorrections : MonoBehaviour
    {
        TrainingFlowManager flow;
        readonly JointCorrectionRule rule = new JointCorrectionRule();
        readonly GuideWaitWatch waiting = new GuideWaitWatch();
        readonly List<SpokenCorrection> spoken = new List<SpokenCorrection>();
        bool inTry, prepared;
        double tryStarted;
        int tryStep;

        public JointCorrectionRule Rule => rule;
        public IReadOnlyList<SpokenCorrection> Spoken => spoken;

        public static JointCorrections Of(TrainingFlowManager flow, bool create = false)
        {
            if (flow == null) return null;
            var c = flow.GetComponent<JointCorrections>();
            if (c == null && create) c = flow.gameObject.AddComponent<JointCorrections>();
            return c != null ? c : null;
        }

        void Awake() => flow = GetComponent<TrainingFlowManager>();

        // A try starts
        public void BeginTry(double now, int step)
        {
            rule.Reset();
            waiting.Reset();
            spoken.Clear();
            tryStarted = now;
            tryStep = step;
            inTry = true;
            prepared = false;
        }

        // The try's corrections for its record
        public List<SpokenCorrection> TakeSpoken()
        {
            var list = new List<SpokenCorrection>(spoken);
            spoken.Clear();
            inTry = false;
            return list;
        }

        public SpokenCorrection Note(JointCorrection c, float at, int step)
        {
            var r = JointCorrectionRule.Record(c, at, step);
            spoken.Add(r);
            return r;
        }

        void Update()
        {
            if (flow == null) flow = GetComponent<TrainingFlowManager>();
            bool trying = flow != null && flow.Mode == TrainingMode.Learn && flow.State == TrainingState.Practice;
            if (!trying)
            {
                inTry = false;
                return;
            }
            double now = Time.unscaledTimeAsDouble;
            if (!inTry) BeginTry(now, flow.Step);
            var cues = flow.Cues;
            rule.Threshold = CueSwitches.Threshold(cues);
            var learner = flow.Learner;
            var ghost = flow.Ghost;
            var guide = flow.GuidePlayback;
            bool waits = guide != null && waiting.Step(guide.Index, guide.Mode == PaceMode.FollowMyPace, guide.Finished, now);
            bool on = Narrator.VoiceOn && CueSwitches.CorrectionsSpeak(cues);
            if (on && !prepared)
            {
                prepared = true;
                Narrator.Prepare(JointCorrectionRule.AllPhrases);
            }
            var c = rule.Update(new CorrectionInput
            {
                Now = now,
                TrialSeconds = (float)(now - tryStarted),
                On = on && !SpatialTyping.Busy,
                Speaking = Narrator.Speaking,
                GuideWaits = waits,
                You = learner != null && learner.HasBody ? learner.Angles : null,
                Teaching = ghost != null && ghost.isActiveAndEnabled && ghost.HasBody ? ghost.Angles : null,
            });
            if (c == null) return;
            Narrator.SayAfterSentence(c.Phrase, false);
            Note(c, (float)(now - tryStarted), tryStep);
        }
    }
}
