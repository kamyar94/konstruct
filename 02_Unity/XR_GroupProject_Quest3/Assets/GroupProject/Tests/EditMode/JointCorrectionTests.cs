using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace XRE.GroupProject.Tests
{
    // The spoken joint corrections' rule
    public class JointCorrectionTests
    {
        const double Dt = 1.0 / 90.0;

        // A posture of the followed joints, every one tracked
        static BodyAngles Pose(Action<BodyAngles> change = null)
        {
            var a = new BodyAngles
            {
                TrunkFlexion = new Angle(20f, JointQuality.Ok),
                NeckFlexion = new Angle(10f, JointQuality.Ok),
            };
            for (int s = 0; s < 2; s++)
            {
                a.UpperArmFlexion[s] = new Angle(30f, JointQuality.Ok);
                a.ElbowFlexion[s] = new Angle(40f, JointQuality.Ok);
                a.KneeFlexion[s] = new Angle(60f, JointQuality.Ok);
            }
            change?.Invoke(a);
            return a;
        }

        static readonly BodyAngles Teaching = Pose();

        static List<(double at, JointCorrection c)> Run(JointCorrectionRule rule, double from, double to, Func<double, BodyAngles> you,
            Func<double, bool> speaking = null, bool on = true, bool waits = false, BodyAngles teaching = null)
        {
            var said = new List<(double, JointCorrection)>();
            for (double t = from; t < to - 1e-9; t += Dt)
            {
                var c = rule.Update(new CorrectionInput
                {
                    Now = t, TrialSeconds = (float)t, On = on, Speaking = speaking != null && speaking(t), GuideWaits = waits,
                    You = you(t), Teaching = teaching ?? Teaching,
                });
                if (c != null) said.Add((t, c));
            }
            return said;
        }

        [Test]
        public void EachJointAndDirectionGivesItsPhrase()
        {
            Assert.AreEqual("Keep your back straighter.", JointCorrectionRule.Phrase(CorrectionJoint.Back, -1, false, 1));
            Assert.AreEqual("Lean forward a little more.", JointCorrectionRule.Phrase(CorrectionJoint.Back, -1, false, -1));
            Assert.AreEqual("Lift your head.", JointCorrectionRule.Phrase(CorrectionJoint.Neck, -1, false, 1));
            Assert.AreEqual("Look down a little more.", JointCorrectionRule.Phrase(CorrectionJoint.Neck, -1, false, -1));
            Assert.AreEqual("Lower your left arm.", JointCorrectionRule.Phrase(CorrectionJoint.Arm, 0, false, 1));
            Assert.AreEqual("Raise your right arm.", JointCorrectionRule.Phrase(CorrectionJoint.Arm, 1, false, -1));
            Assert.AreEqual("Straighten your left elbow.", JointCorrectionRule.Phrase(CorrectionJoint.Elbow, 0, false, 1));
            Assert.AreEqual("Bend your left elbow more.", JointCorrectionRule.Phrase(CorrectionJoint.Elbow, 0, false, -1));
            Assert.AreEqual("Straighten your right knee.", JointCorrectionRule.Phrase(CorrectionJoint.Knee, 1, false, 1));
            Assert.AreEqual("Bend your right knee more.", JointCorrectionRule.Phrase(CorrectionJoint.Knee, 1, false, -1));
            Assert.AreEqual("Bend your knees more.", JointCorrectionRule.Phrase(CorrectionJoint.Knee, -1, true, -1));
            Assert.AreEqual("Straighten your elbows.", JointCorrectionRule.Phrase(CorrectionJoint.Elbow, -1, true, 1));
            Assert.AreEqual("Raise your arms.", JointCorrectionRule.Phrase(CorrectionJoint.Arm, -1, true, -1));
            var all = JointCorrectionRule.AllPhrases;
            Assert.AreEqual(22, all.Count, "22 phrases in all");
            Assert.AreEqual(22, all.Distinct().Count());
        }

        [Test]
        public void TheSidesAreThePersonsOwn()
        {
            var rule = new JointCorrectionRule();
            var said = Run(rule, 1.0, 3.0, t => Pose(a => a.ElbowFlexion[0] = new Angle(10f, JointQuality.Ok)));
            Assert.AreEqual("Bend your left elbow more.", said[0].c.Phrase, "the person's own left (index 0)");
            Assert.AreEqual(0, said[0].c.Side);
            rule = new JointCorrectionRule();
            said = Run(rule, 1.0, 3.0, t => Pose(a => a.ElbowFlexion[1] = new Angle(70f, JointQuality.Ok)));
            Assert.AreEqual("Straighten your right elbow.", said[0].c.Phrase);
            Assert.AreEqual(1, said[0].c.Direction, "more bent than the teaching");
        }

        [Test]
        public void BothSidesOffTheSameWayAreNamedTogether()
        {
            var rule = new JointCorrectionRule();
            var said = Run(rule, 1.0, 3.0, t => Pose(a =>
            {
                a.KneeFlexion[0] = new Angle(30f, JointQuality.Ok);
                a.KneeFlexion[1] = new Angle(25f, JointQuality.Ok);
            }));
            Assert.AreEqual(1, said.Count);
            Assert.AreEqual("Bend your knees more.", said[0].c.Phrase);
            Assert.IsTrue(said[0].c.Both);
            Assert.AreEqual(-35f, said[0].c.Deviation, 1e-4f, "the larger of the two");
            Assert.AreEqual(1, rule.TimesSaid(JointCorrectionRule.SlotOf(CorrectionJoint.Knee, 0)), "it counts for both sides");
            Assert.AreEqual(1, rule.TimesSaid(JointCorrectionRule.SlotOf(CorrectionJoint.Knee, 1)));

            rule = new JointCorrectionRule();
            said = Run(rule, 1.0, 6.0, t => Pose(a =>
            {
                a.KneeFlexion[0] = new Angle(30f, JointQuality.Ok);
                a.KneeFlexion[1] = new Angle(95f, JointQuality.Ok);
            }));
            Assert.AreEqual(2, said.Count, "opposite ways are two corrections");
            Assert.AreEqual("Straighten your right knee.", said[0].c.Phrase, "35 degrees beats 30");
            Assert.AreEqual("Bend your left knee more.", said[1].c.Phrase);
        }

        [Test]
        public void NothingBeforeTheHoldAndTheLargestFirst()
        {
            var rule = new JointCorrectionRule();
            var said = Run(rule, 1.0, 2.0, t => Pose(a =>
            {
                a.ElbowFlexion[0] = new Angle(10f, JointQuality.Ok);   // 30 off
                a.KneeFlexion[1] = new Angle(15f, JointQuality.Ok);    // 45 off
            }));
            Assert.AreEqual(1, said.Count);
            Assert.GreaterOrEqual(said[0].at, 1.0 + JointCorrectionRule.HoldSeconds - 1e-6, "held 0.6 s first");
            Assert.Less(said[0].at, 1.0 + JointCorrectionRule.HoldSeconds + 2 * Dt);
            Assert.AreEqual("Bend your right knee more.", said[0].c.Phrase, "the furthest beyond the threshold first");
            Assert.AreEqual(25f, said[0].c.Beyond, 1e-4f);
        }

        [Test]
        public void OneAtATimeAndNothingQueued()
        {
            var rule = new JointCorrectionRule();
            var said = Run(rule, 1.0, 6.0, t => Pose(a => a.ElbowFlexion[0] = new Angle(10f, JointQuality.Ok)), t => t < 3.0);
            Assert.AreEqual(1, said.Count);
            Assert.GreaterOrEqual(said[0].at, 3.0 - Dt + JointCorrectionRule.GapSeconds - 1e-6);
            Assert.Less(said[0].at, 3.0 + JointCorrectionRule.GapSeconds + 2 * Dt);

            rule = new JointCorrectionRule();
            said = Run(rule, 1.0, 10.0, t => Pose(a => { if (t < 2.0) a.KneeFlexion[0] = new Angle(20f, JointQuality.Ok); }), t => t < 2.5);
            Assert.IsEmpty(said, "nothing stale is said");

            rule = new JointCorrectionRule();
            said = Run(rule, 1.0, 6.0, t => Pose(a =>
            {
                a.ElbowFlexion[0] = new Angle(10f, JointQuality.Ok);
                a.KneeFlexion[1] = new Angle(15f, JointQuality.Ok);
            }));
            Assert.AreEqual(2, said.Count);
            Assert.AreEqual("Bend your right knee more.", said[0].c.Phrase);
            Assert.AreEqual("Bend your left elbow more.", said[1].c.Phrase);
            Assert.GreaterOrEqual(said[1].at - said[0].at, JointCorrectionRule.StartingSeconds + JointCorrectionRule.GapSeconds - 1e-6);
        }

        [Test]
        public void TheSameJointWaitsEightSecondsAndIsSaidAtMostThreeTimes()
        {
            var rule = new JointCorrectionRule();
            var said = Run(rule, 1.0, 40.0, t => Pose(a => a.ElbowFlexion[0] = new Angle(10f, JointQuality.Ok)));
            Assert.AreEqual(JointCorrectionRule.MostTimes, said.Count, "after a third time it is not said again in the try");
            for (int i = 1; i < said.Count; i++)
                Assert.GreaterOrEqual(said[i].at - said[i - 1].at, JointCorrectionRule.RepeatSeconds - 1e-6, "the repeat pause");
            Assert.Less(said[1].at - said[0].at, JointCorrectionRule.RepeatSeconds + 2 * Dt, "said again once the pause is over");
            Assert.AreEqual(3, rule.TimesSaid(JointCorrectionRule.SlotOf(CorrectionJoint.Elbow, 0)));
            rule.Reset();
            Assert.AreEqual(0, rule.TimesSaid(JointCorrectionRule.SlotOf(CorrectionJoint.Elbow, 0)), "a new try starts again");
        }

        [Test]
        public void AJointCountsAsBackWithinOnlyFiveDegreesInside()
        {
            var rule = new JointCorrectionRule();
            float Off(double t) => t >= 1.4 && t < 1.5 ? 17f : 25f;
            var said = Run(rule, 1.0, 2.5, t => Pose(a => a.ElbowFlexion[0] = new Angle(40f - Off(t), JointQuality.Ok)));
            Assert.AreEqual(1, said.Count);
            Assert.Less(said[0].at, 1.6 + 2 * Dt, "not counted as corrected at 17");

            rule = new JointCorrectionRule();
            float Dip(double t) => t >= 1.4 && t < 1.5 ? 14f : 25f;
            said = Run(rule, 1.0, 3.0, t => Pose(a => a.ElbowFlexion[0] = new Angle(40f - Dip(t), JointQuality.Ok)));
            Assert.AreEqual(1, said.Count);
            Assert.GreaterOrEqual(said[0].at, 1.5 + JointCorrectionRule.HoldSeconds - Dt - 1e-6);
        }

        [Test]
        public void HeldOrLostJointsAreNeverCorrected()
        {
            foreach (var q in new[] { JointQuality.Held, JointQuality.Lost })
            {
                var rule = new JointCorrectionRule();
                var said = Run(rule, 1.0, 10.0, t => Pose(a => a.ElbowFlexion[0] = new Angle(0f, q)));
                Assert.IsEmpty(said, q.ToString());
            }
            var inferred = new JointCorrectionRule();
            Assert.AreEqual(1, Run(inferred, 1.0, 3.0, t => Pose(a => a.ElbowFlexion[0] = new Angle(0f, JointQuality.Inferred))).Count,
                "a joint the sensor infers is still seen");
            var noTeaching = new JointCorrectionRule();
            Assert.IsEmpty(Run(noTeaching, 1.0, 5.0, t => Pose(a => a.ElbowFlexion[0] = new Angle(0f, JointQuality.Ok)),
                teaching: Pose(a => a.ElbowFlexion[0] = new Angle(40f, JointQuality.Lost))), "nor against a teaching joint that is not there");
        }

        [Test]
        public void NothingWhileTheGuideWaitsInTheFirstSecondOrWithTheVoiceGuideOff()
        {
            Func<double, BodyAngles> off = t => Pose(a => a.ElbowFlexion[0] = new Angle(0f, JointQuality.Ok));
            Assert.IsEmpty(Run(new JointCorrectionRule(), 0.0, 10.0, off, waits: true), "while the guide waits for the trainee");
            Assert.IsEmpty(Run(new JointCorrectionRule(), 0.0, 10.0, off, on: false), "with the voice guide or the corrections off");
            var rule = new JointCorrectionRule();
            var said = Run(rule, 0.0, 3.0, off);
            Assert.AreEqual(1, said.Count);
            Assert.GreaterOrEqual(said[0].at, JointCorrectionRule.WarmUpSeconds + JointCorrectionRule.HoldSeconds - Dt - 1e-6,
                "nothing compared in the first second, then the hold");
            Assert.IsEmpty(Run(new JointCorrectionRule(), 1.0, 5.0, t => null), "nothing without a tracked trainee");
        }

        [Test]
        public void TheThresholdSaysHowFarOffAJointMayBe()
        {
            Func<double, BodyAngles> off25 = t => Pose(a => a.ElbowFlexion[0] = new Angle(15f, JointQuality.Ok));
            Assert.IsEmpty(Run(new JointCorrectionRule { Threshold = 30 }, 1.0, 5.0, off25), "25 off is within 30");
            Assert.AreEqual(1, Run(new JointCorrectionRule { Threshold = 20 }, 1.0, 5.0, off25).Count);
            Assert.AreEqual(1, Run(new JointCorrectionRule { Threshold = 10 }, 1.0, 5.0, t => Pose(a => a.ElbowFlexion[0] = new Angle(28f, JointQuality.Ok))).Count,
                "a smaller value corrects sooner");
        }

        [Test]
        public void TheGuideWaitsWhenItsPointStandsStill()
        {
            var w = new GuideWaitWatch();
            Assert.IsFalse(w.Step(0f, true, false, 10.0));
            Assert.IsFalse(w.Step(0f, true, false, 10.4));
            Assert.IsTrue(w.Step(0f, true, false, 10.6), "Follow my pace holding for the trainee");
            Assert.IsFalse(w.Step(3f, true, false, 10.7), "moving on again");
            Assert.IsTrue(w.Step(3f, true, true, 10.8), "at the end of its recording");
            Assert.IsFalse(w.Step(3f, false, false, 20.0), "in real time it never waits");
        }

        [Test]
        public void TheRecordAndTheStepEndLine()
        {
            var c = new JointCorrection { Joint = CorrectionJoint.Knee, Side = -1, Both = true, Direction = -1, Deviation = -33.36f, Threshold = 25, Phrase = "Bend your knees more." };
            var r = JointCorrectionRule.Record(c, 3.3f, 2);
            Assert.AreEqual(3.3f, r.at, 1e-4f);
            Assert.AreEqual(2, r.step);
            Assert.AreEqual("knee", r.joint);
            Assert.AreEqual("both", r.side);
            Assert.AreEqual("less bent", r.direction);
            Assert.AreEqual(-33.4f, r.degrees, 1e-4f);
            Assert.AreEqual(25, r.threshold);
            Assert.AreEqual("Bend your knees more.", r.phrase);
            var elbow = JointCorrectionRule.Record(new JointCorrection { Joint = CorrectionJoint.Elbow, Side = 0, Direction = -1, Deviation = -30f, Threshold = 20 }, 1f, 0);
            var back = JointCorrectionRule.Record(new JointCorrection { Joint = CorrectionJoint.Back, Side = -1, Direction = 1, Deviation = 22f, Threshold = 20 }, 5f, 0);
            Assert.AreEqual("", back.side);
            Assert.AreEqual("3 corrections spoken: left elbow twice, back once.", JointCorrectionRule.Summary(new List<SpokenCorrection> { elbow, back, elbow }));
            Assert.AreEqual("1 correction spoken: knees once.", JointCorrectionRule.Summary(new List<SpokenCorrection> { r }));
            Assert.AreEqual("", JointCorrectionRule.Summary(new List<SpokenCorrection>()));
            Assert.AreEqual("", JointCorrectionRule.Summary(null));
        }
    }
}
