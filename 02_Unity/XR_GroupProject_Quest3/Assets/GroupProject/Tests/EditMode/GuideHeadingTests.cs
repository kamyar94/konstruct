using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // Tests guide heading, task playback frames and when the STAND knob shows
    public class GuideHeadingTests
    {
        // A standing body in a figure's view frame, its hip line turned by degrees from +x
        static Vector3[] Body(float degrees, out JointQuality[] q)
        {
            var p = new Vector3[KJ.Count];
            q = new JointQuality[KJ.Count];
            for (int k = 0; k < KJ.Count; k++) q[k] = JointQuality.Ok;
            p[KJ.SpineBase] = new Vector3(0f, 0.95f, 0f);
            p[KJ.HipLeft] = new Vector3(-0.12f, 0.92f, 0f);
            p[KJ.HipRight] = new Vector3(0.12f, 0.92f, 0f);
            p[KJ.ShoulderLeft] = new Vector3(-0.20f, 1.45f, 0f);
            p[KJ.ShoulderRight] = new Vector3(0.20f, 1.45f, 0f);
            p[KJ.HandRight] = new Vector3(0.25f, 0.80f, -0.30f);
            GuideHeading.Turn(p, degrees);
            return p;
        }

        [Test]
        public void HeadingIsTheHipLineAlongTheFloor()
        {
            var p = Body(0f, out var q);
            Assert.AreEqual(90f, GuideHeading.Of(p, q), 1e-3f);
            p = Body(40f, out q);
            Assert.AreEqual(130f, GuideHeading.Of(p, q), 1e-3f);
            p = Body(-30f, out q);
            q[KJ.HipLeft] = JointQuality.Lost;
            Assert.AreEqual(60f, GuideHeading.Of(p, q), 1e-3f);
            p = Body(0f, out q);
            p[KJ.HipRight] = p[KJ.HipLeft] + new Vector3(0.03f, 0.1f, 0f);
            q[KJ.ShoulderLeft] = JointQuality.Lost;
            Assert.IsNaN(GuideHeading.Of(p, q));
        }

        [Test]
        public void TurnKeepsHeightsAndTheAnchor()
        {
            var p = Body(0f, out var q);
            var before = (Vector3[])p.Clone();
            GuideHeading.Turn(p, 75f);
            Assert.AreEqual(165f, GuideHeading.Of(p, q), 1e-3f);
            for (int k = 0; k < KJ.Count; k++)
            {
                Assert.AreEqual(before[k].y, p[k].y, 1e-6f, "heights stay");
                Assert.AreEqual(new Vector2(before[k].x, before[k].z).magnitude, new Vector2(p[k].x, p[k].z).magnitude, 1e-5f, "distance from the anchor stays");
            }
            var z = new[] { Vector3.forward };
            GuideHeading.Turn(z, 90f);
            Assert.AreEqual(1f, z[0].x, 1e-5f);
        }

        [Test]
        public void GuideTakesTheTraineesFacingAtOnceThenFollowsSlowly()
        {
            var g = new GuideHeading();
            float turn = g.Step(130f, 90f, 1f / 30f);
            Assert.IsTrue(g.Ready);
            Assert.AreEqual(-40f, turn, 1e-3f, "the first frame lines the guide up at once");
            turn = g.Step(130f, 120f, 1f / 30f);
            Assert.Less(turn, -38f);
            for (int i = 0; i < Mathf.RoundToInt(GuideHeading.TurnSeconds * 30f) - 1; i++) turn = g.Step(130f, 120f, 1f / 30f);
            Assert.AreEqual(-40f + 30f * (1f - Mathf.Exp(-1f)), turn, 1.0f, "one time constant covers about 63 percent");
            for (int i = 0; i < 150; i++) turn = g.Step(130f, 120f, 1f / 30f);
            Assert.AreEqual(-10f, turn, 0.05f);
            Assert.AreEqual(turn, g.Step(130f, float.NaN, 1f / 30f), 1e-6f);
            Assert.AreEqual(turn, g.Step(float.NaN, 120f, 1f / 30f), 1e-6f);
        }

        [Test]
        public void ACutBetweenRecordingsSetsTheTurnAgain()
        {
            var g = new GuideHeading();
            g.Step(90f, 90f, 1f / 30f);
            float turn = g.Step(160f, 90f, 1f / 30f);
            Assert.AreEqual(-70f, turn, 1e-3f, "the guide does not swing round after a cut");
            turn = g.Step(164f, 90f, 1f / 30f);
            Assert.Greater(Mathf.DeltaAngle(90f, 164f + turn), 3f, "the turn in the recording shows on the guide");
            g.Reset();
            Assert.IsFalse(g.Ready);
            Assert.AreEqual(0f, g.Degrees);
        }

        [Test]
        public void EaseGoesTheShortWayRound()
        {
            float a = GuideHeading.Ease(170f, -170f, 1f, 1e-4f);
            Assert.AreEqual(-170f, a, 1e-3f);
            a = GuideHeading.Ease(170f, -170f, 0.1f, 1f);
            Assert.Greater(Mathf.Abs(a), 170f, "through 180, not through 0");
            Assert.AreEqual(-170f, GuideHeading.Ease(float.NaN, -170f, 0.1f, 1f));
            Assert.AreEqual(12f, GuideHeading.Ease(12f, float.NaN, 0.1f, 1f));
        }

        [Test]
        public void TheWholeTaskIsEveryStepInOrder()
        {
            var frames = TaskFrames.Whole(TutorialStore.BuiltIn(), out var starts, out var titles);
            var cycle = DemoBodySource.Cycle();
            Assert.AreEqual(cycle.Count, frames.Count);
            CollectionAssert.AreEqual(new[] { 0 }, starts);
            CollectionAssert.AreEqual(new[] { "Squat and lift" }, titles);
            Assert.AreEqual(cycle[cycle.Count - 1].t, frames[frames.Count - 1].t, 1e-4f);

            var empty = new Tutorial { id = "no_such_task", title = "Nothing", steps = { new TutorialStep { title = "One" } } };
            Assert.AreEqual(0, TaskFrames.Whole(empty, out starts, out titles).Count);
            Assert.AreEqual(0, starts.Length);
            Assert.AreEqual(0, TaskFrames.Whole(null, out _, out _).Count);
        }

        [Test]
        public void KnobShowsOffTheMarkWithSlack()
        {
            Assert.IsFalse(StandKnobMath.Shown(false, 0.40f), "not yet: within ShowMetres");
            Assert.IsTrue(StandKnobMath.Shown(false, 0.50f));
            Assert.IsTrue(StandKnobMath.Shown(true, 0.35f), "stays until the head is within HideMetres");
            Assert.IsFalse(StandKnobMath.Shown(true, 0.25f));
            Assert.AreEqual(0.5f, StandKnobMath.FloorDistance(new Vector3(0.3f, 1.7f, 0.4f), new Vector3(0f, 0f, 0f)), 1e-5f, "along the floor only");
        }

        [Test]
        public void FacingOffIsMeasuredAlongTheFloor()
        {
            Assert.AreEqual(0f, StandKnobMath.FacingOff(new Vector3(0f, -0.5f, 1f), Vector3.forward), 1e-3f, "looking down at the floor ahead is facing it");
            Assert.AreEqual(90f, StandKnobMath.FacingOff(Vector3.right, Vector3.forward), 1e-3f);
            Assert.AreEqual(0f, StandKnobMath.FacingOff(Vector3.down, Vector3.forward), "straight down says nothing");
            Assert.Greater(StandKnob.ShowMetres, StandKnob.HideMetres);
        }

        [Test]
        public void FrontHeadingIsABodyFacingTheSensor()
        {
            Assert.AreEqual(90f, TraineeFacing.FrontHeading(true), 1e-3f);
            Assert.AreEqual(-90f, TraineeFacing.FrontHeading(false), 1e-3f);
        }

        [Test]
        public void AfterARecentreTheTraineeFigureFacesTheViewer()
        {
            var f = new TraineeFacing();
            float front = TraineeFacing.FrontHeading(true);
            Assert.AreEqual(0f, f.Step(front + 70f, front, 0f), "no recentre, no turn");
            f.Capture(1f);
            for (int i = 0; i < TraineeFacing.CaptureFrames; i++) f.Step(front + 70f + (i % 2 == 0 ? 3f : -3f), front, 1f + i / 30f);
            Assert.IsFalse(f.Pending);
            Assert.AreEqual(-70f, f.Degrees, 0.1f, "the noise averages out");
            var p = Body(70f, out var q);
            GuideHeading.Turn(p, f.Degrees);
            Assert.AreEqual(front, GuideHeading.Of(p, q), 0.1f, "turned, the figure faces the viewer");
            Assert.AreEqual(-70f, f.Step(front + 120f, front, 5f), 1e-4f);
        }

        [Test]
        public void ACaptureEndsEvenUnseen()
        {
            var f = new TraineeFacing();
            float front = TraineeFacing.FrontHeading(true);
            Assert.IsFalse(f.Pending);
            f.Capture(0.2f);
            Assert.IsTrue(f.Pending, "a recentre starts it");
            f.Step(float.NaN, front, 1f);
            Assert.IsTrue(f.Pending, "waits for the body");
            f.Step(float.NaN, front, 0.2f + TraineeFacing.CaptureSeconds + 0.1f);
            Assert.IsFalse(f.Pending, "gives up after CaptureSeconds");
            Assert.AreEqual(0f, f.Degrees, "and keeps the turn it had");
            f.Capture(10f);
            f.Step(front + 30f, front, 10.1f);
            f.Step(float.NaN, front, 10f + TraineeFacing.CaptureSeconds + 0.1f);
            Assert.AreEqual(-30f, f.Degrees, 0.01f);
        }
    }
}
