using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace XRE.GroupProject.Tests
{
    // A try against the correct way
    public class StepCompareTests
    {
        const float Fps = 30f;

        // A recording's angles
        static AngleSeries Series(float seconds, Func<float, float> back, Func<float, float> knees, Func<float, float> neck = null, Func<float, float> arms = null)
        {
            int n = Mathf.RoundToInt(seconds * Fps) + 1;
            var t = new float[n];
            var v = new float[AngleSeries.JointCount][];
            for (int j = 0; j < v.Length; j++) v[j] = new float[n];
            for (int i = 0; i < n; i++)
            {
                t[i] = i / Fps;
                v[(int)CompareJoint.Back][i] = back(t[i]);
                v[(int)CompareJoint.Knees][i] = knees(t[i]);
                v[(int)CompareJoint.Neck][i] = neck != null ? neck(t[i]) : 10f;
                v[(int)CompareJoint.Arms][i] = arms != null ? arms(t[i]) : 20f;
            }
            return new AngleSeries(t, v);
        }

        static float[] Same(AngleSeries s) => Enumerable.Range(0, s.Count).Select(i => (float)i).ToArray();

        // A peak of the given height at a time, falling to nothing a second either side
        static float Bump(float t, float at, float height, float width = 1f) => height * Mathf.Max(0f, 1f - Mathf.Abs(t - at) / width);

        [Test]
        public void TheBackIsNamedFirstWithItsTime()
        {
            var correct = Series(4f, t => 10f + Bump(t, 2.1f, 15f), t => 20f + Bump(t, 2.1f, 70f));
            var tri = Series(4f, t => 10f + Bump(t, 2.1f, 38f), t => 25f + Bump(t, 2.1f, 70f));
            var c = StepCompare.Compare(tri, correct, Same(tri));
            Assert.AreEqual(CompareJoint.Back, c.Picked);
            Assert.IsTrue(c.Noticeable);
            Assert.AreEqual(2.1f, c[CompareJoint.Back].At, 0.5f / Fps);
            Assert.AreEqual("Back bend peaked at 48° at 2.1 s (correct 25°).", c.Sentence);
            Assert.AreEqual("Knees within 5° of the correct way all through.", c.Second);
            Assert.IsTrue(c.SecondGood, "the second sentence is good, so it shows in the safe colour");
            StringAssert.StartsWith("Last time your back bent to 48°", c.StartSentence);
            StringAssert.EndsWith("the correct way keeps it near 25°.", c.StartSentence);
            Assert.AreEqual(UiTone.Caution, c.Tone, "48° is in the back bend's middle band");
        }

        [Test]
        public void TheKneesAreNamedWhenTheBackStaysClose()
        {
            var correct = Series(3f, t => 10f + Bump(t, 1.2f, 15f), t => 10f + Bump(t, 1.2f, 80f));
            var tri = Series(3f, t => 12f + Bump(t, 1.2f, 15f), t => 10f + Bump(t, 1.2f, 40f));
            var c = StepCompare.Compare(tri, correct, Same(tri));
            Assert.AreEqual(CompareJoint.Knees, c.Picked);
            Assert.AreEqual(1.2f, c[CompareJoint.Knees].At, 0.5f / Fps);
            Assert.AreEqual("Knee bend was 50° at 1.2 s (correct 90°).", c.Sentence);
            Assert.AreEqual("Back bend within 2° of the correct way all through.", c.Second);
            Assert.IsTrue(c.SecondGood);
            StringAssert.Contains("your knees bent only to 50°", c.StartSentence);
            Assert.AreEqual(UiTone.High, c.Tone, "40° from the correct way is past the knee guide's caution band");
        }

        [Test]
        public void TheOthersAreNamedOnlyWhenTheBackAndKneesAreClose()
        {
            var correct = Series(3f, t => 10f + Bump(t, 1.5f, 15f), t => 20f + Bump(t, 1.5f, 60f));
            var armsHigh = Series(3f, t => 10f + Bump(t, 1.5f, 15f), t => 20f + Bump(t, 1.5f, 60f), arms: t => 20f + Bump(t, 1.5f, 30f));
            Assert.AreEqual(CompareJoint.Arms, StepCompare.Compare(armsHigh, correct, Same(armsHigh)).Picked);
            var backToo = Series(3f, t => 10f + Bump(t, 1.5f, 27f), t => 20f + Bump(t, 1.5f, 60f), arms: t => 20f + Bump(t, 1.5f, 30f));
            Assert.AreEqual(CompareJoint.Back, StepCompare.Compare(backToo, correct, Same(backToo)).Picked, "the back bend comes first even when the arms are further off");
        }

        [Test]
        public void ATryCloseToTheCorrectWayReadsAsClose()
        {
            var correct = Series(3f, t => 10f + Bump(t, 1.5f, 15f), t => 20f + Bump(t, 1.5f, 60f));
            var tri = Series(3f, t => 13f + Bump(t, 1.5f, 15f), t => 24f + Bump(t, 1.5f, 60f));
            var c = StepCompare.Compare(tri, correct, Same(tri));
            Assert.IsFalse(c.Noticeable);
            Assert.AreEqual(CompareJoint.Back, c.Picked);
            Assert.AreEqual("Last time you stayed close to the correct way all through.", c.StartSentence);
            Assert.AreEqual(UiTone.Safe, c.Tone);
            Assert.AreEqual(0, c.Marks.Count, "nothing far enough off to mark");
        }

        [Test]
        public void ALaterTryIsComparedWithTheLastOne()
        {
            var correct = Series(4f, t => 10f + Bump(t, 2f, 15f), t => 20f + Bump(t, 2f, 70f));
            var first = StepCompare.Compare(Series(4f, t => 10f + Bump(t, 2f, 38f), t => 20f + Bump(t, 2f, 70f)), correct, Same(correct));
            var better = StepCompare.Compare(Series(4f, t => 10f + Bump(t, 2.1f, 29f), t => 20f + Bump(t, 2f, 70f)), correct, Same(correct), first);
            StringAssert.EndsWith(": better than last time (48°).", better.Sentence);
            StringAssert.StartsWith("Back bend peaked at 39° at 2.1 s", better.Sentence);
            var worse = StepCompare.Compare(Series(4f, t => 10f + Bump(t, 2f, 50f), t => 20f + Bump(t, 2f, 70f)), correct, Same(correct), first);
            StringAssert.EndsWith(": worse than last time (48°).", worse.Sentence);
            var same = StepCompare.Compare(Series(4f, t => 10f + Bump(t, 2f, 39f), t => 20f + Bump(t, 2f, 70f)), correct, Same(correct), first);
            StringAssert.EndsWith(": the same as last time (48°).", same.Sentence);
            Assert.IsFalse(first.Sentence.Contains("last time"), "a first try has nothing to compare with");
        }

        [Test]
        public void MarksAreRedInTheHighBandAndAmberElse()
        {
            var correct = Series(4f, t => 30f, t => 40f);
            var tri = Series(4f, t => 30f + Bump(t, 1f, 40f, 0.3f) + Bump(t, 3f, 15f, 0.3f), t => 40f + Bump(t, 2f, 35f, 0.3f));
            var c = StepCompare.Compare(tri, correct, Same(tri));
            Assert.AreEqual(3, c.Marks.Count);
            Assert.AreEqual(1f, c.Marks[0].At, 0.05f);
            Assert.AreEqual(CompareJoint.Back, c.Marks[0].Joint);
            Assert.AreEqual(UiTone.High, c.Marks[0].Tone, "the back at 70° is in the high band");
            Assert.AreEqual(2f, c.Marks[1].At, 0.05f);
            Assert.AreEqual(CompareJoint.Knees, c.Marks[1].Joint);
            Assert.AreEqual(UiTone.High, c.Marks[1].Tone, "knees 35° from the correct way");
            Assert.AreEqual(3f, c.Marks[2].At, 0.05f);
            Assert.AreEqual(UiTone.Caution, c.Marks[2].Tone, "the back at 45° is in the middle band");
            for (int i = 1; i < c.Marks.Count; i++) Assert.GreaterOrEqual(c.Marks[i].At - c.Marks[i - 1].At, StepCompare.MarkSpacingSeconds);
        }

        [Test]
        public void TheSamePointOfTheStepIsFoundAtAnotherPace()
        {
            var correct = DemoBodySource.Cycle();
            var slow = new List<RecordedFrame>();
            var s = new BodySample();
            for (int i = 0; i <= Mathf.RoundToInt(DemoBodySource.CycleSeconds * 1.5f * Fps); i++)
            {
                float t = i / Fps;
                DemoBodySource.Pose(t / 1.5f, s);
                slow.Add(RecordedFrame.From(s, t));
            }
            var map = StepCompare.Align(slow, correct);
            Assert.AreEqual(slow.Count, map.Length);
            for (int i = 1; i < map.Length; i++) Assert.GreaterOrEqual(map[i], map[i - 1], "never goes back");
            int far = 0;
            for (int i = 0; i < map.Length; i++)
                if (Mathf.Abs(map[i] - i / 1.5f) > 20f) far++;
            Assert.Less(far, map.Length / 10, "the matched point follows the slower lift");
            Assert.AreEqual(40f, StepCompare.AlignedIndex(new[] { 0f, 20f, 60f }, 1.5f), 1e-4f);
        }

        static readonly int[] Upper =
        {
            KJ.SpineMid, KJ.Neck, KJ.Head, KJ.ShoulderLeft, KJ.ElbowLeft, KJ.WristLeft, KJ.HandLeft, KJ.ShoulderRight, KJ.ElbowRight,
            KJ.WristRight, KJ.HandRight, KJ.SpineShoulder, KJ.HandTipLeft, KJ.ThumbLeft, KJ.HandTipRight, KJ.ThumbRight,
        };

        // The upper body turned forward about the spine base
        static void Lean(RecordedFrame f, float degrees)
        {
            var up = new Ground(f.Floor, f.Joints).Up;
            var right = Vector3.ProjectOnPlane(f.Joints[KJ.HipRight] - f.Joints[KJ.HipLeft], up).normalized;
            var forward = Vector3.Cross(up, right);
            var turn = Quaternion.AngleAxis(degrees, right);
            if (Vector3.Dot(turn * up, forward) < 0f) turn = Quaternion.AngleAxis(-degrees, right);
            var pivot = f.Joints[KJ.SpineBase];
            foreach (int k in Upper) f.Joints[k] = pivot + turn * (f.Joints[k] - pivot);
        }

        [Test]
        public void ARecordedPairNamesTheBackAndWhen()
        {
            var correct = DemoBodySource.Cycle();
            float from = DemoBodySource.CarryingAt - 0.5f, to = DemoBodySource.CarryingAt + 0.5f;
            var tri = DemoBodySource.Cycle();
            foreach (var f in tri)
                if (f.t > from && f.t < to) Lean(f, 50f * Mathf.Sin(Mathf.PI * (f.t - from) / (to - from)));
            var c = StepCompare.Compare(tri, correct);
            Assert.AreEqual(CompareJoint.Back, c.Picked, c.Sentence);
            var back = c[CompareJoint.Back];
            Assert.That(back.At, Is.InRange(from, to), "the moment named is inside the lean");
            Assert.Greater(back.Excess, 25f, "the back went well past the correct way at the same point");
            Assert.AreEqual(DemoBodySource.CarryingAt, back.At, 0.25f);
            StringAssert.StartsWith("Back bend peaked at ", c.Sentence);
            StringAssert.Contains($"at {back.At:0.0} s", c.Sentence);
            Assert.IsTrue(c.Marks.Any(m => m.Joint == CompareJoint.Back && m.At > from && m.At < to), "a mark at the lean");
        }

        [Test]
        public void ATryHasItsPeaksBandsAndHardestWorkingMuscles()
        {
            var frames = DemoBodySource.Cycle();
            var t = new StepTry
            {
                Step = 1, Attempt = 2, Frames = frames, Stats = new TrialStats(), Started = new DateTime(2026, 11, 24, 15, 10, 0),
                Ended = new DateTime(2026, 11, 24, 15, 10, 9), Shown = new CueSettings { guide = false },
            };
            t.Comparison = StepCompare.Compare(frames, frames);
            var r = StepTry.RecordOf(t, "Lift");
            Assert.AreEqual(1, r.step);
            Assert.AreEqual(2, r.attempt);
            Assert.AreEqual("2026-11-24 15:10:00", r.start);
            Assert.IsFalse(r.shown.guide, "what was shown is noted");
            Assert.IsTrue(r.peaks.Any(p => p.joint == "Back bend" && p.degrees > 30f && p.hasCorrect));
            Assert.IsTrue(r.peaks.Any(p => p.joint == "Knee bend"));
            Assert.Greater(r.back.safe + r.back.caution + r.back.high, DemoBodySource.CycleSeconds - 0.5f, "every second in a band");
            Assert.Greater(r.back.caution, 0f, "the lift bends the back into the middle band");
            Assert.Greater(r.muscles.Count, 0);
            Assert.LessOrEqual(r.muscles.Count, TryAnalysis.MuscleCount);
            Assert.AreEqual(t.Comparison.Sentences.Count(), r.notes.Count, "the step end's sentences are kept");
            Assert.Greater(r.notes.Count, 0);
        }
    }

    // The step's playback
    public class StepReplayTests
    {
        [Test]
        public void TheClockRunsHoldsAndJumps()
        {
            var clock = new ReplayClock(4f);
            Assert.AreEqual(0f, clock.At(10.0), 1e-5f, "it starts when first asked");
            Assert.AreEqual(2f, clock.At(12.0), 1e-5f);
            Assert.IsFalse(clock.Ended(12.0));
            Assert.AreEqual(4f, clock.At(20.0), 1e-5f, "and holds at the end");
            Assert.IsTrue(clock.Ended(20.0));
            clock.Seek(1.5f, false, 20.0);
            Assert.IsTrue(clock.Held);
            Assert.AreEqual(1.5f, clock.At(25.0), 1e-5f, "a mark holds both figures there");
            Assert.IsFalse(clock.Ended(25.0));
            clock.Seek(1f, true, 30.0);
            Assert.AreEqual(2f, clock.At(31.0), 1e-5f, "or plays on from there");
            clock.Restart();
            Assert.AreEqual(0f, clock.At(40.0), 1e-5f);
        }

        [Test]
        public void BothFiguresShowTheSamePointOfTheStep()
        {
            var tryFrames = DemoBodySource.Cycle(10f);
            var correct = DemoBodySource.Cycle(20f);
            var times = StepCompare.TimesOf(tryFrames);
            var align = Enumerable.Range(0, tryFrames.Count).Select(i => i * 2f).ToArray();
            var clock = new ReplayClock(times[times.Length - 1]);
            var you = new ReplaySource(tryFrames, clock, t => StepCompare.IndexAtTime(times, t)) { StepIndex = 2 };
            var right = new ReplaySource(correct, clock, t => StepCompare.AlignedIndex(align, StepCompare.IndexAtTime(times, t))) { StepIndex = 2 };
            var a = new BodySample();
            var b = new BodySample();
            Assert.IsTrue(you.Poll(a, 100.0));
            Assert.IsTrue(right.Poll(b, 100.0));
            Assert.IsTrue(you.Poll(a, 103.05));
            Assert.IsTrue(right.Poll(b, 103.05));
            Assert.AreEqual(30.5f, you.Index, 1e-3f);
            Assert.AreEqual(61f, right.Index, 1e-3f);
            Assert.AreEqual(3.05f, you.StepTime, 1e-3f, "the try's objects follow the try's own time");
            Assert.AreEqual(3.05f, right.StepTime, 1e-3f);
            Assert.AreEqual(2, right.StepIndex);
            Assert.Less((a.Positions[KJ.HandLeft] - b.Positions[KJ.HandLeft]).magnitude, 0.03f, "the same moment of the lift on both");
            Assert.IsTrue(you.Poll(a, 200.0), "it keeps sending its last frame while it holds");
        }
    }

    // Tests a Learn session step by step: previous try display, kept tries and session end
    public class StepFlowTests
    {
        GameObject go;
        TrainingFlowManager flow;

        [SetUp]
        public void SetUp()
        {
            go = new GameObject("Flow");
            flow = go.AddComponent<TrainingFlowManager>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(go);

        [Test]
        public void ThePreviousTryShowsOnlyFromTheSecondTry()
        {
            flow.StartLearn();
            Assert.AreEqual(TrainingState.Demonstration, flow.State);
            Assert.IsTrue(flow.FirstTryAtStep);
            Assert.IsNull(flow.PreviousTry, "a first try shows the correct way only");
            Assert.AreEqual("", flow.StepStartSentence);
            Assert.AreEqual(1, flow.Trial);
            flow.Next();
            Assert.AreEqual(TrainingState.Practice, flow.State);
            flow.Next();
            Assert.AreEqual(TrainingState.Feedback, flow.State);
            Assert.IsNotNull(flow.StepEnd, "the step end compares the try");
            Assert.AreEqual(1, flow.Tries.Count);
            Assert.AreEqual(1, flow.LastTry.Attempt);

            flow.TryStepAgain();
            Assert.AreEqual(TrainingState.Demonstration, flow.State);
            Assert.IsFalse(flow.FirstTryAtStep);
            Assert.IsNotNull(flow.PreviousTry, "from the second try the last try shows beside the correct way");
            Assert.AreEqual(1, flow.PreviousTry.Attempt);
            Assert.AreEqual(2, flow.Trial);
            Assert.IsNotEmpty(flow.StepStartSentence);
            flow.Next();
            Assert.AreEqual(2, flow.Trial);
            flow.Next();
            Assert.AreEqual(2, flow.Tries.Count);
            Assert.AreEqual(2, flow.LastTry.Attempt);
            Assert.IsTrue(flow.LastStep);
            flow.NextStep();
            Assert.AreEqual(TrainingState.Menu, flow.State, "after the last step the session ends");
        }

        [Test]
        public void ShowSettingsCanBeReadWithoutATrainee()
        {
            Assert.IsNull(flow.Trainee);
            Assert.IsNotNull(flow.Cues);
            Assert.IsTrue(flow.Cues.guide);
        }
    }

    // The trainee's profile
    public class ProfileTests
    {
        string root;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "xre_profiles_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(root);
            TutorialStore.OverrideRoot = root;
            ProfileStore.OverrideRoot = Path.Combine(root, "Profiles");
        }

        [TearDown]
        public void TearDown()
        {
            ProfileStore.OverrideRoot = null;
            TutorialStore.OverrideRoot = null;
            try { Directory.Delete(root, true); } catch (Exception) { }
        }

        static StepTry Try(int step, int attempt, List<RecordedFrame> frames, DateTime at)
        {
            var t = new StepTry
            {
                Step = step, Attempt = attempt, Frames = frames, Stats = new TrialStats(), Started = at, Ended = at.AddSeconds(9),
                Live = true, Shown = new CueSettings { guide = attempt != 2 },
            };
            t.Comparison = StepCompare.Compare(frames, DemoBodySource.Cycle());
            t.Record = StepTry.RecordOf(t, "Squat and lift");
            return t;
        }

        [Test]
        public void ASessionIsWrittenAndReadBackWithItsTries()
        {
            var p = ProfileStore.Create("Robin");
            StringAssert.StartsWith(root, p.Folder, "never in 05_Data");
            Assert.IsTrue(File.Exists(Path.Combine(p.Folder, ProfileStore.ProfileFile)));
            var task = TutorialStore.BuiltIn();
            var when = new DateTime(2026, 11, 24, 15, 10, 5);
            var s = ProfileStore.NewSession(p.name, task, when);
            Assert.IsEmpty(s.Folder, "nothing is written before a try");
            var frames = DemoBodySource.Cycle();
            var first = Try(0, 1, frames, when);
            ProfileStore.SaveTry(p, s, first.Record, first.Frames, null);
            var second = Try(0, 2, frames.Take(120).ToList(), when.AddSeconds(30));
            ProfileStore.SaveTry(p, s, second.Record, second.Frames, null);
            s.ended = ProfileText.StampOf(when.AddMinutes(2));
            ProfileStore.SaveSession(s);
            Assert.AreEqual(Path.Combine(p.Folder, ProfileStore.SessionsFolder, "20261124_151005"), s.Folder);
            Assert.IsTrue(File.Exists(Path.Combine(s.Folder, "step_01_try_1.csv")));
            Assert.IsTrue(File.Exists(Path.Combine(s.Folder, "step_01_try_2.csv")));

            var sessions = ProfileStore.Sessions(ProfileStore.Find("robin"));
            Assert.AreEqual(1, sessions.Count);
            var back = sessions[0];
            Assert.AreEqual(TutorialStore.BuiltInId, back.taskId);
            Assert.AreEqual(task.title, back.taskTitle);
            Assert.AreEqual(when, back.StartedAt);
            Assert.AreEqual(ProfileText.StampOf(when.AddMinutes(2)), back.ended);
            Assert.AreEqual(2, back.tries.Count);
            var r = back.tries[0];
            Assert.AreEqual(0, r.step);
            Assert.AreEqual(1, r.attempt);
            Assert.AreEqual("step_01_try_1.csv", r.framesFile);
            Assert.AreEqual("2026-11-24 15:10:05", r.start);
            Assert.AreEqual("2026-11-24 15:10:14", r.end);
            Assert.IsTrue(r.shown.guide);
            Assert.IsFalse(back.tries[1].shown.guide, "the second try was made without the guide");
            Assert.AreEqual(first.Record.PeakBack, r.PeakBack, 1e-3f);
            Assert.Greater(r.muscles.Count, 0);
            Assert.Greater(r.back.caution, 0f);
            Assert.AreEqual(Mathf.Max(r.PeakBack, back.tries[1].PeakBack), back.PeakBack, 1e-3f);
            var loaded = ProfileStore.LoadFrames(back, r);
            Assert.AreEqual(frames.Count, loaded.Count, "the try's frames in the tutorials' format");
            Assert.AreEqual(frames[100].t, loaded[100].t, 1e-4f);
            Assert.Less((frames[100].Joints[KJ.HandLeft] - loaded[100].Joints[KJ.HandLeft]).magnitude, 1e-3f);
            Assert.IsNull(ProfileStore.LoadObjects(back, r), "a try without objects has none");
            Assert.AreEqual(1, ProfileStore.All().Single(o => o.name == "Robin").SessionCount);
        }

        [Test]
        public void EachTraineeKeepsTheirOwnShowSettings()
        {
            var a = ProfileStore.Create("Ana");
            var b = ProfileStore.Create("Ben");
            a.Cues.guide = false;
            a.Cues.headsUp = false;
            ProfileStore.Save(a);
            b.Cues.voiceGuide = false;
            b.Cues.coloursOnYou = false;
            ProfileStore.Save(b);
            var a2 = ProfileStore.Find("ana");
            var b2 = ProfileStore.Find("BEN");
            Assert.IsFalse(a2.Cues.guide);
            Assert.IsFalse(a2.Cues.headsUp);
            Assert.IsTrue(a2.Cues.voiceGuide);
            Assert.IsTrue(b2.Cues.guide);
            Assert.IsFalse(b2.Cues.voiceGuide);
            Assert.IsFalse(b2.Cues.coloursOnYou);
            Assert.IsTrue(b2.Cues.mirrorPanel && b2.Cues.posturePanel && b2.Cues.demonstrator && b2.Cues.you);
            var copy = a2.Cues.Copy();
            copy.guide = true;
            Assert.IsFalse(a2.Cues.guide, "a try's copy of what was shown is its own");
            Assert.IsFalse(copy.Same(a2.Cues));
            Assert.IsTrue(a2.Cues.Copy().Same(a2.Cues));
        }

        [Test]
        public void EarlierNamesAndSessionsStayReadable()
        {
            Directory.CreateDirectory(ProfileStore.Root);
            File.WriteAllText(Path.Combine(ProfileStore.Root, "profiles.json"), JsonUtility.ToJson(new Profiles { names = new List<string> { "Nn", "RObin", "Robin", "Casey" } }));
            ProfileStore.Create("Casey");
            var all = ProfileStore.All();
            Assert.AreEqual(3, all.Count, "each name once, whatever its capitals");
            Assert.IsTrue(all.Single(p => p.name == "Casey").OnDisk);
            Assert.IsFalse(all.Single(p => p.name == "Nn").OnDisk, "an earlier name has no folder until it trains");

            string dir = Path.Combine(TutorialStore.SessionsRoot, "20261019_011751_nn");
            Directory.CreateDirectory(dir);
            var rec = new SessionRecord { id = "20261019_011751_nn", learner = "Nn", tutorialId = TutorialStore.BuiltInId, tutorialTitle = "Box lift from the floor", date = "2026-10-19 01:17:51" };
            rec.trials.Add(new SessionTrial { index = 1, seconds = 9f, trackedSeconds = 8f, peakTrunk = 40f, peakKnee = 70f, framesFile = "trial_1.csv" });
            File.WriteAllText(Path.Combine(dir, "session.json"), JsonUtility.ToJson(rec));
            var sessions = ProfileStore.Sessions(ProfileStore.Find("nn"));
            Assert.AreEqual(1, sessions.Count);
            Assert.IsTrue(sessions[0].Earlier);
            Assert.AreEqual(40f, sessions[0].PeakBack, 1e-4f);
            Assert.AreEqual(new DateTime(2026, 10, 19, 1, 17, 51), sessions[0].StartedAt);

            var robin = ProfileStore.Create("robin");
            Assert.IsTrue(ProfileStore.SameName("RObin", robin.name));
            Assert.IsTrue(robin.OnDisk);
            Assert.AreEqual(3, ProfileStore.All().Count);
            Assert.IsFalse(ProfileStore.FolderName("A/B:C").IndexOfAny(Path.GetInvalidFileNameChars()) >= 0);
            Assert.AreEqual("Trainee", ProfileStore.FolderName("   "));
        }

        [Test]
        public void TheLastTraineeIsChosenByDefault()
        {
            var a = ProfileStore.Create("Ana");
            var b = ProfileStore.Create("Ben");
            ProfileStore.MarkTrained(a, DateTime.Now.AddDays(-2));
            ProfileStore.MarkTrained(b, DateTime.Now.AddHours(-1));
            Assert.AreEqual("Ben", ProfileStore.Last(ProfileStore.All()).name);
            ProfileStore.MarkTrained(a, DateTime.Now);
            Assert.AreEqual("Ana", ProfileStore.Last(ProfileStore.All()).name);
        }

        [Test]
        public void TheProfilePagesSayWhenAndHowMuch()
        {
            var now = new DateTime(2026, 11, 25, 10, 0, 0);
            Assert.AreEqual("Not trained yet", ProfileText.TraineeMeta(null, 0, now));
            Assert.AreEqual("Last trained today · 6 sessions", ProfileText.TraineeMeta(now.AddHours(-2), 6, now));
            Assert.AreEqual("Last trained yesterday · 1 session", ProfileText.TraineeMeta(now.AddDays(-1), 1, now));
            Assert.AreEqual("Last trained 3 days ago · 2 sessions", ProfileText.TraineeMeta(now.AddDays(-3), 2, now));
            Assert.AreEqual("Last trained 2 Nov", ProfileText.LastTrained(new DateTime(2026, 11, 2), now));
            Assert.AreEqual("24 Nov 15:10", ProfileText.SessionWhen(new DateTime(2026, 11, 24, 15, 10, 30)));
            Assert.AreEqual("Box lift · 3 tries", ProfileText.SessionMeta("Box lift", 3));
            Assert.AreEqual("Box lift · 1 try", ProfileText.SessionMeta("Box lift", 1));
            Assert.AreEqual("R", ProfileText.InitialOf("robin"));
            Assert.AreEqual("?", ProfileText.InitialOf(" "));
            Assert.AreEqual("Step 2 of 3", TrainerTablet.StepStartTitle(1, 3));
            Assert.AreEqual("Step 1 of 1", TrainerTablet.StepStartTitle(0, 1), "as on Teach, also for a task of one step");
            Assert.AreEqual("Step 2 done", TrainerTablet.StepEndTitle(1));
            Assert.AreEqual("Try 2", TrainerTablet.TryChip(2));
        }

        [Test]
        public void TheTrendPlacesEachSessionAndTheTwentyDegreeLine()
        {
            var l = TrendChart.Layout(new[] { 10f, 30f, 70f }, 856f, 136f);
            Assert.AreEqual(80f, l.Top, "a round number above the highest peak");
            Assert.AreEqual(3, l.Points.Count);
            Assert.AreEqual(TrendChart.Pad, l.Points[0].x, 1e-3f);
            Assert.AreEqual(856f - TrendChart.Pad, l.Points[2].x, 1e-3f);
            Assert.Greater(l.Points[0].y, l.LimitY, "10° is drawn under the 20° line");
            Assert.Less(l.Points[1].y, l.LimitY, "30° over it");
            Assert.Less(l.Points[2].y, l.Points[1].y);
            var one = TrendChart.Layout(new[] { 25f }, 856f, 136f);
            Assert.AreEqual(428f, one.Points[0].x, 1e-3f, "one session in the middle");
            Assert.AreEqual(70f, one.Top, "at least 60°");
        }
    }
}
