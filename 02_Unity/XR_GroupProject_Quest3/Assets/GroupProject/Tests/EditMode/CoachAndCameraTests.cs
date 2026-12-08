using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    public class CoachAndCameraTests
    {
        static BodyAngles Pose(float trunk, float knees)
        {
            var a = new BodyAngles();
            a.TrunkFlexion = new Angle(trunk, JointQuality.Ok);
            a.KneeFlexion[0] = new Angle(knees, JointQuality.Ok);
            a.KneeFlexion[1] = new Angle(knees, JointQuality.Ok);
            return a;
        }

        static string Run(PracticeCoach coach, double from, double to, bool tracked, BodyAngles you, BodyAngles guide)
        {
            string said = null;
            for (double t = from; t <= to; t += 1.0 / 30.0) said = coach.Update(t, tracked, you, guide) ?? said;
            return said;
        }

        [Test]
        public void StoopingIsNamedAfterItLastsAMoment()
        {
            var coach = new PracticeCoach();
            Assert.IsNull(Run(coach, 0, 0.5, true, Pose(70, 10), null), "not after half a second");
            Assert.AreEqual(PracticeCoach.StoopCue, Run(coach, 0.53, 1.2, true, Pose(70, 10), null));
        }

        [Test]
        public void ABentBackThatTheGuideAlsoShowsIsNotNamed()
        {
            var coach = new PracticeCoach();
            Assert.IsNull(Run(coach, 0, 3, true, Pose(62, 70), Pose(55, 75)));
            Assert.AreEqual(PracticeCoach.BackCue, Run(coach, 3, 5, true, Pose(85, 70), Pose(55, 75)), "20° past the guide is named");
        }

        [Test]
        public void KneesThatStayStraighterThanTheGuideAreNamed()
        {
            var coach = new PracticeCoach();
            Assert.AreEqual(PracticeCoach.KneesCue, Run(coach, 0, 2, true, Pose(30, 20), Pose(30, 90)));
        }

        [Test]
        public void HintsKeepTheirDistance()
        {
            var coach = new PracticeCoach();
            Assert.AreEqual(PracticeCoach.StoopCue, Run(coach, 0, 1, true, Pose(70, 10), null));
            Assert.IsNull(Run(coach, 1.03, 3.9, true, Pose(70, 10), null), "nothing within the gap");
            Assert.IsNull(Run(coach, 3.93, 9.5, true, Pose(70, 10), null), "the same hint not again within ten seconds");
            Assert.AreEqual(PracticeCoach.StoopCue, Run(coach, 9.53, 11, true, Pose(70, 10), null));
        }

        [Test]
        public void LosingThePersonIsNotSpoken()
        {
            var coach = new PracticeCoach();
            Assert.IsNull(Run(coach, 0, 6, false, null, null), "no spoken prompt to move while the person is not seen");
            Assert.AreEqual(3, PracticeCoach.Cues.Length);
        }

        [Test]
        public void KneeColourFollowsTheGuide()
        {
            Assert.AreEqual(Band.Good, TrainerTablet.MatchBand(70, 80));
            Assert.AreEqual(Band.Warn, TrainerTablet.MatchBand(55, 80));
            Assert.AreEqual(Band.Bad, TrainerTablet.MatchBand(20, 80));
        }

        [Test]
        public void CameraJointsReplaceKinectJoints()
        {
            var s = new BodySample { HasBody = true };
            for (int k = 0; k < KJ.Count; k++) { s.Positions[k] = new Vector3(0f, 1f, 2f); s.States[k] = 1; }
            var joints = new float[KJ.Count * 4];
            void Put(int k, Vector3 p, float sigma) { joints[k * 4] = p.x; joints[k * 4 + 1] = p.y; joints[k * 4 + 2] = p.z; joints[k * 4 + 3] = sigma; }
            Put(KJ.KneeLeft, new Vector3(0.1f, 0.5f, 2.2f), 0.02f);
            Put(KJ.AnkleLeft, new Vector3(0.1f, 0.1f, 2.3f), 0.15f);
            Assert.AreEqual(2, CameraFusion.Apply(joints, s));
            Assert.AreEqual(new Vector3(0.1f, 0.5f, 2.2f), s.Positions[KJ.KneeLeft]);
            Assert.AreEqual(2, s.States[KJ.KneeLeft], "well placed joint counts as tracked");
            Assert.AreEqual(1, s.States[KJ.AnkleLeft], "uncertain joint stays inferred");
            Assert.AreEqual(new Vector3(0f, 1f, 2f), s.Positions[KJ.KneeRight], "joints without camera data are kept");
        }

        // Written by the camera service's json.dumps
        const string ServiceMessage =
            "{\"t\": 1234.5, \"phone_url\": \"https://192.168.1.104:8443\", \"cams\": [{\"name\": \"camera 1\", \"source\": \"0\", \"state\": \"ready\", \"progress\": 1.0, \"rms\": 2.3}, " +
            "{\"name\": \"camera 2\", \"source\": \"http://192.168.0.5:8080/video\", \"state\": \"calibrating\", \"progress\": 0.4, \"rms\": null}], " +
            "\"j\": [[13, -0.1234, 0.5, 2.25, 0.021, 2], [18, 0.1, 0.0912, 2.3, 1.2e-05, 1]]}";

        [Test]
        public void ServiceMessageIsRead()
        {
            var joints = new float[KJ.Count * 4];
            Assert.AreEqual(2, CameraFusion.ParseJoints(ServiceMessage, joints));
            Assert.AreEqual(-0.1234f, joints[KJ.KneeLeft * 4], 1e-5f);
            Assert.AreEqual(2.25f, joints[KJ.KneeLeft * 4 + 2], 1e-5f);
            Assert.AreEqual(0.021f, joints[KJ.KneeLeft * 4 + 3], 1e-5f);
            Assert.Greater(joints[KJ.AnkleRight * 4 + 3], 0f, "a tiny sigma still marks the joint as present");
            Assert.AreEqual(0f, joints[KJ.KneeRight * 4 + 3], "joints not in the message stay absent");

            var go = new GameObject("Camera Link");
            var link = go.AddComponent<CameraFusion>();
            link.Receive(ServiceMessage);
            Assert.AreEqual(1, link.CamerasReady);
            Assert.AreEqual(1, link.CamerasCalibrating);
            Assert.AreEqual(0.4f, link.CalibrationProgress, 1e-4f);
            Assert.AreEqual("1 camera", link.Status);
            Assert.AreEqual("https://192.168.1.104:8443", link.PhoneAddress);
            Object.DestroyImmediate(go);
        }

        [Test]
        public void RecordingsNameTheCamerasThatAreSending()
        {
            const string json = "{\"t\": 5.0, \"phone_url\": \"\", \"cams\": [" +
                "{\"name\": \"camera 1 (Note9 side)\", \"source\": \"phone:a1\", \"device\": \"Note9 side\", \"state\": \"ready\", \"progress\": 1.0, \"fps\": 29.5}, " +
                "{\"name\": \"camera 2 (Tab S4 front)\", \"source\": \"phone:b2\", \"device\": \"Tab S4 front\", \"state\": \"calibrating\", \"progress\": 0.3, \"fps\": 24.0}, " +
                "{\"name\": \"camera 3 (S6 edge)\", \"source\": \"phone:c3\", \"device\": \"S6 edge\", \"state\": \"disconnected\", \"progress\": 0.0, \"fps\": 0.0}], \"j\": []}";
            var go = new GameObject("Camera Link");
            var link = go.AddComponent<CameraFusion>();
            link.Receive(json);
            CollectionAssert.AreEqual(new[] { "Note9 side", "Tab S4 front" }, link.CameraDevices, "a disconnected phone is left out");
            Object.DestroyImmediate(go);

            var step = new TutorialStep { title = "Lift", recorded = "2026-10-19 15:02:07", computer = "LAB", sensors = RecordingInfo.Union(new[] { "Kinect v2" }, new[] { "Note9 side", "Kinect v2" }) };
            var back = JsonUtility.FromJson<TutorialStep>(JsonUtility.ToJson(step));
            Assert.AreEqual("2026-10-19 15:02:07", back.recorded);
            Assert.AreEqual("LAB", back.computer);
            CollectionAssert.AreEqual(new[] { "Kinect v2", "Note9 side" }, back.sensors);
            StringAssert.IsMatch(@"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}$", RecordingInfo.Now());
        }

        [Test]
        public void KinectFollowsThePerformerWhenOthersAreInView()
        {
            var ids = new ulong[] { 11, 22, 33 };
            var places = new[]
            {
                new Vector3(1.6f, -0.3f, 1.5f),
                new Vector3(0.1f, 0.1f, 2.6f),     // on the STAND mark
                new Vector3(-0.8f, 0.1f, 3.8f),    // walking past behind
            };
            Assert.AreEqual(1, KinectBodySource.PickBody(ids, places, 0, KinectBodySource.PerformerSpot), "the person on the mark, not the nearest");
            Assert.AreEqual(2, KinectBodySource.PickBody(ids, places, 33, KinectBodySource.PerformerSpot), "a followed person stays followed");
            Assert.AreEqual(1, KinectBodySource.PickBody(ids, places, 99, KinectBodySource.PerformerSpot), "a person who left is replaced by the one on the mark");
            Assert.AreEqual(-1, KinectBodySource.PickBody(new ulong[0], new Vector3[0], 22, KinectBodySource.PerformerSpot));
        }

        [Test]
        public void CameraSettingsFileCanBeRead()
        {
            if (!System.IO.File.Exists(CameraFusion.SettingsFile)) Assert.Ignore("No camera settings file.");
            StringAssert.EndsWith("python.exe", CameraFusion.SettingsPython(CameraFusion.SettingsFile));
        }

        [Test]
        public void MonitorFigureLeansWhenTheBodyBendsForward()
        {
            Vector2 upright = BodyDiagram.Project(new Vector3(0f, 1.6f, 0f), true);
            Vector2 bent = BodyDiagram.Project(new Vector3(0f, 1.2f, -0.6f), true);
            Assert.Greater(bent.x, upright.x + 50f, "head moves to the side of the turned figure");
            Assert.Greater(bent.y, upright.y + 100f, "and down");
            Assert.AreEqual(BodyDiagram.Project(new Vector3(0.2f, 1f, 0f), true).x, 2f * 700f - BodyDiagram.Project(new Vector3(0.2f, 1f, 0f), false).x, 0.01f,
                "a figure that is not mirrored is drawn mirrored like the learner");
        }
    }
}
