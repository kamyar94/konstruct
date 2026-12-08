using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace XRE.GroupProject.Tests
{
    // Nothing recorded in Teach is lost
    public class TeachDraftTests
    {
        string root;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "xre_teach_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(root);
            TutorialStore.OverrideRoot = root;
        }

        [TearDown]
        public void TearDown()
        {
            TutorialStore.OverrideRoot = null;
            try { Directory.Delete(root, true); } catch (Exception) { }
        }

        static List<RecordedFrame> Frames(int n)
        {
            var s = new BodySample();
            DemoBodySource.Pose(0f, s);
            var list = new List<RecordedFrame>();
            for (int i = 0; i < n; i++) list.Add(RecordedFrame.From(s, i / 30f));
            return list;
        }

        static TutorialDrafts.Draft Draft(string title = "")
        {
            var t = new Tutorial { title = title };
            t.steps.Add(new TutorialStep { title = "Step 1" });
            t.steps.Add(new TutorialStep { title = "Step 2" });
            TutorialDrafts.Write(t, new Dictionary<int, List<RecordedFrame>> { [0] = Frames(45) });
            return TutorialDrafts.Newest();
        }

        [Test]
        public void AnUntitledTutorialIsNamedFromItsTime()
        {
            Assert.AreEqual("Task 24 Nov 15:10", TutorialEditor.AutoTitle(new DateTime(2026, 11, 24, 15, 10, 0)));
            Assert.AreEqual("Task 3 Dec 09:05", TutorialEditor.AutoTitle(new DateTime(2026, 12, 3, 9, 5, 0)));
        }

        [Test]
        public void EveryRecordedStepIsKeptAsADraftAndOfferedAgain()
        {
            Assert.IsNull(TutorialDrafts.Newest(), "no draft yet");
            var d = Draft("Pick up");
            Assert.IsNotNull(d, "the draft is on disk");
            Assert.AreEqual("Pick up", d.Tutorial.title);
            Assert.AreEqual(1, d.RecordedSteps);
            Assert.AreEqual(45, d.Frames[0].Count, "with its frames");
            StringAssert.StartsWith(Path.Combine(root, "TutorialDrafts"), TutorialDrafts.Root, "beside Tutorials, not in the Learn list");
            Assert.AreEqual(1, TutorialStore.All().Count, "the Learn list holds only the built-in task");

            var go = new GameObject("Editor Test");
            try
            {
                var editor = go.AddComponent<TutorialEditor>();
                editor.New("");
                Assert.IsNotNull(editor.PendingDraft, "offered when Teach opens");
                editor.OpenDraft(editor.PendingDraft);
                Assert.IsTrue(editor.HasUnsavedRecordings);
                Assert.IsTrue(editor.HasFrames(0));
                Assert.IsNull(editor.PendingDraft);
                editor.New("");
                editor.DropPendingDraft();
                Assert.IsNull(TutorialDrafts.Newest(), "a draft the person chose not to open is gone");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void LeavingNeverDiscardsUnsavedRecordingsByItself()
        {
            var go = new GameObject("Editor Test");
            try
            {
                var editor = go.AddComponent<TutorialEditor>();
                editor.New("");
                editor.OpenDraft(Draft());
                int asked = 0;
                editor.LeaveAsked += () => asked++;
                Assert.IsFalse(editor.Close(), "asks first");
                Assert.IsFalse(editor.Close(), "and asks again: a second press does not discard");
                Assert.IsFalse(editor.Close());
                Assert.AreEqual(3, asked);
                Assert.IsTrue(editor.HasUnsavedRecordings, "the recordings are still there");
                Assert.IsNotNull(TutorialDrafts.Newest(), "and on disk");
                editor.Discard();
                Assert.IsTrue(editor.Close(), "only Discard lets it go");
                Assert.IsNull(TutorialDrafts.Newest(), "with its draft");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void ATutorialWithoutTitleOrAuthorIsSavedAnyway()
        {
            var go = new GameObject("Editor Test");
            try
            {
                var editor = go.AddComponent<TutorialEditor>();
                editor.New("");
                editor.OpenDraft(Draft());
                Assert.IsTrue(editor.Save(), "saved without a title or an author");
                StringAssert.StartsWith("Task ", editor.Current.title);
                Assert.AreEqual("Trainer", editor.Current.author);
                StringAssert.Contains("rename it any time", editor.Status);
                Assert.IsTrue(File.Exists(Path.Combine(TutorialStore.TutorialsRoot, editor.Current.id, "tutorial.json")));
                Assert.IsNull(TutorialDrafts.Newest(), "its draft goes once it is saved");
                Assert.AreEqual(2, TutorialStore.All().Count, "it is in the Learn list");
                Assert.IsTrue(editor.Close(), "and Teach closes without asking");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void ARefusalIsRaisedForTheTabletToShow()
        {
            var go = new GameObject("Editor Test");
            try
            {
                var editor = go.AddComponent<TutorialEditor>();
                editor.New("");
                string problem = null;
                editor.Problem += text => problem = text;
                Assert.IsFalse(editor.Save(), "nothing recorded: nothing to save");
                Assert.IsNotNull(problem, "raised, not only written in the status line");
                StringAssert.Contains("nothing to save", problem);
                Assert.IsTrue(editor.Close(), "nothing recorded: leaving asks nothing");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
