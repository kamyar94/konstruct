using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Quest3.Tests
{
    // Tests the link made from the floor board and anchor boards, on made-up poses with a known link
    public class LinkRulesTests
    {
        static readonly System.Random Rng = new System.Random(5);

        static Rigid Yaw(double deg, double x, double y, double z)
        {
            double a = deg * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
            return new Rigid { R = new[] { c, 0, s, 0, 1, 0, -s, 0, c }, T = new[] { x, y, z } };
        }

        static Rigid Turn(double ax, double ay, double az, double x, double y, double z)
        {
            var q = Quaternion.Euler((float)ax, (float)ay, (float)az);
            return Rigid.FromQuaternion(q.x, q.y, q.z, q.w, new[] { x, y, z });
        }

        static Rigid Link => Yaw(37, 1.2, 1.0, -0.8);                    // p_room = R p_quest + t
        // The floor board as the headset sees it
        static Rigid BoardInQuest(Rigid link) => link.Inverse() * AnchorRules.BoardRoom;
        static Rigid AnchorInBoard => Turn(-90, 0, 0, 0.9, -0.3, 0.0) * Yaw(0, 0, 0, 0);   // standing beside the board

        static AnchorRules.View BoardView(Rigid link, int points = 24, double dist = 1.3) => new AnchorRules.View
        {
            Kind = AnchorRules.Kind.Board, Name = "board", InQuest = BoardInQuest(link), InRoom = AnchorRules.BoardRoom,
            Points = points, DistanceM = dist,
        };

        static AnchorRules.View AnchorView(Rigid link, Rigid learned, int markers = 4, double dist = 1.5) => new AnchorRules.View
        {
            Kind = AnchorRules.Kind.Anchor, Name = "A",
            InQuest = link.Inverse() * AnchorRules.BoardRoom * AnchorInBoard,
            InRoom = AnchorRules.BoardRoom * learned, Points = markers, DistanceM = dist,
        };

        static double LinkError(Rigid a, Rigid b) => Rigid.Shift(a, b, AnchorRules.RoomAround(new[] { 0.3, 0.0, 0.4 }));

        [Test]
        public void RigidRoundTrips()
        {
            var a = Turn(10, -40, 7, 0.3, 1.1, -2.0);
            var back = a * a.Inverse();
            Assert.Less(Rigid.AngleDeg(back, Rigid.Identity), 1e-6);
            Assert.Less(Rigid.Distance(back.T, new double[3]), 1e-9);
            var q = a.Quaternion();
            var b = Rigid.FromQuaternion(q[0], q[1], q[2], q[3], a.T);
            Assert.Less(Rigid.AngleDeg(a, b), 1e-6);
            var u = Rigid.FromUnity(a.ToUnity());
            Assert.Less(Rigid.AngleDeg(a, u), 1e-3);
            Assert.Less(Rigid.Distance(a.T, u.T), 1e-6);
        }

        [Test]
        public void BoardRoomIsTheSkeletonServicesTurn()
        {
            var br = AnchorRules.BoardRoom;
            var c4 = br.Apply(new[] { 0.0, 0.768, 0.0 });
            Assert.AreEqual(0.768, c4[2], 1e-9);
            var down = br.Turn(new[] { 0.0, 0.0, 1.0 });
            Assert.AreEqual(-1.0, down[1], 1e-9);
            Assert.AreEqual(1.0, Determinant(br.R), 1e-9);
        }

        static double Determinant(double[] r) => r[0] * (r[4] * r[8] - r[5] * r[7]) - r[1] * (r[3] * r[8] - r[5] * r[6]) + r[2] * (r[3] * r[7] - r[4] * r[6]);

        [Test]
        public void HeadsetLinkStatusUnityFormRoundTrips()
        {
            var l = Link;
            var hl = new HeadsetLinkStatus.Link { R = l.RowsF(), T = l.TF, By = "board", Space = "s/0", At = "now", RmsM = 0.01f };
            var pose = HeadsetLinkStatus.ToUnity(hl);
            var back = HeadsetLinkStatus.FromUnity(pose, "now", "board", 0.01f, "s/0");
            for (int i = 0; i < 9; i++) Assert.AreEqual(hl.R[i], back.R[i], 1e-5f);
            Assert.Less(Vector3.Distance(hl.T, back.T), 1e-5f);
            Assert.Less(Rigid.AngleDeg(Rigid.FromUnity(pose), l), 1e-3);
        }

        [Test]
        public void TheFloorBoardLinksANewHeadsetRoom()
        {
            var d = AnchorRules.Decide(BoardView(Link), false, default);
            Assert.AreEqual(AnchorRules.Outcome.Taken, d.Outcome, d.Why);
            Assert.Less(LinkError(d.Candidate, Link), 1e-6);
        }

        [Test]
        public void OneCentimetreBlendsAndFiveIsRefused()
        {
            var nearly = Yaw(0, 0.01, 0, 0) * Link;
            var d1 = AnchorRules.Decide(BoardView(nearly), true, Link);
            Assert.AreEqual(AnchorRules.Outcome.Blended, d1.Outcome, d1.Why);
            Assert.AreEqual(0.01, d1.ShiftM, 1e-6);
            var d5 = AnchorRules.Decide(BoardView(Yaw(0, 0.05, 0, 0) * Link), true, Link);
            Assert.AreEqual(AnchorRules.Outcome.Refused, d5.Outcome, d5.Why);
            Assert.AreEqual(AnchorRules.Outcome.Refused, AnchorRules.Decide(BoardView(Yaw(1.0, 0, 0, 0) * Link), true, Link).Outcome);
        }

        [Test]
        public void AWornHeadsetsViewsAtTwoAndAHalfMetresBlend()
        {
            Assert.AreEqual(0.039, AnchorRules.LimitM(2.6), 1e-9);
            Assert.AreEqual(AnchorRules.BlendBelowM, AnchorRules.LimitM(1.3), 1e-9);
            foreach (double cm in new[] { 3.2, 3.6, 3.8 })
            {
                var d = AnchorRules.Decide(BoardView(Yaw(0, cm / 100.0, 0, 0) * Link, dist: 2.6), true, Link);
                Assert.AreEqual(AnchorRules.Outcome.Blended, d.Outcome, cm + " cm");
            }
            Assert.AreEqual(AnchorRules.Outcome.Refused, AnchorRules.Decide(BoardView(Yaw(0, 0.041, 0, 0) * Link, dist: 2.6), true, Link).Outcome);
            Assert.AreEqual(AnchorRules.Outcome.Refused, AnchorRules.Decide(BoardView(Yaw(0, 0.032, 0, 0) * Link, dist: 1.3), true, Link).Outcome);
        }

        [Test]
        public void OneStrayViewIsNeverARefusal()
        {
            var around = new[] { 0.5, 0.0, 0.5 };
            double limit = AnchorRules.LimitM(2.6);
            Assert.IsFalse(AnchorRules.RefusalCounts(new[] { Yaw(0, 0.041, 0, 0) * Link }, Link, limit, around, out _));
            Assert.IsFalse(AnchorRules.RefusalCounts(new[] { Yaw(0, 0.041, 0, 0) * Link, Yaw(0, -0.041, 0, 0) * Link }, Link, limit, around, out _));
            Assert.IsTrue(AnchorRules.RefusalCounts(new[] { Yaw(0, 0.060, 0, 0) * Link, Yaw(0, 0.062, 0, 0) * Link }, Link, limit, around, out double off));
            Assert.AreEqual(0.061, off, 2e-3);
        }

        [Test]
        public void ThreeRefusalsTurnTheLinkToCheck()
        {
            HeadsetLinkStatus.Reset();
            HeadsetLinkStatus.Active = true;
            HeadsetLinkStatus.SetSpace("s/0");
            var l = Link;
            HeadsetLinkStatus.SetLink(new HeadsetLinkStatus.Link { R = l.RowsF(), T = l.TF, By = "board", Space = "s/0", At = "now" });
            for (int i = 0; i < 2; i++) HeadsetLinkStatus.Refused(AnchorRules.RefusalsForCheck);
            Assert.AreEqual(HeadsetLinkStatus.LinkState.Linked, HeadsetLinkStatus.State);
            HeadsetLinkStatus.Refused(AnchorRules.RefusalsForCheck);
            Assert.AreEqual(HeadsetLinkStatus.LinkState.Check, HeadsetLinkStatus.State);
            Assert.AreEqual("Check the link", HeadsetLinkStatus.Chip(out var kind));
            Assert.AreEqual(HeadsetLinkStatus.ChipKind.Check, kind);
            HeadsetLinkStatus.Renewed();
            Assert.AreEqual(HeadsetLinkStatus.LinkState.Linked, HeadsetLinkStatus.State);
            HeadsetLinkStatus.Reset();
        }

        [Test]
        public void ViewsThatDoNotCount()
        {
            Assert.AreEqual(AnchorRules.Outcome.NotCounted, AnchorRules.Decide(BoardView(Link, points: 8), false, default).Outcome);
            Assert.AreEqual(AnchorRules.Outcome.NotCounted, AnchorRules.Decide(BoardView(Link, dist: 3.4), false, default).Outcome);
            Assert.AreEqual(AnchorRules.Outcome.NotCounted, AnchorRules.Decide(AnchorView(Link, AnchorInBoard, dist: 2.2), false, default).Outcome);
            Assert.AreEqual(AnchorRules.Outcome.NotCounted, AnchorRules.Decide(AnchorView(Link, AnchorInBoard, markers: 1), false, default).Outcome);
        }

        [Test]
        public void ALearnedAnchorKeepsTheLink()
        {
            var d = AnchorRules.Decide(AnchorView(Link, AnchorInBoard), true, Link);
            Assert.AreEqual(AnchorRules.Outcome.Blended, d.Outcome, d.Why);
            Assert.Less(LinkError(d.Candidate, Link), 1e-6);
            var moved = Yaw(0, 0.06, 0, 0) * AnchorInBoard;
            Assert.AreEqual(AnchorRules.Outcome.Refused, AnchorRules.Decide(AnchorView(Link, moved), true, Link).Outcome);
        }

        [Test]
        public void AnAnchorsPlaceIsLearnedFromAgreeingViews()
        {
            var places = new AnchorPlaces();
            for (int i = 0; i < AnchorPlaces.LearnViews - 1; i++)
                Assert.IsFalse(places.Note("B", Wobble(AnchorInBoard, 0.003), "t"));
            Assert.IsTrue(places.Note("B", Wobble(AnchorInBoard, 0.003), "t"));
            Assert.IsTrue(places.TryGet("B", out var p));
            Assert.Less(Rigid.Distance(p.InBoard.T, AnchorInBoard.T), 0.004);
            for (int i = 0; i < AnchorPlaces.LearnViews; i++) Assert.IsFalse(places.Note("B", Wobble(AnchorInBoard, 0.003), "t"));
            var moved = Yaw(0, 0.10, 0, 0) * AnchorInBoard;
            bool relearned = false;
            for (int i = 0; i < AnchorPlaces.LearnViews; i++) relearned |= places.Note("B", Wobble(moved, 0.003), "t");
            Assert.IsTrue(relearned);
            Assert.IsTrue(places.TryGet("B", out p));
            Assert.Less(Rigid.Distance(p.InBoard.T, moved.T), 0.004);
        }

        [Test]
        public void ScatteredViewsTeachNothing()
        {
            var places = new AnchorPlaces();
            for (int i = 0; i < 10; i++) Assert.IsFalse(places.Note("C", Wobble(AnchorInBoard, 0.05), "t"));
            Assert.IsFalse(places.TryGet("C", out _));
        }

        [Test]
        public void BlendIsSmoothAndEndsOnTheTarget()
        {
            var a = Link;
            var b = Yaw(0.3, 0.02, 0, 0.01) * Link;
            var blend = new LinkBlend();
            blend.Begin(a, b, 10.0);
            Assert.Less(LinkError(blend.At(10.0), a), 1e-6);
            var mid = blend.At(10.5);
            Assert.AreEqual(LinkError(mid, a), LinkError(mid, b), 0.002, "halfway is between the two");
            Assert.Less(LinkError(blend.At(11.0), b), 1e-6);
            Assert.IsFalse(blend.Running(11.01));
            double worst = 0;
            var prev = blend.At(10.0);
            for (double t = 10.0; t <= 11.0; t += 1.0 / 72)
            {
                var now = blend.At(t);
                worst = Math.Max(worst, LinkError(now, prev));
                prev = now;
            }
            Assert.Less(worst, 0.002);
        }

        [Test]
        public void TheQuestPictureIsPlacedInTheKinectsSpace()
        {
            var cam = QuestFrameSender.CameraInKinect(new Pose(Vector3.zero, Quaternion.identity), Rigid.Identity, Rigid.Identity);
            double[] want = { 1, 0, 0, 0, -1, 0, 0, 0, -1 };
            for (int i = 0; i < 9; i++) Assert.AreEqual(want[i], cam.R[i], 1e-6);
            var cal = new KinectCalibration { rotation = Quaternion.identity, translation = new Vector3(1f, 2f, 3f) };
            var k2r = QuestFrameSender.KinectToRoom(cal);
            var p = k2r.Apply(new[] { 0.5, 0.25, 2.0 });
            Assert.AreEqual(-0.5 + 1, p[0], 1e-6);
            Assert.AreEqual(0.25 + 2, p[1], 1e-6);
            Assert.AreEqual(-(2.0 + 3), p[2], 1e-6);
            var link = Link;
            var head = new Pose(new Vector3(0.2f, 1.5f, 0.4f), Quaternion.Euler(10f, 30f, 0f));
            var inKinect = QuestFrameSender.CameraInKinect(head, link, k2r);
            var roomCentre = link.Apply(new double[] { head.position.x, head.position.y, -head.position.z });
            var back = k2r.Apply(inKinect.T);
            Assert.Less(Rigid.Distance(back, roomCentre), 1e-5);
        }

        // Which anchor boards the headset sees
        [Test]
        public void AnchorSightingsSayWhichBoardsAreInView()
        {
            var s = new AnchorSightings();
            Assert.AreEqual("No anchor board seen now.", s.MenuLine(0));
            Assert.AreEqual("none", s.LogLine(0));
            s.Seen("C", 10.0, 2.3, 3, learned: false, usable: false, offM: double.NaN);
            Assert.AreEqual("Seen now: Anchor C (look at the board first).", s.MenuLine(10.5), "nothing to learn it from now");
            Assert.AreEqual(HeadsetLinkStatus.AnchorWait.NoFreshReading, AnchorSightings.WaitOf(s.Get("C")));
            StringAssert.Contains("place not learned yet", s.LogLine(10.5));
            s.Learning("C", true, 3, AnchorPlaces.LearnViewsFar);
            Assert.AreEqual("Seen now: Anchor C (learning 3 of 8). Hold your head still while it learns.", s.MenuLine(10.5), "2.3 m: eight views");
            Assert.IsTrue(s.LearningNow("C", 10.5));
            Assert.AreEqual(HeadsetLinkStatus.AnchorWait.None, AnchorSightings.WaitOf(s.Get("C")));
            StringAssert.Contains("learning its place (3 of 8 views agree)", s.LogLine(10.5));
            s.Seen("C", 10.2, 2.7, 3, learned: false, usable: false, offM: double.NaN);
            Assert.AreEqual("Seen now: Anchor C (too far to learn).", s.MenuLine(10.5));
            Assert.IsFalse(s.LearningNow("C", 10.5), "no bar past 2.5 m");
            Assert.AreEqual(HeadsetLinkStatus.AnchorWait.TooFar, AnchorSightings.WaitOf(s.Get("C")));
            s.Seen("C", 10.4, 2.3, 3, learned: false, usable: false, offM: double.NaN);
            s.LearnedNow("C");
            s.Seen("A", 11.0, 1.6, 4, learned: true, usable: true, offM: 0.006);
            s.Seen("A", 11.5, 1.6, 4, learned: true, usable: true, offM: 0.010);
            s.Seen("A", 12.0, 1.5, 4, learned: true, usable: true, offM: 0.008);
            s.Seen("C", 12.0, 2.3, 3, learned: true, usable: false, offM: 0.02);
            s.Renewed("A");
            Assert.AreEqual("Seen now: Anchor A, Anchor C (too far to use).", s.MenuLine(12.5));
            string log = s.LogLine(12.5);
            StringAssert.Contains("A 1.5 m, 4 markers, used, 0.8 cm from the link (median of 3), renewed the link 1 times", log);
            StringAssert.Contains("C 2.3 m, 3 markers, too far to use (within 1.8 m)", log);
            Assert.AreEqual(1, s.Get("C").Learnings);
            CollectionAssert.AreEqual(new[] { "A", "C" }, s.InView(12.5));
            CollectionAssert.AreEqual(new string[0], s.InView(12.0 + AnchorSightings.InViewSeconds + 0.1));
            Assert.AreEqual("No anchor board seen now.", s.MenuLine(16.0));
            Assert.AreEqual(3, s.Get("A").Views, "three views of A");
        }

        // An anchor board learned, then moved on its stick
        [Test]
        public void AnAnchorLearnedThenMoved()
        {
            var places = new AnchorPlaces();
            var at = Yaw(30, 1.0, 0.0, 2.0);
            bool learned = false;
            for (int i = 0; i < AnchorPlaces.LearnViews; i++) learned = places.Note("A", Wobble(at, 0.002), "t0");
            Assert.IsTrue(learned, "learned after five agreeing views");
            Assert.IsTrue(places.TryGet("A", out var first));
            Assert.Less(Rigid.Distance(first.InBoard.T, at.T), 0.005);
            var near = Yaw(30, 1.004, 0.0, 2.0);
            for (int i = 0; i < AnchorPlaces.LearnViews; i++) Assert.IsFalse(places.Note("A", near, "t1"), "the same place");
            var moved = Yaw(32, 1.06, 0.0, 2.0);
            learned = false;
            for (int i = 0; i < AnchorPlaces.LearnViews; i++) learned |= places.Note("A", moved, "t2");
            Assert.IsTrue(learned, "learned again at its new place");
            Assert.IsTrue(places.TryGet("A", out var second));
            Assert.Less(Rigid.Distance(second.InBoard.T, moved.T), 0.001);
            Assert.AreEqual("t2", second.At);
            var stray = Yaw(30, 1.5, 0.0, 2.0);
            for (int i = 0; i < AnchorPlaces.LearnViews - 1; i++) Assert.IsFalse(places.Note("A", stray, "t3"));
            Assert.IsTrue(places.TryGet("A", out var still));
            Assert.Less(Rigid.Distance(still.InBoard.T, moved.T), 0.001);
            Assert.IsFalse(AnchorRules.RefusalDoubtsLink(AnchorRules.Kind.Anchor), "an anchor's disagreement doesn't doubt the link");
            Assert.IsTrue(AnchorRules.RefusalDoubtsLink(AnchorRules.Kind.Board), "the floor board's does");
            Assert.IsTrue(places.Forget("A"));
            Assert.IsFalse(places.TryGet("A", out _));
            Assert.IsFalse(places.Forget("A"), "already forgotten");
            Assert.IsFalse(places.Note("A", moved, "t4"), "one view is not enough to learn it again");
            for (int i = 1; i < AnchorPlaces.LearnViews; i++) places.Note("A", moved, "t4");
            Assert.IsTrue(places.TryGet("A", out _), "learned again");
        }

        [Test]
        public void AFarAnchorIsLearnedFromMoreViewsAndTheCardCountsThem()
        {
            Assert.IsTrue(AnchorPlaces.MayLearn(2, 2.4));
            Assert.IsFalse(AnchorPlaces.MayLearn(2, 2.6), "past 2.5 m: not learned");
            Assert.IsFalse(AnchorPlaces.MayLearn(1, 1.0), "one marker is not enough");
            Assert.AreEqual(5, AnchorPlaces.ViewsFor(1.8));
            Assert.AreEqual(8, AnchorPlaces.ViewsFor(1.81));

            var places = new AnchorPlaces();
            Assert.AreEqual((0, 5), places.Progress("C"), "nothing seen yet");
            for (int i = 0; i < AnchorPlaces.LearnViewsFar - 1; i++)
                Assert.IsFalse(places.Note("C", Wobble(AnchorInBoard, 0.006), "t", 2.2), "view " + (i + 1));
            var (agree, need) = places.Progress("C");
            Assert.AreEqual(8, need);
            Assert.AreEqual(7, agree, "seven agreeing views of eight");
            Assert.IsTrue(places.Note("C", Wobble(AnchorInBoard, 0.006), "t", 2.2), "the eighth learns it");
            Assert.IsTrue(places.TryGet("C", out var p));
            Assert.Less(Rigid.Distance(p.InBoard.T, AnchorInBoard.T), 0.012);
            Assert.AreEqual(8, p.Views);

            var near = new AnchorPlaces();
            for (int i = 0; i < 12; i++) near.Note("B", Yaw(0, i % 2 == 0 ? 0.02 : -0.02, 0, 0) * AnchorInBoard, "t", 1.2);
            Assert.IsFalse(near.TryGet("B", out _));
            Assert.AreEqual((1, 5), near.Progress("B"));
            var steady = new AnchorPlaces();
            for (int i = 0; i < 3; i++) steady.Note("A", AnchorInBoard, "t", 1.2);
            Assert.AreEqual((3, 5), steady.Progress("A"));
            steady.Note("A", AnchorInBoard, "t", 2.0);
            Assert.AreEqual((4, 8), steady.Progress("A"));
        }

        [Test]
        public void AnAnchorIsPlacedThroughAFreshLinkWithoutTheFloorBoard()
        {
            Assert.IsTrue(AnchorPlaces.ThroughLink(true, 0.0));
            Assert.IsTrue(AnchorPlaces.ThroughLink(true, 119.0));
            Assert.IsFalse(AnchorPlaces.ThroughLink(true, 121.0), "more than 2 min since the floor board");
            Assert.IsFalse(AnchorPlaces.ThroughLink(false, 10.0), "no link in this headset room");
            Assert.IsFalse(AnchorPlaces.ThroughLink(true, double.PositiveInfinity), "the floor board never seen");

            var anchorInQuest = Link.Inverse() * AnchorRules.BoardRoom * AnchorInBoard;
            var throughLink = AnchorPlaces.ThroughLink(Link, anchorInQuest);
            var withBoard = AnchorPlaces.WithBoard(BoardInQuest(Link), anchorInQuest);
            Assert.Less(Rigid.Distance(throughLink.T, AnchorInBoard.T), 1e-9);
            Assert.Less(Rigid.Distance(withBoard.T, AnchorInBoard.T), 1e-9);
            Assert.Less(Rigid.AngleDeg(throughLink, AnchorInBoard), 1e-6);
            var offLink = Yaw(0, 0.01, 0, 0) * Link;
            Assert.AreEqual(0.01, Rigid.Distance(AnchorPlaces.ThroughLink(offLink, anchorInQuest).T, AnchorInBoard.T), 1e-6);
            Assert.Less(0.01, AnchorPlaces.MovedM);

            var places = new AnchorPlaces();
            bool learned = false;
            for (int i = 0; i < AnchorPlaces.LearnViews; i++)
                learned |= places.Note("A", AnchorPlaces.ThroughLink(Link, Wobble(anchorInQuest, 0.002)), "t", 1.5);
            Assert.IsTrue(learned);
            Assert.IsTrue(places.TryGet("A", out var p));
            var d = AnchorRules.Decide(AnchorView(Link, p.InBoard), true, Link);
            Assert.AreEqual(AnchorRules.Outcome.Blended, d.Outcome, d.Why);
            Assert.AreEqual(AnchorRules.Outcome.NotCounted, AnchorRules.Decide(AnchorView(Link, p.InBoard, dist: 2.2), true, Link).Outcome);
        }

        [Test]
        public void TheCameraWaitsForAFocusedSession()
        {
            bool focused = false;
            QuestSession.Reset();
            QuestSession.FocusedOverride = () => focused;
            try
            {
                QuestSession.Check(0f);
                Assert.IsFalse(QuestSession.Ready, "not focused yet");
                focused = true;
                QuestSession.Check(1f);
                QuestSession.Check(1.5f);
                Assert.IsFalse(QuestSession.Ready, "focused only half a second");
                focused = false;
                QuestSession.Check(1.8f);
                focused = true;
                QuestSession.Check(2f);
                QuestSession.Check(2.9f);
                Assert.IsFalse(QuestSession.Ready, "the second counts again after focus was lost");
                QuestSession.Check(3.0f);
                Assert.IsTrue(QuestSession.Ready);
                focused = false;
                QuestSession.Check(5f);
                Assert.IsTrue(QuestSession.Ready, "stays allowed (a headset set down on its chair)");
            }
            finally
            {
                QuestSession.FocusedOverride = null;
                QuestSession.Reset();
            }
        }

        static Rigid Wobble(Rigid r, double metres) =>
            r * Turn(Noise(0.3), Noise(0.3), Noise(0.3), Noise(metres), Noise(metres), Noise(metres));

        static double Noise(double s) => s * (Rng.NextDouble() * 2 - 1);
    }
}
