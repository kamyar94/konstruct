using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace XRE.GroupProject.Tests
{
    // The trainer's spoken lines
    public class SpeechLinesTests
    {
        // Every line the trainer itself says during a lesson
        static IEnumerable<string> BuiltInLines()
        {
            var task = TutorialStore.BuiltIn();
            yield return task.description;
            foreach (var step in task.steps) yield return step.description;
            yield return TrainingFlowManager.TrialLine(2);
            foreach (var a in TrialStats.AdviceLines) yield return a;
            foreach (var c in PracticeCoach.Cues) yield return c;
        }

        [Test]
        public void EveryBuiltInLineSaysOneInstructionASentence()
        {
            foreach (var line in BuiltInLines())
                foreach (var sentence in SpeechLines.Split(line))
                {
                    Assert.AreEqual(1, SpeechLines.Instructions(sentence), "one instruction: " + sentence);
                    StringAssert.DoesNotContain(", and", sentence, sentence);
                }
        }

        [Test]
        public void NoFigureInAnAdviceOrAStepLine()
        {
            foreach (var line in BuiltInLines())
            {
                StringAssert.DoesNotContain("°", line, line);
                if (line.StartsWith("Try ")) continue;   // "Try 2." names the try
                Assert.IsFalse(Regex.IsMatch(line, @"\d"), "no figure: " + line);
            }
        }

        [Test]
        public void ALineIsSaidSentenceBySentenceAsWritten()
        {
            CollectionAssert.AreEqual(new[]
            {
                "Stand close to the box.", "Feet shoulder-width apart.", "Bend your knees.", "Keep your back straight.", "Grip the box with both hands.",
                "Hold it close to your body.", "Stand up by straightening your legs.",
            }, SpeechLines.Split(TutorialStore.BuiltIn().steps[0].description));
            // A teacher's words are never rewritten
            const string typed = "Stand close to the box, bend your knees, keep your back straight";
            CollectionAssert.AreEqual(new[] { typed }, SpeechLines.Split(typed), "as written, not even a full stop added");
            Assert.AreEqual(3, SpeechLines.Instructions(typed), "the test still sees the chain");
            CollectionAssert.AreEqual(new[] { "Good.", "Try again?" }, SpeechLines.Split("Good. Try again?"));
            Assert.IsEmpty(SpeechLines.Split("  "));
            Assert.AreEqual(1, SpeechLines.Instructions("Keep your back straight and your knees bent."));
            Assert.AreEqual(1, SpeechLines.Instructions("Lift with your legs, not your back."));
            Assert.AreEqual(2, SpeechLines.Instructions("Bend your knees and keep your back straight."));
        }

        [Test]
        public void TheNoBodyAdviceIsSaidOnceAtTheTrysEnd()
        {
            Assert.IsFalse(SpeechPolicy.IsNag(TrialStats.AdviceNoBody), "spoken, not held back as a nag");
            var p = new SpeechPolicy();
            Assert.IsTrue(p.Allow(TrialStats.AdviceNoBody, "Learn|0|0|1", 0f, false), "said at the try's end");
            Assert.IsFalse(p.Allow(TrialStats.AdviceNoBody, "Learn|0|0|1", 5f, false), "never repeated");
        }

        [Test]
        public void ThePausesAndTheSlowerVoices()
        {
            Assert.AreEqual(0.6f, SpeechLines.SentencePauseSeconds, 1e-6f, "between the sentences of one line");
            Assert.AreEqual(0.8f, SpeechLines.TitlePauseSeconds, 1e-6f, "after a step's title");
            Assert.AreEqual(0.8f, SpeechLines.LinePauseSeconds, 1e-6f, "at least between two lines");
            Assert.AreEqual(0.85f, new SpeechSettings().speed, 1e-6f, "Kokoro's speed by default");
            Assert.Less(Narrator.WindowsRate, 0, "the Windows voice slower than its own pace");
        }
    }
}
