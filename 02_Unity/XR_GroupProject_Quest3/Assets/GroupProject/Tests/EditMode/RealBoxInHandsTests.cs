using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    public class RealBoxInHandsTests
    {
        const double Dt = 1.0 / 72.0;                         // the headset's hand tracking, a frame
        static readonly ObjectSpec Box = new ObjectSpec { id = "box_3", name = "Large box", kind = "box", size = new[] { 0.40f, 0.30f, 0.30f } };

        static HandHoldRule.Hand H(Vector3 p) => new HandHoldRule.Hand(p);

        static (HandHoldRule hold, Pose shown, Pose grip, double t) Grab()
        {
            var hold = new HandHoldRule();
            var grabs = TrainingObjects.RealGrabs(Box);
            var shown = new Pose(new Vector3(0f, 0f, 1f), Quaternion.identity);
            Pose grip = default;
            Vector3 l = new Vector3(-0.2f, 0.15f, 1f), r = new Vector3(0.2f, 0.15f, 1f);
            double t = 0.0;
            var step = TrainingObjects.HandsHold.Free;
            for (; t < 0.5 && step != TrainingObjects.HandsHold.Held; t += Dt)
                step = TrainingObjects.HandsStep(hold, t, H(l), H(r), shown, grabs, Box.Size, ref grip, null, out shown);
            Assert.AreEqual(TrainingObjects.HandsHold.Held, step, "held in both hands");
            Assert.GreaterOrEqual(t, HandHoldRule.GrabSeconds, "after the rule's grab time");
            Assert.AreEqual(2, hold.Hands);
            Assert.AreEqual(HandHoldRule.DefaultShare, hold.Share, "the 20% hand tolerance");
            Assert.AreEqual(HandHoldRule.DefaultOutsideSeconds, hold.OutsideSeconds, "the 0.4 s release");
            return (hold, shown, grip, t);
        }

        [Test]
        public void ARealBoxWithoutGrabPointsIsHeldAtTheMiddlesOfItsSides()
        {
            var grabs = TrainingObjects.RealGrabs(Box);
            Assert.AreEqual(4, grabs.Count);
            Assert.AreEqual(new Vector3(-0.2f, 0.15f, 0f), grabs[0].P);
            Assert.AreEqual(new Vector3(0f, 0.15f, 0.15f), grabs[3].P);
            var own = Box.Copy();
            own.grab = new List<GrabPoint> { new GrabPoint { Point = new Vector3(-0.2f, 0.1f, 0f), Normal = Vector3.left },
                                             new GrabPoint { Point = new Vector3(0.2f, 0.1f, 0f), Normal = Vector3.right } };
            Assert.AreEqual(2, TrainingObjects.RealGrabs(own).Count, "its own grab points when it has them");
            Assert.AreEqual(0.1f, TrainingObjects.RealGrabs(own)[0].P.y, 1e-6f);
        }

        [Test]
        public void HeldInBothHandsItFollowsThemEachFrameWithoutLag()
        {
            var (hold, shown, grip, t) = Grab();
            var grabs = TrainingObjects.RealGrabs(Box);
            for (int i = 1; i <= 36; i++)
            {
                float k = i / 36f;
                var turn = Quaternion.Euler(0f, 40f * k, 0f);
                Vector3 mid = new Vector3(0f, 0.15f + 0.5f * k, 1f);
                Vector3 l = mid + turn * new Vector3(-0.2f, 0f, 0f), r = mid + turn * new Vector3(0.2f, 0f, 0f);
                var step = TrainingObjects.HandsStep(hold, t, H(l), H(r), shown, grabs, Box.Size, ref grip, null, out shown);
                t += Dt;
                Assert.AreEqual(TrainingObjects.HandsHold.Held, step, "frame " + i);
                Vector3 bottom = mid - turn * new Vector3(0f, 0.15f, 0f);
                Assert.Less(Vector3.Distance(shown.position, bottom), 1e-4f, "where the hands are, this frame (frame " + i + ")");
                Assert.Less(Quaternion.Angle(shown.rotation, turn), 0.05f);
            }
        }

        [Test]
        public void TheMarkersSettleTheGripATenthPerAnswerAndAFarReadingIsLeftOut()
        {
            var (hold, shown, grip, t) = Grab();
            var grabs = TrainingObjects.RealGrabs(Box);
            Vector3 l = new Vector3(-0.2f, 0.15f, 1f), r = new Vector3(0.2f, 0.15f, 1f);
            var byMarkers = new Pose(shown.position + new Vector3(0.02f, 0f, 0f), Quaternion.identity);
            Vector3 before = shown.position;
            for (int i = 0; i < 20; i++)
            {
                TrainingObjects.HandsStep(hold, t, H(l), H(r), shown, grabs, Box.Size, ref grip, byMarkers, out shown);
                t += Dt;
                Assert.LessOrEqual(Vector3.Distance(shown.position, before), 0.0021f, "never a jump: a tenth per answer");
                before = shown.position;
            }
            Assert.Less(Vector3.Distance(shown.position, byMarkers.position), 0.003f, "settled near the markers after 20 answers");
            Assert.AreEqual(TrainingObjects.HandsHold.Held, TrainingObjects.HandsStep(hold, t, H(l), H(r), shown, grabs, Box.Size, ref grip, null, out shown),
                            "the corrections never let go of it");
            var stray = new Pose(shown.position + new Vector3(0.3f, 0f, 0f), Quaternion.identity);
            Vector3 at = shown.position;
            TrainingObjects.HandsStep(hold, t, H(l), H(r), shown, grabs, Box.Size, ref grip, stray, out shown);
            Assert.Less(Vector3.Distance(shown.position, at), 1e-5f);
            Assert.AreEqual(0.1f, TrainingObjects.HandsCorrectShare);
        }

        [Test]
        public void LettingGoUsesTheHoldRule()
        {
            var (hold, shown, grip, t) = Grab();
            var grabs = TrainingObjects.RealGrabs(Box);
            Vector3 l = new Vector3(-0.23f, 0.15f, 1f), r = new Vector3(0.23f, 0.15f, 1f);
            for (int i = 0; i < 72; i++, t += Dt)
                Assert.AreEqual(TrainingObjects.HandsHold.Held, TrainingObjects.HandsStep(hold, t, H(l), H(r), shown, grabs, Box.Size, ref grip, null, out shown));
            l = new Vector3(-0.30f, 0.15f, 1f);
            r = new Vector3(0.30f, 0.15f, 1f);
            double from = t;
            var step = TrainingObjects.HandsHold.Held;
            while (step == TrainingObjects.HandsHold.Held && t - from < 1.0)
            {
                step = TrainingObjects.HandsStep(hold, t, H(l), H(r), shown, grabs, Box.Size, ref grip, null, out shown);
                t += Dt;
            }
            Assert.AreEqual(TrainingObjects.HandsHold.LetGo, step);
            Assert.AreEqual(0.4, t - from, 3 * Dt, "after the 0.4 s release");
            Assert.IsNotEmpty(hold.LetGoBecause);
            Assert.AreEqual(TrainingObjects.HandsHold.Free, TrainingObjects.HandsStep(hold, t, H(l), H(r), shown, grabs, Box.Size, ref grip, null, out _));
        }

        [Test]
        public void OneHandOnlyNeverCarriesTheRealBox()
        {
            var hold = new HandHoldRule();
            var grabs = TrainingObjects.RealGrabs(Box);
            var shown = new Pose(new Vector3(0f, 0f, 1f), Quaternion.identity);
            Pose grip = default;
            for (double t = 0; t < 1.0; t += Dt)
            {
                var step = TrainingObjects.HandsStep(hold, t, H(new Vector3(-0.2f, 0.15f, 1f)), HandHoldRule.Hand.Lost, shown, grabs, Box.Size, ref grip, null, out var world);
                Assert.AreEqual(TrainingObjects.HandsHold.Free, step, "the markers carry it, not one hand (and nothing is let go of)");
                Assert.AreEqual(shown.position, world.position, "it stays where it is");
            }
            var both = TrainingObjects.HandsHold.Free;
            for (double t = 1.0; t < 1.5 && both != TrainingObjects.HandsHold.Held; t += Dt)
                both = TrainingObjects.HandsStep(hold, t, H(new Vector3(-0.2f, 0.15f, 1f)), H(new Vector3(0.2f, 0.15f, 1f)), shown, grabs, Box.Size, ref grip, null, out _);
            Assert.AreEqual(TrainingObjects.HandsHold.Held, both);
        }
    }
}
