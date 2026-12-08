using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // Pace matching
    public class PaceTests
    {
        static float C => DemoBodySource.CycleSeconds;

        static float Moving(float from, float to)
        {
            float best = from * C, fastest = -1f;
            for (float t = from * C; t < to * C; t += 0.05f)
            {
                var (a, va) = Features(At(t));
                var (b, vb) = Features(At(t + 0.1f));
                float d = PoseFeatures.Distance(a, va, b, vb);
                if (d > fastest) { fastest = d; best = t; }
            }
            return best;
        }

        // The deepest point of the lift
        static float Deepest()
        {
            float best = 0f, most = -1f;
            for (float t = 0f; t < C; t += 0.05f)
            {
                var (a, va) = Features(At(t));
                if (va[PoseFeatures.KneeLeft] && a[PoseFeatures.KneeLeft] > most) { most = a[PoseFeatures.KneeLeft]; best = t; }
            }
            return best;
        }

        static BodySample At(float t)
        {
            var s = new BodySample();
            DemoBodySource.Pose(t, s);
            return s;
        }

        static (float[] x, bool[] v) Features(BodySample s)
        {
            var x = new float[PoseFeatures.Count];
            var v = new bool[PoseFeatures.Count];
            PoseFeatures.Compute(s.Positions, s.States, s.Floor, x, v);
            return (x, v);
        }

        [Test]
        public void FeaturesDoNotDependOnPlaceFacingOrSize()
        {
            var s = At(Deepest());
            var (a, va) = Features(s);
            var moved = new BodySample { Floor = s.Floor };
            var turn = Quaternion.AngleAxis(40f, Vector3.up);
            Vector3 foot = new Vector3(0f, -s.Floor.w, 0f);
            for (int k = 0; k < KJ.Count; k++)
            {
                moved.Positions[k] = foot + turn * ((s.Positions[k] - foot) * 1.1f) + new Vector3(1.2f, 0f, 0.3f);
                moved.States[k] = s.States[k];
            }
            var (b, vb) = Features(moved);
            for (int i = 0; i < PoseFeatures.Count; i++)
            {
                Assert.AreEqual(va[i], vb[i], $"feature {i} seen in both");
                if (va[i]) Assert.AreEqual(a[i], b[i], 0.02f, $"feature {i}");
            }
            Assert.Less(PoseFeatures.Distance(a, va, b, vb), 0.01f);
            var (c, vc) = Features(At(0f));
            Assert.Greater(PoseFeatures.Distance(a, va, c, vc), 0.05f, "standing is far from the deepest point");
        }

        static List<float> Follow(PaceTracker tracker, float speed, float until, float holdAt = -1f, float holdFor = 0f)
        {
            var progress = new List<float>();
            const float dt = 1f / 30f;
            float motion = 0f;
            for (float t = 0f; t <= until; t += dt)
            {
                bool holding = holdAt >= 0f && motion >= holdAt && t < holdAt / speed + holdFor;
                if (!holding) motion = Mathf.Min(DemoBodySource.CycleSeconds, motion + dt * speed);
                var (x, v) = Features(At(motion));
                progress.Add(tracker.Update(x, v, dt));
            }
            return progress;
        }

        [Test]
        public void ProgressFollowsASlowerTrainee()
        {
            var tracker = new PaceTracker(DemoBodySource.Cycle());
            var p = Follow(tracker, 0.5f, C / 0.5f);
            for (int i = 1; i < p.Count; i++) Assert.GreaterOrEqual(p[i], p[i - 1], "progress never goes back");
            float half = p[p.Count / 2];
            Assert.AreEqual(0.5f, half, 0.12f, "halfway through the slow lift is halfway through the recording");
            Assert.Greater(p[p.Count - 1], 0.93f, "the end of the lift reaches the end of the recording");
        }

        [Test]
        public void ProgressFollowsAFasterTrainee()
        {
            var tracker = new PaceTracker(DemoBodySource.Cycle());
            var p = Follow(tracker, 1.5f, C / 1.5f);
            Assert.AreEqual(0.5f, p[p.Count / 2], 0.15f);
            Assert.Greater(p[p.Count - 1], 0.9f);
        }

        [Test]
        public void TheGuideWaitsWhileTheTraineeHolds()
        {
            var tracker = new PaceTracker(DemoBodySource.Cycle());
            float at = Moving(0.2f, 0.6f);
            var p = Follow(tracker, 1f, at + 3f, at, 3f);
            int startHold = Mathf.RoundToInt((at + 0.4f) * 30f);
            float atHold = p[startHold], end = p[p.Count - 1];
            Assert.AreEqual(at / C, atHold, 0.12f, "the guide reached the trainee's point");
            Assert.Less(end - atHold, 0.06f, "and waits there while they hold");
        }

        [Test]
        public void RealTimePlaysAtTheRecordingsSpeed()
        {
            var frames = DemoBodySource.Cycle();
            var guide = new PacedPlayback(frames, null, null, null, PaceMode.RealTime);
            var sample = new BodySample();
            guide.Poll(sample, 100.0);
            guide.Poll(sample, 100.0 + C / 2f);
            Assert.AreEqual(0.5f, guide.Progress, 0.02f, "half the recording's length into it");
            guide.Mode = PaceMode.FollowMyPace;
            guide.Poll(sample, 100.1 + C / 2f);
            Assert.AreEqual(0f, guide.Progress, 0.01f, "following the pace starts from the trainee's point, here the start");
        }

        [Test]
        public void FollowMyPaceShowsTheMatchedFrameAndHolds()
        {
            var frames = DemoBodySource.Cycle();
            int half = (frames.Count - 1) / 2;
            var guide = new PacedPlayback(frames, new[] { 0, half }, new[] { "Down", "Up" });
            var sample = new BodySample();
            double now = 0.0;
            float stop = Moving(0.6f, 0.9f);
            for (float m = 0f; m <= stop; m += 1f / 30f)
            {
                now += 1.0 / 30.0;
                guide.Observe(At(m), now);
                guide.Poll(sample, now);
            }
            Assert.AreEqual(stop / C, guide.Progress, 0.1f);
            Assert.AreEqual(1, guide.Step, "the second step");
            Assert.AreEqual("Up", guide.StepTitle);
            Assert.AreEqual((stop / C - 0.5f) * 2f, guide.StepProgress, 0.2f);
            Assert.IsTrue(sample.HasBody);
            for (int i = 0; i < 15; i++)
            {
                now += 1.0 / 30.0;
                guide.Observe(At(stop), now);
                guide.Poll(sample, now);
            }
            float held = guide.Progress;
            for (int i = 0; i < 30; i++)
            {
                now += 1.0 / 30.0;
                guide.Observe(At(stop), now);
                guide.Poll(sample, now);
            }
            Assert.AreEqual(held, guide.Progress, 0.02f);
            Assert.IsTrue(guide.Poll(sample, now + 0.25), "a held guide is sent again so it stays shown");
        }

        [Test]
        public void TheGuideIsRefittedToTheTraineesBones()
        {
            var recording = At(0f);
            var from = BodyFit.RecordedLengths(new List<RecordedFrame> { RecordedFrame.From(recording, 0f) });
            var trainee = new BodyFit();
            Assert.IsFalse(trainee.Ready);
            var larger = new BodySample();
            for (int k = 0; k < KJ.Count; k++)
            {
                larger.Positions[k] = recording.Positions[k] * 1.1f;
                larger.States[k] = 2;
            }
            for (int i = 0; i < BodyFit.Enough; i++) trainee.Add(larger.Positions, larger.States);
            Assert.IsTrue(trainee.Ready);
            Assert.AreEqual(from[KJ.KneeLeft] * 1.1f, trainee.Lengths[KJ.KneeLeft], 1e-4f);
            var result = new Vector3[KJ.Count];
            BodyFit.Retarget(recording.Positions, recording.Floor, from, trainee.Lengths, result);
            foreach (int k in new[] { KJ.KneeLeft, KJ.ElbowRight, KJ.SpineShoulder })
            {
                int parent = KJ.Parent[k];
                Assert.AreEqual(trainee.Lengths[k], (result[k] - result[parent]).magnitude, 1e-4f, "the trainee's length");
                Assert.Less(Vector3.Angle(result[k] - result[parent], recording.Positions[k] - recording.Positions[parent]), 0.01f, "the recorded direction");
            }
            var ground = new Ground(recording.Floor, recording.Positions);
            float Low(Vector3[] p) => Mathf.Min(Mathf.Min(ground.Height(p[KJ.FootLeft]), ground.Height(p[KJ.FootRight])),
                Mathf.Min(ground.Height(p[KJ.AnkleLeft]), ground.Height(p[KJ.AnkleRight])));
            Assert.AreEqual(Low(recording.Positions), Low(result), 1e-3f, "the feet stay on the floor");
            float span = BodyFit.Span(trainee.Lengths);
            Assert.AreEqual(BodyFit.Span(from) * 1.1f, span, 0.01f);
        }

        [Test]
        public void TheTrialReportsHowFarThroughTheTaskTheTraineeGot()
        {
            var t = new TrialStats { Pace = PaceMode.FollowMyPace, Reached = 0.82f, GuideSeconds = 6f, Seconds = 11f, TrackedSeconds = 11f, PeakTrunk = 30f, PeakKnee = 70f };
            StringAssert.Contains("Task reached 82% in 11 s", t.Summary());
            StringAssert.Contains("82% of the task", t.Short());
            t.Pace = PaceMode.RealTime;
            Assert.AreEqual("", t.PaceLine(), "in real time the clock decides, not the trainee");
        }

        [Test]
        public void TheTrialReportsTheLoadAndHowCloseItWasHeld()
        {
            Assert.AreEqual(0, TaskLoad.RebaScore(new TaskLoad.Load { Kg = 4.9f }));
            Assert.AreEqual(1, TaskLoad.RebaScore(new TaskLoad.Load { Kg = 5f }));
            Assert.AreEqual(1, TaskLoad.RebaScore(new TaskLoad.Load { Kg = 10f }));
            Assert.AreEqual(2, TaskLoad.RebaScore(new TaskLoad.Load { Kg = 10.5f }));
            Assert.AreEqual(3, TaskLoad.RebaScore(new TaskLoad.Load { Kg = 12f, Shock = true }));
            Assert.AreEqual(0, TaskLoad.RebaScore(TaskLoad.None), "no object, no load score");
            Assert.AreEqual(0, new TrialStats().LoadScore);

            var t = new TrialStats { TrackedSeconds = 5f, Seconds = 5f, PeakTrunk = 30f, PeakKnee = 70f, LoadKg = 12f, LoadShock = true };
            StringAssert.Contains("Load 12 kg with a sudden pull: REBA load score 3.", t.Summary());
            Assert.AreEqual("", t.ReachLine(), "no reach line before the load was followed");
            t.AddReach(0.4f, 0.3f, 1f);
            StringAssert.Contains("The load was held 40 cm from your body on average; the guide held it at 30 cm.", t.Summary());
        }
    }
}
