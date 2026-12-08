using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // A recorded box goes with the performer's hands in playback
    public class ObjectHoldTests
    {
        static readonly Vector3 Up = Vector3.up;

        static readonly Quaternion Off = Quaternion.Euler(0f, 89f, 0f);
        static readonly Vector3 Shift = new Vector3(0.85f, 0f, 0.3f);
        static Vector3 K(Vector3 tracking) => Off * tracking + Shift;

        [Test]
        public void HoldFromTheWandsWhateverThePlacement()
        {
            Vector3 gl = new Vector3(-0.2f, 1.0f, 0.5f), gr = new Vector3(0.2f, 1.0f, 0.5f), head = new Vector3(0f, 1.55f, 0f);
            var box = new Pose(new Vector3(0f, 0.9f, 0.62f), Quaternion.Euler(0f, 10f, 0f));
            var f = new ObjectTrackFrame { state = 1, p = new Vector3(5f, 5f, 5f), q = Quaternion.identity };
            Assert.IsTrue(ObjectHolds.FromWands(f, 3, gl, gr, head, box, K(gl), K(gr), K(head), Up, true));
            Assert.IsTrue(f.hands);
            Assert.AreEqual(ObjectHolds.Both, f.hand);
            Assert.That((f.handP - new Vector3(0f, -0.1f, 0.12f)).magnitude, Is.LessThan(1e-4f), f.handP.ToString("F4"));
            Vector3 p = KinectCalibration.ToUnity(f.p);
            Assert.That((p - K(box.position)).magnitude, Is.LessThan(1e-4f));
            Assert.That(Quaternion.Angle(f.q, Off * box.rotation), Is.LessThan(0.01f));

            var one = new ObjectTrackFrame { state = 1 };
            var hanging = new Pose(gr + new Vector3(0f, -0.25f, 0f), Quaternion.identity);
            Assert.IsTrue(ObjectHolds.FromWands(one, 2, null, gr, head, hanging, K(gl), K(gr), K(head), Up, true));
            Assert.AreEqual(ObjectHolds.Right, one.hand);
            Assert.That((one.handP - new Vector3(0f, -0.25f, 0f)).magnitude, Is.LessThan(1e-4f));
            Assert.That((KinectCalibration.ToUnity(one.p) - K(hanging.position)).magnitude, Is.LessThan(1e-4f));
            // Not held, or the hand that holds not found
            Assert.IsFalse(ObjectHolds.FromWands(new ObjectTrackFrame(), 0, gl, gr, head, box, gl, gr, head, Up, true));
            Assert.IsFalse(ObjectHolds.FromWands(new ObjectTrackFrame(), 3, gl, null, head, box, gl, gr, head, Up, true));
        }

        // A lift recorded at 30 frames a second
        static List<ObjectTrackFrame> Lift(out Vector3 pickedAt, out Vector3 putAt)
        {
            var frames = new List<ObjectTrackFrame>();
            Vector3 wrong = new Vector3(1.2f, 0f, 2.6f);           // Kinect space, Unity's axes
            pickedAt = putAt = Vector3.zero;
            for (int i = 0; i <= 120; i++)
            {
                float t = i / 30f;
                var f = new ObjectTrackFrame { t = t, id = "scene_box", state = 1, q = Quaternion.identity };
                bool held = t >= 1f && t <= 3f && !(t > 2.0f && t < 2.2f);
                float lift = t < 1f || t > 3f ? 0f : Mathf.Sin((t - 1f) / 2f * Mathf.PI);
                Vector3 hands = new Vector3(0f, 0.4f + 0.6f * lift, 2.0f);
                if (held)
                {
                    f.hands = true;
                    f.hand = ObjectHolds.Both;
                    f.handP = new Vector3(0f, -0.1f, 0.12f);
                    f.handQ = Quaternion.identity;
                    var frame = Quaternion.LookRotation(Vector3.back, Vector3.up);   // the body faces the Kinect
                    f.p = KinectCalibration.ToUnity(hands + frame * f.handP);
                    f.q = frame;
                    if (Mathf.Abs(t - 1f) < 1e-4f) pickedAt = hands + frame * f.handP;
                    if (Mathf.Abs(t - 3f) < 1e-4f) putAt = hands + frame * f.handP;
                }
                else f.p = KinectCalibration.ToUnity(wrong + new Vector3(0f, 0f, t > 3f ? 0.3f : 0f));
                if (i == 110) { f.hands = true; f.handP = new Vector3(0.5f, 0.5f, 0.5f); }
                frames.Add(f);
            }
            return frames;
        }

        [Test]
        public void RecordingSettlesTheHold()
        {
            var f = Lift(out var pickedAt, out var putAt);
            ObjectHolds.Settle(f, true);
            Assert.IsTrue(f.Where(x => x.t > 2.0f && x.t < 2.2f).All(x => x.hands), "a 0.2 s break in the hold is one hold");
            Assert.IsFalse(f[110].hands, "a lone flicker of a hold is none");
            foreach (var x in f.Where(x => x.t < 0.95f)) Assert.That((KinectCalibration.ToUnity(x.p) - pickedAt).magnitude, Is.LessThan(1e-3f), $"t {x.t}");
            foreach (var x in f.Where(x => x.t > 3.05f)) Assert.That((KinectCalibration.ToUnity(x.p) - putAt).magnitude, Is.LessThan(1e-3f), $"t {x.t}");
            var real = Lift(out _, out _);
            ObjectHolds.Settle(real, false);
            Assert.That((KinectCalibration.ToUnity(real[0].p) - new Vector3(1.2f, 0f, 2.6f)).magnitude, Is.LessThan(1e-4f));
        }

        [Test]
        public void PlaybackCarriesTheBoxWithTheHands()
        {
            var f = Lift(out _, out _);
            ObjectHolds.Settle(f, true);
            var step = new StepObjects();
            step.Frames.AddRange(f);
            for (float t = 1.05f; t < 2.95f; t += 0.1f)
            {
                Assert.IsTrue(step.Sample("scene_box", t, out var a, out var b, out float share));
                float lift = Mathf.Sin((t - 1f) / 2f * Mathf.PI);
                Vector3 l = new Vector3(-0.25f, 0.5f + 0.7f * lift, 0.3f), r = new Vector3(0.25f, 0.5f + 0.7f * lift, 0.3f), neck = new Vector3(0f, 1.4f, 0f);
                Assert.IsTrue(ObjectHolds.OnFigure(a, b, share, l, r, neck, out var p, out var q), $"held at {t:0.00} s");
                Assert.That((p - ((l + r) / 2f + new Vector3(0f, -0.1f, 0.12f))).magnitude, Is.LessThan(1e-3f), $"t {t:0.00}");
            }
            Assert.IsTrue(step.Sample("scene_box", 0.5f, out var a0, out var b0, out float s0));
            Assert.IsFalse(ObjectHolds.OnFigure(a0, b0, s0, Vector3.left, Vector3.right, Vector3.back, out _, out _));
            Assert.IsTrue(step.Sample("scene_box", 3.6f, out var a1, out var b1, out float s1));
            Assert.IsFalse(ObjectHolds.OnFigure(a1, b1, s1, Vector3.left, Vector3.right, Vector3.back, out _, out _));
            var one = new ObjectTrackFrame { hands = true, hand = ObjectHolds.Left, handP = new Vector3(0f, -0.2f, 0f), handQ = Quaternion.identity };
            Vector3 hand = new Vector3(-0.3f, 0.8f, 0.2f);
            Assert.IsTrue(ObjectHolds.OnFigure(one, one, 0f, hand, Vector3.right, new Vector3(0f, 1.4f, 0f), out var hp, out _));
            Assert.That((hp - (hand + new Vector3(0f, -0.2f, 0f))).magnitude, Is.LessThan(1e-4f));
        }

        [Test]
        public void ATrysObjectsAreKeptWithIt()
        {
            var crate = new ObjectSpec { id = "crate_1", name = "Crate", kind = "crate", Size = new Vector3(0.4f, 0.3f, 0.3f) };
            var box = new ObjectSpec { id = "scene_box", name = "Box", kind = "box", Size = new Vector3(0.4f, 0.3f, 0.3f) };
            var untouched = new ObjectSpec { id = "box_1", name = "Box 1", kind = "box", matched = true, Size = new Vector3(0.225f, 0.18f, 0.295f) };
            var crateFrames = Enumerable.Range(0, 31).Select(i => new ObjectTrackFrame { t = i / 30f, id = "crate_1", state = 1, q = Quaternion.identity }).ToList();
            var lifted = new HandledObject(box);
            foreach (var f in Lift(out _, out _)) lifted.Add(f);
            var still = new HandledObject(untouched);
            for (int i = 0; i <= 30; i++) still.Add(new ObjectTrackFrame { t = i / 30f, id = "box_1", state = 1, q = Quaternion.identity });

            var tried = TrainingObjects.ComposeAttempt(new[] { crate }, crateFrames, new[] { lifted, still });
            CollectionAssert.AreEquivalent(new[] { "crate_1", "scene_box" }, tried.Objects.Select(o => o.id).ToArray());
            Assert.AreEqual(31, tried.Frames.Count(f => f.id == "crate_1"));
            var boxFrames = tried.Frames.Where(f => f.id == "scene_box").OrderBy(f => f.t).ToList();
            Assert.IsTrue(boxFrames.Where(f => f.t > 2.0f && f.t < 2.2f).All(f => f.hands), "its hold settled like a lesson's");
            Assert.IsFalse(tried.Frames.Any(f => f.id == "box_1"));
            string dir = Path.Combine(Path.GetTempPath(), "xre_try_" + System.Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                TutorialObjectsFile.Save(dir, new Dictionary<int, StepObjects> { [2] = tried });
                var back = TutorialObjectsFile.Load(dir);
                Assert.IsTrue(back.ContainsKey(2));
                Assert.AreEqual(tried.Frames.Count, back[2].Frames.Count);
                Assert.AreEqual(ObjectHolds.Both, back[2].Frames.First(f => f.id == "scene_box" && f.hands).hand);
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Test]
        public void TheHandIsKeptInTheFile()
        {
            var frames = new List<ObjectTrackFrame>
            {
                new ObjectTrackFrame { t = 0.5f, id = "scene_box", state = 1, hands = true, hand = ObjectHolds.Right, held = 2, q = Quaternion.identity, handQ = Quaternion.identity },
            };
            string path = Path.Combine(Path.GetTempPath(), "xre_hand_test.csv");
            try
            {
                StepObjects.WriteFrames(path, frames);
                Assert.AreEqual(ObjectHolds.Right, StepObjects.ReadFrames(path)[0].hand);
                var old = File.ReadAllLines(path).Select(line => line.Substring(0, line.LastIndexOf(','))).ToArray();
                File.WriteAllLines(path, old);
                Assert.AreEqual(ObjectHolds.Both, StepObjects.ReadFrames(path)[0].hand);
                Assert.AreEqual(2, StepObjects.ReadFrames(path)[0].held);
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }
    }
}
