using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using State = XRE.GroupProject.TrackingHub.PartState;

namespace XRE.GroupProject.Tests
{
    // The main menu's Services page and the layout check its window is held to
    public class ServicesAndLayoutTests
    {
        static readonly string[] Keys = { "bridge", "cameras", "skeletons", "devices", "objects", "speech", "steamvr", "kinesync" };

        static List<(string, State)> All(State s)
        {
            var list = new List<(string, State)>();
            foreach (var k in Keys) list.Add((k, s));
            return list;
        }

        [Test]
        public void AServiceLineDropsWholeSentencesBeforeItIsCut()
        {
            // Fits up to 70 letters
            bool Fits(string x) => x.Length <= 70;
            const string line = "The headset is not sending its position: the trainer is not running. Note: the Kinect moved since the cameras saw the board: calibrate again.";
            Assert.AreEqual("The headset is not sending its position: the trainer is not running.", MainMenu.ShortEnough(line, Fits),
                "the note's sentence goes, the first stays whole");
            Assert.AreEqual("A short line.", MainMenu.ShortEnough("A short line.", Fits));
            Assert.AreEqual("Kinect streaming, 30 frames a second.", MainMenu.ShortEnough("Kinect streaming, 30 frames a second, 2 people in view, the nearest followed at 2.1 m.", x => x.Length <= 40),
                "no sentence to drop: the last clauses go");
        }

        [Test]
        public void StartAllStartsInOrderOnlyWhatIsNotRunning()
        {
            var order = ServicePlan.StartOrder(All(State.Stopped));
            Assert.AreEqual(4, order.Count);
            CollectionAssert.AreEqual(new[] { "bridge", "steamvr" }, order[0], "SteamVR and the Kinect bridge first");
            CollectionAssert.AreEqual(new[] { "cameras" }, order[1], "then the camera service");
            CollectionAssert.AreEqual(new[] { "skeletons" }, order[2], "then the skeleton service");
            CollectionAssert.AreEqual(new[] { "devices", "objects", "speech", "kinesync" }, order[3], "then the rest");

            var some = All(State.Stopped);
            some[Array.IndexOf(Keys, "bridge")] = ("bridge", State.Running);
            some[Array.IndexOf(Keys, "steamvr")] = ("steamvr", State.Running);
            some[Array.IndexOf(Keys, "cameras")] = ("cameras", State.Starting);
            some[Array.IndexOf(Keys, "devices")] = ("devices", State.NotAnswering);
            some[Array.IndexOf(Keys, "speech")] = ("speech", State.Stopping);
            order = ServicePlan.StartOrder(some);
            Assert.AreEqual(2, order.Count);
            CollectionAssert.AreEqual(new[] { "skeletons" }, order[0]);
            CollectionAssert.AreEqual(new[] { "objects", "kinesync" }, order[1]);
            Assert.AreEqual(0, ServicePlan.StartOrder(All(State.Running)).Count, "nothing to start");
            Assert.AreEqual(0, ServicePlan.StartOrder(null).Count);

            Assert.Less(ServicePlan.Stage("steamvr"), ServicePlan.Stage("cameras"));
            Assert.Less(ServicePlan.Stage("cameras"), ServicePlan.Stage("skeletons"));
            Assert.Less(ServicePlan.Stage("skeletons"), ServicePlan.Stage("speech"));
            Assert.AreEqual(ServicePlan.StageNames.Length - 1, ServicePlan.Stage("something new"), "an unknown service goes with the rest");
            Assert.Greater(ServicePlan.StageWait(2), ServicePlan.StageWait(1), "the skeleton service on PEQCUFA is given the longest");
        }

        [Test]
        public void EachServiceSaysItsStateAndWhy()
        {
            var running = ServicePlan.Describe("cameras", State.Running, "http://127.0.0.1:8444/state", "", "1 camera sending");
            Assert.AreEqual(("Running", UiTone.Safe), (running.Word, running.Tone));
            Assert.AreEqual("1 camera sending.", running.Reason, "what the running service reports");
            Assert.IsTrue(running.CanStop);
            Assert.IsFalse(running.CanStart);
            Assert.AreEqual("Answering.", ServicePlan.Describe("bridge", State.Running, "http://127.0.0.1:18500/", "", "").Reason);
            Assert.AreEqual("Running on this laptop.", ServicePlan.Describe("steamvr", State.Running, "", "", "").Reason, "SteamVR is looked for, not asked");

            var starting = ServicePlan.Describe("skeletons", State.Starting, "http://127.0.0.1:8452/status", "", "");
            Assert.AreEqual(("Starting", UiTone.Caution), (starting.Word, starting.Tone));
            Assert.AreEqual("Loading, this can take up to a minute.", starting.Reason);
            Assert.IsFalse(starting.CanStart || starting.CanStop, "neither while it starts");

            var silent = ServicePlan.Describe("bridge", State.NotAnswering, "http://127.0.0.1:18500/", "", "");
            Assert.AreEqual(("Not answering", UiTone.High), (silent.Word, silent.Tone));
            Assert.AreEqual("Its window is open but it does not answer.", silent.Reason);
            Assert.IsTrue(silent.CanStop);
            Assert.IsFalse(silent.CanStart, "no second copy");

            var stopped = ServicePlan.Describe("skeletons", State.Stopped, "http://127.0.0.1:8452/status", "", "");
            Assert.AreEqual(("Stopped", UiTone.Resting), (stopped.Word, stopped.Tone));
            Assert.AreEqual("Start opens the tunnel to PEQCUFA and the headset reader too.", stopped.Reason);
            Assert.IsTrue(stopped.CanStart);
            Assert.IsFalse(stopped.CanStop);
            Assert.AreEqual("", ServicePlan.Describe("objects", State.Stopped, "http://127.0.0.1:8480/status", "", "").Reason);

            var missing = ServicePlan.Describe("cameras", State.Stopped, "http://127.0.0.1:8444/state", "Cannot start the camera service: D:/Caches/Python/xre-pose-quest3/Scripts/python.exe not found.", "");
            Assert.AreEqual(UiTone.High, missing.Tone, "a start that could not run");
            Assert.AreEqual("Cannot start the camera service: not found.", missing.Reason, "in plain words, without the path");

            var stopping = ServicePlan.Describe("speech", State.Stopping, "", "", "");
            Assert.AreEqual(("Stopping", ""), (stopping.Word, stopping.Reason));
            Assert.IsFalse(stopping.CanStart || stopping.CanStop);
            Assert.AreEqual("", ServicePlan.Address(""));
            Assert.AreEqual("127.0.0.1:8470", ServicePlan.Address("http://127.0.0.1:8470/api/config"));
        }

        [Test]
        public void TheSummaryNamesTheWorstFirst()
        {
            var six = new List<(string, State)>();
            foreach (var k in new[] { "bridge", "cameras", "skeletons", "devices", "objects", "speech" }) six.Add((k, State.Running));
            Assert.AreEqual("Everything is running.", ServicePlan.Sentence(six));
            Assert.AreEqual("6 of 6 running", ServicePlan.CountLine(six));
            six[4] = ("objects", State.Stopped);
            Assert.AreEqual("The object marker service is stopped.", ServicePlan.Sentence(six));
            Assert.AreEqual("5 of 6 running", ServicePlan.CountLine(six));
            six[5] = ("speech", State.NotAnswering);
            Assert.AreEqual("Kokoro speech is not answering. 1 stopped.", ServicePlan.Sentence(six), "the worst named, the rest counted");
            six[0] = ("bridge", State.Stopped);
            six[3] = ("devices", State.Stopped);
            Assert.AreEqual("Kokoro speech is not answering. 3 stopped.", ServicePlan.Sentence(six));
            six[2] = ("skeletons", State.Starting);
            Assert.AreEqual("Kokoro speech is not answering. 3 stopped, 1 starting.", ServicePlan.Sentence(six));
            six[5] = ("speech", State.Stopped);
            Assert.AreEqual("4 services are stopped. 1 starting.", ServicePlan.Sentence(six), "three or more of the worst are counted");
            Assert.AreEqual("1 of 6 running", ServicePlan.CountLine(six));
            CollectionAssert.AreEqual(new[] { "bridge", "devices" }, ServicePlan.RequiredStopped(six), "the ones the training cannot do without");
            Assert.AreEqual("No service is set up.", ServicePlan.Sentence(new List<(string, State)>()));
        }

        [Test]
        public void SteamVrAndKinesyncAreServicesAndKinesyncIsNotAFix()
        {
            TrackingSettings.FindRoot();
            var d = TrackingSettings.Load("Z:/no/such/tracking.json");
            var steamvr = d.Part("steamvr");
            Assert.IsNotNull(steamvr);
            Assert.AreEqual("", steamvr.check);
            StringAssert.EndsWith("vrstartup.exe", steamvr.exe);
            StringAssert.Contains("SteamVR\\bin", steamvr.match, "all of SteamVR's programs, by their folder");
            StringAssert.StartsWith("/c start \"SteamVR\" /min \"", TrackingHub.StartCommand(steamvr));
            var kinesync = d.Part("kinesync");
            Assert.IsNotNull(kinesync);
            Assert.AreEqual("http://127.0.0.1:8470/api/config", kinesync.check);
            Assert.AreEqual("kinesync.py", kinesync.args, "no browser opened by a start from the menu");
            Assert.IsFalse(ServicePlan.Counts("kinesync"));
            Assert.IsTrue(ServicePlan.Counts("steamvr"));
            Assert.IsTrue(ServicePlan.Counts("skeletons"));

            double now = DateTime.UtcNow.Ticks / 1e7;
            Assert.AreEqual(State.Running, new TrackingHub.PartStatus { Part = steamvr, ProcessFound = true }.State);
            Assert.AreEqual(State.Stopped, new TrackingHub.PartStatus { Part = steamvr }.State);
            Assert.AreEqual(State.Starting, new TrackingHub.PartStatus { Part = kinesync, ProcessFound = true, StartedAt = now - 10 }.State);
            Assert.AreEqual(State.NotAnswering, new TrackingHub.PartStatus { Part = kinesync, ProcessFound = true, StartedAt = now - 400 }.State);
            Assert.AreEqual(State.Running, new TrackingHub.PartStatus { Part = kinesync, Answering = true }.State);
            Assert.AreEqual(10.0, new TrackingHub.PartStatus { Part = kinesync, StartedAt = now - 10 }.SecondsSinceStart, 1.0);
            Assert.IsNaN(new TrackingHub.PartStatus { Part = kinesync }.SecondsSinceStart);
        }

        [Test]
        public void ServicesArePointedToWhereTheyAreStarted()
        {
            const string line = "The posture service is not answering. Start it on the Cameras and tracking page.";
            Assert.AreEqual(line, UiCopy.ServicesPlace(line, false), "the scenes without the main menu keep the tablet's page");
            Assert.AreEqual("The posture service is not answering. Start it under Status, Services in the main menu.", UiCopy.ServicesPlace(line, true));
            Assert.AreEqual("", UiCopy.ServicesPlace(null, true));
        }

        [Test]
        public void TwoFansOverlapOnlyWhereBothReach()
        {
            float Area(List<Vector2> p)
            {
                float a = 0f;
                for (int i = 0; i < p.Count; i++) a += p[i].x * p[(i + 1) % p.Count].y - p[(i + 1) % p.Count].x * p[i].y;
                return Mathf.Abs(a) / 2f;
            }
            var a1 = new List<Vector2> { new Vector2(0f, 0f), new Vector2(2f, 0f), new Vector2(2f, 2f), new Vector2(0f, 2f) };
            var b1 = new List<Vector2> { new Vector2(1f, 1f), new Vector2(1f, 3f), new Vector2(3f, 3f), new Vector2(3f, 1f) };
            Assert.AreEqual(1f, Area(MainMenu.ClipConvex(a1, b1)), 1e-4f, "either way round");
            var far = new List<Vector2> { new Vector2(5f, 5f), new Vector2(6f, 5f), new Vector2(6f, 6f) };
            Assert.Less(MainMenu.ClipConvex(a1, far).Count, 3, "apart: nothing in common");
        }

        [Test]
        public void ANumberStaysOnOneLineWithItsUnit()
        {
            const string nb = " ";
            Assert.AreEqual("Play area 2.8 by 1.8" + nb + "m.", NoBreakUnits.Apply("Play area 2.8 by 1.8 m."));
            Assert.AreEqual("within 0.4" + nb + "cm, 40" + nb + "ms behind, 10" + nb + "seconds", NoBreakUnits.Apply("within 0.4 cm, 40 ms behind, 10 seconds"));
            Assert.AreEqual("92 of 92" + nb + "points", NoBreakUnits.Apply("92 of 92 points"));
            Assert.AreEqual("2 stopped, 1 starting.", NoBreakUnits.Apply("2 stopped, 1 starting."), "a word that only starts like a unit");
            Assert.AreEqual("3 of 4 shown", NoBreakUnits.Apply("3 of 4 shown"));
        }

        [Test]
        public void TheBoardsIconPathsRead()
        {
            var curve = MenuIcons.Path("M30 60 C12 62 6 72 6 84");
            Assert.AreEqual(1, curve.Count);
            Assert.AreEqual(11, curve[0].Count);
            Assert.AreEqual(new Vector2(6f, 84f), curve[0][10]);
            var check = MenuIcons.Path("M8 12.5 L11 15 L16 9");
            CollectionAssert.AreEqual(new[] { new Vector2(8f, 12.5f), new Vector2(11f, 15f), new Vector2(16f, 9f) }, check[0]);
            var closed = MenuIcons.Path("M4 7 L12 3.5 L20 7 Z M12 10.5 V20.5 H14");
            Assert.AreEqual(2, closed.Count, "each M starts a run");
            Assert.AreEqual(new Vector2(4f, 7f), closed[0][closed[0].Count - 1], "Z goes back to the start");
            CollectionAssert.AreEqual(new[] { new Vector2(12f, 10.5f), new Vector2(12f, 20.5f), new Vector2(14f, 20.5f) }, closed[1]);
            foreach (var name in new[] { "status", "room", "cameras", "calibrate", "objects", "trainee", "headset", "figure", "speaker", "microphone", "wand", "grid" })
                Assert.IsTrue(MenuIcons.Has(name), name);
        }

        static RectTransform Box(Transform parent, string name, Vector2 topLeft, Vector2 size, bool draws = true)
        {
            var rt = UiKit.Rect(parent, name, topLeft, size);
            if (draws) rt.gameObject.AddComponent<Image>();
            return rt;
        }

        [Test]
        public void TheLayoutCheckFindsWhatReachesOutsideItsParent()
        {
            var root = new GameObject("Window", typeof(RectTransform)).GetComponent<RectTransform>();
            try
            {
                root.sizeDelta = new Vector2(400f, 300f);
                var card = Box(root, "Card", new Vector2(10f, 10f), new Vector2(200f, 100f));
                Box(card, "Inside", new Vector2(10f, 10f), new Vector2(100f, 24f));
                Box(card, "Chip", new Vector2(150f, 10f), new Vector2(80f, 24f));          // 30 past the card's right
                var hidden = Box(card, "Hidden", new Vector2(-50f, 0f), new Vector2(20f, 20f));
                hidden.gameObject.SetActive(false);
                var group = Box(card, "Group", new Vector2(0f, 60f), new Vector2(200f, 40f), false);
                Box(group, "Low", new Vector2(0f, 30f), new Vector2(50f, 20f));          // 10 below its group
                var scaled = Box(root, "Scaled", new Vector2(0f, 120f), new Vector2(400f, 200f));
                scaled.localScale = Vector3.one * 0.5f;                                    // 200 by 100 drawn
                Box(scaled, "In Scaled", new Vector2(390f, 0f), new Vector2(20f, 20f));    // 10 past, in the scaled units

                var found = UiBounds.Outside(root);
                Assert.AreEqual(3, found.Count, string.Join("\n", found));
                StringAssert.StartsWith("Card/Chip: 30 beyond Card", found[0]);
                StringAssert.StartsWith("Card/Group/Low: 10 beyond Group", found[1]);
                StringAssert.StartsWith("Scaled/In Scaled: 10 beyond Scaled", found[2]);
                Assert.AreEqual(2, UiBounds.Outside(root, 0.5f, new[] { group.transform }).Count, "nothing under a skipped part is looked at");
                Assert.AreEqual(0, UiBounds.Outside(root, 40f).Count, "within the tolerance");
                Assert.AreEqual(0f, UiBounds.Over(card, root));
            }
            finally { UnityEngine.Object.DestroyImmediate(root.gameObject); }
        }
    }
}
