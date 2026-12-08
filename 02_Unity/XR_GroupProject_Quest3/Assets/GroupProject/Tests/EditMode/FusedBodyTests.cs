using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    public class FusedBodyTests
    {
        [Test]
        public void TheServicesBodyIsHeldThroughItsGaps()
        {
            const string Order = "combined_vr,combined,kinect";
            var hold = new ServiceBodyHold(Order);
            var rng = new System.Random(6);
            bool vr = true;
            double ends = 2.0;
            for (double t = 0; t < 300; t += 1.0 / 30)
            {
                if (t >= ends)
                {
                    vr = !vr;
                    ends = t + (vr ? 1.0 + 2.0 * rng.NextDouble() : 0.2 + 1.0 * rng.NextDouble());
                }
                hold.Update(true, vr ? "combined_vr" : "kinect", t);
                Assert.AreEqual("combined_vr", hold.Shown, "at " + t.ToString("0.00"));
            }
            Assert.AreEqual(0, hold.Switches);

            hold = new ServiceBodyHold(Order);
            Assert.AreEqual(ServiceBodyHold.Use.Fresh, hold.Update(true, "combined_vr", 0.0));
            Assert.AreEqual(ServiceBodyHold.Use.Held, hold.Update(true, "kinect", 0.1));
            Assert.AreEqual(ServiceBodyHold.Use.Held, hold.Update(false, "", 0.8), "between answers: still held");
            Assert.AreEqual(ServiceBodyHold.Use.Held, hold.Update(true, "kinect", 1.5));
            Assert.AreEqual(ServiceBodyHold.Use.Fresh, hold.Update(true, "kinect", 1.51), "gone HoldSeconds: the Kinect's body");
            Assert.AreEqual("kinect", hold.Shown);
            Assert.AreEqual(1, hold.Switches);

            Assert.AreEqual(ServiceBodyHold.Use.Held, hold.Update(true, "combined_vr", 2.0));
            Assert.AreEqual(ServiceBodyHold.Use.Fresh, hold.Update(true, "kinect", 2.2), "a blip of 0.2 s: still the Kinect's");
            Assert.AreEqual(ServiceBodyHold.Use.Held, hold.Update(true, "combined_vr", 3.0));
            Assert.AreEqual(ServiceBodyHold.Use.Held, hold.Update(true, "combined_vr", 3.25));
            Assert.AreEqual(ServiceBodyHold.Use.Fresh, hold.Update(true, "combined_vr", 3.5), "UpSeconds without a break: the better body");
            Assert.AreEqual(2, hold.Switches);

            Assert.AreEqual(ServiceBodyHold.Use.Held, hold.Update(true, "", 4.0));
            Assert.AreEqual(ServiceBodyHold.Use.Held, hold.Update(true, "", 5.0));
            Assert.AreEqual(ServiceBodyHold.Use.None, hold.Update(true, "", 5.1));
            Assert.AreEqual("", hold.Shown);
            Assert.AreEqual(ServiceBodyHold.Use.Fresh, hold.Update(true, "kinect", 6.0));
            Assert.AreEqual(2, hold.Switches, "from none to a body is no switch");

            hold = new ServiceBodyHold(Order);
            rng = new System.Random(7);
            string body = "combined_vr", shown = "";
            double lastShownSeen = 0, betterSince = 0;
            ends = 0;
            for (double t = 0; t < 600; t += 1.0 / 30)
            {
                if (t >= ends)
                {
                    body = body == "combined_vr" ? "kinect" : "combined_vr";
                    ends = t + 0.1 + 2.9 * rng.NextDouble();
                    if (body == "combined_vr") betterSince = t;
                }
                hold.Update(true, body, t);
                if (hold.Shown != shown && shown.Length > 0)
                {
                    if (hold.Shown == "kinect") Assert.Greater(t - lastShownSeen, ServiceBodyHold.HoldSeconds - 1e-6, "down at " + t.ToString("0.00"));
                    else Assert.GreaterOrEqual(t - betterSince, ServiceBodyHold.UpSeconds - 1e-6, "up at " + t.ToString("0.00"));
                }
                shown = hold.Shown;
                if (body == shown) lastShownSeen = t;
            }
            Assert.Greater(hold.Switches, 0, "long runs do switch");
        }

        static string Message(string name, float age)
        {
            var p = new System.Text.StringBuilder();
            var q = new System.Text.StringBuilder();
            for (int k = 0; k < KJ.Count; k++)
            {
                p.Append(k == 0 ? "" : ",").Append($"{0.01f * k},{1f + 0.01f * k},{2f}");
                q.Append(k == 0 ? "" : ",").Append(k == KJ.HandLeft ? 1 : 2);
            }
            return $"{{\"name\":\"{name}\",\"age\":{age},\"p\":[{p}],\"q\":[{q}],\"floor\":[0,1,0,0.5],\"status\":\"Body from the cameras and Kinect\"}}";
        }

        [Test]
        public void AServiceMessageFillsTheBody()
        {
            var sample = new BodySample();
            var m = JsonUtility.FromJson<FusedBodyMessage>(Message("combined_vr", 0.25f));
            Assert.IsTrue(m.Fill(sample));
            Assert.IsTrue(sample.HasBody);
            Assert.AreEqual(new Vector3(0.03f, 1.03f, 2f).ToString("F3"), sample.Positions[3].ToString("F3"));
            Assert.AreEqual(2, sample.States[KJ.Head]);
            Assert.AreEqual(1, sample.States[KJ.HandLeft]);
            Assert.AreEqual(new Vector4(0, 1, 0, 0.5f), sample.Floor);
            Assert.AreEqual(0.25f + KinectBodySource.Latency, sample.Age, 1e-5f, "the age includes the Kinect's own delay");
        }

        [Test]
        public void NoPersonMeansNoBody()
        {
            var sample = new BodySample { HasBody = true };
            var m = JsonUtility.FromJson<FusedBodyMessage>("{\"name\":\"\",\"age\":0,\"p\":[],\"q\":[],\"floor\":[0,0,0,0],\"status\":\"No person\"}");
            Assert.IsFalse(m.Fill(sample));
            Assert.IsFalse(sample.HasBody);
        }

        [Test]
        public void SettingsDefaultToTheFusedBody()
        {
            var s = BodySourceSettings.Load("Z:/no/such/file.json");
            Assert.AreEqual("fused", s.live);
            Assert.AreEqual("combined_vr,combined,kinect", s.order);
        }

        // A sensor turned 150 degrees and shifted
        static CalibrationPairs Pairs(bool swappedInHands)
        {
            var rot = Quaternion.Euler(0f, 150f, 0f);
            var shift = new Vector3(0.4f, 0.1f, -2.6f);
            Vector3 Track(Vector3 kinect) => rot * KinectCalibration.ToUnity(kinect) + shift;
            var pairs = new CalibrationPairs();
            for (int i = 0; i < 40; i++)
            {
                float a = i * 0.3f;
                var head = new Vector3(0.1f * Mathf.Sin(a), 0.7f, 1.9f);
                var leftHand = new Vector3(-0.3f - 0.2f * Mathf.Cos(a), 0.2f + 0.3f * Mathf.Sin(a), 1.8f);
                var rightHand = new Vector3(0.3f + 0.2f * Mathf.Sin(a), 0.3f * Mathf.Cos(a), 1.7f);
                pairs.Head(head, Track(head));
                Vector3 leftController = Track(swappedInHands ? rightHand : leftHand), rightController = Track(swappedInHands ? leftHand : rightHand);
                foreach (bool lh in new[] { true, false })
                {
                    Vector3 hand = lh ? leftHand : rightHand;
                    pairs.Hand(hand, lh, leftController, true);
                    pairs.Hand(hand, lh, rightController, false);
                }
            }
            return pairs;
        }

        [Test]
        public void CalibrationKeepsTheControllersAsHeld()
        {
            Assert.IsTrue(Pairs(false).Solve(out _, out _, out float rms, out bool swapped));
            Assert.IsFalse(swapped);
            Assert.Less(rms, 0.001f);
        }

        [Test]
        public void CalibrationFindsSwappedControllers()
        {
            Assert.IsTrue(Pairs(true).Solve(out Quaternion r, out _, out float rms, out bool swapped));
            Assert.IsTrue(swapped);
            Assert.Less(rms, 0.001f);
            Assert.Less(Quaternion.Angle(r, Quaternion.Euler(0f, 150f, 0f)), 0.1f);
        }

        [Test]
        public void ChestTwistFollowsSeenShouldersWithinTheLimit()
        {
            Vector3 hips = Vector3.right, up = Vector3.up;
            Vector3 Turned(float deg) => Quaternion.AngleAxis(deg, up) * Vector3.right;
            Assert.AreEqual(20f, AvatarDriver.ChestTwist(hips, Turned(20f), up, true, 35f), 0.01f);
            Assert.AreEqual(-35f, AvatarDriver.ChestTwist(hips, Turned(-60f), up, true, 35f), 0.01f, "held at the limit");
            Assert.AreEqual(0f, AvatarDriver.ChestTwist(hips, Turned(50f), up, false, 35f), "a guessed shoulder does not turn the chest");
        }

        [Test]
        public void FeetFaceTheBodyUnlessTheFootIsSeenNearThat()
        {
            Vector3 forward = Vector3.forward, up = Vector3.up;
            Vector3 Turned(float deg) => Quaternion.AngleAxis(deg, up) * Vector3.forward;
            Assert.Less(Vector3.Angle(AvatarDriver.FootHeading(forward, Turned(25f), true, up, 40f), Turned(25f)), 0.01f);
            Assert.Less(Vector3.Angle(AvatarDriver.FootHeading(forward, Turned(70f), true, up, 40f), forward), 0.01f, "too far off: noise");
            Assert.Less(Vector3.Angle(AvatarDriver.FootHeading(forward, Turned(25f), false, up, 40f), forward), 0.01f, "not seen");
            Assert.AreEqual(0f, AvatarDriver.FootHeading(forward, Turned(25f) - up * 0.5f, true, up, 40f).y, 1e-5f, "flat on the floor");
        }
    }
}
