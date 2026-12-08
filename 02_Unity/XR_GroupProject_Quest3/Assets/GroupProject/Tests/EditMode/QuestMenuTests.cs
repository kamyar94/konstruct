using System;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // The Quest version's words on the laptop's pages and the panel
    public class QuestMenuTests
    {
        static readonly DateTime Clock = new DateTime(2026, 12, 1, 14, 10, 0);

        static HeadsetLinkStatus.Link LinkIn(string space, string by) => new HeadsetLinkStatus.Link
        {
            R = new[] { 1f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f }, T = new Vector3(0.4f, 0f, -1.2f), At = "2026-12-01 14:02:00", By = by, RmsM = 0.003f, Space = space,
        };

        [TearDown]
        public void Clean()
        {
            HeadsetLinkStatus.Reset();
            QuestSetup.Reset();
        }

        [Test]
        public void TheLinksChipInItsTone()
        {
            HeadsetLinkStatus.Reset();
            HeadsetLinkStatus.Active = true;
            HeadsetLinkStatus.SetSpace("room a");
            string Word(out UiTone tone)
            {
                string w = HeadsetLinkStatus.Chip(Clock, out var kind);
                tone = MainMenu.LinkTone(kind);
                return w;
            }
            Assert.AreEqual("Look at the board", Word(out var t));
            Assert.AreEqual(UiTone.Accent, t, "cyan: no link in this headset room yet");
            HeadsetLinkStatus.SetLink(LinkIn("room a", "box"), Clock.AddSeconds(-12));
            Assert.AreEqual("Linked", Word(out t));
            Assert.AreEqual(UiTone.Safe, t, "green: renewed in the last minute");
            HeadsetLinkStatus.SetLink(LinkIn("room a", "box"), Clock.AddMinutes(-6));
            Assert.AreEqual("Linked 6 min ago", Word(out t));
            Assert.AreEqual(UiTone.Resting, t, "neutral: the link holds");
            for (int i = 0; i < 3; i++) HeadsetLinkStatus.Refused();
            Assert.AreEqual("Check the link", Word(out t));
            Assert.AreEqual(UiTone.Caution, t, "amber: three disagreements");
            HeadsetLinkStatus.SetSpace("room b");
            Assert.AreEqual("Look at the board", Word(out t), "a new headset room");
        }

        [Test]
        public void TheCalibrationCardsLineFollowsTheLinksState()
        {
            HeadsetLinkStatus.Reset();
            HeadsetLinkStatus.Active = true;
            HeadsetLinkStatus.SetSpace("room a");
            Assert.AreEqual("Look at the board: the headset links itself as soon as it sees it.", MainMenu.QuestLinkLine());
            HeadsetLinkStatus.SetLink(LinkIn("room a", "box"), DateTime.Now.AddSeconds(-12));
            StringAssert.StartsWith("Headset linked", MainMenu.QuestLinkLine(), "its age while it is fine");
            for (int i = 0; i < 3; i++) HeadsetLinkStatus.Refused();
            Assert.AreEqual("The headset's view of the board disagreed with its link: calibrate again.", MainMenu.QuestLinkLine());
            HeadsetLinkStatus.Reset();
        }

        [Test]
        public void TheHeadsetCamerasChipSaysWhatItSees()
        {
            Assert.AreEqual(("Sees the board", UiTone.Safe), MainMenu.CameraChip(HeadsetLinkStatus.CameraState.SeesBoard));
            Assert.AreEqual(("Part of the board", UiTone.Caution), MainMenu.CameraChip(HeadsetLinkStatus.CameraState.PartOfBoard));
            Assert.AreEqual(("No board", UiTone.Caution), MainMenu.CameraChip(HeadsetLinkStatus.CameraState.NoBoard));
            Assert.AreEqual(("No picture yet", UiTone.Resting), MainMenu.CameraChip(HeadsetLinkStatus.CameraState.Waiting));
            Assert.AreEqual(("No picture", UiTone.Resting), MainMenu.CameraChip(HeadsetLinkStatus.CameraState.Off));
        }

        [Test]
        public void TheResultsHeadsetRowAndSentence()
        {
            Assert.AreEqual(("0.8 cm", "within 2 cm", true), MainMenu.BoardReadRow(true, 0.008f));
            Assert.AreEqual(("2.6 cm", "within 2 cm", false), MainMenu.BoardReadRow(true, 0.026f));
            Assert.AreEqual(("not read", "the room is calibrated", false), MainMenu.BoardReadRow(false, -1f));
            Assert.AreEqual("reading", MainMenu.BoardReadRow(null, -1f).value, "still reading after the press");

            Assert.AreEqual("The headset is linked to the room.", MainMenu.QuestResultSentence("", true, 0.008f));
            Assert.AreEqual("The board lay the other way round. The headset is linked to the room.",
                MainMenu.QuestResultSentence("The board lay the other way round.", true, 0.008f), "the room's and the board's lines first");
            string notRead = MainMenu.QuestResultSentence("", false, -1f);
            StringAssert.StartsWith("The room is calibrated.", notRead);
            StringAssert.Contains("calibrate again", notRead, "no other ways without wands");
            StringAssert.DoesNotContain("wand", notRead);
            StringAssert.DoesNotContain("put away", notRead);
            StringAssert.DoesNotContain("put away", MainMenu.QuestResultSentence("", null, -1f));
            StringAssert.DoesNotContain("put away", MainMenu.QuestResultSentence("", true, 0.031f));

            Assert.IsFalse(MainMenu.OtherWaysWanted(true, 0.008f, false));
            Assert.IsTrue(MainMenu.OtherWaysWanted(false, -1f, false));
            Assert.IsTrue(MainMenu.OtherWaysWanted(true, 0.031f, false));
            Assert.IsTrue(MainMenu.OtherWaysWanted(true, 0.008f, true), "the link turned amber");
            Assert.IsFalse(MainMenu.OtherWaysWanted(null, -1f, false), "not while it reads");
        }

        [Test]
        public void WandOneOnTheBoxCard()
        {
            var next = MainMenu.WandCard(false, "", "", false);
            Assert.AreEqual(("Next", UiTone.Accent), (next.chip, next.tone));
            Assert.AreEqual("Strap wand 1 on top of the box, then press. The cameras measure it in 2 seconds.", next.line);
            Assert.AreEqual("Wand 1 is on the box", next.button);
            Assert.IsTrue(next.press);
            var measuring = MainMenu.WandCard(false, "", "", true);
            Assert.AreEqual("Measuring", measuring.chip);
            Assert.IsFalse(measuring.press, "one measure at a time");
            var done = MainMenu.WandCard(true, "14:03", "", false);
            Assert.AreEqual(("Done", UiTone.Safe), (done.chip, done.tone));
            Assert.AreEqual("On the box · 14:03", done.line, "no full stop after the time");
            var failed = MainMenu.WandCard(false, "", "The cameras read 1 of the box's codes.", false);
            Assert.AreEqual(("Try again", UiTone.Caution), (failed.chip, failed.tone));
            Assert.AreEqual("The cameras read 1 of the box's codes.", failed.line);
            Assert.AreEqual("Measuring", MainMenu.WandCard(false, "", "Measuring wand 1 on the box.", false).chip);
            Assert.AreEqual("Measuring", MainMenu.WandCard(true, "14:03", "Measuring wand 1 on the box.", false).chip);
            var took = MainMenu.WandCard(true, "14:05", "On the box", false);
            Assert.AreEqual(("Done", "On the box · 14:05"), (took.chip, took.line));
            var again = MainMenu.WandCard(true, "14:03", "Wand 1 isn't on top of the box: strap it on the box's top and press again.", false);
            Assert.AreEqual("Try again", again.chip, "the latest measure's words, though the earlier one holds");
            StringAssert.StartsWith("Wand 1 isn't on top of the box", again.line);
        }

        [Test]
        public void TheOtherWaysCount()
        {
            Assert.AreEqual("Corner 2 of 4", MainMenu.WayProgress(QuestSetup.OtherWay.Corners, 1, 0f).chip);
            Assert.AreEqual("Corner 4 of 4", MainMenu.WayProgress(QuestSetup.OtherWay.Corners, 9, 0f).chip, "never past the fourth");
            Assert.AreEqual("6 of 10 s", MainMenu.WayProgress(QuestSetup.OtherWay.Wand2, 0, 6.7f).chip);
            StringAssert.Contains("controller's tip", MainMenu.WayProgress(QuestSetup.OtherWay.Corners, 0, 0f).line);
            StringAssert.Contains("in one hand", MainMenu.WayProgress(QuestSetup.OtherWay.Wand2, 0, 0f).line);
            Assert.AreEqual(("", ""), MainMenu.WayProgress(QuestSetup.OtherWay.None, 0, 0f));
        }

        [Test]
        public void TheHeadsetCardsSixDots()
        {
            var all = MainMenu.HeadsetDots(true, 2, 2, HeadsetLinkStatus.CameraState.SeesBoard, true, true);
            CollectionAssert.AreEqual(new[] { "Headset", "Controllers 2 of 2", "Hands 2 of 2", "Camera", "Boundary set", "Linked to the board" },
                Array.ConvertAll(all, d => d.Words), "design v2: no wands, no base stations");
            Assert.IsTrue(Array.TrueForAll(all, d => d.Tone == UiTone.Safe));
            Assert.IsTrue(Array.TrueForAll(all, d => d.Fix.Length == 0));

            var chair = MainMenu.HeadsetDots(true, 0, 0, HeadsetLinkStatus.CameraState.Waiting, true, false);
            Assert.AreEqual(UiTone.Resting, chair[1].Tone);
            Assert.AreEqual(UiTone.Resting, chair[2].Tone);
            Assert.AreEqual(UiTone.Resting, chair[3].Tone);
            Assert.AreEqual(UiTone.Resting, chair[5].Tone);

            var some = MainMenu.HeadsetDots(false, 1, 1, HeadsetLinkStatus.CameraState.Off, false, false);
            Assert.AreEqual(UiTone.Caution, some[0].Tone);
            StringAssert.Contains("wake it", some[0].Fix);
            Assert.AreEqual("The headset camera sends no pictures: see Calibrate.", some[3].Fix);
            Assert.AreEqual(MainMenu.Section.Calibrate, some[3].Where, "its picture is on Calibrate");
            Assert.AreEqual(("No boundary", UiTone.Caution, "Set your boundary in the headset."), (some[4].Words, some[4].Tone, some[4].Fix));
            Assert.AreEqual(("Set", UiTone.Safe, MainMenu.BoundaryOutlineLine), MainMenu.BoundaryCard(true, true));
            Assert.AreEqual(("Set", UiTone.Safe, MainMenu.BoundaryOverCableLine), MainMenu.BoundaryCard(false, true));
            Assert.AreEqual(("To set", UiTone.Caution, "Set your boundary in the headset."), MainMenu.BoundaryCard(false, false));
            Assert.AreEqual(("Asking", UiTone.Resting, MainMenu.BoundaryAskingLine), MainMenu.BoundaryCard(false, null), "not told yet: a neutral chip, no fix");
            var unknown = MainMenu.HeadsetDots(true, 2, 2, HeadsetLinkStatus.CameraState.SeesBoard, null, true);
            Assert.AreEqual(("Boundary", UiTone.Resting, ""), (unknown[4].Words, unknown[4].Tone, unknown[4].Fix));
            QuestSetup.Reset();
            Assert.IsNull(QuestSetup.BoundaryKnown, "never told: unknown");
            Assert.IsFalse(QuestSetup.BoundaryMissing, "unknown is no fix");
            QuestSetup.SetHeadsetBoundary(true);
            Assert.IsTrue(QuestSetup.BoundarySet, "on in the headset: set, though no outline reached Unity");
            QuestSetup.SetHeadsetBoundary(false);
            Assert.IsTrue(QuestSetup.BoundaryMissing, "the headset says none: a fix");
            QuestSetup.SetBoundary(new[] { Vector2.zero, Vector2.right, Vector2.one });
            Assert.IsTrue(QuestSetup.BoundarySet, "an outline: set");
            QuestSetup.Reset();
            foreach (var d in some)
            {
                Assert.LessOrEqual(d.Fix.Length, 56, "short enough for Start VR's one-line rows: " + d.Fix);
                StringAssert.DoesNotContain("wand", d.Words.ToLowerInvariant());
            }
        }

        [Test]
        public void TheCalibratePagesWordsInVersionTwo()
        {
            Assert.AreEqual(("Sees the board · 24 of 24", UiTone.Safe), MainMenu.CameraChipCounted(HeadsetLinkStatus.CameraState.SeesBoard, 24, 24));
            Assert.AreEqual(("Part of the board · 9 of 24", UiTone.Caution), MainMenu.CameraChipCounted(HeadsetLinkStatus.CameraState.PartOfBoard, 9, 24));
            Assert.AreEqual(("No board", UiTone.Caution), MainMenu.CameraChipCounted(HeadsetLinkStatus.CameraState.NoBoard, 0, 24));
            Assert.AreEqual(("No board", UiTone.Caution), MainMenu.CameraChipCounted(HeadsetLinkStatus.CameraState.PartOfBoard, 0, 24), "no points read is no board");
            Assert.AreEqual(true, MainMenu.HeadsetReadNow(false, true), "the live link stands for a press that missed the board");
            Assert.AreEqual(false, MainMenu.HeadsetReadNow(false, false));
            Assert.IsNull(MainMenu.HeadsetReadNow(null, true), "reading");
            Assert.AreEqual(0.004f, MainMenu.HeadsetErrorNow(false, -1f, true, 0.004f), 1e-6f);
            Assert.AreEqual(0.009f, MainMenu.HeadsetErrorNow(true, 0.009f, true, 0.004f), 1e-6f);
            Assert.AreEqual("Look at the board and hold still · 10 s", WandsCalibration.LookLine(0f));
            Assert.AreEqual("Look at the board and hold still · 3 s", WandsCalibration.LookLine(7.2f));
            Assert.AreEqual(WandsCalibration.QuestStarted, WandsCalibration.LookLine(10.5f));
            var two = System.TimeSpan.FromMinutes(2);
            Assert.AreEqual(("To the board, 0.9 cm, 2 min ago. The posture service sees the same head (0.3 cm).", "Linked", UiTone.Safe),
                MainMenu.HeadsetLinkCard(true, false, 0.009f, two, true, 0.003f));
            Assert.AreEqual(("The headset and the posture service disagree by 4.2 cm: look at the board, or calibrate again.", "Check link", UiTone.Caution),
                MainMenu.HeadsetLinkCard(true, false, 0.009f, two, false, 0.042f));
            Assert.AreEqual((MainMenu.LinkWaitingLine, "Look at board", UiTone.Accent), MainMenu.HeadsetLinkCard(false, false, -1f, two, null, float.NaN));
            Assert.AreEqual(("To the board, 0.9 cm, 2 min ago. " + MainMenu.LinkCheckingLine, "Linked", UiTone.Safe), MainMenu.HeadsetLinkCard(true, false, 0.009f, two, null, float.NaN));
            Assert.AreEqual("Checking that the posture service sees the same head.", MainMenu.LinkCheckingLine);

            Assert.AreEqual("Where two or more cameras see you, inside the headset's boundary: 2.5 by 2.0 m.", MainMenu.TrainingAreaLine(new Vector2(2.5f, 2f), true));
            Assert.AreEqual("Where two or more cameras see you: 2.5 by 2.0 m.", MainMenu.TrainingAreaLine(new Vector2(2.5f, 2f), false));
            Assert.AreEqual(("Ready", UiTone.Safe), MainMenu.QuestRoomWord(true, false, true, true, true), "all four cards ready");
            Assert.AreEqual(("No link", UiTone.Accent), MainMenu.QuestRoomWord(false, false, true, true, true), "as Calibrate's chip");
            Assert.AreEqual(("No link", UiTone.Accent), MainMenu.QuestRoomWord(false, false, false, false, false), "no link first");
            Assert.AreEqual(("1 to fix", UiTone.Caution), MainMenu.QuestRoomWord(true, false, false, true, true), "the boundary not set");
            Assert.AreEqual(("1 to fix", UiTone.Caution), MainMenu.QuestRoomWord(true, true, true, true, true), "the link to check");
            Assert.AreEqual(("2 to fix", UiTone.Caution), MainMenu.QuestRoomWord(true, true, false, true, true));
            Assert.AreEqual(("Not checked", UiTone.Resting), MainMenu.QuestRoomWord(true, false, true, false, true), "no training area yet");
            Assert.AreEqual((MainMenu.LookingWords, UiTone.Accent), MainMenu.CameraChipCounted(HeadsetLinkStatus.CameraState.Waiting, 0, 24, true), "a picture before its reading");
            Assert.AreEqual(("No picture yet", UiTone.Resting), MainMenu.CameraChipCounted(HeadsetLinkStatus.CameraState.Waiting, 0, 24, false));
            Assert.AreEqual(("All of the board", UiTone.Safe), MainMenu.RoomCameraChip(true, true, null));
            Assert.AreEqual(("Part of it", UiTone.Caution), MainMenu.RoomCameraChip(true, false, null));
            Assert.AreEqual(("Kept, 10:36", UiTone.Resting), MainMenu.RoomCameraChip(false, false, new DateTime(2026, 12, 2, 10, 36, 0)));

            var rows = MainMenu.QuestRows(true, 0.009f, "", 3, 3, true, 2, true, new DateTime(2026, 12, 2, 14, 2, 0));
            Assert.AreEqual(5, rows.Length);
            Assert.AreEqual(("0.9 cm", "within 2 cm", true), rows[0]);
            Assert.AreEqual(("3 of 3", "same reading", true), rows[1]);
            Assert.AreEqual(("3 of 3", "from the board", true), rows[2]);
            Assert.AreEqual(("2 of 3", "optional", true), rows[3], "optional: never a fault");
            Assert.AreEqual(("14:02", "saved", true), rows[4]);
            var notRead = MainMenu.QuestRows(false, -1f, "Only part of the board was in view (9 of 24 points).", 3, 3, true, 0, true, null);
            Assert.AreEqual(("not read", "part in view", false), notRead[0]);

            var ok = MainMenu.QuestResultWords(true, 0.009f, "");
            Assert.AreEqual(("Calibrated", "The headset is linked to the board. The room cameras are placed.", false), ok);
            var no = MainMenu.QuestResultWords(false, -1f, "Only part of the board was in view (9 of 24 points). Look at its middle, with all of it in view, and press again.");
            Assert.AreEqual("The headset did not read the board", no.heading);
            Assert.AreEqual("Only part of the board was in view (9 of 24 points). Look at its middle, with all of it in view, and press again. The room cameras are placed.", no.line);
            Assert.IsTrue(no.warned);
        }

        [Test]
        public void StartVrsRowsInVersionTwo()
        {
            var linked = MainMenu.StartRowsV2(true, "14:02");
            CollectionAssert.AreEqual(new[] { "Headset linked", "Take the headset", "Controllers or hands" }, Array.ConvertAll(linked, r => r.title));
            Assert.AreEqual(("It saw the board at 14:02 and linked itself.", "Done"), (linked[0].line, linked[0].chip));
            Assert.AreEqual("Point and press, or pinch. Set the controllers down before a try.", linked[2].line);
            var not = MainMenu.StartRowsV2(false, "");
            Assert.AreEqual("Next", not[0].chip);
            Assert.AreEqual("", not[1].chip);
            Assert.AreEqual("Change any time with Real room on the panel.", MainMenu.QuestOrHeadset);
        }

        [Test]
        public void TheTrackingSpaceThroughTheLink()
        {
            var matched = MainMenu.QuestSpaceFact(true, "", true, true, 0.003f, 0.1f);
            Assert.AreEqual("The headset and the cameras agree through the board (0.3 cm, 0.1°).", matched.line);
            Assert.AreEqual(("Ready", UiTone.Safe), (matched.chip, matched.tone));
            var off = MainMenu.QuestSpaceFact(true, "", true, false, 0.042f, 0.8f);
            Assert.AreEqual("The headset and the cameras disagree by 4.2 cm: calibrate again.", off.line);
            Assert.AreEqual(UiTone.Caution, off.tone);
            Assert.AreEqual("Checked once the headset is linked: calibrate with the board.", MainMenu.QuestSpaceFact(false, "", false, false, float.NaN, float.NaN).line);
            foreach (var reason in new[] { "no head", "not worn", "no link", "old link" })
                Assert.AreEqual("Not checked", MainMenu.QuestSpaceFact(true, reason, true, true, 0f, 0f).chip, reason);
            StringAssert.Contains("earlier start", MainMenu.QuestSpaceFact(true, "old link", true, true, 0f, 0f).line);
            var bad = MainMenu.QuestSpaceFact(true, "bad link", true, true, 0f, 0f);
            Assert.AreEqual(("Off", UiTone.Caution), (bad.chip, bad.tone));
        }

        [Test]
        public void StartVrsThreeRows()
        {
            var before = MainMenu.StartRows(false);
            Assert.AreEqual(3, before.Length);
            Assert.AreEqual("Calibrate with the board", before[0].title);
            Assert.AreEqual("Next", before[0].chip);
            Assert.AreEqual("Take the headset", before[1].title);
            Assert.AreEqual("From its chair, put it on at STAND. The training appears when you press Start VR.", before[1].line);
            Assert.AreEqual("", before[1].chip, "the headset waits for the calibration");
            Assert.AreEqual("Controllers for the panel", before[2].title);
            Assert.AreEqual("Set them down before a try: your hands lift the box.", before[2].line);
            var after = MainMenu.StartRows(true);
            Assert.AreEqual(("Done", UiTone.Safe), (after[0].chip, after[0].tone));
            Assert.AreEqual("Next", after[1].chip);
            foreach (var r in before) StringAssert.DoesNotContain("wand", (r.title + r.line).ToLowerInvariant());
        }

        [Test]
        public void ThePanelsTrackingChipAsksForTheBox()
        {
            HeadsetLinkStatus.Reset();
            var body = ("Tracking you", UiTone.Safe);
            Assert.AreEqual(body, TrainerTablet.QuestBodyChip(body), "the VIVE version is as before");
            HeadsetLinkStatus.Active = true;
            HeadsetLinkStatus.SetSpace("room a");
            Assert.AreEqual(("Look at the board", UiTone.Accent), TrainerTablet.QuestBodyChip(body), "no link in this headset room yet");
            HeadsetLinkStatus.SetLink(LinkIn("room a", "board"), Clock);
            Assert.AreEqual(body, TrainerTablet.QuestBodyChip(body), "linked: the body's own chip");
            for (int i = 0; i < 3; i++) HeadsetLinkStatus.Refused();
            Assert.AreEqual(("Check the link", UiTone.Caution), TrainerTablet.QuestBodyChip(body));
            HeadsetLinkStatus.Reset();
        }

        [Test]
        public void TheRealRoomSwitchTellsItsListeners()
        {
            QuestSetup.Reset();
            bool? told = null;
            void Heard(bool on) => told = on;
            QuestSetup.RealRoomChanged += Heard;
            try
            {
                Assert.IsTrue(QuestSetup.RealRoom, "on by default");
                int v = QuestSetup.Version;
                QuestSetup.SetRealRoom(false);
                Assert.AreEqual(false, told);
                Assert.Greater(QuestSetup.Version, v);
                told = null;
                QuestSetup.SetRealRoom(false);
                Assert.IsNull(told, "only a change is told");
            }
            finally
            {
                QuestSetup.RealRoomChanged -= Heard;
                QuestSetup.Reset();
            }
        }

        [Test]
        public void TheOtherWaysProgressIsKeptInBounds()
        {
            QuestSetup.SetWay(QuestSetup.OtherWay.Corners, 7, 0f, "");
            Assert.AreEqual(QuestSetup.CornersAll, QuestSetup.CornersDone);
            QuestSetup.SetWay(QuestSetup.OtherWay.Wand2, 0, 14f, "");
            Assert.AreEqual(QuestSetup.WaveAll, QuestSetup.WaveSeconds);
            QuestSetup.SetHeadset(true, 5, 72f);
            Assert.AreEqual(2, QuestSetup.Hands);
            QuestSetup.Reset();
        }

        [Test]
        public void TheCameraIsWantedForAWhileAndTheMessageKept()
        {
            QuestSetup.Reset();
            Assert.IsFalse(QuestSetup.CameraWanted, "the camera runs only when wanted");
            QuestSetup.WantCamera(2f);
            Assert.IsTrue(QuestSetup.CameraWanted);
            float until = QuestSetup.CameraWantedUntil;
            QuestSetup.WantCamera(0.5f);
            Assert.AreEqual(until, QuestSetup.CameraWantedUntil, 1e-4f, "a shorter want never cuts a longer one");
            int v = QuestSetup.Version;
            QuestSetup.SetCameraMessage("no headset session: test pattern");
            Assert.Greater(QuestSetup.Version, v);
            bool backed = false;
            void Back() => backed = true;
            QuestSetup.Back += Back;
            QuestSetup.AskBack();
            QuestSetup.Back -= Back;
            Assert.IsTrue(backed, "B or Y reaches the panel");
            QuestSetup.Reset();
            Assert.IsFalse(QuestSetup.CameraWanted);
            Assert.AreEqual("", QuestSetup.CameraMessage);
        }

        [Test]
        public void VirtualBoxesTakeTheQuestsBareHands()
        {
            bool Quest(bool left, out Vector3 p)
            {
                p = left ? new Vector3(-0.2f, 1f, 0.4f) : Vector3.zero;
                return left;
            }
            bool Body(bool left, out Vector3 p)
            {
                p = new Vector3(9f, 9f, 9f);
                return true;
            }
            Assert.IsTrue(HandHeldObjects.HandsNow(Quest, Body, false, out var l, out var r), "the Quest's hands, hands only or not");
            Assert.IsTrue(l.Seen);
            Assert.AreEqual(new Vector3(-0.2f, 1f, 0.4f), l.P);
            Assert.IsFalse(r.Seen, "a hand with a controller lifts nothing");
            Assert.IsTrue(HandHeldObjects.HandsNow(Quest, Body, true, out l, out _));
            Assert.AreEqual(new Vector3(-0.2f, 1f, 0.4f), l.P, "never the body's while the Quest gives hands");
            Assert.IsTrue(HandHeldObjects.HandsNow(null, Body, true, out l, out r), "the VIVE version: the body's hands in hands only");
            Assert.AreEqual(new Vector3(9f, 9f, 9f), l.P);
            Assert.IsFalse(HandHeldObjects.HandsNow(null, Body, false, out l, out r), "and none with the wands in hand");
            Assert.IsFalse(HandHeldObjects.HandsNow(null, null, true, out l, out r));
            Assert.IsFalse(l.Seen || r.Seen);
        }

        [Test]
        public void TheQuestPressNeedsNoWands()
        {
            var board = new BoardResult
            {
                saved = true,
                cameras = new[]
                {
                    new BoardCamera { name = "Kinect colour", source = "kinect:colour", found = true },
                    new BoardCamera { name = "Galaxy Note9", source = "phone:1", found = true },
                },
            };
            Assert.AreEqual("Calibrated.", WandsCalibration.QuestOutcome(board, "", out var tone, out bool placed));
            Assert.IsTrue(placed);
            Assert.AreEqual(UiTone.Safe, tone);
            board.cameras[1].found = false;
            StringAssert.Contains("Galaxy Note9 did not find the board", WandsCalibration.QuestOutcome(board, "", out tone, out placed));
            Assert.IsTrue(placed, "the others were placed");
            board.cameras[0].found = false;
            StringAssert.StartsWith("The Kinect did not find the board", WandsCalibration.QuestOutcome(board, "", out tone, out placed));
            Assert.IsFalse(placed);
            StringAssert.StartsWith("The cameras did not read the board", WandsCalibration.QuestOutcome(null, "", out tone, out placed));
            foreach (var line in new[] { WandsCalibration.QuestStarted, MainMenu.QuestCalibrateLine, MainMenu.QuestStageLine, MainMenu.QuestCalibrateTab })
                StringAssert.DoesNotContain("wand", line.ToLowerInvariant());
        }

        // The menu's maps put a camera where the game draws it
        [Test]
        public void TheMapsPutTheCamerasWhereTheGameDrawsThem()
        {
            var room = new GameObject("Board Room").transform;
            var twin = new GameObject("Twin Parent").transform;
            var sensor = new GameObject("Sensor").transform;
            try
            {
                room.SetPositionAndRotation(new Vector3(1.2f, 0f, -0.7f), Quaternion.Euler(0f, 35f, 0f));
                twin.SetPositionAndRotation(new Vector3(-0.4f, 0.1f, 2.3f), Quaternion.Euler(0f, -110f, 0f));
                sensor.SetParent(twin, false);
                var pose = new Vector3(0.3f, 1.4f, 1.9f);
                sensor.localPosition = pose;
                var onMap = MainMenu.RoomPoint(room, twin, pose);
                var drawn = room.InverseTransformPoint(sensor.position);
                Assert.AreEqual(drawn.x, onMap.x, 1e-4f, "x as the game draws it");
                Assert.AreEqual(drawn.z, onMap.z, 1e-4f, "z as the game draws it");
                // The pose alone is not where the game draws it while the frames differ
                Assert.Greater((new Vector2(pose.x, pose.z) - new Vector2(drawn.x, drawn.z)).magnitude, 0.5f);
                Assert.AreEqual(pose, MainMenu.RoomPoint(null, null, pose), "without a rig: the pose as it is");

                var phone = new GameObject("Camera").transform;
                phone.SetParent(sensor, false);
                var at = new Vector3(-0.6f, 1.5f, 2.4f);
                phone.localPosition = at;
                var st = new CameraStands.Stand { Root = sensor, Pose = new Pose(at, Quaternion.identity) };
                var phoneDrawn = room.InverseTransformPoint(phone.position);
                var phoneOnMap = MainMenu.StandOnMap(room, st);
                Assert.AreEqual(phoneDrawn.x, phoneOnMap.x, 1e-4f, "the phone's x as the game draws it");
                Assert.AreEqual(phoneDrawn.z, phoneOnMap.z, 1e-4f, "the phone's z as the game draws it");
                Assert.Greater((phoneOnMap - room.InverseTransformPoint(sensor.position)).magnitude, 1f, "not the stand's root");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(sensor.gameObject);
                UnityEngine.Object.DestroyImmediate(twin.gameObject);
                UnityEngine.Object.DestroyImmediate(room.gameObject);
            }
        }

        [Test]
        public void TheQuestWordsAreProductText()
        {
            var words = new System.Collections.Generic.List<string>
            {
                MainMenu.QuestCalibrateLine, MainMenu.QuestStartLine, MainMenu.QuestStageLine, MainMenu.WakeHeadset, MainMenu.OtherWaysTitle, MainMenu.QuestStartAnyway,
                SetupSign.Title, SetupSign.Line, TrainerTablet.RealRoomWords,
                QuestControllerHelp.BackRight, QuestControllerHelp.BackLeft, QuestControllerHelp.TriggerWords, QuestControllerHelp.GripWords,
                QuestControllerHelp.ThumbstickWords, QuestControllerHelp.MenuWords, QuestControllerHelp.MetaWords,
                TrainerTablet.ControlsTitle, TrainerTablet.ControlsTryLine, TrainerTablet.GotItWords, TrainerTablet.ShowGuideWords,
                MainMenu.QuestResultSentence("", false, -1f), MainMenu.QuestOrHeadset, MainMenu.StartArWords, MainMenu.StartVrWords,
                MainMenu.StartArLine, MainMenu.StartVrLine, WandsCalibration.QuestStarted, VrCalibration.ReaderMissing, UiCopy.HeadsetNotConnected,
            };
            words.AddRange(MainMenu.QuestViewWords);
            var vive = new System.Text.RegularExpressions.Regex(@"steam\s*vr|base[ -]?stations?|\bwands?\b|trackpad", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            foreach (var w in words)
            {
                Assert.IsNotEmpty(w);
                foreach (var banned in new[] { "TBA", "TODO", "week" })
                    StringAssert.DoesNotContain(banned, w, w);
                Assert.IsFalse(vive.IsMatch(w), "VIVE words: " + w);
            }
        }
    }
}
