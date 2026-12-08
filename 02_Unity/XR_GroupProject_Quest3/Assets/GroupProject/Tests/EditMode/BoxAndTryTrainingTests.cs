using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // Tests try end by holding still, box tracking at recording start and the trim of still stretches
    public class BoxAndTryTrainingTests
    {
        static readonly ObjectSpec Box = new ObjectSpec { id = "box_3", name = "Large box", kind = "box", Size = new Vector3(0.40f, 0.21f, 0.29f), matched = true };
        static readonly Vector3 Floor = new Vector3(0.2f, -0.8f, 2.4f);

        static ObjectTrackFrame F(float t, Vector3 p, bool seen, bool hands, Vector3 left, Vector3 right) =>
            new ObjectTrackFrame { t = t, id = Box.id, state = seen ? 1 : 0, p = p, q = Quaternion.identity, hands = hands, left = left, right = right };

        static readonly Vector3 Away = new Vector3(0.6f, 0.3f, 2.0f), AwayRight = new Vector3(-0.4f, 0.3f, 2.0f);

        // Carried from Floor up and over 0.6 m, put down, the hands taken away
        static List<ObjectTrackFrame> Carried(float every, bool handsBackOnIt = false, bool stillMoving = false)
        {
            var frames = new List<ObjectTrackFrame>();
            for (float t = 0f; t <= 6f + 1e-4f; t += 1f / 30f)
            {
                bool carrying = t >= 1f && t < 3f;
                Vector3 p = t < 1f ? Floor : t < 3f ? Floor + new Vector3(0.3f * (t - 1f), 0.3f * Mathf.Sin(Mathf.PI * (t - 1f) / 2f), 0f) : Floor + new Vector3(0.6f, 0f, 0f);
                if (stillMoving && t >= 3f) p += new Vector3(0.05f * (t - 3f), 0f, 0f);
                bool seen = carrying || Mathf.Repeat(t, every) < 1f / 30f;
                Vector3 left = carrying || (handsBackOnIt && t > 5f) ? p + new Vector3(0.22f, 0.1f, 0f) : Away;
                Vector3 right = carrying || (handsBackOnIt && t > 5f) ? p + new Vector3(-0.22f, 0.1f, 0f) : AwayRight;
                frames.Add(F(t, p, seen, carrying || (handsBackOnIt && t > 5f), left, right));
            }
            return frames;
        }

        [Test]
        public void ABoxIsSetDownFromItsLastReadingHoweverSparse()
        {
            Assert.IsTrue(TrainingObjects.SetDown(Box, Carried(1f / 30f)), "read every frame: carried, put down, hands away");
            Assert.IsTrue(TrainingObjects.SetDown(Box, Carried(1.0f)), "read once a second after it is down");
            Assert.IsTrue(TrainingObjects.SetDown(Box, Carried(10f)), "not read again after it went down: its last known place counts");
            Assert.IsFalse(TrainingObjects.SetDown(Box, Carried(0.5f, handsBackOnIt: true)), "the hands back on it");
            Assert.IsFalse(TrainingObjects.SetDown(Box, Carried(1f / 30f, stillMoving: true)), "still sliding");

            var never = new List<ObjectTrackFrame>();
            for (float t = 0f; t < 4f; t += 1f / 30f) never.Add(F(t, Floor, true, false, Away, AwayRight));
            Assert.IsFalse(TrainingObjects.SetDown(Box, never), "never carried: the try has not done its lift");
            Assert.IsFalse(TrainingObjects.SetDown(Box, new List<ObjectTrackFrame>()));
        }

        [Test]
        public void ATryEndsOnceTheBoxIsDownAndTheTraineeUprightAndStill()
        {
            Assert.IsTrue(HandsFreeRecording.TryEnds(true, 1.0, true, true, true, true));
            Assert.IsFalse(HandsFreeRecording.TryEnds(false, 5.0, true, true, true, true), "no real move yet");
            Assert.IsFalse(HandsFreeRecording.TryEnds(true, 0.9, true, true, true, true), "still under a second");
            Assert.IsFalse(HandsFreeRecording.TryEnds(true, 2.0, false, true, true, true), "still bent over the box");
            Assert.IsFalse(HandsFreeRecording.TryEnds(true, 2.0, true, true, true, false), "the box not set down");
            Assert.IsTrue(HandsFreeRecording.TryEnds(true, 1.0, true, true, false, false), "a step with no box: done, still and upright");

            var up = Vector3.up;
            Assert.IsTrue(HandsFreeRecording.Upright(Vector3.zero, new Vector3(0.1f, 0.5f, 0f), up), "11 degrees");
            Assert.IsFalse(HandsFreeRecording.Upright(Vector3.zero, new Vector3(0.35f, 0.4f, 0f), up), "41 degrees: bent");
            StringAssert.Contains("keep going", HandsFreeRecording.KeepGoingLine);
        }

        [Test]
        public void AStepRecordedAgainKeepsTheCameraServicesOwnTakeId()
        {
            var sent = new List<string>();
            CameraVideo.Sent = sent.Add;
            CameraVideo.Reply = path => path.StartsWith("/record/start") ? "{\"ok\": true, \"id\": \"t9_step01_2\", \"asked_id\": \"t9_step01\"}" : "{\"ok\": true}";
            try
            {
                CameraVideo.Start("t9", 0, "Lift · Step 1");
                Assert.AreEqual("t9_step01_2", CameraVideo.UsedId("t9_step01"), "the folder the camera service used");
                Assert.AreEqual("t9_step01_2", CameraVideo.UsedId("t9_step01_2"), "a take's own id stays as it is");
                Assert.AreEqual("t8_step02", CameraVideo.UsedId("t8_step02"), "no answer yet: the asked id");
                CameraVideo.Reply = path => null;
                CameraVideo.Start("t9", 0, "Lift · Step 1");
                Assert.AreEqual("t9_step01", CameraVideo.UsedId("t9_step01"));
                CameraVideo.Reply = path => path.StartsWith("/record/stop") ? "{\"ok\": true, \"id\": \"t9_step01_3\", \"asked_id\": \"t9_step01\"}" : null;
                CameraVideo.Stop("t9_step01", 1.0, 2.0);
                Assert.AreEqual("t9_step01_3", CameraVideo.UsedId("t9_step01"));
                CameraVideo.Forget("t9_step01");
                Assert.AreEqual("t9_step01", CameraVideo.UsedId("t9_step01"), "a take thrown away is forgotten");
            }
            finally
            {
                CameraVideo.Sent = null;
                CameraVideo.Reply = null;
            }
        }

        [Test]
        public void AStepsVideosAreNamedAndToldOnce()
        {
            Assert.AreEqual("20261202_184402_test_k1_step02", CameraVideo.RecordingId("20261202_184402_test_k1", 1));
            Assert.AreEqual("my_lesson__step01", CameraVideo.RecordingId("my lesson!", 0));
            var sent = new List<string>();
            CameraVideo.Sent = sent.Add;
            try
            {
                CameraVideo.Start("t1", 0, "Lift · Step 1");
                CameraVideo.Stop("t1_step01", 1764719100.25, 1764719108.5);
                CameraVideo.Discard("t1_step01");
                CameraVideo.Discard("");
                CameraVideo.Start("", 0, "Lift");
            }
            finally { CameraVideo.Sent = null; }
            Assert.AreEqual(3, sent.Count, "an empty id or tutorial is never sent");
            StringAssert.StartsWith("/record/start?tutorial=t1&step=1&by=trainer&label=", sent[0]);
            Assert.AreEqual("/record/stop?id=t1_step01&step_start=1764719100.250&step_end=1764719108.500", sent[1]);
            Assert.AreEqual("/record/discard?id=t1_step01", sent[2]);
        }

        [Test]
        public void TheEndCountAndTheAddedBoxSaySo()
        {
            CollectionAssert.AreEqual(new[] { "keep going", "continue", "not yet" }, VoiceCommands.KeepGoingWords);
            Assert.AreEqual("Ending the try", HandsFreeRecording.EndTitle);
            Assert.AreEqual("Try 2. Ending in 3.", MainMenu.EndingLine(2, "3"));
            Assert.AreEqual(("Ready", "12.3 s recorded with Large box. Start records it again."), TrainerTablet.StepState(2, 0f, 12.3f, "", "Large box"));
            Assert.AreEqual(("Ready", "12.3 s recorded. Start records it again."), TrainerTablet.StepState(2, 0f, 12.3f, ""));
            CollectionAssert.Contains(TrainerTablet.NoBoxWords, "without");
            Assert.AreEqual(1000, FusedBodySource.RequestTimeoutMs, "a second per request");
            Assert.Less(FusedBodySource.QuickRetryMs, 250, "a failed request asked again soon");
        }

        [Test]
        public void TheOneBoxNearTheTeacherIsTheOneAskedAboutAtStart()
        {
            var spine = new Vector3(0f, 0f, 2.2f);
            var small = new ObjectSpec { id = "box_1", name = "Box" };
            Assert.AreSame(Box, TrainingObjects.OnlyOneNear(new[] { (Box, new Vector3(0.5f, -0.8f, 2.6f), true) }, spine));
            Assert.IsNull(TrainingObjects.OnlyOneNear(new[] { (Box, new Vector3(0.5f, -0.8f, 2.6f), true), (small, new Vector3(-0.6f, -0.8f, 2.0f), true) }, spine),
                "two boxes: asked, not guessed");
            Assert.AreSame(Box, TrainingObjects.OnlyOneNear(new[] { (Box, new Vector3(0.5f, -0.8f, 2.6f), true), (small, new Vector3(3.5f, -0.8f, 2.0f), true) }, spine),
                "the other one far away");
            Assert.IsNull(TrainingObjects.OnlyOneNear(new[] { (Box, new Vector3(0.5f, -0.8f, 2.6f), false) }, spine), "not tracked now");
            Assert.IsNull(TrainingObjects.OnlyOneNear(new (ObjectSpec, Vector3, bool)[0], spine));
            Assert.AreEqual("Large box added to this step.", TrainingObjects.AddedWords("Large box"));
            CollectionAssert.AreEqual(new[] { "add it", "add the box", "add", "yes" }, TrainerTablet.AddItWords);
        }

        static List<RecordedFrame> Recording(float before, float move, float after, float speed)
        {
            var frames = new List<RecordedFrame>();
            var stand = new BodySample();
            DemoBodySource.Pose(0f, stand);
            for (float t = 0f; t <= before + move + after + 1e-4f; t += 1f / 30f)
            {
                float shift = Mathf.Clamp(t - before, 0f, move) * speed;
                var f = RecordedFrame.From(stand, t);
                for (int k = 0; k < KJ.Count; k++) f.Joints[k] = stand.Positions[k] + new Vector3(shift, 0f, 0f);
                frames.Add(f);
            }
            return frames;
        }

        [Test]
        public void TheTrimNeverCutsASlowMovementOrTheBoxMoving()
        {
            var slow = StepTrim.Trim(Recording(2f, 4f, 2f, 0.05f), out float cutStart, out float cutEnd);
            Assert.That(cutStart, Is.InRange(1.0f, 1.5f), "the waiting cut, the movement (from 2 s) kept with at least half a second before it");
            Assert.That(cutEnd, Is.InRange(1.0f, 1.5f), "the waiting cut, the movement (to 6 s) kept with at least half a second after it");
            Assert.GreaterOrEqual(slow[slow.Count - 1].t, 5f, "the whole slow movement kept");

            var boxFirst = StepTrim.Trim(Recording(2f, 2f, 2f, 0.5f), out cutStart, out cutEnd, StepTrim.Margin, 0.8f, 5.5f);
            Assert.AreEqual(0.05f, cutStart, 0.05f, "kept from the box's first move, less the margin");
            Assert.AreEqual(0f, cutEnd, 0.05f, "kept to the box's last move and its margin (the recording's end)");

            StepTrim.Trim(Recording(6f, 0f, 0f, 0f), out cutStart, out cutEnd, StepTrim.Margin, 2f, 3f);
            Assert.AreEqual(2f - StepTrim.Margin, cutStart, 0.05f);
            Assert.AreEqual(3f - StepTrim.Margin, cutEnd, 0.05f);

            var frames = Carried(1f / 30f);
            Assert.IsTrue(TrainingObjects.BoxMoves(frames, out float first, out float last));
            Assert.AreEqual(1f, first, 0.05f);
            Assert.AreEqual(3f, last, 0.1f);
            Assert.IsFalse(TrainingObjects.BoxMoves(new List<ObjectTrackFrame> { F(0f, Floor, true, false, Away, AwayRight), F(2f, Floor, true, false, Away, AwayRight) }, out _, out _));

            Assert.AreEqual("Cut 2.1 s of standing still at the start and 1.3 s at the end.", TrainerTablet.TrimWords(2.1f, 1.3f));
            Assert.AreEqual("Cut 2.1 s of standing still at the start.", TrainerTablet.TrimWords(2.1f, 0f));
            Assert.AreEqual("Cut 1.3 s of standing still at the end.", TrainerTablet.TrimWords(0f, 1.3f));
        }
    }
}
