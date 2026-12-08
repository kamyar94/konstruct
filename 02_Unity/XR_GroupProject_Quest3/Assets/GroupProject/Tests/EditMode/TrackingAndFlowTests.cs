using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    public class AngleTests
    {
        static BodyAngles AnglesAt(float t)
        {
            var s = new BodySample();
            DemoBodySource.Pose(t, s);
            var q = new JointQuality[KJ.Count];
            var a = new BodyAngles();
            JointAngles.Compute(s.Positions, q, new Ground(s.Floor, s.Positions).Up, a);
            return a;
        }

        [Test]
        public void DemoPoseStandingReadsItsBuiltInAngles()
        {
            BodyAngles a = AnglesAt(0f);   // start of the cycle
            Assert.AreEqual(8f, a.TrunkFlexion.Value, 0.5f);
            Assert.AreEqual(0f, a.KneeFlexion[0].Value, 0.5f);
            Assert.AreEqual(0f, a.KneeFlexion[1].Value, 0.5f);
            Assert.AreEqual(0f, a.TrunkSideBend.Value, 0.5f);
        }

        [Test]
        public void DemoPoseBottomOfLiftReadsItsBuiltInAngles()
        {
            BodyAngles a = AnglesAt(DemoBodySource.DeepAt);
            Assert.AreEqual(DemoBodySource.TrunkDeep, a.TrunkFlexion.Value, 0.5f);
            Assert.AreEqual(DemoBodySource.KneeDeep, a.KneeFlexion[0].Value, 0.5f);
            Assert.AreEqual(DemoBodySource.KneeDeep, a.KneeFlexion[1].Value, 0.5f);
            Assert.AreEqual(DemoBodySource.KneeDeep, a.PeakKnee(), 0.5f);
        }

        [Test]
        public void TrunkFlexionIsMeasuredFromTheFloorPlaneNotTheSensorAxes()
        {
            var s = new BodySample();
            DemoBodySource.Pose(0f, s);
            Quaternion tilt = Quaternion.AngleAxis(15f, Vector3.right);
            for (int k = 0; k < KJ.Count; k++) s.Positions[k] = tilt * s.Positions[k];
            Vector3 n = tilt * Vector3.up;
            var a = new BodyAngles();
            JointAngles.Compute(s.Positions, new JointQuality[KJ.Count], n, a);
            Assert.AreEqual(8f, a.TrunkFlexion.Value, 0.5f);
        }

        [TestCase(10f, Band.Good)]
        [TestCase(-25f, Band.Warn)]
        [TestCase(45f, Band.Warn)]
        [TestCase(61f, Band.Bad)]
        public void TrunkBandsFollowReba(float v, Band expected) => Assert.AreEqual(expected, JointAngles.TrunkFlexionBand(v));

        [TestCase(20f, Band.Good)]
        [TestCase(45f, Band.Warn)]
        [TestCase(75f, Band.Bad)]
        public void KneeBandsFollowReba(float v, Band expected) => Assert.AreEqual(expected, JointAngles.KneeBand(v));

        [Test]
        public void LostJointsGiveInvalidAnglesAndNeutralBands()
        {
            var s = new BodySample();
            DemoBodySource.Pose(0f, s);
            var q = new JointQuality[KJ.Count];
            q[KJ.KneeLeft] = JointQuality.Lost;
            var a = new BodyAngles();
            JointAngles.Compute(s.Positions, q, Vector3.up, a);
            Assert.IsFalse(a.KneeFlexion[0].Valid);
            Assert.IsTrue(a.KneeFlexion[1].Valid);
            var bands = new Band[KJ.Count];
            JointAngles.JointBands(a, bands);
            Assert.AreEqual(Band.Neutral, bands[KJ.KneeLeft]);
        }
    }

    public class StabilizerTests
    {
        static (SkeletonStabilizer stab, BodySample s, Vector3[] outP, JointQuality[] outQ, double t) Learned()
        {
            var s = new BodySample();
            DemoBodySource.Pose(0f, s);
            var stab = new SkeletonStabilizer();
            var outP = new Vector3[KJ.Count];
            var outQ = new JointQuality[KJ.Count];
            double t = 0;
            for (int i = 0; i < 20; i++, t += 1.0 / 30) stab.Update(1, s.Positions, s.States, Vector3.up, t, outP, outQ);
            return (stab, s, outP, outQ, t);
        }

        [Test]
        public void PlausibleGuessedJointIsUsed()
        {
            var (stab, s, outP, outQ, t) = Learned();
            s.States[KJ.KneeLeft] = 1;
            stab.Update(1, s.Positions, s.States, Vector3.up, t, outP, outQ);
            Assert.AreEqual(JointQuality.Inferred, outQ[KJ.KneeLeft]);
            Assert.IsTrue(outQ[KJ.KneeLeft] != JointQuality.Lost, "angles stay valid while sitting");
        }

        [Test]
        public void SingleFrameJumpIsIgnored()
        {
            var (stab, s, outP, outQ, t) = Learned();
            Vector3 good = s.Positions[KJ.AnkleLeft];
            s.States[KJ.AnkleLeft] = 1;
            s.Positions[KJ.AnkleLeft] = good + new Vector3(0f, 0.1f, -0.35f);
            stab.Update(1, s.Positions, s.States, Vector3.up, t, outP, outQ);
            Assert.AreEqual(JointQuality.Held, outQ[KJ.AnkleLeft]);
            Assert.Less(Vector3.Distance(outP[KJ.AnkleLeft], good), 0.02f, "the kick is not shown");
            s.Positions[KJ.AnkleLeft] = good;
            stab.Update(1, s.Positions, s.States, Vector3.up, t + 1.0 / 30, outP, outQ);
            Assert.AreEqual(JointQuality.Inferred, outQ[KJ.AnkleLeft]);
        }

        [Test]
        public void MoveThatPersistsIsAcceptedAfterFourFrames()
        {
            var (stab, s, outP, outQ, t) = Learned();
            s.States[KJ.KneeLeft] = 1;
            s.Positions[KJ.KneeLeft] += new Vector3(0.3f, 0f, 0f);
            for (int i = 1; i <= 3; i++)
            {
                stab.Update(1, s.Positions, s.States, Vector3.up, t + i / 30.0, outP, outQ);
                Assert.AreEqual(JointQuality.Held, outQ[KJ.KneeLeft], $"frame {i} held");
            }
            stab.Update(1, s.Positions, s.States, Vector3.up, t + 4 / 30.0, outP, outQ);
            Assert.AreEqual(JointQuality.Inferred, outQ[KJ.KneeLeft], "accepted on the fourth frame");
        }

        [Test]
        public void HiddenLegIsHeldThreeSecondsAndArmOneSecond()
        {
            var (stab, s, outP, outQ, t) = Learned();
            s.States[KJ.KneeLeft] = 0;
            s.States[KJ.ElbowRight] = 0;
            stab.Update(1, s.Positions, s.States, Vector3.up, t + 0.5, outP, outQ);
            Assert.AreEqual(JointQuality.Held, outQ[KJ.KneeLeft]);
            Assert.AreEqual(JointQuality.Held, outQ[KJ.ElbowRight]);
            stab.Update(1, s.Positions, s.States, Vector3.up, t + 1.5, outP, outQ);
            Assert.AreEqual(JointQuality.Held, outQ[KJ.KneeLeft], "legs are held longer");
            Assert.AreEqual(JointQuality.Lost, outQ[KJ.ElbowRight]);
            Vector3 held = outP[KJ.KneeLeft];
            stab.Update(1, s.Positions, s.States, Vector3.up, t + 3.5, outP, outQ);
            Assert.AreEqual(JointQuality.Lost, outQ[KJ.KneeLeft]);
            Assert.AreEqual(JointQuality.Lost, outQ[KJ.AnkleLeft], "children of a lost joint are lost too");
            Assert.Less(Vector3.Distance(outP[KJ.KneeLeft], held), 0.01f, "a lost joint stays at its last good place");
        }

        [Test]
        public void KneeBentBackwardsIsRejected()
        {
            var s = new BodySample();
            DemoBodySource.Pose(0f, s);
            s.Positions[KJ.KneeLeft] += new Vector3(0f, 0f, 0.15f);
            var bad = new bool[KJ.Count];
            JointAngles.ImplausibleJoints(s.Positions, Vector3.up, bad);
            Assert.IsTrue(bad[KJ.KneeLeft]);
            Assert.IsFalse(bad[KJ.KneeRight]);
        }
    }

    public class FlowTests
    {
        GameObject go;
        TrainingFlowManager flow;

        [SetUp]
        public void SetUp()
        {
            go = new GameObject("Flow");
            flow = go.AddComponent<TrainingFlowManager>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(go);

        [Test]
        public void LearnTriesEachStepThenReturnsToTheMenu()
        {
            Assert.AreEqual(TrainingState.Menu, flow.State);
            flow.Next();
            Assert.AreEqual(TrainingState.Menu, flow.State, "Next does nothing in the menu");
            flow.StartLearn();
            Assert.AreEqual(TrainingState.Demonstration, flow.State);
            for (int attempt = 1; attempt <= TrainingFlowManager.TrialsPerSession; attempt++)
            {
                Assert.AreEqual(TrainingState.Demonstration, flow.State, "the step's start");
                Assert.AreEqual(attempt, flow.Trial);
                flow.Next();
                Assert.AreEqual(TrainingState.Practice, flow.State);
                Assert.AreEqual(attempt, flow.Trial);
                flow.Next();
                Assert.AreEqual(TrainingState.Feedback, flow.State, "the step's end");
                Assert.IsFalse(flow.CanRetry);
                if (attempt < TrainingFlowManager.TrialsPerSession) flow.TryStepAgain();
            }
            Assert.IsTrue(flow.LastStep, "the built-in task has one step");
            flow.Next();
            Assert.AreEqual(TrainingState.Menu, flow.State);
            Assert.AreEqual(TrainingMode.None, flow.Mode);
            Assert.AreEqual(3, flow.Results.Count);
            Assert.AreEqual(3, flow.Tries.Count);
        }

        [Test]
        public void TeachOpensTheEditorAndReturnsToTheMenu()
        {
            flow.StartTeach();
            Assert.AreEqual(TrainingMode.Teach, flow.Mode);
            Assert.AreEqual(TrainingState.Demonstration, flow.State);
            flow.Next();
            Assert.AreEqual(TrainingState.Demonstration, flow.State, "the editor drives Teach, not Next");
            flow.BackToMenu();
            Assert.AreEqual(TrainingState.Menu, flow.State);
            Assert.AreEqual(TrainingMode.None, flow.Mode);
        }

        [Test]
        public void MenuIsReachableFromEveryStateAndStartIsIgnoredOutsideIt()
        {
            flow.StartLearn();
            flow.Next();
            flow.StartTeach();
            Assert.AreEqual(TrainingMode.Learn, flow.Mode, "a new session cannot start mid-trial");
            flow.BackToMenu();
            Assert.AreEqual(TrainingState.Menu, flow.State);
            flow.StartTeach();
            Assert.AreEqual(TrainingMode.Teach, flow.Mode);
        }

        [Test]
        public void StateChangedEventFires()
        {
            TrainingState? seen = null;
            flow.StateChanged += s => seen = s;
            flow.StartLearn();
            Assert.AreEqual(TrainingState.Demonstration, seen);
        }

        [Test]
        public void TrialStatsSummariseTrunkAndKnee()
        {
            var stats = new TrialStats();
            var a = new BodyAngles();
            a.KneeFlexion[0] = new Angle(40f, JointQuality.Ok);
            a.KneeFlexion[1] = new Angle(50f, JointQuality.Ok);
            a.TrunkFlexion = new Angle(10f, JointQuality.Ok);
            stats.Add(a, 1f);
            a.TrunkFlexion = new Angle(70f, JointQuality.Ok);
            stats.Add(a, 1f);
            a.TrunkFlexion = new Angle(0f, JointQuality.Lost);
            stats.Add(a, 1f);
            Assert.AreEqual(3f, stats.Seconds, 1e-4f);
            Assert.AreEqual(2f, stats.TrackedSeconds, 1e-4f);
            Assert.AreEqual(70f, stats.PeakTrunk, 1e-4f);
            Assert.AreEqual(50f, stats.PeakKnee, 1e-4f);
            Assert.AreEqual(0.5f, stats.ShareTrunkAbove20, 1e-4f);
            Assert.AreEqual(TrialStats.AdviceTooFar, stats.Advice(), "past 60 degrees: the back bent too far (no figure spoken)");
        }

        [Test]
        public void EmptyTrialSaysNothingWasTracked()
        {
            StringAssert.Contains("No body was tracked", new TrialStats().Summary());
        }
    }
}
