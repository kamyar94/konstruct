using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // Tests the try end rule: the end count starts only once the step is done and the box set down
    public class TryEndRuleTests
    {
        static readonly ObjectSpec Box = new ObjectSpec { id = "box_3", name = "Large box", kind = "box", Size = new Vector3(0.403f, 0.287f, 0.208f), matched = true };

        const float Test5Reached = 0.10882345587015152f;
        static readonly float[] Test5BoxTimes =
        {
            0f, 0f, 0.62147f, 0.69581f, 0.69993f, 0.76648f, 0.83543f, 0.83543f, 0.92989f, 0.97392f, 0.97392f, 1.04119f, 1.10761f,
            1.10761f, 1.10761f, 1.65578f, 1.73173f, 1.73173f, 1.80374f, 1.80374f, 1.80374f, 1.87774f, 1.87774f, 1.95094f,
            1.95094f, 2.1158f, 2.1158f, 2.18556f, 2.26883f, 2.26883f, 2.26883f, 2.80263f, 2.8044f, 2.88264f, 2.88463f,
            2.93897f, 3.02414f, 3.02414f, 3.11003f, 3.11215f, 3.20353f, 3.27099f, 3.27099f, 3.33963f, 3.33963f, 3.91388f,
        };
        static readonly Vector3 Test5Box = new Vector3(0.4459f, -0.9584f, 1.8835f);
        static readonly Quaternion Test5Turn = new Quaternion(-0.13419f, 0.13583f, -0.02636f, 0.98125f);
        static readonly Vector3 Test5Left = new Vector3(0.7639f, -0.3156f, 1.1948f), Test5Right = new Vector3(0.2442f, -0.0294f, 1.24f);

        static List<ObjectTrackFrame> Test5Frames()
        {
            var frames = new List<ObjectTrackFrame>();
            foreach (float t in Test5BoxTimes)
                frames.Add(new ObjectTrackFrame { t = t, id = Box.id, state = 1, p = Test5Box, q = Test5Turn, left = Test5Left, right = Test5Right });
            return frames;
        }

        static readonly Vector3 Floor = new Vector3(0.2f, -0.8f, 2.4f);
        static readonly Vector3 Away = new Vector3(0.6f, 0.3f, 2.0f), AwayRight = new Vector3(-0.4f, 0.3f, 2.0f);

        static ObjectTrackFrame F(float t, Vector3 p, int state = 1, bool hands = false, int held = 0) =>
            new ObjectTrackFrame
            {
                t = t, id = Box.id, state = state, p = p, q = Quaternion.identity, hands = hands, held = held,
                left = hands ? p + new Vector3(0.22f, 0.1f, 0f) : Away, right = hands ? p + new Vector3(-0.22f, 0.1f, 0f) : AwayRight,
            };

        // The box at 'at' with the hands on it while 'inHands', read every 1/30 s for 'seconds'
        static List<ObjectTrackFrame> Track(float seconds, System.Func<float, Vector3?> at, System.Func<float, bool> inHands = null)
        {
            var frames = new List<ObjectTrackFrame>();
            for (float t = 0f; t <= seconds + 1e-4f; t += 1f / 30f)
            {
                var p = at(t);
                bool hands = inHands != null && inHands(t);
                frames.Add(p.HasValue ? F(t, p.Value, 1, hands) : new ObjectTrackFrame { t = t, id = Box.id, state = 0, left = Away, right = AwayRight });
            }
            return frames;
        }

        [Test]
        public void ATryEndsOnlyOnceTheStepIsDoneAsTheScoreCountsIt()
        {
            Assert.IsFalse(TaskResult.StepDone(Test5Reached), "test_5's try: 11% of the step");
            Assert.IsFalse(TaskResult.StepDone(0.899f));
            Assert.IsTrue(TaskResult.StepDone(TaskResult.DoneReached), "90% of the step: done");
            Assert.IsTrue(TaskResult.StepDone(1f));
            Assert.IsTrue(TaskResult.StepDone(-1f), "no guide to follow (the reference motion): counted whole, as in the score");
            for (float r = 0f; r <= 1.0001f; r += 0.01f)
                Assert.AreEqual(TaskResult.DoneOf(r) >= 1f, TaskResult.StepDone(r), "the same done as the score at " + r);

            Assert.IsFalse(HandsFreeRecording.TryEnds(true, 3.0, true, false, false, true), "moved, still, upright, no box, but not done: it goes on");
            Assert.IsTrue(HandsFreeRecording.TryEnds(true, 1.0, true, true, false, true), "done: it ends");
            Assert.IsFalse(HandsFreeRecording.TryEnds(true, 0.5, true, true, false, true), "done but still under a second");
            Assert.IsFalse(HandsFreeRecording.TryEnds(false, 3.0, true, true, false, true), "done but no real move: as before");
            Assert.IsFalse(HandsFreeRecording.TryEnds(true, 3.0, false, true, false, true), "done but bent: as before");
        }

        [Test]
        public void Test5sFourSecondTryDoesNotEnd()
        {
            var frames = Test5Frames();
            Assert.IsFalse(TrainingObjects.Lifted(frames), "the box never left its place");
            Assert.IsFalse(TrainingObjects.SetDown(Box, frames), "so it is not set down");
            bool done = TaskResult.StepDone(Test5Reached);
            Assert.IsFalse(done);
            Assert.IsFalse(HandsFreeRecording.TryEnds(true, 2.0, true, done, true, TrainingObjects.SetDown(Box, frames)), "test_5's try does not end at 4 s");
            Assert.IsFalse(HandsFreeRecording.TryEnds(true, 2.0, true, done, true, true), "nor would it with its box down: 11% is not done");
            Assert.IsFalse(HandsFreeRecording.TryEnds(true, 2.0, true, true, true, TrainingObjects.SetDown(Box, frames)), "nor done with its box never lifted");
        }

        [Test]
        public void ABoxNeverLiftedHoldsTheTry()
        {
            var handsOnly = Track(5f, t => Floor, t => t >= 1f && t < 2f);
            Assert.IsFalse(TrainingObjects.Lifted(handsOnly));
            Assert.IsFalse(TrainingObjects.SetDown(Box, handsOnly), "hands on it, never lifted");

            var gripped = Track(5f, t => Floor);
            foreach (var f in gripped) if (f.t >= 1f && f.t < 2f) f.held = 2;
            Assert.IsFalse(TrainingObjects.SetDown(Box, gripped), "gripped, never lifted");

            var jump = Track(5f, t => Mathf.Abs(t - 2f) < 0.02f ? Floor + new Vector3(0f, 0.4f, 0f) : Floor);
            Assert.IsFalse(TrainingObjects.Lifted(jump), "one jumpy reading");
            var shortRun = Track(5f, t => t >= 2f && t < 2.2f ? Floor + new Vector3(0.3f, 0f, 0f) : Floor);
            Assert.IsFalse(TrainingObjects.Lifted(shortRun), "a run of 0.2 s");
            Assert.IsFalse(TrainingObjects.SetDown(Box, shortRun));

            var nudged = Track(5f, t => t < 2f ? Floor : Floor + new Vector3(0.1f, 0f, 0f));
            Assert.IsFalse(TrainingObjects.Lifted(nudged));

            Assert.IsFalse(TrainingObjects.Lifted(new List<ObjectTrackFrame>()));
            Assert.IsFalse(TrainingObjects.Lifted(null));
        }

        [Test]
        public void ABoxLiftedAndSetDownLetsTheTryEnd()
        {
            System.Func<float, Vector3?> upAndBack = t => t < 1f || t >= 3.5f ? Floor : Floor + new Vector3(0f, Mathf.Min(0.6f, 0.6f * (t - 1f) * 2f), 0.05f);
            var back = Track(6f, upAndBack, t => t >= 0.8f && t < 3.6f);
            Assert.IsTrue(TrainingObjects.Lifted(back));
            Assert.IsTrue(TrainingObjects.SetDown(Box, back), "lifted and put back in its place");
            Assert.IsTrue(HandsFreeRecording.TryEnds(true, 1.0, true, true, true, TrainingObjects.SetDown(Box, back)));

            var unseen = Track(6f, t => t < 1f ? Floor : t < 3f ? (Vector3?)null : Floor + new Vector3(0.6f, 0f, 0f));
            Assert.IsTrue(TrainingObjects.Lifted(unseen), "read at its new place");
            Assert.IsTrue(TrainingObjects.SetDown(Box, unseen));

            var holding = Track(6f, t => t < 1f ? Floor : Floor + new Vector3(0f, 0.6f, 0.05f), t => t >= 0.8f);
            Assert.IsTrue(TrainingObjects.Lifted(holding));
            Assert.IsFalse(TrainingObjects.SetDown(Box, holding), "still held up");

            var again = Track(8f, t => t < 1f || (t >= 3f && t < 5f) ? Floor : Floor + new Vector3(0f, 0.6f, 0.05f), t => (t >= 0.8f && t < 3.2f) || t >= 4.8f);
            Assert.IsFalse(TrainingObjects.SetDown(Box, again), "lifted again");

            var carried = Track(6f, t => t < 1f ? Floor : t < 3f ? Floor + new Vector3(0.3f * (t - 1f), 0.3f * Mathf.Sin(Mathf.PI * (t - 1f) / 2f), 0f) : Floor + new Vector3(0.6f, 0f, 0f),
                t => t >= 1f && t < 3f);
            Assert.IsTrue(TrainingObjects.SetDown(Box, carried));
        }
    }
}
