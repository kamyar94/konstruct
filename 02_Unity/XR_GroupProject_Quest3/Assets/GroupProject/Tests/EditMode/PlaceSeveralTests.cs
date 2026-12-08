using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // Place object with several objects
    public class PlaceSeveralTests
    {
        static readonly DateTime Calibrated = new DateTime(2026, 11, 30, 14, 0, 0);

        static KeptPlace Kept(string id, Vector2 xy, float yaw, int hour, int minute) => new KeptPlace
        {
            id = id, name = id, saved = new DateTime(2026, 11, 30, hour, minute, 0).ToString(KeptPlace.TimeFormat), map_xy = new[] { xy.x, xy.y }, yaw_deg = yaw,
        };

        [Test]
        public void EachRowSaysItsState()
        {
            Assert.AreEqual(("To do", UiTone.Caution), PlaceList.Row(null, "box_2", Calibrated, true, Vector2.zero, 0f), "not kept, read now");
            Assert.AreEqual(("Not seen", UiTone.Resting), PlaceList.Row(null, "box_2", Calibrated, false, Vector2.zero, 0f), "not kept, no camera reads it");
            var k = Kept("box_2", new Vector2(-0.8f, 1.8f), 180f, 14, 40);
            Assert.AreEqual(("Kept 14:40", UiTone.Safe), PlaceList.Row(k, "box_2", Calibrated, false, Vector2.zero, 0f), "kept, not seen since");
            Assert.AreEqual(("Kept 14:40", UiTone.Safe), PlaceList.Row(k, "box_2", Calibrated, true, new Vector2(-0.75f, 1.84f), 165f), "within 10 cm and 20 degrees");
            Assert.AreEqual(("Moved", UiTone.Caution), PlaceList.Row(k, "box_2", Calibrated, true, new Vector2(-0.6f, 1.8f), 180f), "20 cm away");
            Assert.AreEqual(("Moved", UiTone.Caution), PlaceList.Row(k, "box_2", Calibrated, true, new Vector2(-0.8f, 1.8f), 155f), "turned 25 degrees");
            var before = Kept("box_2", new Vector2(-0.8f, 1.8f), 180f, 13, 10);
            Assert.AreEqual("To do", PlaceList.Row(before, "box_2", Calibrated, true, new Vector2(-0.8f, 1.8f), 180f).word, "kept before the calibration");
            Assert.AreEqual("Not seen", PlaceList.Row(k, "box_3", Calibrated, false, Vector2.zero, 0f).word, "another object's keeping");
            Assert.AreEqual(("To do", UiTone.Caution), PlaceList.Row(k, "box_2", Calibrated, false, Vector2.zero, 0f, true), "too near the yellow line");
            var square = new[] { new Vector2(0f, 0f), new Vector2(2f, 0f), new Vector2(2f, 2f), new Vector2(0f, 2f) };
            Assert.AreEqual(0.10f, PlaceList.InsideBy(square, new Vector2(0.10f, 1f)), 1e-4f, "10 cm inside");
            Assert.AreEqual(1f, PlaceList.InsideBy(square, new Vector2(1f, 1f)), 1e-4f);
            Assert.Less(PlaceList.InsideBy(square, new Vector2(-0.2f, 1f)), 0f, "outside");
            StringAssert.Contains("the yellow line", PlaceList.RuleWords);
            Assert.AreEqual(("Seen by 3 cameras", PlaceList.SpotComingWords), PlaceList.WithoutSpot(true, 3, ""));
            Assert.AreEqual(("Seen by 1 camera", "x"), PlaceList.WithoutSpot(true, 1, "x"));
            Assert.AreEqual("Not seen yet", PlaceList.WithoutSpot(false, 3, "").headline);
            Assert.AreEqual("Not seen yet", PlaceList.WithoutSpot(true, 0, "").headline, "seen by no room camera is not seen");
            Assert.AreEqual("The object service cannot work out the best spot yet.", PlaceList.NoAnswerWords(true, 0), "/objects answers: the spot, not the service");
            Assert.AreEqual("The object service is not answering.", PlaceList.NoAnswerWords(false, 0));
            Assert.AreEqual(PlaceList.MapComingWords, PlaceList.MapEmptyWords(true), "placed cameras: no calibrate");
            Assert.AreEqual("Calibrate to place the cameras.", PlaceList.MapEmptyWords(false));
            Assert.IsTrue(PlaceList.SeenNow(false, false, true), "no answer: /objects sees it, so the row is seen too");
            Assert.IsFalse(PlaceList.SeenNow(true, false, true), "with an answer, the answer decides");
            Assert.IsTrue(PlaceList.SeenNow(true, true, false));
        }

        [Test]
        public void TheSidebarChipMovedWinsAndKeptOnlyWhenEveryOneIs()
        {
            Assert.AreEqual(("Moved", UiTone.Caution), PlaceList.Step(new[] { "Kept 14:40", "To do", "Moved" }));
            Assert.AreEqual(("To do", UiTone.Caution), PlaceList.Step(new[] { "Kept 14:40", "Not seen" }));
            Assert.AreEqual(("To do", UiTone.Caution), PlaceList.Step(new[] { "To do" }));
            Assert.AreEqual(("Kept", UiTone.Safe), PlaceList.Step(new[] { "Kept 14:40", "Kept 14:52" }));
            Assert.AreEqual(("", UiTone.Resting), PlaceList.Step(new string[0]), "no real object: no chip");
            Assert.AreEqual("1 of 3 kept", PlaceList.KeptLine(new[] { "Kept 14:40", "To do", "Not seen" }));

            Assert.AreEqual("Place the Box where the cameras see it best.", PlaceList.StepLine(new[] { "Box" }, new[] { "Not seen" }));
            Assert.AreEqual("The Box moved since it was kept: place it again.", PlaceList.StepLine(new[] { "Box" }, new[] { "Moved" }));
            Assert.AreEqual("Place Box.\nSmall box moved since it was kept: place it again.",
                PlaceList.StepLine(new[] { "Large box", "Box", "Small box" }, new[] { "Kept 14:40", "To do", "Moved" }));
            Assert.AreEqual("Every object is kept where the cameras see it.", PlaceList.StepLine(new[] { "Large box", "Box" }, new[] { "Kept 14:40", "Kept 14:52" }));
        }

        [Test]
        public void PlaceNextPicksTheFirstLeftInTheListsOrder()
        {
            Assert.AreEqual(1, PlaceList.Next(new[] { "Kept 14:40", "Not seen", "To do" }));
            Assert.AreEqual(0, PlaceList.Next(new[] { "Moved", "To do" }), "Moved counts as left");
            Assert.AreEqual(2, PlaceList.Next(new[] { "Kept 14:40", "Kept 14:52", "To do" }));
            Assert.AreEqual(-1, PlaceList.Next(new[] { "Kept 14:40", "Kept 14:52" }), "every one kept: nothing next");
        }

        [Test]
        public void WithOneObjectTheHeaderIsAsBuilt()
        {
            Assert.AreEqual("Place the object", PlaceList.Title(1));
            Assert.AreEqual("Put the Box where the cameras see it best, then start.", PlaceList.Line(1, "Box"));
            Assert.AreEqual("Place the objects", PlaceList.Title(3));
            Assert.AreEqual("Put each one where the cameras see it best, then start.", PlaceList.Line(3, "Box"));
        }

        [Test]
        public void TheTilesUseShortNamesAndTheCodesRead()
        {
            Assert.AreEqual("Note9", PlaceList.ShortName("Galaxy Note9"));
            Assert.AreEqual("iPhone", PlaceList.ShortName("iPhone 13 Pro Max"));
            Assert.AreEqual("Kinect", PlaceList.ShortName("Kinect colour"));
            Assert.AreEqual("S25", PlaceList.ShortName("Samsung Galaxy S25 Ultra"));
            Assert.AreEqual("Pixel", PlaceList.ShortName("Pixel"));
            Assert.AreEqual("Reads 105 and 107", PlaceList.Reads(new[] { 105, 107 }));
            Assert.AreEqual("Reads 105, 107 and 108", PlaceList.Reads(new[] { 105, 107, 108 }));
            Assert.AreEqual("Reads 109", PlaceList.Reads(new[] { 109 }));
            Assert.AreEqual("", PlaceList.Reads(new int[0]));
        }

        [Test]
        public void TheAnswerForSeveralObjectsGivesEachItsOwn()
        {
            string json = "{\"ok\": true, \"message\": \"2 objects.\", \"order\": [\"box_3\", \"box_2\"], \"apart\": false, \"between_m\": 0.3,"
                + "\"cameras\": [{\"name\": \"Kinect colour\", \"index\": 1, \"map_xy\": [0, 0], \"facing_deg\": 0, \"size\": [1920, 1080]}],"
                + "\"map\": {\"origin\": [0, 0, 0], \"right\": [1, 0, 0], \"forward\": [0, 0, 1], \"cell_m\": 0.5, \"x0\": -1.0, \"y0\": 1.0, \"cols\": 2, \"rows\": 2},"
                + "\"objects\": ["
                + "{\"id\": \"box_3\", \"name\": \"Large box\", \"order\": 1, \"kept\": true, \"best\": {\"map_xy\": [0.6, 2.6], \"yaw_deg\": 30, \"cameras\": 3, \"reads\": 8,"
                + " \"footprint_xy\": [[0.4, 2.4], [0.8, 2.4], [0.8, 2.8], [0.4, 2.8]]}, \"now\": {\"state\": \"held\", \"map_xy\": [0.6, 2.6], \"yaw_deg\": 30, \"seen_by\": []},"
                + " \"map\": {\"cameras\": [3, 3, 2, 1]}},"
                + "{\"id\": \"box_2\", \"name\": \"Box\", \"order\": 2, \"kept\": false, \"best\": {\"map_xy\": [-0.8, 1.8], \"yaw_deg\": 180, \"cameras\": 2, \"reads\": 5, \"gave_way\": true,"
                + " \"alone\": {\"map_xy\": [0.5, 2.5], \"yaw_deg\": 0, \"cameras\": 3, \"reads\": 9}},"
                + " \"now\": {\"state\": \"tracked\", \"map_xy\": [-0.6, 2.2], \"yaw_deg\": 150, \"seen_by\": [{\"index\": 1, \"markers\": [105, 107]}],"
                + " \"footprint_xy\": [[-0.8, 2.0], [-0.4, 2.0], [-0.4, 2.4], [-0.8, 2.4]]}, \"map\": {\"cameras\": [1, 2, 2, 0]}}]}";
            var j = PlaceList.ParseJoint(json);
            Assert.IsNotNull(j);
            Assert.IsFalse(j.Apart);
            CollectionAssert.AreEqual(new[] { "box_3", "box_2" }, j.Order);
            Assert.AreEqual(2, j.Views.Count);
            var large = j.Views["box_3"];
            Assert.IsTrue(large.Kept);
            Assert.AreEqual(1, large.Order);
            Assert.AreEqual("Large box", large.Name);
            Assert.AreEqual(4, large.Best.FootprintXY.Length);
            Assert.IsTrue(large.Map.Known, "the shared frame with its own coverage");
            Assert.AreEqual(3, large.Map.At(0, 0));
            Assert.AreEqual(1, large.Cameras.Count, "the shared cameras");
            var box = j.Views["box_2"];
            Assert.IsTrue(box.Best.GaveWay);
            Assert.IsFalse(box.Kept);
            Assert.AreEqual(2, box.Map.At(1, 0));
            Assert.AreEqual(0, box.Map.At(1, 1));
            Assert.AreEqual(1, box.Now.Cameras);
            Assert.AreEqual(4, box.Now.FootprintXY.Length);
            Assert.AreEqual(0, large.Now.FootprintXY.Length, "none given");

            Assert.IsNull(PlaceList.ParseJoint("{\"ok\": true, \"best\": {\"map_xy\": [0, 2]}}"), "a single answer");
            Assert.IsNull(PlaceList.ParseJoint("{\"ok\": false, \"message\": \"No object box_9.\"}"));
            Assert.IsNull(PlaceList.ParseJoint(null));
        }

        // object_place.json keeps one entry per object
        [Test]
        public void KeepingOneObjectKeepsTheOthers()
        {
            string path = Path.Combine(Path.GetTempPath(), "xre_object_place_several.json");
            KeptPlace.OverridePath = path;
            try
            {
                if (File.Exists(path)) File.Delete(path);
                KeptPlace.Reload();
                Assert.AreEqual(0, KeptPlace.All.Count);
                KeptPlace.Keep("box_3", "Large box", new Vector2(0.6f, 2.6f), 30f, new Vector3(-0.6f, 0f, 2.6f), new DateTime(2026, 11, 30, 14, 40, 0));
                KeptPlace.Keep("box_2", "Box", new Vector2(-0.8f, 1.8f), 180f, new Vector3(0.8f, 0f, 1.8f), new DateTime(2026, 11, 30, 14, 52, 0));
                KeptPlace.Keep("box_3", "Large box", new Vector2(0.7f, 2.5f), 35f, new Vector3(-0.7f, 0f, 2.5f), new DateTime(2026, 11, 30, 14, 58, 0));
                KeptPlace.Reload();
                Assert.AreEqual(2, KeptPlace.All.Count, "one entry per object");
                Assert.AreEqual("14:52", KeptPlace.Of("box_2").Clock, "box_2 untouched");
                Assert.AreEqual(0.7f, KeptPlace.Of("box_3").MapXY.x, 1e-5f, "box_3 replaced");
                Assert.AreEqual("box_3", KeptPlace.Current.id, "the newest");
                string text = File.ReadAllText(path);
                StringAssert.Contains("\"places\"", text);
                var top = JsonUtility.FromJson<KeptPlace>(text);
                Assert.AreEqual("box_3", top.id, "the newest at the top level");
                Assert.IsFalse(File.Exists(path + ".tmp"));

                Assert.IsTrue(KeptPlace.Drop("box_3"));
                Assert.IsFalse(KeptPlace.Drop("box_3"));
                KeptPlace.Reload();
                Assert.AreEqual(1, KeptPlace.All.Count);
                Assert.IsNull(KeptPlace.Of("box_3"));

                File.WriteAllText(path, "{\"id\": \"box_2\", \"name\": \"Box\", \"saved\": \"2026-11-30 13:05:00\", \"map_xy\": [-0.8, 1.8], \"kinect_p\": [0.8, 0, 1.8], \"yaw_deg\": 180}");
                KeptPlace.Reload();
                Assert.AreEqual(1, KeptPlace.All.Count);
                Assert.AreEqual("13:05", KeptPlace.Of("box_2").Clock);
            }
            finally
            {
                KeptPlace.OverridePath = null;
                KeptPlace.Reload();
                if (File.Exists(path)) File.Delete(path);
            }
        }
    }
}
