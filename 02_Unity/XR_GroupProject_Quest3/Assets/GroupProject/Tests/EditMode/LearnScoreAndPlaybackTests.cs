using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // Tests task score, playback timeline, Reset during a try and the task end page
    public class LearnScoreAndPlaybackTests
    {
        static BandSeconds Seconds(float safe, float caution, float high) => new BandSeconds { safe = safe, caution = caution, high = high };

        [Test]
        public void TheScoreIsTheShareInTheGreenRoundedToAWholePerCent()
        {
            Assert.AreEqual(83, TaskResult.ScoreOf(new[] { Seconds(8.25f, 1.75f, 0f) }), "82.5 rounds up");
            Assert.AreEqual(82, TaskResult.ScoreOf(new[] { Seconds(8.2f, 1.8f, 0f) }));
            Assert.AreEqual(80, TaskResult.ScoreOf(new[] { Seconds(3f, 1f, 0f), Seconds(5f, 0f, 1f) }), "8 of 10 seconds over two steps");
            Assert.AreEqual(100, TaskResult.ScoreOf(new[] { Seconds(2f, 0f, 0f) }));
            Assert.AreEqual(0, TaskResult.ScoreOf(new[] { Seconds(0f, 1f, 1f) }));
            Assert.AreEqual(-1, TaskResult.ScoreOf(new[] { Seconds(0f, 0f, 0f) }), "nothing seen: no score");
            Assert.AreEqual(-1, TaskResult.ScoreOf(new BandSeconds[0]));
        }

        [Test]
        public void TheBackAndKneesTogetherTakeTheWorseBandWhereBothAreSeen()
        {
            var t = new[] { 0f, 0.1f, 0.2f, 0.3f, 0.4f };
            var values = new float[AngleSeries.JointCount][];
            values[(int)CompareJoint.Back] = new[] { 10f, 10f, 30f, 10f, float.NaN };
            values[(int)CompareJoint.Knees] = new[] { 10f, 40f, 10f, 10f, 10f };
            var s = new AngleSeries(t, values);
            BandSeconds back = new BandSeconds(), knees = new BandSeconds(), both = new BandSeconds();
            TryAnalysis.Bands(s, back, knees, both);
            Assert.AreEqual(0.2f, back.safe, 1e-4f);
            Assert.AreEqual(0.1f, back.caution, 1e-4f);
            Assert.AreEqual(0.3f, knees.safe, 1e-4f);
            Assert.AreEqual(0.1f, knees.caution, 1e-4f);
            Assert.AreEqual(0.1f, both.safe, 1e-4f, "green only when the back and the knees both are");
            Assert.AreEqual(0.2f, both.caution, 1e-4f);
            Assert.AreEqual(0f, both.high, 1e-4f);
            Assert.AreEqual(33, TaskResult.ScoreOf(new[] { both }));
            values[(int)CompareJoint.Knees] = new[] { 10f, 70f, 70f, 70f, 70f };
            both = new BandSeconds();
            TryAnalysis.Bands(new AngleSeries(t, values), new BandSeconds(), new BandSeconds(), both);
            Assert.AreEqual(0.3f, both.high, 1e-4f);
        }

        [Test]
        public void ATriesRecordKeepsTheBackAndKneesTogether()
        {
            var frames = DemoBodySource.Cycle();
            var t = new StepTry { Step = 0, Attempt = 1, Frames = frames, Stats = new TrialStats(), Started = System.DateTime.Now, Ended = System.DateTime.Now };
            t.Comparison = StepCompare.Compare(frames, frames);
            var r = StepTry.RecordOf(t, "Squat and lift");
            float together = r.backAndKnees.safe + r.backAndKnees.caution + r.backAndKnees.high;
            Assert.Greater(together, 0.5f, "the reference lift sees the back and the knees");
            Assert.LessOrEqual(r.backAndKnees.safe, Mathf.Min(r.back.safe, r.knees.safe) + 0.011f, "green together is never more than either alone");
            var json = JsonUtility.ToJson(r);
            StringAssert.Contains("\"backAndKnees\"", json, "kept in the session's record");
        }

        static StepTry TryAt(int step, BandSeconds together)
        {
            var t = new StepTry { Step = step, Record = new TryRecord { step = step, backAndKnees = together } };
            return t;
        }

        [Test]
        public void TheScoreCountsOnlyEachStepsLastTry()
        {
            var task = new Tutorial { title = "Box lift from the floor." };
            task.steps.Add(new TutorialStep { title = "Squat and lift" });
            task.steps.Add(new TutorialStep { title = "Carry to the table" });
            var tries = new List<StepTry>
            {
                TryAt(0, Seconds(0f, 4f, 0f)),
                TryAt(1, Seconds(2f, 0f, 2f)),
                TryAt(0, Seconds(4f, 0f, 0f)),
            };
            var r = TaskResult.Of(task, tries);
            Assert.AreEqual(75, r.Score, "6 of 8 seconds");
            Assert.AreEqual(3, r.Tries);
            Assert.AreEqual(2, r.StepsTried);
            Assert.AreEqual(2, r.Steps.Count);
            Assert.AreEqual("Squat and lift", r.Steps[0].Title);
            Assert.AreEqual(2, r.Steps[0].Tries);
            Assert.AreSame(tries[2], r.Steps[0].Last);
            Assert.AreEqual(1, r.Steps[1].Tries);
            Assert.AreEqual("You have completed Box lift from the floor.", TaskResult.CompletedLine(task.title));
            Assert.AreEqual("2 of 2 steps · 3 tries", TaskResult.CountsLine(r.StepsTried, r.Steps.Count, r.Tries));
            Assert.AreEqual("1 of 1 step · 1 try", TaskResult.CountsLine(1, 1, 1));
            Assert.AreEqual("Your back and knees stayed in the green for 82% of the task.", TaskResult.ScoreSentence(82));
            Assert.AreEqual("82%", TaskResult.ScoreWords(82));
            Assert.AreEqual("–", TaskResult.ScoreWords(-1));
        }

        static AngleSeries Series(float[] back, float[] knees)
        {
            var t = new float[back.Length];
            for (int i = 0; i < t.Length; i++) t[i] = i * 0.1f;
            var v = new float[AngleSeries.JointCount][];
            v[(int)CompareJoint.Back] = back;
            v[(int)CompareJoint.Knees] = knees;
            return new AngleSeries(t, v);
        }

        static float[] Same(int n)
        {
            var a = new float[n];
            for (int i = 0; i < n; i++) a[i] = i;
            return a;
        }

        [Test]
        public void EachStepsRowNamesItsBiggestDifferenceOrHowCloseItStayed()
        {
            float[] knees = { 20f, 30f, 40f, 50f, 60f, 50f, 40f, 30f, 20f };
            var correct = Series(new[] { 10f, 15f, 20f, 30f, 39f, 30f, 20f, 15f, 10f }, knees);
            var far = StepCompare.Compare(Series(new[] { 10f, 20f, 30f, 40f, 50f, 40f, 30f, 20f, 10f }, knees), correct, Same(9));
            var (words, tone) = TaskResult.DifferenceOf(far);
            Assert.AreEqual("Back bend 50° (guide 39°)", words);
            Assert.AreEqual(UiTone.Caution, tone);
            var close = StepCompare.Compare(Series(new[] { 13f, 18f, 23f, 33f, 42f, 33f, 23f, 18f, 13f }, knees), correct, Same(9));
            (words, tone) = TaskResult.DifferenceOf(close);
            Assert.AreEqual("Back within 3° of the guide", words);
            Assert.AreEqual(UiTone.Safe, tone);
            Assert.AreEqual("Not tracked", TaskResult.DifferenceOf(null).words);
        }

        [Test]
        public void APointOnTheTrackIsATimeAndANearMarkCatchesIt()
        {
            Assert.AreEqual(1.2f, TimelineScrub.SecondsAt(380f, 760f, 2.4f), 1e-5f);
            Assert.AreEqual(0f, TimelineScrub.SecondsAt(-40f, 760f, 2.4f), "before the track: its start");
            Assert.AreEqual(2.4f, TimelineScrub.SecondsAt(900f, 760f, 2.4f), 1e-5f, "after it: its end");
            float within = TimelineScrub.SnapSeconds(760f, 2.4f);
            Assert.AreEqual(24f / 760f * 2.4f, within, 1e-6f, "a mark's own target, 48 wide, either side 24");
            var marks = new[] { 0.4f, 1.1f, 1.2f };
            Assert.AreEqual(1.1f, TimelineScrub.Snap(1.04f, marks, within), 1e-6f);
            Assert.AreEqual(1.2f, TimelineScrub.Snap(1.17f, marks, within), 1e-6f, "the nearest mark");
            Assert.AreEqual(0.8f, TimelineScrub.Snap(0.8f, marks, within), 1e-6f, "far from every mark it stays");
            Assert.AreEqual(0.8f, TimelineScrub.Snap(0.8f, null, within), 1e-6f);
        }

        [Test]
        public void ADragGoesAnywhereSnapsNearAMarkAndStaysPaused()
        {
            const float width = 760f, length = 2.4f;
            var marks = new List<float> { 1.1f };
            var scrub = new TimelineScrub();
            Assert.IsFalse(scrub.Dragging);
            Assert.AreEqual(0f, scrub.Move(190f, width, length), "a move without a press does nothing");

            var clock = new ReplayClock(length);
            double now = 100.0;
            clock.At(now);
            Assert.IsTrue(clock.Playing(now), "the step plays once as its page opens");
            clock.Seek(scrub.Begin(190f, width, length), false, now);
            Assert.IsTrue(scrub.Dragging);
            Assert.IsFalse(clock.Playing(now));
            Assert.AreEqual(0.6f, clock.At(now + 1.0), 1e-5f);
            clock.Seek(scrub.Move(600f, width, length), false, now);
            Assert.AreEqual(600f / 760f * 2.4f, clock.At(now + 0.2), 1e-5f, "anywhere on the track");
            clock.Seek(scrub.Move(1.12f / length * width, width, length), false, now);
            clock.Seek(scrub.End(marks, width, length), false, now);
            Assert.IsFalse(scrub.Dragging);
            Assert.AreEqual(1.1f, clock.At(now + 2.0), 1e-5f);
            Assert.IsFalse(clock.Playing(now + 2.0), "after a drag it stays paused");
            clock.Play(now + 2.0);
            Assert.IsTrue(clock.Playing(now + 2.0));
            Assert.AreEqual(1.6f, clock.At(now + 2.5), 1e-4f);
            clock.Pause(now + 2.5);
            Assert.AreEqual(1.6f, clock.At(now + 4.0), 1e-4f);
            scrub.Begin(100f, width, length);
            Assert.AreEqual(100f / 760f * 2.4f, scrub.End(marks, width, length), 1e-5f);
        }

        [Test]
        public void AtTheEndPlayStartsAgainFromTheBeginning()
        {
            Assert.AreEqual(0f, ReplayClock.PlayFrom(2.4f, 2.4f));
            Assert.AreEqual(0f, ReplayClock.PlayFrom(2.38f, 2.4f), "within the end's slack");
            Assert.AreEqual(1.2f, ReplayClock.PlayFrom(1.2f, 2.4f));
            var clock = new ReplayClock(2.4f);
            double now = 10.0;
            clock.At(now);
            Assert.AreEqual(2.4f, clock.At(now + 3.0), 1e-5f, "played to the end, it holds there");
            Assert.IsFalse(clock.Playing(now + 3.0));
            clock.Play(now + 3.0);
            Assert.AreEqual(0.5f, clock.At(now + 3.5), 1e-4f);
            clock.Seek(2.4f, false, now + 4.0);
            clock.Play(now + 4.0);
            Assert.AreEqual(0.25f, clock.At(now + 4.25), 1e-4f, "dragged to the end, Play starts from the beginning too");
        }
    }

    // Reset during a try and the task's end, on the flow with the built-in task
    public class LearnResetAndEndTests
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
        public void ResetDropsTheTryAndStartsTheStepAgain()
        {
            flow.StartLearn();
            flow.Next();
            Assert.AreEqual(TrainingState.Practice, flow.State);
            Assert.AreEqual(1, flow.Trial);
            Assert.IsFalse(flow.Restarting);
            Assert.AreEqual("", flow.RestartWord);
            flow.ResetTry();
            Assert.AreEqual(TrainingState.Practice, flow.State, "it stays on the try page, with no Start to wait for");
            Assert.IsTrue(flow.Restarting, "the start count runs");
            Assert.AreEqual("3", flow.RestartWord);
            Assert.AreEqual(0, flow.Tries.Count, "the try is not counted");
            Assert.AreEqual(0, flow.Results.Count);
            Assert.AreEqual(1, flow.Trial, "the next try keeps the same number");
            Assert.AreEqual(0f, flow.Current.Seconds);
            Assert.IsNull(flow.StepEnd);
            flow.BeginAgain();
            Assert.IsFalse(flow.Restarting);
            Assert.AreEqual(TrainingState.Practice, flow.State);
            Assert.AreEqual(1, flow.Trial);
            flow.BeginAgain();
            Assert.AreEqual(TrainingState.Practice, flow.State, "without a count, nothing begins again");
            flow.Next();
            Assert.AreEqual(TrainingState.Feedback, flow.State);
            Assert.AreEqual(1, flow.Tries.Count);
            Assert.AreEqual(1, flow.Tries[0].Attempt);
            Assert.AreEqual(1, flow.Results.Count);
            flow.ResetTry();
            Assert.AreEqual(TrainingState.Feedback, flow.State);
            flow.BackToMenu();
            flow.ResetTry();
            Assert.AreEqual(TrainingState.Menu, flow.State);
        }

        [Test]
        public void StopDuringTheCountGoesToTheStepsStart()
        {
            flow.StartLearn();
            flow.Next();
            flow.ResetTry();
            Assert.IsTrue(flow.Restarting);
            flow.Next();
            Assert.AreEqual(TrainingState.Demonstration, flow.State, "no try: the step's start, where Start begins one");
            Assert.IsFalse(flow.Restarting);
            Assert.AreEqual(0, flow.Tries.Count);
            flow.Next();
            Assert.AreEqual(TrainingState.Practice, flow.State);
            Assert.AreEqual(1, flow.Trial);
            flow.ResetTry();
            flow.BackToMenu();
            Assert.IsFalse(flow.Restarting);
        }

        [Test]
        public void TheLastStepsFinishOpensTheTasksEndWithItsScoreInTheSession()
        {
            TaskResult seen = null;
            int sessionScore = -2;
            flow.TaskCompleted += r =>
            {
                seen = r;
                sessionScore = flow.Session != null ? flow.Session.score : -3;
            };
            flow.StartLearn();
            flow.Next();
            flow.ResetTry();
            flow.BeginAgain();
            flow.Next();
            flow.TryStepAgain();
            flow.Next();
            flow.Next();
            Assert.IsTrue(flow.LastStep);
            Assert.IsNull(seen);
            flow.Next();
            Assert.IsNotNull(seen, "the task's end is raised");
            Assert.AreSame(seen, flow.Completed);
            Assert.AreEqual(2, seen.Tries, "the reset try is not among them");
            Assert.AreEqual(1, seen.StepsTried);
            Assert.AreEqual(seen.Score, sessionScore, "the score is in the session's record");
            Assert.AreEqual(TrainingState.Menu, flow.State, "and the session ends");
            Assert.AreEqual(TrainingMode.None, flow.Mode);
        }
    }
}
