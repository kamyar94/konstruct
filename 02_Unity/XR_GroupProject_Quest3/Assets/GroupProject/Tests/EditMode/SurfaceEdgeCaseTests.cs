using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using L = XRE.GroupProject.TrainingRoomLayout;

namespace XRE.GroupProject.Tests
{
    // Edge cases of standing a figure on a real surface in the AR mode, and of keeping it there between runs
    public class SurfaceEdgeCaseTests
    {
        static readonly Vector3 Eye = new Vector3(0f, L.EyeHeight, 0f);
        const float Top = PlatformMath.RimHeight;
        static Ray RayTo(Vector2 xz, float y) { var t = new Vector3(xz.x, y, xz.y); return new Ray(Eye, (t - Eye).normalized); }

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

        static RealSurfaces.Surface Rect(Vector2 a, Vector2 b, float floor, float height, string label)
        {
            var s = RealSurfaces.FromCorners(new[] { new Vector3(a.x, floor + height, a.y), new Vector3(b.x, floor + height, a.y),
                                                     new Vector3(b.x, floor + height, b.y), new Vector3(a.x, floor + height, b.y) }, label, floor);
            Assert.IsNotNull(s, label);
            return s;
        }

        static void Carry(FigurePlatform p, Vector2 from, float fromY, Vector2 to, float toY)
        {
            object hand = new object();
            Assert.IsTrue(p.Press(hand, RayTo(from, fromY)), "taken");
            p.Drag(hand, RayTo(to, toY));
            p.Release(hand);
        }

        static ViewsMessage Views(params (string name, bool placed)[] phones)
        {
            var v = new ViewsMessage { vr_placement = new VrPlacement { stale = false } };
            var list = new List<ViewPhone>();
            foreach (var p in phones) list.Add(new ViewPhone { name = p.name, placed = p.placed });
            v.phones = list.ToArray();
            return v;
        }

        [Test]
        public void TwoTablesTheRayChoosesAndTheFigureGoesFromOneToTheOther()
        {
            var g = Run();
            var p = g.Demonstrator;
            Vector2 home = p.Home.Position;
            float floor = p.transform.position.y;
            var desk = Rect(home + new Vector2(0.6f, -0.4f), home + new Vector2(1.8f, 0.4f), floor, 0.74f, "table");
            var bench = Rect(home + new Vector2(-2.2f, -0.3f), home + new Vector2(-1.0f, 0.5f), floor, 0.46f, "table");
            RealSurfaces.Set(new List<RealSurfaces.Surface> { desk, bench }, RealSurfaces.ScanState.Ready, "test");
            RealSurfaces.FloorY = floor;
            RealSurfaces.Enabled = true;
            Vector2 onDesk = home + new Vector2(1.2f, 0f), onBench = home + new Vector2(-1.6f, 0.1f);
            Assert.IsTrue(RealSurfaces.TryHit(RayTo(onBench, floor + 0.46f), 10f, out _, out var hit));
            Assert.AreSame(bench, hit, "the ray toward the bench lands on the bench");

            Carry(p, home, floor + Top, onDesk, floor + 0.74f);
            Assert.AreEqual(0.74f, p.SurfaceHeight, 1e-3f);
            Assert.AreSame(desk, p.SurfaceUnder);
            // From the desk to the bench
            Carry(p, p.Pose.Position, floor + 0.74f + Top, onBench, floor + 0.46f);
            Assert.AreEqual(0.46f, p.SurfaceHeight, 1e-3f, "down onto the lower table");
            Assert.AreSame(bench, p.SurfaceUnder);
            Assert.AreEqual(floor + 0.46f, p.transform.position.y, 1e-3f);
            Assert.AreEqual("On the table · 46 cm", p.NoteLine);

            var shelf = Rect(home + new Vector2(1.3f, -0.3f), home + new Vector2(1.8f, 0.3f), floor, 1.10f, "shelf");
            RealSurfaces.Set(new List<RealSurfaces.Surface> { desk, bench, shelf }, RealSurfaces.ScanState.Ready, "test");
            Vector2 over = home + new Vector2(1.55f, 0f);
            Assert.IsTrue(RealSurfaces.TryHit(RayTo(over, floor + 1.10f), 10f, out _, out hit));
            Assert.AreSame(shelf, hit, "the higher top first along the ray");
        }

        [Test]
        public void DroppedAtASurfacesEdgeItStaysOnTheSurfaceOrGoesToTheFloor()
        {
            var g = Run();
            var p = g.Demonstrator;
            Vector2 home = p.Home.Position;
            float floor = p.transform.position.y;
            Vector2 a = home + new Vector2(0.6f, -0.6f), b = a + new Vector2(2.0f, 1.2f);
            var bench = Rect(a, b, floor, 0.60f, "table");
            RealSurfaces.Set(new List<RealSurfaces.Surface> { bench }, RealSurfaces.ScanState.Ready, "test");
            RealSurfaces.FloorY = floor;
            RealSurfaces.Enabled = true;
            float r = PlatformMath.RimRadius * p.Size;

            // 1 cm inside the far corner
            Carry(p, home, floor + Top, b - new Vector2(0.01f, 0.01f), floor + 0.60f);
            Assert.AreEqual(0.60f, p.SurfaceHeight, 1e-3f);
            Assert.AreEqual(b.x - r, p.Pose.Position.x, 0.01f, "inside the edge");
            Assert.AreEqual(b.y - r, p.Pose.Position.y, 0.01f);
            Vector2 past = new Vector2(a.x + 1.0f, a.y - 0.05f);
            Carry(p, p.Pose.Position, floor + 0.60f + Top, past, floor);
            Assert.AreEqual(0f, p.SurfaceHeight, 1e-4f, "off the edge: the floor");
            Assert.AreEqual(floor, p.transform.position.y, 1e-3f);
            // On the edge itself
            Carry(p, p.Pose.Position, floor + Top, new Vector2(a.x + 1.0f, a.y + 0.001f), floor + 0.60f);
            Assert.AreEqual(0.60f, p.SurfaceHeight, 1e-3f);
            Assert.AreEqual(a.y + r, p.Pose.Position.y, 0.01f);
        }

        [Test]
        public void AScanRemovedBetweenRunsPutsItOnTheFloorAndATableBackLaterStandsItThereAgain()
        {
            FigurePlatforms.RememberAcrossRuns = true;
            FigurePlatforms.TestViews = Views(("Galaxy Note9", true));
            var g = Run();
            var p = g.Demonstrator;
            Vector2 home = p.Home.Position;
            float floor = p.transform.position.y;
            Vector2 a = home + new Vector2(0.6f, -0.4f), b = a + new Vector2(1.2f, 0.8f);
            var table = Rect(a, b, floor, 0.74f, "table");
            RealSurfaces.Set(new List<RealSurfaces.Surface> { table }, RealSurfaces.ScanState.Ready, "test");
            RealSurfaces.FloorY = floor;
            RealSurfaces.Enabled = true;
            Carry(p, home, floor + Top, (a + b) / 2f, floor + 0.74f);
            Assert.AreEqual(0.74f, p.SurfaceHeight, 1e-3f);

            // Next run
            RealSurfaces.Set(new List<RealSurfaces.Surface>(), RealSurfaces.ScanState.NoScan, "room scan");
            g = NextRun();
            g.CheckCameras(Views(("Galaxy Note9", true)));
            g.Demonstrator.CheckKeptSurface();
            Assert.AreEqual(0f, g.Demonstrator.SurfaceHeight, 1e-4f, "no table in the scan: on the floor");
            Assert.AreEqual("The table isn't where it was: back on the floor.", g.Demonstrator.NoteLine);
            var demo = g.Demonstrator;
            float need = 0f;
            foreach (var other in g.Platforms)
            {
                if (other == null || other == demo || !other.DiscShown) continue;
                float gap = (other.Pose.Position - demo.Pose.Position).magnitude - PlatformMath.RimRadius * (other.Size + demo.Size);
                Assert.GreaterOrEqual(gap, FigurePlatform.ClearMetres - 0.01f, "clear of " + other.Who);
                need = Mathf.Max(need, PlatformMath.RimRadius * (other.Size + demo.Size) + FigurePlatform.ClearMetres);
            }
            float moved = (demo.Pose.Position - (a + b) / 2f).magnitude;
            Assert.LessOrEqual(moved, Mathf.Max(0.01f, need) + 0.01f, "below where it stood, or just clear of another disc");

            RealSurfaces.Set(new List<RealSurfaces.Surface> { table }, RealSurfaces.ScanState.Ready, "test");
            g = NextRun();
            g.CheckCameras(Views(("Galaxy Note9", true)));
            g.Demonstrator.CheckKeptSurface();
            Assert.AreEqual(0.74f, g.Demonstrator.SurfaceHeight, 1e-3f, "on the table again");
        }

        [Test]
        public void KeptAfterAPhoneIsRenamedBetweenRuns()
        {
            FigurePlatforms.RememberAcrossRuns = true;
            FigurePlatforms.TestViews = Views(("Galaxy Note9", true), ("i phone 13 promax", true));
            var g = Run();
            var p = g.Demonstrator;
            Vector2 home = p.Home.Position;
            float floor = p.transform.position.y;
            Carry(p, home, floor + Top, home + new Vector2(-0.6f, -0.4f), floor + Top);
            Vector2 kept = p.Pose.Position;

            g = NextRun();
            g.CheckCameras(Views(("Bench phone", true), ("i phone 13 promax", true)));
            Assert.AreEqual(kept.x, g.Demonstrator.Pose.Position.x, 1e-3f, "a rename is not a move");
            g = NextRun();
            g.CheckCameras(Views(("Bench phone", false), ("i phone 13 promax", true)));
            Assert.AreEqual(kept.x, g.Demonstrator.Pose.Position.x, 1e-3f);
            g = NextRun();
            g.CheckCameras(Views(("Bench phone", true), ("i phone 13 promax", false)));
            Assert.AreEqual(home.x, g.Demonstrator.Pose.Position.x, 1e-3f);
        }
    }
}
