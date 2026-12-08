using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using XRE.GroupProject.Quest3.EditorTools;

namespace XRE.GroupProject.Quest3.Tests
{
    // The unattended Play never stays stuck
    public class QuestAutoPlayTests
    {
        string folder;
        int refreshes;
        readonly List<(string scene, float seconds, string then, bool quit, float press)> started = new List<(string, float, string, bool, float)>();

        [SetUp]
        public void SetUp()
        {
            QuestAutoPlay.ResetForTests();
            refreshes = 0;
            started.Clear();
            QuestAutoPlay.SimulatedRefresh = () => refreshes++;
            QuestAutoPlay.SimulatedStart = (scene, seconds, then, quit, press) => started.Add((scene, seconds, then, quit, press));
            folder = Path.Combine(Path.GetTempPath(), "QuestAutoPlayTests_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
        }

        [TearDown]
        public void TearDown()
        {
            QuestAutoPlay.ResetForTests();
            try { Directory.Delete(folder, true); } catch (IOException) { }
        }

        string Request(params string[] lines)
        {
            string path = Path.Combine(folder, "QuestAutoPlay.request");
            File.WriteAllLines(path, lines);
            return path;
        }

        [Test]
        public void APlayStoppedWithThePlayButtonEndsTheRunAndTheNextRequestIsRead()
        {
            QuestAutoPlay.SetPhaseForTests(2, 0, quit: true);
            Assert.IsTrue(QuestAutoPlay.QuitsAfterTheRun);
            Assert.IsFalse(QuestAutoPlay.LooksForRequests, "while playing, requests wait");

            QuestAutoPlay.PlayModeChanged(PlayModeStateChange.EnteredEditMode);
            Assert.AreEqual(0, QuestAutoPlay.CurrentPhase, "stopped by hand: the run is over");
            Assert.IsFalse(QuestAutoPlay.QuitsAfterTheRun, "and nothing of it is left to quit the editor later");
            Assert.IsTrue(QuestAutoPlay.LooksForRequests);

            string path = Request("scene=Assets/GroupProject/Quest3/Scenes/ITE_Quest.unity", "seconds=1200", "quit=true", "press=15");
            Assert.IsFalse(QuestAutoPlay.ReadRequest(path), "the first look refreshes the project's files");
            Assert.AreEqual(1, refreshes);
            Assert.IsTrue(File.Exists(path), "and leaves the request for the next look");
            Assert.AreEqual(0, started.Count);

            Assert.IsTrue(QuestAutoPlay.ReadRequest(path), "the next look reads it");
            Assert.AreEqual(1, refreshes, "without refreshing again");
            Assert.IsFalse(File.Exists(path), "the request is used up");
            Assert.AreEqual(1, started.Count);
            Assert.AreEqual("Assets/GroupProject/Quest3/Scenes/ITE_Quest.unity", started[0].scene);
            Assert.AreEqual(1200f, started[0].seconds);
            Assert.IsTrue(started[0].quit);
            Assert.AreEqual(15f, started[0].press);
        }

        [Test]
        public void APlayStoppedWhileItWasStartingEndsTheRunToo()
        {
            QuestAutoPlay.SetPhaseForTests(1, 0);
            QuestAutoPlay.PlayModeChanged(PlayModeStateChange.EnteredEditMode);
            Assert.AreEqual(0, QuestAutoPlay.CurrentPhase);
            Assert.IsTrue(QuestAutoPlay.LooksForRequests);
        }

        [Test]
        public void APlayThatNeverStartsIsGivenUp()
        {
            QuestAutoPlay.SetPhaseForTests(1, 100);
            Assert.IsFalse(QuestAutoPlay.GiveUpIfNotStarted(true, 500), "still on its way into Play: waited for");
            Assert.IsFalse(QuestAutoPlay.GiveUpIfNotStarted(false, 130), "not yet a minute");
            Assert.AreEqual(1, QuestAutoPlay.CurrentPhase);
            Assert.IsTrue(QuestAutoPlay.GiveUpIfNotStarted(false, 161), "a minute on, not playing: given up");
            Assert.AreEqual(0, QuestAutoPlay.CurrentPhase);
            Assert.IsTrue(QuestAutoPlay.LooksForRequests, "the next request is read");
        }

        [Test]
        public void APlayGoingOnIsNeverGivenUp()
        {
            QuestAutoPlay.SetPhaseForTests(2, 0);
            Assert.IsFalse(QuestAutoPlay.GiveUpIfNotStarted(false, 5000), "only a Play that never began is given up");
            Assert.AreEqual(2, QuestAutoPlay.CurrentPhase);
        }

        [Test]
        public void NoRequestNoRun()
        {
            Assert.IsFalse(QuestAutoPlay.ReadRequest(Path.Combine(folder, "none.request")));
            Assert.AreEqual(0, refreshes);
            Assert.AreEqual(0, started.Count);
        }
    }
}
