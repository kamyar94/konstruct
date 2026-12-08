using System.Globalization;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    public class HeadsetAndTypingTests
    {
        [Test]
        public void TheBodyOrderKeepsItsCommas()
        {
            Assert.AreEqual("http://127.0.0.1:8452/body?order=combined_vr,combined,kinect",
                FusedBodySource.Address("http://127.0.0.1:8452/body", "combined_vr,combined,kinect"));
            Assert.AreEqual("http://x/body?a=1&order=cameras,kinect", FusedBodySource.Address("http://x/body?a=1", "cameras,kinect"));
        }

        static string Json(Matrix4x4 r, Vector3 t, string saved = "2026-11-12 01:45:28")
        {
            string F(float v) => v.ToString("0.######", CultureInfo.InvariantCulture);
            string Row(int i) => $"[{F(r[i, 0])}, {F(r[i, 1])}, {F(r[i, 2])}]";
            return $"{{\n  \"R\": [\n    {Row(0)},\n    {Row(1)},\n    {Row(2)}\n  ],\n  \"t\": [{F(t.x)}, {F(t.y)}, {F(t.z)}],\n  \"rms_m\": 0.0159,\n" +
                   $"  \"wand_hands\": \"as named\",\n  \"offsets\": {{\"hmd\": [-0.0188, -0.0582, 0.0309]}},\n  \"pairs\": 65,\n  \"saved\": \"{saved}\"\n}}";
        }

        [Test]
        public void HeadsetPlacementBecomesTheKinectCalibration()
        {
            var r = Matrix4x4.Rotate(Quaternion.Euler(4f, 152f, -3f));
            var t = new Vector3(-0.3f, -0.5f, 1.07f);
            var p = HeadsetPlacement.Parse(Json(r, t));
            Assert.IsNotNull(p);
            Assert.AreEqual(0.0159f, p.RmsMetres, 1e-6f);
            Assert.AreEqual("2026-11-12 01:45:28", p.Saved);
            var cal = p.ToCalibration();
            foreach (var kinect in new[] { new Vector3(0.1f, 0.4f, 1.9f), new Vector3(-0.6f, -0.3f, 2.4f), Vector3.zero })
            {
                Vector3 steamvr = r.transpose.MultiplyVector(kinect - t);
                Vector3 unity = new Vector3(steamvr.x, steamvr.y, -steamvr.z);
                Assert.Less((cal.ToTracking(kinect) - unity).magnitude, 1e-4f, kinect.ToString("F2"));
            }
        }

        [Test]
        public void TheSavedPlacementPutsTheKinectInFrontAtItsHeight()
        {
            const string file = "{\"R\": [[0.999907, -0.0136, -0.000528], [0.01361, 0.999513, 0.028096], [0.000145, -0.0281, 0.999605]], " +
                                "\"t\": [-0.30361, -0.50025, 1.07376], \"rms_m\": 0.0159, \"saved\": \"2026-11-12 01:45:28\"}";
            var cal = HeadsetPlacement.Parse(file).ToCalibration();
            Assert.AreEqual(0.30f, cal.SensorPosition.x, 0.03f);
            Assert.AreEqual(0.50f, cal.SensorPosition.y, 0.03f);
            Assert.AreEqual(1.07f, cal.SensorPosition.z, 0.05f);
            Assert.Less(Vector3.Angle(cal.SensorForward, Vector3.back), 3f, "the sensor looks back at the person");
        }

        [Test]
        public void ASetAsidePlacementIsNotUsed()
        {
            Assert.IsNull(HeadsetPlacement.Parse("{\"forgotten\": \"placed again from the trainer\", \"saved\": \"2026-11-12 01:50:00\"}"));
            Assert.IsNull(HeadsetPlacement.Parse("{\"R\": [[2, 0, 0], [0, 2, 0], [0, 0, 2]], \"t\": [0, 0, 0]}"), "not a rotation");
            Assert.IsNull(HeadsetPlacement.Parse(""));
            Assert.IsNull(HeadsetPlacement.Read("Z:/no/such/steamvr_placement.json"));
        }

        [Test]
        public void SpokenWordsJoinTheText()
        {
            Assert.AreEqual("Lift the box", SpatialTyping.Join("", "lift the box"));
            Assert.AreEqual("Lift the box slowly", SpatialTyping.Join("Lift the box", "slowly"));
            Assert.AreEqual("Lift the box slowly", SpatialTyping.Join("Lift the box ", " slowly "));
            Assert.AreEqual("Lift", SpatialTyping.Join("Lift", "  "));
        }
    }
}
