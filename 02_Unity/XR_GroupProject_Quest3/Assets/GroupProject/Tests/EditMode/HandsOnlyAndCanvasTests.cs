using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.XR;

namespace XRE.GroupProject.Tests
{
    // Tests real-move countdowns, the shared hold rule, step end, tablet facing, lying wands, settings
    public class HandsOnlyAndCanvasTests
    {
        // A standing body
        static Vector3[] Standing()
        {
            var p = new Vector3[KJ.Count];
            p[KJ.SpineBase] = new Vector3(0f, 1.0f, 2.5f);
            p[KJ.SpineMid] = new Vector3(0f, 1.25f, 2.5f);
            p[KJ.SpineShoulder] = new Vector3(0f, 1.45f, 2.5f);
            p[KJ.Neck] = new Vector3(0f, 1.52f, 2.5f);
            p[KJ.Head] = new Vector3(0f, 1.65f, 2.5f);
            foreach (int side in new[] { -1, 1 })
            {
                bool left = side < 0;
                p[left ? KJ.ShoulderLeft : KJ.ShoulderRight] = new Vector3(0.2f * side, 1.42f, 2.5f);
                p[left ? KJ.ElbowLeft : KJ.ElbowRight] = new Vector3(0.24f * side, 1.15f, 2.5f);
                p[left ? KJ.WristLeft : KJ.WristRight] = new Vector3(0.26f * side, 0.9f, 2.48f);
                p[left ? KJ.HandLeft : KJ.HandRight] = new Vector3(0.26f * side, 0.82f, 2.47f);
                p[left ? KJ.HandTipLeft : KJ.HandTipRight] = new Vector3(0.26f * side, 0.75f, 2.46f);
                p[left ? KJ.ThumbLeft : KJ.ThumbRight] = new Vector3(0.24f * side, 0.82f, 2.44f);
                p[left ? KJ.HipLeft : KJ.HipRight] = new Vector3(0.1f * side, 0.98f, 2.5f);
                p[left ? KJ.KneeLeft : KJ.KneeRight] = new Vector3(0.1f * side, 0.52f, 2.48f);
                p[left ? KJ.AnkleLeft : KJ.AnkleRight] = new Vector3(0.1f * side, 0.08f, 2.5f);
                p[left ? KJ.FootLeft : KJ.FootRight] = new Vector3(0.1f * side, 0.03f, 2.4f);
            }
            return p;
        }

        // A second of readings at 30 a second, the body changed by move
        static bool AnyMove(RealMove m, System.Action<Vector3[], float> move, float seconds = 1f)
        {
            bool any = false;
            for (int i = 0; i <= Mathf.RoundToInt(seconds * 30f); i++)
            {
                float t = i / 30f;
                var p = Standing();
                move(p, t);
                any |= m.Add(t, p, Vector3.up);
            }
            return any;
        }

        [Test]
        public void ARealMoveIsALimbNotAShake()
        {
            Assert.AreEqual(0.09f, RealMove.Metres(RealMove.DefaultCm), 1e-6f);
            Assert.AreEqual(12f, RealMove.LimbDegrees(9), 1e-4f);
            Assert.AreEqual(8f, RealMove.TrunkDegrees(9), 1e-4f);
            Assert.AreEqual(RealMove.MinCm, RealMove.Clamp(2));
            Assert.AreEqual(RealMove.DefaultCm, RealMove.Clamp(0), "not set: the default");

            var m = new RealMove();
            Assert.IsFalse(AnyMove(m, (p, t) => { for (int k = 0; k < KJ.Count; k++) p[k] += 0.01f * new Vector3(Mathf.Sin(37f * t + k), Mathf.Cos(23f * t + k), Mathf.Sin(41f * t - k)); }));
            Assert.AreEqual(double.PositiveInfinity, m.StillFor(1.0));

            m = new RealMove();
            Assert.IsTrue(AnyMove(m, (p, t) => p[KJ.HandRight] += new Vector3(0f, 0f, -0.4f * Mathf.Min(t, 0.5f))));
            Assert.AreEqual("right hand", m.What);

            m = new RealMove();
            Assert.IsFalse(AnyMove(m, (p, t) => p[KJ.HandLeft] += new Vector3(0.06f * t, 0f, 0f)));
            m = new RealMove { Cm = 5 };
            Assert.IsTrue(AnyMove(m, (p, t) => p[KJ.HandLeft] += new Vector3(0.12f * t, 0f, 0f)));
            m = new RealMove();
            Assert.IsFalse(AnyMove(m, (p, t) => p[KJ.HandLeft] += new Vector3(0.12f * t, 0f, 0f)));

            m = new RealMove();
            Assert.IsTrue(AnyMove(m, (p, t) =>
            {
                float a = 20f * Mathf.Min(t, 0.5f) / 0.5f;
                Vector3 hip = p[KJ.HipLeft], knee = p[KJ.KneeLeft];
                p[KJ.KneeLeft] = hip + Quaternion.AngleAxis(a, Vector3.right) * (knee - hip);
            }));

            // The trunk bending forward 10 degrees about the hips
            System.Action<Vector3[], float> Bend(float degrees) => (p, t) =>
            {
                var q = Quaternion.AngleAxis(degrees * Mathf.Min(t, 0.5f) / 0.5f, Vector3.right);
                Vector3 hips = p[KJ.SpineBase];
                foreach (int k in new[] { KJ.SpineMid, KJ.SpineShoulder, KJ.Neck, KJ.Head, KJ.ShoulderLeft, KJ.ShoulderRight, KJ.ElbowLeft, KJ.ElbowRight,
                    KJ.WristLeft, KJ.WristRight, KJ.HandLeft, KJ.HandRight, KJ.HandTipLeft, KJ.HandTipRight, KJ.ThumbLeft, KJ.ThumbRight })
                    p[k] = hips + q * (p[k] - hips);
            };
            m = new RealMove();
            Assert.IsTrue(AnyMove(m, Bend(10f)));
            m = new RealMove();
            Assert.IsFalse(AnyMove(m, Bend(5f)), "5 degrees of the trunk, the hands 4 cm: not a real move");

            m = new RealMove();
            Assert.IsTrue(AnyMove(m, (p, t) =>
            {
                Vector3 base_ = p[KJ.SpineShoulder];
                p[KJ.Head] = base_ + Quaternion.AngleAxis(10f * Mathf.Min(t, 0.5f) / 0.5f, Vector3.right) * (p[KJ.Head] - base_);
            }));
            Assert.AreEqual("neck", m.What);
        }

        // the shared hold rule

        // The box held at its 22.5 cm sides
        static readonly List<HandHoldRule.Point> BoxGrabs = new List<HandHoldRule.Point>
        {
            new HandHoldRule.Point(new Vector3(-0.1125f, 0.15f, 0f), Vector3.left),
            new HandHoldRule.Point(new Vector3(0.1125f, 0.15f, 0f), Vector3.right),
        };
        static readonly Vector3 BoxSize = new Vector3(0.225f, 0.30f, 0.35f);

        static HandHoldRule.Hand H(Vector3 p) => new HandHoldRule.Hand(p);

        [Test]
        public void BothHandsAtTheGrabPointsForAThirdOfASecondPickTheBoxUp()
        {
            Assert.AreEqual(0.045f, HandHoldRule.DefaultShare * HandHoldRule.SizeTwo(BoxGrabs[0], BoxGrabs[1]), 1e-5f, "20% of 22.5 cm");
            var rule = new HandHoldRule();
            var box = new Pose(new Vector3(0f, 0f, 0.5f), Quaternion.identity);
            Vector3 l = box.position + BoxGrabs[0].P + new Vector3(0.01f, 0.01f, 0f), r = box.position + BoxGrabs[1].P + new Vector3(-0.02f, 0f, 0.01f);
            double t = 0;
            Pose target;
            for (; t < 0.28; t += 1.0 / 30.0) Assert.AreNotEqual(HandHoldRule.Phase.Held, rule.Step(t, H(l), H(r), box, BoxGrabs, BoxSize, out target));
            Assert.AreEqual(HandHoldRule.Phase.Grabbing, rule.Now);
            for (; t < 0.4; t += 1.0 / 30.0) rule.Step(t, H(l), H(r), box, BoxGrabs, BoxSize, out target);
            Assert.AreEqual(HandHoldRule.Phase.Held, rule.Now);
            Assert.AreEqual(2, rule.Hands);
            Assert.AreEqual(0.045f, rule.T, 1e-5f);

            Vector3 shift = new Vector3(0.5f, 1.0f, 0.2f);
            target = box;
            for (int i = 1; i <= 15; i++)
            {
                t += 1.0 / 30.0;
                Vector3 s = shift * (i / 15f);
                rule.Step(t, H(l + s), H(r + s), target, BoxGrabs, BoxSize, out target);
            }
            Assert.AreEqual(HandHoldRule.Phase.Held, rule.Now);
            Assert.Less((target.position - (box.position + shift)).magnitude, 1e-4f);
            box = target;
            for (int i = 0; i < 20; i++)
            {
                t += 1.0 / 30.0;
                Vector3 wob = 0.03f * new Vector3(Mathf.Sin(i), 0f, Mathf.Cos(i));
                Assert.AreEqual(HandHoldRule.Phase.Held, rule.Step(t, H(l + shift + wob), H(r + shift - wob * 0.2f), box, BoxGrabs, BoxSize, out _));
            }
        }

        static HandHoldRule HeldBox(out Pose box, out Vector3 l, out Vector3 r, out double t)
        {
            var rule = new HandHoldRule();
            box = new Pose(new Vector3(0f, 0.8f, 0.5f), Quaternion.identity);
            l = box.position + BoxGrabs[0].P;
            r = box.position + BoxGrabs[1].P;
            for (t = 0; t < 0.4; t += 1.0 / 30.0) rule.Step(t, H(l), H(r), box, BoxGrabs, BoxSize, out _);
            Assert.AreEqual(HandHoldRule.Phase.Held, rule.Now);
            return rule;
        }

        // The hands kept somewhere for a while, read 30 times a second
        static void Keep(HandHoldRule rule, Pose box, ref double t, double seconds, Vector3 l, Vector3 r)
        {
            double end = t + seconds;
            for (; t < end - 1e-9; t += 1.0 / 30.0) rule.Step(t, H(l), H(r), box, BoxGrabs, BoxSize, out _);
        }

        [Test]
        public void OpeningTheHandsOrLosingThemLetsGoButADipDoesNot()
        {
            Assert.AreEqual(0.4f, HandHoldRule.DefaultOutsideSeconds, "the release delay, within 0.3 to 0.5 s");

            var rule = HeldBox(out var box, out var l, out var r, out var t);
            Vector3 open = new Vector3(0.03f, 0f, 0f);
            Keep(rule, box, ref t, 0.35, l - open, r + open);
            Assert.AreEqual(HandHoldRule.Phase.Held, rule.Now, "not before 0.4 s");
            Keep(rule, box, ref t, 0.15, l - open, r + open);
            Assert.AreNotEqual(HandHoldRule.Phase.Held, rule.Now, "let go (the hands, still at the grab points, may begin a new grip)");
            Assert.AreEqual("apart", rule.LetGoBecause, "each hand 3 cm out is within its 4.5 cm; the hands' distance, 6 cm more than the grip's 22.5 cm, is not");

            rule = HeldBox(out box, out l, out r, out t);
            Vector3 wide = new Vector3(0.06f, 0f, 0f);
            Keep(rule, box, ref t, 0.3, l - wide, r + wide);
            Keep(rule, box, ref t, 0.5, l, r);
            Assert.AreEqual(HandHoldRule.Phase.Held, rule.Now);

            rule = HeldBox(out box, out l, out r, out t);
            rule.Step(t, HandHoldRule.Hand.Lost, H(r), box, BoxGrabs, BoxSize, out var stay);
            Assert.AreEqual(box.position, stay.position, "it waits where it is");
            rule.Step(t + 0.4, HandHoldRule.Hand.Lost, H(r), box, BoxGrabs, BoxSize, out _);
            Assert.AreEqual(HandHoldRule.Phase.Held, rule.Now);
            rule.Step(t + 0.55, HandHoldRule.Hand.Lost, H(r), box, BoxGrabs, BoxSize, out _);
            Assert.AreEqual(HandHoldRule.Phase.Free, rule.Now);
            Assert.AreEqual("lost", rule.LetGoBecause);

            rule = HeldBox(out box, out l, out r, out t);
            Vector3 down = new Vector3(0f, -0.06f, 0f);
            Keep(rule, box, ref t, 0.5, l + down, r + down);
            Assert.AreEqual(HandHoldRule.Phase.Free, rule.Now);
        }

        [Test]
        public void ASwapOrAOneReadingJumpOfTheHandsDropsNothing()
        {
            Assert.AreEqual(0.15f, HandJumps.StepMetres);
            var rule = HeldBox(out var box, out var l, out var r, out var t);
            Vector3 lift = new Vector3(0f, 0.05f, 0f);
            rule.Step(t, H(r + lift), H(l + lift), box, BoxGrabs, BoxSize, out var target);
            Assert.AreEqual(1, rule.Jumps.Swaps);
            Assert.Less((target.position - (box.position + lift)).magnitude, 1e-4f, "the swap put back: the box follows the true hands");
            t += 1.0 / 30.0;
            Keep(rule, box, ref t, 1.0, l, r);
            Assert.AreEqual(HandHoldRule.Phase.Held, rule.Now);

            rule = HeldBox(out box, out l, out r, out t);
            Vector3 jump = new Vector3(0f, 0f, 0.3f);
            rule.Step(t, H(l + jump), H(r), box, BoxGrabs, BoxSize, out target);
            Assert.AreEqual(1, rule.Jumps.HeldBack);
            Assert.Less((target.position - box.position).magnitude, 1e-4f, "the jump is not followed");
            t += 1.0 / 30.0;
            Keep(rule, box, ref t, 1.0, l, r);
            Assert.AreEqual(HandHoldRule.Phase.Held, rule.Now);

            rule = HeldBox(out box, out l, out r, out t);
            Keep(rule, box, ref t, 0.6, l + jump, r);
            Assert.AreEqual(HandHoldRule.Phase.Free, rule.Now);
        }

        [Test]
        public void HandsNearButNotAtTheGrabPointsNeverHold()
        {
            var rule = new HandHoldRule();
            var box = new Pose(new Vector3(0f, 0f, 0.5f), Quaternion.identity);
            Vector3 l = box.position + BoxGrabs[0].P + new Vector3(-0.06f, 0f, 0f), r = box.position + BoxGrabs[1].P;
            for (double t = 0; t < 2; t += 1.0 / 30.0) Assert.AreEqual(HandHoldRule.Phase.Free, rule.Step(t, H(l), H(r), box, BoxGrabs, BoxSize, out _));
            l = box.position + new Vector3(0.6f, 0f, 0f);
            for (double t = 0; t < 1; t += 1.0 / 30.0) Assert.AreEqual(HandHoldRule.Phase.Free, rule.Step(t, H(l), H(r), box, BoxGrabs, BoxSize, out _));
        }

        [Test]
        public void OneHandedObjectsFollowOneHand()
        {
            var grabs = new List<HandHoldRule.Point> { new HandHoldRule.Point(new Vector3(0f, 0.025f, 0f), Vector3.up) };
            var size = new Vector3(1.5f, 0.05f, 0.05f);
            Assert.AreEqual(0.05f, HandHoldRule.SizeOne(grabs[0], size), 1e-6f);
            var rule = new HandHoldRule();
            var rod = new Pose(new Vector3(0f, 0.9f, 0.4f), Quaternion.Euler(0f, 30f, 0f));
            Vector3 hand = rod.position + rod.rotation * grabs[0].P;
            double t = 0;
            for (; t < 0.4; t += 1.0 / 30.0) rule.Step(t, HandHoldRule.Hand.Lost, H(hand), rod, grabs, size, out _);
            Assert.AreEqual(HandHoldRule.Phase.Held, rule.Now);
            Assert.AreEqual(1, rule.Hands);
            Pose target = rod;
            for (int i = 1; i <= 15; i++)
            {
                t += 1.0 / 30.0;
                rule.Step(t, HandHoldRule.Hand.Lost, H(hand + Vector3.up * (0.3f * i / 15f)), target, grabs, size, out target);
            }
            Assert.AreEqual(HandHoldRule.Phase.Held, rule.Now);
            Assert.Less((target.position - (rod.position + Vector3.up * 0.3f)).magnitude, 1e-4f, "its place from the hand");
            Assert.Less(Quaternion.Angle(target.rotation, rod.rotation), 0.01f, "its turn kept");
        }

        // the end of a step

        [Test]
        public void AStepEndedByHoldingStillKeepsHalfASecondOfTheFinalPose()
        {
            var frames = new List<RecordedFrame>();
            for (int i = 0; i <= 150; i++)
            {
                float t = i / 30f;
                var p = Standing();
                if (t <= 2f) for (int k = 0; k < KJ.Count; k++) p[k] += new Vector3(0.4f * t, 0f, 0f);
                else for (int k = 0; k < KJ.Count; k++) p[k] += new Vector3(0.8f, 0f, 0f);
                var f = new RecordedFrame { t = t };
                System.Array.Copy(p, f.Joints, KJ.Count);
                frames.Add(f);
            }
            var kept = StepTrim.Trim(frames, out _, out float cutEnd, HandsFreeRecording.KeepStill);
            float last = kept[kept.Count - 1].t + kept[0].t;
            Assert.AreEqual(2.5f, frames[0].t + kept[kept.Count - 1].t, 1f / 30f + 1e-4f, "the last movement (2 s) and half a second of the still pose");
            Assert.AreEqual(2.5f, cutEnd, 1f / 30f + 1e-4f, "the stillness and the countdown left out");
            Assert.Greater(last, 0f);
        }

        // the tablet facing the head

        [Test]
        public void LetGoTheTabletFacesTheHeadUpOrDownWithoutRoll()
        {
            Quaternion tilt = Quaternion.Euler(20f, 0f, 0f);
            Vector3 hang = tilt * new Vector3(0f, -0.425f, 0f);
            Vector3 eye = new Vector3(0f, 1.6f, 0f), look = Vector3.forward;
            foreach (var bar in new[] { new Vector3(0.3f, 1.8f, 0.7f), new Vector3(-0.5f, 2.6f, 0.4f), new Vector3(0.1f, 1.0f, 0.6f) })
            {
                var r = PanelHandle.Facing(bar, Quaternion.identity, hang, tilt, eye, look);
                Quaternion face = r * tilt;
                Vector3 centre = bar + r * hang;
                Assert.Less(Vector3.Angle(face * Vector3.forward, centre - eye), 0.5f, $"bar at {bar}: the face looks at the eye");
                Assert.AreEqual(0f, (face * Vector3.right).y, 1e-3f, "no roll: the text's lines stay level");
                Assert.Greater((face * Vector3.up).y, 0f, "upright");
            }
            var over = PanelHandle.Facing(eye + new Vector3(0f, 1.0f, 0f) - hang, Quaternion.identity, hang, tilt, eye, look);
            Quaternion overFace = over * tilt;
            Assert.Greater(Vector3.Dot(overFace * Vector3.up, look), 0.9f);
        }

        // staying in view

        // Whether a glide would start
        static bool GlideStarts(System.Func<float, float> yaw, System.Func<float, float> y, float seconds)
        {
            var spot = new CanvasPlacement.Spot(0f, 0.8f, 1.3f);
            Vector3 tablet = CanvasPlacement.Place(Vector3.zero, 0f, spot);
            float heading = 0f, outside = 0f, dt = 1f / 60f;
            for (float t = 0f; t < seconds; t += dt)
            {
                heading = CanvasPlacement.SmoothHeading(heading, yaw(t), dt);
                Vector3 head = new Vector3(0f, y(t), 0f);
                outside = CanvasPlacement.InDeadZone(head, heading, spot, tablet) ? 0f : outside + dt;
                if (outside >= CanvasPlacement.OutsideSeconds) return true;
            }
            return false;
        }

        [Test]
        public void StayInViewWaitsThroughAGlanceAndASquat()
        {
            Assert.IsFalse(GlideStarts(t => t < 0.3f ? 50f : 0f, t => 1.6f, 3f), "a glance: 0.3 s at 50 degrees");
            Assert.IsFalse(GlideStarts(t => 0f, t => t < 1f ? 1.1f : 1.6f, 3f), "a squat: the head 0.5 m lower");
            Assert.IsTrue(GlideStarts(t => 35f, t => 1.6f, 3f), "turned 35 degrees for long enough");
            Assert.IsFalse(GlideStarts(t => 35f, t => 1.6f, 0.9f), "not before the heading has settled and 0.8 s gone by");
            Assert.AreEqual(CanvasPlacement.MinGlide, CanvasPlacement.GlideSeconds(10f), 1e-6f);
            Assert.AreEqual(70f / CanvasPlacement.DegreesPerSecond, CanvasPlacement.GlideSeconds(70f), 1e-6f, "at most 40 degrees a second");
            Assert.AreEqual(CanvasPlacement.MaxGlide, CanvasPlacement.GlideSeconds(170f), 1e-6f);

            var spot = CanvasPlacement.SpotOf(new Vector3(0f, 1.6f, 0f), 90f, new Vector3(2f, 1.2f, 0.5f));
            Assert.AreEqual(CanvasPlacement.MaxDistance, spot.Distance, 1e-5f);
            Assert.AreEqual(1.2f, spot.Height, 1e-5f);
            Vector3 again = CanvasPlacement.Place(new Vector3(0f, 1.6f, 0f), 90f, spot);
            Assert.Less(Vector3.Angle(new Vector3(again.x, 0f, again.z), new Vector3(2f, 0f, 0.5f)), 0.01f);
        }

        [Test]
        public void TheGlideGoesRoundTheHeadAndAroundWhatIsInTheWay()
        {
            Vector3 head = new Vector3(0.2f, 1.6f, -0.1f);
            Vector3 from = head + new Vector3(0.7f, -0.3f, 0.2f), to = head + new Vector3(-0.6f, -0.2f, -0.5f);
            var arc = CanvasPlacement.Arc(head, from, to);
            Assert.Greater(arc.Count, 10);
            foreach (var p in arc) Assert.GreaterOrEqual((p - head).magnitude, PanelStayInView.HeadClear);
            for (int i = 1; i < arc.Count; i++) Assert.LessOrEqual((arc[i] - arc[i - 1]).magnitude, CanvasPlacement.SampleMetres + 0.02f, "sampled every 0.1 m");

            var spot = new CanvasPlacement.Spot(20f, 0.9f, 1.3f);
            Vector3 eye = new Vector3(0f, 1.6f, 0f);
            Vector3 now = CanvasPlacement.Place(eye, 0f, new CanvasPlacement.Spot(-40f, 0.9f, 1.3f));
            bool Clear(Vector3 c) => c.x < 0.3f;
            Assert.IsTrue(CanvasPlacement.Plan(eye, 0f, spot, now, Clear, out Vector3 target, out var path));
            var tried = new List<CanvasPlacement.Spot>(CanvasPlacement.Candidates(spot));
            Vector3 expected = Vector3.zero;
            foreach (var c in tried)
            {
                var at = CanvasPlacement.Place(eye, 0f, c);
                if (Clear(at)) { expected = at; break; }
            }
            Assert.Less((target - expected).magnitude, 1e-5f, "the first clear candidate in the order");
            Assert.AreEqual(10f, tried[1].Turn - spot.Turn, 1e-5f, "10 degrees to one side first");
            foreach (var p in path) Assert.IsTrue(Clear(p));
            Assert.IsFalse(CanvasPlacement.Plan(eye, 0f, spot, now, c => false, out Vector3 stay, out _));
            Assert.AreEqual(now, stay);
            CanvasPlacement.Plan(eye, 0f, spot, now, Clear, out _, out _, out var chosen);
            Assert.AreEqual("10° to the left", CanvasPlacement.Describe(spot, chosen));
            Assert.AreEqual("its spot", CanvasPlacement.Describe(spot, spot));
            Assert.AreEqual("20° to the right, 0.15 m up", CanvasPlacement.Describe(spot, new CanvasPlacement.Spot(spot.Turn + 20f, spot.Distance, spot.Height + 0.15f)));
        }

        [Test]
        public void TheWingGoesOnTheSideNearerTheMiddleOfTheView()
        {
            Vector3 head = new Vector3(0f, 1.6f, 0f);
            Assert.AreEqual(1, CanvasPlacement.WingSide(head, 0f, new Vector3(-0.6f, 1.3f, 0.6f)), "a tablet left of the view: its wing on its right");
            Assert.AreEqual(-1, CanvasPlacement.WingSide(head, 0f, new Vector3(0.6f, 1.3f, 0.6f)), "a tablet right of the view: its wing on its left");
            Assert.AreEqual(-1, CanvasPlacement.WingSide(head, 90f, new Vector3(0.6f, 1.3f, -0.6f)), "with the heading turned");
            // The wing's sizes and its place 16 beyond the tablet's frame
            Assert.AreEqual(new Vector2(284f, 340f), HudWing.ContentSize(HudView.Avatar));
            Assert.AreEqual(new Vector2(540f, 340f), HudWing.ContentSize(HudView.Posture));
            Assert.AreEqual(356f, HudWing.WidthOf(HudView.Avatar));
            Assert.AreEqual(612f, HudWing.WidthOf(HudView.Posture));
            Assert.AreEqual(1000f + 12f + 16f + 12f, HudWing.FaceX(1, HudWing.AvatarWidth), 1e-4f);
            Assert.AreEqual(-12f - 16f - 12f - (HudWing.AvatarWidth - 24f), HudWing.FaceX(-1, HudWing.AvatarWidth), 1e-4f);
            Assert.LessOrEqual(TrainerTablet.StayTabX + TrainerTablet.TabWidth, TrainerTablet.GripLeft - 30f);
            Assert.GreaterOrEqual(TrainerTablet.DockTabX, TrainerTablet.GripRight + 30f);
        }

        [Test]
        public void TheTabsAreKeptPerTrainee()
        {
            var s = new CueSettings();
            Assert.IsTrue(s.stayInView, "Stay in view: on by default");
            Assert.IsFalse(s.dockHud, "Dock the HUD: off by default");
            var t = s.Copy();
            t.dockHud = true;
            Assert.IsFalse(s.Same(t));
            var back = JsonUtility.FromJson<CueSettings>(JsonUtility.ToJson(t));
            Assert.IsTrue(back.dockHud);
        }

        [Test]
        public void WandsLyingStillOnTheFloorMeanHandsOnly()
        {
            var w = new WandLying();
            var turn = Quaternion.Euler(0f, 40f, 90f);
            for (double t = 0; t < 1.4; t += 0.05) w.Step(t, true, new Vector3(0.3f, 0.04f, 0.5f), turn);
            Assert.IsFalse(w.Lying, "not yet: 1.5 s still");
            w.Step(1.55, true, new Vector3(0.302f, 0.041f, 0.5f), turn);
            Assert.IsTrue(w.Lying);
            w.Step(1.6, false, Vector3.zero, Quaternion.identity);
            Assert.IsTrue(w.Lying, "asleep where it lies: still lying");
            w.Step(2.0, true, new Vector3(0.3f, 0.07f, 0.5f), turn);
            Assert.IsTrue(w.Lying, "nudged 3 cm: not picked up");
            w.Step(2.1, true, new Vector3(0.3f, 0.35f, 0.5f), turn);
            Assert.IsFalse(w.Lying, "lifted: the wands are in use");

            var held = new WandLying();
            for (double t = 0; t < 3; t += 0.05) held.Step(t, true, new Vector3(0.2f, 0.9f, 0.3f), turn);
            Assert.IsFalse(held.Lying);

            Assert.IsTrue(HandsOnlyMode.Decide(HandsOnlyMode.Choice.Auto, true));
            Assert.IsFalse(HandsOnlyMode.Decide(HandsOnlyMode.Choice.Auto, false));
            Assert.IsTrue(HandsOnlyMode.Decide(HandsOnlyMode.Choice.On, false));
            Assert.IsFalse(HandsOnlyMode.Decide(HandsOnlyMode.Choice.Off, true));
            Assert.AreEqual(HandsOnlyMode.Choice.Auto, HandsOnlyMode.Parse("anything else"));
            Assert.AreEqual("combined,kinect", FusedBodySource.WithoutDevices("combined_vr,combined,kinect"), "the body without the wands");
            Assert.AreEqual("kinect", FusedBodySource.WithoutDevices("kinect"));
        }

        // the laptop's view, the beeps, the settings

        [Test]
        public void TheLaptopViewsAndTheirMirrors()
        {
            foreach (LaptopView.Mode m in System.Enum.GetValues(typeof(LaptopView.Mode)))
                Assert.AreEqual(m, LaptopView.Parse(LaptopView.Key(m)));
            foreach (LaptopView.Mode m in System.Enum.GetValues(typeof(LaptopView.Mode)))
                Assert.AreNotEqual(GameViewRenderMode.None, LaptopView.MirrorOf(m), m + " keeps a mirror");
            Assert.AreEqual(GameViewRenderMode.LeftEye, LaptopView.Safe(GameViewRenderMode.None));
            Assert.AreEqual(GameViewRenderMode.BothEyes, LaptopView.Safe(GameViewRenderMode.BothEyes));
            Assert.AreEqual(GameViewRenderMode.LeftEye, LaptopView.MirrorOf(LaptopView.Mode.None), "No view: one eye under the page");
            Assert.AreEqual(GameViewRenderMode.BothEyes, LaptopView.MirrorOf(LaptopView.Mode.BothEyes));
            Assert.AreEqual(GameViewRenderMode.LeftEye, LaptopView.MirrorOf(LaptopView.Mode.LeftEye));
            Assert.AreEqual(GameViewRenderMode.RightEye, LaptopView.MirrorOf(LaptopView.Mode.RightEye));
            Assert.AreEqual(GameViewRenderMode.LeftEye, LaptopView.MirrorOf(LaptopView.Mode.Normal), "Normal: its picture over one eye");
            Assert.IsFalse(LaptopView.ShowsScene(LaptopView.Mode.None));
            Assert.IsFalse(LaptopView.ShowsScene(LaptopView.Mode.Normal), "Normal covers the mirror with its picture");
            Assert.IsTrue(LaptopView.ShowsScene(LaptopView.Mode.BothEyes));
            Assert.AreEqual(5, LaptopView.Words.Length);
            var level = LaptopView.Level(new Vector3(0.3f, -0.4f, 0.8f));
            Assert.AreEqual(0f, (level * Vector3.right).y, 1e-4f, "the Normal view has no roll");
            Assert.AreEqual(1f - Mathf.Exp(-1f), LaptopView.Share(LaptopView.FollowSeconds), 1e-5f);

            var tone = Beep.Tone(Beep.CountHz, Beep.CountSeconds);
            Assert.AreEqual(Mathf.RoundToInt(Beep.CountSeconds * Beep.Rate), tone.Length);
            float peak = 0f;
            foreach (var v in tone) peak = Mathf.Max(peak, Mathf.Abs(v));
            Assert.LessOrEqual(peak, Beep.Volume + 1e-5f);
            Assert.Less(Mathf.Abs(tone[0]) + Mathf.Abs(tone[tone.Length - 1]), 0.01f, "no click at either end");
        }

        [Test]
        public void TheRoundsSettingsAreKeptInTheMenusFile()
        {
            string file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "xre_main_menu_" + System.Guid.NewGuid().ToString("N") + ".json");
            MenuSettings.OverridePath = file;
            MenuSettings.Reload();
            try
            {
                Assert.AreEqual("none", MenuSettings.Current.laptop_view);
                Assert.AreEqual(RealMove.DefaultCm, MenuSettings.RealMoveCm);
                Assert.AreEqual(HandsOnlyMode.Choice.Auto, HandsOnlyMode.Chosen);
                MenuSettings.SetLaptopView("left");
                MenuSettings.SetHandsOnly("on");
                MenuSettings.StepRealMove(-20);
                Assert.AreEqual(RealMove.MinCm, MenuSettings.RealMoveCm, "5 cm at least");
                MenuSettings.StepRealMove(3);
                MenuSettings.Reload();
                Assert.AreEqual(LaptopView.Mode.LeftEye, LaptopView.Parse(MenuSettings.Current.laptop_view));
                Assert.AreEqual(HandsOnlyMode.Choice.On, HandsOnlyMode.Chosen);
                Assert.AreEqual(RealMove.MinCm + 3, MenuSettings.RealMoveCm);
            }
            finally
            {
                MenuSettings.OverridePath = null;
                MenuSettings.Reload();
                if (System.IO.File.Exists(file)) System.IO.File.Delete(file);
            }
        }

        [Test]
        public void InHandsOnlyTheHandsAheadComeInTheSameAnswer()
        {
            Assert.AreEqual("http://127.0.0.1:8452/body?order=combined,kinect&ahead=1",
                FusedBodySource.HandsOnlyAddress("http://127.0.0.1:8452/body", "combined_vr,combined,kinect"));
            var m = new FusedBodyMessage { name = "combined", p = new float[KJ.Count * 3], q = new int[KJ.Count], ahead_ms = 120f };
            m.p_ahead = new float[KJ.Count * 3];
            for (int k = 0; k < KJ.Count * 3; k++) m.p[k] = m.p_ahead[k] = 0.01f * k;
            m.p_ahead[3 * KJ.HandRight + 2] += 0.08f;
            var sample = new BodySample();
            Assert.IsTrue(m.Fill(sample));
            Assert.IsTrue(sample.HasAhead);
            Assert.AreEqual(0.08f, sample.Ahead[KJ.HandRight].z - sample.Positions[KJ.HandRight].z, 1e-5f, "the hand ahead");
            Assert.AreEqual(sample.Positions[KJ.SpineBase], sample.Ahead[KJ.SpineBase], "the rest as it is");
            var plain = new FusedBodyMessage { name = "combined", p = new float[KJ.Count * 3], q = new int[KJ.Count] };
            Assert.IsTrue(plain.Fill(sample));
            Assert.IsFalse(sample.HasAhead);
            Assert.AreEqual(sample.Positions[KJ.HandRight], sample.Ahead[KJ.HandRight]);
            Assert.IsTrue(new MenuSettings().predict_hands, "Predict hands: on by default");
        }

        [Test]
        public void TheAvatarOnTheBodyIsATrialSwitch()
        {
            var s = new CueSettings();
            Assert.IsFalse(CueSwitches.Get(s, Cue.OnBody), "off by default (the headset leaves the avatar out; the laptop shows it)");
            CueSwitches.Set(s, Cue.OnBody, true);
            Assert.IsTrue(s.onBody);
            Assert.IsFalse(s.Same(new CueSettings()));
            Assert.AreEqual("Avatar on my body", CueSwitches.Label(Cue.OnBody));
            CollectionAssert.Contains(CueSwitches.Chips, Cue.OnBody, "on the tablet");
            var back = JsonUtility.FromJson<CueSettings>(JsonUtility.ToJson(s));
            Assert.IsTrue(back.onBody, "kept in the profile");
        }
    }
}
