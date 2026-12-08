using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    public class CalibrationTests
    {
        static readonly Quaternion TrueRotation = Quaternion.Euler(8f, 160f, 0f);
        static readonly Vector3 TrueTranslation = new Vector3(0.4f, 0.9f, 2.4f);

        static void MakePairs(int n, float noise, List<Vector3> kinect, List<Vector3> tracking)
        {
            var random = new System.Random(7);
            float N() => (float)(random.NextDouble() * 2 - 1) * noise;
            for (int i = 0; i < n; i++)
            {
                var k = new Vector3((float)(random.NextDouble() - 0.5) * 1.2f, (float)(random.NextDouble() - 0.5) * 1.0f, 2.0f + (float)random.NextDouble() * 0.6f);
                kinect.Add(KinectCalibration.ToUnity(k));
                tracking.Add(TrueRotation * KinectCalibration.ToUnity(k) + TrueTranslation + new Vector3(N(), N(), N()));
            }
        }

        [Test]
        public void RigidFitRecoversAKnownPoseExactly()
        {
            var a = new List<Vector3>();
            var b = new List<Vector3>();
            MakePairs(50, 0f, a, b);
            Assert.IsTrue(RigidFit.Solve(a, b, out var r, out var t, out var rms));
            Assert.Less(Quaternion.Angle(r, TrueRotation), 0.05f);
            Assert.Less(Vector3.Distance(t, TrueTranslation), 0.001f);
            Assert.Less(rms, 0.001f);
        }

        [Test]
        public void RigidFitToleratesTrackingNoise()
        {
            var a = new List<Vector3>();
            var b = new List<Vector3>();
            MakePairs(300, 0.03f, a, b);
            Assert.IsTrue(RigidFit.Solve(a, b, out var r, out var t, out var rms));
            Assert.Less(Quaternion.Angle(r, TrueRotation), 1.5f);
            Assert.Less(Vector3.Distance(t, TrueTranslation), 0.03f);
            Assert.Less(rms, 0.05f);
        }

        [Test]
        public void TooFewPointsFail()
        {
            Assert.IsFalse(RigidFit.Solve(new List<Vector3> { Vector3.zero, Vector3.one }, new List<Vector3> { Vector3.zero, Vector3.one }, out _, out _, out _));
        }

        [Test]
        public void SensorPoseAndSaveLoadRoundTrip()
        {
            var c = new KinectCalibration { rotation = TrueRotation, translation = TrueTranslation, rmsMetres = 0.03f, samples = 300, date = "test" };
            Assert.AreEqual(TrueTranslation, c.SensorPosition);
            Assert.Less(Vector3.Angle(c.SensorForward, TrueRotation * Vector3.forward), 0.01f);
            Vector3 ahead = c.ToTracking(new Vector3(0f, 0f, 2f));
            Assert.Less(Vector3.Distance(ahead, TrueTranslation + c.SensorForward * 2f), 0.001f);

            string path = Path.Combine(Path.GetTempPath(), "xre_calibration_test.json");
            c.Save(path);
            var back = KinectCalibration.Load(path);
            File.Delete(path);
            Assert.IsNotNull(back);
            Assert.Less(Quaternion.Angle(back.rotation, c.rotation), 0.01f);
            Assert.AreEqual(c.translation, back.translation);
            Assert.AreEqual("test", back.date);
        }
    }
}
