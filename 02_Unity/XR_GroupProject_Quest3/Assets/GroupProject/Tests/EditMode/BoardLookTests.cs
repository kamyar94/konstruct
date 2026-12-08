using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // "Look at the board"
    public class BoardLookTests
    {
        const string Done = "RESULT {\"ok\": true, \"message\": \"Board placed by looking.\", " +
            "\"corners\": [[0.1, 0.0, -1.2], [0.6485, 0.0, -1.2], [0.6485, 0.0, -0.4321], [0.1, 0.0, -0.4321]], " +
            "\"board_origin\": [0.1, 0.0, -1.2], \"board_R\": [[1,0,0],[0,0,1],[0,-1,0]], \"fit_rms_mm\": 1.8, \"spread_mm\": 2.9, " +
            "\"pictures\": 72, \"used\": 61, \"cameras_used\": [0, 1], \"tilt_deg\": 0.4, \"posted\": true, " +
            "\"service\": {\"ok\": true, \"placed_by\": \"board\", \"rms_m\": 0.011, \"pending\": false, \"message\": \"Kinect placed from the board.\"}, " +
            "\"touch_differs_mm\": {\"0\": 6.0, \"1\": 9.5, \"2\": 12.0, \"3\": 7.0, \"max\": 12.0}, \"time\": \"2026-11-25 01:40:00\"}";

        [Test]
        public void TheResultIsRead()
        {
            Assert.IsTrue(BoardLook.TryParseResult(Done, out var r));
            Assert.IsTrue(r.Ok);
            Assert.IsTrue(r.Posted);
            Assert.AreEqual(4, r.Corners.Length);
            Assert.AreEqual(new Vector3(0.6485f, 0f, -0.4321f), r.Corners[2], "corner 3 in SteamVR space");
            Assert.AreEqual(2.9f, r.SpreadMm, 1e-4f);
            Assert.AreEqual(12f, r.TouchMaxMm, 1e-4f);
            Assert.AreEqual(61, r.Used);
            Assert.AreEqual(0.011f, r.ServiceRmsM, 1e-6f);
            string line = BoardLook.Line(r);
            StringAssert.Contains("Board placed by looking.", line);
            StringAssert.Contains("Spread 2.9 mm.", line);
            StringAssert.Contains("1.2 cm from the corner touch.", line);
            StringAssert.Contains("Kinect placed from the board.", line);
        }

        [Test]
        public void AFailedLookSaysWhatToDo()
        {
            Assert.IsTrue(BoardLook.TryParseResult("RESULT {\"ok\": false, \"message\": \"The pictures disagree by 14 mm: hold your head still and look at the board again.\", \"posted\": false, \"touch_differs_mm\": null}", out var r));
            Assert.IsFalse(r.Ok);
            Assert.IsNull(r.Corners);
            Assert.IsTrue(float.IsNaN(r.TouchMaxMm), "no corner touch to compare with");
            StringAssert.Contains("hold your head still", BoardLook.Line(r));
            Assert.AreEqual(BoardLook.MovedLine, BoardLook.Line(new BoardLook.Result()), "no reason given: hold still and look again");
            Assert.AreEqual(BoardLook.MovedLine, BoardLook.Line(null));
        }

        [Test]
        public void AFeedTileSaysWhyItShowsNoPicture()
        {
            Assert.AreEqual("Live", TrainerTablet.FeedCaption("streaming", false));
            Assert.AreEqual("Not connected: open the camera page on it", TrainerTablet.FeedCaption("disconnected", true));
            Assert.AreEqual("Resting: it wakes while this page is open", TrainerTablet.FeedCaption("standby", true));
            Assert.AreEqual("Paused on the phone", TrainerTablet.FeedCaption("paused", true));
            Assert.AreEqual("No picture yet", TrainerTablet.FeedCaption("", true));
        }

        [Test]
        public void TheHeadsetViewSaysWhatItIsDoing()
        {
            Assert.IsTrue(HeadsetView.ParseState("{\"corners\": [11, 0], \"codes\": [6, 0], \"code_px\": [14, 0], \"state\": \"waiting\", \"message\": \"The headset's cameras send no pictures: wear the headset.\", \"time\": \"x\"}", out string state, out string message));
            Assert.AreEqual("waiting", state);
            Assert.AreEqual("The headset's cameras send no pictures: wear the headset.", HeadsetView.Line(state, message, false));
            Assert.AreEqual("The headset's cameras send no pictures: wear the headset.", HeadsetView.Line("waiting", "", false), "the state alone says it too");
            StringAssert.Contains("green", HeadsetView.Line("preview", "", true));
            StringAssert.Contains("Crouch beside the board", VrCalibration.LookGuide);
        }

        [Test]
        public void ALookTheServiceKeepsIsFoundNotPlaced()
        {
            string kept = Done.Replace("\"pending\": false", "\"pending\": true").Replace("Kinect placed from the board.", "Corners kept: the placement follows the next board reading.");
            Assert.IsTrue(BoardLook.TryParseResult(kept, out var r));
            Assert.IsTrue(r.Pending);
            string line = BoardLook.Line(r);
            StringAssert.StartsWith(BoardLook.PendingLine, line);
            StringAssert.DoesNotContain("placed by looking", line.ToLowerInvariant(), "never \"placed\" while the service waits for a reading");
            var room = SensorStatus.ForRoom(RoomLink.None, null, "", new RoomAttempt { ByLook = true, Ok = true, Pending = true, Line = line, AgeSeconds = 1f }, false, true, true, default);
            Assert.AreEqual(("Waiting for a board reading", "Read the board."), (room.Status, room.Fix));
        }

        [Test]
        public void EachFailedLooksReasonIsRead()
        {
            var messages = new Dictionary<string, string>
            {
                ["no_pictures"] = "The headset's cameras send no pictures: put the headset on.",
                ["no_codes"] = "No board codes in view: crouch beside the board, about 1 m from it, and look straight down.",
                ["too_small"] = "The board's codes are too small in the headset's cameras (12 px, about 21 are needed): come closer, about 1 m from the board.",
                ["partial"] = "Only part of the board is in view (9 of 17 codes): look at the middle of the board so all of it is in view.",
                ["moving"] = "The head moved: keep your head still for 3 seconds.",
                ["disagree"] = "The pictures disagree by 14 mm: hold your head still and look again.",
                ["bad_fit"] = "The corners do not fit the board: hold your head still and look again.",
                ["service"] = "The skeleton service did not answer.",
            };
            foreach (var kv in messages)
            {
                Assert.IsTrue(BoardLook.TryParseResult($"RESULT {{\"ok\": false, \"reason\": \"{kv.Key}\", \"message\": \"{kv.Value}\", \"posted\": false}}", out var r), kv.Key);
                Assert.AreEqual(kv.Key, r.Reason);
                Assert.AreEqual(kv.Value, BoardLook.Line(r), "the message is shown as it is");
            }
            Assert.IsTrue(BoardLook.TryParseResult("RESULT {\"ok\": false, \"message\": \"x\"}", out var older));
            Assert.AreEqual("", older.Reason, "an older tool gives no reason");
        }

        [Test]
        public void TheProgressFillsTheBar()
        {
            Assert.IsTrue(BoardLook.TryParseProgress("PROGRESS {\"pictures\": 41, \"used\": 30, \"needed\": 60, \"spread_mm\": 3.8}", out var p));
            Assert.AreEqual(0.5f, p.Fraction, 1e-5f);
            Assert.AreEqual("Seeing the board: 38 pictures so far. 30 of 60 pictures. Spread 3.8 mm.", BoardLook.Running("Seeing the board: 38 pictures so far.", p));
            Assert.IsTrue(BoardLook.TryParseProgress("PROGRESS {\"pictures\": 3, \"used\": 0, \"needed\": 60, \"spread_mm\": null}", out p));
            Assert.IsTrue(float.IsNaN(p.SpreadMm), "no spread before there are pictures enough");
            Assert.AreEqual("Look at the board and keep your head still. 0 of 60 pictures.", BoardLook.Running("", p));
            Assert.IsFalse(BoardLook.TryParseProgress("Placing the board...", out _), "a status line is not progress");
            Assert.IsFalse(BoardLook.TryParseResult("Placing the board...", out _));
        }
    }
}
