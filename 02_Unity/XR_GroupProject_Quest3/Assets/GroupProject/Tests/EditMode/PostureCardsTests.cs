using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using XRE.GroupProject.Anatomy;

namespace XRE.GroupProject.Tests
{
    // Tests the posture display's joint cards, angles, squat reference lift and carton held by contact
    public class PostureCardsTests
    {
        static BodyAngles AnglesAt(float t, out BodySample s)
        {
            s = new BodySample();
            DemoBodySource.Pose(t, s);
            var q = new JointQuality[KJ.Count];
            var a = new BodyAngles();
            JointAngles.Compute(s.Positions, q, new Ground(s.Floor, s.Positions).Up, a);
            return a;
        }

        [Test]
        public void WristAndAnkleAnglesFromTheJoints()
        {
            var P = new Vector3[KJ.Count];
            var q = new JointQuality[KJ.Count];
            P[KJ.SpineBase] = new Vector3(0f, 1f, 0f);
            P[KJ.SpineMid] = new Vector3(0f, 1.25f, 0f);
            P[KJ.SpineShoulder] = new Vector3(0f, 1.5f, 0f);
            P[KJ.Neck] = new Vector3(0f, 1.57f, 0f);
            P[KJ.Head] = new Vector3(0f, 1.7f, 0f);
            for (int s = 0; s < 2; s++)
            {
                float x = s == 0 ? -1f : 1f;
                int sh = s == 0 ? KJ.ShoulderLeft : KJ.ShoulderRight, hp = s == 0 ? KJ.HipLeft : KJ.HipRight;
                P[sh] = new Vector3(0.18f * x, 1.47f, 0f);
                P[sh + 1] = new Vector3(0.18f * x, 1.17f, 0f);
                P[sh + 2] = new Vector3(0.18f * x, 0.90f, 0f);
                P[sh + 3] = new Vector3(0.18f * x, 0.82f, 0f);
                P[hp] = new Vector3(0.12f * x, 0.96f, 0f);
                P[hp + 1] = new Vector3(0.12f * x, 0.50f, 0f);
                P[hp + 2] = new Vector3(0.12f * x, 0.08f, 0f);
                P[hp + 3] = new Vector3(0.12f * x, 0.03f, -0.13f);
            }
            P[KJ.HandTipLeft] = P[KJ.WristLeft] + new Vector3(0f, -Mathf.Cos(30f * Mathf.Deg2Rad), -Mathf.Sin(30f * Mathf.Deg2Rad)) * 0.14f;
            P[KJ.HandTipRight] = P[KJ.WristRight] + Vector3.down * 0.14f;
            P[KJ.KneeRight] = P[KJ.AnkleRight] + new Vector3(0f, Mathf.Cos(25f * Mathf.Deg2Rad), -Mathf.Sin(25f * Mathf.Deg2Rad)) * 0.42f;
            var a = new BodyAngles();
            JointAngles.Compute(P, q, Vector3.up, a);
            Assert.AreEqual(30f, a.WristDeviation[0].Value, 0.5f, "the left hand bent 30 degrees from the forearm");
            Assert.AreEqual(0f, a.WristDeviation[1].Value, 0.5f, "the right wrist straight");
            Assert.AreEqual(0f, a.AnkleFlexion[0].Value, 0.5f, "the left shank upright");
            Assert.AreEqual(25f, a.AnkleFlexion[1].Value, 0.5f, "the right shank leaning forward over the foot");
            q[KJ.HandTipLeft] = JointQuality.Inferred;
            JointAngles.Compute(P, q, Vector3.up, a);
            Assert.AreEqual(0f, a.WristDeviation[0].Value, 0.5f, "the hand joint lies on the forearm's line");
            q[KJ.WristLeft] = JointQuality.Lost;
            JointAngles.Compute(P, q, Vector3.up, a);
            Assert.IsFalse(a.WristDeviation[0].Valid);
        }

        [TestCase(10f, Band.Good)]
        [TestCase(15f, Band.Good)]
        [TestCase(16f, Band.Warn)]
        [TestCase(50f, Band.Warn)]
        public void WristBandFollowsReba(float v, Band b) => Assert.AreEqual(b, JointAngles.WristBand(v));

        [TestCase(0f, Band.Good)]
        [TestCase(28f, Band.Good)]
        [TestCase(35f, Band.Warn)]
        [TestCase(45f, Band.Bad)]
        [TestCase(-20f, Band.Warn)]
        public void AnkleBandsAreTheTrainersOwn(float v, Band b)
        {
            Assert.AreEqual(b, JointAngles.AnkleBand(v));
            Assert.AreEqual(b, AngleDial.BandOf(AngleDial.Ankle, v, float.NaN), "the pictogram's arc agrees");
        }

        [Test]
        public void ElbowIsRebaWhileCarryingAndSafeWhenStraightWithEmptyHands()
        {
            Assert.AreEqual(Band.Warn, JointAngles.ElbowCardBand(10f, true), "straight arm while carrying: REBA's two points");
            Assert.AreEqual(Band.Good, JointAngles.ElbowCardBand(80f, true));
            Assert.AreEqual(Band.Good, JointAngles.ElbowCardBand(10f, false), "a hanging arm is fine");
            Assert.AreEqual(Band.Warn, JointAngles.ElbowCardBand(120f, false));
            foreach (float v in new[] { 5f, 30f, 70f, 99f, 110f, 140f })
            {
                Assert.AreEqual(JointAngles.ElbowCardBand(v, true), AngleDial.BandOf(AngleDial.Elbow, v, float.NaN), "carrying " + v);
                Assert.AreEqual(JointAngles.ElbowCardBand(v, false), AngleDial.BandOf(AngleDial.ElbowRelaxed, v, float.NaN), "empty " + v);
            }
            var p = new PostureInput { HasBody = true, Holding = false };
            Assert.AreSame(AngleDial.ElbowRelaxed, Joints.Of(JointId.ElbowL).SpecFor(p));
            p.Holding = true;
            Assert.AreSame(AngleDial.Elbow, Joints.Of(JointId.ElbowL).SpecFor(p));
        }

        [Test]
        public void TwelveJointsEachWithTheirOwnSide()
        {
            Assert.AreEqual(12, Joints.All.Length);
            for (int i = 0; i < Joints.Count; i++) Assert.AreEqual((JointId)i, Joints.All[i].Id, "in the order of JointId");
            var p = PostureInput.Moment("stoop");
            Assert.AreEqual(p.UpperArmFlexion[0], Joints.Of(JointId.UpperArmL).Get(p));
            Assert.AreEqual(p.UpperArmFlexion[1], Joints.Of(JointId.UpperArmR).Get(p));
            Assert.AreEqual(p.WristDeviation[1], Joints.Of(JointId.WristR).Get(p));
            Assert.AreEqual(p.AnkleFlexion[0], Joints.Of(JointId.AnkleL).Get(p));
            Assert.AreEqual("L", Joints.Of(JointId.KneeL).SideLetter);
            Assert.AreEqual("", Joints.Of(JointId.Back).SideLetter);
            Assert.IsTrue(Joints.Of(JointId.WristL).Noisy && Joints.Of(JointId.WristR).Noisy, "the wrists are smoothed harder");
        }

        [Test]
        public void ScoresByBandClosenessAndRising()
        {
            float s = JointRanking.ScoreOf(AngleDial.BackBend, 10f, float.NaN, 0f, out Band b, out bool rising);
            Assert.AreEqual(Band.Good, b);
            Assert.AreEqual(1f + 0.8f * (1f - 10f / 30f), s, 1e-4f, "safe, 10 degrees from caution");
            float near = JointRanking.ScoreOf(AngleDial.BackBend, 19f, float.NaN, 0f, out _, out _);
            Assert.Greater(near, s, "closer to caution scores more");
            float risingScore = JointRanking.ScoreOf(AngleDial.BackBend, 19f, float.NaN, 40f, out _, out rising);
            Assert.AreEqual(near + 0.5f, risingScore, 1e-4f, "rising toward caution at 40 degrees a second adds the full rise");
            Assert.IsTrue(rising);
            float falling = JointRanking.ScoreOf(AngleDial.BackBend, 19f, float.NaN, -40f, out _, out rising);
            Assert.AreEqual(near, falling, 1e-4f, "moving away from caution adds nothing");
            Assert.IsFalse(rising);
            float high = JointRanking.ScoreOf(AngleDial.BackBend, 70f, float.NaN, 0f, out b, out _);
            Assert.AreEqual(Band.Bad, b);
            Assert.AreEqual(3f + 0.8f * (10f / 30f), high, 1e-4f, "in the high band, by how deep");
            Assert.AreEqual(2f, JointRanking.ScoreOf(AngleDial.Elbow, 5f, float.NaN, 0f, out b, out _), 1e-4f);
            Assert.AreEqual(Band.Warn, b);
            Assert.AreEqual(2f, JointRanking.ScoreOf(AngleDial.Neck, 40f, float.NaN, 30f, out _, out _), 1e-4f);
            JointRanking.ScoreOf(AngleDial.Knee, 100f, 90f, 0f, out b, out _);
            Assert.AreEqual(Band.Good, b);
            float knee = JointRanking.ScoreOf(AngleDial.Knee, 10f, 90f, 0f, out b, out _);
            Assert.AreEqual(Band.Bad, b);
            Assert.AreEqual(3.8f, knee, 1e-4f, "far from the guide: deep in the high band");
        }

        static PostureInput Calm()
        {
            var p = PostureInput.Moment("standing");
            p.GuideTrunk = p.GuideNeck = p.GuideArm = float.NaN;
            for (int s = 0; s < 2; s++) p.GuideKnee[s] = p.GuideUpperArm[s] = float.NaN;
            return p;
        }

        [Test]
        public void TheFiveRiskiestShowRiskiestOnTop()
        {
            var r = new JointRanking();
            var p = Calm();
            p.TrunkFlexion = 70f;        // high
            p.KneeFlexion[0] = 45f;      // caution
            p.NeckFlexion = 30f;         // caution
            r.Update(p, 0.0);
            Assert.AreEqual(JointRanking.Shown, r.Order.Count);
            Assert.AreEqual(JointId.Back, r.Order[0]);
            Assert.IsTrue(r.IsShown(JointId.KneeL) && r.IsShown(JointId.Neck));
            Assert.Less(r.SlotOf(JointId.KneeL), r.SlotOf(JointId.AnkleL) < 0 ? 99 : r.SlotOf(JointId.AnkleL));
            Assert.AreEqual(Band.Bad, r.BandOf(JointId.Back));
            Assert.AreEqual(Band.Warn, r.BandOf(JointId.KneeL));
            p.HasBody = false;
            r.Update(p, 0.1);
            Assert.IsTrue(float.IsNaN(r.Value(JointId.Back)));
            Assert.AreEqual(JointRanking.Shown, r.Order.Count);
        }

        [Test]
        public void ANewRiskTakesItsPlaceAfterTheDwellAndIsMarked()
        {
            var r = new JointRanking();
            var p = Calm();
            double t = 0.0;
            for (int i = 0; i < 20; i++, t += 0.1) r.Update(p, t);
            Assert.IsFalse(r.IsShown(JointId.AnkleR), "a calm right ankle is not among the five");
            p.AnkleFlexion[1] = 48f;
            r.Update(p, t);
            Assert.IsTrue(r.IsShown(JointId.AnkleR), "the cards shown have stayed their second, so it takes a place at once");
            Assert.Greater(r.Glow(JointId.AnkleR, t), 0.99f, "marked as just moved up");
            Assert.AreEqual(0f, r.Glow(JointId.AnkleR, t + JointRanking.RiseGlow + 0.01), 1e-4f, "the mark fades");
            for (int i = 0; i < 12; i++) { t += 0.1; r.Update(p, t); }
            Assert.AreEqual(JointId.AnkleR, r.Order[0], "on top within a second or so");
        }

        [Test]
        public void TwoJointsTradingPlacesDoNotFlicker()
        {
            var r = new JointRanking();
            var p = Calm();
            double t = 0.0;
            int changes = 0;
            var before = new List<JointId>();
            for (int i = 0; i < 100; i++, t += 0.1)
            {
                bool flip = (i / 2) % 2 == 0;
                p.KneeFlexion[0] = flip ? 50f : 49f;
                p.KneeFlexion[1] = flip ? 49f : 50f;
                r.Update(p, t);
                if (before.Count > 0 && !Same(before, r.Order)) changes++;
                before.Clear();
                before.AddRange(r.Order);
            }
            Assert.AreEqual(0, changes, "scores within the margin never reorder the cards");
        }

        static bool Same(List<JointId> a, IReadOnlyList<JointId> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) return false;
            return true;
        }

        [Test]
        public void WithinABandTheOrderChangesAtMostOnceASecond()
        {
            var r = new JointRanking();
            var p = Calm();
            double t = 0.0, last = double.NegativeInfinity;
            var before = new List<JointId>();
            float minGap = float.MaxValue;
            for (int i = 0; i < 300; i++, t += 1.0 / 30.0)
            {
                p.KneeFlexion[0] = 45f + 14f * Mathf.Sin((float)t * 3f);
                p.KneeFlexion[1] = 45f + 14f * Mathf.Cos((float)t * 3f);
                r.Update(p, t);
                if (before.Count > 0 && !Same(before, r.Order))
                {
                    if (!double.IsNegativeInfinity(last)) minGap = Mathf.Min(minGap, (float)(t - last));
                    last = t;
                }
                before.Clear();
                before.AddRange(r.Order);
            }
            Assert.GreaterOrEqual(minGap, JointRanking.Dwell - 0.05f, "never two reorders within a second");
        }

        // A card in a safer band never stays above one in a worse band
        [Test]
        public void AWorseBandRisesAboveASaferOneQuickly()
        {
            var r = new JointRanking();
            var p = Calm();
            double t = 0.0;
            for (int i = 0; i < 75; i++, t += 1.0 / 30.0)
            {
                p.AnkleFlexion[0] = p.AnkleFlexion[1] = 4f + 24f * Mathf.Min(1f, i / 45f);
                p.TrunkFlexion = 12f;
                r.Update(p, t);
            }
            Assert.Less(r.SlotOf(JointId.AnkleL), r.SlotOf(JointId.Back), "rising ankles first");
            int moved = -1;
            for (int i = 0; i < 60; i++, t += 1.0 / 30.0)
            {
                p.TrunkFlexion = 32f;
                p.AnkleFlexion[0] = p.AnkleFlexion[1] = 28f;
                r.Update(p, t);
                if (moved < 0 && r.SlotOf(JointId.Back) == 0) moved = i;
            }
            Assert.GreaterOrEqual(moved, 0, "the back bend in caution comes to the top");
            Assert.LessOrEqual(moved / 30f, JointRanking.BandSettle + JointRanking.QuickDwell + 0.1f, "within the settle and the quick dwell");
            Assert.AreEqual(Band.Warn, r.SettledBandOf(JointId.Back));
        }

        [Test]
        public void AHiddenWristIsHeldThenLetGo()
        {
            var r = new JointRanking();
            var p = Calm();
            p.WristDeviation[0] = 30f;
            double t = 0.0;
            for (int i = 0; i < 30; i++, t += 0.1) r.Update(p, t);
            Assert.AreEqual(30f, r.Value(JointId.WristL), 0.5f, "smoothed toward the reading");
            float scoreSeen = r.Score(JointId.WristL);
            p.WristDeviation[0] = float.NaN;
            t += 0.1;
            r.Update(p, t);
            Assert.IsTrue(r.Held(JointId.WristL), "not seen: its last value is kept");
            Assert.AreEqual(30f, r.Value(JointId.WristL), 0.5f);
            Assert.AreEqual(scoreSeen - JointRanking.HeldPenalty, r.Score(JointId.WristL), 1e-3f, "and scored a little lower");
            t += JointRanking.HoldSeconds + 0.1;
            r.Update(p, t);
            Assert.IsFalse(r.Held(JointId.WristL));
            Assert.IsTrue(float.IsNaN(r.Value(JointId.WristL)), "let go after the hold");
            p.WristDeviation[0] = 0f;
            r.Update(p, t + 0.1);
            p.WristDeviation[0] = 40f;
            r.Update(p, t + 0.2);
            Assert.Less(r.Value(JointId.WristL), 20f, "one frame later it is still on its way");
        }

        // the squat reference lift

        [Test]
        public void TheReferenceLiftIsASquatThatReachesTheHolds()
        {
            var deep = AnglesAt(DemoBodySource.DeepAt, out var s);
            Assert.AreEqual(DemoBodySource.KneeDeep, deep.KneeFlexion[0].Value, 0.5f);
            Assert.AreEqual(DemoBodySource.KneeDeep, deep.KneeFlexion[1].Value, 0.5f);
            Assert.AreEqual(DemoBodySource.TrunkDeep, deep.TrunkFlexion.Value, 0.5f, "the back fairly straight, leaning forward");
            Assert.AreEqual(DemoBodySource.ShankDeep, deep.AnkleFlexion[0].Value, 1f, "the heels down");
            Assert.AreEqual(Band.Good, JointAngles.AnkleBand(deep.AnkleFlexion[0].Value));
            Assert.AreEqual(Band.Good, JointAngles.NeckBand(deep.NeckFlexion.Value));
            Assert.AreEqual(0f, deep.TrunkTwist.Value, 0.5f, "no twist");
            for (int side = 0; side < 2; side++)
            {
                int hand = side == 0 ? KJ.HandLeft : KJ.HandRight;
                float off = Vector3.Distance(s.Positions[hand], DemoBodySource.HoldInKinect(side));
                Assert.Less(off, 0.01f, $"the {(side == 0 ? "left" : "right")} palm is on its hold at the bottom ({off:0.000} m away)");
                Assert.Less(deep.WristDeviation[side].Value, 5f, "the wrists straight");
            }
            AnglesAt(DemoBodySource.SetDownAt, out var s2);
            Assert.Less(Vector3.Distance(s2.Positions[KJ.HandLeft], DemoBodySource.HoldInKinect(0)), 0.01f, "and again when it sets it down");

            var standing = AnglesAt(0f, out _);
            Assert.AreEqual(DemoBodySource.TrunkStand, standing.TrunkFlexion.Value, 0.5f);
            Assert.AreEqual(0f, standing.KneeFlexion[0].Value, 0.5f);

            var carrying = AnglesAt(DemoBodySource.CarryingAt, out var s3);
            Vector3 l = s3.Positions[KJ.HandLeft], r = s3.Positions[KJ.HandRight];
            Assert.AreEqual(l.y, r.y, 1e-3f);
            Assert.AreEqual(2f * (DemoBoxCarry.HalfWidth + DemoBoxCarry.PalmOffset), Vector3.Distance(l, r), 0.01f);
            for (int side = 0; side < 2; side++)
                Assert.AreEqual(Band.Good, JointAngles.ElbowCardBand(carrying.ElbowFlexion[side].Value, true), $"elbow {carrying.ElbowFlexion[side].Value:0}");
            Assert.AreEqual(0f, carrying.KneeFlexion[0].Value, 0.5f);

            Assert.AreEqual((1f, true), DemoBodySource.Script(DemoBodySource.DeepAt));
            Assert.AreEqual((0f, true), DemoBodySource.Script(DemoBodySource.CarryingAt));
            Assert.IsFalse(DemoBodySource.Script(DemoBodySource.SetDownAt + 0.5f).carrying);
            Assert.AreEqual(1f, DemoBodySource.Script(DemoBodySource.SetDownAt).depth, 1e-4f);
            Assert.AreEqual(0f, DemoBodySource.Script(0f).depth, 1e-4f);
            Assert.Less(DemoBodySource.Script(DemoBodySource.HalfwayDownAt).depth, 0.8f);
            Assert.Greater(DemoBodySource.Script(DemoBodySource.HalfwayDownAt).depth, 0.2f);
        }

        // the carton held by contact

        static readonly Vector3 Home = new Vector3(0f, 0f, -TrainingRoomLayout.DemoBoxAhead);

        static CartonGrip Resting()
        {
            var g = new CartonGrip();
            g.Reset(Home, Quaternion.identity, 0f);
            return g;
        }

        static void Hands(CartonGrip g, Vector3 offset, float seconds, Quaternion? turn = null)
        {
            Quaternion q = turn ?? Quaternion.identity;
            Vector3 l = Home + offset + q * (CartonGrip.HandOn(Vector3.zero, Quaternion.identity, 0));
            Vector3 r = Home + offset + q * (CartonGrip.HandOn(Vector3.zero, Quaternion.identity, 1));
            for (float t = 0f; t < seconds; t += 1f / 30f) g.Step(l, r, 1f / 30f);
        }

        [Test]
        public void TheCartonIsTakenOnlyByBothHandsOnItsHolds()
        {
            var g = Resting();
            Hands(g, new Vector3(0f, 0.5f, 0f), 0.5f);
            Assert.IsFalse(g.Carrying, "hands above it take nothing");
            Vector3 left = CartonGrip.HandOn(Home, Quaternion.identity, 0), right = CartonGrip.HandOn(Home, Quaternion.identity, 1);
            for (int i = 0; i < 10; i++) g.Step(left, right + new Vector3(0f, 0.3f, 0f), 1f / 30f);
            Assert.IsFalse(g.Carrying, "one hand is not enough");
            g.Step(left + new Vector3(0.05f, 0.05f, 0f), right, 1f / 30f);
            Assert.IsFalse(g.Carrying, "not while the hands are still coming down");
            g.Step(left + new Vector3(0.05f, 0.05f, 0f), right, 1f / 30f);
            Assert.IsTrue(g.Carrying, "both hands on the holds, stopped: it is gripped");
            Assert.AreEqual(1, g.Grips);
            Assert.AreEqual(Mathf.Sqrt(0.005f), g.GripDistance, 1e-3f);
        }

        [Test]
        public void TheHoldsStayInTheHandsAndTheCartonUpright()
        {
            var g = Resting();
            Hands(g, Vector3.zero, 0.3f);
            Assert.IsTrue(g.Carrying);
            Quaternion turn = Quaternion.Euler(0f, 30f, 0f);
            Hands(g, new Vector3(0.1f, 0.6f, 0.2f), 0.5f, turn);
            Vector3 left = Home + new Vector3(0.1f, 0.6f, 0.2f) + turn * CartonGrip.HandOn(Vector3.zero, Quaternion.identity, 0);
            Assert.Less((CartonGrip.HandOn(g.Position, g.Rotation, 0) - left).magnitude, 1e-3f, "the left hold in the left hand");
            Assert.AreEqual(30f, g.Rotation.eulerAngles.y, 0.1f, "turned with the hands");
            Assert.Less(Vector3.Angle(g.Rotation * Vector3.up, Vector3.up), 0.1f, "upright");
            // Hands pushed down past the floor
            Hands(g, new Vector3(0f, -0.2f, 0f), 0.2f);
            Assert.AreEqual(0f, g.Position.y, 1e-5f, "never through the floor");
        }

        [Test]
        public void ItIsSetDownWhereItTouchesTheFloorAndTakenAgainAfterTheHandsLeave()
        {
            var g = Resting();
            Hands(g, Vector3.zero, 0.3f);
            Hands(g, new Vector3(0f, 0.02f, 0f), 0.2f);
            Assert.IsTrue(g.Carrying, "not set down before it was lifted");
            Hands(g, new Vector3(0f, 0.5f, 0f), 0.5f);
            Hands(g, new Vector3(0.1f, 0f, 0f), 0.3f);
            Assert.IsTrue(g.Carrying, "still held while the hands stay low");
            Hands(g, new Vector3(0.1f, 0.03f, 0f), 0.1f);
            Assert.IsFalse(g.Carrying, "set down as the hands rise from the floor");
            Assert.AreEqual(1, g.SetDowns);
            Assert.AreEqual(0f, g.Position.y, 1e-5f);
            Assert.AreEqual(Home.x + 0.1f, g.Position.x, 1e-3f, "where it was let go");
            Hands(g, new Vector3(0.1f, 0f, 0f), 0.3f);
            Assert.IsFalse(g.Carrying, "the same hands do not take it again at once");
            Hands(g, new Vector3(0.1f, 0.6f, 0f), 0.3f);
            Hands(g, new Vector3(0.1f, 0f, 0f), 0.3f);
            Assert.IsTrue(g.Carrying, "after the hands left, the next reach takes it");
            Assert.AreEqual(2, g.Grips);
        }

        [Test]
        public void TheReferenceLiftCarriesTheCartonOnceACycle()
        {
            var g = new CartonGrip();
            g.Reset(Home, Quaternion.identity, 0f);
            var s = new BodySample();
            int carriedFrames = 0;
            for (float t = 0f; t < 2f * DemoBodySource.CycleSeconds; t += 1f / 30f)
            {
                DemoBodySource.Pose(t, s);
                Vector3 feet = (s.Positions[KJ.AnkleLeft] + s.Positions[KJ.AnkleRight]) / 2f;
                // The figure's frame
                Vector3 Local(Vector3 k) => new Vector3(-(k.x - feet.x), k.y + 0.85f, k.z - feet.z);
                Vector3 l = Local(s.Positions[KJ.HandLeft]) + Vector3.up * DemoBoxCarry.WristAbove;
                Vector3 r = Local(s.Positions[KJ.HandRight]) + Vector3.up * DemoBoxCarry.WristAbove;
                g.Step(l, r, 1f / 30f);
                if (g.Carrying)
                {
                    carriedFrames++;
                    Assert.Less((CartonGrip.HandOn(g.Position, g.Rotation, 0) - l).magnitude, 0.04f, $"at {t:0.00} s the left hand is on its hold");
                }
            }
            Assert.AreEqual(2, g.Grips, "gripped once a cycle");
            Assert.AreEqual(2, g.SetDowns, "set down once a cycle");
            Assert.Less(g.GripDistance, 0.03f, "the palms come onto the holds");
            Assert.Greater(carriedFrames, 30, "carried for a good part of each cycle");
        }
    }
}
