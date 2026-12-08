using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // The AR scene's geometry
    public class ArProjectionTests
    {
        static readonly float[][] CamToHead =
        {
            new[] { 0.999717f, 0.004742f, -0.023317f, 0.032522f, -0.004963f, 0.999943f, -0.009414f, 0f, 0.023271f, 0.009527f, 0.999684f, -0.05f },
            new[] { 0.999932f, -0.000568f, -0.011675f, -0.032391f, 0.000397f, 0.999906f, -0.014641f, 0.000434f, 0.011682f, 0.014636f, 0.999838f, -0.05146f },
        };
        static readonly Vector2[] Focal = { new Vector2(273.42f, 273.313f), new Vector2(273.248f, 273.42f) };
        static readonly Vector2[] Centre = { new Vector2(613.699f, 460.327f), new Vector2(613.397f, 461.003f) };

        static Matrix4x4 M34(float[] m)
        {
            var r = Matrix4x4.identity;
            for (int i = 0; i < 12; i++) r[i / 4, i % 4] = m[i];
            return r;
        }

        // The head 1.6 m up, 1.3 m back, looking 50 degrees down
        static Matrix4x4 Head()
        {
            float a = -50f * Mathf.Deg2Rad;
            return M34(new[] { 1f, 0f, 0f, 0f, 0f, Mathf.Cos(a), -Mathf.Sin(a), 1.6f, 0f, Mathf.Sin(a), Mathf.Cos(a), 1.3f });
        }

        [Test]
        public void PicturePlacesMatchTheReader()
        {
            var points = new[] { new Vector3(0f, 0f, 0f), new Vector3(0.5f, 0f, -0.2f), new Vector3(-0.3f, 0.8f, 0.5f) };
            var expected = new[]
            {
                new[] { new Vector2(602.929f, 467.388f), new Vector2(675.061f, 489.449f), new Vector2(553.8f, 325.77f) },
                new[] { new Vector2(614.607f, 469.503f), new Vector2(687.393f, 492.062f), new Vector2(567.952f, 328.2f) },
            };
            for (int k = 0; k < 2; k++)
            {
                var w2c = ArProjection.WorldToCamera(Head() * M34(CamToHead[k]), Matrix4x4.identity);
                for (int i = 0; i < points.Length; i++)
                {
                    Vector3 px = ArProjection.Project(w2c, Focal[k], Centre[k], points[i]);
                    Assert.That(px.z, Is.GreaterThan(0f));
                    Assert.That(Vector2.Distance(new Vector2(px.x, px.y), expected[k][i]), Is.LessThan(0.05f), $"camera {k}, point {i}: {px}");
                }
            }
        }

        [Test]
        public void TrackingSpaceMovesThePictures()
        {
            var space = Matrix4x4.TRS(new Vector3(2f, 0f, 1f), Quaternion.Euler(0f, 90f, 0f), Vector3.one);
            var w2c = ArProjection.WorldToCamera(Head() * M34(CamToHead[0]), space);
            Vector3 px = ArProjection.Project(w2c, Focal[0], Centre[0], space.MultiplyPoint3x4(Vector3.zero));
            Assert.That(Vector2.Distance(new Vector2(px.x, px.y), new Vector2(602.929f, 467.388f)), Is.LessThan(0.05f));
        }

        [Test]
        public void EachCameraHasItsBlindBand()
        {
            var head = M34(new[] { 1f, 0f, 0f, 0f, 0f, 1f, 0f, 1.6f, 0f, 0f, 1f, 0f });
            var picture = new Vector2(1224f, 920f);
            Vector3 point = new Vector3(0f, 0.6f, 1.0f);
            float right = ArProjection.Inside(ArProjection.WorldToCamera(head * M34(CamToHead[0]), Matrix4x4.identity), Focal[0], Centre[0], picture, ArProjection.Valid(0, 0.66f), point);
            float left = ArProjection.Inside(ArProjection.WorldToCamera(head * M34(CamToHead[1]), Matrix4x4.identity), Focal[1], Centre[1], picture, ArProjection.Valid(1, 0.66f), point);
            Assert.That(right, Is.LessThan(0f));
            Assert.That(left, Is.GreaterThan(0.05f));
            Vector3 ahead = new Vector3(0f, 1.6f, 2f);
            Assert.That(ArProjection.Inside(ArProjection.WorldToCamera(head * M34(CamToHead[0]), Matrix4x4.identity), Focal[0], Centre[0], picture, ArProjection.Valid(0, 0.66f), ahead), Is.GreaterThan(0.3f));
            Assert.That(ArProjection.Inside(ArProjection.WorldToCamera(head * M34(CamToHead[1]), Matrix4x4.identity), Focal[1], Centre[1], picture, ArProjection.Valid(1, 0.66f), new Vector3(0f, 1.6f, -2f)), Is.LessThan(0f));
        }

        [Test]
        public void CameraPosesFromTheHead()
        {
            Pose p = ArProjection.ToUnity(M34(CamToHead[0]));
            Assert.That((p.position - new Vector3(0.032522f, 0f, 0.05f)).magnitude, Is.LessThan(1e-5f));
            Assert.That(Vector3.Angle(p.rotation * Vector3.forward, Vector3.forward), Is.LessThan(2f));
            Pose l = ArProjection.ToUnity(M34(CamToHead[1]));
            Assert.That(l.position.x, Is.LessThan(-0.03f));
            Assert.That(Vector3.Angle(l.rotation * Vector3.up, Vector3.up), Is.LessThan(2f), "the left camera given the head's way up");
        }

        [Test]
        public void LevelSurfaceUnderAPoint()
        {
            var table = new RoomPlane
            {
                Kind = "table", Normal = Vector3.up, Centre = new Vector3(1f, 0.75f, 2f),
                Outline = new[] { new Vector3(0.4f, 0.75f, 1.7f), new Vector3(1.6f, 0.75f, 1.7f), new Vector3(1.6f, 0.75f, 2.3f), new Vector3(0.4f, 0.75f, 2.3f) },
            };
            Assert.IsTrue(table.Over(new Vector3(1f, 1.2f, 2f)));
            Assert.IsFalse(table.Over(new Vector3(2f, 1.2f, 2f)));
            Assert.That(table.YAt(new Vector3(0.5f, 0f, 1.8f)), Is.EqualTo(0.75f).Within(1e-5f));
            var tilted = new RoomPlane { Normal = new Vector3(0f, 1f, 0.1f).normalized, Centre = new Vector3(0f, 0.5f, 0f) };
            Assert.That(tilted.YAt(new Vector3(0f, 0f, 1f)), Is.EqualTo(0.4f).Within(1e-4f));
        }

        [Test]
        public void ProjectionSurfaces()
        {
            var floor = ArProjection.FloorMesh(16f);
            Assert.AreEqual(4, floor.vertexCount);
            Assert.That(floor.bounds.size.x, Is.EqualTo(16f).Within(1e-4f));
            Assert.That(floor.bounds.size.y, Is.EqualTo(0f).Within(1e-6f));
            var sphere = ArProjection.SphereMesh(32, 16);
            foreach (var v in sphere.vertices) Assert.That(v.magnitude, Is.EqualTo(1f).Within(1e-4f));
            Object.DestroyImmediate(floor);
            Object.DestroyImmediate(sphere);
        }

        [Test]
        public void FrameTimeFigures()
        {
            var v = new List<float> { 11f, 10f, 12f, 30f, 11f };
            Assert.AreEqual(11f, ArFrameTiming.Median(v));
            Assert.AreEqual(30f, ArFrameTiming.Percentile(v, 1f));
            Assert.AreEqual(0f, ArFrameTiming.Median(new List<float>()));
        }

        [Test]
        public void ArSettingsDefaults()
        {
            var s = JsonUtility.FromJson<ArSettings>("{\"swap_eyes\": false, \"distance_m\": 30.0, \"layout\": \"auto\"}");
            Assert.IsTrue(s.full_size);
            Assert.AreEqual("exposure", s.capture_pose);
            Assert.AreEqual("steamvr", s.floor);
            Assert.IsTrue(s.kinect_surfaces);
            Assert.That(s.backdrop_m, Is.GreaterThan(2f));
            Assert.That(s.keep_seconds, Is.GreaterThanOrEqualTo(2f));
        }
    }
}
