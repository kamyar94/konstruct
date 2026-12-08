using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using L = XRE.GroupProject.TrainingRoomLayout;

namespace XRE.GroupProject.Tests
{
    public class FiguresAtStepStartTests
    {
        static readonly Rect Floor = Rect.MinMaxRect(L.RoomLeft, L.RoomBack, L.RoomRight, L.RoomFront);
        const float R = PlatformMath.RimRadius;
        readonly List<GameObject> roots = new List<GameObject>();

        [SetUp]
        public void Before()
        {
            FigurePlatforms.ForgetRun();
            RealSurfaces.Reset();
        }

        [TearDown]
        public void After()
        {
            FigurePlatforms.ForgetLayout();
            FigurePlatforms.RememberAcrossRuns = false;
            FigurePlatforms.ArcAtStepStart = false;
            FigurePlatforms.TestViews = null;
            foreach (var r in roots) if (r != null) Object.DestroyImmediate(r);
            roots.Clear();
        }

        FigurePlatforms Run()
        {
            var root = new GameObject("GroupProject");
            roots.Add(root);
            SkeletonView Figure(string name, Vector3 at)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = at;
                go.transform.localRotation = Quaternion.Euler(0f, L.YawFacingStand(at), 0f);
                return go.AddComponent<SkeletonView>();
            }
            return FigurePlatforms.Build(root.transform, Figure("Learner", L.MirrorFigure), Figure("Ghost", L.MirrorFigure),
                                         Figure("Demonstrator", L.Demonstrator), null);
        }

        FigurePlatforms NextRun()
        {
            foreach (var r in roots) if (r != null) Object.DestroyImmediate(r);
            roots.Clear();
            FigurePlatforms.ForgetRun();
            var g = Run();
            g.RestoreKept();
            return g;
        }

        static ViewsMessage Views() => new ViewsMessage
        {
            vr_placement = new VrPlacement { stale = false },
            phones = new[] { new ViewPhone { name = "Galaxy Note9", placed = true } },
        };

        // The trainee's eyes at looking along a heading
        static (Vector3 eye, Vector3 forward) Eyes(float x, float z, float heading) =>
            (new Vector3(x, 1.6f, z), Quaternion.Euler(10f, heading, 0f) * Vector3.forward);

        static void AssertClear(FigurePlatforms g)
        {
            var list = new List<FigurePlatform>();
            foreach (var p in g.Platforms) if (p != null && !p.Docked) list.Add(p);
            for (int i = 0; i < list.Count; i++)
                for (int j = i + 1; j < list.Count; j++)
                {
                    float gap = (list[i].Pose.Position - list[j].Pose.Position).magnitude - R * (list[i].Size + list[j].Size);
                    Assert.GreaterOrEqual(gap, FigurePlatforms.ArcClearM - 1e-3f, list[i].Who + " and " + list[j].Who + " 20 cm clear");
                }
        }

        static void AssertFacing(FigurePlatform p, Vector2 trainee, string why)
        {
            float toward = PlatformMath.Heading(p.Pose.Position - trainee);
            Assert.AreEqual(0f, Mathf.DeltaAngle(p.Pose.Yaw, toward), 0.5f, why + ": " + p.Who + " faces the trainee");
        }

        [Test]
        public void TheArcStandsInFrontAtAComfortableDistanceClearAndFacing()
        {
            var radii = new List<float> { R, R };
            var poses = PlatformMath.Arc(Vector2.zero, 0f, radii, null, Floor, FigurePlatforms.ArcDistanceM, FigurePlatforms.ArcSpacingDeg, FigurePlatforms.ArcClearM);
            Assert.AreEqual(2, poses.Count);
            foreach (var p in poses)
            {
                Assert.AreEqual(FigurePlatforms.ArcDistanceM, p.Position.magnitude, 1e-3f, "2.2 m away, not 3.6");
                Assert.Greater(p.Position.y, 1.9f, "in front");
                Assert.AreEqual(0f, Mathf.DeltaAngle(p.Yaw, PlatformMath.Heading(p.Position)), 1e-3f, "facing the trainee");
            }
            Assert.Less(poses[0].Position.x, 0f, "the demonstrator on the trainee's left");
            Assert.Greater(poses[1].Position.x, 0f);
            Assert.AreEqual(-poses[0].Position.x, poses[1].Position.x, 1e-3f, "centred on the way they face");
            Assert.GreaterOrEqual((poses[0].Position - poses[1].Position).magnitude - 2f * R, FigurePlatforms.ArcClearM, "rims 20 cm apart (about 21)");
            Assert.AreEqual(16f, Mathf.Abs(PlatformMath.Heading(poses[0].Position)), 0.01f, "at -16 and +16 degrees");
            var three = PlatformMath.Arc(Vector2.zero, 0f, new List<float> { R, R, R }, null, Floor, 2.2f, 32f, 0.20f);
            Assert.AreEqual(-32f, PlatformMath.Heading(three[0].Position), 0.01f);
            Assert.AreEqual(0f, PlatformMath.Heading(three[1].Position), 0.01f);
            Assert.AreEqual(32f, PlatformMath.Heading(three[2].Position), 0.01f);
            var close = PlatformMath.Arc(Vector2.zero, 0f, radii, new List<(Vector2, float)> { (new Vector2(0f, 2.2f), R) }, Floor, 1.2f, 32f, 0.20f);
            foreach (var p in close) Assert.GreaterOrEqual(p.Position.magnitude - R, 0.8f - 1e-3f, "0.8 m from the trainee at least");

            var big = PlatformMath.Arc(Vector2.zero, 90f, new List<float> { 1.6f * R, 1.6f * R }, null, Floor, 2.2f, 32f, 0.20f);
            Assert.GreaterOrEqual((big[0].Position - big[1].Position).magnitude - 3.2f * R, 0.20f - 1e-3f);
            Assert.Greater(big[0].Position.x, 1.5f, "facing +x: in front along +x");

            var kept = new List<(Vector2, float)> { (new Vector2(0f, 2.2f), R) };
            var around = PlatformMath.Arc(Vector2.zero, 0f, radii, kept, Floor, 2.2f, 32f, 0.20f);
            foreach (var p in around)
                Assert.GreaterOrEqual((p.Position - new Vector2(0f, 2.2f)).magnitude - 2f * R, 0.20f - 1e-3f, "clear of the figure they placed");

            var wall = PlatformMath.Arc(new Vector2(L.RoomRight - 0.5f, 0f), 90f, radii, null, Floor, 2.2f, 32f, 0.20f);
            foreach (var p in wall) Assert.LessOrEqual(p.Position.x, L.RoomRight - R + 1e-3f);
        }

        [Test]
        public void AStepsStartArrangesTheFiguresTheTraineeHasNotTouched()
        {
            var g = Run();
            Assert.AreEqual(3.6f, g.Demonstrator.Pose.Position.y, 0.01f, "the original places: 3.6 m away");
            var (eye, fwd) = Eyes(0.3f, -0.2f, 25f);
            g.Arrange(eye, fwd, Vector3.up);
            var trainee = new Vector2(0.3f, -0.2f);
            foreach (var p in new[] { g.Demonstrator, g.You })
            {
                Assert.AreEqual(FigurePlatforms.ArcDistanceM, (p.Pose.Position - trainee).magnitude, 0.01f, p.Who);
                AssertFacing(p, trainee, "arranged");
                Assert.IsFalse(p.Away, "the step's place is its place: no Reset offered there");
            }
            Assert.IsTrue(g.Guide.Docked, "the guide stays on \"You\"");
            Assert.AreEqual(0.6f, FigurePlatform.StepGlideSeconds, "a 0.6 s glide");
            AssertClear(g);
            Assert.AreEqual(1, g.Arranged);
            g.Arrange(eye, Vector3.down, Quaternion.Euler(0f, 25f, 0f) * Vector3.forward);
            float mid = PlatformMath.Heading((g.Demonstrator.Pose.Position + g.You.Pose.Position) / 2f - trainee);
            Assert.AreEqual(25f, mid, 1f);
        }

        [Test]
        public void ATurnByTheTraineeIsKeptAndAMoveKeepsThePlace()
        {
            var g = Run();
            var (eye, fwd) = Eyes(0f, 0f, 0f);
            g.Arrange(eye, fwd, Vector3.up);
            var trainee = Vector2.zero;
            g.Demonstrator.TurnBy(70f);
            Assert.IsTrue(g.Demonstrator.TurnedByYou);
            Assert.IsFalse(g.Demonstrator.MovedByYou);
            Assert.AreEqual(70f, g.Demonstrator.TurnOffset, 0.01f);
            (eye, fwd) = Eyes(1.0f, 0.5f, -40f);
            g.Arrange(eye, fwd, Vector3.up);
            trainee = new Vector2(1.0f, 0.5f);
            float facingNow = PlatformMath.Heading(g.Demonstrator.Pose.Position - trainee);
            Assert.AreEqual(70f, Mathf.DeltaAngle(facingNow, g.Demonstrator.Pose.Yaw), 0.05f, "the same 70 degrees from facing the trainee");
            (eye, fwd) = Eyes(-1.5f, 1.0f, 75f);
            g.Arrange(eye, fwd, Vector3.up);
            facingNow = PlatformMath.Heading(g.Demonstrator.Pose.Position - new Vector2(-1.5f, 1.0f));
            Assert.AreEqual(70f, Mathf.DeltaAngle(facingNow, g.Demonstrator.Pose.Yaw), 0.05f, "and again after the trainee turned the other way");
            Assert.IsTrue(g.Demonstrator.Away, "turned from its place: Reset offered, which faces it to the trainee again");
            (eye, fwd) = Eyes(1.0f, 0.5f, -40f);
            g.Arrange(eye, fwd, Vector3.up);
            Assert.AreEqual(FigurePlatforms.ArcDistanceM, (g.Demonstrator.Pose.Position - trainee).magnitude, 0.01f, "on the new arc");
            AssertFacing(g.You, trainee, "not turned by hand");

            var you = g.You;
            Vector2 put = new Vector2(-2.0f, 2.5f);
            var hand = new object();
            float top = you.transform.position.y + PlatformMath.RimHeight;
            Ray At(Vector2 xz) { var t = new Vector3(xz.x, top, xz.y); var e = new Vector3(trainee.x, 1.6f, trainee.y); return new Ray(e, (t - e).normalized); }
            Assert.IsTrue(you.Press(hand, At(you.Pose.Position)));
            you.Drag(hand, At(put));
            you.Release(hand);
            Assert.IsTrue(you.MovedByYou);
            Vector2 placed = you.Pose.Position;
            (eye, fwd) = Eyes(0f, 0f, 0f);
            g.Arrange(eye, fwd, Vector3.up);
            Assert.AreEqual(placed.x, you.Pose.Position.x, 1e-3f, "where they put it");
            AssertFacing(you, Vector2.zero, "moved, not turned: turned to the trainee");
            AssertClear(g);

            you.ResetToHome();
            Assert.IsFalse(you.MovedByYou);
            Assert.IsFalse(you.TurnedByYou);
            g.Arrange(eye, fwd, Vector3.up);
            Assert.AreEqual(FigurePlatforms.ArcDistanceM, you.Pose.Position.magnitude, 0.01f);
        }

        [Test]
        public void TheGuideTakenOffYouJoinsTheArcInTheMiddle()
        {
            var g = Run();
            var (eye, fwd) = Eyes(0f, 0f, 0f);
            g.Arrange(eye, fwd, Vector3.up);
            var guide = g.Guide;
            Assert.IsTrue(guide.Docked);
            Assert.IsTrue(guide.TabShown, "taken by its tab");
            var hand = new object();
            float top = g.You.transform.position.y + PlatformMath.RimHeight;
            Ray At(Vector2 xz) { var t = new Vector3(xz.x, top, xz.y); return new Ray(eye, (t - eye).normalized); }
            Assert.IsTrue(guide.Press(hand, At(g.You.Pose.Position)));
            guide.Drag(hand, At(g.You.Pose.Position + new Vector2(-1.2f, 0.4f)));
            guide.Release(hand);
            Assert.IsFalse(guide.Docked, "off \"You\"");
            Assert.IsFalse(guide.MovedByYou, "taken off \"You\": separated, not placed");
            g.Arrange(eye, fwd, Vector3.up);
            Assert.AreEqual(-32f, PlatformMath.Heading(g.Demonstrator.Pose.Position), 0.5f, "the demonstrator on the left");
            Assert.AreEqual(0f, PlatformMath.Heading(guide.Pose.Position), 0.5f, "the guide in the middle");
            Assert.AreEqual(32f, PlatformMath.Heading(g.You.Pose.Position), 0.5f, "\"You\" on the right");
            AssertClear(g);
            Assert.IsTrue(guide.Press(hand, At(guide.Pose.Position)));
            guide.Drag(hand, At(guide.Pose.Position + new Vector2(0.6f, 0.9f)));
            guide.Release(hand);
            Assert.IsTrue(guide.MovedByYou);
        }

        [Test]
        public void WhatTheTraineeMovedOrTurnedIsKeptBetweenRuns()
        {
            FigurePlatforms.RememberAcrossRuns = true;
            FigurePlatforms.TestViews = Views();
            var g = Run();
            var (eye, fwd) = Eyes(0f, 0f, 0f);
            g.Arrange(eye, fwd, Vector3.up);
            g.Demonstrator.TurnBy(-50f);
            float turned = g.Demonstrator.Pose.Yaw;
            Assert.AreEqual(-50f, g.Demonstrator.TurnOffset, 0.01f);

            g = NextRun();
            g.CheckCameras(Views());
            Assert.IsTrue(g.Demonstrator.TurnedByYou, "turned last run: still the trainee's turn");
            Assert.AreEqual(-50f, g.Demonstrator.TurnOffset, 0.1f, "its offset from facing kept between runs");
            Assert.IsFalse(g.Demonstrator.MovedByYou);
            Assert.IsFalse(g.You.TurnedByYou, "\"You\" was only arranged");
            g.Arrange(eye, fwd, Vector3.up);
            Assert.AreEqual(turned, g.Demonstrator.Pose.Yaw, 0.01f);
            AssertFacing(g.You, Vector2.zero, "arranged again");
        }

        [Test]
        public void TheDemonstratorIsTurnedSoItsRecordingFacesTheTrainee()
        {
            float front = 30f;
            Assert.AreEqual(0f, PlatformMath.BodyFacingTurn(front + 10f, front, FigurePlatforms.FaceBodyMinDeg), "a little off: left as it is");
            Assert.AreEqual(180f, Mathf.Abs(Mathf.DeltaAngle(0f, PlatformMath.BodyFacingTurn(front + 180f, front, 20f))), 1e-3f, "recorded facing away: turned round");
            Assert.AreEqual(-60f, PlatformMath.BodyFacingTurn(front + 60f, front, 20f), 1e-3f);
            Assert.AreEqual(0f, PlatformMath.BodyFacingTurn(float.NaN, front, 20f), "no body yet");
        }
    }
}
