using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // Calibrate's "Align with the box"
    public class AlignTests
    {
        [Test]
        public void ASpotCountsOnlyAfterThreeSecondsStillWithTwoCameras()
        {
            var ring = new HoldRing();
            for (int i = 0; i < 29; i++) Assert.IsFalse(ring.Step(0.1f, true, 2), "not before 3 s");
            Assert.AreEqual(2.9f, ring.Seconds, 1e-3f);
            Assert.IsTrue(ring.Step(0.1f, true, 2), "full at 3 s");
            Assert.IsFalse(ring.Step(0.1f, true, 2), "full once");

            ring.Empty();
            for (int i = 0; i < 20; i++) ring.Step(0.1f, true, 3);
            ring.Step(0.1f, false, 3);
            Assert.AreEqual(0f, ring.Seconds, "moving empties it");
            for (int i = 0; i < 20; i++) ring.Step(0.1f, true, 3);
            ring.Step(0.1f, true, 1);
            Assert.AreEqual(0f, ring.Seconds, "one camera empties it");
            for (int i = 0; i < 40; i++) Assert.IsFalse(ring.Step(0.1f, true, 1), "never with one camera");
        }

        [Test]
        public void SolveIsOnFromThreeSpots()
        {
            var s = new AlignSession();
            s.SetSpots(new[] { new Vector2(0f, 1f), new Vector2(1f, 2f), new Vector2(-1f, 2f), new Vector2(0f, 3f) });
            Assert.AreEqual(1, s.Now);
            s.Mark(1, 3, 7);
            s.Mark(2, 2, 4);
            Assert.IsFalse(s.CanSolve, "two spots");
            Assert.AreEqual(3, s.Now, "the next not done is now");
            s.Mark(3, 3, 6);
            Assert.IsTrue(s.CanSolve, "three spots");
            Assert.AreEqual(4, s.Now);
            s.Mark(4, 2, 5);
            Assert.IsTrue(s.AllDone);
            Assert.AreEqual(0, s.Now, "none now when all are done");
            s.Again(2);
            Assert.AreEqual(2, s.Now, "a done spot done again");
            Assert.IsFalse(s.IsDone(2));
            Assert.AreEqual((3, 7), s.Reads(1));
            Assert.AreEqual("Done · 3 cameras, 7 reads", AlignRules.DoneChip(3, 7));
            s.Reset();
            Assert.AreEqual(0, s.DoneCount);
            Assert.AreEqual(1, s.Now);
            Assert.IsTrue(AlignRules.Chest(4, 4), "spot 4 is held at chest height");
            Assert.AreEqual("Hold the Box still at chest height on spot 4.", AlignRules.Instruction(4, 4));
            Assert.AreEqual("Put the Box on spot 2, then step back.", AlignRules.Instruction(2, 4));
            Assert.IsFalse(AlignRules.Chest(3, 3), "with three spots all are on the floor");
        }

        [Test]
        public void TheChipsThresholds()
        {
            Assert.AreEqual(("Agree within 0.8 cm", UiTone.Safe), AlignRules.AgreeChip(true, 0.8f));
            Assert.AreEqual(("Agree within 1.0 cm", UiTone.Safe), AlignRules.AgreeChip(true, 1.0f), "up to 1 cm is safe");
            Assert.AreEqual(("Agree within 3.4 cm", UiTone.Caution), AlignRules.AgreeChip(true, 3.4f));
            Assert.AreEqual(("Not aligned yet", UiTone.Resting), AlignRules.AgreeChip(false, 0.5f));
            Assert.AreEqual(("0.6 cm off", UiTone.Safe), AlignRules.OffsetChip(true, 0.6f));
            Assert.AreEqual(("2.1 cm off", UiTone.Caution), AlignRules.OffsetChip(true, 2.1f));
            Assert.AreEqual(("Not in view", UiTone.Resting), AlignRules.OffsetChip(false, 0.6f));
            Assert.AreEqual("Reads 122, 123 and 126 · 31 px", AlignRules.Footer(new[] { 122, 123, 126 }, 31.2f));
            Assert.AreEqual("Reads 120 · 58 px", AlignRules.Footer(new[] { 120 }, 58f));
            Assert.AreEqual(("Seen by 3 cameras · still", UiTone.Safe), AlignRules.Status(true, true, 3));
            Assert.AreEqual(("Seen by only 1 camera: a spot needs two.", UiTone.Caution), AlignRules.Status(true, true, 1));
            Assert.AreEqual(("Seen by only 1 camera: a spot needs two.", UiTone.Caution), AlignRules.Status(true, false, 1), "one camera, still or not, never fills the ring");
            Assert.AreEqual(("Moving: hold it still.", UiTone.Resting), AlignRules.Status(true, false, 3));
            Assert.AreEqual(("Not seen: bring the Box into the cameras' view.", UiTone.Caution), AlignRules.Status(false, true, 0));

            var a = AlignAnswer.Parse("{\"ok\": true, \"still\": true, \"measured\": true, \"agree_cm\": 2.4}");
            Assert.IsTrue(AlignRules.SidebarAlign(a));
            a.Still = false;
            Assert.IsFalse(AlignRules.SidebarAlign(a), "not while it moves");
            Assert.IsFalse(AlignRules.SidebarAlign(AlignAnswer.Parse("{\"still\": true, \"measured\": true, \"agree_cm\": 1.9}")));
            Assert.IsFalse(AlignRules.SidebarAlign(null));
            Assert.IsTrue(AlignRules.SidebarAlign(AlignAnswer.Parse("{\"disagree\": true, \"still\": false, \"measured\": true, \"agree_cm\": 2.4}")));
            Assert.IsFalse(AlignRules.SidebarAlign(AlignAnswer.Parse("{\"disagree\": false, \"still\": true, \"measured\": true, \"agree_cm\": 2.4}")));
        }

        // Why a spot is not taken
        [Test]
        public void EachTileSaysWhyItsCameraDoesNotCount()
        {
            var a = AlignAnswer.Parse("{\"ok\": true, \"id\": \"box_3\", \"name\": \"Large box\", \"still\": true, \"held_s\": 1.0, \"seen_by\": 1,"
                + "\"agree_cm\": 4.2, \"measured\": true, \"disagree_cm\": 2.0, \"disagree\": true,"
                + "\"cameras\": [{\"index\": 1, \"name\": \"Kinect colour\", \"seen\": true, \"codes\": [120, 121, 122, 126, 127], \"px\": 52.3, \"offset_cm\": -1.0, \"anchor\": true},"
                + "{\"index\": 2, \"name\": \"i phone 13 promax\", \"seen\": false, \"codes\": [], \"px\": 0.0, \"offset_cm\": -1.0, \"anchor\": false},"
                + "{\"index\": 3, \"name\": \"Galaxy Note9\", \"seen\": false, \"codes\": [], \"px\": 0.0, \"offset_cm\": -1.0, \"anchor\": false}],"
                + "\"spots\": [], \"solve\": null, \"reach\": \"\"}");
            Assert.AreEqual(1, a.SeenCount);
            Assert.AreEqual(("Seen by only 1 camera: a spot needs two.", UiTone.Caution), AlignRules.Status(a.SeenCount > 0, a.Still, a.SeenCount));
            Assert.AreEqual(("5 markers", UiTone.Safe), AlignRules.TileChip(true, a.Cameras[0].OffsetCm, a.Cameras[0].Codes.Length, true, "ready", 5));
            Assert.AreEqual(("0.6 cm off", UiTone.Safe), AlignRules.TileChip(true, 0.6f, 5, true, "ready", 5));
            Assert.AreEqual(("Calibrating", UiTone.Caution), AlignRules.TileChip(false, -1f, 0, true, "calibrating", 5));
            Assert.AreEqual(("Calibrating", UiTone.Caution), AlignRules.TileChip(false, -1f, 0, true, "calibrating", 0));
            Assert.AreEqual(("Not counted", UiTone.Caution), AlignRules.TileChip(false, -1f, 0, true, "ready", 5), "reads the Box, but the skeleton service does not get it");
            Assert.AreEqual(("No picture", UiTone.Caution), AlignRules.TileChip(false, -1f, 0, false, "ready", 0));
            Assert.AreEqual(("Not in view", UiTone.Resting), AlignRules.TileChip(false, -1f, 0, true, "ready", 0));
            string line = AlignRules.WhyNotLine(1, 4, AlignRules.OneCameraWords,
                new[] { ("Kinect", "5 markers", new[] { 120, 121, 122, 126, 127 }), ("iPhone 13", "Calibrating", new int[0]), ("Note9", "Calibrating", new[] { 123, 124, 125, 126, 127 }) }, true, 1);
            Assert.AreEqual("Align, spot 1 of 4 not taken: Seen by only 1 camera: a spot needs two. Kinect: 5 markers, reads 120 121 122 126 127; "
                + "iPhone 13: calibrating; Note9: calibrating, reads 123 124 125 126 127. Skeleton service: seen by 1, still.", line);
        }

        // POST /align/use's answers
        [Test]
        public void UseSaysWhyThePlacementsWereNotWritten()
        {
            Assert.AreEqual((true, "The new placements are in use."), AlignRules.UseResult(true, 200, "{\"ok\": true, \"message\": \"Written.\", \"cameras\": []}"));
            Assert.AreEqual((true, "The new placements are in use."), AlignRules.UseResult(true, 200, "{}"), "no ok: written, as before");
            string busy = "Not written for the Galaxy Note9: the placements file was busy. Press Use these placements again.";
            Assert.AreEqual((false, busy), AlignRules.UseResult(true, 200, "{\"ok\": false, \"message\": \"" + busy + "\", \"cameras\": [], \"failed\": [\"Galaxy Note9\"]}"));
            Assert.AreEqual((false, "Solve first."), AlignRules.UseResult(true, 200, "{\"ok\": false, \"message\": \"Solve first.\"}"));
            Assert.AreEqual((false, "No camera to place."), AlignRules.UseResult(false, 409, "{\"ok\": false, \"message\": \"No camera to place.\"}"), "its words on an error code too");
            Assert.AreEqual((false, "The placements were not written."), AlignRules.UseResult(true, 200, "{\"ok\": false}"));
            Assert.AreEqual((false, "The placements were not written: error 500."), AlignRules.UseResult(false, 500, ""));
            Assert.AreEqual((false, "The placements were not written: no answer."), AlignRules.UseResult(false, 0, null));
        }

        [Test]
        public void TheServicesWordsAndTheRefinement()
        {
            var a = AlignAnswer.Parse("{\"ok\": false, \"message\": \"Not seen yet.\", \"reach\": \"\","
                + "\"refine\": {\"on\": true, \"state\": \"at limit\", \"last\": \"2026-11-30 00:10:00\", \"cm\": 0.4, \"at_limit\": true}}");
            Assert.AreEqual("Not seen yet.", AlignRules.ServiceLine(a));
            Assert.AreEqual(("At its limit", UiTone.Caution), AlignRules.RefineChip(a));
            a = AlignAnswer.Parse("{\"ok\": true, \"reach\": \"The object service can't be reached.\", \"refine\": {\"on\": true, \"state\": \"watching\"}}");
            Assert.AreEqual("The object service can't be reached.", AlignRules.ServiceLine(a));
            Assert.AreEqual(("Refining", UiTone.Resting), AlignRules.RefineChip(a));
            Assert.IsNull(AlignRules.ServiceLine(AlignAnswer.Parse("{\"ok\": true}")));
        }

        // The skeleton service's live answer, and its refinement only reporting
        [Test]
        public void TheLiveAnswerAndARefinementThatOnlyReports()
        {
            var a = AlignAnswer.Parse("{\"ok\": true, \"message\": \"\", \"id\": \"box_2\", \"name\": \"Box\", \"still\": false, \"still_objects\": false,"
                + "\"held_s\": 0.0, \"seen_by\": 0, \"agree_cm\": -1.0, \"measured\": false, \"measured_at\": \"\", \"disagree_cm\": 2.0, \"disagree\": false,"
                + "\"cameras\": [{\"index\": 1, \"name\": \"Kinect colour\", \"seen\": false, \"codes\": [], \"px\": 0.0, \"offset_cm\": -1.0, \"anchor\": true},"
                + "{\"index\": 2, \"name\": \"i phone 13 promax\", \"seen\": false, \"codes\": [], \"px\": 0.0, \"offset_cm\": -1.0, \"anchor\": false}],"
                + "\"spots\": [], \"spots_enough\": 3, \"spots_most\": 4, \"hold_s\": 3.0, \"solve\": null,"
                + "\"refine\": {\"on\": true, \"applies\": false, \"mode\": \"report\", \"state\": \"watching\", \"last\": \"\", \"cm\": 0.0, \"deg\": 0.0, \"text\": \"\", \"spots\": 0, \"at_limit\": false, \"would\": {}}, \"reach\": \"\"}");
            Assert.IsTrue(a.Ok);
            Assert.AreEqual(0, a.SeenCount);
            Assert.IsFalse(a.Measured);
            Assert.IsFalse(AlignRules.SidebarAlign(a));
            Assert.AreEqual(("Not aligned yet", UiTone.Resting), AlignRules.AgreeChip(a.Measured, a.AgreeCm));
            Assert.AreEqual(("Not in view", UiTone.Resting), AlignRules.OffsetChip(a.Cameras[0].Seen, a.Cameras[0].OffsetCm));
            Assert.AreEqual(("Reported, not applied", UiTone.Resting), AlignRules.RefineChip(a), "the refinement applies nothing yet");
            StringAssert.Contains("not applied", AlignRules.RefineLine(a));
            a.RefineText = "Would refine from the still Box at 00:40: a step of up to 0.8 cm and 0.2 degrees. Not applied.";
            Assert.AreEqual(a.RefineText, AlignRules.RefineLine(a), "the service's own words for the step it would take");
        }

        [Test]
        public void NotBetterMakesKeepThePrimary()
        {
            var better = SolveAnswer.Parse("{\"ok\": true, \"better\": true, \"agree_cm\": 0.8, \"cameras\": ["
                + "{\"index\": 1, \"name\": \"Kinect colour\", \"before_cm\": 0.6, \"after_cm\": 0.3},"
                + "{\"index\": 2, \"name\": \"Galaxy Note9\", \"before_cm\": 3.4, \"after_cm\": 0.7}]}");
            var (chip, tone, line, use) = AlignRules.Solved(better);
            Assert.AreEqual("Within 0.8 cm", chip);
            Assert.AreEqual(UiTone.Safe, tone);
            Assert.IsTrue(use, "Use these placements is the Primary");
            Assert.AreEqual("How far each camera put the Box from the others:", line);
            Assert.AreEqual("3.4 cm before", AlignRules.Before(better.Cameras[1].BeforeCm));
            Assert.AreEqual(("0.7 cm now", UiTone.Safe), AlignRules.After(better.Cameras[1].AfterCm));

            var worse = SolveAnswer.Parse("{\"ok\": true, \"better\": true, \"agree_cm\": 0.9, \"cameras\": ["
                + "{\"index\": 1, \"before_cm\": 0.6, \"after_cm\": 1.4}, {\"index\": 2, \"before_cm\": 3.4, \"after_cm\": 0.7}]}");
            Assert.IsFalse(worse.Better);
            (chip, tone, line, use) = AlignRules.Solved(worse);
            Assert.AreEqual(UiTone.Caution, tone);
            Assert.AreEqual(AlignRules.NotBetterWords, line);
            Assert.IsFalse(use, "Keep the old ones is the Primary");
        }

        static BoxPlacementView.Grid Room(int cameras = 2)
        {
            var g = new BoxPlacementView.Grid { CellM = 0.15f, X0 = -2f, Y0 = 0.6f, Cols = 27, Rows = 27 };
            g.Cameras = Enumerable.Repeat(cameras, g.Cols * g.Rows).ToArray();
            return g;
        }

        [Test]
        public void TheSpotsAreApartInsideTheBoundaryAndClearOfStand()
        {
            var boundary = new List<Vector2> { new Vector2(-1.5f, 0.8f), new Vector2(1.5f, 0.8f), new Vector2(1.5f, 4.0f), new Vector2(-1.5f, 4.0f) };
            var stand = new Vector2(0f, 3.5f);
            const float foot = 0.25f;
            var spots = AlignRules.ChooseSpots(Room(), boundary, stand, foot);
            Assert.AreEqual(4, spots.Count);
            for (int i = 0; i < spots.Count; i++)
            {
                Assert.IsTrue(AlignRules.Inside(boundary, spots[i]), "inside the boundary");
                Assert.GreaterOrEqual(AlignRules.EdgeDistance(boundary, spots[i]), AlignRules.ClearM + foot - 1e-4f, "the whole Box 0.3 m inside");
                Assert.GreaterOrEqual(AlignRules.StandClearance(stand, spots[i]), AlignRules.ClearM + foot - 1e-4f, "0.3 m clear of STAND");
                for (int j = 0; j < i; j++) Assert.GreaterOrEqual((spots[i] - spots[j]).magnitude, AlignRules.SpotsApartM - 1e-4f, "at least 1 m apart");
            }
            float span = spots.Max(p => p.x) - spots.Min(p => p.x) + spots.Max(p => p.y) - spots.Min(p => p.y);
            Assert.Greater(span, 2f);
        }

        [Test]
        public void SpotsNeedTwoCameras()
        {
            Assert.AreEqual(0, AlignRules.ChooseSpots(Room(1), null, null, 0.25f).Count, "no cell seen by two cameras");
            var g = Room(1);
            for (int col = 0; col < g.Cols; col++) g.Cameras[20 * g.Cols + col] = 2;
            var spots = AlignRules.ChooseSpots(g, null, null, 0.25f);
            Assert.GreaterOrEqual(spots.Count, 3, "1 m apart along the strip");
            foreach (var p in spots) Assert.AreEqual(g.Y0 + 20.5f * g.CellM, p.y, 1e-3f);
        }

        [Test]
        public void TheNeedsABoxCardSaysWhatIsLeft()
        {
            Assert.AreEqual("Box: fit 107 and 108 on Real objects, or skip them.", AlignRules.NeedsLine("Box", true, new List<int> { 107, 108 }));
            Assert.AreEqual("Box: fit 120 on Real objects, or skip it.", AlignRules.NeedsLine("Box", true, new List<int> { 120 }));
            Assert.AreEqual("Box: fit its markers on Real objects.", AlignRules.NeedsLine("Box", true, new List<int>()));
            Assert.AreEqual("Register it on Real objects and fit its markers.", AlignRules.NeedsLine(null, false, null));
        }

        [Test]
        public void TheSkeletonServicesAnswerIsRead()
        {
            var a = AlignAnswer.Parse("{\"ok\": true, \"id\": \"box_1\", \"still\": true, \"agree_cm\": 3.4, \"measured\": true,"
                + "\"cameras\": [{\"index\": 1, \"name\": \"Kinect colour\", \"seen\": true, \"offset_cm\": 0.6, \"codes\": [120], \"px\": 58},"
                + "{\"index\": 2, \"name\": \"Galaxy Note9\", \"seen\": false}],"
                + "\"spots\": [{\"n\": 1, \"height\": \"floor\", \"cameras\": 3, \"reads\": 7}],"
                + "\"refine\": {\"on\": true, \"last\": \"2026-11-29 23:40:00\", \"cm\": 0.3}}");
            Assert.IsTrue(a.Ok && a.Still && a.Measured);
            Assert.AreEqual(3.4f, a.AgreeCm, 1e-4f);
            Assert.AreEqual(1, a.SeenCount);
            Assert.AreEqual(0.6f, a.Cameras[0].OffsetCm, 1e-4f);
            CollectionAssert.AreEqual(new[] { 120 }, a.Cameras[0].Codes);
            Assert.AreEqual(-1f, a.Cameras[1].OffsetCm, "no offset for a camera that does not see it");
            Assert.AreEqual(7, a.Spots[0].Reads);
            Assert.AreEqual("When the Box is still and seen by two cameras, the placements are refined a little. Last: 23:40, 0.3 cm.", AlignRules.RefineLine(a));
        }
    }
}
