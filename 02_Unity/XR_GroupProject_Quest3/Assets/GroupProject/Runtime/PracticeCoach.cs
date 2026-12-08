using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // Spoken hints during a practice trial
    public sealed class PracticeCoach
    {
        public const string StoopCue = "Bend your knees. Keep your back straight.";
        public const string BackCue = "Keep your back straighter.";
        public const string KneesCue = "Bend your knees more.";
        public static readonly string[] Cues = { StoopCue, BackCue, KneesCue };

        public const float HoldSeconds = 0.8f, GapSeconds = 4f, RepeatSeconds = 10f;

        readonly Dictionary<string, double> since = new Dictionary<string, double>();
        readonly Dictionary<string, double> said = new Dictionary<string, double>();
        double lastHint = double.NegativeInfinity;

        public void Reset()
        {
            since.Clear();
            said.Clear();
            lastHint = double.NegativeInfinity;
        }

        public string Update(double now, bool tracked, BodyAngles you, BodyAngles guide)
        {
            bool back = false, stoop = false, knees = false;
            if (tracked && you != null)
            {
                float trunk = you.TrunkFlexion.Valid ? you.TrunkFlexion.Value : float.NaN;
                float knee = you.PeakKnee();
                float guideTrunk = guide != null && guide.TrunkFlexion.Valid ? guide.TrunkFlexion.Value : float.NaN;
                float guideKnee = guide != null ? guide.PeakKnee() : float.NaN;
                if (!float.IsNaN(trunk))
                {
                    back = trunk > (float.IsNaN(guideTrunk) ? 45f : Mathf.Max(45f, guideTrunk + 20f));
                    stoop = back && !float.IsNaN(knee) && knee < 30f && (float.IsNaN(guideKnee) || guideKnee >= 45f);
                }
                knees = !float.IsNaN(knee) && !float.IsNaN(guideKnee) && guideKnee >= 45f && knee < guideKnee - 30f;
            }
            return Check(StoopCue, stoop, HoldSeconds, now)
                ?? Check(BackCue, back && !stoop, HoldSeconds, now)
                ?? Check(KneesCue, knees && !stoop, HoldSeconds, now);
        }

        string Check(string cue, bool condition, float hold, double now)
        {
            if (!condition) { since.Remove(cue); return null; }
            if (!since.TryGetValue(cue, out double start)) { since[cue] = now; start = now; }
            if (now - start < hold || now - lastHint < GapSeconds) return null;
            if (said.TryGetValue(cue, out double last) && now - last < RepeatSeconds) return null;
            said[cue] = now;
            lastHint = now;
            return cue;
        }
    }
}
