using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace XRE.GroupProject.Quest3.Tests
{
    // The setup menu in the headset worked by simulated hands, frame by frame as in the headset
    public class HandsOnTheMenuTests
    {
        readonly List<Object> made = new List<Object>();
        readonly Dictionary<(bool, XRHandJointID), Vector3> joints = new Dictionary<(bool, XRHandJointID), Vector3>();
        readonly List<(int id, Vector2 uv, bool pressed)> points = new List<(int, Vector2, bool)>();
        HeadsetMenuPanel menu;
        Camera cam;
        const float Frame72 = 1f / 72f;

        T Keep<T>(T o) where T : Object { made.Add(o); return o; }

        [SetUp]
        public void SetUp()
        {
            joints.Clear();
            points.Clear();
            QuestHands.Simulated = (left, joint) => joints.TryGetValue((left, joint), out var p) ? p : (Vector3?)null;
            Keep(new GameObject("Hands")).AddComponent<QuestHands>().MakeCurrent();
            HeadsetMenuPanel.SimulatedFrameSeconds = () => Frame72;
            cam = Keep(new GameObject("Head")).AddComponent<Camera>();
            cam.transform.position = new Vector3(0f, 1.6f, 0f);           // looking along +z
            menu = Keep(new GameObject("Rig")).AddComponent<HeadsetMenuPanel>();
            menu.Setup(cam, Keep(new GameObject("Quest Room")).transform, null, null);
            var picture = Keep(new Texture2D(1600, 1000));
            HeadsetMenuPanel.Picture = () => picture;
            HeadsetMenuPanel.Wanted = () => true;
            HeadsetMenuPanel.Point = (id, uv, pressed, scroll) => { points.Add((id, uv, pressed)); return true; };
            menu.Refresh();
            Assert.IsTrue(menu.Up);
        }

        [TearDown]
        public void TearDown()
        {
            QuestHands.Simulated = null;
            HeadsetMenuPanel.SimulatedHeadTracked = null;
            HeadsetMenuPanel.SimulatedFrameSeconds = null;
            HeadsetMenuPanel.SimulatedPressing = null;
            HeadsetMenuPanel.SimulatedRingFill = null;
            HeadsetMenuPanel.SimulatedOriginMoves = null;
            QuestRecentre.SimulatedFocused = QuestRecentre.SimulatedLinked = null;
            QuestRecentre.SimulatedRecentre = null;
            QuestRecentre.SimulatedMetaRecentres = null;
            QuestRecentre.SimulatedOriginMoves = null;
            HeadsetMenuPanel.ControlAt = null;
            HeadsetMenuPanel.Picture = null;
            HeadsetMenuPanel.Wanted = null;
            HeadsetMenuPanel.Point = null;
            foreach (var o in made) if (o != null) Object.DestroyImmediate(o);
            made.Clear();
        }

        void Hand(bool left, Vector3 knuckle, Vector3 tip, float pinchGap, Vector3? thumbSide = null)
        {
            joints[(left, XRHandJointID.Wrist)] = knuckle - (tip - knuckle).normalized * 0.09f;
            joints[(left, XRHandJointID.Palm)] = knuckle - (tip - knuckle).normalized * 0.04f;
            joints[(left, XRHandJointID.IndexProximal)] = knuckle;
            joints[(left, XRHandJointID.IndexTip)] = tip;
            joints[(left, XRHandJointID.ThumbTip)] = tip + (thumbSide ?? Vector3.down) * pinchGap;
        }

        // A hand pointing at a target with the hand's pointer
        (Vector3 knuckle, Vector3 tip, Vector3 dir) AimHand(bool left, Vector3 target, float pinchGap, float knuckleFromShoulder = 0.42f)
        {
            Vector3 s = HandGestures.Shoulder(cam.transform.position, cam.transform.forward, left);
            Vector3 d = (target - s).normalized;
            Vector3 knuckle = s + d * knuckleFromShoulder, tip = knuckle + d * 0.07f;
            Hand(left, knuckle, tip, pinchGap, Vector3.left);
            return (knuckle, tip, d);
        }

        // Where a hand's pointer is at a reach, for its knuckle and fingertip
        Vector3 PointerAt(bool left, Vector3 knuckle, Vector3 tip, float reach)
        {
            HandGestures.ShoulderRay(HandGestures.Shoulder(cam.transform.position, cam.transform.forward, left), knuckle, tip, out Vector3 from, out Vector3 dir);
            return from + dir * reach;
        }

        static Vector3 OnMenu(float u, float v, float z) => new Vector3((u - 0.5f) * 1.2f, 1.6f + (v - 0.5f) * 0.75f, z);

        List<(int id, Vector2 uv, bool pressed)> Frame()
        {
            points.Clear();
            menu.Refresh();
            return new List<(int, Vector2, bool)>(points);
        }

        [Test]
        public void PointingWithOneHandAndPinchingWithTheOtherPressesWhereItPoints()
        {
            // The right hand's pointer is on from about half a metre
            AimHand(false, OnMenu(0.3f, 0.6f, 1f), 0.05f);
            Hand(true, new Vector3(-0.4f, 1.05f, 0.3f), new Vector3(-0.4f, 1.0f, 0.3f), 0.06f);
            var f = Frame();
            var right = f.FindLast(p => p.id == HeadsetMenuPanel.RightPinch);
            Assert.IsFalse(right.pressed, "pointing alone does not press");
            Assert.That(right.uv.x, Is.EqualTo(0.3f).Within(0.01f));
            Assert.That(right.uv.y, Is.EqualTo(0.6f).Within(0.01f));
            Assert.IsTrue(menu.Hands[0].Pointing, "the right hand is pointing");

            Hand(true, new Vector3(-0.4f, 1.05f, 0.3f), new Vector3(-0.4f, 1.0f, 0.3f), 0.01f);      // the left hand pinches
            f = Frame();
            right = f.FindLast(p => p.id == HeadsetMenuPanel.RightPinch);
            Assert.IsTrue(right.pressed, "the left hand's pinch presses where the right hand points");
            Assert.That(right.uv.x, Is.EqualTo(0.3f).Within(0.01f));
            Assert.IsTrue(menu.Hands[1].OtherClick, "logged as the other hand's click");

            Hand(true, new Vector3(-0.4f, 1.05f, 0.3f), new Vector3(-0.4f, 1.0f, 0.3f), 0.06f);      // and lets go
            f = Frame();
            Assert.IsFalse(f.FindLast(p => p.id == HeadsetMenuPanel.RightPinch).pressed);
        }

        [Test]
        public void PinchingTheMenusEdgeByHandCarriesIt()
        {
            Vector3 start = menu.Panel.position;
            Vector3 at = OnMenu(1.02f, 0.5f, 0.97f);
            Hand(false, at + new Vector3(-0.06f, 0f, -0.03f), at, 0.06f);
            Frame();
            Hand(false, at + new Vector3(-0.06f, 0f, -0.03f), at, 0.008f);
            Frame();
            Assert.IsTrue(menu.Hands[0].EdgeGrab, "picked up by its edge");
            Vector3 moved = at + new Vector3(0.2f, 0.1f, 0f);
            Hand(false, moved + new Vector3(-0.06f, 0f, -0.03f), moved, 0.008f);
            Frame();
            Assert.Less(Vector3.Distance(menu.GrabbedPoint, moved + Vector3.down * 0.004f), 0.005f, "the point picked up followed the hand");
            Assert.Less(Vector3.Distance(menu.Panel.position, start + new Vector3(0.2f, 0.1f, 0f)), 0.15f, "and the menu with it");
            // Let go
            Hand(false, moved + new Vector3(-0.06f, 0f, -0.03f), moved, 0.06f);
            Frame();
            Vector3 left = menu.Panel.position;
            Hand(false, moved + new Vector3(0.1f, 0f, 0f), moved + new Vector3(0.16f, 0f, 0f), 0.06f);
            Frame();
            Assert.Less(Vector3.Distance(menu.Panel.position, left), 0.001f, "let go: the menu stays put");
        }

        [Test]
        public void AFingertipPressGoesThroughTheMenuAndClicksOnTheWayBack()
        {
            Vector3 Tip(float depth) => OnMenu(0.2f, 0.4f, 1f - depth);
            var presses = new List<bool>();
            foreach (float depth in new[] { 0.05f, 0.02f, 0.004f, -0.04f, -0.07f, 0.01f, 0.03f })
            {
                Hand(false, Tip(depth) + new Vector3(0f, -0.02f, -0.06f), Tip(depth), 0.05f, Vector3.left);
                var f = Frame();
                var poke = f.FindAll(p => p.id == HeadsetMenuPanel.RightPoke);
                presses.Add(poke.Count > 0 && poke[poke.Count - 1].pressed);
            }
            CollectionAssert.AreEqual(new[] { false, false, true, true, true, true, false }, presses,
                "near, nearer, touch, through, further through, back, out: pressed from the touch until the finger is out");
        }

        // The menu turned away from the wearer
        void PickUpByHandAt(Vector2 edge, float turnDegrees)
        {
            var root = menu.Panel.parent;
            menu.Recall();
            root.rotation = Quaternion.Euler(0f, turnDegrees, 0f) * root.rotation;
            Vector2 half = new Vector2(menu.Panel.localScale.x, menu.Panel.localScale.y) * 0.5f + Vector2.one * 0.02f;
            Vector3 at = root.TransformPoint(new Vector3((edge.x - 0.5f) * 2f * half.x, (edge.y - 0.5f) * 2f * half.y, -0.03f));
            Vector3 knuckle = root.rotation * new Vector3(-0.06f, 0f, -0.03f);
            Hand(false, at + knuckle, at, 0.06f);
            Frame();
            Hand(false, at + knuckle, at, 0.008f);
            Frame();
            Vector3 pinch = at + Vector3.down * 0.004f;
            Assert.IsTrue(menu.Carrying && menu.Hands[0].EdgeGrab, $"picked up at ({edge.x}, {edge.y})");
            Assert.Less(Vector3.Distance(menu.GrabbedPoint, pinch), 0.005f, $"({edge.x}, {edge.y}): the point stays under the fingers as it is picked up");
            for (int i = 1; i <= 6; i++)
            {
                Vector3 moved = at + new Vector3(0.04f, 0.02f, -0.025f) * i;
                Hand(false, moved + knuckle, moved, 0.008f);
                Frame();
                Assert.Less(Vector3.Distance(menu.GrabbedPoint, moved + Vector3.down * 0.004f), 0.005f, $"({edge.x}, {edge.y}): still under the fingers, step {i}");
            }
            Vector3 held = menu.GrabbedPoint;
            menu.HoldAt(held, 10f);
            Assert.Less(Vector3.Distance(menu.GrabbedPoint, held), 0.001f);
            Vector3 toHead = Vector3.ProjectOnPlane(menu.Panel.position - cam.transform.position, Vector3.up).normalized;
            Assert.Less(Vector3.Angle(Vector3.ProjectOnPlane(root.forward, Vector3.up), toHead), 1f, "and faces the wearer");
            Hand(false, at + knuckle, at, 0.06f);
            Frame();
            Assert.IsFalse(menu.Carrying, "let go");
        }

        [Test]
        public void PickedUpByAnyEdgeOfATurnedMenuThePointStaysUnderTheFingers()
        {
            PickUpByHandAt(new Vector2(1f, 1f), 35f);      // the top right corner
            PickUpByHandAt(new Vector2(0.8f, 1f), -30f);   // the top edge, off its middle
            PickUpByHandAt(new Vector2(0f, 0.5f), 35f);    // the left side
            PickUpByHandAt(new Vector2(1f, 0.3f), -35f);   // the right side
            PickUpByHandAt(new Vector2(0.3f, 0f), 25f);    // the lower edge, off its middle
        }

        [Test]
        public void PickedUpWithTheRayItsPointStaysOnTheRay()
        {
            Vector3 target = menu.BarZone.TransformPoint(new Vector3(-0.4f, 0f, 0f));
            var (knuckle, tip, _) = AimHand(false, target, 0.06f);
            Frame();
            AimHand(false, target, 0.008f);
            Frame();
            Assert.IsTrue(menu.Carrying, "the ray on the bar and a pinch pick it up");
            Assert.Less(Vector3.Distance(menu.GrabbedPoint, target), 0.02f, "picked up where the ray lands");
            float reach = Vector3.Distance(tip, target);
            Vector3 shift = new Vector3(0.1f, 0.05f, 0f);
            Hand(false, knuckle + shift, tip + shift, 0.008f, Vector3.left);
            Frame();
            Vector3 expected = PointerAt(false, knuckle + shift, tip + shift, reach);
            Assert.Less(Vector3.Distance(menu.GrabbedPoint, expected), 0.02f, "the point went with the pointer");
            Assert.Greater(Vector3.Distance(menu.GrabbedPoint, target), 0.1f, "and the menu with it");
            var aim = AimHand(false, expected + Vector3.up * 0.15f, 0.008f);
            Frame();
            Assert.Less(Vector3.Distance(menu.GrabbedPoint, aim.tip + aim.dir * reach), 0.02f, "the point stays on the pointer");
        }

        // The menu turned away from the wearer, picked up with the ray at an edge point
        void PickUpWithTheRayAt(Vector2 edge, float turnDegrees)
        {
            var root = menu.Panel.parent;
            menu.Recall();
            root.rotation = Quaternion.Euler(0f, turnDegrees, 0f) * root.rotation;
            var picture = menu.Panel;
            Vector2 half = new Vector2(picture.localScale.x, picture.localScale.y) * 0.5f + Vector2.one * 0.03f;
            Vector3 target = picture.position + picture.right * ((edge.x - 0.5f) * 2f * half.x) + picture.up * ((edge.y - 0.5f) * 2f * half.y);
            string where = $"({edge.x}, {edge.y}), turned {turnDegrees}";
            var (knuckle, tip, _) = AimHand(false, target, 0.06f);
            Frame();
            AimHand(false, target, 0.008f);
            Frame();
            Assert.IsTrue(menu.Carrying, where + ": the ray on the edge and a pinch pick it up");
            Assert.Less(Vector3.Distance(menu.GrabbedPoint, target), 0.02f, where + ": picked up where the ray lands");
            float reach = Vector3.Distance(tip, target);
            Vector3 shift = new Vector3(-0.08f, 0.06f, 0.03f);
            for (int i = 1; i <= 4; i++)
            {
                Vector3 s = shift * (i / 4f);
                Hand(false, knuckle + s, tip + s, 0.008f, Vector3.left);
                Frame();
            }
            Vector3 expected = PointerAt(false, knuckle + shift, tip + shift, reach);
            Assert.Less(Vector3.Distance(menu.GrabbedPoint, expected), 0.02f, where + ": the point went with the pointer");
            var aim = AimHand(false, expected + Vector3.down * 0.12f, 0.008f);
            Frame();
            Assert.Less(Vector3.Distance(menu.GrabbedPoint, aim.tip + aim.dir * reach), 0.02f, where + ": the point stays on the pointer, at the same reach");
            AimHand(false, expected + Vector3.down * 0.12f, 0.06f);
            Frame();
            Assert.IsFalse(menu.Carrying, where + ": let go");
        }

        [Test]
        public void PickedUpWithTheRayAtAnyEdgeItsPointStaysOnTheRay()
        {
            PickUpWithTheRayAt(new Vector2(0.5f, 1f), 0f);       // the top edge
            PickUpWithTheRayAt(new Vector2(1f, 1f), 30f);        // the top right corner, turned
            PickUpWithTheRayAt(new Vector2(0f, 0.6f), -30f);
            PickUpWithTheRayAt(new Vector2(1f, 0.4f), 25f);      // the right side
            PickUpWithTheRayAt(new Vector2(0.7f, 0f), -20f);     // the lower edge, off its middle
        }

        [Test]
        public void AHandRaysNearMissTakesTheControlBesideIt()
        {
            HeadsetMenuPanel.ControlAt = uv => uv.x >= 0.5f && uv.x <= 0.6f && uv.y >= 0.5f && uv.y <= 0.55f;
            Vector2 missed = new Vector2(0.5f - 0.006f / 1.2f, 0.525f);                  // 6 mm left of it
            Vector2 snapped = menu.SnapToControl(missed, 1f);
            Assert.IsTrue(HeadsetMenuPanel.ControlAt(snapped), "a near miss takes the control beside it");
            Assert.Less((snapped - missed).magnitude * 1.2f, Mathf.Tan(HeadsetMenuPanel.SnapDegrees * Mathf.Deg2Rad) + 1e-4f, "from within 0.8 degrees, 1 m away");
            Assert.That(snapped.x, Is.EqualTo(0.5f + PointerLook.CursorRadius(1f) / 1.2f).Within(0.002f), "in from its near edge by the ring's radius, so the whole ring is on it");
            Assert.That(snapped.y, Is.EqualTo(0.525f).Within(0.002f));
            Assert.AreEqual(new Vector2(0.45f, 0.525f), menu.SnapToControl(new Vector2(0.45f, 0.525f), 1f), "6 cm away: no snap");
            Assert.AreEqual(new Vector2(0.55f, 0.52f), menu.SnapToControl(new Vector2(0.55f, 0.52f), 1f), "on it: as it is");

            AimHand(false, OnMenu(0.5f - 0.008f / 1.2f, 0.525f, 1f), 0.05f);
            Hand(true, new Vector3(-0.4f, 1.05f, 0.3f), new Vector3(-0.4f, 1.0f, 0.3f), 0.06f);
            Frame();
            Hand(true, new Vector3(-0.4f, 1.05f, 0.3f), new Vector3(-0.4f, 1.0f, 0.3f), 0.01f);
            var right = Frame().FindLast(p => p.id == HeadsetMenuPanel.RightPinch);
            Assert.IsTrue(right.pressed, "pressed");
            Assert.IsTrue(HeadsetMenuPanel.ControlAt(right.uv), "on the control, not beside it");
        }

        [Test]
        public void ThePointingHandsCursorLocksAsTheOtherHandStartsClosing()
        {
            Vector3 target = OnMenu(0.3f, 0.6f, 1f);
            var (knuckle, tip, _) = AimHand(false, target, 0.05f);
            Hand(true, new Vector3(-0.4f, 1.05f, 0.3f), new Vector3(-0.4f, 1.0f, 0.3f), 0.06f);
            for (int i = 0; i < 20; i++) Frame();
            var look = menu.Look(HeadsetMenuPanel.RightPinch);
            Assert.IsTrue(look.CursorShown, "the cursor where the right hand points");
            Assert.Less(Vector3.Distance(look.CursorAt, target), 0.005f);
            Assert.IsFalse(look.Cyan);
            Assert.IsFalse(menu.Look(HeadsetMenuPanel.LeftPinch).CursorShown, "the left hand points at nothing");

            // The left hand starts closing
            Hand(true, new Vector3(-0.4f, 1.05f, 0.3f), new Vector3(-0.4f, 1.0f, 0.3f), 0.035f);
            Frame();
            Assert.IsTrue(look.Cyan, "locked as the other hand starts closing");
            Assert.Less(look.RingRadius, PointerLook.CursorRadius(Vector3.Distance(cam.transform.position, target)), "shrinking with the pinch");
            Vector3 locked = look.CursorAt;

            Vector3 drift = new Vector3(0.03f, -0.01f, 0f);
            for (int i = 0; i < 10; i++)
            {
                Hand(false, knuckle + drift, tip + drift, 0.05f, Vector3.left);
                Frame();
            }
            Assert.IsTrue(look.Cyan);
            Assert.Less(Vector3.Distance(look.CursorAt, locked), 0.002f, "the cursor stays at the lock point");
            Assert.Less(Vector3.Distance(look.RayFrom, tip + drift), 0.01f, "the ray starts at the fingertip as it is now");
            Assert.Less(Vector3.Distance(look.RayTo, locked), 0.005f, "and runs to the locked point");

            // The left hand completes the pinch
            Hand(true, new Vector3(-0.4f, 1.05f, 0.3f), new Vector3(-0.4f, 1.0f, 0.3f), 0.01f);
            var right = Frame().FindLast(p => p.id == HeadsetMenuPanel.RightPinch);
            Assert.IsTrue(right.pressed);
            Assert.That(right.uv.x, Is.EqualTo(0.3f).Within(0.01f));
            Assert.That(right.uv.y, Is.EqualTo(0.6f).Within(0.01f));
            Assert.IsTrue(look.Pulsing, "the click's pulse");

            Hand(true, new Vector3(-0.4f, 1.05f, 0.3f), new Vector3(-0.4f, 1.0f, 0.3f), 0.06f);
            for (int i = 0; i < 3; i++) Frame();
            Assert.IsFalse(look.Cyan, "opened: back to white");
        }

        [Test]
        public void TheQuestsOwnRecentreBringsTheMenuInFront()
        {
            int moves = 0;
            HeadsetMenuPanel.SimulatedHeadTracked = () => true;
            HeadsetMenuPanel.SimulatedOriginMoves = () => moves;
            menu.Refresh();
            var root = menu.Panel.parent;
            root.position += new Vector3(0.6f, -0.2f, 0.3f);                              // the wearer put it aside
            for (int i = 1; i <= 30; i++)                                                // and turned away, slowly
            {
                cam.transform.rotation = Quaternion.Euler(0f, -60f * i / 30f, 0f);
                menu.Refresh();
            }
            Vector3 Ahead() => cam.transform.position + Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized * HeadsetMenuPanel.Distance;
            Assert.Greater(Vector3.Distance(menu.Panel.position, Ahead()), 0.5f, "it stayed where it was put");
            moves = 1;                                                                   // holding the Meta button
            menu.Refresh();
            Assert.Less(Vector3.Distance(menu.Panel.position, Ahead()), 0.01f, "the recentre brings it in front of the wearer");
        }

        [Test]
        public void HoldingTheMetaButtonTurnsTheRoomAndBringsTheMenuInFront()
        {
            HeadsetMenuPanel.SimulatedHeadTracked = () => true;
            HeadsetMenuPanel.SimulatedOriginMoves = () => 0;
            int? count = 7;                                                              // the count Meta's plugin starts with
            int turned = 0;
            QuestRecentre.SimulatedFocused = () => true;
            QuestRecentre.SimulatedLinked = () => false;
            QuestRecentre.SimulatedOriginMoves = () => 0;
            QuestRecentre.SimulatedMetaRecentres = () => count;
            QuestRecentre.SimulatedRecentre = () => turned++;
            var recentre = Keep(new GameObject("Quest recentre")).AddComponent<QuestRecentre>();
            menu.Refresh();
            recentre.Tick(0f);
            var root = menu.Panel.parent;
            root.position += new Vector3(0.6f, -0.2f, 0.3f);                              // the wearer put it aside
            for (int i = 1; i <= 30; i++)                                                // and turned away, slowly
            {
                cam.transform.rotation = Quaternion.Euler(0f, -60f * i / 30f, 0f);
                menu.Refresh();
                recentre.Tick(i / 30f);
            }
            Vector3 Ahead() => cam.transform.position + Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized * HeadsetMenuPanel.Distance;
            Assert.AreEqual(0, turned, "Meta's count from before is no recentre");
            Assert.Greater(Vector3.Distance(menu.Panel.position, Ahead()), 0.5f, "it stayed where it was put");

            count = 8;                                                                   // holding the Meta button
            recentre.Tick(2f);
            Assert.AreEqual(1, turned, "the training is turned to face the wearer (RoomAligner.RecentreOnUser)");
            Assert.AreEqual(1, recentre.MetaRecentres);
            Assert.AreEqual(QuestRecentre.MetaRecentreWhy, recentre.LastReason);
            Assert.Less(Vector3.Distance(menu.Panel.position, Ahead()), 0.01f, "and the menu comes in front of the wearer");
            menu.Refresh();
            Assert.Less(Vector3.Distance(menu.Panel.position, Ahead()), 0.01f, "where it stays");
        }

        [Test]
        public void OpenedBeforeTheHeadsetWasTrackedItComesInFrontWhenTrackingStarts()
        {
            bool tracked = false;
            HeadsetMenuPanel.SimulatedHeadTracked = () => tracked;
            HeadsetMenuPanel.Wanted = () => false;
            menu.Refresh();
            cam.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            HeadsetMenuPanel.Wanted = () => true;
            menu.Refresh();
            Assert.That(menu.Panel.position.y, Is.EqualTo(0f).Within(0.01f), "placed in front of a head still on the floor");
            // The headset's pose arrives
            cam.transform.SetPositionAndRotation(new Vector3(1.5f, 1.65f, -0.8f), Quaternion.Euler(0f, -60f, 0f));
            menu.Refresh();
            Assert.That(menu.Panel.position.y, Is.EqualTo(0f).Within(0.01f), "nothing until the headset says it is tracked");
            tracked = true;
            menu.Refresh();
            Vector3 ahead = cam.transform.position + Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized * HeadsetMenuPanel.Distance;
            Assert.Less(Vector3.Distance(menu.Panel.position, ahead), 0.01f, "in front of the wearer once tracked");
            for (int i = 0; i < 10; i++)
            {
                cam.transform.position += new Vector3(0.03f, 0f, 0.02f);
                menu.Refresh();
            }
            Assert.Less(Vector3.Distance(menu.Panel.position, ahead), 0.01f, "stays put in the room");
        }

        [Test]
        public void AJumpOfTheHeadsetsTrackingLeavesTheMenuWhereItWasAroundTheWearer()
        {
            HeadsetMenuPanel.SimulatedHeadTracked = () => true;
            menu.Refresh();                                   // tracked
            var head = cam.transform;
            var root = menu.Panel.parent;
            root.position += new Vector3(0.4f, -0.1f, 0.2f);
            menu.Refresh();
            Vector3 around = head.InverseTransformPoint(menu.Panel.position);
            head.SetPositionAndRotation(head.position + new Vector3(-1.2f, 0f, 0.5f), Quaternion.Euler(0f, 70f, 0f) * head.rotation);
            menu.Refresh();
            Assert.Less(Vector3.Distance(head.InverseTransformPoint(menu.Panel.position), around), 0.01f, "the menu is where it was around the wearer");
            Vector3 put = menu.Panel.position;
            head.position += new Vector3(0.1f, 0f, 0f);
            menu.Refresh();
            Assert.Less(Vector3.Distance(menu.Panel.position, put), 0.001f, "a step leaves it in the room");
        }

        [Test]
        public void OnlyAJumpNoHeadMakesCountsAsATrackingJump()
        {
            Quaternion q = Quaternion.identity;
            Assert.IsFalse(HeadsetMenuPanel.TrackingJumped(Vector3.zero, q, new Vector3(0.02f, 0f, 0f), q, Frame72, false), "a head moving 1.4 m/s");
            Assert.IsFalse(HeadsetMenuPanel.TrackingJumped(Vector3.zero, q, Vector3.zero, Quaternion.Euler(0f, 4f, 0f), Frame72, false), "a quick turn");
            Assert.IsFalse(HeadsetMenuPanel.TrackingJumped(Vector3.zero, q, new Vector3(0.3f, 0f, 0f), Quaternion.Euler(0f, 40f, 0f), 0.5f, false), "a long frame while walking and turning");
            Assert.IsTrue(HeadsetMenuPanel.TrackingJumped(Vector3.zero, q, new Vector3(0.5f, 0f, 0f), q, Frame72, false), "half a metre in a frame");
            Assert.IsTrue(HeadsetMenuPanel.TrackingJumped(Vector3.zero, q, Vector3.zero, Quaternion.Euler(0f, 90f, 0f), Frame72, false), "a quarter turn in a frame");
            Assert.IsTrue(HeadsetMenuPanel.TrackingJumped(Vector3.zero, q, new Vector3(0.08f, 0f, 0f), q, Frame72, true), "8 cm just after Unity said the origin moved");
            var p = HeadsetMenuPanel.AlongWithTheJump(new Pose(new Vector3(0f, 1.6f, 1f), q), new Vector3(0f, 1.6f, 0f), q, new Vector3(2f, 1.6f, 0f), Quaternion.Euler(0f, 90f, 0f));
            Assert.Less(Vector3.Distance(p.position, new Vector3(3f, 1.6f, 0f)), 1e-4f, "1 m ahead of the head before, 1 m ahead of it after");
            Assert.Less(Quaternion.Angle(p.rotation, Quaternion.Euler(0f, 90f, 0f)), 0.01f);
        }
        [Test]
        public void CalibrateKeepsTheMenuInViewAndBringsItBackWhereItWas()
        {
            var root = menu.Panel.parent;
            root.position += new Vector3(0.25f, -0.05f, 0.1f);
            menu.Refresh();
            Vector3 had = menu.Panel.position;
            bool pressing = true;
            HeadsetMenuPanel.SimulatedPressing = () => pressing;
            menu.Refresh();
            Assert.IsTrue(menu.SteppedAside && menu.Card.gameObject.activeInHierarchy, "the reading's card shows");
            Assert.Less(menu.StepOffset, HeadsetMenuPanel.StepUp * 0.1f, "it does not jump: the first frame moves it only a little");
            for (int i = 0; i < 17; i++) menu.Refresh();                // a quarter of a second
            Assert.That(menu.StepOffset, Is.GreaterThan(0.02f).And.LessThan(HeadsetMenuPanel.StepUp - 0.02f), "gliding up, visibly");
            for (int i = 0; i < 30; i++) menu.Refresh();
            Assert.Less(Vector3.Distance(menu.Panel.position, had + Vector3.up * HeadsetMenuPanel.StepUp), 0.001f, "a little up");
            Vector3 head = cam.transform.position;
            Assert.Less(Vector3.Angle(cam.transform.forward, menu.Panel.position - head), 20f, "still in view");
            Assert.Greater(menu.Card.position.y, menu.Panel.position.y + menu.Panel.localScale.y * 0.5f, "the card sits on its top edge");
            Assert.Less(Vector3.Distance(Vector3.ProjectOnPlane(menu.Card.position - menu.Panel.position, Vector3.up), Vector3.zero), 0.01f, "above its middle");
            Assert.AreEqual(HeadsetMenuPanel.CalibrateWords, menu.CardWords, "its words while the reading has none of its own");
            pressing = false;                                              // the reading ends
            menu.Refresh();
            Assert.IsFalse(menu.Card.gameObject.activeInHierarchy, "the card goes");
            for (int i = 0; i < 40; i++) menu.Refresh();
            Assert.Less(Vector3.Distance(menu.Panel.position, had), 0.001f, "back where the wearer had it");
        }

        [Test]
        public void CalibrateKeepsTheMenuAndItsCardInViewWhereverTheWearerPutIt()
        {
            bool pressing = false;
            HeadsetMenuPanel.SimulatedPressing = () => pressing;
            var root = menu.Panel.parent;
            Vector3 head = cam.transform.position;
            foreach (float distance in new[] { 0.8f, 1.0f, 1.4f })
            foreach (var offset in new[] { new Vector2(0f, 0f), new Vector2(-0.3f, -0.15f), new Vector2(0.3f, 0.1f) })
            {
                string where = $"{distance} m away, {offset.x} m aside, {offset.y} m up";
                menu.Recall();
                root.position += root.forward * (distance - HeadsetMenuPanel.Distance) + root.right * offset.x + Vector3.up * offset.y;
                menu.Refresh();
                Vector3 had = menu.Panel.position;
                float before = Vector3.Angle(cam.transform.forward, had - head);
                pressing = true;
                for (int i = 0; i < 60; i++) menu.Refresh();
                Assert.That(menu.StepOffset, Is.EqualTo(HeadsetMenuPanel.StepUp).Within(1e-4f), where);
                float after = Vector3.Angle(cam.transform.forward, menu.Panel.position - head);
                Assert.Less(after - before, Mathf.Atan2(HeadsetMenuPanel.StepUp, distance) * Mathf.Rad2Deg + 0.5f, where + ": it rises only a little in view");
                Assert.Less(after, 40f, where + ": the menu is in view");
                Assert.Less(Vector3.Angle(cam.transform.forward, menu.Card.position - head), 45f, where + ": and so is the reading's card");
                pressing = false;
                for (int i = 0; i < 60; i++) menu.Refresh();
                Assert.Less(Vector3.Distance(menu.Panel.position, had), 0.001f, where + ": back where the wearer had it");
            }
        }

        // Frames of the head looking down at the board, swaying a little, while the reading goes on
        void ReadingFrames(int count, string what)
        {
            for (int i = 0; i < count; i++)
            {
                float sway = Mathf.Sin(i * 0.05f) * 8f;
                cam.transform.rotation = Quaternion.Euler(55f + sway * 0.5f, sway, 0f);
                menu.Refresh();
                if (!menu.GazeWordsShown) continue;
                Vector3 to = menu.GazeWordsPlace.position - cam.transform.position;
                Assert.Less(Vector3.Angle(cam.transform.forward, to), 16f, what + $": the words stay within 16 degrees of the gaze (frame {i})");
                Vector3 top = menu.GazeWordsPlace.position + menu.GazeWordsPlace.up * (menu.GazeBackSize.y * 0.5f) - cam.transform.position;
                Assert.GreaterOrEqual(Vector3.Angle(cam.transform.forward, top), 12f - 0.01f,
                    what + $": the back's top stays at least 12 degrees under the gaze, leaving the board free (frame {i})");
            }
        }

        [Test]
        public void WhileTheHeadsetReadsTheBoardItsWordsStayWhereTheWearerLooks()
        {
            HeadsetLinkStatus.Reset();
            bool pressing = false;
            HeadsetMenuPanel.SimulatedPressing = () => pressing;
            try
            {
                Assert.IsNotNull(menu.CardFont, "the menu card's words have a font, so they show");
                Assert.IsNotNull(menu.GazeFont);
                Assert.AreEqual(2, menu.TextMaterials.Count);
                foreach (var m in menu.TextMaterials)
                    Assert.AreEqual("XRE/World Text", m.shader.name, "the card's and the gaze words' text test depth (the font's own material does not)");
                for (int i = 1; i <= 30; i++)
                {
                    cam.transform.rotation = Quaternion.Euler(55f * i / 30f, 0f, 0f);
                    menu.Refresh();
                }
                Assert.IsFalse(menu.GazeWordsShown, "nothing under the gaze before the press");
                Vector3 menuHad = menu.Panel.position;

                HeadsetLinkStatus.BeginPress();
                HeadsetLinkStatus.PressNote("Waiting for the headset.");
                pressing = true;
                menu.Refresh();
                Assert.IsTrue(menu.GazeWordsShown, "the words show from the press");
                Assert.IsFalse(menu.CalibrateRingShown, "before the ring shows");
                Assert.AreEqual("Waiting for the headset.", menu.GazeWordsText);
                Assert.AreEqual(1, menu.GazeLines);
                Assert.AreEqual(menu.CardWords, "Waiting for the headset.", "the same words as the menu's card");
                ReadingFrames(72, "waiting");

                foreach (int left in new[] { 8, 7, 6 })
                {
                    HeadsetLinkStatus.PressNote($"Look at the board and hold still ({left} s).");
                    ReadingFrames(72, "the countdown");
                    Assert.AreEqual($"Look at the board and hold still ({left} s).", menu.GazeWordsText);
                }
                HeadsetLinkStatus.PressNote("The headset is reading the board: hold still.");
                ReadingFrames(72, "reading");
                Assert.AreEqual("The headset is reading the board: hold still.", menu.GazeWordsText);
                Assert.LessOrEqual(menu.GazeBackSize.x, HeadsetMenuPanel.GazeMaxWidth + 1e-4f, "the back is at most half a metre wide");
                Assert.LessOrEqual(menu.GazeLines, 2, "wrapping to two lines at most");
                Vector3 under = menu.GazeWordsPlace.position - (cam.transform.position + cam.transform.forward * HeadsetMenuPanel.GazeDistance);
                float below = Vector3.Dot(under, -cam.transform.up);
                float topBelow = HeadsetMenuPanel.GazeDistance * Mathf.Tan(HeadsetMenuPanel.GazeTopDegrees * Mathf.Deg2Rad);
                Assert.That(below, Is.EqualTo(Mathf.Max(HeadsetMenuPanel.GazeBelow, topBelow + menu.GazeBackSize.y * 0.5f)).Within(0.001f),
                    "under the ring's centre so that the back's top is 12 degrees below the gaze (never less than 0.25 m)");
                Assert.Greater(below - menu.GazeBackSize.y * 0.5f, HeadsetMenuPanel.RingOuter, "clear of the ring's outer edge");

                HeadsetLinkStatus.SetPress(true, 0.01f, "The headset is linked to the board.");
                pressing = false;
                ReadingFrames(140, "read");
                Assert.IsTrue(menu.GazeWordsShown, "the outcome stays a while");
                Assert.AreEqual(HeadsetMenuPanel.ReadWords, menu.GazeWordsText);
                Assert.LessOrEqual(menu.GazeLines, 2);
                Assert.AreEqual(1f, menu.GazeAlpha, "not fading yet");
                ReadingFrames(10, "fading");
                Assert.IsTrue(menu.GazeWordsShown);
                Assert.Less(menu.GazeAlpha, 1f, "fading after 2 s");
                ReadingFrames(18, "faded");
                Assert.IsFalse(menu.GazeWordsShown, "gone 2 s after a read, plus the fade");
                Assert.Less(Vector3.Distance(menu.Panel.position, menuHad), 0.001f, "the menu glided back where it was");

                const string failure = "The headset is not ready yet: wake it, then press again.";
                HeadsetLinkStatus.BeginPress();
                pressing = true;
                ReadingFrames(36, "a second press");
                HeadsetLinkStatus.SetPress(false, -1f, failure);
                pressing = false;
                ReadingFrames(284, "not read");
                Assert.IsTrue(menu.GazeWordsShown);
                Assert.AreEqual(failure, menu.GazeWordsText);
                Assert.LessOrEqual(menu.GazeLines, 2);
                ReadingFrames(28, "faded");
                Assert.IsFalse(menu.GazeWordsShown, "gone 4 s after a failure, plus the fade");
            }
            finally
            {
                HeadsetLinkStatus.Reset();
            }
        }

        Color32[] lastShot;
        static readonly float LookAtBoard = Mathf.Atan2(1.6f, 1.2f) * Mathf.Rad2Deg;

        int WhitePixelsAround(Vector3 world, int halfWidth, int halfHeight)
        {
            const int size = 1024;
            Vector3 v = cam.WorldToViewportPoint(world);
            int cx = Mathf.RoundToInt(v.x * size), cy = Mathf.RoundToInt(v.y * size), white = 0;
            for (int y = Mathf.Max(0, cy - halfHeight); y < Mathf.Min(size, cy + halfHeight); y++)
                for (int x = Mathf.Max(0, cx - halfWidth); x < Mathf.Min(size, cx + halfWidth); x++)
                {
                    var c = lastShot[y * size + x];
                    if (c.r > 245 && c.g > 245 && c.b > 245) white++;
                }
            return white;
        }

        int WhitePixelsInside(Transform quad, int margin)
        {
            const int size = 1024;
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            if (quad == null) { x0 = y0 = 0f; x1 = y1 = size; }
            else foreach (var c in new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) })
            {
                Vector3 v = cam.WorldToViewportPoint(quad.TransformPoint(c));
                x0 = Mathf.Min(x0, v.x * size); x1 = Mathf.Max(x1, v.x * size);
                y0 = Mathf.Min(y0, v.y * size); y1 = Mathf.Max(y1, v.y * size);
            }
            int white = 0;
            for (int y = Mathf.Max(0, (int)y0 + margin); y < Mathf.Min(size, (int)y1 - margin); y++)
                for (int x = Mathf.Max(0, (int)x0 + margin); x < Mathf.Min(size, (int)x1 - margin); x++)
                {
                    var c = lastShot[y * size + x];
                    if (c.r > 245 && c.g > 245 && c.b > 245) white++;
                }
            return white;
        }

        // The headset's view as a picture
        string Capture(string name, string folderName = "quest_gaze_words", Camera with = null)
        {
            const int size = 1024;
            var rt = new RenderTexture(size, size, 24);
            var keepActive = RenderTexture.active;
            var c = with != null ? with : cam;
            c.targetTexture = rt;
            c.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            tex.Apply();
            c.targetTexture = null;
            RenderTexture.active = keepActive;
            string folder = Path.GetFullPath("Logs/" + folderName);
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, name + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            if (with == null) lastShot = tex.GetPixels32();
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
            return path;
        }

        // A close-up from the eyes toward a point
        string CaptureCloseUp(string name, Vector3 at, float degrees, string folderName)
        {
            var go = new GameObject("Close-up");
            try
            {
                var z = go.AddComponent<Camera>();
                z.CopyFrom(cam);
                z.transform.SetPositionAndRotation(cam.transform.position, Quaternion.LookRotation(at - cam.transform.position, Vector3.up));
                z.fieldOfView = degrees;
                z.aspect = 1f;
                return Capture(name, folderName, z);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // A stand-in for the real room seen through the headset
        void StandInRoom()
        {
            var unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
            var floorMat = Keep(new Material(unlit));
            if (floorMat.HasProperty("_BaseColor")) floorMat.SetColor("_BaseColor", new Color(0.33f, 0.32f, 0.3f));
            floorMat.color = new Color(0.33f, 0.32f, 0.3f);
            var floor = Keep(GameObject.CreatePrimitive(PrimitiveType.Quad));
            floor.layer = 5;
            floor.transform.SetPositionAndRotation(new Vector3(0f, 0f, 1.5f), Quaternion.Euler(90f, 0f, 0f));
            floor.transform.localScale = new Vector3(6f, 6f, 1f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;
            var checker = Keep(new Texture2D(5, 7, TextureFormat.RGB24, false) { filterMode = FilterMode.Point });
            for (int x = 0; x < 5; x++) for (int y = 0; y < 7; y++) checker.SetPixel(x, y, (x + y) % 2 == 0 ? Color.black : Color.white);
            checker.Apply();
            var boardMat = Keep(new Material(unlit));
            if (boardMat.HasProperty("_BaseMap")) boardMat.SetTexture("_BaseMap", checker);
            boardMat.mainTexture = checker;
            var board = Keep(GameObject.CreatePrimitive(PrimitiveType.Quad));
            board.layer = 5;
            board.transform.SetPositionAndRotation(new Vector3(0f, 0.002f, 1.2f), Quaternion.Euler(90f, 0f, 0f));
            board.transform.localScale = new Vector3(5 * 0.1097f, 7 * 0.1097f, 1f);
            board.GetComponent<MeshRenderer>().sharedMaterial = boardMat;
            cam.fieldOfView = 90f;
            cam.aspect = 1f;
            cam.nearClipPlane = 0.05f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.17f, 0.19f);
        }

        // A stand-in menu picture
        static Texture2D MenuPicture(bool hovered)
        {
            var t = new Texture2D(320, 200, TextureFormat.RGB24, false);
            var px = new Color[320 * 200];
            for (int y = 0; y < 200; y++)
                for (int x = 0; x < 320; x++)
                {
                    float u = (x + 0.5f) / 320f, v = (y + 0.5f) / 200f;
                    bool button = u >= 0.25f && u <= 0.4f && v >= 0.55f && v <= 0.65f;
                    px[y * 320 + x] = button ? (hovered ? new Color(0.36f, 0.5f, 0.6f) : new Color(0.28f, 0.31f, 0.36f)) : new Color(0.84f, 0.85f, 0.87f);
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        readonly Dictionary<(bool, XRHandJointID), Transform> markers = new Dictionary<(bool, XRHandJointID), Transform>();
        Material markerMaterial;

        void ShowHand()
        {
            if (markerMaterial == null)
            {
                markerMaterial = Keep(new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color")));
                var skin = new Color(0.85f, 0.72f, 0.62f);
                if (markerMaterial.HasProperty("_BaseColor")) markerMaterial.SetColor("_BaseColor", skin);
                markerMaterial.color = skin;
            }
            foreach (var kv in joints)
            {
                if (!markers.TryGetValue(kv.Key, out var m))
                {
                    m = Keep(GameObject.CreatePrimitive(PrimitiveType.Sphere)).transform;
                    m.gameObject.layer = 5;
                    m.localScale = Vector3.one * 0.016f;
                    m.GetComponent<MeshRenderer>().sharedMaterial = markerMaterial;
                    markers[kv.Key] = m;
                }
                m.position = kv.Value;
            }
        }

        static bool OnTheButton(Vector2 uv) => uv.x >= 0.25f && uv.x <= 0.4f && uv.y >= 0.55f && uv.y <= 0.65f;

        [Test]
        public void HandPointerCapturesForReview()
        {
            StandInRoom();
            var plain = Keep(MenuPicture(false));
            var lit = Keep(MenuPicture(true));
            bool hovered = false;
            HeadsetMenuPanel.Picture = () => hovered ? lit : plain;
            HeadsetMenuPanel.Point = (id, uv, pressed, scroll) =>
            {
                if (id == HeadsetMenuPanel.RightPinch) hovered = OnTheButton(uv);
                return OnTheButton(uv);
            };
            HeadsetMenuPanel.ControlAt = OnTheButton;
            const string folder = "quest_hand_pointer";
            var shots = new List<string>();
            Vector3 button = OnMenu(0.325f, 0.6f, 1f);
            void Frames(int n) { for (int i = 0; i < n; i++) menu.Refresh(); }

            var nothing = AimHand(false, OnMenu(1.25f, 0.2f, 1f), 0.06f);
            Frames(20);
            ShowHand();
            shots.Add(Capture("1_menu_pointing_at_nothing", folder));
            shots.Add(CaptureCloseUp("1_menu_pointing_at_nothing_closeup", nothing.tip + nothing.dir * 0.15f, 40f, folder));
            var (knuckle, tip, _) = AimHand(false, button, 0.06f);
            Frames(20);
            Assert.IsTrue(hovered);
            shots.Add(Capture("2_menu_hover", folder));
            shots.Add(CaptureCloseUp("2_menu_hover_closeup", button, 12f, folder));
            AimHand(false, button, 0.03f);
            Frames(4);
            Assert.IsTrue(menu.Look(HeadsetMenuPanel.RightPinch).Cyan);
            shots.Add(Capture("3_menu_half_pinch_locked", folder));
            shots.Add(CaptureCloseUp("3_menu_half_pinch_locked_closeup", button, 12f, folder));
            Vector3 drift = new Vector3(0.04f, -0.02f, 0f);
            for (int i = 0; i < 12; i++) { Hand(false, knuckle + drift, tip + drift, 0.03f, Vector3.left); menu.Refresh(); }
            Assert.IsTrue(hovered, "the locked control keeps its hover look");
            ShowHand();
            shots.Add(Capture("4_menu_locked_finger_drifted", folder));
            shots.Add(CaptureCloseUp("4_menu_locked_finger_drifted_closeup", button + new Vector3(0.06f, -0.06f, -0.1f), 30f, folder));
            Hand(false, knuckle + drift, tip + drift, 0.01f, Vector3.left);
            Frames(7);
            Assert.IsTrue(menu.Look(HeadsetMenuPanel.RightPinch).Pulsing);
            shots.Add(Capture("5_menu_click_pulse", folder));
            shots.Add(CaptureCloseUp("5_menu_click_pulse_closeup", button, 12f, folder));

            // A training panel stand-in 2 m away
            Hand(false, knuckle, tip, 0.06f, Vector3.left);
            HeadsetMenuPanel.Wanted = () => false;
            menu.Refresh();
            var unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            Material Colour(Color c) { var m = Keep(new Material(unlit)); if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); m.color = c; return m; }
            Transform Quad(string name, Vector3 at, Vector2 size, Color c)
            {
                var q = Keep(GameObject.CreatePrimitive(PrimitiveType.Quad)).transform;
                q.name = name;
                q.SetPositionAndRotation(at, Quaternion.identity);
                q.localScale = new Vector3(size.x, size.y, 1f);
                q.GetComponent<MeshRenderer>().sharedMaterial = Colour(c);
                return q;
            }
            Vector3 panelAt = new Vector3(0f, 1.5f, 2f);
            Quad("Panel", panelAt + Vector3.forward * 0.004f, new Vector2(0.9f, 0.55f), new Color(0.11f, 0.13f, 0.16f));
            Vector3 homeAt = panelAt + new Vector3(-0.36f, 0.22f, 0f);
            var home = Quad("Home", homeAt + Vector3.forward * 0.002f, new Vector2(0.07f, 0.04f), new Color(0.36f, 0.5f, 0.6f));
            float grow = 2f * Mathf.Tan(QuestPanelHands.HitDegrees * Mathf.Deg2Rad);
            var outline = Keep(new GameObject("Grown hit area (debug)")).AddComponent<LineRenderer>();
            outline.loop = true;
            outline.positionCount = 4;
            outline.widthMultiplier = 0.006f;
            outline.material = Keep(new Material(Shader.Find("Sprites/Default")));
            outline.startColor = outline.endColor = new Color(1f, 0.3f, 0.8f, 0.9f);
            Vector2 half = new Vector2(0.035f + grow, 0.02f + grow);
            outline.SetPositions(new[] { homeAt + new Vector3(-half.x, -half.y), homeAt + new Vector3(half.x, -half.y), homeAt + new Vector3(half.x, half.y), homeAt + new Vector3(-half.x, half.y) });
            var look = new PointerLook(Keep(new GameObject("Panel pointer")).transform, 0, "Panel Hand", false);
            try
            {
                Vector3 shoulder = HandGestures.Shoulder(cam.transform.position, cam.transform.forward, false);
                Vector3 aimAt = homeAt + new Vector3(-0.035f - 0.02f, 0f, 0f);         // 2 cm left of the button's edge
                Vector3 d = (aimAt - shoulder).normalized, from = shoulder + d * 0.49f;
                Vector2 inHome = PointerLook.SnapInside(new Vector2(aimAt.x - homeAt.x, aimAt.y - homeAt.y), new Rect(-0.035f, -0.02f, 0.07f, 0.04f),
                    PointerLook.CursorRadius(Vector3.Distance(cam.transform.position, aimAt)));
                Vector3 onHome = homeAt + new Vector3(inHome.x, inHome.y, 0f);
                for (int i = 0; i < 20; i++) look.Frame(true, from, d, true, onHome, Vector3.back, cam.transform.position, 0f, false, 1f / 72f);
                Assert.GreaterOrEqual(look.RayEndWidthNow, 2f * Mathf.Tan(PointerLook.RayMinDegrees * Mathf.Deg2Rad) - 1e-5f, "never under 0.05 degrees of view");
                shots.Add(Capture("6_panel_far_small_button_grown_hit_area", folder));
                shots.Add(CaptureCloseUp("6_panel_far_small_button_grown_hit_area_closeup", homeAt, 8f, folder));
                Vector3 drifted = from + new Vector3(0.04f, -0.02f, 0f);
                for (int i = 0; i < 4; i++) look.Frame(true, drifted, d, true, onHome, Vector3.back, cam.transform.position, 0.5f, true, 1f / 72f);
                shots.Add(Capture("7_panel_locked_finger_drifted", folder));
                shots.Add(CaptureCloseUp("7_panel_locked_finger_drifted_closeup", homeAt, 8f, folder));
            }
            finally
            {
                look.Destroy();
            }
            foreach (var s in shots) Assert.IsTrue(File.Exists(s), s);
            Debug.Log("[HandPointer] captures: " + Path.GetDirectoryName(shots[0]));
        }

        [Test]
        public void GazeWordsCapturesForReview()
        {
            HeadsetLinkStatus.Reset();
            bool pressing = false;
            float fill = 0f;
            HeadsetMenuPanel.SimulatedPressing = () => pressing;
            HeadsetMenuPanel.SimulatedRingFill = () => fill;
            try
            {
                StandInRoom();
                for (int i = 1; i <= 30; i++)
                {
                    cam.transform.rotation = Quaternion.Euler(LookAtBoard * i / 30f, 0f, 0f);   // looking down at the board's middle
                    menu.Refresh();
                }
                var shots = new List<string>();
                HeadsetLinkStatus.BeginPress();
                HeadsetLinkStatus.PressNote("Waiting for the headset.");
                pressing = true;
                for (int i = 0; i < 16; i++) menu.Refresh();                 // the words fade in over 0.2 s
                shots.Add(Capture("1_waiting_for_the_headset"));
                HeadsetLinkStatus.PressNote("Look at the board and hold still (6 s).");
                for (int i = 0; i < 10; i++) menu.Refresh();
                shots.Add(Capture("2_countdown"));
                HeadsetLinkStatus.PressNote("The headset is reading the board: hold still.");
                fill = 0.45f;
                for (int i = 0; i < 10; i++) menu.Refresh();
                Assert.IsTrue(menu.CalibrateRingShown);
                shots.Add(Capture("3_reading_with_the_ring"));
                Assert.Greater(WhitePixelsAround(menu.GazeWordsPlace.position, 90, 18), 50, "the words show under the ring");
                HeadsetLinkStatus.SetPress(true, 0.01f, "The headset is linked to the board.");
                pressing = false;
                fill = 0f;
                for (int i = 0; i < 20; i++) menu.Refresh();
                shots.Add(Capture("4_read"));
                for (int i = 0; i < 135; i++) menu.Refresh();
                shots.Add(Capture("5_read_fading"));
                for (int i = 0; i < 30; i++) menu.Refresh();
                HeadsetLinkStatus.BeginPress();
                pressing = true;
                for (int i = 0; i < 10; i++) menu.Refresh();
                HeadsetLinkStatus.SetPress(false, -1f, "The headset is not ready yet: wake it, then press again.");
                pressing = false;
                for (int i = 0; i < 20; i++) menu.Refresh();
                shots.Add(Capture("6_not_read"));
                for (int i = 0; i < 400; i++) menu.Refresh();
                for (int i = 29; i >= 0; i--)
                {
                    cam.transform.rotation = Quaternion.Euler(LookAtBoard * i / 30f, 0f, 0f);
                    menu.Refresh();
                }
                HeadsetLinkStatus.BeginPress();
                HeadsetLinkStatus.PressNote("Look at the board and hold still (8 s).");
                pressing = true;
                for (int i = 0; i < 60; i++) menu.Refresh();
                shots.Add(Capture("7_looking_ahead_menu_card"));
                Assert.IsFalse(menu.GazeWordsShown, "the gaze is on the menu: the gaze words give way to its card");
                var cardBack = menu.Card.Find("Card Back");
                int onCard = WhitePixelsInside(cardBack, 0);
                Assert.Greater(onCard, 50, "the menu card's words show");
                Assert.AreEqual(onCard, WhitePixelsInside(null, 0), "and no other words anywhere in the shot");
                foreach (var s in shots) Assert.IsTrue(File.Exists(s), s);
                Debug.Log("[GazeWords] captures: " + Path.GetDirectoryName(shots[0]));
            }
            finally
            {
                HeadsetLinkStatus.Reset();
            }
        }

        // The head turned to look at a point
        void Look(Vector3 at) => cam.transform.rotation = Quaternion.LookRotation(at - cam.transform.position, Vector3.up);

        [Test]
        public void TheGazeWordsGiveWayWhileTheGazeIsOnTheMenu()
        {
            HeadsetLinkStatus.Reset();
            bool pressing = false;
            HeadsetMenuPanel.SimulatedPressing = () => pressing;
            try
            {
                var root = menu.Panel.parent;
                HeadsetLinkStatus.BeginPress();
                HeadsetLinkStatus.PressNote("Look at the board and hold still (8 s).");
                pressing = true;
                for (int i = 0; i < 40; i++) { Look(menu.Panel.position); menu.Refresh(); }      // past the glide up
                Assert.IsTrue(menu.GazeOnMenu);
                Assert.IsFalse(menu.GazeWordsShown, "gaze on the menu's middle: no gaze words");
                for (int i = 0; i < 10; i++) { Look(menu.Card.position); menu.Refresh(); }
                Assert.IsFalse(menu.GazeWordsShown, "gaze on the Calibrate card above it: none either");

                Vector2 frame = menu.FrameHalfSize;
                Vector3 Under(float outside) => menu.Panel.position - root.up * (frame.y + outside);
                Look(Under(HeadsetMenuPanel.GazeOffMenu + 0.002f));
                menu.Refresh();
                Assert.IsTrue(menu.GazeWordsShown, "gaze 5 cm outside the frame: the words are back");
                Assert.Less(menu.GazeAlpha, 0.2f, "fading in, not popping");
                for (int i = 0; i < 15; i++) { Look(Under(HeadsetMenuPanel.GazeOffMenu + 0.002f)); menu.Refresh(); }
                Assert.That(menu.GazeAlpha, Is.EqualTo(1f).Within(1e-4f), "fully in after 0.2 s");

                for (int i = 0; i < 10; i++) { Look(Under(0.03f)); menu.Refresh(); }
                Assert.IsTrue(menu.GazeWordsShown);

                bool onWas = menu.GazeOnMenu, shownWas = menu.GazeWordsShown;
                int onChanges = 0, shownChanges = 0;
                for (int i = 0; i < 72; i++)
                {
                    Look(Under(0.02f * Mathf.Sin(i / 72f * 2f * Mathf.PI * 3f)));
                    menu.Refresh();
                    if (menu.GazeOnMenu != onWas) { onChanges++; onWas = menu.GazeOnMenu; }
                    if (menu.GazeWordsShown != shownWas) { shownChanges++; shownWas = menu.GazeWordsShown; }
                }
                Assert.LessOrEqual(onChanges, 1, "no flicker at the edge");
                Assert.LessOrEqual(shownChanges, 1, "no flicker at the edge");

                for (int i = 0; i < 20; i++) { Look(menu.Panel.position); menu.Refresh(); }
                HeadsetLinkStatus.SetPress(true, 0.01f, "The headset is linked to the board.");
                pressing = false;
                for (int i = 0; i < 20; i++) { Look(menu.Panel.position); menu.Refresh(); }
                Assert.IsFalse(menu.GazeWordsShown, "the outcome gives way on the menu too");
                for (int i = 0; i < 20; i++) { Look(new Vector3(0f, 0f, 1.2f)); menu.Refresh(); }   // down at the board
                Assert.IsTrue(menu.GazeWordsShown, "and shows looking away from it");
                Assert.AreEqual(HeadsetMenuPanel.ReadWords, menu.GazeWordsText);
            }
            finally
            {
                HeadsetLinkStatus.Reset();
            }
        }

        [Test]
        public void CalibrateWhileTheMenuIsCarriedLetsGoWithoutAJump()
        {
            Vector3 at = OnMenu(1.02f, 0.5f, 0.97f);
            Hand(false, at + new Vector3(-0.06f, 0f, -0.03f), at, 0.06f);
            Frame();
            Hand(false, at + new Vector3(-0.06f, 0f, -0.03f), at, 0.008f);
            Frame();
            Assert.IsTrue(menu.Carrying, "picked up by its edge");
            Vector3 was = menu.Panel.position;
            bool pressing = true;
            HeadsetMenuPanel.SimulatedPressing = () => pressing;
            Frame();
            Assert.IsFalse(menu.Carrying, "Calibrate starts: the menu is let go");
            Assert.Less(Vector3.Distance(menu.Panel.position, was), HeadsetMenuPanel.StepUp * 0.1f, "no jump on the first frame");
            Vector3 moved = at + new Vector3(0.2f, 0f, 0f);
            Hand(false, moved + new Vector3(-0.06f, 0f, -0.03f), moved, 0.008f);
            for (int i = 0; i < 60; i++) Frame();
            Assert.Less(Vector3.Distance(menu.Panel.position, was + Vector3.up * HeadsetMenuPanel.StepUp), 0.001f, "it only glided up a little");
            pressing = false;
            Hand(false, moved + new Vector3(-0.06f, 0f, -0.03f), moved, 0.06f);
            for (int i = 0; i < 60; i++) Frame();
            Assert.Less(Vector3.Distance(menu.Panel.position, was), 0.001f, "and came back where it was let go");
        }
    }
}
