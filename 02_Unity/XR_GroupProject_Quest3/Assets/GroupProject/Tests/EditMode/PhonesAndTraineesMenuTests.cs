using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace XRE.GroupProject.Tests
{
    // Tests menu fixes: Placing state for phones, camera stand lookup, new trainee, step page tabs
    public class PhonesAndTraineesMenuTests
    {
        static CameraEntry Phone(string name, string source, string shown = null) =>
            new CameraEntry { name = name, device = shown ?? name, given = shown != null ? name : "", source = source, state = "ready" };

        static BoardResult Reading(DateTime at, params (string name, string source, bool placeAgain)[] cams) =>
            new BoardResult
            {
                saved = true, ReadAt = at,
                cameras = cams.Select(c => new BoardCamera { name = c.name, source = c.source, found = true, place_again = c.placeAgain }).ToArray(),
            };

        [Test]
        public void APhoneBeingPlacedFromTheBoardSaysSo()
        {
            var now = new DateTime(2026, 12, 2, 18, 35, 10);
            var r = Reading(now.AddSeconds(-5), ("Kinect colour", "kinect:color", true), ("i phone 13 promax", "phone:b", true), ("Galaxy Note9", "phone:a", true));
            Assert.IsTrue(MainMenu.Placing(r, Phone("Galaxy Note9", "phone:a"), now));
            Assert.IsTrue(MainMenu.Placing(r, Phone("iPhone 13 Pro Max", "phone:b"), now), "the name as the trainer shows it");
            Assert.IsFalse(MainMenu.Placing(r, Phone("Door phone", "phone:f"), now), "not in the reading");
            Assert.IsFalse(MainMenu.Placing(r, new CameraEntry { name = "Kinect colour", source = "kinect:color" }, now), "the Kinect is placed by the trainer itself");
            Assert.IsFalse(MainMenu.Placing(r, Phone("Galaxy Note9", "phone:a"), now.AddSeconds(MainMenu.PlacingSeconds)), "long after the reading: not placed");
            var second = Reading(now, ("Galaxy Note9", "phone:a", false));
            Assert.IsFalse(MainMenu.Placing(second, Phone("Galaxy Note9", "phone:a"), now));
            var noKinect = Reading(now, ("Galaxy Note9", "phone:a", true));
            Assert.IsFalse(MainMenu.Placing(noKinect, Phone("Galaxy Note9", "phone:a"), now));
            var given = Reading(now, ("Kinect colour", "kinect:color", false), ("iPhone", "phone:c", true));
            Assert.IsTrue(MainMenu.Placing(given, Phone("iPhone", "phone:c", "iPhone 2"), now));
            StringAssert.StartsWith("Placing", MainMenu.PlacingWord);
        }

        [Test]
        public void AStandIsFoundAfterTheCameraServiceNumbersThePhonesAgain()
        {
            var note9 = new CameraPlace { Name = "Galaxy Note9", Source = "phone:e02f4ff4", HasPose = true };
            var iphone = new CameraPlace { Name = "iPhone", Source = "phone:77aa", HasPose = true };
            Assert.IsTrue(MainMenu.SameCamera(note9, Phone("Galaxy Note9", "phone:e02f4ff4")), "by its id");
            Assert.IsTrue(MainMenu.SameCamera(note9, Phone("Galaxy Note9", "phone:9c01")), "back under a new id: by its name");
            Assert.IsTrue(MainMenu.SameCamera(note9, Phone("Shelf phone", "phone:e02f4ff4")), "renamed: by its id");
            Assert.IsTrue(MainMenu.SameCamera(iphone, Phone("iPhone", "phone:5511", "iPhone 2")), "shown as iPhone 2: by the name it was given");
            Assert.IsFalse(MainMenu.SameCamera(note9, Phone("Door phone", "phone:0001")));
        }

        [Test]
        public void ANewTraineeIsSelectedShownFirstAndSaid()
        {
            var all = new List<TraineeProfile>();
            foreach (var n in new[] { "Ali", "Bea", "Cal", "Dee", "Eve", "Fay", "Gus", "Hal", "Robin" }) all.Add(new TraineeProfile { name = n });
            var shown = MainMenu.ChosenFirst(all, "robin");
            Assert.AreEqual("Robin", shown[0].name, "the one chosen first: never past the list's seven rows");
            Assert.AreEqual(all.Count, shown.Count);
            Assert.AreEqual("Ali", shown[1].name, "the others as they are kept");
            Assert.AreEqual("Ali", MainMenu.ChosenFirst(all, "")[0].name, "none chosen: as kept");
            Assert.AreEqual("Added Robin.", MainMenu.AddedTraineeWords("Robin", false));
            Assert.AreEqual("RObin was already here: selected.", MainMenu.AddedTraineeWords("RObin", true));
            Assert.IsTrue(MenuPointers.KeepsFocus(true, true), "a stray headset press keeps the name being typed");
            Assert.IsFalse(MenuPointers.KeepsFocus(true, false), "the laptop's click elsewhere ends typing, as usual");
            Assert.IsFalse(MenuPointers.KeepsFocus(false, true));
        }

        [Test]
        public void AStepsPagesCarryTasksBesideHome()
        {
            foreach (var p in new[] { TrainerTablet.Page.Demo, TrainerTablet.Page.Practice, TrainerTablet.Page.Feedback, TrainerTablet.Page.Retry })
                Assert.IsTrue(TrainerTablet.TasksBesideHome(p), p.ToString());
            foreach (var p in new[] { TrainerTablet.Page.Home, TrainerTablet.Page.Tasks, TrainerTablet.Page.TeachStep })
                Assert.IsFalse(TrainerTablet.TasksBesideHome(p), p.ToString());
        }
    }
}
