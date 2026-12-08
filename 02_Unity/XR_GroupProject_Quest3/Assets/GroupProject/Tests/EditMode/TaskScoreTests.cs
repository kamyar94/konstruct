using System.Collections.Generic;
using NUnit.Framework;

namespace XRE.GroupProject.Tests
{
    // Tests that the score counts how much of the task was done and the box is asked about at start
    public class TaskScoreTests
    {
        static BandSeconds Safe(float seconds) => new BandSeconds { safe = seconds };

        static StepTry Try(int step, BandSeconds together, float reached) =>
            new StepTry { Step = step, Record = new TryRecord { step = step, backAndKnees = together, reached = reached } };

        [Test]
        public void ATryThatDidLittleOfTheStepScoresLittle()
        {
            var task = new Tutorial { title = "test 5" };
            task.steps.Add(new TutorialStep { title = "Step 1", seconds = 18.8f });
            var r = TaskResult.Of(task, new List<StepTry> { Try(0, Safe(2.51f), 0.1088f) });
            Assert.AreEqual(100, r.Green, "all of what was done was in the green");
            Assert.AreEqual(12, r.DonePercent, "0.109 of the step, counted whole at 0.9");
            Assert.AreEqual(12, r.Score, "not 100");
            Assert.AreEqual("You did 12% of the task. Your back and knees stayed in the green for 100% of that.",
                TaskResult.ScoreSentence(r.Score, r.DonePercent, r.Green));
            Assert.IsFalse(r.AllDone);
            Assert.AreEqual("End of the task", TaskResult.TitleOf(r.AllDone), "not Task complete");
            Assert.AreEqual("You reached the last step of test 5.", TaskResult.CompletedLine(task.title, r.AllDone));
            Assert.AreEqual("Score", TaskResult.HeadingOf(r.AllDone), "the ring counts how much was done");
            Assert.AreEqual("12% done", r.Steps[0].Difference, "the step's row says how far it got");
            Assert.AreEqual(UiTone.Resting, r.Steps[0].Tone, "in the muted tone");
            Assert.AreEqual(12, r.Steps[0].DonePercent);
        }

        [Test]
        public void AStepDoneInFullScoresItsGreenShareAsBefore()
        {
            var task = new Tutorial { title = "Test 3" };
            task.steps.Add(new TutorialStep { title = "Lift", seconds = 14.8f });
            var bands = new BandSeconds { safe = 6f, caution = 2f, high = 0f };
            var r = TaskResult.Of(task, new List<StepTry> { Try(0, bands, 0.91f) });
            Assert.AreEqual(100, r.DonePercent, "reached 0.91: the step was done");
            Assert.AreEqual(75, r.Score);
            Assert.AreEqual("Your back and knees stayed in the green for 75% of the task.", TaskResult.ScoreSentence(r.Score, r.DonePercent, r.Green));
            Assert.AreEqual(TaskResult.ScoreSentence(75), TaskResult.ScoreSentence(r.Score, r.DonePercent, r.Green), "the sentence as before");
            Assert.IsTrue(r.AllDone);
            Assert.AreEqual("Task complete", TaskResult.TitleOf(r.AllDone));
            Assert.AreEqual("You have completed Test 3.", TaskResult.CompletedLine(task.title, r.AllDone));
            Assert.AreEqual("Safe posture", TaskResult.HeadingOf(r.AllDone));
            Assert.AreNotEqual("100% done", r.Steps[0].Difference, "a finished step keeps its row");
            Assert.AreEqual(100, r.Steps[0].DonePercent);
        }

        [Test]
        public void TheEndPagesNumbersFollowTheSignedOffRules()
        {
            Assert.AreEqual(12, TaskResult.ScoreFrom(12, 100));
            Assert.AreEqual(59, TaskResult.ScoreFrom(79, 75), "59.25");
            Assert.AreEqual(1, TaskResult.ScoreFrom(1, 50), "0.5 rounds up");
            Assert.AreEqual(0, TaskResult.ScoreFrom(0, 100), "none done: 0%");
            Assert.AreEqual(-1, TaskResult.ScoreFrom(40, -1), "not seen: –");
            Assert.AreEqual(0, TaskResult.ScoreFrom(0, -1), "none done and not seen: 0% too");
            Assert.AreEqual("You did none of the task.", TaskResult.ScoreSentence(0, 0, 100));
            Assert.AreEqual("You did 40% of the task. Your back and knees were not seen during it.", TaskResult.ScoreSentence(-1, 40, -1));
            Assert.AreEqual("–", TaskResult.ScoreWords(-1));
            Assert.AreEqual("0%", TaskResult.ScoreWords(0));

            var task = new Tutorial { title = "Two steps" };
            task.steps.Add(new TutorialStep { title = "Lift", seconds = 10f });
            task.steps.Add(new TutorialStep { title = "Carry", seconds = 10f });
            var r = TaskResult.Of(task, new List<StepTry> { Try(0, Safe(8f), 0.95f), Try(1, Safe(8f), 0.8991f) });
            Assert.IsFalse(r.AllDone);
            Assert.AreEqual(99, r.DonePercent);
            Assert.AreEqual(99, r.Score);
            var none = TaskResult.Of(task, new List<StepTry> { Try(0, Safe(2f), 0f) });
            Assert.AreEqual(0, none.DonePercent);
            Assert.AreEqual(0, none.Score);
            Assert.AreEqual("You did none of the task.", TaskResult.ScoreSentence(none.Score, none.DonePercent, none.Green));
            Assert.AreEqual("0% done", none.Steps[0].Difference);
            Assert.AreEqual("Not tried", none.Steps[1].Difference, "a step not tried says so, as before");
            Assert.AreEqual(99, r.Steps[1].DonePercent, "0.8991 reached: 99%, rounded down");
            Assert.AreEqual("99% done", r.Steps[1].Difference);
        }

        [Test]
        public void HowMuchOfATaskWasDone()
        {
            Assert.AreEqual(1f, TaskResult.DoneOf(0.9f), 1e-6f);
            Assert.AreEqual(1f, TaskResult.DoneOf(1f), 1e-6f);
            Assert.AreEqual(0.5f, TaskResult.DoneOf(0.45f), 1e-6f);
            Assert.AreEqual(0f, TaskResult.DoneOf(0f), 1e-6f);
            Assert.AreEqual(1f, TaskResult.DoneOf(-1f), 1e-6f, "no guide to measure it by: whole, as before");
            Assert.AreEqual(0.625f, TaskResult.DoneOfTask(new[] { 1f, 0.5f }, new[] { 10f, 30f }), 1e-6f, "weighted by the steps' lengths");
            Assert.AreEqual(0.75f, TaskResult.DoneOfTask(new[] { 1f, 0.5f }, new[] { 10f, 0f }), 1e-6f, "a length not known: equal weights");
            Assert.AreEqual(0f, TaskResult.DoneOfTask(new float[0], new float[0]));

            var task = new Tutorial { title = "Two steps" };
            task.steps.Add(new TutorialStep { title = "Lift", seconds = 10f });
            task.steps.Add(new TutorialStep { title = "Carry", seconds = 10f });
            var r = TaskResult.Of(task, new List<StepTry> { Try(0, Safe(8f), 0.95f) });
            Assert.AreEqual(50, r.DonePercent);
            Assert.AreEqual(50, r.Score);
            Assert.AreEqual(0, TaskResult.Of(task, new List<StepTry>()).Score, "no tries: none done, 0%");
            Assert.AreEqual("Your back and knees were not seen during the task.", TaskResult.ScoreSentence(-1, 100, -1), "all done, not seen");
            Assert.AreEqual("You did none of the task.", TaskResult.ScoreSentence(0, 0, -1), "none done, not seen: 0% as well");
        }

        [Test]
        public void TheBoxIsAskedAboutAndAnsweredByVoice()
        {
            Assert.AreEqual("Large box is next to you. Add it to this step?", TrainerTablet.NearWords("Large box").Split('\n')[0]);
            StringAssert.Contains(TrainerTablet.SayAddItLine, TrainerTablet.NearWords("Large box"));
            StringAssert.Contains(TrainerTablet.SayAddItLine, TrainerTablet.OfferWords("Large box"));
            Assert.AreEqual("Say “add it”, or “no box”.", TrainerTablet.SayAddItLine);
            Assert.AreEqual("No box", TrainerTablet.NoBoxLabel);
            CollectionAssert.AreEqual(new[] { "no box", "record without", "without", "no" }, TrainerTablet.NoBoxWords);
            CollectionAssert.AreEqual(new[] { "add it", "add the box", "add", "yes" }, TrainerTablet.AddItWords);
            CollectionAssert.IsEmpty(new List<string>(TrainerTablet.AddItWords).FindAll(w => System.Array.IndexOf(TrainerTablet.NoBoxWords, w) >= 0),
                "no word answers both ways");
        }
    }
}
