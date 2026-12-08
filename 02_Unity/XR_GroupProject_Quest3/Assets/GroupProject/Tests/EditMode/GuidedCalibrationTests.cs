using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // The guided calibration and the system check, without the services
    public class GuidedCalibrationTests
    {
        // The skeleton service's GET /cameras, as its interface describes it
        const string Cameras = @"{""t"": 1795560000.0, ""cameras"": [
  {""name"": ""Galaxy Note9"", ""source"": ""phone:5fbeb886"", ""state"": ""not connected"", ""detected"": false,
   ""reason"": ""Its camera page isn't open, or Start camera isn't pressed."",
   ""fix"": ""Open https://192.168.1.104:8443 on the phone and press Start camera."",
   ""fps"": 0.0, ""delay_ms"": -1, ""placed_by"": """", ""fit_cm"": -1.0, ""board"": null},
  {""name"": ""Kinect colour"", ""source"": ""kinect:color"", ""state"": ""detected"", ""detected"": true, ""reason"": """", ""fix"": """",
   ""fps"": 9.7, ""delay_ms"": 42, ""placed_by"": ""board"", ""fit_cm"": 1.4,
   ""board"": {""corners"": 24, ""of"": 24, ""codes"": 17, ""seen"": true, ""whole"": true, ""fix"": """"}},
  {""name"": ""Kinect"", ""source"": ""kinect:body"", ""state"": ""detected"", ""detected"": true, ""reason"": """", ""fix"": """",
   ""fps"": 30.0, ""delay_ms"": 0, ""placed_by"": """", ""fit_cm"": -1.0, ""board"": null}]}";

        // The camera service's GET /boards
        const string Boards = @"{""cameras"": [
  {""n"": 1, ""name"": ""iphone 13 promax"", ""source"": ""phone:abc"", ""points"": 18, ""points_of"": 92, ""corners"": 4, ""corners_of"": 24,
   ""codes"": 3, ""codes_of"": 17, ""seen"": true, ""readable"": false, ""whole"": false, ""off_edges"": [],
   ""message"": ""The board reader finds only 18 of 92 board points (it needs 30 and a clear view): part may be hidden, or the board is too far or too steep."",
   ""fix"": ""Move the board toward the middle of this camera's view."", ""size"": [1920, 1080], ""age_s"": 0.4},
  {""n"": 2, ""name"": ""Galaxy Note9"", ""source"": ""phone:5fbeb886"", ""points"": 52, ""points_of"": 92, ""corners"": 22, ""corners_of"": 24,
   ""codes"": 8, ""codes_of"": 17, ""seen"": true, ""readable"": true, ""whole"": false, ""off_edges"": [""left""],
   ""message"": ""The board runs off the picture's left edge (52 of 92 board points; the board reader can still read it)."",
   ""fix"": ""Move the board toward the middle of this camera's view."", ""size"": [1080, 1920], ""age_s"": 0.3},
  {""n"": 3, ""name"": ""Kinect colour"", ""source"": ""kinect:color"", ""points"": 72, ""points_of"": 92, ""corners"": 24, ""corners_of"": 24,
   ""codes"": 12, ""codes_of"": 17, ""seen"": true, ""readable"": true, ""whole"": true, ""off_edges"": [],
   ""message"": ""The board reader can read the board: 72 of 92 board points."", ""fix"": """", ""size"": [1920, 1080], ""age_s"": 0.2}]}";

        static SensorRow Phone(string state, string placedBy = "", float fit = -1f, BoardInView board = null, string reason = "", string fix = "") => new SensorRow
        {
            Name = "iphone 13 promax", Source = "phone:abc", State = state, Detected = state == "detected", PlacedBy = placedBy, FitCm = fit, Board = board,
            Reason = reason, Fix = fix,
        };

        static BoardInView Whole => new BoardInView { Corners = 24, Of = 24, Seen = true, Whole = true, Readable = true };
        static BoardInView QuickCutOff => new BoardInView { Corners = 18, Of = 24, Seen = true, Fix = "The board isn't fully in view of this camera." };

        static BoardView Live(bool readable, int points, bool whole = false, params string[] offEdges) => new BoardView
        {
            Name = "iphone 13 promax", Source = "phone:abc", Points = points, Readable = readable, Whole = whole, Seen = points > 0, OffEdges = offEdges, AgeSeconds = 0.3f,
            Message = readable ? (offEdges.Length > 0 ? $"The board runs off the picture's {offEdges[0]} edge ({points} of 92 board points; the board reader can still read it)."
                    : $"The board reader can read the board: {points} of 92 board points.")
                : $"The board reader finds only {points} of 92 board points (it needs 30 and a clear view): part may be hidden, or the board is too far or too steep.",
            Fix = readable && offEdges.Length == 0 ? "" : "Move the board toward the middle of this camera's view.",
        };

        static BoardResult Read(bool found, params string[] names)
        {
            var cams = new List<BoardCamera>();
            foreach (string n in names) cams.Add(new BoardCamera { name = n, source = n == "Kinect colour" ? "kinect:color" : n == "iphone 13 promax" ? "phone:abc" : "", found = found, height_m = 1.2f });
            return new BoardResult { saved = true, message = "Board read.", cameras = cams.ToArray() };
        }

        static CameraContext Ctx(RoomLink link = RoomLink.Current, BoardResult read = null, float age = -1f, BoardView live = null, float touch = -1f, RunningSteps running = default) =>
            new CameraContext
            {
                Room = link, Read = read, ReadAgeSeconds = age, Live = live != null ? new List<BoardView> { live } : null,
                TouchCm = touch >= 0f ? (Func<string, float>)(_ => touch) : null, Running = running,
            };

        static SensorProgress Cam(SensorRow r, CameraContext c = null) => SensorStatus.Camera(r, c ?? Ctx());

        // reading the services

        [Test]
        public void TheServicesCameraRowsAreRead()
        {
            var rows = SensorStatus.ParseCameras(Cameras);
            Assert.IsNotNull(rows);
            Assert.AreEqual(3, rows.Count);
            Assert.IsTrue(rows[0].IsPhone);
            Assert.IsNull(rows[0].Board, "a null board stays null");
            Assert.AreEqual("not connected", rows[0].State);
            Assert.IsTrue(rows[1].IsKinectColour);
            Assert.AreEqual(1.4f, rows[1].FitCm, 1e-4f);
            Assert.IsTrue(rows[1].Board.Whole);
            Assert.IsFalse(rows[1].Board.Checked, "an older service's quick count is not the board reader's");
            Assert.AreEqual(24, rows[1].Board.Of);
            Assert.AreEqual(17, rows[1].Board.Codes);
            Assert.IsTrue(rows[2].IsKinectBody, "the Kinect comes last");
            Assert.IsNull(SensorStatus.ParseCameras("not json"));
            Assert.AreEqual("https://192.168.1.104:8443", SensorStatus.AddressIn(rows[0].Fix));
            Assert.AreEqual(rows[0].Fix, UiCopy.Clean(rows[0].Fix), "the address survives the cleaning of the service's words");
        }

        [Test]
        public void TheServicesCheckedBoardIsReadInBothShapes()
        {
            const string first = @"{""cameras"": [{""name"": ""Kinect colour"", ""source"": ""kinect:color"", ""state"": ""detected"",
  ""board"": {""checked"": true, ""points"": 80, ""corners"": 80, ""of"": 92, ""seen"": true, ""readable"": true, ""whole"": true,
  ""fix"": """"}}]}";
            var b = SensorStatus.ParseCameras(first)[0].Board;
            Assert.IsTrue(b.Checked);
            Assert.AreEqual(80, b.Points);
            Assert.AreEqual(92, b.PointsOf);
            Assert.IsTrue(b.Readable);
            Assert.AreEqual("80 of 92 board points", SensorStatus.NowInView(null, b).Count, "never \"80 of 92 corners\"");

            const string evening = @"{""cameras"": [{""name"": ""Galaxy Note9"", ""source"": ""phone:5fbeb886"", ""state"": ""detected"",
  ""placed_by"": """", ""board"": {""checked"": true, ""points"": 52, ""points_of"": 92, ""of"": 92, ""corners"": 22, ""corners_of"": 24,
  ""codes"": 8, ""codes_of"": 17, ""seen"": true, ""readable"": true, ""whole"": false, ""off_edges"": [""left""],
  ""message"": ""The board runs off the picture's left edge (52 of 92 board points; the board reader can still read it)."",
  ""fix"": ""The board runs off the picture's left edge (52 of 92 board points; the board reader can still read it). Move the board or turn the camera.""}}]}";
            var row = SensorStatus.ParseCameras(evening)[0];
            b = row.Board;
            Assert.AreEqual(22, b.Corners);
            Assert.AreEqual(24, b.CornersOf);
            Assert.AreEqual(52, b.Points);
            Assert.AreEqual(92, b.PointsOf);
            Assert.IsTrue(b.Readable);
            Assert.IsFalse(b.Whole);
            CollectionAssert.AreEqual(new[] { "left" }, b.OffEdges);
            var now = SensorStatus.NowInView(null, b);
            Assert.AreEqual("52 of 92 board points", now.Count);
            Assert.AreEqual("Move the board or turn the camera.", now.Fix, "the service's fix less its message, which is the reason");
            Assert.IsTrue(SensorStatus.RunsOff(now));

            var line = Cam(row, Ctx(RoomLink.None));
            Assert.AreEqual(CameraState.NotPlaced, line.Camera);
            Assert.AreEqual("Board in view, runs off the left edge", line.Status);
            Assert.AreEqual("Read the board, or move it inward first.", line.Fix);
            row.PlacedBy = "board";
            row.FitCm = 1.2f;
            var placed = Cam(row);
            Assert.AreEqual(CameraState.Checked, placed.Camera, "a board running off an edge does not hold the camera's placed state");
            StringAssert.DoesNotContain("runs off", placed.Status);

            // A service without the board reader
            const string old = @"{""cameras"": [{""name"": ""a"", ""source"": ""phone:a"", ""state"": ""detected"", ""board"": {""checked"": false, ""points"": -1, ""of"": 92, ""readable"": false, ""whole"": false}}]}";
            Assert.IsNull(SensorStatus.NowInView(null, SensorStatus.ParseCameras(old)[0].Board));
        }

        [Test]
        public void TheBoardCountsAreRead()
        {
            var boards = SensorStatus.ParseBoards(Boards);
            Assert.AreEqual(3, boards.Count);
            Assert.AreEqual(1, boards[0].N);
            Assert.AreEqual("phone:abc", boards[0].Source);
            Assert.AreEqual(18, boards[0].Points);
            Assert.AreEqual(92, boards[0].PointsOf);
            Assert.AreEqual(4, boards[0].Corners);
            Assert.AreEqual(24, boards[0].CornersOf);
            Assert.IsFalse(boards[0].Readable);
            Assert.AreEqual(1920, boards[0].Width);
            Assert.AreEqual(0.4f, boards[0].AgeSeconds, 1e-4f);
            Assert.IsTrue(boards[1].Readable);
            Assert.IsFalse(boards[1].Whole);
            CollectionAssert.AreEqual(new[] { "left" }, boards[1].OffEdges);
            Assert.AreEqual("The board reader can read the board: 72 of 92 board points.", boards[2].Message);
            Assert.AreSame(boards[2], SensorStatus.LiveFor(boards, "kinect:color", ""));
            Assert.AreSame(boards[1], SensorStatus.LiveFor(boards, "", "galaxy note9"), "by name when the source is not given");
            Assert.IsNull(SensorStatus.ParseBoards("not json"));
            Assert.IsNull(SensorStatus.ParseBoards("{\"error\": \"not found\"}"), "an answer without cameras says nothing");
            var older = SensorStatus.ParseBoards("{\"cameras\": [{\"name\": \"a\", \"points\": 40, \"whole\": true}]}");
            Assert.IsTrue(older[0].Readable);
        }

        [Test]
        public void TheSelfTestIsRead()
        {
            const string json = @"{""t"": 1.0, ""ok"": true, ""message"": ""The posture model works."",
 ""model"": {""ok"": true, ""picture"": ""reference"", ""persons"": 1, ""joints_found"": 24, ""joints_expected"": 24, ""total_ms"": 120.0, ""message"": ""works""},
 ""gpu"": {""name"": ""NVIDIA GeForce RTX 4070 Ti""}, ""live"": {""frames"": true, ""delay_ms"": 85, ""body"": ""combined_vr""}, ""cameras"": []}";
            var t = SensorStatus.ParseSelfTest(json);
            Assert.IsTrue(t.ModelOk);
            Assert.AreEqual(24, t.JointsFound);
            Assert.AreEqual(120f, t.TotalMs, 1e-3f);
            Assert.AreEqual(85f, t.DelayMs, 1e-3f);
            Assert.AreEqual("NVIDIA GeForce RTX 4070 Ti", t.Gpu);
            Assert.IsTrue(SensorStatus.ParseAnswer(@"{""ok"": true, ""message"": ""Kept.""}", out string m));
            Assert.AreEqual("Kept.", m);
        }

        // one camera's line

        [Test]
        public void ErrorBandsChangeAtTwoAndFiveCentimetres()
        {
            Assert.AreEqual(UiTone.Safe, SensorStatus.Band(0f));
            Assert.AreEqual(UiTone.Safe, SensorStatus.Band(1.99f));
            Assert.AreEqual(UiTone.Caution, SensorStatus.Band(2f), "2 cm is caution");
            Assert.AreEqual(UiTone.Caution, SensorStatus.Band(5f), "5 cm is still caution");
            Assert.AreEqual(UiTone.High, SensorStatus.Band(5.01f), "over 5 cm is high");
            var far = Cam(Phone("detected", "board", 8.2f, Whole));
            Assert.AreEqual(UiTone.High, far.Tone);
            Assert.IsTrue(far.PlaceAgain, "over 5 cm the row offers Place again");
            Assert.AreEqual("Place it again.", far.Fix);
            Assert.IsFalse(Cam(Phone("detected", "board", 4.9f, Whole)).PlaceAgain);
        }

        [Test]
        public void ACamerasLineFollowsTheOrder()
        {
            var off = Cam(Phone("not connected", reason: "Its camera page isn't open, or it isn't on the laptop's network.",
                fix: "Open https://192.168.1.104:8443 on the phone, on the laptop's network, and press Start camera."));
            Assert.AreEqual(CameraState.NotConnected, off.Camera);
            Assert.IsTrue(off.NotSeen);
            Assert.AreEqual(HelpKind.Phone, off.Help);
            Assert.AreEqual("Not connected", off.Status);
            Assert.AreEqual("Open https://192.168.1.104:8443 on the phone, on the laptop's network, and press Start camera.", off.Fix, "shown as the service says it");
            CollectionAssert.AreEqual(new[] { SegmentLook.Problem, SegmentLook.Todo, SegmentLook.Todo, SegmentLook.Todo }, SensorStatus.Segments(off));
            var asking = Cam(Phone("waiting for permission", fix: "Tap Allow on the phone."));
            Assert.AreEqual(("Waiting for Allow on the phone", "Tap Allow on the phone."), (asking.Status, asking.Fix));

            var starting = Cam(Phone("starting"));
            Assert.AreEqual(CameraState.Waiting, starting.Camera);
            Assert.IsFalse(starting.NotSeen);
            Assert.AreEqual("Waiting to be seen", starting.Status);

            var none = Cam(Phone("no pictures", reason: "No new picture for 12 s."));
            Assert.AreEqual(CameraState.NoPictures, none.Camera);
            Assert.AreEqual("No pictures", none.Status);
            Assert.AreEqual("Keep the camera page in front on the phone, with the screen on.", none.Fix);

            var reading = Cam(Phone("detected"), Ctx(running: new RunningSteps { BoardReading = true }));
            Assert.AreEqual(CameraState.ReadingBoard, reading.Camera);
            Assert.AreEqual("Reading the board", reading.Status);

            var missed = Cam(Phone("detected"), Ctx(RoomLink.None, Read(false, "iphone 13 promax"), 60f));
            Assert.AreEqual(CameraState.BoardNotInView, missed.Camera);
            Assert.AreEqual("Board not in view", missed.Status);
            Assert.AreEqual("The last board reading did not find the board in its picture.", missed.Reason);
            Assert.AreEqual("Stand the board so all 35 squares show, then read the board again.", missed.Fix);

            Assert.AreEqual(("Not placed yet", CameraState.NotPlaced), (Cam(Phone("no person in view"), Ctx(RoomLink.None)).Status, Cam(Phone("no person in view"), Ctx(RoomLink.None)).Camera),
                "nobody in its picture still counts as seen");
            var placing = Cam(Phone("detected"), Ctx(RoomLink.None, Read(true, "iphone 13 promax"), 5f));
            Assert.AreEqual(CameraState.Placing, placing.Camera);
            Assert.AreEqual("Placing from the board", placing.Status);
            Assert.AreEqual("Board read, not placed", Cam(Phone("detected"), Ctx(RoomLink.None, Read(true, "iphone 13 promax"), 120f)).Status);

            var notInRoom = Cam(Phone("detected", "board", 1.4f), Ctx(RoomLink.None));
            Assert.AreEqual(CameraState.NotInRoom, notInRoom.Camera);
            Assert.AreEqual(KinectTwin.NotInRoomText, notInRoom.Status);
            Assert.AreEqual(SensorStatus.RoomFix, notInRoom.Fix);
            Assert.AreEqual(2, notInRoom.Step, "placed relative to the Kinect, not yet in your room");
            CollectionAssert.AreEqual(new[] { SegmentLook.Done, SegmentLook.Done, SegmentLook.Current, SegmentLook.Todo }, SensorStatus.Segments(notInRoom));

            var inRoom = Cam(Phone("detected", "board"));
            Assert.AreEqual(CameraState.InRoom, inRoom.Camera);
            Assert.AreEqual("In your room", inRoom.Status);
            Assert.AreEqual("Touch its lens with the wand tip to check it.", inRoom.Fix);
            var touched = Cam(Phone("detected", "board"), Ctx(touch: 1.1f));
            Assert.AreEqual(CameraState.Checked, touched.Camera);
            Assert.AreEqual(4, touched.Step);
            Assert.AreEqual("Checked, within 1.1 cm", touched.Status);
            Assert.AreEqual(UiTone.Safe, touched.Tone);
            var fitted = Cam(Phone("detected", "board", 1.4f));
            Assert.AreEqual("Checked by the board, within 1.4 cm", fitted.Status);
            var loose = Cam(Phone("detected", "board", 12f));
            Assert.AreEqual(CameraState.InRoom, loose.Camera, "a fit past 10 cm is not a check");
            Assert.AreEqual("In your room, fit 12.0 cm", loose.Status);
            Assert.AreEqual("iPhone 13 Pro Max", fitted.Name, "the camera-service name, spelt as the makers do");
        }

        [Test]
        public void TheBoardReaderSavedEveryCameraButNoRoomLinkSaysNotInYourRoom()
        {
            var read = Read(true, "Kinect colour", "iphone 13 promax");
            var ctx = Ctx(RoomLink.None, read, 10f);
            var phone = Cam(Phone("detected", "board", 1.4f, QuickCutOff), ctx);
            var kinect = SensorStatus.Kinect(new SensorRow { Name = "Kinect", Source = "kinect:body", State = "detected", Detected = true },
                new SensorRow { Name = "Kinect colour", Source = "kinect:color", State = "detected", Detected = true, PlacedBy = "board", FitCm = 1.0f, Board = QuickCutOff }, ctx);
            foreach (var p in new[] { phone, kinect })
            {
                Assert.AreEqual(CameraState.NotInRoom, p.Camera, p.Name);
                Assert.AreEqual("Not in your room yet", p.Status);
                StringAssert.Contains("calibrate on the main menu", p.Fix.ToLowerInvariant());
                StringAssert.DoesNotContain("not in view", SensorStatus.RowLine(p).ToLowerInvariant());
                StringAssert.DoesNotContain("placed", SensorStatus.RowLine(p).ToLowerInvariant(), "never \"placed\" beside the twins' \"Not in your room yet\"");
            }
            StringAssert.StartsWith(KinectTwin.NotInRoomText, SensorStatus.RowLine(phone));
            StringAssert.Contains("Calibrate on the main menu", KinectTwin.NotInRoomTag);
            Assert.AreEqual("Not in your room yet. Calibrate on the main menu.", SensorStatus.RowLine(phone));
        }

        [Test]
        public void TheQuickCountNeverOverrulesAReadingThatFoundTheBoard()
        {
            var read = Read(true, "iphone 13 promax");
            var placing = Cam(Phone("detected", board: QuickCutOff), Ctx(RoomLink.None, read, 3f));
            Assert.AreEqual(CameraState.Placing, placing.Camera);
            var checkedCam = Cam(Phone("detected", "board", 1.4f, QuickCutOff), Ctx(RoomLink.Current, read, 300f));
            Assert.AreEqual(CameraState.Checked, checkedCam.Camera);
            var foundNowNot = Cam(Phone("detected", board: QuickCutOff), Ctx(RoomLink.None, read, 120f, Live(false, 18)));
            Assert.AreNotEqual(CameraState.BoardNotInView, foundNowNot.Camera);
            Assert.AreEqual("Board read, not placed", foundNowNot.Status);
            var quickOnly = Cam(Phone("detected", board: QuickCutOff), Ctx(RoomLink.None));
            Assert.AreEqual(CameraState.NotPlaced, quickOnly.Camera);
            Assert.AreEqual("Not placed yet", quickOnly.Status);
            Assert.AreNotEqual(HelpKind.BoardCutOff, quickOnly.Help);
            foreach (var p in new[] { placing, checkedCam, foundNowNot, quickOnly })
                StringAssert.DoesNotContain("not in view", SensorStatus.RowLine(p).ToLowerInvariant());
        }

        [Test]
        public void TheBoardIsOutOfViewOnlyByTheBoardReadersRule()
        {
            var notReadable = Cam(Phone("detected"), Ctx(RoomLink.None, live: Live(false, 18)));
            Assert.AreEqual(CameraState.BoardNotInView, notReadable.Camera);
            Assert.AreEqual("Board not in view: 18 of 92 board points", notReadable.Status);
            Assert.AreEqual("The board reader finds only 18 of 92 board points (it needs 30 and a clear view): part may be hidden, or the board is too far or too steep.", notReadable.Reason);
            Assert.AreEqual("Move the board toward the middle of this camera's view, then read the board.", notReadable.Fix);
            Assert.AreEqual("18 of 92 board points", notReadable.Live.Count);
            var readable = Cam(Phone("detected", board: QuickCutOff), Ctx(RoomLink.None, live: Live(true, 72, true)));
            Assert.AreEqual(("Board in view, not placed yet", "Read the board."), (readable.Status, readable.Fix));
            var stale = Live(false, 18);
            stale.AgeSeconds = 12f;
            Assert.AreEqual(CameraState.NotPlaced, Cam(Phone("detected"), Ctx(RoomLink.None, live: stale)).Camera);
            // The camera service not answering
            Assert.AreEqual(CameraState.BoardNotInView, Cam(Phone("detected"), Ctx(RoomLink.None, Read(false, "iphone 13 promax"), 30f)).Camera);
            var fixedNow = Cam(Phone("detected"), Ctx(RoomLink.None, Read(false, "iphone 13 promax"), 30f, Live(true, 70, true)));
            Assert.AreEqual(("Board in view now, not read", "Read the board again."), (fixedNow.Status, fixedNow.Fix));
            Assert.AreEqual(CameraState.BoardNotInView, Cam(Phone("detected"), Ctx(RoomLink.None, Read(true, "iphone 13 promax"), 4000f, Live(false, 18))).Camera);
            Assert.AreEqual(CameraState.Checked, Cam(Phone("detected", "board", 1.4f), Ctx(RoomLink.Current, null, -1f, Live(false, 0))).Camera);
        }

        [Test]
        public void TheThreeBoardJudgesAgree()
        {
            var service = new BoardInView { Checked = true, Points = 18, PointsOf = 92, Of = 92, Seen = true, Readable = false, Whole = false,
                Message = "The board reader finds only 18 of 92 board points (it needs 30 and a clear view): part may be hidden, or the board is too far or too steep." };
            var byBoards = Cam(Phone("detected"), Ctx(RoomLink.None, live: Live(false, 18)));
            var byService = Cam(Phone("detected", board: service), Ctx(RoomLink.None));
            var byBoth = Cam(Phone("detected", board: service), Ctx(RoomLink.None, live: Live(false, 18)));
            var byReader = Cam(Phone("detected"), Ctx(RoomLink.None, Read(false, "iphone 13 promax"), 10f));
            foreach (var p in new[] { byService, byBoth, byReader }) Assert.AreEqual(byBoards.Camera, p.Camera);
            Assert.AreEqual(byBoards.Status, byService.Status);
            Assert.AreEqual(byBoards.Reason, byService.Reason);
            service.Readable = true;
            service.Whole = true;
            service.Points = 72;
            var readableService = Cam(Phone("detected", board: service), Ctx(RoomLink.None));
            var readableBoards = Cam(Phone("detected"), Ctx(RoomLink.None, live: Live(true, 72, true)));
            Assert.AreEqual(readableBoards.Status, readableService.Status);
            Assert.AreEqual("Board in view, not placed yet", readableService.Status);
        }

        [Test]
        public void AStalePlacementSaysLookOrTouchAgain()
        {
            var stale = Cam(Phone("detected", "board", 1.4f), Ctx(RoomLink.Stale));
            Assert.AreEqual(CameraState.NotInRoom, stale.Camera);
            Assert.AreEqual(KinectTwin.NotInRoomText, stale.Status);
            StringAssert.Contains("calibrate again on the main menu", stale.Fix.ToLowerInvariant());
            Assert.AreEqual("Calibrate again on the main menu.", stale.Fix, "after the Kinect moved the board is read and the wands laid again");

            var vr = new VrPlacement { by = "board", quality_cm = 1.1f, stale = true };
            Assert.AreEqual(RoomLink.Stale, SensorStatus.EffectiveLink(RoomLink.Current, vr), "the service's stale flag counts before the trainer's file catches up");
            Assert.AreEqual(RoomLink.Current, SensorStatus.EffectiveLink(RoomLink.Current, new VrPlacement { by = "board" }));
            var room = SensorStatus.ForRoom(RoomLink.Stale, vr, "the Kinect moved", null, false, true, true, default);
            Assert.AreEqual(RoomState.Stale, room.Room);
            Assert.AreEqual("The Kinect moved", room.Status);
            Assert.AreEqual(SensorStatus.StaleFix, room.Fix);
            Assert.AreEqual("The room moved", SensorStatus.MovedLine("SteamVR's room moved in a way that cannot be told"));
            Assert.AreEqual("The Kinect or the room moved", SensorStatus.MovedLine(""));

            var problems = SensorStatus.HomeProblems(new List<SensorProgress> { stale }, RoomLink.Stale, "the Kinect moved");
            CollectionAssert.AreEqual(new[] { "The Kinect moved: calibrate again on the main menu." }, problems);
            StringAssert.Contains("calibrate again on the main menu", RoomAligner.StaleLine("the Kinect moved"));
        }

        [Test]
        public void TheNewCameraStatesAreShownWhereTheyBelong()
        {
            Assert.IsTrue(SensorStatus.Seen(Phone("outside the room")));
            Assert.IsTrue(SensorStatus.Seen(Phone("not recognised")));

            var outside = Cam(Phone("outside the room", "board", 1.4f, reason: "The person in view is outside SteamVR's boundary.", fix: "Come back inside the boundary."));
            Assert.AreEqual(CameraState.PersonNotFollowed, outside.Camera);
            Assert.AreEqual("You are outside the boundary", outside.Status);
            Assert.AreEqual("Come back inside the boundary.", outside.Fix);
            Assert.AreEqual(4, outside.Step, "it is still checked");
            Assert.AreEqual("", SensorStatus.HomeProblem(outside), "a person outside is not a sensor to fix");
            Assert.AreEqual(CameraState.NotPlaced, Cam(Phone("outside the room"), Ctx(RoomLink.None)).Camera, "before the room it does not matter");

            var other = Cam(Phone("someone else in view", "board", 1.4f, reason: "The person in view isn't the one wearing the headset (their head is 1.5 m from it).",
                fix: "The person wearing the headset should step into view."));
            Assert.AreEqual("The person in view isn't the one wearing the headset (their head is 1.5 m from it).", other.Reason);
            Assert.AreEqual("The person wearing the headset should step into view.", other.Fix);

            var doubt = Cam(Phone("not recognised", "board", 1.4f, reason: "The nearest head is 0.6 m from the headset.", fix: "Touch the board's corners and read the board again."));
            Assert.AreEqual(CameraState.NotRecognised, doubt.Camera);
            Assert.AreEqual(SensorStatus.NotRecognisedText, doubt.Status);
            Assert.AreEqual(SensorStatus.StaleFix, doubt.Fix);
            Assert.AreEqual(2, doubt.Step);
            Assert.AreEqual("Placement may be off: calibrate again on the main menu.", SensorStatus.HomeProblem(doubt));
            Assert.AreEqual(CameraState.NotInRoom, Cam(Phone("not recognised", "board", 1.4f), Ctx(RoomLink.None)).Camera, "no link at all comes first");
            var room = SensorStatus.ForRoom(RoomLink.Current, new VrPlacement { by = "board", check_cm = 1.2f }, "", null, true, true, true, default);
            Assert.AreEqual(RoomState.NotRecognised, room.Room, "the headset row says it too");
            Assert.AreEqual(SensorStatus.StaleFix, room.Fix);
        }

        [Test]
        public void TheKinectIsPlacedThroughItsColourCamera()
        {
            var rows = SensorStatus.ParseCameras(Cameras);
            var kinect = SensorStatus.Kinect(rows[2], rows[1], Ctx());
            Assert.AreEqual(4, kinect.Step);
            Assert.AreEqual("Checked by the board, within 1.4 cm", kinect.Status);
            var dark = SensorStatus.Kinect(new SensorRow { Name = "Kinect", Source = "kinect:body", State = "no frames", Reason = "No frames from the Kinect." }, null, Ctx());
            Assert.IsTrue(dark.NotSeen);
            Assert.AreEqual(HelpKind.Kinect, dark.Help);
            Assert.AreEqual("No frames from the Kinect.", dark.Reason);
            Assert.AreEqual("Not connected", dark.Status);
            Assert.IsTrue(SensorStatus.Kinect(null, null, Ctx()).Waiting, "nothing listed yet: waiting, not a problem");
            var body = new SensorRow { Name = "Kinect", Source = "kinect:body", State = "detected", Detected = true };
            Assert.AreEqual(CameraState.InRoom, SensorStatus.Kinect(body, null, Ctx()).Camera);
            Assert.AreEqual(CameraState.NotPlaced, SensorStatus.Kinect(body, null, Ctx(RoomLink.None)).Camera);
        }

        [Test]
        public void TheRoomLineFollowsTheOrder()
        {
            var placement = new VrPlacement { by = "board", quality_cm = 1.1f };
            SensorLine Room(RoomLink link, VrPlacement p = null, RoomAttempt last = null, bool tip = true, bool look = true, RunningSteps run = default) =>
                SensorStatus.ForRoom(link, p, "", last, false, tip, look, run);
            var none = Room(RoomLink.None);

            var reader = SensorStatus.Headset(false, false, false, false, true, true, none);
            Assert.AreEqual(RoomState.NotTracked, reader.Room);
            Assert.AreEqual(("No poses from the headset", "Wake the headset and connect it to this laptop."), (reader.Status, reader.Fix));
            Assert.AreEqual("Headset not tracked", SensorStatus.Headset(true, false, true, true, true, true, none).Status);
            var wand = SensorStatus.Headset(true, true, false, true, true, true, none);
            Assert.AreEqual(("Left wand not tracked", HelpKind.Wands), (wand.Status, wand.Help));
            var unworn = SensorStatus.Headset(true, true, true, true, false, true, none);
            Assert.AreEqual(RoomState.NotWorn, unworn.Room);
            Assert.AreEqual(HelpKind.NotWorn, unworn.Help);
            Assert.AreEqual("Put on the headset to look at the board.", unworn.Fix);
            Assert.AreEqual(RoomState.BoardNotInRoom, SensorStatus.Headset(true, true, true, true, false, false, Room(RoomLink.None, look: false)).Room,
                "after a look that failed the corners are touched instead, worn or not");
            var tip = Room(RoomLink.None, tip: false, look: false);
            Assert.AreEqual(RoomState.TipNotCalibrated, tip.Room);
            Assert.AreEqual("Calibrate the wand tip, then touch the board's corners.", tip.Fix);
            Assert.AreEqual(RoomState.BoardNotInRoom, none.Room);
            Assert.AreEqual((SensorStatus.BoardNotInRoomText, SensorStatus.RoomFix), (none.Status, none.Fix));
            var looking = Room(RoomLink.None, run: new RunningSteps { Looking = true, LookLine = "Seeing the board: 20 of 60 pictures." });
            Assert.AreEqual((RoomState.Looking, "Seeing the board: 20 of 60 pictures."), (looking.Room, looking.Fix));
            Assert.AreEqual("Touch corner 3 of 4", Room(RoomLink.None, run: new RunningSteps { Touching = true, Corner = 2 }).Status);
            // Being placed
            Assert.AreEqual(RoomState.Placing, Room(RoomLink.None, last: new RoomAttempt { ByLook = true, Ok = true, AgeSeconds = 2f }).Room);
            var pending = Room(RoomLink.None, last: new RoomAttempt { ByLook = true, Ok = true, Pending = true, AgeSeconds = 2f });
            Assert.AreEqual(("Waiting for a board reading", "Read the board."), (pending.Status, pending.Fix));
            Assert.AreEqual(RoomState.Placing, Room(RoomLink.None, placement).Room, "the service placed it; the trainer takes it up");
            var placed = Room(RoomLink.Current, placement, new RoomAttempt { ByLook = true, Ok = true, AgeSeconds = 60f, TouchDiffCm = 1.2f });
            Assert.AreEqual(RoomState.Placed, placed.Room);
            Assert.AreEqual("Placed by looking, within 1.1 cm, 1.2 cm from the corner touch", placed.Status);
            Assert.AreEqual(3, placed.Step);
            Assert.AreEqual("Placed by touching the board, within 1.1 cm", Room(RoomLink.Current, placement, new RoomAttempt { Ok = true, AgeSeconds = 60f }).Status);
            Assert.AreEqual("Placed from the board, within 1.1 cm", Room(RoomLink.Current, placement).Status);
            Assert.AreEqual("Placed from your body", Room(RoomLink.Current, new VrPlacement { by = "joints" }).Status);
            var checkedRoom = Room(RoomLink.Current, new VrPlacement { by = "board", quality_cm = 1.1f, check_cm = 2.1f });
            Assert.AreEqual((RoomState.Checked, "Checked, within 2.1 cm", 4), (checkedRoom.Room, checkedRoom.Status, checkedRoom.Step));
            Assert.AreNotEqual(RoomState.Placed, Room(RoomLink.None, placement).Room);
            Assert.AreNotEqual(RoomState.Placed, Room(RoomLink.Stale, placement).Room);
        }

        [Test]
        public void EachLookReasonGivesItsLine()
        {
            RoomAttempt Failed(string reason, string message) => new RoomAttempt { ByLook = true, Ok = false, Reason = reason, Line = message, AgeSeconds = 5f };
            SensorLine After(string reason, string message) => SensorStatus.ForRoom(RoomLink.None, null, "", Failed(reason, message), false, true, false, default);

            var noPictures = After("no_pictures", "The headset's cameras send no pictures: put the headset on.");
            Assert.AreEqual(RoomState.NotWorn, noPictures.Room);
            Assert.AreEqual("No pictures from the headset", noPictures.Status);
            Assert.AreEqual("The headset's cameras send no pictures: put the headset on.", noPictures.Fix, "the tool's words as they are");
            Assert.AreEqual(HelpKind.NotWorn, noPictures.Help);

            var service = After("service", "The skeleton service did not answer.");
            Assert.AreEqual(RoomState.BoardNotInRoom, service.Room);
            Assert.AreEqual("The posture service did not place the board", service.Status);
            Assert.AreEqual("The skeleton service did not answer.", service.Reason);

            var others = new Dictionary<string, string>
            {
                ["no_codes"] = "No board codes in view: crouch beside the board, about 1 m from it, and look straight down.",
                ["too_small"] = "The board's codes are too small in the headset's cameras (12 px, about 21 are needed): come closer, about 1 m from the board.",
                ["partial"] = "Only part of the board is in view (9 of 17 codes): look at the middle of the board so all of it is in view.",
                ["moving"] = "The head moved: keep your head still for 3 seconds.",
                ["disagree"] = "The pictures disagree by 14 mm: hold your head still and look again.",
                ["bad_fit"] = "The corners do not fit the board: hold your head still and look again.",
            };
            foreach (var kv in others)
            {
                var l = After(kv.Key, kv.Value);
                Assert.AreEqual(RoomState.BoardNotInRoom, l.Room, kv.Key);
                Assert.AreEqual(SensorStatus.BoardNotInRoomText, l.Status, kv.Key);
                Assert.AreEqual(kv.Value.TrimEnd('.') + ". Or touch the board's corners.", l.Fix, kv.Key + ": look again as told, or touch the corners");
            }
            // Touch corners is offered after any failed look
            Assert.AreEqual(RoomState.BoardNotInRoom, SensorStatus.Headset(true, true, true, true, false, false, After("partial", others["partial"])).Room);
        }

        [Test]
        public void TheRowsComeInThePagesOrderAndShowTheServiceDown()
        {
            var rows = SensorStatus.ParseCameras(Cameras);
            var headset = SensorStatus.Headset(true, true, true, true, true, true, SensorStatus.ForRoom(RoomLink.Current, new VrPlacement { by = "board" }, "", null, false, true, true, default));
            var bases = SensorStatus.Bases(true, 2, 2, true, false, true);
            var list = SensorStatus.Build(rows, true, true, Ctx(), headset, bases, null);
            CollectionAssert.AreEqual(new[] { "Kinect", "Galaxy Note9", "Headset and wands", "Base stations" }, list.ConvertAll(p => p.Name));
            Assert.AreEqual("2 of 2, SteamVR", list[3].KindText);
            var down = SensorStatus.Build(rows, true, false, Ctx(), headset, bases, null);
            Assert.AreEqual(HelpKind.PostureService, down[0].Help, "nothing can be placed while the posture service is away");
            Assert.AreEqual(HelpKind.PostureService, down[1].Help);
            Assert.AreEqual("Posture service not answering", down[0].Status);
            Assert.IsFalse(down[2].NotSeen, "the other rows show what they can");
            var left = SensorStatus.Build(rows, true, true, Ctx(), headset, bases, new HashSet<string> { "phone:5fbeb886" });
            Assert.IsTrue(left[1].LeftOut);
            Assert.AreEqual("Left out", SensorStatus.RowLine(left[1]));
        }

        [Test]
        public void DoneWaitsForEverySeenSensorToBeChecked()
        {
            var checkedCam = Cam(Phone("detected", "board", 1.4f));
            var inRoom = Cam(Phone("detected", "board"));
            var notSeen = Cam(Phone("not connected"));
            Assert.IsTrue(SensorStatus.DoneReady(new List<SensorProgress> { checkedCam, notSeen }), "a sensor not seen does not hold Done");
            Assert.IsFalse(SensorStatus.DoneReady(new List<SensorProgress> { checkedCam, inRoom }), "a seen sensor not yet checked holds it");
            Assert.IsFalse(SensorStatus.DoneReady(new List<SensorProgress> { Cam(Phone("detected", "board", 1.4f), Ctx(RoomLink.None)) }), "so does one not in your room");
            inRoom.LeftOut = true;
            Assert.IsTrue(SensorStatus.DoneReady(new List<SensorProgress> { checkedCam, inRoom }), "unless it is left out");
            Assert.IsFalse(SensorStatus.DoneReady(new List<SensorProgress> { notSeen }), "nothing seen: nothing to be done with");
        }

        [Test]
        public void TheOverallChipCountsAndEnds()
        {
            var a = Cam(Phone("detected", "board", 1.4f));
            var b = Cam(Phone("detected", "board"));
            var c = Cam(Phone("not connected"));
            var rows = new List<SensorProgress> { a, b, c };
            Assert.AreEqual(("1 of 3 checked", UiTone.Accent), SensorStatus.Overall(rows, true, false));
            Assert.AreEqual(("2 placed, 1 not seen", UiTone.Caution), SensorStatus.Overall(rows, false, false));
            Assert.AreEqual(("All checked", UiTone.Safe), SensorStatus.Overall(new List<SensorProgress> { a }, false, false));
            Assert.AreEqual(("Board not read", UiTone.Caution), SensorStatus.Overall(rows, false, true));
            var away = new List<SensorProgress> { Cam(Phone("detected", "board", 1.4f), Ctx(RoomLink.None)), c };
            Assert.AreEqual(("0 placed, 1 not in your room, 1 not seen", UiTone.Caution), SensorStatus.Overall(away, false, false), "never \"placed\" for a camera not in your room");
            Assert.AreEqual(104f, TrainerTablet.SensorRowPitch(6));
            Assert.AreEqual(104f, TrainerTablet.SensorRowPitch(12));
        }

        [Test]
        public void TheCalibrationPageSaysWhatTheRowsSay()
        {
            var read = Read(true, "Kinect colour", "iphone 13 promax");
            var ctx = Ctx(RoomLink.None, read, 100f);
            var kinect = SensorStatus.Kinect(new SensorRow { Name = "Kinect", Source = "kinect:body", State = "detected", Detected = true },
                new SensorRow { Name = "Kinect colour", Source = "kinect:color", State = "detected", Detected = true, PlacedBy = "board", FitCm = 1.0f }, ctx);
            var phone = Cam(Phone("detected", "board", 1.4f), ctx);
            var off = SensorStatus.Camera(new SensorRow { Name = "Galaxy Note9", Source = "phone:1", State = "not connected" }, ctx);
            Assert.AreEqual("0 of 3 placed. Not in your room yet, calibrate on the main menu (step 3): Kinect, iPhone 13 Pro Max. Not connected: Galaxy Note9.",
                SensorStatus.CamerasLine(new List<SensorProgress> { kinect, phone, off }, "(step 3)"));
            var many = new List<SensorProgress>();
            for (int i = 1; i <= 12; i++) many.Add(SensorStatus.Camera(new SensorRow { Name = "Shelf camera " + i, Source = "phone:" + i, State = "not connected" }, ctx));
            string line = SensorStatus.CamerasLine(many, "(step 3)");
            StringAssert.StartsWith("0 of 12 placed. Not connected: Shelf camera 1, ", line);
            StringAssert.EndsWith(" more.", line);
            Assert.LessOrEqual(line.Length, SensorStatus.CamerasLineChars + 12);
            Assert.AreEqual("Not in your room yet: calibrate on the main menu (step 3).", SensorStatus.RoomNeededLine(RoomLink.None, "(step 3)"));
            Assert.AreEqual("Not in your room yet: calibrate again on the main menu (step 3).", SensorStatus.RoomNeededLine(RoomLink.Stale, "(step 3)"));
            Assert.AreEqual("", SensorStatus.RoomNeededLine(RoomLink.Current, "(step 3)"));
            Assert.AreEqual("12:00:01 · Placed by looking, within 1.1 cm. Stand in view.", SensorStatus.Join("12:00:01 · ", "Placed by looking, within 1.1 cm", "Stand in view."));
        }

        [Test]
        public void TheStatusRowKeepsItsOrder()
        {
            var sensors = new List<string> { "Galaxy Note9 is not connected." };
            var checks = new List<string> { "The voice service is off." };
            var line = SensorStatus.HomeStatus(true, 3, 5, sensors, checks, "Ready line");
            Assert.AreEqual("Calibrating", line.Chip);
            Assert.AreEqual(UiTone.Caution, line.Tone);
            Assert.AreEqual("Calibrating: 3 of 5 checked.", line.Sentence);
            line = SensorStatus.HomeStatus(false, 3, 5, sensors, checks, "Ready line");
            Assert.AreEqual(("1 to fix", "Galaxy Note9 is not connected."), (line.Chip, line.Sentence), "a sensor before a check");
            line = SensorStatus.HomeStatus(false, 3, 5, new List<string>(), checks, "Ready line");
            Assert.AreEqual(("1 to fix", "The voice service is off."), (line.Chip, line.Sentence));
            line = SensorStatus.HomeStatus(false, 5, 5, new List<string>(), new List<string>(), "Calibrated today 14:30. Voice and posture model ready.");
            Assert.AreEqual(("Ready", UiTone.Safe), (line.Chip, line.Tone));
            Assert.AreEqual("Calibrated today 14:30. Voice and posture model ready.", line.Sentence);
            Assert.AreEqual("2 to fix", SensorStatus.HomeStatus(false, 0, 0, new List<string> { "a", "b" }, null, "").Chip);

            var now = new DateTime(2026, 11, 25, 16, 0, 0);
            Assert.AreEqual("Calibrated today 14:30.", SensorStatus.CalibratedLine(new DateTime(2026, 11, 25, 14, 30, 0), now));
            Assert.AreEqual("Calibrated yesterday 09:05.", SensorStatus.CalibratedLine(new DateTime(2026, 11, 24, 9, 5, 0), now));
            Assert.AreEqual("Calibrated on 20 Nov.", SensorStatus.CalibratedLine(new DateTime(2026, 11, 20, 9, 5, 0), now));
            Assert.AreEqual("Placed in your room.", SensorStatus.CalibratedLine(null, now), "shown only with a current link, so never \"not calibrated\" beside Ready");
            Assert.AreEqual("Voice and posture model ready.", SensorStatus.ReadyLine(true, true));

            Assert.AreEqual("iPhone 13 Pro Max is not connected.", SensorStatus.HomeProblem(Cam(Phone("not connected"))));
            Assert.AreEqual("", SensorStatus.HomeProblem(Cam(Phone("paused"))), "a resting camera is not a problem");
            Assert.AreEqual("iPhone 13 Pro Max is 12.0 cm off: place it again.", SensorStatus.HomeProblem(Cam(Phone("detected", "board", 12f))));
            Assert.AreEqual("The board is not in view of the iPhone 13 Pro Max.", SensorStatus.HomeProblem(Cam(Phone("detected"), Ctx(RoomLink.None, live: Live(false, 18)))));
            Assert.AreEqual("", SensorStatus.HomeProblem(SensorStatus.Headset(true, false, true, true, true, true, null)), "the headset sleeps while nobody wears it");
            Assert.AreEqual("Base station 2 not seen.", SensorStatus.HomeProblem(SensorStatus.Bases(true, 1, 2, true, false, false)));
        }

        [Test]
        public void TheHomeRowAgreesWithTheRows()
        {
            var read = Read(true, "Kinect colour", "iphone 13 promax");
            var ctx = Ctx(RoomLink.None, read, 100f);
            var body = new SensorRow { Name = "Kinect", Source = "kinect:body", State = "detected", Detected = true };
            var colour = new SensorRow { Name = "Kinect colour", Source = "kinect:color", State = "detected", Detected = true, PlacedBy = "board", FitCm = 1.0f };
            var phone = Phone("detected", "board", 1.4f, QuickCutOff);
            var room = SensorStatus.ForRoom(RoomLink.None, null, "", null, false, true, true, default);
            var headset = SensorStatus.Headset(true, true, true, true, true, true, room);
            var rows = SensorStatus.Build(new List<SensorRow> { phone, colour, body }, true, true, ctx, headset, null, null);
            foreach (var p in rows) Assert.IsTrue(p.Camera == CameraState.NotInRoom || p.Room == RoomState.BoardNotInRoom, p.Name + ": " + p.Status);

            var problems = SensorStatus.HomeProblems(rows, RoomLink.None, "");
            CollectionAssert.AreEqual(new[] { "Sensors not in your room yet: calibrate on the main menu." }, problems, "one sentence for every row that waits for the room");
            var line = SensorStatus.HomeStatus(false, 0, rows.Count, problems, null, SensorStatus.CalibratedLine(DateTime.Now, DateTime.Now));
            Assert.AreEqual("1 to fix", line.Chip);
            StringAssert.DoesNotContain("Calibrated", line.Sentence, "never \"Calibrated\" while no room link exists");
            StringAssert.DoesNotContain("not in view", line.Sentence.ToLowerInvariant());

            CollectionAssert.AreEqual(new[] { "Sensors not in your room yet: calibrate on the main menu." },
                SensorStatus.HomeProblems(new List<SensorProgress> { SensorStatus.Kinect(null, null, ctx) }, RoomLink.None, ""));

            var off = Cam(new SensorRow { Name = "Galaxy Note9", Source = "phone:1", State = "not connected" }, ctx);
            var both = SensorStatus.HomeProblems(new List<SensorProgress> { rows[0], off }, RoomLink.None, "");
            Assert.AreEqual("Galaxy Note9 is not connected.", both[0]);
            Assert.AreEqual(2, both.Count);

            var linked = Ctx(RoomLink.Current, read, 100f);
            var ready = SensorStatus.Build(new List<SensorRow> { phone, colour, body }, true, true, linked,
                SensorStatus.Headset(true, true, true, true, true, true, SensorStatus.ForRoom(RoomLink.Current, new VrPlacement { by = "board", check_cm = 1.0f }, "", null, false, true, true, default)),
                null, null);
            Assert.AreEqual(0, SensorStatus.HomeProblems(ready, RoomLink.Current, "").Count);
            SensorStatus.Count(ready, out int done, out int total);
            Assert.AreEqual(total, done);
        }

        // Show me how

        [Test]
        public void EachReasonHasItsTitleReasonAndSteps()
        {
            var phone = SensorStatus.Camera(new SensorRow { Name = "Galaxy Note9", Source = "phone:1", State = "not connected" }, Ctx());
            var h = SensorStatus.Explain(phone, "https://192.168.1.104:8443");
            Assert.AreEqual("Galaxy Note9 is not connected", h.Title);
            Assert.AreEqual("Its camera page is not running, so the trainer gets no picture from it.", h.Reason);
            CollectionAssert.AreEqual(new[] { "On the phone, open this address: https://192.168.1.104:8443.", "Press Start camera.", "Stand it so the whole board is in its picture." }, h.Steps);
            Assert.AreEqual("Waiting for the phone", h.Waiting);

            var told = SensorStatus.Camera(new SensorRow { Name = "Galaxy Note9", Source = "phone:1", State = "not connected",
                Reason = "Its camera page isn't open, or it isn't on the laptop's network.", Fix = "Open https://192.168.1.104:8443 on the phone, on the laptop's network, and press Start camera." }, Ctx());
            h = SensorStatus.Explain(told, "https://192.168.1.104:8443");
            Assert.AreEqual("Its camera page isn't open, or it isn't on the laptop's network.", h.Reason, "the service's words as they are");
            Assert.AreEqual("Open https://192.168.1.104:8443 on the phone, on the laptop's network, and press Start camera.", h.Steps[0]);

            var asking = SensorStatus.Camera(new SensorRow { Name = "Galaxy Note9", Source = "phone:1", State = "waiting for permission",
                Reason = "The phone is asking whether the page may use its camera.", Fix = "Tap Allow on the phone." }, Ctx());
            h = SensorStatus.Explain(asking, "");
            Assert.AreEqual("The phone is asking whether the page may use its camera.", h.Reason, "the service's own reason");
            Assert.AreEqual("Tap Allow on the phone.", h.Steps[0], "and its own fix");

            var kinect = SensorStatus.Kinect(new SensorRow { Source = "kinect:body", State = "no frames" }, null, Ctx());
            h = SensorStatus.Explain(kinect, "");
            Assert.AreEqual("The Kinect is not connected", h.Title);
            Assert.AreEqual("The trainer gets no picture from the Kinect.", h.Reason);
            StringAssert.StartsWith("Plug the Kinect straight into the laptop", h.Steps[0]);
            Assert.AreEqual("Check its power light.", h.Steps[1]);
            Assert.AreEqual(2, h.Steps.Length, "the default fix is not said twice");

            var cut = Cam(Phone("detected"), Ctx(RoomLink.None, live: Live(false, 18)));
            h = SensorStatus.Explain(cut, "");
            Assert.AreEqual("The board is not in view of the iPhone 13 Pro Max", h.Title);
            Assert.AreEqual("The board reader finds only 18 of 92 board points (it needs 30 and a clear view): part may be hidden, or the board is too far or too steep.", h.Reason);
            CollectionAssert.AreEqual(new[] { "Move the board toward the middle of this camera's view, then read the board." }, h.Steps);

            h = SensorStatus.Explain(SensorStatus.Headset(true, true, false, true, true, true, null), "");
            Assert.AreEqual("The wands are asleep", h.Title);
            Assert.AreEqual("SteamVR does not see the left wand.", h.Reason);
            CollectionAssert.AreEqual(new[] { "Press the system button under the trackpad until the light turns green." }, h.Steps);

            h = SensorStatus.Explain(SensorStatus.Headset(true, false, true, true, true, true, null), "");
            Assert.AreEqual("The headset is not tracked", h.Title);
            Assert.AreEqual("The base stations do not see the headset.", h.Reason);
            CollectionAssert.AreEqual(new[] { "Put on the headset and look round once." }, h.Steps);

            h = SensorStatus.Explain(SensorStatus.Headset(true, true, true, true, false, true, null), "");
            Assert.AreEqual("The headset is not worn", h.Title);
            Assert.AreEqual("Put on the headset.", h.Steps[0]);

            h = SensorStatus.Explain(SensorStatus.Bases(true, 1, 2, true, false, false), "");
            Assert.AreEqual("Base station 2 is not seen", h.Title);
            Assert.AreEqual("SteamVR does not see it.", h.Reason);
            CollectionAssert.AreEqual(new[] { "Check its green light and that nothing blocks it." }, h.Steps);

            var down = SensorStatus.ServiceDown(SensorStatus.Kinect(null, null, Ctx()));
            h = SensorStatus.Explain(down, "");
            Assert.AreEqual("The posture service is not answering", h.Title);
            Assert.AreEqual("The posture service on the lab computer does not answer, so nothing can be placed.", h.Reason);
            StringAssert.StartsWith("Start it on the Cameras and tracking page.", h.Steps[0]);
            Assert.IsFalse(h.CanLeaveOut);
        }

        [Test]
        public void TheShowMeHowWaitEndsWhenTheSensorIsSeen()
        {
            Assert.IsFalse(SensorStatus.Resolved(HelpKind.Phone, Cam(Phone("not connected"))));
            Assert.IsTrue(SensorStatus.Resolved(HelpKind.Phone, Cam(Phone("detected"))));
            Assert.IsFalse(SensorStatus.Resolved(HelpKind.BoardCutOff, Cam(Phone("detected"), Ctx(RoomLink.None, live: Live(false, 18)))));
            Assert.IsTrue(SensorStatus.Resolved(HelpKind.BoardCutOff, Cam(Phone("detected"), Ctx(RoomLink.None, live: Live(true, 72, true)))));
            Assert.IsTrue(SensorStatus.Resolved(HelpKind.BoardCutOff, Cam(Phone("detected"), Ctx(RoomLink.None, live: Live(true, 52, false, "left")))),
                "a readable board that runs off an edge is in view");
            Assert.IsFalse(SensorStatus.Resolved(HelpKind.NotWorn, SensorStatus.Headset(true, true, true, true, false, true, null)));
            Assert.IsTrue(SensorStatus.Resolved(HelpKind.NotWorn, SensorStatus.Headset(true, true, true, true, true, true, null)));
        }

        [Test]
        public void TheChecklistNeedsEveryCamera()
        {
            var rows = SensorStatus.ParseCameras(Cameras);
            Assert.IsFalse(SensorStatus.EveryBoardWhole(rows), "the phone has no picture of the board");
            Assert.IsFalse(SensorStatus.EveryPhoneStreaming(rows));
            rows[0].State = "detected";
            rows[0].Board = Whole;
            Assert.IsTrue(SensorStatus.EveryBoardWhole(rows));
            Assert.IsTrue(SensorStatus.EveryPhoneStreaming(rows));
            Assert.IsFalse(SensorStatus.EveryPhoneStreaming(new List<SensorRow>()), "no phone at all");

            rows[0].Board = QuickCutOff;
            rows[1].Board = QuickCutOff;
            Assert.IsFalse(SensorStatus.EveryBoardInView(rows, null, null, -1f), "only the quick count: a hint");
            Assert.IsTrue(SensorStatus.EveryBoardInView(rows, null, Read(true, "Galaxy Note9", "Kinect colour"), 30f));
            var boards = SensorStatus.ParseBoards(Boards);
            Assert.IsTrue(SensorStatus.EveryBoardInView(rows, boards, null, -1f), "the Galaxy's board runs off an edge but is readable");
            boards[1].Readable = false;
            Assert.IsFalse(SensorStatus.EveryBoardInView(rows, boards, null, -1f));
        }

        // the system check

        [Test]
        public void ThePostureCheckSaysHowTheModelDoes()
        {
            var down = SystemChecks.Posture(true, false, null, null, false);
            Assert.AreEqual(("Not answering", UiTone.Caution), (down.Chip, down.Tone));
            Assert.AreEqual("The posture service on the lab computer is not answering. Start it on the Cameras and tracking page.", down.Line);
            Assert.AreEqual("The posture service is not answering.", down.Problem);

            var rows = new List<SensorRow> { new SensorRow { Name = "Kinect", Source = "kinect:body", State = "detected", Detected = true, Fps = 28f } };
            var test = new SelfTest { ModelOk = true, JointsFound = 25, TotalMs = 120f, Gpu = "NVIDIA", DelayMs = 85f };
            var ready = SystemChecks.Posture(true, true, rows, test, false);
            Assert.AreEqual("Ready", ready.Chip);
            Assert.AreEqual("Answers and finds your body: 28 frames a second, 85 ms behind. Last test: 25 of 25 joints in 0.12 s on the graphics card.", ready.Line);
            Assert.AreEqual("", ready.Problem);

            rows[0].Fps = 12f;
            Assert.AreEqual("Slow", SystemChecks.Posture(true, true, rows, null, false).Chip, "under 15 frames a second");
            rows[0].Fps = 28f;
            Assert.AreEqual("Slow", SystemChecks.Posture(true, true, rows, new SelfTest { ModelOk = true, DelayMs = 300f, JointsFound = 25 }, false).Chip, "over 250 ms behind");
            Assert.AreEqual("Test failed", SystemChecks.Posture(true, true, rows, new SelfTest { ModelOk = false, ModelMessage = "The model found nobody in the picture." }, false).Chip);
        }

        [Test]
        public void TheVoiceCheckReportsTheWindowsVoiceCovering()
        {
            var kokoro = SystemChecks.Voice(Narrator.KokoroEngine, 0.4f, true, false, 1.5f);
            Assert.AreEqual(("Ready", UiTone.Safe), (kokoro.Chip, kokoro.Tone));
            Assert.AreEqual("Said “This is the trainer's voice.” in the trainer's voice, 0.4 s after the press.", kokoro.Line);
            var windows = SystemChecks.Voice(Narrator.WindowsEngine, 1.6f, true, true, 1.5f);
            Assert.AreEqual(("Windows voice", UiTone.Caution), (windows.Chip, windows.Tone));
            Assert.AreEqual("The voice service did not answer within 1.5 s, so the Windows voice spoke. Start the voice service on the Cameras and tracking page.", windows.Line);
            Assert.AreEqual("The voice service is off.", windows.Problem);
            Assert.AreEqual("Service off", SystemChecks.Voice(Narrator.KokoroEngine, 0f, true, true, 1.5f).Chip, "a kept copy is not the service answering");
            Assert.AreEqual("", SystemChecks.Voice(Narrator.WindowsEngine, 0.5f, false, false, 1.5f).Problem, "set to the Windows voice: nothing to fix");
            Assert.AreEqual("Silent", SystemChecks.Voice("", 12f, true, false, 1.5f).Chip);
        }

        [Test]
        public void TheListeningCheckSaysNotAvailableWithoutARecogniser()
        {
            try
            {
                KeywordListen.Present = () => false;
                var listen = new KeywordListen();
                listen.Begin(0f);
                Assert.AreEqual(KeywordListen.Outcome.NotAvailable, listen.Now);
                var v = SystemChecks.Listen(listen.Now, listen.Heard);
                Assert.AreEqual(("Not available", UiTone.Caution), (v.Chip, v.Tone));
                Assert.AreEqual("Listening is off on this computer. Turn on speech recognition in Windows Settings, Time and language, Speech.", v.Line);

                KeywordListen.Present = () => true;
                listen.Begin(10f);
                Assert.AreEqual(KeywordListen.Outcome.Listening, listen.Now);
                Assert.IsFalse(listen.Tick(12f));
                Assert.IsTrue(listen.Tick(15.1f));
                Assert.AreEqual(KeywordListen.Outcome.NothingHeard, listen.Now);
                v = SystemChecks.Listen(listen.Now, "");
                Assert.AreEqual("Not heard", v.Chip);
                Assert.AreEqual("Heard nothing in 5 s. Try again, closer to the headset's microphone.", v.Line);
                Assert.AreEqual("Heard “start recording”.", SystemChecks.Listen(KeywordListen.Outcome.Heard, HandsFreeRecording.StartPhrase).Line);
            }
            finally { KeywordListen.Present = null; }
        }

        [Test]
        public void BaseStationsCountAsSteadyOnlyWhenTheyHoldStill()
        {
            SteamVrReader.Reading At(double t, float x) => new SteamVrReader.Reading
            {
                Time = t,
                Devices = new Dictionary<string, SteamVrSpace.Device> { ["base0"] = new SteamVrSpace.Device { P = new Vector3(x, 2f, 0f), R = new float[9] } },
            };
            var still = new List<SteamVrReader.Reading> { At(0, 0f), At(1, 0.002f), At(2, 0.004f) };
            Assert.IsTrue(TrainerTablet.BasesSteady(still, 0.01f, 1.5));
            var moving = new List<SteamVrReader.Reading> { At(0, 0f), At(1, 0.02f), At(2, 0.04f) };
            Assert.IsFalse(TrainerTablet.BasesSteady(moving, 0.01f, 1.5));
            Assert.IsFalse(TrainerTablet.BasesSteady(new List<SteamVrReader.Reading> { At(0, 0f), At(0.5, 0f), At(1, 0f) }, 0.01f, 1.5), "not long enough");
        }
    }
}
