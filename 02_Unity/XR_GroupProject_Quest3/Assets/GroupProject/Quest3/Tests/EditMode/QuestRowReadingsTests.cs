using NUnit.Framework;
using UnityEngine;
using XRE.GroupProject.Quest3Tracking;

namespace XRE.GroupProject.Quest3.Tests
{
    // The step rows' controllers and hands
    public class QuestRowReadingsTests
    {
        [TearDown]
        public void Forget() => QuestHeadSender.ForgetHistory();

        static QuestReadings Reading(float x, string meta) => new QuestReadings
        {
            HeadPosition = new Vector3(0f, 1.6f, 0f), HeadRotation = Quaternion.identity,
            LeftController = new QuestControllerReading
            {
                Given = true, Position = new Vector3(x, 1f, 0.3f), Rotation = Quaternion.Euler(0f, 30f, 0f), Meta = meta, Unity = "valid",
                UnityTracked = false, UnityState = 3,
            },
            RightController = new QuestControllerReading { Given = false, Meta = "none", Unity = "none" },
            LeftHand = new QuestHandReading { Tracked = false },
            RightHand = new QuestHandReading
            {
                Tracked = true, Confidence = "high", HighFidelityShare = 0.9f,
                Wrist = new QuestJointReading { Given = true, Position = new Vector3(0.3f, 1.1f, 0.4f), Rotation = Quaternion.Euler(0f, 0f, 20f), Tracked = true },
                Palm = new QuestJointReading { Given = true, Position = new Vector3(0.31f, 1.1f, 0.45f), Tracked = true },
                MiddleTip = new QuestJointReading { Given = true, Position = new Vector3(0.32f, 1.1f, 0.55f) },
                ThumbTip = new QuestJointReading { Given = false },
            },
        };

        [Test]
        public void ARowTakesTheReadingSentNearestTheBodysMoment()
        {
            QuestHeadSender.ForgetHistory();
            QuestHeadSender.Remember(1000.00, Reading(0.10f, "tracked"));
            QuestHeadSender.Remember(1000.02, Reading(0.20f, "predicted"));
            QuestHeadSender.Remember(1000.04, Reading(0.30f, "tracked"));

            Assert.IsTrue(QuestRowReadings.At(1000.025, out var p));
            Assert.AreEqual(0.20f, p.Left.Pose.position.x, 1e-6f, "the nearest reading, as sent");
            Assert.AreEqual("predicted", p.Left.Meta, "Meta's word");
            Assert.IsFalse(p.Left.Tracked, "Unity's isTracked as it came");
            Assert.AreEqual(3, p.Left.State, "Unity's trackingState bits as they came");
            Assert.AreEqual(30f, Quaternion.Angle(Quaternion.identity, p.Left.Pose.rotation), 0.01f);
            Assert.AreEqual("none", p.Right.Meta);
            Assert.AreEqual(Quaternion.identity, p.Right.Pose.rotation, "a controller not given has no pose");

            Assert.IsFalse(p.LeftHand.Tracked);
            var h = p.RightHand;
            Assert.IsTrue(h.Tracked);
            Assert.AreEqual("high", h.Confidence, "Meta's confidence");
            Assert.AreEqual(0.9f, h.HighFidelity, 1e-6f, "the share of joints tracked");
            Assert.IsTrue(h.WristTracked);
            Assert.IsTrue(h.PalmTracked);
            Assert.AreEqual(new Vector3(0.3f, 1.1f, 0.4f), h.Wrist.position);
            Assert.AreEqual(new Vector3(0.31f, 1.1f, 0.45f), h.Palm);
            Assert.AreEqual(new Vector3(0.32f, 1.1f, 0.55f), h.MiddleTip);
            Assert.AreEqual(h.Wrist.position, h.ThumbTip, "a tip not given: the wrist's place");

            Assert.IsFalse(QuestRowReadings.At(1000.5, out _), "nothing kept within 0.1 s of the moment");
        }

        [Test]
        public void TheTrainersRowsTakeItThroughTheirHook()
        {
            var before = RecordedPoses.QuestAt;
            try
            {
                QuestHeadSender.ForgetHistory();
                QuestHeadSender.Remember(1000.0, Reading(0.25f, "tracked"));
                RecordedPoses.QuestAt = QuestRowReadings.At;
                var own = TrackedPoses.None;
                own.Xr = true;
                own.Head = new Pose(new Vector3(0f, 1.7f, 0f), Quaternion.identity);
                var row = RecordedPoses.AtMoment(own, 1000.05);
                Assert.AreEqual(0.25f, row.Left.Pose.position.x, 1e-6f);
                Assert.AreEqual("tracked", row.Left.Meta);
                Assert.AreEqual(1.7f, row.Head.position.y, 1e-6f, "the head stays the trainer's own");
            }
            finally
            {
                RecordedPoses.QuestAt = before;
            }
        }
    }
}
