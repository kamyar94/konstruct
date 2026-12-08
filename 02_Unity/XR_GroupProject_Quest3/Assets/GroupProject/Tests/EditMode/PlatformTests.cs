using System.Globalization;
using System.Threading;
using NUnit.Framework;
using UnityEngine;
using L = XRE.GroupProject.TrainingRoomLayout;

namespace XRE.GroupProject.Tests
{
    // The figure platforms
    public class PlatformTests
    {
        static readonly Vector3 Eye = new Vector3(0f, L.EyeHeight, 0f);
        const float Top = PlatformMath.RimHeight;

        static Ray RayTo(Vector3 target) => new Ray(Eye, (target - Eye).normalized);
        static Ray RayTo(Vector2 xz, float y = Top) => RayTo(new Vector3(xz.x, y, xz.y));

        [Test]
        public void RaysMeetTheFloorPlaneAndNeverTheSky()
        {
            Assert.IsTrue(PlatformMath.OnPlane(RayTo(new Vector3(0.55f, 0f, 3.2f)), 0f, out var xz, out float d));
            Assert.AreEqual(0.55f, xz.x, 1e-4f);
            Assert.AreEqual(3.2f, xz.y, 1e-4f);
            Assert.AreEqual(new Vector3(0.55f, -1.6f, 3.2f).magnitude, d, 1e-3f);
            Assert.IsFalse(PlatformMath.OnPlane(new Ray(Eye, Vector3.forward), 0f, out _, out _), "level with the floor: no point");
            Assert.IsFalse(PlatformMath.OnPlane(new Ray(Eye, new Vector3(0f, 0.3f, 1f)), 0f, out _, out _), "pointing up");
            Assert.IsFalse(PlatformMath.OnPlane(new Ray(Eye, new Vector3(0f, -0.01f, 1f).normalized), 0f, out _, out _),
                "near the horizon the point is too far away to take");
        }

        [Test]
        public void PartsByDistanceFromTheCentre()
        {
            Assert.AreEqual(PlatformPart.Disc, PlatformMath.PartAt(Vector2.zero, true, Vector2.zero));
            Assert.AreEqual(PlatformPart.Disc, PlatformMath.PartAt(new Vector2(0.41f, 0f), true, Vector2.zero));
            Assert.AreEqual(PlatformPart.Rim, PlatformMath.PartAt(new Vector2(0f, 0.46f), true, Vector2.zero));
            Assert.AreEqual(PlatformPart.Rim, PlatformMath.PartAt(new Vector2(0f, -0.53f), true, Vector2.zero), "just outside the rim still turns");
            Assert.AreEqual(PlatformPart.None, PlatformMath.PartAt(new Vector2(0.6f, 0f), true, Vector2.zero));
            Assert.AreEqual(PlatformPart.None, PlatformMath.PartAt(Vector2.zero, false, Vector2.zero), "a hidden disc takes nothing");
            Vector2 down = Vector2.down;
            Assert.AreEqual(PlatformPart.GuideTab, PlatformMath.PartAt(new Vector2(0f, -0.60f), false, down));
            Assert.AreEqual(PlatformPart.GuideTab, PlatformMath.PartAt(new Vector2(0.10f, -0.62f), false, down));
            Assert.AreEqual(PlatformPart.None, PlatformMath.PartAt(new Vector2(0.15f, -0.60f), false, down), "beside the tab");
            Assert.AreEqual(PlatformPart.None, PlatformMath.PartAt(new Vector2(0f, -0.70f), false, down), "past its end");
            Assert.AreEqual(PlatformPart.None, PlatformMath.PartAt(new Vector2(0f, 0.60f), false, down), "the other side");
            Vector2 tab = PlatformMath.TabCentre(Vector2.zero, down);
            Assert.AreEqual(PlatformPart.GuideTab, PlatformMath.PartAt(tab, false, down), "its centre is on it");
        }

        [Test]
        public void AMoveKeepsThePointThatWasTaken()
        {
            Vector2 centre = new Vector2(0.55f, 3.2f), taken = new Vector2(0.75f, 3.0f);
            Vector2 offset = centre - taken;
            Vector2 moved = PlatformMath.Moved(offset, taken + new Vector2(-0.5f, 0.25f));
            Assert.AreEqual(0.05f, moved.x, 1e-5f);
            Assert.AreEqual(3.45f, moved.y, 1e-5f);
        }

        [Test]
        public void ATurnFollowsThePointRoundTheCentre()
        {
            Vector2 c = new Vector2(1f, 2f);
            float yaw = PlatformMath.Turned(10f, c, c + new Vector2(0f, -0.46f), c + new Vector2(0.46f, 0f));
            Assert.AreEqual(-80f, yaw, 1e-3f);
            yaw = PlatformMath.Turned(10f, c, c + new Vector2(0f, -0.46f), c + new Vector2(-0.46f, 0f));
            Assert.AreEqual(100f, yaw, 1e-3f);
            float wrapped = PlatformMath.Turned(170f, Vector2.zero, PlatformMath.Direction(0f), PlatformMath.Direction(45f));
            Assert.AreEqual(-145f, wrapped, 1e-3f);
            Assert.AreEqual(PlatformMath.Turned(0f, c, c + new Vector2(0.4f, 0f), c + new Vector2(0f, 0.4f)),
                            PlatformMath.Turned(0f, c, c + new Vector2(2f, 0f), c + new Vector2(0f, 3f)), 1e-3f);
            Assert.AreEqual(30f, PlatformMath.Turned(30f, c, c, c + Vector2.one), 1e-6f, "a point on the centre turns nothing");
        }

        [Test]
        public void PlatformsStayInsideTheRoom()
        {
            var room = Rect.MinMaxRect(L.RoomLeft, L.RoomBack, L.RoomRight, L.RoomFront);
            Vector2 c = PlatformMath.Clamp(new Vector2(9f, -9f), room);
            Assert.AreEqual(L.RoomRight - PlatformMath.RimRadius, c.x, 1e-5f);
            Assert.AreEqual(L.RoomBack + PlatformMath.RimRadius, c.y, 1e-5f);
            Assert.AreEqual(new Vector2(0.55f, 3.2f), PlatformMath.Clamp(new Vector2(0.55f, 3.2f), room), "inside: unchanged");
            Vector2 tiny = PlatformMath.Clamp(new Vector2(5f, 5f), new Rect(0f, 0f, 0.5f, 0.5f));
            Assert.AreEqual(new Vector2(0.25f, 0.25f), tiny, "a floor smaller than a platform keeps it in its middle");
        }

        [Test]
        public void HomeSnapsAndAwayHasALimit()
        {
            var home = new PlatformPose(0.55f, 3.2f, 179f);
            var near = PlatformMath.SnapHome(new PlatformPose(0.58f, 3.18f, -178f), home);
            Assert.AreEqual(home.Position, near.Position);
            Assert.AreEqual(179f, near.Yaw, 1e-4f, "within 4 degrees across the wrap");
            var far = PlatformMath.SnapHome(new PlatformPose(0.65f, 3.2f, 160f), home);
            Assert.AreEqual(0.65f, far.Position.x, 1e-5f);
            Assert.AreEqual(160f, far.Yaw, 1e-4f);
            Assert.IsFalse(PlatformMath.Away(home, home));
            Assert.IsFalse(PlatformMath.Away(new PlatformPose(0.555f, 3.2f, 179.5f), home));
            Assert.IsTrue(PlatformMath.Away(new PlatformPose(0.57f, 3.2f, 179f), home));
            Assert.IsTrue(PlatformMath.Away(new PlatformPose(0.55f, 3.2f, -179f), home), "2 degrees across the wrap");
        }

        [Test]
        public void TheGuideDocksWhenDroppedOnYou()
        {
            Vector2 you = new Vector2(0.55f, 3.2f);
            Assert.IsTrue(PlatformMath.Docks(you + new Vector2(0.2f, -0.2f), you));
            Assert.IsFalse(PlatformMath.Docks(you + new Vector2(0.25f, -0.25f), you));
        }

        [Test]
        public void TheEaseTakesTheShortWayRound()
        {
            var a = new PlatformPose(0f, 0f, 170f);
            var b = new PlatformPose(1f, 2f, -170f);
            Assert.AreEqual(170f, PlatformMath.Ease(a, b, 0f).Yaw, 1e-3f);
            Assert.AreEqual(-170f, PlatformMath.Ease(a, b, 1f).Yaw, 1e-3f);
            var mid = PlatformMath.Ease(a, b, 0.5f);
            Assert.AreEqual(180f, Mathf.Abs(mid.Yaw), 1e-3f, "through 180, not through 0");
            Assert.AreEqual(new Vector2(0.5f, 1f), mid.Position);
        }

        [Test]
        public void ControlsAndTheTabStandWhereTheyCanBeSeen()
        {
            Vector2 viewer = Vector2.zero;
            Vector2 you = new Vector2(L.MirrorFigure.x, L.MirrorFigure.z), demo = new Vector2(L.Demonstrator.x, L.Demonstrator.z);
            Vector2 youControls = PlatformMath.FromFront(you, viewer, FigurePlatform.ControlAngle);
            Vector2 demoControls = PlatformMath.FromFront(demo, viewer, FigurePlatform.ControlAngle);
            Vector2 tab = PlatformMath.FromFront(you, viewer, FigurePlatform.TabAngle);
            Assert.AreEqual(1f, youControls.magnitude, 1e-4f);
            Assert.Greater(youControls.x, 0.5f, "to the right");
            Assert.Less(youControls.y, 0f, "and toward the viewer");
            Assert.Greater(demoControls.x, 0.5f, "the demonstrator's too, away from the tablet");
            Assert.Less(demoControls.y, 0f);
            Assert.Greater(tab.x, 0f);
            Assert.Less(tab.y, -0.8f, "the tab sticks out toward the viewer");
            Vector2 left = PlatformMath.FromFront(you, viewer, -30f);
            Assert.Less(left.x, 0f, "negative angles turn to the left");
            Vector2 demoFoot = demo + demoControls * FigurePlatform.PlateOut;
            Assert.Greater(PlatformMath.Heading(demoFoot), -20f, "the demonstrator's Reset is not behind the tablet");
            Vector2 tabAt = PlatformMath.TabCentre(you, tab);
            float xAtKinect = tabAt.x * L.KinectSpot.z / tabAt.y;
            Assert.Greater(Mathf.Abs(xAtKinect), 0.25f, "the line of sight to the tab passes beside the Kinect");
        }

        [Test]
        public void ControlsGoWhereNothingHidesThem()
        {
            Vector2 viewer = Vector2.zero, you = new Vector2(L.MirrorFigure.x, L.MirrorFigure.z), demo = new Vector2(L.Demonstrator.x, L.Demonstrator.z);
            float reach = FigurePlatform.PlateOut, a = FigurePlatform.ControlAngle;
            Assert.Greater(PlatformMath.ControlsSide(demo, viewer, a, reach, new[] { you }).x, 0.5f);
            Assert.Greater(PlatformMath.ControlsSide(you, viewer, a, reach, new[] { demo }).x, 0.5f);
            Vector2 guide = new Vector2(-0.05f, 3.85f);
            Vector2 side = PlatformMath.ControlsSide(guide, viewer, a, reach, new[] { you });
            Assert.Less(side.x, -0.5f, "to the left");
            Assert.IsTrue(PlatformMath.Clear(guide + side * reach, viewer, new[] { you }));
            Assert.IsFalse(PlatformMath.Clear(guide + PlatformMath.FromFront(guide, viewer, a) * reach, viewer, new[] { you }));
            Vector2 c = new Vector2(0f, 3f);
            var both = new[] { c + PlatformMath.FromFront(c, viewer, a) * 0.9f, c + PlatformMath.FromFront(c, viewer, -a) * 0.9f };
            Vector2 front = PlatformMath.ControlsSide(c, viewer, a, reach, both);
            Assert.AreEqual(0f, front.x, 1e-3f);
            Assert.Less(front.y, -0.99f);
            Assert.IsFalse(PlatformMath.Clear(you + new Vector2(0.3f, 0f), viewer, new[] { you }));
            Assert.IsFalse(PlatformMath.Clear(you * 1.3f, viewer, new[] { you }));
            Assert.IsTrue(PlatformMath.Clear(you + new Vector2(1.2f, 0f), viewer, new[] { you }));
        }

        // The platforms at their places on the stage
        [Test]
        public void ThePlatformsFitTheStage()
        {
            float r = PlatformMath.RimRadius;
            Vector2 you = new Vector2(L.MirrorFigure.x, L.MirrorFigure.z), demo = new Vector2(L.Demonstrator.x, L.Demonstrator.z);
            foreach (var c in new[] { you, demo })
            {
                Assert.GreaterOrEqual(c.x - r, L.Stage.xMin);
                Assert.LessOrEqual(c.x + r, L.Stage.xMax);
                Assert.GreaterOrEqual(c.y - r, L.Stage.yMin);
                Assert.LessOrEqual(c.y + r, L.Stage.yMax);
            }
            Assert.Greater(Vector2.Distance(you, demo), 2f * r + 0.2f, "20 cm or more between the two platforms");
            Vector2 viewer = Vector2.zero;
            Vector2 tabEnd = you + PlatformMath.FromFront(you, viewer, FigurePlatform.TabAngle) * (r + PlatformMath.TabLength);
            Assert.Greater(Vector2.Distance(tabEnd, demo), r + 0.15f, "the tab's end stays clear of the demonstrator's platform");
            Vector2 toStand = (viewer - demo).normalized;
            Vector2 carton = demo + toStand * L.DemoBoxAhead;
            Vector2 foot = demo + PlatformMath.FromFront(demo, viewer, FigurePlatform.ControlAngle) * FigurePlatform.PlateOut;
            Vector2 across = new Vector2(toStand.y, -toStand.x);
            float halfButton = FigurePlatform.ResetWidth / 2000f;
            float cartonHalf = new Vector2(L.DemoBoxSize.x, L.DemoBoxSize.z).magnitude / 2f;
            float gap = Mathf.Abs(Vector2.Dot(foot - carton, across)) - halfButton - cartonHalf;
            Assert.Greater(gap, 0.05f, "the Reset button stands clear of the carton");
        }

        [Test]
        public void ALayoutIsSavedInvariantly()
        {
            var culture = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
                string text = PlatformMath.Save(new PlatformPose(-1.25f, 3.5f, -42.5f), true);
                Assert.IsFalse(text.Contains(","), "no decimal commas: " + text);
                Assert.IsTrue(PlatformMath.TryLoad(text, out var pose, out bool docked));
                Assert.AreEqual(-1.25f, pose.Position.x, 1e-4f);
                Assert.AreEqual(3.5f, pose.Position.y, 1e-4f);
                Assert.AreEqual(-42.5f, pose.Yaw, 1e-2f);
                Assert.IsTrue(docked);
            }
            finally { Thread.CurrentThread.CurrentCulture = culture; }
            Assert.IsFalse(PlatformMath.TryLoad("", out _, out _));
            Assert.IsFalse(PlatformMath.TryLoad("1 2", out _, out _));
            Assert.IsFalse(PlatformMath.TryLoad("a b c", out _, out _));
            Assert.IsFalse(PlatformMath.TryLoad("NaN 1 2 0", out _, out _));
            Assert.IsTrue(PlatformMath.TryLoad("1 2 540", out var p, out bool d));
            Assert.AreEqual(180f, Mathf.Abs(p.Yaw), 1e-3f, "turns are wrapped");
            Assert.IsFalse(d);
        }

        // the platforms as built

        sealed class Scene : System.IDisposable
        {
            public GameObject Root;
            public SkeletonView Learner, Ghost, Demo;
            public FigurePlatforms Group;
            public FigurePlatform You, Guide, Demonstrator;

            public Scene()
            {
                Root = new GameObject("GroupProject");
                Learner = Figure("Learner", L.MirrorFigure);
                Ghost = Figure("Ghost", L.MirrorFigure);
                Demo = Figure("Demonstrator", L.Demonstrator);
                Group = FigurePlatforms.Build(Root.transform, Learner, Ghost, Demo, null);
                You = Group.You;
                Guide = Group.Guide;
                Demonstrator = Group.Demonstrator;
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
            }
        }

        [Test]
        public void BuildPutsEachFigureOnItsOwnPlatform()
        {
            using (var s = new Scene())
            {
                Assert.IsNotNull(s.Group);
                Assert.AreEqual("Figure Platforms", s.Group.name);
                Assert.AreEqual(s.Root.transform, s.Group.transform.parent);
                Assert.AreEqual(3, s.Group.Platforms.Count);
                Assert.AreEqual(s.You.transform, s.Learner.transform.parent);
                Assert.AreEqual(s.Guide.transform, s.Ghost.transform.parent);
                Assert.AreEqual(s.Demonstrator.transform, s.Demo.transform.parent);
                foreach (var (fig, at) in new[] { (s.Learner, L.MirrorFigure), (s.Ghost, L.MirrorFigure), (s.Demo, L.Demonstrator) })
                {
                    Assert.AreEqual(at.x, fig.transform.position.x, 1e-4f, fig.name);
                    Assert.AreEqual(at.z, fig.transform.position.z, 1e-4f, fig.name);
                    Assert.AreEqual(PlatformMath.Height, fig.transform.position.y - at.y, 1e-4f, fig.name + " on the disc's top");
                    Assert.AreEqual(0f, Mathf.DeltaAngle(L.YawFacingStand(at), fig.transform.eulerAngles.y), 0.01f, fig.name);
                }
                Assert.IsTrue(s.Guide.Docked);
                Assert.AreEqual(s.You.transform, s.Guide.transform.parent);
                Assert.IsFalse(s.Guide.Away);
                Assert.IsFalse(s.You.Away);
                Assert.IsFalse(s.Demonstrator.Away);
                Assert.AreEqual(0f, Mathf.DeltaAngle(L.YawFacingStand(L.Demonstrator), s.Demonstrator.Home.Yaw), 0.01f);
                Assert.AreSame(s.Group, FigurePlatforms.Build(s.Root.transform, s.Learner, s.Ghost, s.Demo, null), "a second build returns the first");
                Assert.AreSame(s.You, s.Group.PlatformOf(s.Learner));
                Assert.AreSame(s.Guide, s.Group.PlatformOf(s.Ghost));
                Assert.AreSame(s.Demonstrator, s.Group.PlatformOf(s.Demo));
                Assert.IsNull(s.Group.PlatformOf(null));
            }
        }

        // A drag on the disc moves the platform and its figure along the floor
        [Test]
        public void DragMovesTurnsAndResets()
        {
            using (var s = new Scene())
            {
                var p = s.Demonstrator;
                Vector2 home = p.Home.Position;
                object hand = new object();
                Assert.IsTrue(p.Hit(RayTo(home), out var part, out _));
                Assert.AreEqual(PlatformPart.Disc, part);
                Assert.IsTrue(p.Press(hand, RayTo(home + new Vector2(0.1f, 0f))));
                Assert.IsFalse(p.Press(new object(), RayTo(home)), "a second pointer cannot take a held platform");
                p.Drag(hand, RayTo(home + new Vector2(-0.4f, -0.3f)));
                p.Release(hand);
                Assert.AreEqual(home.x - 0.5f, p.Pose.Position.x, 1e-3f);
                Assert.AreEqual(home.y - 0.3f, p.Pose.Position.y, 1e-3f);
                Assert.IsTrue(p.Away);
                Assert.AreEqual(p.Pose.Position.x, s.Demo.transform.position.x, 1e-4f, "the figure goes with it");

                Vector2 c = p.Pose.Position;
                float before = p.Pose.Yaw;
                Vector2 front = c + PlatformMath.Direction(before + 180f) * 0.46f;
                Assert.IsTrue(p.Hit(RayTo(front), out part, out _));
                Assert.AreEqual(PlatformPart.Rim, part);
                p.Press(hand, RayTo(front));
                p.Drag(hand, RayTo(c + PlatformMath.Direction(before + 180f + 30f) * 0.46f));
                p.Release(hand);
                Assert.AreEqual(PlatformMath.Wrap(before + 30f), p.Pose.Yaw, 0.05f);
                Assert.AreEqual(c, p.Pose.Position, "turning does not move it");
                Assert.AreEqual(0f, Mathf.DeltaAngle(p.Pose.Yaw, s.Demo.transform.eulerAngles.y), 0.05f, "the figure turns with it");

                p.ResetToHome();
                Assert.IsFalse(p.Away);
                Assert.AreEqual(home, p.Pose.Position);

                // Dropped 3 cm from home and turned 2 degrees
                p.Press(hand, RayTo(home));
                p.Drag(hand, RayTo(home + new Vector2(0.03f, 0.02f)));
                Assert.IsTrue(p.Away);
                p.Release(hand);
                Assert.IsFalse(p.Away, "settled on its place");
            }
        }

        [Test]
        public void TwoPressesInARowPutItBack()
        {
            using (var s = new Scene())
            {
                var p = s.You;
                object hand = new object();
                Vector2 home = p.Home.Position;
                p.Press(hand, RayTo(home));
                p.Drag(hand, RayTo(home + new Vector2(0.6f, -0.4f)));
                p.Release(hand);
                Assert.IsTrue(p.Away);
                Vector2 now = p.Pose.Position;
                p.Press(hand, RayTo(now));
                p.Release(hand);
                Assert.IsTrue(p.Away, "one press that moves nothing changes nothing");
                p.Press(hand, RayTo(now));
                Assert.IsFalse(p.Away, "the second press puts it back");
                Assert.IsFalse(p.Dragging);
            }
        }

        [Test]
        public void TheGuideComesOffYouByItsTabAndBackOn()
        {
            using (var s = new Scene())
            {
                var guide = s.Guide;
                object hand = new object();
                Assert.IsTrue(guide.TabShown);
                Assert.IsFalse(guide.DiscShown);
                Assert.IsFalse(guide.Hit(RayTo(s.You.Home.Position), out _, out _), "the disc under the guide is the learner's");
                Vector2 tab = PlatformMath.TabCentre(s.You.Home.Position, guide.TabDirection);
                Assert.IsTrue(guide.Hit(RayTo(tab), out var part, out _));
                Assert.AreEqual(PlatformPart.GuideTab, part);
                var nearest = s.Group.Nearest(RayTo(tab), out part);
                Assert.AreSame(guide, nearest, "the tab wins over the rim it sticks out of");

                // Pulled 1.1 m to the left and toward the viewer
                Assert.IsTrue(guide.Press(hand, RayTo(tab)));
                Assert.IsTrue(guide.Docked, "a press alone takes nothing off");
                guide.Drag(hand, RayTo(tab + new Vector2(-0.5f, -0.2f)));
                Assert.IsFalse(guide.Docked);
                guide.Drag(hand, RayTo(tab + new Vector2(-1.1f, -0.2f)));
                Assert.IsFalse(guide.WouldDock);
                guide.Release(hand);
                Assert.IsFalse(guide.Docked);
                Assert.IsTrue(guide.Away);
                Assert.IsTrue(guide.DiscShown);
                Assert.AreEqual(s.Group.transform, guide.transform.parent);
                Assert.AreEqual(L.MirrorFigure.x, s.Learner.transform.position.x, 1e-4f, "the learner stays");
                Assert.Greater(Vector2.Distance(guide.Pose.Position, s.You.Pose.Position), 1f);

                float guideYaw = guide.Pose.Yaw;
                s.You.TurnBy(30f);
                Assert.AreEqual(guideYaw, guide.Pose.Yaw, 1e-3f);

                Vector2 g = guide.Pose.Position;
                guide.Press(hand, RayTo(g));
                guide.Drag(hand, RayTo(s.You.Pose.Position + new Vector2(0.15f, -0.1f)));
                Assert.IsTrue(guide.WouldDock);
                guide.Release(hand);
                Assert.IsTrue(guide.Docked);
                Assert.AreEqual(s.You.Pose.Yaw, guide.Pose.Yaw, 1e-3f);
                Assert.AreEqual(s.Learner.transform.position, s.Ghost.transform.position);

                guide.Press(hand, RayTo(PlatformMath.TabCentre(s.You.Pose.Position, guide.TabDirection)));
                guide.Drag(hand, RayTo(s.You.Pose.Position + new Vector2(-1f, -0.6f)));
                guide.Release(hand);
                Assert.IsFalse(guide.Docked);
                guide.ResetToHome();
                Assert.IsTrue(guide.Docked);
                s.Group.ResetPlatforms();
                Assert.IsFalse(s.You.Away);
                Assert.AreEqual(s.Learner.transform.position, s.Ghost.transform.position);
            }
        }

        [Test]
        public void MovesStayOnTheFloor()
        {
            using (var s = new Scene())
            {
                var p = s.You;
                object hand = new object();
                // Dragged past the hall's front right corner
                p.Press(hand, RayTo(p.Home.Position));
                p.Drag(hand, RayTo(new Vector2(L.RoomRight - 0.2f, L.RoomFront - 0.3f)));
                p.Release(hand);
                Assert.AreEqual(L.RoomRight - PlatformMath.RimRadius, p.Pose.Position.x, 1e-3f);
                Assert.AreEqual(L.RoomFront - PlatformMath.RimRadius, p.Pose.Position.y, 1e-3f);
                Vector2 at = p.Pose.Position;
                p.Press(hand, RayTo(at));
                p.Drag(hand, new Ray(Eye, Vector3.up));
                p.Release(hand);
                Assert.AreEqual(at, p.Pose.Position);
            }
        }

        [Test]
        public void TheLayoutIsKeptForTheRun()
        {
            using (var s = new Scene())
            {
                var p = s.Demonstrator;
                object hand = new object();
                p.Press(hand, RayTo(p.Home.Position));
                p.Drag(hand, RayTo(p.Home.Position + new Vector2(-0.4f, 0.2f)));
                p.Release(hand);
                Vector2 moved = p.Pose.Position;
                var key = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + "/" + p.name;
                Assert.IsTrue(PlatformMath.TryLoad(FigurePlatforms.RememberedLayout(p), out var pose, out _), "remembered for the run");
                Assert.AreEqual(moved.x, pose.Position.x, 1e-3f);
                Assert.AreEqual(moved.y, pose.Position.y, 1e-3f);
                Assert.IsFalse(PlayerPrefs.HasKey(FigurePlatforms.PrefsKey + key), "not kept between runs unless asked");
            }
        }

        [Test]
        public void ProductTextHasNoNotes()
        {
            foreach (var t in new[] { FigurePlatform.MoveHint, FigurePlatform.TurnHint, FigurePlatform.TabHint, FigurePlatform.DockHint, FigurePlatform.ResetLabel })
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(t));
                Assert.AreEqual(char.ToUpperInvariant(t[0]), t[0], "sentence case: " + t);
                Assert.IsFalse(t.Contains("!"), t);
                Assert.IsFalse(t.EndsWith("."), "a hint, not a sentence: " + t);
                Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(t, @"\b(key|press [A-Z]|TODO|test|debug|20\d\d)\b"), t);
                Assert.Less(t.Length * FigurePlatform.HintSize * 0.6f + 48f + FigurePlatform.HintPad, FigurePlatform.PlateWidth, "fits on one line: " + t);
            }
            Assert.GreaterOrEqual(FigurePlatform.HintSize / FigurePlatform.PlateDistance, 18f);
            Assert.GreaterOrEqual(FigurePlatform.ResetHeight / FigurePlatform.PlateDistance, 50f);
        }

        [Test]
        public void SizesStayInTheirRangeAndSnapToLifeSize()
        {
            Assert.AreEqual(0.2f, PlatformMath.ClampSize(0.05f), 1e-6f);
            Assert.AreEqual(2.4f, PlatformMath.ClampSize(9f), 1e-6f);
            Assert.AreEqual(1f, PlatformMath.ClampSize(float.NaN), 1e-6f);
            Assert.AreEqual(0.37f, 1.85f * PlatformMath.MinSize, 1e-4f);
            Assert.Less(1.85f * PlatformMath.MaxSize, 4.6f);
            Assert.AreEqual(1f, PlatformMath.SnapSize(1.04f), 1e-6f);
            Assert.AreEqual(1f, PlatformMath.SnapSize(0.96f), 1e-6f);
            Assert.AreEqual(1.06f, PlatformMath.SnapSize(1.06f), 1e-6f);
            Assert.AreEqual(0.9f, PlatformMath.SnapSize(0.9f), 1e-6f);
            Assert.AreEqual(1f, default(PlatformPose).Size, "a pose made without a size is life size");
            Assert.AreEqual(0.6f, new PlatformPose(1f, 2f, 3f).WithSize(0.6f).Size, 1e-6f);
        }

        [Test]
        public void TwoHandsStretchAndTwist()
        {
            Assert.AreEqual(1.5f, PlatformMath.Stretched(1f, 0.4f, 0.6f), 1e-5f, "hands half as far apart again: half as large again");
            Assert.AreEqual(0.5f, PlatformMath.Stretched(1f, 0.6f, 0.3f), 1e-5f);
            Assert.AreEqual(0.75f, PlatformMath.Stretched(0.5f, 0.4f, 0.6f), 1e-5f, "from the size when the second hand took hold");
            Assert.AreEqual(2.4f, PlatformMath.Stretched(2f, 0.2f, 1.2f), 1e-5f, "never beyond the largest");
            Assert.AreEqual(0.2f, PlatformMath.Stretched(1f, 1f, 0.05f), 1e-5f, "never below the smallest");
            Assert.AreEqual(0.8f, PlatformMath.Stretched(0.8f, 0.01f, 0.5f), 1e-5f, "hands that started together change nothing");
            Assert.AreEqual(40f, PlatformMath.Twisted(10f, PlatformMath.Direction(20f), PlatformMath.Direction(50f) * 0.7f), 1e-3f);
            Assert.AreEqual(-170f, PlatformMath.Twisted(170f, PlatformMath.Direction(0f), PlatformMath.Direction(20f)), 1e-3f, "wrapped");
            Assert.AreEqual(25f, PlatformMath.Twisted(25f, Vector2.zero, Vector2.one), 1e-6f);
        }

        [Test]
        public void TheSizeHandleGrowsByTheSameFactorForTheSameDrag()
        {
            Assert.AreEqual(0.5f * Mathf.Exp(1f), PlatformMath.Handled(0.5f, PlatformMath.HandleMetres), 1e-4f, "0.5 m up: e times");
            Assert.AreEqual(1f / Mathf.Exp(1f), PlatformMath.Handled(1f, -PlatformMath.HandleMetres), 1e-4f);
            Assert.AreEqual(PlatformMath.Handled(0.5f, 0.2f) / 0.5f, PlatformMath.Handled(1.2f, 0.2f) / 1.2f, 1e-4f, "at any size");
            Assert.AreEqual(2.4f, PlatformMath.Handled(1f, 3f), 1e-6f);
            Assert.AreEqual(0.2f, PlatformMath.Handled(1f, -3f), 1e-6f);
            Assert.AreEqual(1f, PlatformMath.Handled(1f, 0f), 1e-6f);
        }

        [Test]
        public void ASmallFigureStandsOnAPlinthThatGrowsSmoothly()
        {
            Assert.AreEqual(0f, PlatformMath.PlinthHeight(1f));
            Assert.AreEqual(0f, PlatformMath.PlinthHeight(2.4f));
            Assert.AreEqual(0f, PlatformMath.PlinthHeight(0.5f), 1e-6f);
            foreach (float size in new[] { 0.2f, 0.25f, 0.3f, 0.4f })
                Assert.AreEqual(PlatformMath.PlinthChest, PlatformMath.PlinthHeight(size) + PlatformMath.ChestShare * PlatformMath.FigureMetres * size,
                    1e-4f, "chest at 1.1 m at " + size);
            Assert.AreEqual(1.1f - 0.72f * 1.85f * 0.25f, PlatformMath.PlinthHeight(0.25f), 1e-4f);
            float last = PlatformMath.PlinthHeight(0.2f);
            for (int i = 1; i <= 400; i++)
            {
                float size = 0.2f + i * 0.001f, h = PlatformMath.PlinthHeight(size);
                Assert.LessOrEqual(Mathf.Abs(h - last), 0.01f, "continuous at " + size);
                Assert.LessOrEqual(h, last + 1e-5f, "never higher for a larger figure at " + size);
                last = h;
            }
        }

        [Test]
        public void TicksAtAQuarterHalfAndTwice()
        {
            Assert.AreEqual(0.25f, PlatformMath.TickCrossed(0.3f, 0.2f));
            Assert.AreEqual(0.5f, PlatformMath.TickCrossed(0.45f, 0.55f));
            Assert.AreEqual(2f, PlatformMath.TickCrossed(1.9f, 2f), "reaching counts");
            Assert.IsNaN(PlatformMath.TickCrossed(2f, 2.1f), "leaving does not tick again");
            Assert.IsNaN(PlatformMath.TickCrossed(0.9f, 1.1f), "life size snaps instead");
            Assert.IsNaN(PlatformMath.TickCrossed(0.7f, 0.7f));
        }

        [Test]
        public void SizeCountsForAwaySnapAndEase()
        {
            var home = new PlatformPose(0.5f, 3f, 180f);
            Assert.IsTrue(PlatformMath.Away(home.WithSize(1.2f), home), "another size is off its place");
            Assert.IsFalse(PlatformMath.Away(home.WithSize(1.005f), home));
            Assert.AreEqual(1f, PlatformMath.SnapHome(home.WithSize(1.04f), home).Size, 1e-6f);
            Assert.AreEqual(1.3f, PlatformMath.SnapHome(home.WithSize(1.3f), home).Size, 1e-6f);
            Assert.AreEqual(0.5f, PlatformMath.Ease(home.WithSize(0.25f), home, 0.5f).Size, 1e-4f, "halfway by factor: 0.25 to 1 passes 0.5");
            Assert.AreEqual(1f, PlatformMath.Ease(home.WithSize(0.25f), home, 1f).Size, 1e-5f);
        }

        [Test]
        public void TheLayoutKeepsTheSize()
        {
            string text = PlatformMath.Save(new PlatformPose(1f, 2f, 30f, 0.35f), false);
            Assert.IsTrue(PlatformMath.TryLoad(text, out var pose, out _));
            Assert.AreEqual(0.35f, pose.Size, 1e-3f);
            Assert.IsTrue(PlatformMath.TryLoad("1 2 30 0", out pose, out _));
            Assert.AreEqual(1f, pose.Size, "a layout kept before sizes reads as life size");
            Assert.IsTrue(PlatformMath.TryLoad("1 2 30 0 9", out pose, out _));
            Assert.AreEqual(PlatformMath.MaxSize, pose.Size, 1e-6f);
            Assert.IsTrue(PlatformMath.TryLoad("1 2 30 0 NaN", out pose, out _));
            Assert.AreEqual(1f, pose.Size);
        }

        // A platform's size
        [Test]
        public void PlatformsScaleWithTheirFigures()
        {
            using (var s = new Scene())
            {
                var p = s.Demonstrator;
                Vector2 home = p.Home.Position;
                p.SizeTo(PlatformMath.SmallSize);
                Assert.AreEqual(0.25f, p.Size, 1e-5f);
                Assert.AreEqual(0.25f, s.Demo.transform.lossyScale.y, 1e-4f, "the figure scales with it");
                Assert.AreEqual(home, p.Pose.Position, "about the disc's middle");
                Assert.AreEqual(PlatformMath.PlinthHeight(0.25f), p.PlinthLift, 1e-5f);
                Assert.AreEqual(L.Demonstrator.y + p.PlinthLift + PlatformMath.Height * 0.25f, s.Demo.transform.position.y, 1e-4f, "on the raised disc");
                Assert.IsTrue(p.Away, "a size off life size counts as away");
                float top = L.Demonstrator.y + p.PlinthLift + Top * 0.25f;
                Assert.IsTrue(p.Hit(RayTo(home, top), out var part, out _));
                Assert.AreEqual(PlatformPart.Disc, part);
                Vector2 rim = home + PlatformMath.Direction(p.Pose.Yaw + 180f) * (0.46f * 0.25f);
                Assert.IsTrue(p.Hit(RayTo(rim, top), out part, out _));
                Assert.AreEqual(PlatformPart.Rim, part, "the rim at the platform's size");
                Assert.IsFalse(p.Hit(RayTo(home + PlatformMath.Direction(p.Pose.Yaw + 180f) * 0.4f, top), out _, out _), "nothing beyond it");

                p.SizeTo(PlatformMath.LargeSize);
                Assert.AreEqual(2f, p.Size, 1e-5f);
                Assert.AreEqual(0f, p.PlinthLift, "a large figure keeps its disc on the floor");
                Assert.AreEqual(2f, s.Demo.transform.lossyScale.y, 1e-4f);
                int ticks = p.SizeTicks;
                p.SizeBy(0.5f);
                Assert.AreEqual(1f, p.Size, 1e-6f);
                Assert.Greater(p.SizeTicks, ticks);
                Assert.IsTrue(p.LastTickSnapped, "life size reached: the snap tick");

                object a = new object(), b = new object();
                float yaw = p.Pose.Yaw;
                Vector3 mid = p.transform.position + Vector3.up;
                Assert.IsFalse(p.BeginStretch(a, a, mid, mid), "one hand is not a stretch");
                Assert.IsTrue(p.BeginStretch(a, b, mid - Across(90f) * 0.2f, mid + Across(90f) * 0.2f));
                Assert.IsTrue(p.Stretching);
                p.Stretch(mid - Across(120f) * 0.3f, mid + Across(120f) * 0.3f);
                Assert.AreEqual(1.5f, p.Size, 1e-4f);
                Assert.AreEqual(PlatformMath.Wrap(yaw + 30f), p.Pose.Yaw, 0.05f);
                Assert.AreEqual(home, p.Pose.Position, "about the disc's middle");
                p.EndStretch();
                Assert.IsFalse(p.Stretching);
                Assert.AreEqual(1.5f, p.Size, 1e-4f, "kept when the hands let go");

                p.ResetToHome();
                Assert.AreEqual(1f, p.Size, 1e-6f);
                Assert.IsFalse(p.Away);
                Assert.AreEqual(1f, s.Demo.transform.lossyScale.y, 1e-5f);

                var you = s.You;
                var guide = s.Guide;
                you.SizeTo(1.6f);
                Assert.AreEqual(1.6f, s.Ghost.transform.lossyScale.y, 1e-4f, "the guide on You scales with it");
                Assert.AreEqual(s.Learner.transform.position, s.Ghost.transform.position);
                Vector2 youAt = you.Pose.Position;
                float youTop = L.MirrorFigure.y + Top * 1.6f;
                Vector2 tab = youAt + (PlatformMath.TabCentre(youAt, guide.TabDirection) - youAt) * 1.6f;
                Assert.IsTrue(guide.Hit(RayTo(tab, youTop), out part, out _));
                Assert.AreEqual(PlatformPart.GuideTab, part, "the tab at You's size");
                object hand = new object();
                Assert.IsTrue(guide.Press(hand, RayTo(tab, youTop)));
                guide.Drag(hand, RayTo(tab + new Vector2(-1.2f, -0.3f), youTop));
                guide.Release(hand);
                Assert.IsFalse(guide.Docked);
                Assert.AreEqual(1.6f, guide.Size, 1e-4f, "off You, the guide keeps the size it had");
                Assert.AreEqual(1.6f, s.Ghost.transform.lossyScale.y, 1e-4f);
                Assert.AreEqual(1f, s.Learner.transform.lossyScale.y / 1.6f, 1e-4f, "You keeps its own");

                s.Group.ResetPlatforms();
                Assert.IsTrue(guide.Docked);
                Assert.AreEqual(1f, you.Size, 1e-6f);
                Assert.AreEqual(1f, s.Ghost.transform.lossyScale.y, 1e-5f);
                Assert.IsFalse(you.Away);
            }
        }

        // Hidden by the trial's switches, a platform and its figure cannot be taken
        [Test]
        public void AHiddenPlatformCannotBeTaken()
        {
            using (var s = new Scene())
            {
                var p = s.You;
                Vector2 home = p.Home.Position;
                p.Shown = false;
                Assert.IsFalse(p.Shown);
                Assert.IsTrue(s.Learner.Hidden, "its figure hides with it");
                Assert.IsFalse(p.DiscShown);
                Assert.IsFalse(p.Hit(RayTo(home), out _, out _));
                Assert.IsFalse(p.Press(new object(), RayTo(home)));
                Assert.IsTrue(s.Guide.TabShown, "the guide on it keeps its own switch");
                s.Guide.Shown = false;
                Assert.IsFalse(s.Guide.TabShown);
                Assert.IsTrue(s.Ghost.Hidden);
                p.Shown = true;
                s.Guide.Shown = true;
                Assert.IsFalse(s.Learner.Hidden);
                Assert.IsTrue(p.Hit(RayTo(home), out _, out _));
                Assert.IsTrue(s.Guide.TabShown);
            }
        }

        [Test]
        public void SizeTextIsProductText()
        {
            Assert.AreEqual(FigurePlatform.LifeSizeLabel, FigurePlatform.SizeText(1f));
            Assert.AreEqual("0.25 times", FigurePlatform.SizeText(0.25f));
            Assert.AreEqual("1.6 times", FigurePlatform.SizeText(1.6f));
            foreach (var t in new[] { FigurePlatform.SizeHandleHint, FigurePlatform.SmallLabel, FigurePlatform.LifeSizeLabel, FigurePlatform.LargeLabel })
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(t));
                Assert.AreEqual(char.ToUpperInvariant(t[0]), t[0], "sentence case: " + t);
                Assert.IsFalse(t.EndsWith("."), t);
                Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(t, @"\b(key|TODO|test|debug|20\d\d)\b"), t);
            }
            Assert.Less(FigurePlatform.SizeHandleHint.Length * FigurePlatform.HintSize * 0.6f + 48f + FigurePlatform.HintPad, FigurePlatform.PlateWidth);
            float row = 0f;
            foreach (float w in FigurePlatform.PresetWidths) row += w;
            row += FigurePlatform.PresetGap * (FigurePlatform.PresetWidths.Length - 1);
            Assert.LessOrEqual(row, FigurePlatform.PlateWidth);
            Assert.GreaterOrEqual(FigurePlatform.PresetTop, FigurePlatform.HintHeight);
            Assert.LessOrEqual(FigurePlatform.PresetTop + FigurePlatform.PresetHeight, FigurePlatform.PlateHeight - FigurePlatform.ResetHeight);
            Assert.GreaterOrEqual(FigurePlatform.PresetSize / FigurePlatform.PlateDistance, 18f, "letters at least 18 dmm");
        }

        // A direction along the floor of the platforms' frame, as a vector in the room
        static Vector3 Across(float heading)
        {
            Vector2 d = PlatformMath.Direction(heading);
            return new Vector3(d.x, 0f, d.y);
        }
    }
}
