using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Quest3.Tests
{
    public class TrainingAreaTests
    {
        static readonly Vector2[] Square = { new Vector2(0f, 0f), new Vector2(2f, 0f), new Vector2(2f, 2f), new Vector2(0f, 2f) };

        static float Area(Vector2[] p)
        {
            float a = 0f;
            for (int i = 0; i < p.Length; i++) a += p[i].x * p[(i + 1) % p.Length].y - p[(i + 1) % p.Length].x * p[i].y;
            return Mathf.Abs(a) / 2f;
        }

        [Test]
        public void TheHullHoldsEveryPointCounterClockwise()
        {
            var pts = new[] { new Vector2(0f, 0f), new Vector2(1f, 0.2f), new Vector2(2f, 0f), new Vector2(2f, 2f), new Vector2(1f, 1f), new Vector2(0f, 2f) };
            var h = TrainingArea.Hull(pts);
            Assert.AreEqual(4, h.Count);                                   // the inner points left out
            float signed = 0f;
            for (int i = 0; i < h.Count; i++) signed += h[i].x * h[(i + 1) % h.Count].y - h[(i + 1) % h.Count].x * h[i].y;
            Assert.Greater(signed, 0f);
        }

        [Test]
        public void TheAreaIsKeptInsideTheBoundary()
        {
            Assert.AreSame(Square, TrainingArea.Clip(Square, new Vector2[0]));
            var half = new[] { new Vector2(1f, -1f), new Vector2(1f, 3f), new Vector2(3f, 3f), new Vector2(3f, -1f) };
            var c = TrainingArea.Clip(Square, half);
            Assert.AreEqual(2f, Area(c), 1e-4f);
            foreach (var p in c) Assert.GreaterOrEqual(p.x, 1f - 1e-4f);
            var big = new[] { new Vector2(-5f, -5f), new Vector2(5f, -5f), new Vector2(5f, 5f), new Vector2(-5f, 5f) };
            Assert.AreEqual(4f, Area(TrainingArea.Clip(Square, big)), 1e-4f);
            var away = new[] { new Vector2(6f, 6f), new Vector2(7f, 6f), new Vector2(7f, 7f) };
            Assert.AreEqual(0, TrainingArea.Clip(Square, away).Length);
        }

        [Test]
        public void TheAreaGoesOutInTheCameraOffsetsAxesAsTheBoundaryDoes()
        {
            var o = TrainingArea.ToCameraOffset(new[] { new Vector2(0.4f, 0.3f), new Vector2(-0.2f, 2.6f) });
            Assert.AreEqual(new Vector2(0.4f, -0.3f), o[0]);
            Assert.AreEqual(new Vector2(-0.2f, -2.6f), o[1]);
        }

        [Test]
        public void TheAreaIsReadFromTheToolsFile()
        {
            string path = Path.Combine(Path.GetTempPath(), "training_area_test.json");
            try
            {
                File.WriteAllText(path, "{\"ok\": true, \"outline\": [[0.1, -0.5], [1.65, -0.5], [1.65, 2.05], [0.1, 2.05]], \"area_m2\": 2.2}");
                var a = TrainingArea.ReadArea(path);
                Assert.AreEqual(4, a.Length);
                Assert.AreEqual(1.65f, a[1].x, 1e-5f);
                Assert.AreEqual(2.05f, a[2].y, 1e-5f);
                File.WriteAllText(path, "{\"ok\": true, \"rectangle\": [[0.0, -0.6], [0.6, -0.6], [0.6, 2.8], [0.0, 2.8]], \"outline\": [[0.1, -0.5], [1.65, -0.5], [1.65, 2.05]]}");
                var r = TrainingArea.ReadArea(path);
                Assert.AreEqual(4, r.Length);
                Assert.AreEqual(2.8f, r[2].y, 1e-5f);
                File.WriteAllText(path, "{\"ok\": false, \"message\": \"Fewer than two room cameras are placed\"}");
                Assert.AreEqual(0, TrainingArea.ReadArea(path, out string why).Length);
                Assert.AreEqual("Fewer than two room cameras are placed", why);
                File.WriteAllText(path, "not json");
                Assert.AreEqual(0, TrainingArea.ReadArea(path).Length);
            }
            finally { File.Delete(path); }
            Assert.AreEqual(0, TrainingArea.ReadArea(path).Length);       // no file
        }

        [Test]
        public void TheYellowLineLiesOnTheRealFloorWhereTheAreaIs()
        {
            HeadsetLinkStatus.Reset();
            QuestSetup.Reset();
            var root = new GameObject("Scene");
            try
            {
                var offset = new GameObject("Camera Offset").transform;
                offset.SetParent(root.transform, false);
                offset.position = new Vector3(0.4f, 0f, -0.2f);
                offset.rotation = Quaternion.Euler(0f, 20f, 0f);
                var room = new GameObject("Training Room").transform;
                room.SetParent(root.transform, false);
                var view = root.AddComponent<RealRoomView>();
                view.Use(offset, room);
                QuestSetup.SetTrainingArea(new[] { new Vector2(0.1f, -0.5f), new Vector2(1.65f, -0.5f), new Vector2(1.65f, 2.05f), new Vector2(0.1f, 2.05f) });
                HeadsetLinkStatus.Active = true;
                HeadsetLinkStatus.SetSpace("s/0");
                view.Tick();
                var line = offset.Find("Training area (real room)");
                Assert.IsTrue(line == null || !line.gameObject.activeSelf, "no link: no line");

                double a = -62 * System.Math.PI / 180;
                var link = new Rigid { R = new[] { System.Math.Cos(a), 0, System.Math.Sin(a), 0, 1, 0, -System.Math.Sin(a), 0, System.Math.Cos(a) }, T = new[] { -2.3, 0.01, 1.7 } };
                HeadsetLinkStatus.SetLink(LinkFiles.FromRigid(link, "board", 0.005, "s/0"));
                view.Tick();
                line = offset.Find("Training area (real room)");
                Assert.IsNotNull(line);
                Assert.IsTrue(line.gameObject.activeSelf);
                var lr = line.GetComponent<LineRenderer>();
                Assert.AreEqual(4, lr.positionCount);
                Assert.IsTrue(lr.loop);
                var expect = new[] { new Vector3(0.1f, 0f, -0.5f), new Vector3(1.65f, 0f, -0.5f), new Vector3(1.65f, 0f, 2.05f), new Vector3(0.1f, 0f, 2.05f) };
                for (int i = 0; i < 4; i++)
                {
                    var p = offset.InverseTransformPoint(line.TransformPoint(lr.GetPosition(i)));
                    Assert.Less(Vector2.Distance(new Vector2(p.x, p.z), new Vector2(expect[i].x, expect[i].z)), 1e-4f, "corner " + i);
                    Assert.That(p.y, Is.InRange(0f, 0.01f), "corner " + i);
                }

                QuestSetup.SetRealRoom(false);
                view.Tick();
                Assert.IsFalse(line.gameObject.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(root);
                HeadsetLinkStatus.Reset();
                QuestSetup.Reset();
            }
        }
    }
}
