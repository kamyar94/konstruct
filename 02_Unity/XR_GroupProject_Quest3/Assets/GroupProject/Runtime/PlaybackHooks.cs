using System;

namespace XRE.GroupProject
{
    // Where a played recording is
    public interface IStepClock
    {
        int StepIndex { get; }
        float StepTime { get; }
    }

    // Which recording a figure plays
    public static class RecordingPlayback
    {
        public static event Action<SkeletonView, Tutorial, IStepClock> Started;

        public static void Raise(SkeletonView figure, Tutorial tutorial, IStepClock clock) => Started?.Invoke(figure, tutorial, clock);
    }

    // The load a task's object puts on the trainee, for the Rapid Entire Body Assessment load or force score
    public static class TaskLoad
    {
        public struct Load
        {
            public float Kg;      // -1 when not known
            public bool Shock;
            public bool Known => Kg >= 0f;
        }

        public static readonly Load None = new Load { Kg = -1f };

        // The load handled in a tutorial's step, set by the physical objects
        public static Func<Tutorial, int, Load> ForStep;

        // The task's load
        public static Load ForTask(Tutorial t)
        {
            var load = None;
            if (t == null || ForStep == null) return load;
            for (int i = 0; i < t.steps.Count; i++)
            {
                Load s;
                try { s = ForStep(t, i); }
                catch (Exception) { continue; }
                if (s.Known && s.Kg > load.Kg) load.Kg = s.Kg;
                load.Shock |= s.Known && s.Shock;
            }
            return load;
        }

        public static int RebaScore(Load l) => !l.Known ? 0 : (l.Kg < 5f ? 0 : l.Kg <= 10f ? 1 : 2) + (l.Shock ? 1 : 0);
    }
}
