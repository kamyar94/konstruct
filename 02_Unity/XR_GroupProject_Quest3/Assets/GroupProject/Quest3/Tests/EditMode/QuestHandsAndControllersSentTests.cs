using NUnit.Framework;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Hands;
using XRE.GroupProject.Quest3Tracking;

namespace XRE.GroupProject.Quest3.Tests
{
    // Tests that controllers and hands are sent with the head, with whether each is truly tracked
    public sealed class QuestHandsAndControllersSentTests
    {
        static readonly Quaternion Level = Quaternion.identity;

        [TearDown]
        public void TearDown()
        {
            QuestHeadSender.SimulatedMeta = null;
            QuestHeadSender.SimulatedAim = null;
            QuestHeadSender.ForgetHistory();
        }

        [Test]
        public void TheStepRowsTakeTheReadingNearestTheBodysMoment()
        {
            QuestHeadSender.ForgetHistory();
            double t0 = 1764800000.0;
            for (int i = 0; i < 400; i++)                                        // 5 s at 80 Hz
            {
                var r = new QuestReadings
                {
                    HeadPosition = new Vector3(0f, 1.6f, i * 0.001f),
                    LeftController = new QuestControllerReading { Given = true, Position = new Vector3(i, 0f, 0f), Rotation = Level, Meta = "tracked", Unity = "tracked" },
                };
                QuestHeadSender.Remember(t0 + i / 80.0, r);
            }
            double last = t0 + 399 / 80.0;

            Assert.IsTrue(QuestHeadSender.ReadingsAt(last - 0.5 + 0.004, out var at, out double taken), "half a second ago is kept");
            Assert.AreEqual(359f, at.LeftController.Position.x, "the frame nearest that moment");
            Assert.AreEqual(t0 + 359 / 80.0, taken, 1e-9);

            Assert.IsFalse(QuestHeadSender.ReadingsAt(t0 + 0.5, out _, out _), "older than the kept 3 s: none");
            Assert.IsFalse(QuestHeadSender.ReadingsAt(last + 0.5, out _, out _), "later than any frame by more than 0.1 s: none");
            Assert.IsTrue(QuestHeadSender.ReadingsAt(last + 0.05, out at, out _), "within 0.1 s of the last frame");
            Assert.AreEqual(399f, at.LeftController.Position.x);

            QuestHeadSender.ForgetHistory();
            Assert.IsFalse(QuestHeadSender.ReadingsAt(last, out _, out _), "forgotten");
            Assert.Greater(QuestHeadSender.UnixNow(), 1.7e9, "the laptop's clock in Unix seconds");
        }

        [Test]
        public void TheHeadAloneIsSentAsBefore()
        {
            string m = QuestHeadSender.Message(new Vector3(0f, 1.5f, 0f), Level, "null", "S/0", "Oculus", "Head");
            Assert.AreEqual("{\"p\":[0,1.5,0],\"q\":[0,0,0,1],\"worn\":null,\"space\":\"S/0\",\"runtime\":\"Oculus\",\"device\":\"Head\"}", m,
                "the reader's head fields are unchanged");
        }

        [Test]
        public void TheControllersAndHandsGoBesideTheHeadWithHowWellTheyAreTracked()
        {
            var body = new QuestReadings
            {
                HeadPosition = new Vector3(0f, 1.5f, 0f),
                HeadRotation = Level,
                LeftController = new QuestControllerReading
                {
                    Given = true, Position = new Vector3(0.25f, 1f, -0.5f), Rotation = Level,
                    Meta = QuestHeadSender.Tracked, Unity = QuestHeadSender.Tracked,
                },
                RightController = default,                                        // no right controller
                LeftHand = new QuestHandReading
                {
                    Tracked = true, Confidence = QuestHeadSender.High,
                    Wrist = new QuestJointReading { Given = true, Position = new Vector3(0.5f, 1.25f, 0.25f), Rotation = Level, Tracked = true },
                    Palm = new QuestJointReading { Given = true, Position = new Vector3(0.5f, 1.25f, 0.375f), Rotation = Level, Tracked = false },
                },
                RightHand = new QuestHandReading
                {
                    Tracked = false, Confidence = null,
                    Wrist = new QuestJointReading { Given = true, Position = Vector3.one, Rotation = Level, Tracked = true },  // stale
                },
            };
            string m = QuestHeadSender.Message(body.HeadPosition, body.HeadRotation, "true", "S/0", "Oculus", "Head", body);
            Assert.AreEqual(
                "{\"p\":[0,1.5,0],\"q\":[0,0,0,1],\"worn\":true,\"space\":\"S/0\",\"runtime\":\"Oculus\",\"device\":\"Head\"," +
                "\"controllers\":{\"left\":{\"p\":[0.25,1,-0.5],\"q\":[0,0,0,1],\"pos\":\"tracked\",\"unity\":\"tracked\"},\"right\":null}," +
                "\"hands\":{\"left\":{\"tracked\":true,\"confidence\":\"high\"," +
                "\"wrist\":{\"p\":[0.5,1.25,0.25],\"q\":[0,0,0,1],\"pose\":\"tracked\"}," +
                "\"palm\":{\"p\":[0.5,1.25,0.375],\"q\":[0,0,0,1],\"pose\":\"inferred\"}}," +
                "\"right\":{\"tracked\":false,\"confidence\":null,\"wrist\":null,\"palm\":null}}}", m);
        }

        [Test]
        public void ANumberThatIsNotFiniteIsNeverSent()
        {
            var body = new QuestReadings
            {
                LeftController = new QuestControllerReading { Given = true, Position = new Vector3(float.NaN, 1f, 0f), Rotation = Level, Meta = "tracked", Unity = "tracked" },
                LeftHand = new QuestHandReading
                {
                    Tracked = true, Confidence = "high",
                    Wrist = new QuestJointReading { Given = true, Position = new Vector3(0f, float.PositiveInfinity, 0f), Rotation = Level, Tracked = true },
                },
            };
            string m = QuestHeadSender.Message(Vector3.zero, Level, "true", "", "Oculus", "Head", body);
            StringAssert.Contains("\"controllers\":{\"left\":null,", m, "a controller with a broken pose is left out");
            StringAssert.Contains("\"wrist\":null", m, "so is a joint");
            StringAssert.DoesNotContain("NaN", m);
            StringAssert.DoesNotContain("Infinity", m);
        }

        [Test]
        public void TheQuestsAnswersBecomeTheReadersWords()
        {
            Assert.AreEqual("tracked", QuestHeadSender.MetaPosition(true, true));
            Assert.AreEqual("predicted", QuestHeadSender.MetaPosition(true, false));
            Assert.AreEqual("none", QuestHeadSender.MetaPosition(false, false));
            Assert.AreEqual("tracked", QuestHeadSender.UnityAnswer(true, InputTrackingState.Position | InputTrackingState.Rotation));
            Assert.AreEqual("valid", QuestHeadSender.UnityAnswer(false, InputTrackingState.Position));
            Assert.AreEqual("none", QuestHeadSender.UnityAnswer(false, InputTrackingState.Rotation));

            Assert.IsNull(QuestHeadSender.Confidence(null), "no aim device: no confidence");
            Assert.AreEqual("high", QuestHeadSender.Confidence((ulong)(MetaAimFlags.Valid | MetaAimFlags.Computed)));
            Assert.AreEqual("low", QuestHeadSender.Confidence((ulong)MetaAimFlags.Computed));
            Assert.AreEqual("low", QuestHeadSender.Confidence(0UL));

            Assert.IsTrue(QuestHeadSender.HighFidelity(XRHandJointTrackingState.Pose | XRHandJointTrackingState.HighFidelityPose | XRHandJointTrackingState.Radius));
            Assert.IsFalse(QuestHeadSender.HighFidelity(XRHandJointTrackingState.Pose | XRHandJointTrackingState.Radius));
            Assert.IsFalse(QuestHeadSender.HighFidelity(XRHandJointTrackingState.HighFidelityPose));
        }

        [Test]
        public void WithNoHeadsetNothingIsTrackedButMetasConfidenceStillComesThrough()
        {
            QuestHeadSender.SimulatedMeta = left => "tracked";
            QuestHeadSender.SimulatedAim = left => left ? (ulong?)MetaAimFlags.Valid : null;

            var body = QuestHeadSender.Read(new Vector3(0f, 1.6f, 0f), Level);
            Assert.IsFalse(body.LeftController.Given, "no left controller without a headset");
            Assert.IsFalse(body.RightController.Given, "no right controller without a headset");
            Assert.IsFalse(body.LeftHand.Tracked, "no left hand without a headset");
            Assert.IsFalse(body.RightHand.Tracked, "no right hand without a headset");
            Assert.IsFalse(body.LeftHand.Wrist.Given);
            Assert.AreEqual("high", body.LeftHand.Confidence, "the left hand's aim flags say valid");
            Assert.IsNull(body.RightHand.Confidence, "the right hand has no aim device");
            Assert.AreEqual(1.6f, body.HeadPosition.y, 1e-6f);

            string m = QuestHeadSender.Message(body.HeadPosition, body.HeadRotation, "null", "", "Oculus", "Head", body);
            StringAssert.Contains("\"controllers\":{\"left\":null,\"right\":null}", m);
            StringAssert.Contains("\"right\":{\"tracked\":false,\"confidence\":null,\"wrist\":null,\"palm\":null}", m);
        }
    }
}
