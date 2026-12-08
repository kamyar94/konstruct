using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Quest3.Tests
{
    // The setup menu in the headset
    public class HeadsetMenuPanelTests
    {
        readonly List<Object> made = new List<Object>();

        T Keep<T>(T o) where T : Object { made.Add(o); return o; }

        [TearDown]
        public void TearDown()
        {
            HeadsetMenuPanel.Picture = null;
            HeadsetMenuPanel.Wanted = null;
            HeadsetMenuPanel.Point = null;
            foreach (var o in made) if (o != null) Object.DestroyImmediate(o);
            made.Clear();
        }

        [Test]
        public void ItShowsInFrontWhileTheMenuWantsTheHeadsetAndGivesTheSceneBackAtLaunch()
        {
            var cam = Keep(new GameObject("Head")).AddComponent<Camera>();
            cam.transform.position = new Vector3(0f, 1.6f, 0f);
            cam.cullingMask = ~0;
            var room = Keep(new GameObject("Quest Room")).transform;
            var host = Keep(new GameObject("Rig")).AddComponent<HeadsetMenuPanel>();
            host.Setup(cam, room, null, null);
            var picture = Keep(new Texture2D(1600, 1000));
            bool wanted = true;
            var seen = new List<bool>();
            System.Action<bool> note = on => seen.Add(on);
            HeadsetMenuPanel.ShownChanged += note;
            try
            {
                HeadsetMenuPanel.Picture = () => picture;
                HeadsetMenuPanel.Wanted = () => wanted;
                host.Refresh();
                Assert.IsTrue(HeadsetMenuPanel.Shown);
                Keep(host.Panel.gameObject);
                Assert.That(Vector3.Distance(host.Panel.position, new Vector3(0f, 1.6f - HeadsetMenuPanel.BelowEyes, HeadsetMenuPanel.Distance)), Is.LessThan(1e-4f));
                Assert.That(host.Panel.localScale.x, Is.EqualTo(1.2f).Within(1e-5f));
                Assert.That(host.Panel.localScale.y, Is.EqualTo(0.75f).Within(1e-5f), "16:10");
                Assert.AreEqual(1 << 5, cam.cullingMask, "only the real room, the panel and the controllers");

                wanted = false;          // Launch VR
                host.Refresh();
                Assert.IsFalse(HeadsetMenuPanel.Shown);
                Assert.IsFalse(host.Panel.gameObject.activeInHierarchy, "the panel is hidden");
                Assert.AreEqual(~0, cam.cullingMask, "the training scene is back");
                CollectionAssert.AreEqual(new[] { true, false }, seen);
            }
            finally { HeadsetMenuPanel.ShownChanged -= note; }
        }

        [Test]
        public void RaysAndFingertipsLandWhereTheyPoint()
        {
            var panel = Keep(new GameObject("Panel")).transform;
            panel.position = new Vector3(0f, 1.45f, 0.9f);
            panel.rotation = Quaternion.LookRotation(Vector3.forward);
            panel.localScale = new Vector3(1.2f, 0.75f, 1f);

            Assert.IsTrue(HeadsetMenuPanel.RayToUv(panel, new Vector3(0.3f, 1.55f, 0f), Vector3.forward, out Vector2 uv, out float d));
            Assert.That(uv.x, Is.EqualTo(0.75f).Within(1e-4f), "right of centre is right on the picture");
            Assert.That(uv.y, Is.EqualTo(0.5f + 0.1f / 0.75f).Within(1e-4f), "above centre is up on the picture");
            Assert.That(d, Is.EqualTo(0.9f).Within(1e-4f));
            Assert.IsFalse(HeadsetMenuPanel.RayToUv(panel, new Vector3(0f, 1.45f, 2f), Vector3.back, out _, out _), "not from behind");
            Assert.IsFalse(HeadsetMenuPanel.RayToUv(panel, new Vector3(1f, 1.45f, 0f), Vector3.forward, out _, out _), "beside the panel");

            Assert.IsTrue(HeadsetMenuPanel.PokeToUv(panel, new Vector3(-0.6f + 0.12f, 1.45f - 0.375f + 0.075f, 0.9f - 0.005f), out uv, out float depth));
            Assert.That(uv.x, Is.EqualTo(0.1f).Within(1e-4f));
            Assert.That(uv.y, Is.EqualTo(0.1f).Within(1e-4f));
            Assert.That(depth, Is.EqualTo(0.005f).Within(1e-5f), "5 mm in front: under the press distance");
            Assert.Less(depth, HeadsetMenuPanel.PokePress);
        }

        [Test]
        public void AHeadIsHeldUprightAndAHeadsetOnAChairIsNot()
        {
            Assert.IsTrue(HeadsetMenuPanel.HeldLikeAHead(Quaternion.identity));
            Assert.IsTrue(HeadsetMenuPanel.HeldLikeAHead(Quaternion.Euler(20f, 90f, 5f)), "looking a little down, turned");
            Assert.IsFalse(HeadsetMenuPanel.HeldLikeAHead(Quaternion.Euler(70f, 0f, 0f)), "facing the floor, as on a chair");
            Assert.IsFalse(HeadsetMenuPanel.HeldLikeAHead(Quaternion.Euler(0f, 0f, 60f)), "lying on its side");
        }

        [Test]
        public void APinchIsReadFromAnyOfMetasSignalsOrTheFingertips()
        {
            Assert.IsFalse(HeadsetMenuPanel.PinchState(false, 0f, false, -1f), "nothing: no pinch");
            Assert.IsTrue(HeadsetMenuPanel.PinchState(false, 0f, true, -1f), "Meta's own index pinch");
            Assert.IsTrue(HeadsetMenuPanel.PinchState(false, 0.9f, false, -1f), "a strong pinch strength");
            Assert.IsTrue(HeadsetMenuPanel.PinchState(false, 0f, false, 0.012f), "thumb and index tips 1.2 cm apart");
            Assert.IsFalse(HeadsetMenuPanel.PinchState(false, 0.7f, false, 0.03f), "not yet begun");
            Assert.IsTrue(HeadsetMenuPanel.PinchState(true, 0.7f, false, 0.03f), "but held once begun");
            Assert.IsFalse(HeadsetMenuPanel.PinchState(true, 0.3f, false, 0.05f), "let go");
        }

        [Test]
        public void AFingertipPressHoldsThroughThePanelUntilTheFingerComesBack()
        {
            bool down = false;
            foreach (float depth in new[] { 0.06f, 0.03f, 0.012f })
                Assert.IsFalse(down = HeadsetMenuPanel.PokeState(down, depth), "nearing at " + depth);
            Assert.IsTrue(down = HeadsetMenuPanel.PokeState(down, 0.005f), "touching presses");
            Assert.IsTrue(down = HeadsetMenuPanel.PokeState(down, -0.04f), "pushed on through the panel: still pressed");
            Assert.IsTrue(down = HeadsetMenuPanel.PokeState(down, -0.09f), "far through: still pressed");
            Assert.IsTrue(down = HeadsetMenuPanel.PokeState(down, 0.015f), "coming back out");
            Assert.IsFalse(down = HeadsetMenuPanel.PokeState(down, 0.025f), "out past the release: the click lands");
            Assert.IsFalse(HeadsetMenuPanel.PokeState(false, -0.07f), "a finger coming from behind the panel never presses");
        }

        [Test]
        public void APressStaysOnItsButtonUnlessItDrags()
        {
            var size = new Vector2(1.2f, 0.75f);
            var press = new Vector2(0.5f, 0.5f);
            Assert.AreEqual(press, HeadsetMenuPanel.Steady(press, new Vector2(0.51f, 0.51f), size, HeadsetMenuPanel.SteadyMetres), "1 cm of wobble");
            var far = new Vector2(0.5f, 0.6f);
            Assert.AreEqual(far, HeadsetMenuPanel.Steady(press, far, size, HeadsetMenuPanel.SteadyMetres), "7.5 cm: a drag");
        }

        [Test]
        public void TheBarCatchesARayAroundIt()
        {
            var cam = Keep(new GameObject("Head")).AddComponent<Camera>();
            cam.transform.position = new Vector3(0f, 1.6f, 0f);
            var room = Keep(new GameObject("Quest Room")).transform;
            var host = Keep(new GameObject("Rig")).AddComponent<HeadsetMenuPanel>();
            host.Setup(cam, room, null, null);
            var picture = Keep(new Texture2D(1600, 1000));
            HeadsetMenuPanel.Picture = () => picture;
            HeadsetMenuPanel.Wanted = () => true;
            host.Refresh();
            Vector3 bar = host.Bar.position;
            Vector3 justAbove = bar + Vector3.up * 0.035f;          // 3.5 cm above the bar's middle
            Assert.IsFalse(HeadsetMenuPanel.RayToUv(host.Bar, new Vector3(justAbove.x, justAbove.y, 0f), Vector3.forward, out _, out _));
            Assert.IsTrue(HeadsetMenuPanel.RayToUv(host.BarZone, new Vector3(justAbove.x, justAbove.y, 0f), Vector3.forward, out _, out _),
                "but within the bar's catch zone");
        }

        [Test]
        public void APanelThatNeverNarrowedTheMaskNeverChangesIt()
        {
            var cam = Keep(new GameObject("Head")).AddComponent<Camera>();
            cam.cullingMask = ~0;
            var a = Keep(new GameObject("Rig A")).AddComponent<HeadsetMenuPanel>();
            a.Setup(cam, Keep(new GameObject("Room A")).transform, null, null);
            var picture = Keep(new Texture2D(1600, 1000));
            bool wanted = true;
            HeadsetMenuPanel.Picture = () => picture;
            HeadsetMenuPanel.Wanted = () => wanted;
            a.Refresh();                                  // panel A narrows the mask
            Assert.AreEqual(1 << 5, cam.cullingMask);
            var b = Keep(new GameObject("Rig B")).AddComponent<HeadsetMenuPanel>();
            b.Setup(cam, Keep(new GameObject("Room B")).transform, null, null);
            wanted = false;
            b.Refresh();
            Assert.AreNotEqual(0, cam.cullingMask, "the headset is never left seeing nothing");
            a.Refresh();
            Assert.AreEqual(~0, cam.cullingMask, "panel A gives back what it took");
        }

        [Test]
        public void TwoFingertipsOnThePanelScrollAndOneAlonePokes()
        {
            Assert.IsTrue(HeadsetMenuPanel.TwoFingers(0.005f, 0.008f, 0.02f), "index and middle tips touching, side by side");
            Assert.IsFalse(HeadsetMenuPanel.TwoFingers(0.005f, 0.04f, 0.03f), "the middle finger curled back: a poke");
            Assert.IsFalse(HeadsetMenuPanel.TwoFingers(0.005f, 0.008f, 0.06f), "the middle finger elsewhere on the panel");
            Assert.IsFalse(HeadsetMenuPanel.TwoFingers(0.2f, 0.008f, 0.02f), "the index tip far from the panel");
        }

        [Test]
        public void TheHandRaySteadiesTremorButFollowsAMove()
        {
            var f = new OneEuro(0.7f, 2.5f);
            var rng = new System.Random(7);
            float spreadIn = 0f, spreadOut = 0f;
            Vector3 last = Vector3.zero;
            for (int i = 0; i < 200; i++)
            {
                var shake = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, 0f) * 0.01f;   // 1 cm tremor
                var o = f.Next(shake, 1f / 72f);
                if (i > 20) { spreadIn += shake.magnitude; spreadOut += o.magnitude; }
                last = o;
            }
            Assert.Less(spreadOut, spreadIn * 0.5f, "tremor halved at least");
            Vector3 moved = Vector3.zero;
            for (int i = 0; i < 36; i++) moved = f.Next(new Vector3(0.3f, 0f, 0f), 1f / 72f);         // a 30 cm move, held half a second
            Assert.Greater(moved.x, 0.27f, "the ray keeps up with a real move");
        }

        [Test]
        public void AHandRayIsHeldWhereItPointedJustBeforeThePinch()
        {
            var hold = new PinchRayHold();
            Vector3 palm = Vector3.zero;
            // The ray points straight ahead until 1.0 s, then swings down as the fingers close
            Vector3 Aim(float t) => t < 1.0f ? Vector3.forward : Quaternion.Euler((t - 1.0f) * 200f, 0f, 0f) * Vector3.forward;
            Vector3 from = Vector3.zero, dir = Vector3.forward;
            for (float t = 0f; t < 1.06f; t += 1f / 72f) { from = palm; dir = Aim(t); hold.Next(t, ref from, ref dir, palm, false); }
            for (float t = 1.06f; t < 1.4f; t += 1f / 72f)
            {
                from = palm; dir = Aim(t);
                hold.Next(t, ref from, ref dir, palm + new Vector3(0f, 0.01f, 0f), true);
                Assert.Less(Vector3.Angle(dir, Vector3.forward), 3f, "held where it pointed before the pinch, at " + t);
            }
            Assert.IsTrue(hold.Held);
            from = palm; dir = Aim(1.4f);
            hold.Next(1.42f, ref from, ref dir, palm + new Vector3(0.1f, 0f, 0f), true);
            Assert.IsFalse(hold.Held, "a 10 cm move is a drag");
            Assert.Greater(Vector3.Angle(dir, Vector3.forward), 30f, "the ray follows the hand again");
            hold.Next(1.5f, ref from, ref dir, palm, false);
            Assert.IsFalse(hold.Held);
            Assert.IsTrue(PinchRayHold.Closing(false, 0.3f, -1f));
            Assert.IsTrue(PinchRayHold.Closing(false, 0f, 0.035f));
            Assert.IsFalse(PinchRayHold.Closing(false, 0.1f, 0.06f));
        }

        [Test]
        public void TheRayRunsFromTheIndexTipAlongTheFinger()
        {
            Assert.IsTrue(HandGestures.IndexRay(new Vector3(0f, 1f, 0.3f), new Vector3(0f, 1f, 0.38f), out Vector3 from, out Vector3 dir));
            Assert.AreEqual(new Vector3(0f, 1f, 0.38f), from, "from the fingertip");
            Assert.Less(Vector3.Angle(dir, Vector3.forward), 0.01f, "knuckle to tip");
            Assert.IsFalse(HandGestures.IndexRay(Vector3.one, Vector3.one, out _, out _), "no finger: no ray");
        }

        [Test]
        public void APinchOnAWindowsEdgeCarriesItAndInsidePresses()
        {
            Vector3 c = new Vector3(0f, 1.5f, 1f), r = Vector3.right, u = Vector3.up;
            var half = new Vector2(0.6f, 0.375f);
            Assert.IsTrue(HandGestures.InEdgeBand(c + new Vector3(0.63f, 0f, -0.03f), c, r, u, half), "3 cm beyond the right edge, 3 cm in front");
            Assert.IsTrue(HandGestures.InEdgeBand(c + new Vector3(0f, 0.36f, 0f), c, r, u, half), "1.5 cm inside the top edge");
            Assert.IsFalse(HandGestures.InEdgeBand(c + new Vector3(0.2f, 0.1f, 0f), c, r, u, half), "well inside: a press, not a carry");
            Assert.IsFalse(HandGestures.InEdgeBand(c + new Vector3(0.8f, 0f, 0f), c, r, u, half), "20 cm beyond the edge: nothing");
            Assert.IsFalse(HandGestures.InEdgeBand(c + new Vector3(0.63f, 0f, -0.2f), c, r, u, half), "20 cm in front: nothing");
            Assert.IsTrue(HandGestures.RayOnEdge(new Vector3(0.64f, 1.5f, 0f), Vector3.forward, c, r, u, half, out float d), "a ray on the edge band");
            Assert.That(d, Is.EqualTo(1f).Within(1e-4f));
            Assert.IsFalse(HandGestures.RayOnEdge(new Vector3(0.1f, 1.5f, 0f), Vector3.forward, c, r, u, half, out _), "a ray on the inside");
        }

        [Test]
        public void ThePointingHandIsClickedByTheOtherHandsPinch()
        {
            Assert.IsTrue(HandGestures.OtherHandClicks(true, true, false, false, false, false), "one points, the other pinches: a click");
            Assert.IsTrue(HandGestures.OtherHandClicks(true, true, true, true, false, false), "held while the click is down");
            Assert.IsFalse(HandGestures.OtherHandClicks(false, true, false, false, false, false), "nothing pointed at");
            Assert.IsFalse(HandGestures.OtherHandClicks(true, true, true, false, false, false), "a pinch already held when the ray arrived");
            Assert.IsFalse(HandGestures.OtherHandClicks(true, true, false, false, true, false), "the other hand on the window clicks for itself");
            Assert.IsFalse(HandGestures.OtherHandClicks(true, true, false, false, false, true), "the other hand is carrying a window");
        }

        [Test]
        public void TheCalibrateRingFillsFromTheTop()
        {
            var half = Keep(HeadsetMenuPanel.Ring(0.5f, 1f, 0.5f, 8));
            Assert.AreEqual((4 + 1) * 2, half.vertexCount, "half of 8 segments");
            Assert.That(half.vertices[1].y, Is.EqualTo(1f).Within(1e-5f), "it starts at the top");
            Assert.That(half.vertices[9].y, Is.EqualTo(-1f).Within(1e-5f), "half full ends at the bottom");
            Assert.Greater(half.vertices[5].x, 0.99f, "clockwise: a quarter in is on the right");
        }
    }
}
