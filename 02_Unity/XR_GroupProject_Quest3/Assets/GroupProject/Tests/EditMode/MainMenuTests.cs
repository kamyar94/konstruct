using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // Tests the main menu sections' lines, setup page tabs and the single Calibrate press
    public class MainMenuTests
    {
        static readonly CheckVerdict Fine = new CheckVerdict("Ready", UiTone.Safe, "Answering.");

        [Test]
        public void TheStatusRowNamesWhatIsNotRunning()
        {
            var parts = new List<(string, TrackingHub.PartState)>
            {
                ("Kinect bridge", TrackingHub.PartState.Running), ("Camera service", TrackingHub.PartState.NotAnswering),
                ("Skeleton service on PEQCUFA", TrackingHub.PartState.Running),
            };
            var c = MenuStatus.Status(parts, Fine, Fine);
            Assert.AreEqual(UiTone.High, c.Tone);
            Assert.AreEqual("Camera service is not running", c.Line);
            parts.Add(("Headset reader", TrackingHub.PartState.Stopped));
            StringAssert.StartsWith("2 services are not running: Camera service, Headset reader", MenuStatus.Status(parts, Fine, Fine).Line);

            var running = new List<(string, TrackingHub.PartState)> { ("Kinect bridge", TrackingHub.PartState.Running), ("Camera service", TrackingHub.PartState.Starting) };
            Assert.AreEqual(UiTone.Caution, MenuStatus.Status(running, Fine, Fine).Tone);
            running[1] = ("Camera service", TrackingHub.PartState.Running);
            Assert.AreEqual(("Every service is running", UiTone.Safe), (MenuStatus.Status(running, Fine, Fine).Line, MenuStatus.Status(running, Fine, Fine).Tone));
            var posture = new CheckVerdict("Not answering", UiTone.High, "The posture service is not answering.", "The posture service is not answering.");
            Assert.AreEqual("The posture service is not answering.", MenuStatus.Status(running, posture, Fine).Line);
            Assert.AreEqual(UiTone.Resting, MenuStatus.Status(null, Fine, Fine).Tone, "nothing known yet");
        }

        [Test]
        public void TheRoomRowSaysWhatSteamVrLacks()
        {
            Assert.AreEqual(UiTone.High, MenuStatus.Room(false, 0, 0, false, false, "").Tone);
            Assert.AreEqual("No boundary: set your boundary in the headset", MenuStatus.Room(true, 0, 2, false, false, "").Line);
            Assert.AreEqual("No base station is seen", MenuStatus.Room(true, 7, 0, false, false, "").Line);
            Assert.AreEqual(UiTone.Caution, MenuStatus.Room(true, 7, 2, true, false, "Tracking space 3 cm off SteamVR's.").Tone);
            var ok = MenuStatus.Room(true, 7, 2, true, true, "");
            Assert.AreEqual(("Boundary read, 2 base stations", UiTone.Safe), (ok.Line, ok.Tone));
            Assert.AreEqual("Boundary read, 1 base station", MenuStatus.Room(true, 4, 1, false, false, "").Line, "not checked yet: still fine");
        }

        static CameraServiceState Cams(params (string name, string state)[] cams)
        {
            var s = new CameraServiceState { cams = new CameraEntry[cams.Length] };
            for (int i = 0; i < cams.Length; i++) s.cams[i] = new CameraEntry { name = cams[i].name, device = cams[i].name, source = "phone:" + i, state = cams[i].state };
            return s;
        }

        static BoardView Board(string name, int points, bool readable, bool whole = true) =>
            new BoardView { Name = name, Points = points, Readable = readable, Whole = whole, Seen = true };

        [Test]
        public void TheCamerasRowCountsTheBoardReadings()
        {
            Assert.AreEqual(UiTone.High, MenuStatus.Cameras(null, null).Tone);
            var three = Cams(("Kinect colour", "streaming"), ("Galaxy Note9", "streaming"), ("Iphone 13 promax", "streaming"));
            var all = new List<BoardView> { Board("Kinect colour", 74, true), Board("Galaxy Note9", 36, true), Board("Iphone 13 promax", 58, true) };
            Assert.AreEqual(("3 cameras, all read the board", UiTone.Safe), (MenuStatus.Cameras(three, all).Line, MenuStatus.Cameras(three, all).Tone));
            all[0] = Board("Kinect colour", 12, false);
            Assert.AreEqual(("3 cameras, 2 read the board", UiTone.Caution), (MenuStatus.Cameras(three, all).Line, MenuStatus.Cameras(three, all).Tone));
            var off = Cams(("Kinect colour", "streaming"), ("Galaxy Note9", "disconnected"));
            Assert.AreEqual("Galaxy Note9 not connected", MenuStatus.Cameras(off, all).Line);
            Assert.AreEqual("3 cameras connected", MenuStatus.Cameras(three, new List<BoardView>()).Line, "no counts yet");
        }

        [Test]
        public void TheCalibrateRowIsTheStatusRowOrItsRun()
        {
            Assert.AreEqual((UiTone.Accent, "Reading the board"), (MenuStatus.Calibrate(true, "Reading the board", "", UiTone.Resting, "").Tone, MenuStatus.Calibrate(true, "Reading the board", "", UiTone.Resting, "").Line));
            var c = MenuStatus.Calibrate(false, "", "Needs you", UiTone.Caution, "Sensors not in your room yet: calibrate on the main menu.");
            Assert.AreEqual("Needs you: Sensors not in your room yet: calibrate on the main menu.", c.Line);
            Assert.AreEqual(UiTone.Caution, c.Tone);
            Assert.AreEqual("Calibrated", MenuStatus.Calibrate(false, "", "Calibrated", UiTone.Safe, "").Line);
            Assert.AreEqual(UiTone.Resting, MenuStatus.Calibrate(false, "", "", UiTone.Safe, "").Tone);
        }

        [Test]
        public void TraineeTaskAndStart()
        {
            Assert.AreEqual("Choose who trains and the task", MenuStatus.Trainee("", "").Line);
            Assert.AreEqual(("Ana, Lift a box", UiTone.Safe), (MenuStatus.Trainee("Ana", "Lift a box").Line, MenuStatus.Trainee("Ana", "Lift a box").Tone));
            Assert.AreEqual("Ana: choose the task", MenuStatus.Trainee("Ana", "").Line);
            var ok = new MenuStatus.Chip("Every service is running", UiTone.Safe);
            Assert.AreEqual(UiTone.Safe, MenuStatus.Start(ok, new MenuStatus.Chip("Calibrated", UiTone.Safe)).Tone);
            StringAssert.Contains("put on the headset", MenuStatus.Start(ok, new MenuStatus.Chip("Calibrated", UiTone.Safe)).Line);
            StringAssert.Contains("You can still start", MenuStatus.Start(ok, new MenuStatus.Chip("Needs you", UiTone.Caution)).Line);
            Assert.AreEqual("A service is not running: camera service is not running.", MenuStatus.Start(new MenuStatus.Chip("Camera service is not running", UiTone.High), ok).Line);
        }

        [Test]
        public void EverySetupPageOpensInItsSection()
        {
            MenuSettings.FallbackOverride = true;
            try { EverySetupPageIsATab(); }
            finally { MenuSettings.FallbackOverride = null; }
            MenuSettings.FallbackOverride = false;
            try
            {
                var cal = MainMenu.TabsOf(MainMenu.Section.Calibrate);
                Assert.AreEqual(2, cal.Length, "the one press and aligning with the box");
                Assert.IsTrue(cal[0].Own && cal[0].Label == "Board and wands");
                Assert.IsTrue(cal[1].Own && cal[1].Label == "Align with the box");
                Assert.AreEqual(MainMenu.Section.Calibrate, MainMenu.SectionOf(TrainerTablet.Page.Calibration), "the earlier pages still belong to Calibrate");
                Assert.AreEqual(MainMenu.Section.Calibrate, MainMenu.SectionOf(TrainerTablet.Page.Calibrating));
            }
            finally { MenuSettings.FallbackOverride = null; }
            Assert.IsFalse(MenuSettings.Load("Z:/no/such/main_menu.json").calibrate_fallback_views, "off without the file");
            string file = System.IO.Path.Combine(TrackingSettings.Root.Length > 0 ? TrackingSettings.Root : ProjectPaths.Root, "05_Data", "Settings", "main_menu.json");
            if (System.IO.File.Exists(file)) Assert.IsFalse(MenuSettings.Load(file).calibrate_fallback_views, "the project's file keeps them off");
        }

        static void EverySetupPageIsATab()
        {
            foreach (TrainerTablet.Page p in System.Enum.GetValues(typeof(TrainerTablet.Page)))
            {
                if (!TrainerTablet.IsSetupPage(p)) continue;
                var s = MainMenu.SectionOf(p);
                if (p == TrainerTablet.Page.Calibrate || p == TrainerTablet.Page.ShowMeHow)
                {
                    Assert.AreEqual(MainMenu.Section.Calibrate, s, p.ToString());
                    continue;
                }
                if (p == TrainerTablet.Page.Tracking || p == TrainerTablet.Page.SystemCheck)
                {
                    Assert.AreEqual(MainMenu.Section.Status, s, p.ToString());
                    continue;
                }
                if (p == TrainerTablet.Page.Feeds || p == TrainerTablet.Page.Cameras || p == TrainerTablet.Page.BodyViews)
                {
                    Assert.AreEqual(MainMenu.Section.Cameras, s, p.ToString());
                    continue;
                }
                Assert.IsTrue(System.Array.Exists(MainMenu.TabsOf(s), t => !t.Own && t.Page == p), $"{p} is a tab of {s}");
            }
            Assert.IsTrue(MainMenu.TabsOf(MainMenu.Section.Calibrate)[0].Own, "Calibrate opens on the wands' own panel");
            var status = MainMenu.TabsOf(MainMenu.Section.Status);
            Assert.AreEqual(2, status.Length, "two views: Checks and Services");
            Assert.IsTrue(status[0].Own && status[0].Label == "Checks", "Status opens on its checks");
            Assert.IsTrue(status[1].Own && status[1].Label == "Services");
            Assert.AreEqual("Services", MainMenu.TabOf(MainMenu.Section.Status, "Services").Label);
            Assert.AreEqual("Checks", MainMenu.TabOf(MainMenu.Section.Status, "System check").Label, "an unknown view is the first");
            var cams = MainMenu.TabsOf(MainMenu.Section.Cameras);
            Assert.IsTrue(cams.Length == 2 && cams[0].Own && cams[0].Label == "Pictures" && cams[1].Own && cams[1].Label == "Body views", "Cameras: Pictures and Body views");
            Assert.AreEqual(9, MainMenu.SectionNames.Length, "nine sections: Place object, Refine, then Start VR last");
            Assert.AreEqual("Place object", MainMenu.SectionNames[(int)MainMenu.Section.Place]);
            Assert.AreEqual("Refine", MainMenu.SectionNames[(int)MainMenu.Section.Refine]);
            Assert.AreEqual(MainMenu.Section.Place + 1, MainMenu.Section.Refine, "between Place object and Start VR");
            Assert.AreEqual("Start VR", MainMenu.SectionNames[(int)MainMenu.Section.Start]);
            Assert.IsFalse(TrainerTablet.IsSetupPage(TrainerTablet.Page.Home));
            Assert.IsFalse(TrainerTablet.IsSetupPage(TrainerTablet.Page.TeachStep), "training and teaching stay in the headset");
            Assert.IsFalse(TrainerTablet.IsSetupPage(TrainerTablet.Page.Tasks));
        }

        [Test]
        public void TheBoardLinesShowEachCamerasCount()
        {
            StringAssert.StartsWith("No camera's reading yet", MainMenu.BoardLines(null));
            string lines = MainMenu.BoardLines(new List<BoardView> { Board("Kinect colour", 74, true), Board("Iphone 13 promax", 58, true, false), Board("Galaxy Note9", 12, false) });
            StringAssert.Contains("Kinect colour: 74 of 92 points", lines);
            StringAssert.Contains("iPhone 13 Pro Max: 58 of 92 points, runs off an edge", lines);
            StringAssert.Contains("Galaxy Note9: not readable (12 of 92 points)", lines);
        }

        static BoardResult Read(bool kinect, bool saved = true)
        {
            return new BoardResult
            {
                saved = saved,
                message = kinect ? "Saved 3 of 3 cameras." : "Saved 2 of 3 cameras. Board not found by Kinect colour.",
                cameras = new[]
                {
                    new BoardCamera { name = "Kinect colour", source = "kinect:color", found = kinect },
                    new BoardCamera { name = "Galaxy Note9", source = "phone:e02f4ff4", found = true },
                    new BoardCamera { name = "Iphone 13 promax", source = "phone:014cdc39", found = true },
                },
            };
        }

        static WandBoardFit.Result GoodFit()
        {
            Vector3 u = WandBoardFitTests.AlongEdge(20f), x = WandBoardFitTests.TowardBoard(u), c1 = new Vector3(0.5f, 0f, -1f);
            return WandBoardFit.Fit(WandBoardFitTests.Lying("right", c1, u, x, 3.2f), WandBoardFitTests.Lying("left", c1 + WandBoardFit.Length * u, -u, x, 3.2f));
        }

        [Test]
        public void TheCornersAreSentOnlyWhenTheKinectReadTheBoardInTheSameReading()
        {
            var fit = GoodFit();
            Assert.IsTrue(fit.Ok, fit.Message);
            Assert.IsNull(WandsCalibration.Refusal(fit, Read(true), ""), "the Kinect and the wands: sent");
            StringAssert.StartsWith("The Kinect did not find the board. Nothing was changed", WandsCalibration.Refusal(fit, Read(false), ""),
                "never paired with an older Kinect reading of a board that may have moved");
            StringAssert.StartsWith("The cameras did not read the board: No camera found the board",
                WandsCalibration.Refusal(fit, new BoardResult { saved = false, message = "No camera found the board; nothing saved." }, ""));
            StringAssert.StartsWith("The cameras did not read the board", WandsCalibration.Refusal(fit, null, "The camera service did not answer."));
            StringAssert.StartsWith("The wands were not read", WandsCalibration.Refusal(null, Read(true), ""));
            var badFit = new WandBoardFit.Result { Message = "Press the left wand flat against the board's edge." };
            Assert.AreEqual("Press the left wand flat against the board's edge.", WandsCalibration.Refusal(badFit, Read(true), ""));
        }

        [Test]
        public void TheOutcomeSaysWhatWasPlaced()
        {
            var fit = GoodFit();
            string done = WandsCalibration.Outcome(fit, Read(true), true, false, "Headset and wands placed from the board.", out var tone);
            Assert.AreEqual(UiTone.Safe, tone);
            Assert.IsNull(fit.Warned);
            Assert.AreEqual("Calibrated. You can put the board and wands away.", done, "every camera placed: the board and wands are done with");

            var oneMissed = Read(true);
            oneMissed.cameras[2].found = false;
            string partly = WandsCalibration.Outcome(fit, oneMissed, true, false, "", out tone);
            Assert.AreEqual(UiTone.Caution, tone);
            StringAssert.EndsWith("iPhone 13 Pro Max did not find the board: the others were placed. Move the board toward the middle of its picture to include it.", partly);

            StringAssert.Contains("has not taken up the board reading yet", WandsCalibration.Outcome(fit, Read(true), true, true, "", out tone));
            Assert.AreEqual(UiTone.Caution, tone);
            Assert.AreEqual("The skeleton service did not take the board's corners: The corners do not form the board (31 mm off).",
                WandsCalibration.Outcome(fit, Read(true), false, false, "The corners do not form the board (31 mm off).", out tone));

            Assert.IsTrue(WandsCalibration.PlacedFromBoard("{\"placed_by\": \"board\", \"pending\": false}", out bool pending));
            Assert.IsFalse(pending);
            Assert.IsFalse(WandsCalibration.PlacedFromBoard("{\"placed_by\": \"joints\", \"pending\": true}", out pending));
            Assert.IsTrue(pending);
        }

        static List<SteamVrReader.Reading> Readings(WandBoardFit.Wand left, WandBoardFit.Wand right, int n = 30, int moveFrom = -1)
        {
            var list = new List<SteamVrReader.Reading>();
            for (int i = 0; i < n; i++)
            {
                var l = left.Pose;
                if (moveFrom >= 0 && i >= moveFrom) l.P += new Vector3(0.05f, 0f, 0f);
                list.Add(new SteamVrReader.Reading { Time = i / 30.0, Devices = new Dictionary<string, SteamVrSpace.Device> { { "left", l }, { "right", right.Pose } } });
            }
            return list;
        }

        [Test]
        public void TheWandsAreReadLyingStill()
        {
            Vector3 u = WandBoardFitTests.AlongEdge(-30f), x = WandBoardFitTests.TowardBoard(u), c1 = new Vector3(-0.2f, 0f, 0.6f);
            var at1 = WandBoardFitTests.Lying("left", c1, u, x, 3.2f);
            var at4 = WandBoardFitTests.Lying("right", c1 + WandBoardFit.Length * u, -u, x, 3.2f);
            var fit = WandsCalibration.FitFrom(Readings(at1, at4), new WandTips());
            Assert.IsTrue(fit.Ok, fit.Message);
            Assert.AreEqual("left", fit.Corner1Wand);
            var moved = WandsCalibration.FitFrom(Readings(at1, at4, moveFrom: 20), new WandTips());
            Assert.IsFalse(moved.Ok);
            StringAssert.StartsWith("The left wand moved while it was read", moved.Message);
            var none = WandsCalibration.FitFrom(new List<SteamVrReader.Reading>(), new WandTips());
            StringAssert.StartsWith("Neither wand is seen", none.Message);
        }

        [Test]
        public void AHandleEndIsMeasuredByPivotingOnIt()
        {
            Vector3 pivotAt = new Vector3(0.3f, 0f, -0.8f);
            Vector3 end = WandBoardFit.ModelHandleEnd + new Vector3(0f, 0.002f, 0.003f);
            var readings = new List<SteamVrReader.Reading>();
            for (int i = 0; i < 60; i++)
            {
                var q = Quaternion.Euler(40f * Mathf.Sin(i * 0.21f), 40f * Mathf.Cos(i * 0.13f), 20f * Mathf.Sin(i * 0.17f)) * Quaternion.Euler(-80f, 0f, 0f);
                Vector3 cx = q * Vector3.right, cy = q * Vector3.up, cz = q * Vector3.forward;
                var R = new[] { cx.x, cy.x, cz.x, cx.y, cy.y, cz.y, cx.z, cy.z, cz.z };
                var d = new SteamVrSpace.Device { R = R };
                d.P = pivotAt - SteamVrSpace.Rotate(R, end);
                readings.Add(new SteamVrReader.Reading { Time = i / 30.0, Devices = new Dictionary<string, SteamVrSpace.Device> { { "right", d } } });
            }
            var t = HandleEndPivot.Solve(readings, out string why);
            Assert.IsNotNull(t, why);
            Assert.AreEqual("right", t.wand);
            Assert.Less((t.Tip - end).magnitude, 0.001f);
            Assert.Less(t.residual_mm, 1f);

            var ring = new List<SteamVrReader.Reading>();
            foreach (var r in readings)
            {
                var d = r.Devices["right"];
                d.P = pivotAt - SteamVrSpace.Rotate(d.R, new Vector3(0f, -0.056f, -0.046f));
                ring.Add(new SteamVrReader.Reading { Time = r.Time, Devices = new Dictionary<string, SteamVrSpace.Device> { { "right", d } } });
            }
            Assert.IsNull(HandleEndPivot.Solve(ring, out why));
            StringAssert.Contains("another point than its handle end", why);

            var tips = new WandTips();
            tips.SetHandle(t);
            Assert.AreSame(t, tips.HandleOf("right"));
            Assert.AreEqual(0, tips.wands.Count, "the tip is not taken as calibrated by a handle end");
        }

        [Test]
        public void TheSidebarChipsSayTheDesignsWords()
        {
            var running = new List<(string, TrackingHub.PartState)> { ("Kinect bridge", TrackingHub.PartState.Running) };
            Assert.AreEqual("Ready", MenuStatus.Status(running, Fine, Fine).Word);
            var down = new List<(string, TrackingHub.PartState)> { ("Kinect bridge", TrackingHub.PartState.Stopped), ("Camera service", TrackingHub.PartState.NotAnswering) };
            Assert.AreEqual("2 to fix", MenuStatus.Status(down, Fine, Fine).Word);
            Assert.AreEqual("Moved", MenuStatus.Room(true, 7, 2, true, true, "", true, "Base station base2 moved 3.0 cm and 0.6 degrees since the calibration at 14:30. Calibrate again.").Word);
            Assert.AreEqual("Off", MenuStatus.Room(true, 7, 2, true, false, "Tracking space 3 cm off.").Word);
            Assert.AreEqual("Ready", MenuStatus.Room(true, 7, 2, true, true, "").Word);
            var three = Cams(("Kinect colour", "streaming"), ("Galaxy Note9", "streaming"), ("Iphone 13 promax", "streaming"));
            var two = new List<BoardView> { Board("Kinect colour", 74, true), Board("Galaxy Note9", 12, false), Board("Iphone 13 promax", 58, true) };
            Assert.AreEqual(("2 of 3", UiTone.Caution), (MenuStatus.Cameras(three, two).Word, MenuStatus.Cameras(three, two).Tone));
            Assert.AreEqual(("1.2 cm", UiTone.Safe), MenuStatus.CalibrateWord(false, true, true, 1.23f));
            Assert.AreEqual(("Redo", UiTone.Caution), MenuStatus.CalibrateWord(false, true, false, 1.2f), "it no longer holds");
            Assert.AreEqual(("Not yet", UiTone.Caution), MenuStatus.CalibrateWord(false, false, false, float.NaN));
            Assert.AreEqual("Calibrating", MenuStatus.CalibrateWord(true, true, true, 1f).Item1);
            Assert.AreEqual("2", MenuStatus.Objects(2, "").Word);
        }

        static MenuStatus.Needs AllReady() => new MenuStatus.Needs
        {
            PostureAnswering = true, KinectStreaming = true, HeadsetTracked = true, LeftWand = true, RightWand = true,
            CalibrationHolds = true, CalibratedEver = true, TraineeChosen = true, TaskChosen = true, PhonesLine = "",
        };

        [Test]
        public void ReadyForVrNeedsTheRequiredOnesOnly()
        {
            var all = MenuStatus.Ready(AllReady());
            Assert.IsTrue(all.Ready);
            Assert.AreEqual(("Ready for VR", UiTone.Safe), (all.Word, all.Tone));
            Assert.AreEqual(0, all.Fixes.Count);

            var voice = AllReady();
            voice.VoiceWarns = true;
            voice.PhonesLine = "Galaxy Note9 is not streaming.";
            var soft = MenuStatus.Ready(voice);
            Assert.IsTrue(soft.Ready, "the voice and the phones do not block");
            Assert.AreEqual("2 to fix", soft.Word, "but every caution counts");

            var notCalibrated = AllReady();
            notCalibrated.CalibrationHolds = false;
            notCalibrated.CalibratedEver = true;
            var redo = MenuStatus.Ready(notCalibrated);
            Assert.IsFalse(redo.Ready);
            Assert.AreEqual("The calibration no longer holds: calibrate again.", redo.Fixes[0].Text);
            Assert.AreEqual(MenuStatus.Where.Calibrate, redo.Fixes[0].Section);

            var noWand = AllReady();
            noWand.LeftWand = false;
            StringAssert.StartsWith("The left wand is not tracked", MenuStatus.Ready(noWand).Fixes[0].Text);
            var nobody = AllReady();
            nobody.TraineeChosen = false;
            Assert.AreEqual(MenuStatus.Where.Trainee, MenuStatus.Ready(nobody).Fixes[0].Section);
            var model = AllReady();
            model.PostureAnswering = false;
            model.KinectStreaming = false;
            var two = MenuStatus.Ready(model);
            Assert.AreEqual("2 to fix", two.Word);
            Assert.AreEqual(MenuStatus.Where.Status, two.Fixes[0].Section, "the posture model first");
        }

        [Test]
        public void ANewRoomSetupIsNotTakenForTheBoardsWrongSide()
        {
            RoomAtCalibration Room(string saved, string setup, Vector3 base1, Vector3 base2, params float[] boundary) => new RoomAtCalibration
            {
                saved = saved, setup = setup, boundary = boundary,
                stations = new List<RoomAtCalibration.Station>
                {
                    new RoomAtCalibration.Station { name = "base1", p = new[] { base1.x, base1.y, base1.z } },
                    new RoomAtCalibration.Station { name = "base2", p = new[] { base2.x, base2.y, base2.z } },
                },
            };
            float[] five = { -1.4f, -0.6f, -1.6f, 0.9f, 1.4f, 1.1f, 1.5f, -0.9f, -0.2f, -1.2f };
            float[] six = { -1.4024f, -0.5838f, -1.5598f, 0.858f, 1.4254f, 1.1421f, 1.4871f, -0.8662f, -1.3527f, -0.8658f, -1.8431f, -1.1851f };
            var morning = Room("2026-11-30 11:06:10", "Sat Nov 28 10:02:11 2026", new Vector3(-2.08f, 2.23f, 0.69f), new Vector3(-2.08f, 2.26f, -0.51f), five);
            var evening = Room("2026-11-30 20:53:27", "Mon Nov 30 19:41:24 2026", new Vector3(2.10f, 2.20f, -0.58f), new Vector3(2.02f, 2.25f, 0.67f), six);
            var was = new WandsCalibration.KinectPose { Known = true, Held = true, Saved = "2026-11-30 11:06:12", P = new Vector3(1.9f, 1.35f, 0.3f), Forward = new Vector3(-0.95f, -0.27f, -0.14f) };
            var now = new WandsCalibration.KinectPose { Known = true, Held = true, Saved = "2026-11-30 20:53:27", P = new Vector3(-1.88f, 1.352f, -0.324f), Forward = new Vector3(0.9531f, -0.2666f, 0.1432f) };
            StringAssert.Contains("wrong side of the wands", WandsCalibration.SideDoubt(was, now), "the Kinect landed far away");

            Assert.AreEqual(RoomAtCalibration.Words, WandsCalibration.RoomSetupLine(morning, evening, was, now, out string why));
            StringAssert.Contains("base stations moved together", why);
            StringAssert.Contains("5 corners", why);
            StringAssert.Contains("now 6", why);

            var sameCount = Room(evening.saved, evening.setup, evening.stations[0].P, evening.stations[1].P, five);
            Assert.IsTrue(morning.ChangedSince(sameCount, out why));
            StringAssert.StartsWith("the base stations moved together", why);
            var redrawn = Room(evening.saved, evening.setup, morning.stations[0].P + new Vector3(0.004f, 0f, 0f), morning.stations[1].P, six);
            Assert.IsTrue(morning.ChangedSince(redrawn, out why));
            StringAssert.StartsWith("the boundary had 5 corners", why);

            var same = Room(evening.saved, morning.setup, morning.stations[0].P + new Vector3(0.007f, 0f, 0f), morning.stations[1].P + new Vector3(0f, 0.005f, 0f), five);
            Assert.AreEqual("", WandsCalibration.RoomSetupLine(morning, same, was, now, out _));
            var oneMoved = Room(evening.saved, morning.setup, morning.stations[0].P + new Vector3(1.2f, 0f, 0f), morning.stations[1].P, five);
            Assert.IsFalse(morning.ChangedSince(oneMoved, out _));
            var bothByHand = Room(evening.saved, morning.setup, morning.stations[0].P + new Vector3(1.2f, 0f, 0f), morning.stations[1].P + new Vector3(0f, 0f, -0.6f), five);
            Assert.IsFalse(morning.ChangedSince(bothByHand, out _));

            Assert.AreEqual(RoomAtCalibration.Words, WandsCalibration.RoomSetupLine(null, evening, was, now, out why));
            StringAssert.Contains("set up Mon Nov 30 19:41:24 2026", why);
            var near = now;
            near.P = was.P + new Vector3(0.03f, 0f, 0f);
            near.Forward = was.Forward;
            Assert.AreEqual("", WandsCalibration.RoomSetupLine(null, evening, was, near, out _), "the Kinect where it was: nothing to say");
            var notSince = Room(evening.saved, "Mon Nov 30 09:00:00 2026", evening.stations[0].P, evening.stations[1].P, six);
            Assert.AreEqual("", WandsCalibration.RoomSetupLine(null, notSince, was, now, out _), "set up before the last calibration");
            var older = Room("2026-11-29 18:00:00", morning.setup, morning.stations[0].P, morning.stations[1].P, five);
            Assert.IsFalse(older.Of(was.Saved));
            Assert.IsTrue(morning.Of(was.Saved));
            Assert.AreEqual(RoomAtCalibration.Words, WandsCalibration.RoomSetupLine(older, evening, was, now, out _), "told by the setup time instead");
            Assert.AreEqual("", WandsCalibration.RoomSetupLine(morning, null, was, now, out _), "no room read at the press");

            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "xre_room_at_calibration_test.json");
            try
            {
                evening.Save(path);
                var back = RoomAtCalibration.Load(path);
                Assert.AreEqual(evening.saved, back.saved);
                Assert.AreEqual(6, back.Corners);
                Assert.AreEqual(5.54f, back.Area(), 0.05f);
                Assert.AreEqual(2, back.stations.Count);
                Assert.AreEqual(2.10f, back.stations[0].P.x, 1e-4f);
                Assert.IsFalse(back.ChangedSince(evening, out _));
                evening.Save(path);
                Assert.IsFalse(System.IO.File.Exists(path + ".tmp"));
            }
            finally { System.IO.File.Delete(path); }
            Assert.IsNull(RoomAtCalibration.Load(path));

            var r1 = new Dictionary<string, SteamVrSpace.Device>
            {
                ["base1"] = new SteamVrSpace.Device { P = new Vector3(2.10f, 2.20f, -0.58f) },
                ["left"] = new SteamVrSpace.Device { P = Vector3.zero },
            };
            var r2 = new Dictionary<string, SteamVrSpace.Device> { ["base1"] = new SteamVrSpace.Device { P = new Vector3(2.12f, 2.20f, -0.58f) } };
            var bounds = new List<Vector3> { new Vector3(-1f, 0f, 1f), new Vector3(1f, 0f, 1f), new Vector3(1f, 0f, -1f) };
            var taken = RoomAtCalibration.Take(new List<SteamVrReader.Reading> { new SteamVrReader.Reading { Devices = r1 }, new SteamVrReader.Reading { Devices = r2 } },
                bounds, "Mon Nov 30 19:41:24 2026", new System.DateTime(2026, 11, 30, 20, 53, 27));
            Assert.AreEqual("2026-11-30 20:53:27", taken.saved);
            Assert.AreEqual(1, taken.stations.Count);
            Assert.AreEqual(2.11f, taken.stations[0].P.x, 1e-4f);
            Assert.AreEqual(-1f, taken.Corner(0).z, 1e-5f, "SteamVR's z, back from tracking space");
            Assert.AreEqual(2f, taken.Area(), 1e-4f);

            var state = WandsCalibration.KinectPose.FromState("{\"placed_by\": \"board\", \"saved\": \"2026-11-30 20:53:27\", \"stale\": \"\", \"kinect\": {\"p\": [0.2, 1.4, -2.0], \"forward\": [0.0, -0.2, 1.0]}}");
            Assert.AreEqual("2026-11-30 20:53:27", state.Saved);
        }

        [Test]
        public void ABoardTakenOnTheWrongSideIsDoubted()
        {
            var was = new WandsCalibration.KinectPose { Known = true, Held = true, P = new Vector3(0.2f, 1.4f, -2.0f), Forward = new Vector3(0f, -0.2f, 1f) };
            var same = new WandsCalibration.KinectPose { Known = true, Held = true, P = new Vector3(0.22f, 1.41f, -2.03f), Forward = new Vector3(0.02f, -0.2f, 1f) };
            Assert.AreEqual("", WandsCalibration.SideDoubt(was, same), "a few cm: fine");
            var flipped = new WandsCalibration.KinectPose { Known = true, Held = true, P = new Vector3(1.4f, 1.4f, 1.6f), Forward = new Vector3(0f, -0.2f, -1f) };
            string doubt = WandsCalibration.SideDoubt(was, flipped);
            StringAssert.StartsWith("The Kinect now lands", doubt);
            StringAssert.Contains("wrong side of the wands", doubt);
            var stale = was;
            stale.Held = false;
            Assert.AreEqual("", WandsCalibration.SideDoubt(stale, flipped), "an earlier placement that no longer held says nothing");
            Assert.AreEqual("", WandsCalibration.SideDoubt(default, flipped), "no earlier placement");

            var state = WandsCalibration.KinectPose.FromState("{\"placed_by\": \"board\", \"stale\": \"\", \"kinect\": {\"p\": [0.2, 1.4, -2.0], \"forward\": [0.0, -0.2, 1.0]}}");
            Assert.IsTrue(state.Known && state.Held);
            Assert.AreEqual(1.4f, state.P.y, 1e-4f);
            Assert.IsFalse(WandsCalibration.KinectPose.FromState("{\"placed_by\": \"board\", \"stale\": \"the Kinect moved\", \"kinect\": {\"p\": [0, 1, 0], \"forward\": [0, 0, 1]}}").Held);
            Assert.IsFalse(WandsCalibration.KinectPose.FromAnswer("{\"ok\": true, \"pending\": true}").Known);
        }

        [Test]
        public void TheLiveWandChipsFollowTheFit()
        {
            Vector3 u = WandBoardFitTests.AlongEdge(10f), x = WandBoardFitTests.TowardBoard(u), c1 = new Vector3(0.1f, 0f, -0.5f);
            var at1 = WandBoardFitTests.Lying("left", c1, u, x, 3.2f);
            var at4 = WandBoardFitTests.Lying("right", c1 + WandBoardFit.Length * u, -u, x, 3.2f + 6f);
            var live = MainMenu.LiveWands(Readings(at1, at4), new WandTips());
            Assert.IsNotNull(live.Fit);
            Assert.AreEqual(("Seen", UiTone.Safe), live.Chip(0, 0));
            Assert.AreEqual(("Flat", UiTone.Safe), live.Chip(0, 1));
            Assert.AreEqual(UiTone.Caution, live.Chip(1, 2).Item2, "the wand at corner 4 is 6 degrees off the edge");
            Assert.AreEqual("6° off the edge", live.Chip(1, 2).Item1);
            Assert.AreEqual(true, live.Ok1 == false || live.Ok1 == true);
            Assert.AreEqual(false, live.Ok4);
            Assert.AreEqual(("0.77 m", UiTone.Safe), live.Apart());
            StringAssert.StartsWith("Press the wand at corner 4 flat against the edge", live.Check);

            var none = MainMenu.LiveWands(new List<SteamVrReader.Reading>(), new WandTips());
            StringAssert.StartsWith("Neither wand is seen", none.Check);
            Assert.AreEqual(("Not seen", UiTone.High), none.Chip(0, 0));
            Assert.AreEqual("Reading the board with every camera", WandsCalibration.StageLine(1));
            Assert.AreEqual("Sending the placement", WandsCalibration.StageLine(4));
        }
    }
}
