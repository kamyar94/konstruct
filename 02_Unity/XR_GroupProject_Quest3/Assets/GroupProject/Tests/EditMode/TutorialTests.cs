using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    public class TutorialTests
    {
        static BodySample Pose(float t)
        {
            var s = new BodySample();
            DemoBodySource.Pose(t, s);
            return s;
        }

        [Test]
        public void RecorderLeavesPausedTimeOut()
        {
            var r = new StepRecorder();
            r.Start();
            r.Add(Pose(0f), 10.0, false, UnityEngine.Pose.identity, UnityEngine.Pose.identity, UnityEngine.Pose.identity);
            r.Add(Pose(0.1f), 10.1, false, UnityEngine.Pose.identity, UnityEngine.Pose.identity, UnityEngine.Pose.identity);
            r.Pause();
            r.Add(Pose(0.2f), 15.0, false, UnityEngine.Pose.identity, UnityEngine.Pose.identity, UnityEngine.Pose.identity);
            r.Resume();
            r.Add(Pose(0.3f), 20.0, false, UnityEngine.Pose.identity, UnityEngine.Pose.identity, UnityEngine.Pose.identity);
            r.Add(Pose(0.4f), 20.1, false, UnityEngine.Pose.identity, UnityEngine.Pose.identity, UnityEngine.Pose.identity);
            var frames = r.Stop();
            Assert.AreEqual(4, frames.Count, "the paused frame is not kept");
            Assert.AreEqual(0.2f, frames[3].t, 1e-4f, "the 10 s pause does not count");
            Assert.AreEqual(StepRecorder.Mode.Idle, r.State);
        }

        [Test]
        public void FramesSurviveTheCsvRoundTrip()
        {
            var frames = new List<RecordedFrame>();
            for (int i = 0; i < 5; i++)
            {
                var f = RecordedFrame.From(Pose(i * 0.6f), i / 30f);
                f.Xr = true;
                f.Left = new Pose(new Vector3(0.1f, 1f, 0.2f), Quaternion.Euler(10f, 20f, 30f));
                frames.Add(f);
            }
            string path = Path.Combine(Path.GetTempPath(), "xre_frames_test.csv");
            TutorialStore.WriteFrames(path, frames);
            var back = TutorialStore.ReadFrames(path);
            string header = File.ReadAllLines(path)[0];
            File.Delete(path);
            Assert.AreEqual(5, back.Count);
            Assert.AreEqual(frames[3].t, back[3].t, 1e-4f);
            Assert.Less(Vector3.Distance(frames[4].Joints[KJ.KneeLeft], back[4].Joints[KJ.KneeLeft]), 1e-4f);
            Assert.AreEqual(frames[4].States[KJ.FootLeft], back[4].States[KJ.FootLeft]);
            Assert.IsTrue(back[2].Xr);
            Assert.Less(Quaternion.Angle(frames[2].Left.rotation, back[2].Left.rotation), 0.01f);
            StringAssert.Contains("KneeLeft_x", header);
            StringAssert.Contains("trunk_flexion", header);
        }

        [Test]
        public void PlaybackLoopsThroughTheRecording()
        {
            var frames = new List<RecordedFrame>();
            for (int i = 0; i <= 30; i++) frames.Add(RecordedFrame.From(Pose(i * 0.1f), i / 30f));
            var source = new RecordingBodySource(frames);
            var s = new BodySample();
            Assert.IsTrue(source.Poll(s, 100.0));
            Assert.IsTrue(s.HasBody);
            Assert.IsTrue(source.Poll(s, 100.5));
            Assert.AreEqual(frames[15].Joints[KJ.Head], s.Positions[KJ.Head]);
            Assert.IsTrue(source.Poll(s, 100.0 + 1.5 + 0.2), "loops after the end and a short hold");
            Assert.AreEqual(1f, source.Duration, 1e-4f);
        }

        [Test]
        public void BuiltInTutorialIsAlwaysListedFirst()
        {
            var all = TutorialStore.All();
            Assert.Greater(all.Count, 0);
            Assert.AreEqual(TutorialStore.BuiltInId, all[0].id);
            Assert.IsTrue(all[0].BuiltIn);
            Assert.IsNull(TutorialStore.LoadFrames(all[0], 0), "the built-in task plays the reference motion");
        }
    }
}
