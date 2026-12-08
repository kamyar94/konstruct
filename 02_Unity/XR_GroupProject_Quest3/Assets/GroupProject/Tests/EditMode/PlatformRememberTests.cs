using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using L = XRE.GroupProject.TrainingRoomLayout;

namespace XRE.GroupProject.Tests
{
    // The figures' places kept between runs in the Quest set
    public class PlatformRememberTests
    {
        static readonly Vector3 Eye = new Vector3(0f, L.EyeHeight, 0f);
        const float Top = PlatformMath.RimHeight;
        static Ray RayTo(Vector2 xz, float y) { var t = new Vector3(xz.x, y, xz.y); return new Ray(Eye, (t - Eye).normalized); }

        readonly List<GameObject> roots = new List<GameObject>();

        [SetUp]
        public void Before()
        {
            FigurePlatforms.ForgetRun();
            FigurePlatforms.RememberAcrossRuns = true;
            RealSurfaces.Reset();
        }

        [TearDown]
        public void After()
        {
            FigurePlatforms.ForgetLayout();
            FigurePlatforms.RememberAcrossRuns = false;
            FigurePlatforms.TestViews = null;
            foreach (var r in roots) if (r != null) Object.DestroyImmediate(r);
            roots.Clear();
            RealSurfaces.Reset();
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

        static ViewsMessage Views(bool kinectMoved, params (string name, bool placed)[] phones)
        {
            var v = new ViewsMessage { vr_placement = new VrPlacement { stale = kinectMoved } };
            var list = new List<ViewPhone>();
            foreach (var p in phones) list.Add(new ViewPhone { name = p.name, placed = p.placed });
            v.phones = list.ToArray();
            return v;
        }

        static Vector2 MoveDemonstrator(FigurePlatforms g)
        {
            var p = g.Demonstrator;
            Vector2 home = p.Home.Position, to = home + new Vector2(-0.6f, -0.4f);
            float floor = p.transform.position.y;
            object hand = new object();
            Assert.IsTrue(p.Press(hand, RayTo(home, floor + Top)));
            p.Drag(hand, RayTo(to, floor + Top));
            p.Release(hand);
            Assert.Greater((p.Pose.Position - home).magnitude, 0.3f, "moved off its place");
            return p.Pose.Position;
        }

        [Test]
        public void KeptForTheNextRunWhenNoCameraMoved()
        {
            FigurePlatforms.TestViews = Views(false, ("Galaxy Note9", true), ("i phone 13 promax", true));
            var kept = MoveDemonstrator(Run());
            var g = NextRun();
            Assert.AreEqual(kept.x, g.Demonstrator.Pose.Position.x, 1e-3f, "where it was put in the last run");
            Assert.AreEqual(kept.y, g.Demonstrator.Pose.Position.y, 1e-3f);
            Assert.IsTrue(g.CameraCheckPending, "waiting for the cameras' word");
            g.CheckCameras(Views(false, ("Galaxy Note9", true), ("i phone 13 promax", true)));
            Assert.IsFalse(g.CameraCheckPending);
            Assert.AreEqual(kept.x, g.Demonstrator.Pose.Position.x, 1e-3f, "nothing moved: it stays");
            g = NextRun();
            g.CheckCameras(Views(false, ("Galaxy Note9", true)));
            Assert.AreEqual(kept.x, g.Demonstrator.Pose.Position.x, 1e-3f);
        }

        [Test]
        public void OriginalPlacesAfterAPhoneMoved()
        {
            FigurePlatforms.TestViews = Views(false, ("Galaxy Note9", true));
            MoveDemonstrator(Run());
            var g = NextRun();
            Vector2 home = g.Demonstrator.Home.Position;
            g.CheckCameras(Views(false, ("Galaxy Note9", false)));          // its placement dropped
            Assert.AreEqual(home.x, g.Demonstrator.Pose.Position.x, 1e-3f, "back on its original place");
            Assert.AreEqual(home.y, g.Demonstrator.Pose.Position.y, 1e-3f);
            g = NextRun();
            Assert.IsFalse(g.CameraCheckPending);
            Assert.AreEqual(home.x, g.Demonstrator.Pose.Position.x, 1e-3f);
        }

        [Test]
        public void OriginalPlacesAfterTheKinectMoved()
        {
            FigurePlatforms.TestViews = Views(false);
            MoveDemonstrator(Run());
            var g = NextRun();
            Vector2 home = g.Demonstrator.Home.Position;
            g.CheckCameras(Views(true));
            Assert.AreEqual(home.x, g.Demonstrator.Pose.Position.x, 1e-3f);
            Assert.AreEqual(home.y, g.Demonstrator.Pose.Position.y, 1e-3f);
        }

        [Test]
        public void AKeptTableComesBackWithItsHeight()
        {
            FigurePlatforms.TestViews = Views(false, ("Galaxy Note9", true));
            var g = Run();
            var p = g.Demonstrator;
            Vector2 home = p.Home.Position;
            float floor = p.transform.position.y;
            Vector2 a = home + new Vector2(0.6f, -0.4f), b = a + new Vector2(1.2f, 0.8f);
            var table = RealSurfaces.FromCorners(new[] { new Vector3(a.x, floor + 0.74f, a.y), new Vector3(b.x, floor + 0.74f, a.y),
                                                         new Vector3(b.x, floor + 0.74f, b.y), new Vector3(a.x, floor + 0.74f, b.y) }, "table", floor);
            RealSurfaces.Set(new List<RealSurfaces.Surface> { table }, RealSurfaces.ScanState.Ready, "test");
            RealSurfaces.Enabled = true;
            object hand = new object();
            Assert.IsTrue(p.Press(hand, RayTo(home, floor + Top)));
            p.Drag(hand, RayTo((a + b) / 2f, floor + 0.74f));
            p.Release(hand);
            Assert.AreEqual(0.74f, p.SurfaceHeight, 1e-3f);
            g = NextRun();
            g.CheckCameras(Views(false, ("Galaxy Note9", true)));
            g.Demonstrator.CheckKeptSurface();
            Assert.AreEqual(0.74f, g.Demonstrator.SurfaceHeight, 1e-3f, "on the table again");
            Assert.AreEqual("table", g.Demonstrator.SurfaceLabel);
        }

        [Test]
        public void TheCamerasStamp()
        {
            Assert.AreEqual("kinect;Galaxy Note9;", FigurePlatforms.CameraStamp(Views(false, ("Galaxy Note9", true), ("Old phone", false))));
            Assert.IsFalse(FigurePlatforms.CamerasMoved("kinect;Galaxy Note9;", Views(false, ("Galaxy Note9", true))));
            Assert.IsTrue(FigurePlatforms.CamerasMoved("kinect;Galaxy Note9;", Views(false, ("Galaxy Note9", false))));
            Assert.IsTrue(FigurePlatforms.CamerasMoved("kinect;", Views(true)));
            Assert.IsFalse(FigurePlatforms.CamerasMoved("kinect;Galaxy Note9;", Views(false)), "not listed: unknown");
            Assert.IsFalse(FigurePlatforms.CamerasMoved("", null));
        }
    }
}
