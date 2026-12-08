using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using L = XRE.GroupProject.TrainingRoomLayout;

namespace XRE.GroupProject.Tests
{
    // Carrying a figure's platform in the real room
    public class PlatformCarryTests
    {
        static readonly Vector3 Eye = new Vector3(0f, L.EyeHeight, 0f);
        const float Top = PlatformMath.RimHeight, TableY = 0.74f;

        static Ray RayTo(Vector3 target) => new Ray(Eye, (target - Eye).normalized);
        static Ray RayTo(Vector2 xz, float y) => RayTo(new Vector3(xz.x, y, xz.y));

        sealed class Scene : System.IDisposable
        {
            public GameObject Root;
            public FigurePlatforms Group;
            public readonly List<string> Placed = new List<string>();
            readonly System.Action<FigurePlatform, string> onPlaced;

            public Scene()
            {
                Root = new GameObject("GroupProject");
                Group = FigurePlatforms.Build(Root.transform, Figure("Learner", L.MirrorFigure), Figure("Ghost", L.MirrorFigure),
                                              Figure("Demonstrator", L.Demonstrator), null);
                onPlaced = (p, what) => Placed.Add(p.Who + " " + what + ".");
                FigurePlatform.Placed += onPlaced;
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
                FigurePlatform.Placed -= onPlaced;
                Object.DestroyImmediate(Root);
                FigurePlatforms.ForgetLayout();
                RealSurfaces.Reset();
            }
        }

        static RealSurfaces.Surface Table(Vector2 home, float floor, float height, out Vector2 a, out Vector2 b)
        {
            a = home + new Vector2(0.6f, -0.4f);
            b = a + new Vector2(1.2f, 0.8f);
            var corners = new[] { new Vector3(a.x, floor + height, a.y), new Vector3(b.x, floor + height, a.y),
                                  new Vector3(b.x, floor + height, b.y), new Vector3(a.x, floor + height, b.y) };
            var t = RealSurfaces.FromCorners(corners, "table", floor);
            Assert.IsNotNull(t);
            return t;
        }

        [Test]
        public void CarriedTenCentimetresUpItLandsInsideTheTablesEdge()
        {
            using (var s = new Scene())
            {
                var p = s.Group.Demonstrator;
                Vector2 home = p.Home.Position;
                float floor = p.transform.position.y;
                var table = Table(home, floor, TableY, out var a, out var b);
                RealSurfaces.Set(new List<RealSurfaces.Surface> { table }, RealSurfaces.ScanState.Ready, "test");
                RealSurfaces.FloorY = floor;
                RealSurfaces.Enabled = true;
                object hand = new object();
                Assert.IsTrue(p.Press(hand, RayTo(home, floor + Top)));
                Vector2 corner = b - new Vector2(0.02f, 0.02f);
                p.Drag(hand, RayTo(corner, floor + TableY));
                Assert.IsTrue(p.Carried);
                Assert.AreSame(table, RealSurfaces.Target);
                float r = PlatformMath.RimRadius * p.Size;
                Assert.AreEqual(b.x - r, RealSurfaces.LandingAt.x, 0.01f, "inside the edge");
                Assert.AreEqual((a.y + b.y) / 2f, RealSurfaces.LandingAt.z, 0.01f, "centred across the narrow side");
                Assert.AreEqual(floor + TableY, RealSurfaces.LandingAt.y, 1e-3f);
                Assert.AreEqual(floor + TableY + FigurePlatform.CarryLift, p.transform.position.y, 1e-3f, "carried 10 cm up");
                Assert.AreEqual(FigurePlatform.CarryLift, RealSurfaces.CarriedAt.y - RealSurfaces.LandingAt.y, 1e-3f, "the dotted line up to it");
                p.Release(hand);
                Assert.IsFalse(p.Carried);
                Assert.AreEqual(floor + TableY, p.transform.position.y, 1e-3f, "landed on the table");
                Assert.AreEqual(b.x - r, p.Pose.Position.x, 0.01f, "where the ring was");
                Assert.AreEqual("table", p.SurfaceLabel);
                Assert.AreSame(table, p.SurfaceUnder);
                Assert.AreEqual("On the table · 74 cm", p.NoteLine);
                Assert.AreEqual("", p.NoteTitle);
                CollectionAssert.AreEqual(new[] { "Demonstrator placed on the table." }, s.Placed);
                StringAssert.EndsWith(" 0.74 table", FigurePlatforms.RememberedLayout(p));
            }
        }

        [Test]
        public void WithNoRoomScanOnlyTheFloorIsOfferedWithTheSteps()
        {
            using (var s = new Scene())
            {
                var p = s.Group.Demonstrator;
                Vector2 home = p.Home.Position;
                float floor = p.transform.position.y;
                RealSurfaces.Set(new List<RealSurfaces.Surface>(), RealSurfaces.ScanState.NoScan, "room scan");
                RealSurfaces.Enabled = true;
                object hand = new object();
                Assert.IsTrue(p.Press(hand, RayTo(home, floor + Top)));
                Vector2 to = home + new Vector2(-0.6f, 0.3f);
                p.Drag(hand, RayTo(to, floor));
                Assert.IsTrue(p.Carried);
                Assert.IsNull(RealSurfaces.Target, "only the floor");
                Assert.AreEqual(floor + FigurePlatform.CarryLift, p.transform.position.y, 1e-3f);
                p.Release(hand);
                Assert.AreEqual(floor, p.transform.position.y, 1e-3f);
                Assert.AreEqual(RealSurfaces.OnlyFloorTitle, p.NoteTitle);
                Assert.AreEqual(RealSurfaces.NoScanSteps, p.NoteLine);
                CollectionAssert.AreEqual(new[] { "Demonstrator placed on the floor." }, s.Placed);
                RealSurfaces.Refused = true;
                Assert.IsTrue(p.Press(hand, RayTo(p.Pose.Position, floor + Top)));
                p.Drag(hand, RayTo(to + new Vector2(0.3f, 0f), floor));
                p.Release(hand);
                StringAssert.Contains("Allow spatial data", p.NoteLine);
            }
        }

        [Test]
        public void AKeptTableIsStoodOnAgainOnlyIfTheScanStillHasIt()
        {
            using (var s = new Scene())
            {
                var p = s.Group.Demonstrator;
                Vector2 home = p.Home.Position;
                float floor = p.transform.position.y;
                var table = Table(home, floor, TableY, out var a, out var b);
                RealSurfaces.FloorY = floor;
                RealSurfaces.Enabled = true;
                p.Pose = new PlatformPose((a + b) / 2f, p.Pose.Yaw, 1f);
                RealSurfaces.Set(new List<RealSurfaces.Surface> { table }, RealSurfaces.ScanState.Ready, "test");
                p.RestoreSurface(TableY, "table");
                p.CheckKeptSurface();
                Assert.AreEqual(TableY, p.SurfaceHeight, 1e-3f);
                Assert.AreSame(table, p.SurfaceUnder);
                Assert.AreEqual(0, s.Placed.Count);
                var lower = Table(home, floor, TableY - 0.08f, out _, out _);
                RealSurfaces.Set(new List<RealSurfaces.Surface> { lower }, RealSurfaces.ScanState.Ready, "test");
                p.RestoreSurface(TableY, "table");
                p.CheckKeptSurface();
                Assert.AreEqual(0f, p.SurfaceHeight, 1e-4f);
                Assert.AreEqual(floor, p.transform.position.y, 1e-3f);
                Assert.AreEqual("The table isn't where it was: back on the floor.", p.NoteLine);
                CollectionAssert.AreEqual(new[] { "Demonstrator back on the floor." }, s.Placed);
                RealSurfaces.SetState(RealSurfaces.ScanState.Loading);
                p.RestoreSurface(TableY, "table");
                p.CheckKeptSurface();
                Assert.AreEqual(TableY, p.SurfaceHeight, 1e-3f, "kept until the scan is known");
            }
        }

        [Test]
        public void TheLayoutKeepsTheSurfaceAndOldLayoutsStillLoad()
        {
            string text = PlatformMath.Save(new PlatformPose(1.2f, -0.5f, 30f, 0.5f), false) + PlatformMath.SaveSurface(0.742f, "table");
            Assert.IsTrue(PlatformMath.TryLoad(text, out var pose, out bool docked));
            Assert.AreEqual(1.2f, pose.Position.x, 1e-4f);
            Assert.AreEqual(0.5f, pose.Size, 1e-3f);
            Assert.IsFalse(docked);
            Assert.IsTrue(PlatformMath.TryLoadSurface(text, out float h, out string label));
            Assert.AreEqual(0.742f, h, 1e-4f);
            Assert.AreEqual("table", label);
            string floor = PlatformMath.Save(new PlatformPose(1.2f, -0.5f, 30f, 1f), false) + PlatformMath.SaveSurface(0f, "");
            Assert.IsFalse(PlatformMath.TryLoadSurface(floor, out _, out _), "on the floor nothing is added");
            Assert.IsFalse(PlatformMath.TryLoadSurface("1.2 -0.5 30 0 1", out _, out _), "an older layout");
            Assert.IsTrue(PlatformMath.TryLoad("1.2 -0.5 30 0 1", out _, out _));
        }

        [Test]
        public void InVRAPlatformMovesOnTheFloorAsBefore()
        {
            using (var s = new Scene())
            {
                var p = s.Group.Demonstrator;
                Vector2 home = p.Home.Position;
                float floor = p.transform.position.y;
                var table = Table(home, floor, TableY, out var a, out var b);
                RealSurfaces.Set(new List<RealSurfaces.Surface> { table }, RealSurfaces.ScanState.Ready, "test");
                RealSurfaces.Enabled = false;
                object hand = new object();
                Assert.IsTrue(p.Press(hand, RayTo(home, floor + Top)));
                Assert.IsFalse(RealSurfaces.Placing, "no surfaces in the virtual hall");
                p.Drag(hand, RayTo((a + b) / 2f, floor + Top));
                Assert.IsFalse(p.Carried, "no lift");
                Assert.AreEqual(floor, p.transform.position.y, 1e-3f);
                p.Release(hand);
                Assert.AreEqual(0f, p.SurfaceHeight, 1e-4f);
                Assert.AreEqual(0, s.Placed.Count);
                Assert.AreEqual(FigurePlatform.MoveHint, "Drag to move", "the VR hint unchanged");
            }
        }
    }
}
