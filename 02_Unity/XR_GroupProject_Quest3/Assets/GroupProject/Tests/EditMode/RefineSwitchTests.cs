using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace XRE.GroupProject.Tests
{
    public class RefineSwitchTests
    {
        const string Take = "20261206_101500_switch_step01";
        string root;
        List<string> asked;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "xre_refine_switch_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(root);
            TutorialStore.OverrideRoot = root;
            MenuSettings.OverridePath = Path.Combine(root, "main_menu.json");
            MenuSettings.RefineOverride = null;
            MenuSettings.Reload();
            asked = new List<string>();
            RefineService.Reset();
            RefineService.Http = (method, path, body) =>
            {
                asked.Add(method + " " + path);
                if (path == "/status") return "{\"available\": true, \"why\": \"\"}";
                if (method == "POST" && path == "/jobs") return "{\"ok\": true, \"id\": \"j1\"}";
                if (path == "/jobs/j1") return "{\"id\": \"j1\", \"state\": \"queued\", \"place\": 1}";
                return "{\"ok\": true}";
            };
        }

        [TearDown]
        public void TearDown()
        {
            RefineService.Http = null;
            RefineService.Reset();
            MenuSettings.RefineOverride = null;
            MenuSettings.OverridePath = null;
            MenuSettings.Reload();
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

        // A drafted tutorial with its first step recorded under its take, open in an editor
        static TutorialEditor Recorded(GameObject go)
        {
            var t = new Tutorial { title = "Switch" };
            t.steps.Add(new TutorialStep { title = "Lift", take = Take, started_unix = 1796254481.25 });
            t.steps.Add(new TutorialStep { title = "Carry" });
            TutorialDrafts.Write(t, new Dictionary<int, List<RecordedFrame>> { [0] = Frames(30) });
            var editor = go.AddComponent<TutorialEditor>();
            editor.New("");
            editor.OpenDraft(TutorialDrafts.Newest());
            return editor;
        }

        [Test]
        public void RefineIsOffByDefault()
        {
            Assert.IsFalse(new MenuSettings().refine);
            Assert.IsFalse(MenuSettings.RefineOn, "no settings file: off");
            File.WriteAllText(MenuSettings.OverridePath, "{\n    \"laptop_view\": \"both\",\n    \"real_move_cm\": 9,\n    \"spoken_go\": true\n}");
            MenuSettings.Reload();
            Assert.IsFalse(MenuSettings.RefineOn, "a file without it: off");
            Assert.AreEqual("both", MenuSettings.Current.laptop_view);
            Assert.AreEqual(9, MenuSettings.Current.real_move_cm);
            Assert.IsFalse(RefineService.On);
            Assert.IsFalse(RefineService.Live, "nothing may be asked, even with a test in the lab computer's place");
        }

        [Test]
        public void WhileOffNothingIsAskedOrSent()
        {
            string jobs = Path.Combine(root, "Refine", "jobs.json");
            Directory.CreateDirectory(Path.GetDirectoryName(jobs));
            File.WriteAllText(jobs, "{\"jobs\": [{\"id\": \"j7\", \"tutorial\": \"t\", \"take\": \"x\", \"recorded_unix\": 1796254481.25, \"started_unix\": 0}]}");
            var go = new GameObject("Editor Test");
            try
            {
                var editor = Recorded(go);
                var service = RefineService.Instance;
                service.Editor = editor;
                for (int i = 0; i < 30; i++) service.Tick(1e6 + i * RefineService.PollSeconds);
                Assert.IsFalse(service.CanRefine);
                Assert.IsFalse(service.Send(editor, 0), "no step sent");
                Assert.AreEqual(0, service.SendAll(editor));
                Assert.IsFalse(service.StartRun(editor, new[] { 0 }), "no run");
                Assert.IsFalse(service.Refining);
                service.Stop(editor, 0);
                CollectionAssert.IsEmpty(asked, "not /status, not the job waited for, not a cancel");
                Assert.IsFalse(File.Exists(MenuSettings.OverridePath), "nothing written to the settings");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void OnItIsKeptAndRefineWorksAsBefore()
        {
            var go = new GameObject("Editor Test");
            try
            {
                var editor = Recorded(go);
                var service = RefineService.Instance;
                service.Editor = editor;

                MenuSettings.SetRefine(true);
                StringAssert.Contains("\"refine\": true", File.ReadAllText(MenuSettings.OverridePath));
                MenuSettings.Reload();
                Assert.IsTrue(MenuSettings.RefineOn);
                Assert.IsTrue(RefineService.Live);
                service.Tick(0);
                CollectionAssert.Contains(asked, "GET /status");
                Assert.IsTrue(service.CanRefine);
                Assert.IsTrue(service.Send(editor, 0), "the recorded step is sent");
                CollectionAssert.Contains(asked, "POST /jobs");
                service.Tick(RefineService.PollSeconds);
                CollectionAssert.Contains(asked, "GET /jobs/j1", "its job is waited for");
                Assert.AreEqual(RefineView.Waiting, RefineService.ViewOf(editor.Current.steps[0], true));

                MenuSettings.SetRefine(false);
                StringAssert.Contains("\"refine\": false", File.ReadAllText(MenuSettings.OverridePath));
                int before = asked.Count;
                for (int i = 2; i < 20; i++) service.Tick(i * RefineService.PollSeconds);
                Assert.AreEqual(before, asked.Count, "nothing asked while off");
                Assert.IsFalse(service.CanRefine);
                Assert.AreEqual(1, service.JobsWaitedFor);

                MenuSettings.SetRefine(true);
                service.Tick(30 * RefineService.PollSeconds);
                Assert.Greater(asked.Count, before);
                Assert.IsTrue(asked.GetRange(before, asked.Count - before).Contains("GET /status"));
                Assert.IsTrue(asked.GetRange(before, asked.Count - before).Contains("GET /jobs/j1"));
                Assert.IsTrue(service.CanRefine);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
