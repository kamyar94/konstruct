using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // Tests trimmed recordings, hands-free start on the mark, recording key, recentre press, base stations
    public class HandsFreeTests
    {
        static List<RecordedFrame> Recording(float stillBefore, float move, float stillAfter)
        {
            var frames = new List<RecordedFrame>();
            var stand = new BodySample();
            DemoBodySource.Pose(0f, stand);
            float total = stillBefore + move + stillAfter;
            for (float t = 0f; t <= total + 1e-4f; t += 1f / 30f)
            {
                float shift = Mathf.Clamp(t - stillBefore, 0f, move) * 0.5f;
                var f = RecordedFrame.From(stand, t);
                for (int k = 0; k < KJ.Count; k++) f.Joints[k] = stand.Positions[k] + new Vector3(shift, 0f, 0f);
                frames.Add(f);
            }
            return frames;
        }

        [Test]
        public void TheStillSetUpMomentsAreCut()
        {
            var trimmed = StepTrim.Trim(Recording(1.0f, 2.0f, 1.5f), out float cutStart, out float cutEnd);
            Assert.AreEqual(0f, trimmed[0].t, 1e-5f, "the clock starts again at 0");
            float length = trimmed[trimmed.Count - 1].t;
            Assert.AreEqual(2.0f + 2f * StepTrim.Margin, length, 0.1f, "the movement and a margin either side");
            Assert.AreEqual(1.0f - StepTrim.Margin, cutStart, 0.1f);
            Assert.AreEqual(1.5f - StepTrim.Margin, cutEnd, 0.1f);

            var still = Recording(3f, 0f, 0f);
            Assert.AreEqual(still.Count, StepTrim.Trim(still, out cutStart, out cutEnd).Count, "nobody moved: kept as it is");
            Assert.AreEqual(0f, cutStart);
            var twitch = Recording(1.5f, 0.1f, 1.5f);
            Assert.AreEqual(twitch.Count, StepTrim.Trim(twitch, out _, out _).Count, "a twitch is not the task");
        }

        [Test]
        public void StandingStillOnTheMarkStartsTheCountdown()
        {
            var watch = new MarkWatch();
            var mark = new Vector3(0.17f, 0f, 2.0f);
            var on = new Vector3(0.20f, 0.85f, 2.05f);
            bool ready = false;
            for (int i = 0; i <= 30; i++) ready = watch.Add(i / 30.0, on, mark);
            Assert.IsFalse(ready, "a second is not yet enough");
            for (int i = 31; i <= 45; i++) ready = watch.Add(i / 30.0, on, mark);
            Assert.IsTrue(ready, "still on the mark for 1.2 s");

            watch.Clear();
            for (int i = 0; i <= 60; i++) ready = watch.Add(i / 30.0, on + new Vector3(0.002f * i, 0f, 0f), mark);
            Assert.IsFalse(ready, "moving on the mark");
            Assert.IsFalse(MarkWatch.OnMark(new Vector3(0.7f, 0.85f, 2.0f), mark, watch.Radius), "half a metre to the side");
        }

        [Test]
        public void TheTrackpadsMiddleIsTheRecordingKey()
        {
            Assert.IsTrue(HandsFreeRecording.CentrePress(Vector2.zero));
            Assert.IsTrue(HandsFreeRecording.CentrePress(new Vector2(0.2f, -0.3f)));
            Assert.IsFalse(HandsFreeRecording.CentrePress(new Vector2(0f, 0.9f)), "its top edge teleports");
            Assert.IsFalse(HandsFreeRecording.CentrePress(new Vector2(-0.8f, 0f)), "its sides turn");
        }

        [Test]
        public void TheMenuButtonGoesBackOrRecentresNotTheGrips()
        {
            var go = new GameObject("Aligner Test");
            try
            {
                var aligner = go.AddComponent<RoomAligner>();
                Assert.AreEqual(RoomAligner.MenuAction.None, aligner.MenuPress(true, true, false, 10f, true));
                Assert.AreEqual(RoomAligner.MenuAction.Back, aligner.MenuPress(false, false, true, 10.3f, true), "a short press goes back");

                aligner.MenuPress(true, true, false, 20f, true);
                Assert.AreEqual(RoomAligner.MenuAction.None, aligner.MenuPress(false, true, false, 21f, true));
                Assert.AreEqual(RoomAligner.MenuAction.Recentre, aligner.MenuPress(false, true, false, 20f + RoomAligner.MenuHoldSeconds + 0.05f, true));
                Assert.AreEqual(RoomAligner.MenuAction.None, aligner.MenuPress(false, true, false, 22f, true), "once per hold");
                Assert.AreEqual(RoomAligner.MenuAction.None, aligner.MenuPress(false, false, true, 22.5f, true), "and no going back after it");

                aligner.MenuPress(true, true, false, 30f, false);
                Assert.AreEqual(RoomAligner.MenuAction.None, aligner.MenuPress(false, true, false, 32f, false), "without the headset worn (the desktop scene places its TV with this hold)");
                Assert.AreEqual(RoomAligner.MenuAction.None, aligner.MenuPress(false, false, true, 32.2f, false));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void BaseStationsAreDrawnWhereSteamVrTracksThem()
        {
            var p = CameraPlaces.BaseStationPose(new[] { 1f, 2.2f, 1.5f }, new[] { 1f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f });
            Assert.AreEqual(new Vector3(1f, 2.2f, -1.5f), p.position);
            Assert.Less((p.rotation * Vector3.forward - Vector3.forward).magnitude, 1e-5f);
            Assert.Less((p.rotation * Vector3.up - Vector3.up).magnitude, 1e-5f);
            float c = Mathf.Cos(20f * Mathf.Deg2Rad), s = Mathf.Sin(20f * Mathf.Deg2Rad);
            var r = new[] { -1f, 0f, 0f, 0f, c, s, 0f, s, -c };
            var q = CameraPlaces.BaseStationPose(new[] { 0f, 2f, 0f }, r);
            Vector3 faces = q.rotation * Vector3.forward;
            Assert.Less(faces.z, -0.9f, "facing back along tracking space's z");
            Assert.Less(faces.y, -0.3f, "tilted down toward the room");

            var bases = CameraPlaces.ParseBaseStations("{\"t\": 1, \"devices\": {\"hmd\": {\"p\": [0, 1.6, 0], \"R\": [[1,0,0],[0,1,0],[0,0,1]], \"valid\": true}, " +
                "\"base2\": {\"p\": [-2.01, 2.228, 1.478], \"R\": [[1,0,0],[0,1,0],[0,0,1]], \"valid\": true}, " +
                "\"base4\": {\"p\": [-2.27, 2.27, -0.676], \"R\": [[1,0,0],[0,1,0],[0,0,1]], \"valid\": false}}}");
            Assert.AreEqual(1, bases.Count, "only the base stations, and only those tracked");
            Assert.AreEqual(new Vector3(-2.01f, 2.228f, -1.478f), bases["base2"].position);
            Assert.IsNull(CameraPlaces.ParseBaseStations("not json"));
        }
    }
}
