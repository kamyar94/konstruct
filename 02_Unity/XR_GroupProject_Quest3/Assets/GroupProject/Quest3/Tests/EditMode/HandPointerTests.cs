using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Quest3.Tests
{
    // Tests hand pointer aiming, panel facing the head and room centring on the wearer
    public class HandPointerTests
    {
        [TearDown]
        public void TearDown()
        {
            QuestRecentre.SimulatedFocused = QuestRecentre.SimulatedLinked = null;
            QuestRecentre.SimulatedRecentre = null;
            QuestRecentre.SimulatedMetaRecentres = null;
            QuestRecentre.SimulatedOriginMoves = null;
        }

        [Test]
        public void EachOfTheWearersOwnRecentresTurnsTheRoomOnce()
        {
            var host = new GameObject("Rig");
            try
            {
                var r = host.AddComponent<QuestRecentre>();
                bool focused = true;
                int? count = null;
                int moves = 4, centred = 0;
                QuestRecentre.SimulatedFocused = () => focused;
                QuestRecentre.SimulatedLinked = () => false;
                QuestRecentre.SimulatedMetaRecentres = () => count;
                QuestRecentre.SimulatedOriginMoves = () => moves;
                QuestRecentre.SimulatedRecentre = () => centred++;

                r.Tick(0f);
                count = 0;                                           // Meta's plugin starts answering
                r.Tick(0.5f);
                Assert.AreEqual(0, centred, "no recentre at the start");

                count = 1;                                           // the Meta button held
                r.Tick(3f);
                Assert.AreEqual(1, centred, "Meta's count went up: the room turns to the wearer");
                Assert.AreEqual(QuestRecentre.MetaRecentreWhy, r.LastReason);
                r.Tick(4f);
                Assert.AreEqual(1, centred, "once per recentre");

                count = 2;                                           // a stationary boundary
                moves = 5;
                r.Tick(10f);
                moves = 6;
                r.Tick(10.3f);
                Assert.AreEqual(2, centred, "both signals within a second are the same recentre");

                moves = 7;                                           // the stage moved alone
                r.Tick(20f);
                Assert.AreEqual(3, centred, "a tracking-origin move on its own is the wearer's recentre too");

                focused = false;                                     // the Meta button pressed
                r.Tick(30f);
                count = 3;
                r.Tick(30.3f);
                Assert.AreEqual(3, centred, "nothing while out of focus");
                focused = true;                                      // back in under a second
                r.Tick(30.6f);
                Assert.AreEqual(4, centred, "the recentre made from the headset's menu turns the room on return");
                Assert.AreEqual(QuestRecentre.MetaRecentreWhy, r.LastReason);

                count = null;                                        // Meta's plugin stops answering
                r.Tick(40f);
                count = 9;
                r.Tick(41f);
                Assert.AreEqual(5, centred, "a higher count after a gap still counts");
                Assert.AreEqual(5, r.MetaRecentres, "every one was the wearer's own recentre");
                Assert.AreEqual(5, r.Recentres);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void ThePointersLookIsAsDesigned()
        {
            var host = new GameObject("Host");
            var look = new PointerLook(host.transform, 0, "Test", false);
            try
            {
                Vector3 eye = new Vector3(0f, 1.6f, 0f), from = new Vector3(0.2f, 1.3f, 0.4f), dir = Vector3.forward;
                look.Frame(true, from, dir, false, default, default, eye, 0f, false, 0.05f);
                Assert.That(look.Fade, Is.EqualTo(1f / 3f).Within(0.01f), "fading in");
                look.Frame(true, from, dir, false, default, default, eye, 0f, false, 0.2f);
                Assert.AreEqual(1f, look.Fade);
                Assert.IsTrue(look.RayShown);
                Assert.Less(Vector3.Distance(look.RayTo, from + dir * PointerLook.StubMetres), 1e-4f, "a 35 cm stub");
                Assert.IsFalse(look.CursorShown);
                Vector3 hit = new Vector3(0f, 1.6f, 1f);
                look.Frame(true, from, dir, true, hit, Vector3.back, eye, 0f, false, 1f / 72f);
                Assert.Less(Vector3.Distance(look.RayTo, hit), 1e-4f, "the ray runs to the hit");
                Assert.IsTrue(look.CursorShown);
                Assert.That(look.RingRadius, Is.EqualTo(0.007f).Within(1e-5f));
                Assert.AreEqual(0f, look.DotRadius);
                Assert.IsFalse(look.Cyan, "white until locked");
                Assert.Less(Vector3.Distance(look.CursorAt, hit), 0.003f, "on the surface");
                look.Frame(true, from, dir, true, eye + Vector3.forward * 0.3f, Vector3.back, eye, 0f, false, 1f / 72f);
                Assert.That(look.RingRadius, Is.EqualTo(PointerLook.CursorMin).Within(1e-5f));
                look.Frame(true, from, dir, true, eye + Vector3.forward * 3f, Vector3.back, eye, 0f, false, 1f / 72f);
                Assert.That(look.RingRadius, Is.EqualTo(PointerLook.CursorMax).Within(1e-5f));
                look.Frame(true, from, dir, true, hit, Vector3.back, eye, 0.5f, true, 1f / 72f);
                Assert.That(look.RingRadius, Is.EqualTo(0.007f * 0.825f).Within(1e-5f));
                Assert.That(look.DotRadius, Is.EqualTo(0.007f * 0.225f).Within(1e-5f));
                Assert.IsTrue(look.Cyan);
                look.Pulse();
                look.Frame(true, from, dir, true, hit, Vector3.back, eye, 1f, true, 0.05f);
                Assert.IsTrue(look.Pulsing);
                look.Frame(true, from, dir, true, hit, Vector3.back, eye, 1f, true, 0.2f);
                Assert.IsFalse(look.Pulsing);
                look.Frame(false, from, dir, true, hit, Vector3.back, eye, 0f, false, 0.1f);
                Assert.IsTrue(look.RayShown, "fading");
                look.Frame(false, from, dir, true, hit, Vector3.back, eye, 0f, false, 0.1f);
                Assert.IsFalse(look.RayShown || look.CursorShown, "gone");
                Assert.AreEqual(0f, PointerLook.PinchProgress(0f, 0.04f));
                Assert.That(PointerLook.PinchProgress(0f, 0.03f), Is.EqualTo(0.5f).Within(1e-4f));
                Assert.AreEqual(1f, PointerLook.PinchProgress(0f, 0.015f));
                Assert.That(PointerLook.PinchProgress(0.4f, -1f), Is.EqualTo(0.5f).Within(1e-4f));
                var home = new Rect(0f, 0f, 0.07f, 0.04f);
                Vector2 inHome = PointerLook.SnapInside(new Vector2(-0.02f, 0.02f), home, 0.014f);
                Assert.Less((inHome - new Vector2(0.014f, 0.02f)).magnitude, 1e-5f, "the whole ring on Home");
                Vector2 onSmall = PointerLook.SnapInside(new Vector2(-0.02f, 0.03f), new Rect(0f, 0f, 0.02f, 0.02f), 0.014f);
                Assert.Less((onSmall - new Vector2(0.01f, 0.01f)).magnitude, 1e-5f, "centred on a control smaller than the ring");
                Assert.AreEqual(new Vector2(0.03f, 0.01f), PointerLook.SnapInside(new Vector2(0.03f, 0.01f), home, 0.014f), "a hit on the control stays");
            }
            finally
            {
                look.Destroy();
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void TheShoulderSitsBesideAndBelowTheHeadWhateverTheHeadsPitch()
        {
            Vector3 head = new Vector3(0f, 1.6f, 0f);
            Vector3 right = HandGestures.Shoulder(head, Vector3.forward, false), left = HandGestures.Shoulder(head, Vector3.forward, true);
            Assert.Greater(right.x, 0.1f, "the right shoulder to the right");
            Assert.Less(left.x, -0.1f, "the left to the left");
            Assert.That(right.y, Is.EqualTo(1.6f - HandGestures.ShoulderDown).Within(1e-5f));
            Vector3 lookingDown = Quaternion.Euler(55f, 0f, 0f) * Vector3.forward;
            Assert.Less(Vector3.Distance(HandGestures.Shoulder(head, lookingDown, false), right), 1e-5f, "looking down at the board does not move it");
        }

        [Test]
        public void ThePointerHoldsStillWhileTheFingersClose()
        {
            Vector3 head = new Vector3(0f, 1.6f, 0f), knuckle = new Vector3(0.2f, 1.3f, 0.45f);
            Vector3 shoulder = HandGestures.Shoulder(head, Vector3.forward, false);
            Vector3 along = (knuckle - shoulder).normalized;
            Vector3 PointAt2m(Vector3 from, Vector3 dir) => from + dir * (2f / Mathf.Max(1e-3f, Vector3.Dot(dir, along)));
            Vector3 tip0 = knuckle + along * 0.07f;
            HandGestures.ShoulderRay(shoulder, knuckle, tip0, out Vector3 from0, out Vector3 dir0);
            HandGestures.IndexRay(knuckle, tip0, out Vector3 oldFrom0, out Vector3 oldDir0);
            Vector3 hit0 = PointAt2m(from0, dir0), oldHit0 = PointAt2m(oldFrom0, oldDir0);
            float newMost = 0f, oldMost = 0f;
            for (float a = 5f; a <= 40f; a += 5f)
            {
                Vector3 tip = knuckle + Quaternion.AngleAxis(a, Vector3.right) * along * 0.07f;
                HandGestures.ShoulderRay(shoulder, knuckle, tip, out Vector3 from, out Vector3 dir);
                HandGestures.IndexRay(knuckle, tip, out Vector3 oldFrom, out Vector3 oldDir);
                newMost = Mathf.Max(newMost, Vector3.Distance(PointAt2m(from, dir), hit0));
                oldMost = Mathf.Max(oldMost, Vector3.Distance(PointAt2m(oldFrom, oldDir), oldHit0));
            }
            Assert.Less(newMost, 0.06f, "2 m away the pointer's point moves under 6 cm (the fingertip's own travel) while the finger curls 40 degrees");
            Assert.Greater(oldMost, 0.5f, "where the finger's own ray swung by more than half a metre");
            Assert.IsFalse(HandGestures.ShoulderRay(shoulder, shoulder, tip0, out _, out _), "no reach: no pointer");
        }

        [Test]
        public void TheTargetLocksWhereThePointerWasAsTheFingersStartClosing()
        {
            var hold = new PinchRayHold();
            Vector3 palm = new Vector3(0.2f, 1.2f, 0.4f), from = default, dir = default;
            for (float t = 0f; t < 1f; t += 1f / 72f)
            {
                from = palm + new Vector3(0f, 0.08f, 0.1f);
                dir = Vector3.forward;
                hold.Next(t, ref from, ref dir, palm, false);
            }
            Vector3 lockedFrom = from;
            for (float t = 1f; t < 1.3f; t += 1f / 72f)
            {
                Vector3 drift = new Vector3(0.03f * (t - 1f) / 0.3f, 0f, 0f);
                from = palm + drift + new Vector3(0f, 0.08f, 0.1f);
                dir = Quaternion.Euler(20f * (t - 1f) / 0.3f, 0f, 0f) * Vector3.forward;
                hold.Next(t, ref from, ref dir, palm + drift, true);
                Assert.Less(Vector3.Distance(from, lockedFrom), 1e-5f, "locked: the ray's start does not drift");
                Assert.Less(Vector3.Angle(dir, Vector3.forward), 0.01f, "nor does its aim");
            }
            Assert.IsTrue(hold.Held);
        }

        [Test]
        public void ACarriedPanelKeepsTurningItsFaceToTheHead()
        {
            Vector3 eye = new Vector3(0f, 1.6f, 0f);
            Vector3 faceAt = new Vector3(0f, -0.3f, 0f);                    // the canvas hangs under the bar
            var bar = new Pose(new Vector3(0f, 1.8f, 1.2f), Quaternion.identity);
            Vector3 grabLocal = new Vector3(0.35f, -0.3f, 0f);              // picked up by its right edge
            Vector3 picked = bar.position + bar.rotation * grabLocal;
            float dt = 1f / 72f;
            for (int i = 0; i <= 216; i++)
            {
                float a = Mathf.Min(1f, i / 144f) * 70f;
                Vector3 target = eye + Quaternion.Euler(0f, a, 0f) * (picked - eye);
                Quaternion facing = PanelHandle.Facing(bar.position, bar.rotation, faceAt, Quaternion.identity, eye, Vector3.forward);
                bar = QuestPanelHands.CarryStep(bar, grabLocal, target, facing, dt);
                Assert.Less(Vector3.Distance(bar.position + bar.rotation * grabLocal, target), 1e-4f, "the picked point stays under the hand");
                Vector3 face = bar.position + bar.rotation * faceAt;
                float off = Vector3.Angle(bar.rotation * Vector3.forward, face - eye);
                Assert.Less(off, 12f, $"it keeps facing the head as it goes (frame {i})");
            }
            Vector3 faceEnd = bar.position + bar.rotation * faceAt;
            Assert.Less(Vector3.Angle(bar.rotation * Vector3.forward, faceEnd - eye), 1f, "held still, it faces the head");
            var one = QuestPanelHands.CarryStep(new Pose(Vector3.zero, Quaternion.identity), Vector3.right, Vector3.up, Quaternion.Euler(0f, 90f, 0f), dt);
            float turned = Quaternion.Angle(one.rotation, Quaternion.identity);
            Assert.That(turned, Is.GreaterThan(1f).And.LessThan(20f), "one frame turns it only part of the way (smooth)");
        }

        [Test]
        public void TheRoomIsCentredWhenTheHeadsetIsPutOnAndAfterTheFirstLink()
        {
            var host = new GameObject("Rig");
            try
            {
                var r = host.AddComponent<QuestRecentre>();
                bool focused = true, linked = false;
                int centred = 0;
                QuestRecentre.SimulatedFocused = () => focused;
                QuestRecentre.SimulatedLinked = () => linked;
                QuestRecentre.SimulatedRecentre = () => centred++;
                QuestRecentre.SimulatedMetaRecentres = () => null;
                QuestRecentre.SimulatedOriginMoves = () => 0;
                r.Tick(0f);
                r.Tick(5f);
                Assert.AreEqual(0, centred, "in focus from the start: RoomAligner's own first centring does it");
                focused = false;                                     // taken off
                r.Tick(6f);
                r.Tick(6.5f);
                focused = true;
                r.Tick(9f);
                Assert.AreEqual(1, centred, "put on: centred on the wearer");
                StringAssert.Contains("in focus", r.LastReason);
                focused = false;
                r.Tick(10f);
                focused = true;
                r.Tick(10.4f);
                Assert.AreEqual(1, centred, "a blink out of focus (under a second) is not a put-on");
                linked = true;
                r.Tick(12f);
                Assert.AreEqual(2, centred, "the first board link: centred again");
                StringAssert.Contains("linked", r.LastReason);
                linked = false;
                r.Tick(13f);
                linked = true;
                r.Tick(14f);
                Assert.AreEqual(2, centred, "only after the first link of the Play");
                r.PutOn();
                Assert.AreEqual(3, centred, "the setup menu saw it lifted from rest and held like a head");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }
    }
}
