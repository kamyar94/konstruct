using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using L = XRE.GroupProject.TrainingRoomLayout;

namespace XRE.GroupProject.Tests
{
    // A figure's platform on a real surface in the real room
    public class PlatformSurfaceTests
    {
        static readonly Vector3 Eye = new Vector3(0f, L.EyeHeight, 0f);
        const float Top = PlatformMath.RimHeight, TableY = 0.74f;

        static Ray RayTo(Vector3 target) => new Ray(Eye, (target - Eye).normalized);
        static Ray RayTo(Vector2 xz, float y) => RayTo(new Vector3(xz.x, y, xz.y));

        sealed class Scene : System.IDisposable
        {
            public GameObject Root;
            public FigurePlatforms Group;

            public Scene()
            {
                Root = new GameObject("GroupProject");
                Group = FigurePlatforms.Build(Root.transform, Figure("Learner", L.MirrorFigure), Figure("Ghost", L.MirrorFigure),
                                              Figure("Demonstrator", L.Demonstrator), null);
            }

            SkeletonView Figure(string name, Vector3 at)
            {
                var go = new GameObject(name);
                go.transform.SetParent(Root.transform, false);
                go.transform.localPosition = at;
                go.transform.localRotation = Quaternion.Euler(0f, L.YawFacingStand(at), 0f);
                return go.AddComponent<SkeletonView>();
            }

            public void Dispose()
            {
                Object.DestroyImmediate(Root);
                FigurePlatforms.ForgetLayout();
                RealSurfaces.Reset();
            }
        }

        static void TableBeside(Vector2 home, float floor, out Vector2 middle)
        {
            Vector2 a = home + new Vector2(0.6f, -0.4f), b = a + new Vector2(1.2f, 0.8f);
            var corners = new[] { new Vector3(a.x, floor + TableY, a.y), new Vector3(b.x, floor + TableY, a.y),
                                  new Vector3(b.x, floor + TableY, b.y), new Vector3(a.x, floor + TableY, b.y) };
            var table = RealSurfaces.FromCorners(corners, "table", floor);
            Assert.IsNotNull(table, "the test's table is a surface");
            RealSurfaces.Set(new List<RealSurfaces.Surface> { table }, RealSurfaces.ScanState.Ready, "test");
            middle = (a + b) / 2f;
        }

        static void PutOnTable(FigurePlatform p, object hand, Vector2 home, float floor, Vector2 at)
        {
            Assert.IsTrue(p.Press(hand, RayTo(home, floor + Top)));
            Assert.IsTrue(RealSurfaces.Placing, "carrying in the real room");
            p.Drag(hand, RayTo(at, floor + TableY));
            Assert.IsTrue(RealSurfaces.Landing);
            Assert.IsNotNull(RealSurfaces.Target, "the table is under the ray");
            p.Release(hand);
        }

        [Test]
        public void TheDiscLandsOnTheTableAndGoesBackToTheFloorOffIt()
        {
            using (var s = new Scene())
            {
                var p = s.Group.Demonstrator;
                Vector2 home = p.Home.Position;
                float floor = p.transform.position.y;
                TableBeside(home, floor, out var middle);
                RealSurfaces.Enabled = true;
                object hand = new object();

                PutOnTable(p, hand, home, floor, middle);
                Assert.IsFalse(RealSurfaces.Placing);
                Assert.IsFalse(RealSurfaces.Landing);
                Assert.IsNull(RealSurfaces.Target);
                Assert.AreEqual(TableY, p.SurfaceHeight, 1e-3f);
                Assert.AreEqual(floor + TableY, p.transform.position.y, 1e-3f, "its top on the table");
                Assert.AreEqual(middle.x, p.Pose.Position.x, 1e-3f);
                Assert.AreEqual(middle.y, p.Pose.Position.y, 1e-3f);

                Vector2 off = home + new Vector2(-0.3f, -0.4f);
                Assert.IsTrue(p.Press(hand, RayTo(middle, floor + TableY + Top)), "taken where it stands on the table");
                p.Drag(hand, RayTo(off, floor + Top));
                p.Release(hand);
                Assert.AreEqual(0f, p.SurfaceHeight, 1e-4f);
                Assert.AreEqual(floor, p.transform.position.y, 1e-3f, "back on the floor");
            }
        }

        [Test]
        public void TheTableCountsOnlyWhileTheRealRoomShows()
        {
            using (var s = new Scene())
            {
                var p = s.Group.Demonstrator;
                Vector2 home = p.Home.Position;
                float floor = p.transform.position.y;
                TableBeside(home, floor, out var middle);
                RealSurfaces.Enabled = true;
                PutOnTable(p, new object(), home, floor, middle);
                Assert.AreEqual(floor + TableY, p.transform.position.y, 1e-3f);

                RealSurfaces.Enabled = false;
                p.Pose = p.Pose;
                Assert.AreEqual(0f, p.SurfaceHeight, 1e-4f);
                Assert.AreEqual(floor, p.transform.position.y, 1e-3f);
                Assert.AreEqual(middle.x, p.Pose.Position.x, 1e-3f, "the same spot");

                RealSurfaces.Enabled = true;
                p.Pose = p.Pose;
                Assert.AreEqual(floor + TableY, p.transform.position.y, 1e-3f);

                p.ResetToHome();
                RealSurfaces.Enabled = false;
                RealSurfaces.Enabled = true;
                p.Pose = p.Pose;
                Assert.AreEqual(0f, p.SurfaceHeight, 1e-4f);
            }
        }

        [Test]
        public void AGuideRidingOnYouGoesUpWithIt()
        {
            using (var s = new Scene())
            {
                var you = s.Group.You;
                var guide = s.Group.Guide;
                Vector2 home = you.Home.Position;
                float floor = you.transform.position.y;
                TableBeside(home, floor, out var middle);
                RealSurfaces.Enabled = true;
                PutOnTable(you, new object(), home, floor, middle);
                Assert.AreEqual(TableY, guide.SurfaceHeight, 1e-3f, "the guide's surface is the platform under it");
                Assert.AreEqual(floor + TableY, guide.transform.position.y, 1e-3f, "and it stands up there with it");
            }
        }

        [Test]
        public void AFrozenPlatformCannotBeTaken()
        {
            using (var s = new Scene())
            {
                var p = s.Group.Demonstrator;
                Vector2 home = p.Home.Position;
                float floor = p.transform.position.y;
                object hand = new object();
                RealSurfaces.Frozen = true;
                Assert.IsFalse(p.Press(hand, RayTo(home, floor + Top)), "during a try");
                RealSurfaces.Frozen = false;
                Assert.IsTrue(p.Press(hand, RayTo(home, floor + Top)));
                p.Release(hand);
            }
        }
    }
}
