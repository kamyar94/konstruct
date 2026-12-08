using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace XRE.GroupProject.Tests
{
    public class RefineTests
    {
        const string Take = "20261202_184402_refine_step01";
        string root;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "xre_refine_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(root);
            TutorialStore.OverrideRoot = root;
            MenuSettings.RefineOverride = true;
            RefineService.Http = null;
            RefineService.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            RefineService.Http = null;
            RefineService.Reset();
            MenuSettings.RefineOverride = null;
            TutorialStore.OverrideRoot = null;
            try { Directory.Delete(root, true); } catch (Exception) { }
        }

        static TutorialStep Step(string state, string choice = "", int place = 0, float progress = 0f, double started = 0, string take = Take) =>
            new TutorialStep { take = take, refine_state = state, refine_choice = choice, refine_place = place, refine_progress = progress, refine_started_unix = started };

        static List<RecordedFrame> Frames(int n)
        {
            var s = new BodySample();
            DemoBodySource.Pose(0f, s);
            var list = new List<RecordedFrame>();
            for (int i = 0; i < n; i++) list.Add(RecordedFrame.From(s, i / 30f));
            return list;
        }

        [Test]
        public void EachStateHasItsWordsAfterTheSeconds()
        {
            const double now = 1796254481.0;
            string Meta(TutorialStep s) => RefineService.MetaWords(s, true, now);
            Assert.AreEqual("", Meta(Step("")), "not refined: nothing added");
            Assert.AreEqual(" · Waiting, 2 ahead", Meta(Step("queued", place: 3)));
            Assert.AreEqual(" · Waiting, next", Meta(Step("queued", place: 1)), "nothing ahead");
            Assert.AreEqual(" · Refining 4%", Meta(Step("running", progress: 0.04f, started: now - 60)));
            Assert.AreEqual(" · Refining 40%, about 18 min left", Meta(Step("running", progress: 0.4f, started: now - 720)));
            Assert.AreEqual(" · Refining 40%", RefineService.RowWords(Step("running", progress: 0.4f, started: now - 720), true, now), "the row: no time left");
            Assert.AreEqual(" · Waiting, 2 ahead", RefineService.RowWords(Step("queued", place: 3), true, now));
            Assert.AreEqual(" · Refined: check it", Meta(Step("done")));
            Assert.AreEqual(" · Refined", Meta(Step("done", "used")));
            Assert.AreEqual("", Meta(Step("done", "kept")), "kept as recorded: nothing added");
            Assert.AreEqual(" · Refining failed", Meta(Step("failed")));
            Assert.AreEqual(" · Refining stopped", Meta(Step("cancelled")));
            Assert.AreEqual("", RefineService.MetaWords(Step(""), false, now), "a step not recorded says only that");

            Assert.AreEqual(UiKit.Accent, RefineService.MetaColour(RefineView.Refining));
            Assert.AreEqual(UiKit.Accent, RefineService.MetaColour(RefineView.Ready));
            Assert.AreEqual(UiKit.Safe, RefineService.MetaColour(RefineView.Used));
            Assert.AreEqual(UiKit.Caution, RefineService.MetaColour(RefineView.Failed));
            Assert.AreEqual(UiKit.Muted, RefineService.MetaColour(RefineView.Waiting));
            Assert.AreEqual(UiKit.Muted, RefineService.MetaColour(RefineView.Stopped));
            Assert.AreEqual(UiKit.Muted, RefineService.MetaColour(RefineView.NoVideos));

            string row = TrainerTablet.StepMetaText(Step("done", "used"), true, 12.34f, true, out var colour);
            Assert.AreEqual(12.3f.ToString("0.0") + " s · Refined", row);
            Assert.AreEqual(UiKit.Safe, colour, "the seconds stay in safe");
            Assert.AreEqual(12.3f.ToString("0.0") + " s", TrainerTablet.StepMetaText(Step("done"), true, 12.34f, false, out _), "ready to check: the tab says so, not the panel");
            Assert.AreEqual("Not recorded", TrainerTablet.StepMetaText(Step(""), false, 0f, false, out _));
        }

        [Test]
        public void TheTimeLeftShowsOnlyPastTenPercent()
        {
            const double now = 1796254481.0;
            Assert.AreEqual("", RefineService.TimeLeftWords(0.04f, now - 60, now));
            Assert.AreEqual("", RefineService.TimeLeftWords(0.10f, now - 60, now), "not at 10 % itself");
            Assert.AreEqual("about 18 min left", RefineService.TimeLeftWords(0.4f, now - 720, now));
            Assert.AreEqual("about 1 min left", RefineService.TimeLeftWords(0.9f, now - 60, now), "never less than a minute");
            Assert.AreEqual("", RefineService.TimeLeftWords(0.5f, 0, now), "not without its start");
            Assert.AreEqual("40%", RefineService.PercentWords(0.4f));
            Assert.AreEqual("29%", RefineService.PercentWords(0.29f));
            Assert.AreEqual("99%", RefineService.PercentWords(1f), "100% only once it is done");
            Assert.AreEqual("Fitting the body", RefineService.StageWords("fitting"));
            Assert.AreEqual("Lining up the cameras", RefineService.StageWords("lining_up"));
            Assert.AreEqual("Waiting for the lab computer", RefineService.StageWords("waiting_gpu"));
        }

        [Test]
        public void TheReportLineSaysHowMuchChanged()
        {
            Assert.AreEqual("Changes 92 % of the step: by 2.1 cm typically, up to 6.4 cm. Its head stays within 1.8 cm of the headset's.",
                RefineService.ReportWords(100, 92, 2.1f, 6.4f, 1.8f));
            Assert.AreEqual("Changes 92 % of the step: by 2.1 cm typically, up to 6.4 cm.", RefineService.ReportWords(100, 92, 2.1f, 6.4f, -1f),
                "without the headset, no head sentence");
            var s = new TutorialStep { refine_rows = 400, refine_replaced = 368, refine_median_cm = 2.1f, refine_p95_cm = 6.4f, refine_head_median_cm = 0.9f, refine_head_p95_cm = 1.8f };
            Assert.AreEqual("Changes 92 % of the step: by 2.1 cm typically, up to 6.4 cm. Its head stays within 1.8 cm of the headset's.", RefineService.ReportWords(s));
            Assert.AreEqual("Refining failed: the step's videos couldn't be fetched from the laptop.", RefineService.FailedWords("The step's videos couldn't be fetched from the laptop"));
            Assert.AreEqual("Refining failed: no such recording.", RefineService.FailedWords("No such recording."), "one full stop");
            Assert.AreEqual("Refining failed: RGB MoCap stopped.", RefineService.FailedWords("RGB MoCap stopped"), "a name in capitals stays");
            Assert.AreEqual("Step 2 is refined: check it in the headset.", RefineService.ReadyBarWords(2));
            Assert.AreEqual("Refining 3 steps.", RefineService.SendingWords(3));
            Assert.AreEqual("Refining 1 step.", RefineService.SendingWords(1));
        }

        [Test]
        public void TheStatusLineSaysWhyRefiningIsNotAvailable()
        {
            Assert.AreEqual("Refining is not available now: the lab computer does not answer.", RefineService.StatusWords(false, false, ""));
            Assert.AreEqual("Refining is not available now: RGB MoCap is not installed on this computer.",
                RefineService.StatusWords(true, false, "RGB MoCap is not installed on this computer."));
            Assert.AreEqual("", RefineService.StatusWords(true, true, "Ready."), "nothing while it can be used");

            int asked = 0;
            RefineService.Http = (method, path, body) =>
            {
                asked++;
                return path == "/status" ? "{\"available\": false, \"why\": \"RGB MoCap is not installed on this computer.\"}" : null;
            };
            var service = RefineService.Instance;
            service.Tick(0);
            Assert.AreEqual(1, asked);
            Assert.IsTrue(service.Answered);
            Assert.IsFalse(service.CanRefine, "grey while not available");
            Assert.AreEqual("Refining is not available now: RGB MoCap is not installed on this computer.", service.StatusLine);
            service.Tick(1);
            Assert.AreEqual(1, asked, "asked again only after 5 s");
            RefineService.Http = (method, path, body) => null;
            service.Tick(6);
            Assert.IsFalse(service.Answered);
            Assert.AreEqual("Refining is not available now: the lab computer does not answer.", service.StatusLine);
        }

        [Test]
        public void AStepWithoutVideosIsNotSent()
        {
            var noTake = Step("", take: "");
            Assert.AreEqual(RefineView.NoVideos, RefineService.ViewOf(noTake, true));
            Assert.AreEqual(" · No videos to refine", RefineService.MetaWords(noTake, true, 0));
            Assert.IsFalse(RefineService.CanSend(noTake, true));

            var posted = new List<string>();
            RefineService.Http = (method, path, body) =>
            {
                if (method == "POST") posted.Add(path);
                return path == "/status" ? "{\"available\": true, \"why\": \"\"}" : null;
            };
            var t = new Tutorial { title = "No videos" };
            t.steps.Add(new TutorialStep { title = "Step 1" });
            TutorialDrafts.Write(t, new Dictionary<int, List<RecordedFrame>> { [0] = Frames(30) });
            var go = new GameObject("Editor Test");
            try
            {
                var editor = go.AddComponent<TutorialEditor>();
                editor.New("");
                editor.OpenDraft(TutorialDrafts.Newest());
                var service = RefineService.Instance;
                service.Tick(0);
                Assert.IsFalse(service.Send(editor, 0));
                Assert.AreEqual(0, service.SendAll(editor));
                Assert.AreEqual(0, posted.Count, "nothing sent");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void NothingIsAskedWithoutTheLabComputerOrATestInItsPlace()
        {
            bool before = TrackingHub.AllowProcesses;
            try
            {
                TrackingHub.AllowProcesses = false;
                Assert.IsFalse(RefineService.Live);
                RefineService.Http = (m, p, b) => null;
                Assert.IsTrue(RefineService.Live, "a test answers in its place");
            }
            finally
            {
                TrackingHub.AllowProcesses = before;
            }
        }

        [Test]
        public void AStepIsSentWaitedForRefinedUsedAndPutBack()
        {
            var t = new Tutorial { title = "Refine round trip" };
            t.steps.Add(new TutorialStep { title = "Lift", take = Take, started_unix = 1796254481.25, kept_from_unix = 1796254482.5 });
            t.steps.Add(new TutorialStep { title = "Carry" });
            var recorded = Frames(60);
            TutorialDrafts.Write(t, new Dictionary<int, List<RecordedFrame>> { [0] = recorded });

            var moved = Frames(60);
            foreach (var f in moved)
                for (int k = 0; k < KJ.Count; k++) f.Joints[k].x += 0.1f;
            var lines = TutorialStore.FramesCsv(moved).Split('\n');
            int angle = Array.IndexOf(lines[0].Split(','), "trunk_flexion");
            Assert.Greater(angle, 0, "the angle columns");
            string refinedCsv = string.Join("\n", lines.Select((line, i) =>
            {
                if (i == 0 || line.Length == 0) return line;
                var c = line.Split(',');
                c[angle] = c[angle + 1] = c[angle + 2] = "999";
                return string.Join(",", c);
            }));

            string jobAnswer = "", posted = "";
            var asked = new List<string>();
            RefineService.Http = (method, path, body) =>
            {
                asked.Add(method + " " + path);
                if (path == "/status") return "{\"available\": true, \"why\": \"Ready.\"}";
                if (method == "POST" && path == "/jobs")
                {
                    posted = body;
                    return "{\"ok\": true, \"id\": \"j1\"}";
                }
                if (path == "/jobs/j1") return jobAnswer;
                if (path == "/jobs/j1/result") return refinedCsv;
                return "{\"ok\": true}";
            };

            var go = new GameObject("Editor Test");
            try
            {
                var editor = go.AddComponent<TutorialEditor>();
                editor.New("");
                editor.OpenDraft(TutorialDrafts.Newest());
                string id = editor.Current.id;
                var step = editor.Current.steps[0];
                var service = RefineService.Instance;
                service.Editor = editor;
                service.Tick(0);
                Assert.IsTrue(service.CanRefine);

                Assert.AreEqual(1, service.SendAll(editor), "only the recorded step with videos");
                var sent = MiniJson.Parse(posted) as Dictionary<string, object>;
                Assert.IsNotNull(sent, "the body is JSON");
                Assert.AreEqual(Take, sent["recording"]);
                StringAssert.StartsWith("t,", (string)sent["live_step_csv"]);
                Assert.AreEqual(1796254482.5, (double)sent["rows_start_unix"], 1e-3, "the kept span's start");
                Assert.AreEqual(id, sent["tutorial"]);
                Assert.AreEqual(1.0, (double)sent["step"]);
                Assert.AreEqual("j1", step.refine_job);
                Assert.AreEqual(1, service.JobsWaitedFor);

                jobAnswer = "{\"id\": \"j1\", \"state\": \"queued\", \"place\": 2, \"progress\": 0, \"stage_key\": \"waiting\"}";
                service.Tick(10);
                Assert.AreEqual(" · Waiting, 1 ahead", RefineService.MetaWords(step, true, CameraVideo.UnixNow));
                string started = DateTime.Now.AddMinutes(-12).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                jobAnswer = "{\"id\": \"j1\", \"state\": \"running\", \"progress\": 0.4, \"stage_key\": \"fitting\", \"times\": {\"started\": \"" + started + "\"}}";
                service.Tick(20);
                Assert.AreEqual(RefineView.Refining, RefineService.ViewOf(step, true));
                Assert.AreEqual(" · Refining 40%, about 18 min left", RefineService.MetaWords(step, true, CameraVideo.UnixNow));
                Assert.AreEqual("Fitting the body", RefineService.StageWords(step.refine_stage));
                var onDisk = JsonUtility.FromJson<Tutorial>(File.ReadAllText(Path.Combine(TutorialDrafts.Root, id, "tutorial.json")));
                Assert.AreEqual("running", onDisk.steps[0].refine_state, "kept with the tutorial");

                jobAnswer = "{\"id\": \"j1\", \"state\": \"done\", \"progress\": 1, \"report\": {\"rows\": 60, \"replaced\": 55, \"live_median_cm\": 2.1, " +
                            "\"live_p95_cm\": 6.4, \"head_median_cm\": 0.9, \"head_p95_cm\": 1.8}}";
                service.Tick(30);
                Assert.AreEqual(RefineView.Ready, RefineService.ViewOf(step, true));
                Assert.AreEqual(" · Refined: check it", RefineService.MetaWords(step, true, CameraVideo.UnixNow));
                Assert.AreEqual("Changes 92 % of the step: by 2.1 cm typically, up to 6.4 cm. Its head stays within 1.8 cm of the headset's.", RefineService.ReportWords(step));
                string result = RefineService.ResultPath(id, step);
                Assert.IsTrue(File.Exists(result));
                Assert.AreEqual(0, service.JobsWaitedFor, "no longer waited for");
                Assert.AreEqual("Step 1 is refined: check it in the headset.", MainMenu.PlacedLine);
                int asks = asked.Count;
                service.Tick(40);
                Assert.IsFalse(asked.Skip(asks).Any(a => a.Contains("/jobs/j1")), "a finished job is not asked again");

                Assert.IsTrue(editor.UseRefined(0, result));
                Assert.AreEqual(RefineView.Used, RefineService.ViewOf(step, true));
                Assert.AreEqual(" · Refined", RefineService.MetaWords(step, true, CameraVideo.UnixNow));
                string dir = Path.Combine(TutorialDrafts.Root, id);
                string stepCsv = Path.Combine(dir, "steps", "step_01.csv"), liveCsv = Path.Combine(dir, TutorialStore.LiveFile(0));
                Assert.IsTrue(File.Exists(liveCsv), "step_01_live.csv");
                var nowPlays = TutorialStore.ReadFrames(stepCsv);
                Assert.AreEqual(recorded[5].Joints[KJ.Head].x + 0.1f, nowPlays[5].Joints[KJ.Head].x, 1e-4f, "the refined motion");
                Assert.IsFalse(File.ReadLines(stepCsv).Skip(1).Any(l => l.Split(',')[angle] == "999"), "its angles computed again");
                Assert.AreEqual(recorded[5].Joints[KJ.Head].x, TutorialStore.ReadFrames(liveCsv)[5].Joints[KJ.Head].x, 1e-4f, "the recording beside it");
                Assert.AreEqual(recorded[5].Joints[KJ.Head].x, editor.RecordedFramesOf(0)[5].Joints[KJ.Head].x, 1e-4f);

                editor.New("");
                editor.OpenDraft(TutorialDrafts.Newest());
                step = editor.Current.steps[0];
                service.Editor = editor;
                Assert.IsTrue(editor.UsesRefined(0));
                Assert.AreEqual(RefineView.Used, RefineService.ViewOf(step, true));

                Assert.IsTrue(editor.UseRecorded(0));
                Assert.IsFalse(editor.UsesRefined(0));
                Assert.AreEqual(RefineView.Kept, RefineService.ViewOf(step, true));
                Assert.AreEqual("", RefineService.MetaWords(step, true, CameraVideo.UnixNow));
                Assert.IsFalse(File.Exists(liveCsv));
                Assert.AreEqual(recorded[5].Joints[KJ.Head].x, TutorialStore.ReadFrames(stepCsv)[5].Joints[KJ.Head].x, 1e-4f, "the recording again");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void StoppedOrRecordedAgainTheJobIsStopped()
        {
            var t = new Tutorial { title = "Stop" };
            t.steps.Add(new TutorialStep { title = "Lift", take = Take, started_unix = 1796254481.25 });
            TutorialDrafts.Write(t, new Dictionary<int, List<RecordedFrame>> { [0] = Frames(30) });
            int next = 0;
            var cancelled = new List<string>();
            string posted = "";
            RefineService.Http = (method, path, body) =>
            {
                if (path == "/status") return "{\"available\": true, \"why\": \"\"}";
                if (method == "POST" && path == "/jobs")
                {
                    posted = body;
                    return "{\"ok\": true, \"id\": \"j" + (++next) + "\"}";
                }
                if (method == "POST" && path.EndsWith("/cancel")) cancelled.Add(path);
                if (path.StartsWith("/jobs/j")) return "{\"state\": \"running\", \"progress\": 0.2, \"stage_key\": \"reading\"}";
                return "{\"ok\": true}";
            };
            var go = new GameObject("Editor Test");
            try
            {
                var editor = go.AddComponent<TutorialEditor>();
                editor.New("");
                editor.OpenDraft(TutorialDrafts.Newest());
                var step = editor.Current.steps[0];
                var service = RefineService.Instance;
                service.Editor = editor;
                service.Tick(0);
                StringAssert.Contains("\"rows_start_unix\":1796254481.25", RefineService.JobBody(step, "t,", "x", 0), "the take's start when nothing was cut");

                Assert.IsTrue(service.Send(editor, 0));
                service.Stop(editor, 0);
                CollectionAssert.Contains(cancelled, "/jobs/j1/cancel");
                Assert.AreEqual(RefineView.Stopped, RefineService.ViewOf(step, true));
                Assert.AreEqual(" · Refining stopped", RefineService.MetaWords(step, true, 0));
                Assert.IsTrue(RefineService.CanSend(step, true), "Refine this step sends it again");

                Assert.IsTrue(service.Send(editor, 0));
                Assert.AreEqual("j2", step.refine_job);
                step.started_unix += 60.0;
                step.ForgetRefine();
                TutorialDrafts.Write(editor.Current, new Dictionary<int, List<RecordedFrame>> { [0] = editor.FramesOf(0) });
                service.Tick(10);
                CollectionAssert.Contains(cancelled, "/jobs/j2/cancel");
                Assert.AreEqual(0, service.JobsWaitedFor);
                Assert.AreEqual(RefineView.None, RefineService.ViewOf(step, true));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    
        // refine from the main menu's tab

        // Two steps recorded under their takes, drafted
        static TutorialEditor TwoSteps(GameObject go, string stateOfSecond = "", string messageOfSecond = "")
        {
            var t = new Tutorial { title = "Two steps" };
            t.steps.Add(new TutorialStep { title = "Bend", take = Take, started_unix = 1796254481.25 });
            t.steps.Add(new TutorialStep { title = "Lift", take = Take + "b", started_unix = 1796254601.25, refine_state = stateOfSecond, refine_message = messageOfSecond });
            t.steps.Add(new TutorialStep { title = "Carry" });
            TutorialDrafts.Write(t, new Dictionary<int, List<RecordedFrame>> { [0] = Frames(30), [1] = Frames(30) });
            var editor = go.AddComponent<TutorialEditor>();
            editor.New("");
            editor.OpenDraft(TutorialDrafts.Newest());
            return editor;
        }

        static Func<string, string, string, string> LabComputer(List<string> asked, Dictionary<string, string> answers)
        {
            int next = 0;
            return (method, path, body) =>
            {
                asked.Add(method + " " + path);
                if (path == "/status") return "{\"available\": true, \"estimate\": {\"seconds_per_second\": [50, 110], \"fixed_seconds\": 300, \"measured\": false}}";
                if (method == "POST" && path == "/jobs") return "{\"ok\": true, \"id\": \"j" + (++next) + "\"}";
                if (path.EndsWith("/result")) return TutorialStore.FramesCsv(Frames(30));
                if (answers.TryGetValue(path, out var a)) return a;
                return path.EndsWith("/cancel") ? "{\"ok\": true, \"state\": \"cancelled\", \"tracking_paused\": false}" : "{\"ok\": true}";
            };
        }

        [Test]
        public void ARunSendsItsStepsAndEndsWhenAllHave()
        {
            var asked = new List<string>();
            var answers = new Dictionary<string, string>();
            RefineService.Http = LabComputer(asked, answers);
            RefineRun started = null, ended = null;
            void OnStart(RefineRun r) => started = r;
            void OnEnd(RefineRun r) => ended = r;
            RefineService.RunStarted += OnStart;
            RefineService.RunEnded += OnEnd;
            var go = new GameObject("Editor Test");
            try
            {
                var editor = TwoSteps(go);
                var service = RefineService.Instance;
                service.Editor = editor;
                service.Tick(0);
                Assert.IsTrue(service.CanRefine);
                Assert.AreEqual("About 30 min to 1 h on the lab computer.", service.EstimateWords(new[] { 30f }), "a 30 s step, from the estimate");
                asked.Clear();
                Assert.IsTrue(service.StartRun(editor, new[] { 0, 1, 2 }));
                Assert.IsFalse(asked.Exists(a => a.Contains("pause") || a.Contains("resume")), "the lab computer pauses tracking itself");
                Assert.AreEqual(2, asked.Count(a => a == "POST /jobs"), "the two recorded steps");
                Assert.IsTrue(service.Refining);
                Assert.AreSame(service.Run, started);
                Assert.AreEqual(2, service.Run.Total);
                Assert.IsFalse(service.StartRun(editor, new[] { 0 }), "one run at a time");

                service.Editor = null;
                answers["/jobs/j1"] = "{\"state\": \"running\", \"progress\": 0.5, \"stage_key\": \"fitting\", \"stages\": [\"reading\", \"lining_up\", \"fitting\", \"saving\"], \"tracking_paused\": true, \"minutes_left\": 18}";
                answers["/jobs/j2"] = "{\"state\": \"queued\", \"place\": 1, \"stage_key\": \"waiting\"}";
                service.Tick(10);
                var first = service.StateOf(service.Run, service.Run.Items[0]);
                Assert.AreEqual("running", first.refine_state);
                Assert.AreEqual(18f, first.refine_minutes_left, 1e-3f);
                Assert.IsTrue(service.Run.TrackingPaused);
                var stages = RefineService.Stages(first);
                CollectionAssert.AreEqual(new[] { "Reading the videos", "Lining up the cameras", "Fitting the body", "Saving the result" }, stages.Select(x => x.words).ToArray());
                Assert.AreEqual(RefineService.StageMark.Now, stages[2].mark);
                Assert.AreEqual("Waiting to start", RefineService.Stages(service.StateOf(service.Run, service.Run.Items[1]))[0].words);

                answers["/jobs/j1"] = "{\"state\": \"done\", \"report\": {\"rows\": 30, \"replaced\": 27, \"live_median_cm\": 2.1}}";
                answers["/jobs/j2"] = "{\"state\": \"failed\", \"message\": \"Not enough cameras saw the step\"}";
                service.Tick(20);
                Assert.IsFalse(service.Refining);
                Assert.IsTrue(service.Run.Ended);
                Assert.AreSame(service.Run, ended);
                Assert.AreEqual(1, service.Run.DoneCount);
                Assert.AreEqual(1, service.Run.FailedCount);
                Assert.AreEqual("“Lift”: not enough cameras saw the step. Its recording is unchanged.", RefineService.RunFailedLine("Lift", service.Run.Items[1].Message));
                var onDisk = JsonUtility.FromJson<Tutorial>(File.ReadAllText(Path.Combine(TutorialDrafts.Root, editor.Current.id, "tutorial.json")));
                Assert.AreEqual("done", onDisk.steps[0].refine_state);
                Assert.AreEqual("failed", onDisk.steps[1].refine_state);
                service.CloseRun();
                Assert.IsNull(service.Run);
            }
            finally
            {
                RefineService.RunStarted -= OnStart;
                RefineService.RunEnded -= OnEnd;
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ARunTakesStepsOfSeveralTutorialsInOrder()
        {
            var asked = new List<string>();
            var answers = new Dictionary<string, string>();
            RefineService.Http = LabComputer(asked, answers);
            var go = new GameObject("Editor Test");
            var go2 = new GameObject("Editor Test 2");
            try
            {
                var first = TwoSteps(go);
                var other = new Tutorial { title = "Push the trolley" };
                other.steps.Add(new TutorialStep { title = "Push", take = Take + "c", started_unix = 1796254901.25 });
                TutorialDrafts.Write(other, new Dictionary<int, List<RecordedFrame>> { [0] = Frames(30) });
                var second = go2.AddComponent<TutorialEditor>();
                second.New("");
                second.OpenDraft(TutorialDrafts.Newest());
                Assert.AreNotEqual(first.Current.id, second.Current.id);
                var service = RefineService.Instance;
                service.Editor = first;
                service.Tick(0);
                Assert.IsTrue(service.StartRun(first, new[] { 0, 1 }));
                Assert.IsTrue(service.StartRun(second, new[] { 0 }, true), "a further tutorial joins the run");
                Assert.AreEqual(3, service.Run.Total);
                Assert.AreEqual("Push the trolley", service.Run.Items[2].TutorialTitle);
                Assert.AreEqual(1, service.Run.Items[2].StepCount);
                Assert.AreEqual(3, asked.Count(a => a == "POST /jobs"));
                answers["/jobs/j1"] = "{\"state\": \"running\", \"progress\": 0.4, \"stage_key\": \"fitting\"}";
                service.Tick(10);
                Assert.AreEqual(0.4f, service.LiveStateOf(first.Current.id, Take, 1796254481.25).refine_progress, 1e-4f, "the row's progress (R3)");
                foreach (var j in new[] { "j1", "j2", "j3" }) answers["/jobs/" + j] = "{\"state\": \"done\", \"report\": {\"rows\": 30, \"replaced\": 27}}";
                service.Tick(20);
                Assert.IsTrue(service.Run.Ended);
                Assert.AreEqual(3, service.Run.DoneCount);
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(go2);
            }
        }

        [Test]
        public void TrackingNotPausedMeansItCannotStart()
        {
            var asked = new List<string>();
            var answers = new Dictionary<string, string> { ["/jobs/j1"] = "{\"state\": \"failed\", \"message\": \"Live tracking couldn't be paused\"}" };
            RefineService.Http = LabComputer(asked, answers);
            var go = new GameObject("Editor Test");
            try
            {
                var editor = TwoSteps(go);
                var service = RefineService.Instance;
                service.Editor = editor;
                service.Tick(0);
                Assert.IsTrue(service.StartRun(editor, new[] { 0 }));
                service.Tick(10);
                Assert.IsNull(service.Run, "no screen: it never started");
                Assert.AreEqual("Refining can't start: live tracking couldn't be paused.", service.StartLine);
                Assert.AreEqual(RefineView.None, RefineService.ViewOf(editor.Current.steps[0], true), "the step as it was");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void CancelStopsTheRunningStepAndPutsTheOthersBack()
        {
            var asked = new List<string>();
            var answers = new Dictionary<string, string>
            {
                ["/jobs/j1"] = "{\"state\": \"running\", \"progress\": 0.2, \"stage_key\": \"reading\", \"tracking_paused\": true}",
                ["/jobs/j2"] = "{\"state\": \"queued\", \"place\": 1}",
            };
            RefineService.Http = LabComputer(asked, answers);
            RefineRun cancelled = null;
            void OnCancel(RefineRun r) => cancelled = r;
            RefineService.RunCancelled += OnCancel;
            var go = new GameObject("Editor Test");
            try
            {
                var editor = TwoSteps(go, "failed", "No such recording.");
                var service = RefineService.Instance;
                service.Editor = editor;
                service.Tick(0);
                Assert.IsTrue(service.StartRun(editor, new[] { 0, 1 }));
                service.Tick(10);
                asked.Clear();
                service.CancelRun();
                CollectionAssert.Contains(asked, "POST /jobs/j1/cancel", "the running step stops (answered once tracking is back)");
                CollectionAssert.Contains(asked, "POST /jobs/j2/cancel", "the waiting one is taken back");
                Assert.IsNull(service.Run, "the screen closes");
                Assert.IsNotNull(cancelled);
                Assert.AreEqual(RefineView.Stopped, RefineService.ViewOf(editor.Current.steps[0], true), "Refining stopped");
                Assert.AreEqual(RefineView.Failed, RefineService.ViewOf(editor.Current.steps[1], true), "as it was before the press");
                Assert.AreEqual("No such recording.", editor.Current.steps[1].refine_message);
                Assert.AreEqual(RefineService.CancelledWords, MainMenu.PlacedLine);
            }
            finally
            {
                RefineService.RunCancelled -= OnCancel;
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void CancelWaitsUntilTheLabComputerSaysTrackingIsBackOn()
        {
            var asked = new List<string>();
            var answers = new Dictionary<string, string>
            {
                ["/jobs/j1"] = "{\"state\": \"running\", \"progress\": 0.25, \"stage_key\": \"fitting\", \"tracking_paused\": true}",
                ["/jobs/j1/cancel"] = "{\"ok\": true, \"state\": \"cancelled\", \"tracking_paused\": true}",
            };
            RefineService.Http = LabComputer(asked, answers);
            RefineRun cancelled = null;
            void OnCancel(RefineRun r) => cancelled = r;
            RefineService.RunCancelled += OnCancel;
            var go = new GameObject("Editor Test");
            try
            {
                var editor = TwoSteps(go);
                var service = RefineService.Instance;
                service.Editor = editor;
                service.Tick(0);
                Assert.IsTrue(service.StartRun(editor, new[] { 0 }));
                service.Tick(10);
                var run = service.Run;
                service.CancelRun();
                Assert.IsTrue(service.Refining, "the screen stays while tracking is still paused");
                Assert.IsTrue(run.Cancelling, "Resuming tracking…");
                Assert.IsNull(cancelled);
                Assert.AreEqual(0.25f, editor.Current.steps[0].refine_progress, 1e-4f, "the step as it was meanwhile");
                answers["/jobs/j1"] = "{\"state\": \"cancelled\", \"tracking_paused\": true}";
                asked.Clear();
                service.Tick(10.6);
                CollectionAssert.Contains(asked, "GET /jobs/j1");
                Assert.IsTrue(service.Refining);
                Assert.IsNull(cancelled);
                answers["/jobs/j1"] = "{\"state\": \"cancelled\", \"tracking_paused\": false, \"tracking\": \"resumed\"}";
                service.Tick(11.2);
                Assert.IsFalse(service.Refining);
                Assert.IsNull(service.Run, "the screen closes");
                Assert.AreSame(run, cancelled);
                Assert.AreEqual(RefineView.Stopped, RefineService.ViewOf(editor.Current.steps[0], true), "Refining stopped");
                Assert.AreEqual(RefineService.CancelledWords, MainMenu.PlacedLine);
            }
            finally
            {
                RefineService.RunCancelled -= OnCancel;
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void CancelClosesAfterTenSecondsWhenTrackingIsNeverSaidBackOn()
        {
            var asked = new List<string>();
            var answers = new Dictionary<string, string>
            {
                ["/jobs/j1"] = "{\"state\": \"running\", \"progress\": 0.25, \"stage_key\": \"fitting\", \"tracking_paused\": true}",
                ["/jobs/j1/cancel"] = "{\"ok\": true, \"state\": \"cancelled\", \"tracking_paused\": true}",
            };
            RefineService.Http = LabComputer(asked, answers);
            var go = new GameObject("Editor Test");
            try
            {
                var editor = TwoSteps(go);
                var service = RefineService.Instance;
                service.Editor = editor;
                service.Tick(0);
                Assert.IsTrue(service.StartRun(editor, new[] { 0 }));
                service.Tick(10);
                service.CancelRun();
                service.Tick(15);
                Assert.IsTrue(service.Refining, "still resuming 5 s on");
                service.Tick(20.1);
                Assert.IsFalse(service.Refining, "closed after 10 s");
                Assert.AreEqual(RefineView.Stopped, RefineService.ViewOf(editor.Current.steps[0], true));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ALabComputerThatStopsAnsweringCountsDownThenStops()
        {
            var asked = new List<string>();
            var answers = new Dictionary<string, string> { ["/jobs/j1"] = "{\"state\": \"running\", \"progress\": 0.3, \"stage_key\": \"fitting\", \"tracking_paused\": true}" };
            bool silent = false;
            var lab = LabComputer(asked, answers);
            RefineService.Http = (m, p, b) => silent ? null : lab(m, p, b);
            var go = new GameObject("Editor Test");
            try
            {
                var editor = TwoSteps(go);
                var service = RefineService.Instance;
                service.Editor = editor;
                service.Tick(0);
                Assert.IsTrue(service.StartRun(editor, new[] { 0 }));
                service.Tick(10);
                Assert.AreEqual("", service.NotAnsweringLine);
                silent = true;
                service.Tick(25);
                Assert.AreEqual("The lab computer isn't answering. Tracking comes back by itself in 25 s.", service.NotAnsweringLine, "counting down from 30");
                service.Tick(49);
                Assert.IsTrue(service.Refining, "its lease has a second left");
                service.Tick(51);
                Assert.IsFalse(service.Refining);
                Assert.IsTrue(service.Run.Ended);
                Assert.AreEqual("“Bend”: the lab computer stopped answering. Its recording is unchanged.", RefineService.RunFailedLine("Bend", service.Run.Items[0].Message));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TheRefiningScreenAndTheTabSayItPlainly()
        {
            Assert.AreEqual(RefineService.WorkingOutWords, RefineService.ScreenTimeLeft(-1), "until the lab computer says");
            Assert.AreEqual("about 18 min left", RefineService.ScreenTimeLeft(18));
            Assert.AreEqual("about a minute left", RefineService.ScreenTimeLeft(1.4), "under 2 min");
            Assert.AreEqual("about 1 h 10 min left", RefineService.ScreenTimeLeft(70), "past an hour");
            Assert.AreEqual("about 2 h left", RefineService.ScreenTimeLeft(120));
            const double now = 1796254481.0;
            Assert.AreEqual($"Started {RefineService.Clock(now - 720)} · done about {RefineService.Clock(now + 1080)}", RefineService.StartedDoneWords(now - 720, 18, now));
            Assert.AreEqual($"Started {RefineService.Clock(now - 720)}", RefineService.StartedDoneWords(now - 720, -1, now));
            Assert.AreEqual("Finding the person in each video", RefineService.StageWords("masks", ""));
            Assert.AreEqual("Smoothing the motion", RefineService.StageWords("smoothing", "smoothing the motion"), "an unknown key: the lab computer's words");
            Assert.AreEqual("Refining can't start: live tracking couldn't be paused.", RefineService.CantStartWords("Live tracking couldn't be paused"));
            Assert.AreEqual("About 1 h to 2 h on the lab computer.", RefineService.EstimateWords(new[] { 30f, 30f }, 300, 50, 110));
            Assert.AreEqual("", RefineService.EstimateWords(new[] { 30f }, 300, -1, -1), "no estimate, no line");
            Assert.AreEqual("About 10 to 20 min on the lab computer.", RefineService.EstimateWords(new[] { 9f }, 300, 50, 110), "one min under an hour (R5)");
            Assert.AreEqual("About 50 min to 1 h 30 min on the lab computer.", RefineService.EstimateWords(new[] { 60f }, 300, 45, 85), "across the hour");

            Assert.AreEqual(("Recorded", UiTone.Resting, true, false), MainMenu.RowState(new TutorialStep { take = Take, frames = 90 }, out _));
            Assert.AreEqual(("No videos", UiTone.Resting, false, false), MainMenu.RowState(new TutorialStep { frames = 90 }, out _));
            Assert.AreEqual(("", UiTone.Resting, false, false), MainMenu.RowState(new TutorialStep(), out _), "not recorded");
            Assert.AreEqual(("Ready to check", UiTone.Accent, false, true), MainMenu.RowState(new TutorialStep { take = Take, frames = 90, refine_state = "done" }, out _));
            Assert.AreEqual(("Refined", UiTone.Safe, false, true), MainMenu.RowState(new TutorialStep { take = Take, frames = 90, refine_state = "done", refine_choice = "used" }, out _));
            Assert.AreEqual(("Failed", UiTone.Caution, true, false), MainMenu.RowState(new TutorialStep { take = Take, frames = 90, refine_state = "failed" }, out _));
            Assert.AreEqual(("Stopped", UiTone.Resting, true, false), MainMenu.RowState(new TutorialStep { take = Take, frames = 90, refine_state = "cancelled" }, out _));
            Assert.AreEqual(("Refined, not used", UiTone.Resting, false, true), MainMenu.RowState(new TutorialStep { take = Take, frames = 90, refine_state = "done", refine_choice = "kept" }, out _),
                "kept as recorded: not like a plain row (R1)");
            Assert.AreEqual("Refining 40%", MainMenu.RowState(new TutorialStep { take = Take, refine_state = "running", refine_progress = 0.4f }, true, out _).word,
                "a run's live copy of a step: recorded as the saved step says");
            var refining = MainMenu.RowState(new TutorialStep { take = Take, frames = 90, refine_state = "running", refine_progress = 0.4f }, out float p);
            Assert.AreEqual("Refining 40%", refining.word);
            Assert.AreEqual(0.4f, p, 1e-4f);
            var today = new DateTime(2026, 12, 2, 22, 0, 0);
            Assert.AreEqual("taught today 21:10", MainMenu.TaughtWords("2026-12-02 21:10:05", today));
            Assert.AreEqual("taught 1 Dec", MainMenu.TaughtWords("2026-12-01 18:00:00", today));
            var tu = new Tutorial { title = "Lift", created = "2026-12-02 21:10:05" };
            tu.steps.Add(new TutorialStep { take = Take, frames = 90, refine_state = "done", refine_choice = "used" });
            tu.steps.Add(new TutorialStep { take = Take, frames = 90, refine_state = "done" });
            tu.steps.Add(new TutorialStep());
            Assert.AreEqual("3 steps · 1 refined · 1 to check · taught today 21:10", MainMenu.TutorialLine(tu, today));
            Assert.AreEqual("Built-in · 1 step · no videos to refine", MainMenu.TutorialLine(TutorialStore.BuiltIn(), today));
        }
}
}
