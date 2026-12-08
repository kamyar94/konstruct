using NUnit.Framework;

namespace XRE.GroupProject.Tests
{
    // The demonstrator stays on the stage all through a Learn step
    public class DemonstratorShownTests
    {
        [Test]
        public void ShowsAllThroughALearnStep()
        {
            foreach (var s in new[] { TrainingState.Demonstration, TrainingState.Practice, TrainingState.Feedback })
                Assert.IsTrue(TrainingFlowManager.DemonstratorShown(TrainingMode.Learn, s, false), s.ToString());
        }

        [Test]
        public void StaysBesideTheTraineesOwnTry()
        {
            Assert.IsTrue(TrainingFlowManager.DemonstratorShown(TrainingMode.Learn, TrainingState.Practice, false), "the try");
        }

        [Test]
        public void AwayInTheMenuUnlessASavedSessionPlays()
        {
            Assert.IsFalse(TrainingFlowManager.DemonstratorShown(TrainingMode.None, TrainingState.Menu, false));
            Assert.IsTrue(TrainingFlowManager.DemonstratorShown(TrainingMode.None, TrainingState.Menu, true));
        }
    }
}
