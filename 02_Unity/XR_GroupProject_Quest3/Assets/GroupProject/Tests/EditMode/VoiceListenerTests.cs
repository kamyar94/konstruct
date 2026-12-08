using NUnit.Framework;

namespace XRE.GroupProject.Tests
{
    // Tests that the voice listener is rebuilt only for missing words and step-page words do not clash
    public class VoiceListenerTests
    {
        [Test]
        public void TheListenerIsBuiltAgainOnlyForAWordItLacks()
        {
            string[] home = { "teach", "learn", "recentre" }, trainees = { "back", "learn" };
            Assert.IsFalse(VoiceCommands.Covered(trainees, home), "Back is new: built once more");
            var both = VoiceCommands.Union(home, trainees, VoiceCommands.MaxWords);
            CollectionAssert.AreEqual(new[] { "teach", "learn", "recentre", "back" }, both, "each word once, the earlier ones kept");
            Assert.IsTrue(VoiceCommands.Covered(home, both), "back on Home: not built again");
            Assert.IsTrue(VoiceCommands.Covered(trainees, both));
            Assert.IsTrue(VoiceCommands.Covered(new string[0], null));
            var many = new string[VoiceCommands.MaxWords];
            for (int i = 0; i < many.Length; i++) many[i] = "word " + i;
            CollectionAssert.AreEqual(trainees, VoiceCommands.Union(many, trainees, VoiceCommands.MaxWords), "past the most kept: the page's own again");
        }

        [Test]
        public void ThePageWordsRivalsAreLeftOut()
        {
            string[] listener = { "teach", "learn", "start", "done", "back", "start recording", "menu", "stop", "reset", "stop recording", "keep going", "continue", "not yet" };
            string[] step = { "back", "done", "start", "start recording", "menu" };
            CollectionAssert.AreEquivalent(new[] { "stop", "stop recording" }, VoiceCommands.Rivals(step, listener));
            Assert.IsTrue(VoiceCommands.Covered(step, listener), "every word of the page is there…");
            Assert.Greater(VoiceCommands.Rivals(step, listener).Count, 0, "…but so are its rivals: built again");
            var forStep = VoiceCommands.Union(listener, step, VoiceCommands.MaxWords);
            CollectionAssert.DoesNotContain(forStep, "stop");
            CollectionAssert.DoesNotContain(forStep, VoiceCommands.StopRecording);
            CollectionAssert.Contains(forStep, "start");
            CollectionAssert.Contains(forStep, "teach", "the other pages' words stay");
            Assert.AreEqual(0, VoiceCommands.Rivals(step, forStep).Count, "back on the step page: not built again");

            string[] recording = { "stop", "reset", "stop recording", "keep going", "continue", "not yet" };
            var forRecording = VoiceCommands.Union(forStep, recording, VoiceCommands.MaxWords);
            CollectionAssert.DoesNotContain(forRecording, "start");
            CollectionAssert.DoesNotContain(forRecording, VoiceCommands.StartRecording);
            CollectionAssert.Contains(forRecording, "stop");

            Assert.IsTrue(VoiceCommands.Rival("start", "stop"));
            Assert.IsTrue(VoiceCommands.Rival("reset", "recentre"));
            Assert.IsFalse(VoiceCommands.Rival("start", "start"), "the same word is no rival");
            Assert.IsFalse(VoiceCommands.Rival("teach", "tasks"));
            Assert.IsFalse(VoiceCommands.Rival("back", "done"));
        }
    }
}
