using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // The step recorder's clock
    public class RecorderClockTests
    {
        const double Offset = 1796269000.0;

        static BodySample Body(float headY, float age)
        {
            var s = new BodySample();
            DemoBodySource.Pose(0f, s);
            s.Positions[KJ.Head] = new Vector3(0f, headY, 2f);
            s.HasBody = true;
            s.Age = age;
            return s;
        }

        static TrackedPoses Headset(float y)
        {
            var p = TrackedPoses.None;
            p.Xr = true;
            p.Head = new Pose(new Vector3(0f, y, 0f), Quaternion.identity);
            return p;
        }

        [Test]
        public void RowsKeepTheBodysOwnMomentWithNoCapOnTheGaps()
        {
            var r = new StepRecorder();
            r.Start(Offset);
            double[] moments = { 10.0, 10.05, 10.65, 11.95 };
            foreach (double m in moments) Assert.IsTrue(r.Add(Body(1.6f, 0.3f), m + 0.3, TrackedPoses.None));
            var rows = r.Stop();
            Assert.AreEqual(4, rows.Count);
            for (int i = 0; i < 4; i++)
            {
                Assert.AreEqual(moments[i] - moments[0], rows[i].t, 1e-4, "row " + i + ": the real time since the first row");
                Assert.AreEqual(moments[i] + Offset, rows[i].Unix, 1e-4, "row " + i + ": its laptop time is its body's moment");
                Assert.AreEqual(0.3f, rows[i].Age, 1e-5f);
            }
            Assert.AreEqual(1.95f, r.Seconds, 1e-4f, "the 1.3 s gap is kept whole");
        }

        [Test]
        public void ABodyGivenAgainThroughAHoldAddsNoRow()
        {
            var r = new StepRecorder();
            r.Start(Offset);
            Assert.IsTrue(r.Add(Body(1.6f, 0.3f), 10.0, TrackedPoses.None));
            Assert.IsFalse(r.Add(Body(1.6f, 0.55f), 10.25, TrackedPoses.None), "held at 10.25");
            Assert.IsFalse(r.Add(Body(1.6f, 0.8f), 10.5, TrackedPoses.None), "held at 10.5");
            Assert.IsFalse(r.Add(Body(1.6f, 1.05f), 10.75, TrackedPoses.None), "held at 10.75");
            Assert.IsFalse(r.Add(Body(1.6f, 1.2f), 10.8, TrackedPoses.None), "an older body");
            Assert.IsTrue(r.Add(Body(1.2f, 0.3f), 10.8, TrackedPoses.None), "the next new body");
            var rows = r.Stop();
            Assert.AreEqual(2, rows.Count);
            Assert.AreEqual(0.8f, rows[1].t, 1e-4f, "the hold lasts as long as it did, 0.8 s, then the new body");
        }

        [Test]
        public void TheStepsClockForTheObjectsRunsInRealTimeBetweenRows()
        {
            var r = new StepRecorder();
            r.Start(Offset);
            Assert.AreEqual(0f, r.ClockAt(5.0), "before the first row");
            r.Add(Body(1.6f, 0.4f), 10.0, TrackedPoses.None);
            r.Add(Body(1.6f, 0.4f), 10.5, TrackedPoses.None);
            Assert.AreEqual(0.9f, r.ClockAt(10.5), 1e-4f);
            Assert.AreEqual(1.4f, r.ClockAt(11.0), 1e-4f);
        }

        [Test]
        public void PausedTimeIsLeftOutWhileEachRowKeepsItsLaptopTime()
        {
            var r = new StepRecorder();
            r.Start(Offset);
            r.Add(Body(1.6f, 0.3f), 10.3, TrackedPoses.None);
            r.Add(Body(1.6f, 0.3f), 10.4, TrackedPoses.None);
            r.Pause();
            Assert.IsFalse(r.Add(Body(1.6f, 0.3f), 15.0, TrackedPoses.None), "nothing while paused");
            r.Resume();
            r.Add(Body(1.6f, 0.3f), 20.3, TrackedPoses.None);
            r.Add(Body(1.6f, 0.3f), 20.4, TrackedPoses.None);
            var rows = r.Stop();
            Assert.AreEqual(4, rows.Count);
            Assert.AreEqual(0.2f, rows[3].t, 1e-4f, "the pause does not count");
            Assert.AreEqual(20.1 + Offset, rows[3].Unix, 1e-4, "the row's laptop time is still its own");
        }

        [Test]
        public void ATenSecondStepStaysWithinAFrameOfTheHeadsetLog()
        {
            const double start = 100.0, frame = 1.0 / 72.0;
            float Height(double unix) => 1.6f + 0.35f * Mathf.Sin((float)(2 * Math.PI * 0.4 * (unix - Offset - start)));
            var log = new List<(double t, float y)>();
            for (double u = Offset + start - 1.0; u < Offset + start + 14.0; u += 1.0 / 16) log.Add((u, Height(u)));
            float LogAt(double u)
            {
                int i = log.FindLastIndex(e => e.t <= u);
                var a = log[i];
                var b = log[i + 1];
                return Mathf.Lerp(a.y, b.y, (float)((u - a.t) / (b.t - a.t)));
            }

            var rng = new System.Random(7);
            var bodies = new List<(double arrive, double moment)>();
            double m = start + 0.2, nextHold = start + 1.0;
            while (m < start + 11.2)
            {
                double age = 0.45 + 0.1 * Math.Sin(m * 0.7);
                bodies.Add((m + age, m));
                if (m >= nextHold)
                {
                    double hold = 0.4 + rng.NextDouble() * 0.4;
                    for (double g = 0.25; g < hold; g += 0.25) bodies.Add((m + age + g, m));
                    m += hold;
                    nextHold += 1.0;
                }
                else m += 0.06 + rng.NextDouble() * 0.06;
            }
            bodies.Sort((a, b) => a.arrive.CompareTo(b.arrive));

            var r = new StepRecorder();
            var history = new PoseHistory();
            r.Start(Offset);
            var moments = new List<double>();
            double newest = double.NegativeInfinity, oldElapsed = 0, oldLast = double.NaN, firstArrival = double.NaN, lastArrival = 0;
            int next = 0;
            for (double now = start; now < start + 12.5; now += frame)
            {
                (double arrive, double moment)? got = null;
                while (next < bodies.Count && bodies[next].arrive <= now)
                {
                    var b = bodies[next++];
                    if (b.moment >= newest) got = b;
                }
                if (got != null)
                {
                    var b = got.Value;
                    newest = b.moment;
                    var s = Body(Height(b.moment + Offset), (float)(now - b.moment));
                    if (r.Add(s, now, history.At(StepRecorder.MomentOf(s, now))))
                    {
                        moments.Add(b.moment);
                        Assert.AreEqual(r.Seconds + s.Age, r.ClockAt(now), 1e-3f, "the objects' clock at the body's arrival");
                    }
                    if (!double.IsNaN(oldLast)) oldElapsed += Math.Min(0.2, now - oldLast);
                    oldLast = now;
                    if (double.IsNaN(firstArrival)) firstArrival = now;
                    lastArrival = now;
                }
                history.Add(now, Headset(Height(now + Offset)));
            }
            var rows = r.Stop();
            double rowsStart = StepRecorder.RowsStartUnix(rows, Offset + start, 0f);

            Assert.AreEqual(moments.Count, rows.Count);
            Assert.Greater(rows.Count, 45, "about 5 to 6 new bodies a second");
            Assert.Greater(rows[rows.Count - 1].t, 10f, "a step over 10 s");
            Assert.Greater(lastArrival - firstArrival - oldElapsed, 0.5, "an uncorrected clock would fall behind");

            double worstTime = 0, worstHead = 0, worstBody = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                double real = moments[i] + Offset, at = rowsStart + rows[i].t;
                worstTime = Math.Max(worstTime, Math.Abs(at - real));
                worstHead = Math.Max(worstHead, Math.Abs(rows[i].Head.position.y - LogAt(at)));
                worstBody = Math.Max(worstBody, Math.Abs(rows[i].Joints[KJ.Head].y - rows[i].Head.position.y));
            }
            Assert.Less(worstTime, 1.0 / 30, "each row's time is where its body was, within a frame (worst " + worstTime * 1000 + " ms)");
            Assert.Less(worstHead, 0.005, "each row's headset matches the headset log at the row's time (worst " + worstHead * 100 + " cm)");
            Assert.Less(worstBody, 0.005, "the body and the headset in a row are one moment (worst " + worstBody * 100 + " cm)");
        }

        [Test]
        public void RowsStartAtTheFirstRowsOwnLaptopTimeAfterATrim()
        {
            var r = new StepRecorder();
            r.Start(Offset);
            for (int i = 0; i <= 120; i++)
            {
                double moment = 50.0 + i / 20.0;
                var s = Body(1.6f, 0.4f);
                float squat = i > 40 && i < 80 ? 0.4f * Mathf.Sin((i - 40) / 40f * Mathf.PI) : 0f;
                for (int k = 0; k < KJ.Count; k++) s.Positions[k].y -= squat;
                r.Add(s, moment + 0.4, TrackedPoses.None);
            }
            var all = r.Stop();
            var kept = StepTrim.Trim(all, out float cutStart, out float cutEnd);
            Assert.Greater(cutStart, 0.3f, "a still start was cut");
            Assert.AreEqual(0f, kept[0].t, 1e-5f, "the kept rows start again at 0");
            double rowsStart = StepRecorder.RowsStartUnix(kept, Offset + 49.0, cutStart);
            Assert.AreEqual(kept[0].Unix, rowsStart, 1e-6, "the first kept row's own laptop time");
            foreach (var f in kept) Assert.AreEqual(f.Unix, rowsStart + f.t, 1e-3, "Refine's time for each row is its body's");
            foreach (var f in kept) f.Unix = 0;
            Assert.AreEqual(Offset + 49.0 + cutStart, StepRecorder.RowsStartUnix(kept, Offset + 49.0, cutStart), 1e-6);
        }

        [Test]
        public void TheHeadsetsDevicesAreTakenAtTheBodysMoment()
        {
            var h = new PoseHistory();
            var a = Headset(1.0f);
            a.Left = new DevicePose { Pose = new Pose(new Vector3(0f, 1f, 0f), Quaternion.identity), Tracked = true, State = 3 };
            a.LeftHand = new HandPose { Tracked = true, HighFidelity = 1f, Confidence = "high", Wrist = new Pose(Vector3.zero, Quaternion.identity) };
            var b = Headset(2.0f);
            b.Left = new DevicePose { Pose = new Pose(new Vector3(0f, 2f, 0f), Quaternion.Euler(0f, 90f, 0f)), Tracked = false, State = 3 };
            b.LeftHand = HandPose.None;
            h.Add(10.0, a);
            h.Add(10.1, b);

            var at = h.At(10.025);
            Assert.AreEqual(1.25f, at.Head.position.y, 1e-4f, "the head between two frames");
            Assert.AreEqual(1.25f, at.Left.Pose.position.y, 1e-4f, "a predicted position is still blended");
            Assert.AreEqual(22.5f, Quaternion.Angle(Quaternion.identity, at.Left.Pose.rotation), 0.05f);
            Assert.IsTrue(at.Left.Tracked, "the flags of the nearer frame");
            Assert.IsTrue(at.LeftHand.Tracked, "a hand lost in one frame is the nearer frame's");
            Assert.IsFalse(h.At(10.08).LeftHand.Tracked);
            Assert.AreEqual(1.0f, h.At(9.0).Head.position.y, 1e-5f, "before the first frame: the first");
            Assert.AreEqual(2.0f, h.At(11.0).Head.position.y, 1e-5f, "after the last: the last");
            Assert.IsFalse(new PoseHistory().At(5.0).Xr, "nothing read: no headset");

            for (int i = 0; i < 1000; i++) h.Add(11.0 + i / 72.0, Headset(1.5f));
            Assert.LessOrEqual(h.Count, (int)(PoseHistory.KeepSeconds * 72) + 4);
        }

        [Test]
        public void TheNewColumnsSurviveTheCsvAndOlderCsvsStillRead()
        {
            var r = new StepRecorder();
            r.Start(Offset);
            var p = Headset(1.62f);
            p.Left = new DevicePose { Pose = new Pose(new Vector3(-0.2f, 1.1f, 0.3f), Quaternion.Euler(10f, 20f, 30f)), Tracked = false, State = 3, Meta = "predicted" };
            p.Right = new DevicePose { Pose = new Pose(new Vector3(0.2f, 1.0f, 0.3f), Quaternion.identity), Tracked = true, State = 15, Meta = "tracked" };
            p.RightHand = new HandPose
            {
                Tracked = true, Confidence = "high", HighFidelity = 0.75f, WristTracked = false, PalmTracked = true,
                Wrist = new Pose(new Vector3(0.25f, 1.05f, 0.35f), Quaternion.Euler(0f, 45f, 0f)),
                Palm = new Vector3(0.26f, 1.04f, 0.4f), MiddleTip = new Vector3(0.27f, 1.03f, 0.5f), ThumbTip = new Vector3(0.22f, 1.06f, 0.45f),
            };
            r.Add(Body(1.6f, 0.4123f), 9.0, p);
            r.Add(Body(1.6f, 0.4123f), 9.1, p);
            var rows = r.Stop();
            string path = Path.Combine(Path.GetTempPath(), "xre_recorder_clock_test.csv");
            try
            {
                TutorialStore.WriteFrames(path, rows);
                var back = TutorialStore.ReadFrames(path);
                Assert.AreEqual(rows[1].Unix, back[1].Unix, 1e-4, "the laptop time to a tenth of a millisecond");
                Assert.Greater(back[1].Unix, 1.7e9);
                Assert.AreEqual(0.4123f, back[1].Age, 1e-4f);
                Assert.IsFalse(back[1].LeftTracked);
                Assert.AreEqual(3, back[1].LeftState, "left: position and rotation, predicted");
                Assert.AreEqual("predicted", back[1].LeftMeta, "Meta's word for the left controller");
                Assert.IsTrue(back[1].RightTracked);
                Assert.AreEqual(15, back[1].RightState);
                Assert.AreEqual("tracked", back[1].RightMeta);
                Assert.AreEqual("", back[1].LeftHand.Confidence, "no confidence for a hand not seen");
                Assert.Less(Quaternion.Angle(p.Left.Pose.rotation, back[1].Left.rotation), 0.01f);
                Assert.IsFalse(back[1].LeftHand.Tracked);
                Assert.IsTrue(back[1].RightHand.Tracked);
                Assert.AreEqual("high", back[1].RightHand.Confidence);
                Assert.AreEqual(0.75f, back[1].RightHand.HighFidelity, 1e-5f);
                Assert.IsFalse(back[1].RightHand.WristTracked, "the wrist inferred");
                Assert.IsTrue(back[1].RightHand.PalmTracked, "the palm tracked");
                Assert.Less(Vector3.Distance(p.RightHand.Wrist.position, back[1].RightHand.Wrist.position), 1e-4f);
                Assert.Less(Quaternion.Angle(p.RightHand.Wrist.rotation, back[1].RightHand.Wrist.rotation), 0.01f);
                Assert.Less(Vector3.Distance(p.RightHand.MiddleTip, back[1].RightHand.MiddleTip), 1e-4f);
                Assert.Less(Vector3.Distance(p.RightHand.ThumbTip, back[1].RightHand.ThumbTip), 1e-4f);

                var header = File.ReadLines(path).First().Split(',');
                Assert.AreEqual("right_qw", header[Array.IndexOf(header, "trunk_flexion") - 1]);
                Assert.AreEqual("knee_right", header[Array.IndexOf(header, "unix") - 1]);
                Assert.AreEqual(header.Length, File.ReadLines(path).Skip(1).First().Split(',').Length, "one value for each column");

                int angles = Array.IndexOf(header, "knee_right") + 1;
                File.WriteAllLines(path, File.ReadAllLines(path).Select(l => string.Join(",", l.Split(',').Take(angles))));
                var old = TutorialStore.ReadFrames(path);
                Assert.AreEqual(2, old.Count);
                Assert.AreEqual(0.0, old[1].Unix);
                Assert.IsFalse(old[1].RightHand.Tracked);
                Assert.AreEqual(p.Right.Pose.position.x, old[1].Right.position.x, 1e-4f, "its controllers as before");
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void RowsTakeTheQuestsControllersAndHandsAsSentAtTheBodysMoment()
        {
            var before = RecordedPoses.QuestAt;
            try
            {
                var own = Headset(1.7f);
                own.Left = new DevicePose { Pose = new Pose(new Vector3(9f, 9f, 9f), Quaternion.identity), State = 3 };
                double asked = 0;
                RecordedPoses.QuestAt = (double unix, out TrackedPoses q) =>
                {
                    asked = unix;
                    q = TrackedPoses.None;
                    q.Head = new Pose(new Vector3(0f, -5f, 0f), Quaternion.identity);
                    q.Left = new DevicePose { Pose = new Pose(new Vector3(-0.2f, 1f, 0.3f), Quaternion.identity), State = 3, Meta = "predicted" };
                    q.RightHand = new HandPose { Tracked = true, Confidence = "low", HighFidelity = 0.4f, Wrist = Pose.identity };
                    return unix < 2000;
                };
                var got = RecordedPoses.AtMoment(own, 1234.5);
                Assert.AreEqual(1234.5, asked, "asked at the body's moment on the laptop's clock");
                Assert.AreEqual("predicted", got.Left.Meta, "the controllers as the Quest's sender gave 8453");
                Assert.AreEqual(-0.2f, got.Left.Pose.position.x, 1e-6f);
                Assert.AreEqual("low", got.RightHand.Confidence, "and the hands");
                Assert.AreEqual(1.7f, got.Head.position.y, 1e-6f, "the head stays the trainer's own");

                Assert.AreEqual(9f, RecordedPoses.AtMoment(own, 2500.0).Left.Pose.position.x, 1e-6f, "nothing kept near that moment: the trainer's own");
                RecordedPoses.QuestAt = (double unix, out TrackedPoses q) => throw new InvalidOperationException("test");
                Assert.AreEqual(9f, RecordedPoses.AtMoment(own, 1234.5).Left.Pose.position.x, 1e-6f, "a failing reader: the trainer's own");
                RecordedPoses.QuestAt = null;
                Assert.AreEqual(9f, RecordedPoses.AtMoment(own, 1234.5).Left.Pose.position.x, 1e-6f, "no reader: the trainer's own");
            }
            finally
            {
                RecordedPoses.QuestAt = before;
            }
        }

        [Test]
        public void TheReplayPlaysAtTheRowsRealTimesAndHoldsTheFigureThroughAGap()
        {
            var frames = new List<RecordedFrame>();
            float[] times = { 0f, 0.1f, 1.6f, 1.7f };
            foreach (float t in times) frames.Add(RecordedFrame.From(Body(1f + t, 0f), t));
            var source = new RecordingBodySource(frames);
            var s = new BodySample();
            Assert.IsTrue(source.Poll(s, 100.0));
            Assert.AreEqual(1f, s.Positions[KJ.Head].y, 1e-5f);
            Assert.IsTrue(source.Poll(s, 100.12));
            Assert.AreEqual(1.1f, s.Positions[KJ.Head].y, 1e-5f, "row 1 at 0.1 s");
            Assert.IsFalse(source.Poll(s, 100.2), "nothing new yet");
            double lastGiven = 100.12;
            for (double now = 100.15; now < 101.59; now += 1.0 / 72)
            {
                if (source.Poll(s, now))
                {
                    Assert.AreEqual(1.1f, s.Positions[KJ.Head].y, 1e-5f, "the same row through the gap");
                    Assert.AreEqual(now - 100.12, s.Age, 1e-3, "given again, it is still that row's moment");
                    lastGiven = now;
                }
                Assert.Less(now - lastGiven, RecordingBodySource.HeldEverySeconds + 0.02, "given again at " + now);
            }
            Assert.IsTrue(source.Poll(s, 101.62));
            Assert.AreEqual(2.6f, s.Positions[KJ.Head].y, 1e-5f, "row 2 at its real 1.6 s");
            Assert.AreEqual(0f, s.Age, 1e-6f);
        }
    }
}
