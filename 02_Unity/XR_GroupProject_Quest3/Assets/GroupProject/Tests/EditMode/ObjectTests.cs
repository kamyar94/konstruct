using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // The physical objects
    public class ObjectTests
    {
        static ObjectSpec Box() => ObjectLibrary.Create("box", new Vector3(0.40f, 0.30f, 0.30f), "Box", null);

        [Test]
        public void BoxGetsTheMarkersTheToolsGiveIt()
        {
            var box = Box();
            CollectionAssert.AreEqual(new[] { 100, 101, 102, 103, 104 }, box.markers.Select(m => m.id).ToArray());
            CollectionAssert.AreEqual(new[] { "top", "front", "back", "left", "right" }, box.markers.Select(m => m.face).ToArray());
            Assert.That(box.markers.All(m => Mathf.Approximately(m.size, 0.14f)));
            Assert.That((box.markers[1].Center - new Vector3(0f, 0.15f, -0.15f)).magnitude, Is.LessThan(1e-5f));
            Assert.AreEqual(2, box.grab.Count);
        }

        [Test]
        public void CodesAreNotSharedAndNeverTheBoardsOwn()
        {
            var a = Box();
            var b = ObjectLibrary.Create("crate", null, null, new[] { a });
            var ids = a.markers.Concat(b.markers).Select(m => m.id).ToList();
            Assert.AreEqual(ids.Count, ids.Distinct().Count());
            Assert.That(ids.All(i => i >= ObjectLibrary.FirstId && i <= ObjectLibrary.LastId));
            Assert.AreNotEqual(a.id, b.id);
        }

        [Test]
        public void MarkersFitTheirFacesAndThePaper()
        {
            foreach (var k in ObjectLibrary.Kinds)
            {
                var o = ObjectLibrary.Create(k.Key, null, null, null);
                Assert.That(o.markers.Count, Is.GreaterThan(0), k.Key);
                foreach (var m in o.markers)
                {
                    Assert.That(m.size, Is.LessThanOrEqualTo(ObjectLibrary.MaxPrint));
                    if (m.face == "flag") continue;
                    Vector2 e = ObjectLibrary.FaceExtent(o.Size, m.face);
                    Assert.That(m.size * (1f + 2f * ObjectLibrary.Quiet), Is.LessThanOrEqualTo(Mathf.Min(e.x, e.y) + 1e-5f), k.Key + " " + m.face);
                }
            }
        }

        [Test]
        public void ResizingKeepsTheCodes()
        {
            var box = Box();
            var before = box.markers.Select(m => m.id).ToArray();
            box.Size = new Vector3(0.30f, 0.20f, 0.20f);
            ObjectLibrary.LayMarkers(box, null);
            CollectionAssert.AreEqual(before, box.markers.Select(m => m.id).ToArray());
            Assert.That(box.markers.All(m => m.size < 0.14f));
        }

        [Test]
        public void ObjectsFileRoundTrip()
        {
            string path = Path.Combine(Path.GetTempPath(), "xre_objects_test.json");
            try
            {
                var f = new ObjectFile();
                f.objects.Add(Box());
                ObjectStore.Save(f, path);
                var back = ObjectStore.Load(path);
                Assert.AreEqual(1, back.objects.Count);
                Assert.AreEqual(5, back.objects[0].markers.Count);
                Assert.AreEqual(ObjectLibrary.Dictionary, back.dictionary);
                StringAssert.Contains("\"normal\"", File.ReadAllText(path));
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [Test]
        public void ServiceAnswerParses()
        {
            const string json = "{\"t\": 1.5, \"status\": \"1 of 1 object(s) tracked by 3 placed camera(s)\", \"active\": true, \"lease\": false, " +
                                "\"cameras\": [{\"name\": \"Kinect colour\", \"index\": 1, \"source\": \"kinect:color\", \"state\": \"ready\", \"placed\": true, \"why\": \"\", \"markers\": [102], \"age_ms\": 40, \"fps\": 12.0, \"focal\": 529.3}], " +
                                "\"objects\": [{\"id\": \"box_1\", \"name\": \"Box\", \"state\": \"tracked\", \"p\": [0.0, -0.54, 1.45], \"q\": [0.0, 0.99, 0.0, 0.1], \"age_s\": 0.0, \"cameras\": 3, \"markers\": 7, \"rms_px\": 0.5, \"seen\": [100, 101, 102], \"speed\": 0.0}]}";
            var m = JsonUtility.FromJson<ObjectsMessage>(json);
            Assert.AreEqual(1, m.objects.Count);
            Assert.IsTrue(m.objects[0].Tracked);
            Assert.AreEqual(new Vector3(0f, -0.54f, 1.45f), m.objects[0].Position);
            Assert.AreEqual(3, m.objects[0].cameras);
            CollectionAssert.AreEqual(new[] { 102 }, m.cameras[0].markers);
        }

        // The same pose as 03_Tools/ObjectMarkers computes it
        [Test]
        public void TrainerFrameAgreesWithTheTools()
        {
            var q = new Quaternion(0.14615f, 0.34103f, -0.09744f, 0.9235f);
            var p = new Vector3(0.1f, -0.4f, 1.6f);
            var local = new Vector3(0.2f, 0.15f, -0.1f);
            Vector3 kinectPoint = new Vector3(-0.03149f, -0.24167f, 1.42638f);
            Vector3 unity = q * local + KinectCalibration.ToUnity(p);
            Assert.That((unity - KinectCalibration.ToUnity(kinectPoint)).magnitude, Is.LessThan(2e-4f));
        }

        [Test]
        public void TrackingSpaceRoundTrip()
        {
            var cal = new KinectCalibration { rotation = Quaternion.Euler(3f, 170f, -2f), translation = new Vector3(0.3f, 0.55f, 2.1f) };
            var p = new Vector3(0.12f, -0.5f, 1.4f);
            var q = Quaternion.Euler(10f, 40f, 5f);
            var pose = ObjectFrames.ToTracking(cal, p, q);
            ObjectFrames.FromTracking(cal, pose, out var p2, out var q2);
            Assert.That((p2 - p).magnitude, Is.LessThan(1e-5f));
            Assert.That(Quaternion.Angle(q, q2), Is.LessThan(0.01f));
            var sensor = new GameObject("Sensor").transform;
            try
            {
                sensor.SetPositionAndRotation(new Vector3(0f, 0.53f, 1.9f), Quaternion.Euler(0f, 180f, 0f));
                var w = ObjectFrames.ViaSensor(sensor, p, q);
                ObjectFrames.FromSensor(sensor, w, out var p3, out var q3);
                Assert.That((p3 - p).magnitude, Is.LessThan(1e-5f));
                Assert.That(Quaternion.Angle(q, q3), Is.LessThan(0.01f));
            }
            finally
            {
                Object.DestroyImmediate(sensor.gameObject);
            }
        }

        [Test]
        public void FigureFrameMatchesTheFigure()
        {
            var joints = new Vector3[KJ.Count];
            var floor = new Vector4(0f, 1f, 0f, 0.54f);
            var g = new Ground(floor, joints);
            var spine = new Vector3(0.05f, 0.4f - 0.54f, 1.9f);
            var p = new Vector3(0.25f, -0.54f, 1.5f);
            ObjectFrames.ToFigure(p, Quaternion.identity, spine, g, false, out var plain, out var r1, out var s1);
            ObjectFrames.ToFigure(p, Quaternion.identity, spine, g, true, out var mirrored, out var r2, out var s2);
            Assert.That(Mathf.Abs(plain.y), Is.LessThan(1e-5f), "on the floor");
            Assert.That(plain.z, Is.EqualTo(-0.4f).Within(1e-5f));
            Assert.That(plain.x, Is.EqualTo(-0.2f).Within(1e-5f), "as SkeletonView: x turned round when not mirrored");
            Assert.That(mirrored.x, Is.EqualTo(0.2f).Within(1e-5f));
            Assert.AreEqual(Vector3.one, s1);
            Assert.AreEqual(new Vector3(-1f, 1f, 1f), s2);
            Assert.That(Quaternion.Angle(r1, Quaternion.identity), Is.LessThan(0.01f));
        }

        [Test]
        public void HandsHoldingTheBox()
        {
            var box = Box();
            var p = new Vector3(0f, -0.2f, 1.5f);
            var q = Quaternion.identity;
            Assert.IsTrue(TrainingObjects.NearObject(box, p, q, new Vector3(0.25f, -0.05f, 1.5f)));
            Assert.IsFalse(TrainingObjects.NearObject(box, p, q, new Vector3(0.6f, -0.05f, 1.5f)));
            Assert.IsTrue(ObjectFrames.HandFrame(new Vector3(0.2f, 0f, 1.5f), new Vector3(-0.2f, 0f, 1.5f), Vector3.up, out var c, out var frame));
            Assert.That((c - new Vector3(0f, 0f, 1.5f)).magnitude, Is.LessThan(1e-5f));
            Assert.That((frame * Vector3.right - Vector3.right).magnitude, Is.LessThan(1e-4f));
        }

        [Test]
        public void StepMovementFileAndPlayback()
        {
            var step = new StepObjects();
            step.Objects.Add(Box());
            for (int i = 0; i <= 30; i++)
            {
                float t = i / 10f;
                step.Frames.Add(new ObjectTrackFrame
                {
                    t = t, id = "box_1", state = 1, p = new Vector3(0f, -0.54f + 0.2f * t, 1.45f), q = Quaternion.Euler(0f, 30f * t, 0f),
                    spine = new Vector3(0f, -0.1f * t, 1.9f), left = new Vector3(0.2f, -0.3f + 0.1f * t, 1.5f), right = new Vector3(-0.2f, -0.3f + 0.1f * t, 1.5f),
                    hands = i > 10, handP = new Vector3(0f, -0.1f, 0.05f), handQ = Quaternion.identity,
                });
            }
            string dir = Path.Combine(Path.GetTempPath(), "xre_objects_tutorial");
            try
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
                TutorialObjectsFile.Save(dir, new Dictionary<int, StepObjects> { { 0, step } });
                Assert.IsTrue(File.Exists(Path.Combine(dir, "objects.json")));
                Assert.IsTrue(File.Exists(Path.Combine(dir, "steps", "step_01_objects.csv")));
                var back = TutorialObjectsFile.Load(dir);
                Assert.IsTrue(back.ContainsKey(0));
                var s = back[0];
                Assert.AreEqual(31, s.Frames.Count);
                Assert.AreEqual("box_1", s.Objects[0].id);
                Assert.That(s.Duration, Is.EqualTo(3f).Within(1e-4f));
                Assert.IsTrue(s.Sample("box_1", 1.55f, out var a, out var b, out float share));
                Assert.That(a.t, Is.EqualTo(1.5f).Within(1e-4f));
                Assert.That(share, Is.EqualTo(0.5f).Within(1e-3f));
                Assert.IsTrue(b.hands);
                int last = -1;
                float when = s.MatchTime(new Vector3(0f, -0.2f, 1.9f), new Vector3(0.2f, -0.1f, 1.5f), new Vector3(-0.2f, -0.1f, 1.5f), ref last);
                Assert.That(when, Is.EqualTo(2f).Within(0.051f));
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Test]
        public void ObjectViewHasItsMarkersAndGrabPoints()
        {
            var v = ObjectView.Create(null, Box());
            try
            {
                Assert.IsNotNull(v.Collider);
                Assert.AreEqual(5, v.transform.Find("Markers").childCount);
                Assert.AreEqual(2, v.transform.Find("Grab Points").childCount);
                var front = v.transform.Find("Markers/Marker 101");
                Assert.That((front.localPosition - new Vector3(0f, 0.15f, -0.1515f)).magnitude, Is.LessThan(1e-4f));
                Assert.That(Vector3.Dot(front.rotation * Vector3.back, Vector3.back), Is.GreaterThan(0.99f));
            }
            finally
            {
                Object.DestroyImmediate(v.gameObject);
            }
        }

        [Test]
        public void HeadsetPoseToUnity()
        {
            var m = new float[] { 1, 0, 0, 0.1f, 0, 1, 0, 1.6f, 0, 0, 1, 0.3f };
            var p = HeadsetCamera.ToUnity(m);
            Assert.That((p.position - new Vector3(0.1f, 1.6f, -0.3f)).magnitude, Is.LessThan(1e-5f));
            Assert.That(Quaternion.Angle(p.rotation, Quaternion.identity), Is.LessThan(0.01f));
            var left = new float[] { 0, 0, 1, 0, 0, 1, 0, 0, -1, 0, 0, 0 };
            Assert.That((HeadsetCamera.ToUnity(left).rotation * Vector3.forward - Vector3.left).magnitude, Is.LessThan(1e-4f));
        }

        [Test]
        public void TouchesMoveTheMarkersToWhereTheySit()
        {
            var box = Box();
            var turn = Quaternion.Euler(0f, 160f, 0f);
            var at = new Vector3(0.05f, -0.54f, 1.45f);
            Vector3 Kinect(Vector3 local) => KinectCalibration.ToUnity(turn * local + KinectCalibration.ToUnity(at));
            var real = box.markers.ToDictionary(m => m.id, m => m.id == 101 ? m.Center + new Vector3(0.03f, 0.02f, 0f) : m.Center);
            var touches = real.ToDictionary(kv => kv.Key, kv => Kinect(kv.Value));
            int moved = MarkerTouch.Apply(box, touches, null, out float rms, out string refused);
            Assert.AreEqual(5, moved);
            Assert.AreEqual("", refused);
            var front = box.markers.First(m => m.id == 101);
            var top = box.markers.First(m => m.id == 100);
            Assert.That((front.Center - real[101]).magnitude, Is.LessThan(0.002f));
            Assert.That(Mathf.Abs(front.Center.z - (-0.15f)), Is.LessThan(1e-4f), "kept on its face");
            Assert.That((top.Center - real[100]).magnitude, Is.LessThan(0.002f));
            Assert.That(rms, Is.LessThan(0.002f), "the others agree");
            Assert.IsNotEmpty(front.touched);
            var far = new Dictionary<int, Vector3>(touches) { [102] = Kinect(new Vector3(0.6f, 0.1f, 0.6f)) };
            MarkerTouch.Apply(Box(), far, null, out _, out refused);
            Assert.AreEqual("Code 102", refused);
        }

        [Test]
        public void WeightGivesTheLoadScore()
        {
            var step = new StepObjects();
            var a = Box();
            a.weight_kg = 7f;
            var b = ObjectLibrary.Create("crate", null, null, new[] { a });
            b.weight_kg = 12f;
            b.shock = true;
            step.Objects.Add(a);
            Assert.AreEqual(1, TaskLoad.RebaScore(TrainingObjects.LoadOfStep(step)));
            step.Objects.Add(b);
            var load = TrainingObjects.LoadOfStep(step);
            Assert.AreEqual(12f, load.Kg);
            Assert.IsTrue(load.Shock);
            Assert.AreEqual(3, TaskLoad.RebaScore(load));
            Assert.IsFalse(TrainingObjects.LoadOfStep(new StepObjects()).Known);
            string json = JsonUtility.ToJson(b);
            StringAssert.Contains("\"weight_kg\":12", json);
        }

        [Test]
        public void ReachAlongTheFloor()
        {
            float r = TrainingObjects.Reach(new Vector3(0f, 0f, 1.9f), new Vector3(0f, -0.5f, 1.5f), Quaternion.identity, new Vector3(0.4f, 0.3f, 0.3f), Vector3.up);
            Assert.That(r, Is.EqualTo(0.4f).Within(1e-4f));
        }

        [Test]
        public void PrintedMarkersGoOnTheirSides()
        {
            var set = new PrintedSet { name = "Box markers", file = "box_markers_letter_1page.pdf", made = "2026-11-24 13:10:00" };
            string[] faces = { "top", "front", "back", "left", "right" };
            for (int i = 0; i < 5; i++) set.markers.Add(new PrintedMarker { id = 100 + i, face = faces[i], size = 0.06f });
            Assert.AreEqual("codes 100 to 104", set.Codes);
            Assert.AreEqual("60 mm", set.Sizes);
            var box = ObjectLibrary.Create("box", new Vector3(0.225f, 0.295f, 0.185f), "Box", null);
            ObjectLibrary.UseMarkers(box, set.markers);
            Assert.AreEqual(5, box.markers.Count);
            var front = box.markers.First(m => m.id == 101);
            Assert.AreEqual("front", front.face);
            Assert.That((front.Center - new Vector3(0f, 0.1475f, -0.0925f)).magnitude, Is.LessThan(1e-4f));
            Assert.That(box.markers.All(m => Mathf.Approximately(m.size, 0.06f)));
            ObjectLibrary.UseMarkers(box, new[] { new PrintedMarker { id = 300, size = 0.1f }, new PrintedMarker { id = 301, face = "top", size = 0.1f } });
            Assert.AreEqual("top", box.markers.First(m => m.id == 301).face);
            Assert.AreEqual("front", box.markers.First(m => m.id == 300).face);
        }

        [Test]
        public void SeenMarkersAndFitParse()
        {
            const string json = "{\"t\": 1, \"status\": \"\", \"active\": true, \"lease\": true, \"cameras\": [], \"objects\": [], " +
                                "\"markers_seen\": [{\"id\": 101, \"size\": 0.06, \"size_seen\": 0.059, \"pixels\": 31.5, \"p\": [0.0, -1.1, 1.6], " +
                                "\"q\": [0.0, 0.0, 0.0, 1.0], \"cameras\": 2, \"rms_px\": 0.4, \"placed\": true, \"object\": \"box_1\", \"face\": \"front\"}]}";
            var m = JsonUtility.FromJson<ObjectsMessage>(json);
            Assert.AreEqual(1, m.markers_seen.Count);
            var s = m.markers_seen[0];
            Assert.AreEqual("box_1", s.@object);
            Assert.AreEqual(2, s.cameras);
            Assert.That(s.size_seen, Is.EqualTo(0.059f).Within(1e-5f));
            const string fit = "{\"ok\": true, \"message\": \"Fitted to 3 markers: within 2 mm of their sides and 3 degrees.\", \"seen\": [100, 101, 103], " +
                               "\"used\": [100, 101, 103], \"relabelled\": [103], \"worst_mm\": 2.0, \"worst_deg\": 3.0, \"sizes_seen_mm\": [{\"id\": 101, \"mm\": 59.0}], " +
                               "\"pixels\": [{\"id\": 101, \"px\": 31.0}], \"markers\": [{\"id\": 103, \"size\": 0.06, \"face\": \"right\", \"center\": [0.11, 0.15, 0.0], " +
                               "\"normal\": [1.0, 0.0, 0.0], \"up\": [0.0, 1.0, 0.0], \"label\": \"\"}]}";
            var r = JsonUtility.FromJson<FitResult>(fit);
            Assert.IsTrue(r.ok);
            CollectionAssert.AreEqual(new[] { 103 }, r.relabelled);
            Assert.AreEqual("right", r.markers[0].face);
            Assert.AreEqual(59f, r.sizes_seen_mm[0].mm);
        }

        [Test]
        public void HandledBoxJoinsTheRecording()
        {
            var box = new ObjectSpec { id = TrainingObjects.SceneBoxId, name = "Box", kind = "box", Size = new Vector3(0.4f, 0.3f, 0.3f) };
            var still = new HandledObject(box);
            for (int i = 0; i <= 60; i++) still.Add(new ObjectTrackFrame { t = i / 30f, id = box.id, state = 1, p = new Vector3(0f, -0.5f, 1.5f) });
            Assert.IsFalse(still.Joins);
            var held = new HandledObject(box);
            for (int i = 0; i <= 15; i++) held.Add(new ObjectTrackFrame { t = i / 30f, id = box.id, state = 1, held = 2, p = new Vector3(0f, -0.5f, 1.5f) });
            Assert.That(held.HeldSeconds, Is.EqualTo(0.5f).Within(0.01f));
            Assert.IsTrue(held.Joins);
            var moved = new HandledObject(box);
            for (int i = 0; i <= 10; i++) moved.Add(new ObjectTrackFrame { t = i / 30f, id = box.id, state = 1, p = new Vector3(0f, -0.5f + 0.02f * i, 1.5f) });
            Assert.IsTrue(moved.Joins);
            var unseen = new HandledObject(box);
            unseen.Add(new ObjectTrackFrame { t = 0f, id = box.id, state = 0, held = 3 });
            Assert.IsFalse(unseen.Joins);
        }

        [Test]
        public void HeldByTheGripsIsKeptInTheFile()
        {
            var step = new StepObjects();
            step.Frames.Add(new ObjectTrackFrame { t = 0.5f, id = "scene_box", state = 1, held = 3, p = new Vector3(0f, -0.5f, 1.5f), q = Quaternion.identity });
            string path = Path.Combine(Path.GetTempPath(), "xre_held_test.csv");
            try
            {
                StepObjects.WriteFrames(path, step.Frames);
                var back = StepObjects.ReadFrames(path);
                Assert.AreEqual(1, back.Count);
                Assert.AreEqual(3, back[0].held);
                StringAssert.EndsWith(",held,hand", File.ReadLines(path).First());
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [Test]
        public void KinectColourCameraPlacement()
        {
            var r = RoomCameraView.ReadPlacement("Kinect colour", 960);
            if (!r.ok) Assert.Ignore("No camera placement saved here.");
            Assert.That(r.focal, Is.InRange(480f, 580f));
            Assert.That(Mathf.Abs(r.R[2, 2]), Is.GreaterThan(0.9f), "the colour camera looks along the Kinect's view");
        }
    }
}
