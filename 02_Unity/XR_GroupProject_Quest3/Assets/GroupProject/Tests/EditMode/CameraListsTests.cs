using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // Tests camera lists: scrolling, ordering, reconnecting and new states, and the '+N more' index
    public class CameraListsTests
    {
        static CameraServiceState State(params (string name, string source, string state)[] cams)
        {
            var s = new CameraServiceState { cams = new CameraEntry[cams.Length], phone_url = "https://192.168.1.20:8445" };
            for (int i = 0; i < cams.Length; i++) s.cams[i] = new CameraEntry { name = cams[i].name, device = cams[i].name, source = cams[i].source, state = cams[i].state };
            return s;
        }

        [Test]
        public void NewNeverLiesOverAListRowsState()
        {
            Assert.AreEqual(212f, CameraIndex.NameRoom(216f, 0f));
            Assert.AreEqual(212f - 40f - 8f, CameraIndex.NameRoom(216f, 40f), "New and the 8 before it fit before the state");
            Assert.AreEqual(0f, CameraIndex.NameRoom(30f, 40f), "never below nothing");
            Assert.AreEqual("A", MainMenu.AnchorLetter(0));
            Assert.AreEqual("C", MainMenu.AnchorLetter(2));
        }

        [Test]
        public void ANarrowFooterNeverCutsItsCodes()
        {
            // About 7 units a letter at 12
            float Measure(string s) => s.Length * 7f;
            Assert.AreEqual("Not in view", MainMenu.NarrowFooter(new int[0], 146f, Measure));
            Assert.AreEqual("1 marker · 109", MainMenu.NarrowFooter(new[] { 109 }, 146f, Measure));
            Assert.AreEqual("2 markers · 105 and 107", MainMenu.NarrowFooter(new[] { 107, 105 }, 205f, Measure));
            Assert.AreEqual("3 markers · 123, 126 and 127", MainMenu.NarrowFooter(new[] { 126, 123, 127 }, 205f, Measure), "wide enough: the codes");
            Assert.AreEqual("3 markers", MainMenu.NarrowFooter(new[] { 126, 123, 127 }, 146f, Measure), "too narrow: the count alone, never cut");
            Assert.AreEqual("5 markers", MainMenu.NarrowFooter(new[] { 120, 121, 122, 123, 124 }, 400f, Measure), "more than three: the count");
            Assert.AreEqual("1 marker · 109", MainMenu.NarrowFooter(new[] { 109 }, 10f, Measure), "one code: always its number");
        }

        [Test]
        public void AGridScrollsAndSettlesOnWholeRows()
        {
            var g = TileList.Geometry.Grid(2, new Vector2(461f, 307f), 16f, 630f);
            Assert.AreEqual(5, g.Lines(9), "nine items, five rows");
            Assert.AreEqual(5 * 323f - 16f, g.Length(9), 0.01f);
            Assert.AreEqual(5 * 323f - 16f - 630f, g.MaxOffset(9), 0.01f);
            Assert.AreEqual(0f, g.MaxOffset(4), "two rows fit: no scroll");
            Assert.AreEqual(new Vector2(477f, 323f), g.At(3));
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4, 5 }, g.ItemsInView(0f, 9, 1));
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, g.ItemsInView(0f, 9, 0));
            Assert.AreEqual(323f, g.Settle(40f, 9, 1), 0.01f);
            Assert.AreEqual(0f, g.Settle(40f, 9, 0), 0.01f);
            Assert.AreEqual(0f, g.Settle(300f, 9, -1), 0.01f);
            Assert.AreEqual(g.MaxOffset(9), g.Settle(g.MaxOffset(9) - 3f, 9, 1), 0.01f, "the very end is a stop");
            float o = g.Reveal(7, 0f, 9);
            Assert.AreEqual(3 * 323f + 307f - 630f, o, 0.01f);
            Assert.IsTrue(g.Whole(7, o));
            Assert.AreEqual(o, g.Reveal(6, o, 9), 0.01f, "already whole: no move");
            Assert.AreEqual(0f, g.Reveal(0, o, 9), 0.01f);
            g.Tail = 100f;
            Assert.AreEqual(5 * 323f - 16f + 100f, g.Length(9), 0.01f);
        }

        [Test]
        public void AStripScrollsSidewaysWithItsEndButtonsCounts()
        {
            var g = TileList.Geometry.Strip(new Vector2(170f, 160f), 16f, 728f);
            Assert.AreEqual(new Vector2(372f, 0f), g.At(2));
            Assert.AreEqual(0, g.Before(0f));
            Assert.AreEqual(2, g.After(0f, 6), "six tiles, four in view: \"2 ›\"");
            Assert.AreEqual(2, g.Before(372f), "moved on two tiles: \"‹ 2\"");
            Assert.AreEqual(0, g.After(372f, 6));
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4 }, g.ItemsInView(0f, 6, 1), "the next tile's picture too");
            Assert.AreEqual(186f, g.Settle(20f, 6, 1), 0.01f);
            Assert.AreEqual(0, g.After(0f, 4), "four tiles fit: no end button");
        }

        [Test]
        public void TheRosterKeepsOneOrder()
        {
            var r = new CameraRoster();
            var clock = new System.DateTime(2026, 12, 2, 12, 20, 0);
            var s = State(("Galaxy Note9", "phone:a", "ready"), ("Kinect colour", "kinect:color", "ready"), ("Shelf camera", "phone:b", "ready"),
                ("Old iPhone", "phone:c", "disconnected"));
            r.Update(s, 0f, clock);
            Assert.AreEqual(3, r.Live.Count);
            Assert.IsTrue(r.Live[0].Kinect && r.Live[0].Index == 2, "the Kinect first");
            Assert.AreEqual("Galaxy Note9", r.Live[1].Name);
            Assert.AreEqual("Shelf camera", r.Live[2].Name, "the phones as they joined (the camera service's order)");
            Assert.AreEqual(1, r.NotConnected.Count, "already stopped when first seen: not connected at once");
            Assert.AreEqual("Old iPhone", r.NotConnected[0].Name);
            Assert.IsFalse(r.Live[1].New, "cameras there at the start are not new");

            s.cams[0].state = "disconnected";
            r.Update(s, 5f, clock.AddSeconds(5));
            Assert.AreEqual("Galaxy Note9", r.Live[1].Name);
            Assert.IsTrue(r.Live[1].Reconnecting);
            r.Update(s, 15.5f, clock.AddSeconds(15));
            Assert.AreEqual(2, r.Live.Count);
            Assert.AreEqual("Galaxy Note9", r.NotConnected[0].Name, "after 10 s, with the ones not connected");
            Assert.AreEqual(clock, r.NotConnected[0].LastSeen, "last seen when it last sent pictures");
            s.cams[0].state = "ready";
            r.Update(s, 20f, clock.AddSeconds(20));
            Assert.AreEqual("Galaxy Note9", r.Live[1].Name);
            Assert.IsFalse(r.Live[1].New, "a camera back is not new");

            s.cams[2].name = s.cams[2].device = "Window phone";
            r.Update(s, 21f, clock.AddSeconds(21));
            Assert.AreEqual("Window phone", r.Live[2].Name);
            Assert.AreEqual(3, r.Live[2].Index);
        }

        [Test]
        public void ACameraThatJoinsIsNewForTenSeconds()
        {
            var r = new CameraRoster();
            var clock = new System.DateTime(2026, 12, 2, 13, 12, 0);
            var s = State(("Kinect colour", "kinect:color", "ready"), ("Left tripod", "phone:a", "ready"));
            r.Update(s, 0f, clock);
            Assert.IsNull(r.LastJoined);
            var more = State(("Kinect colour", "kinect:color", "ready"), ("Left tripod", "phone:a", "ready"), ("Left tripod 2", "phone:b", "ready"),
                ("Corner phone", "phone:c", "ready"));
            more.cams[2].given = "Left tripod";
            r.Update(more, 2f, clock.AddSeconds(2));
            Assert.AreEqual(4, r.Live.Count, "it goes at the end");
            Assert.AreEqual("Left tripod 2", r.Live[2].Name, "two live phones of one name show the camera service's names");
            Assert.IsTrue(r.Live[3].New);
            Assert.AreEqual("Corner phone", r.LastJoined.Name);
            Assert.IsTrue(r.JoinNoteShowing(11.9f));
            r.Update(more, 12.5f, clock.AddSeconds(12));
            Assert.IsFalse(r.Live[3].New, "New for 10 s");
            Assert.IsFalse(r.JoinNoteShowing(12.5f));

            var nine = State(("Kinect colour", "kinect:color", "ready"), ("A", "phone:1", "ready"), ("B", "phone:2", "ready"), ("C", "phone:3", "ready"),
                ("D", "phone:4", "ready"), ("E", "phone:5", "ready"), ("F", "phone:6", "ready"), ("G", "phone:7", "ready"), ("H", "phone:8", "disconnected"));
            var r9 = new CameraRoster();
            r9.Update(nine, 0f, clock);
            Assert.AreEqual(8, r9.Live.Count);
            Assert.AreEqual(1, r9.NotConnected.Count);
        }

        [Test]
        public void TheIndexEndsWithMoreWhenNamesDoNotFit()
        {
            var widths = new List<float> { 100f, 120f, 140f, 100f, 130f };
            float More(int n) => 90f;
            Assert.AreEqual(5, CameraIndex.Fitting(widths, 700f, More), "all fit: no \"+N more\"");
            Assert.AreEqual(3, CameraIndex.Fitting(widths, 480f, More));
            Assert.AreEqual(0, CameraIndex.Fitting(widths, 60f, More));
            Assert.Greater(CameraIndex.PillWidth("Corner phone", true, 13f, 28f), CameraIndex.PillWidth("Corner phone", false, 13f, 28f), "\"New\" makes room");
        }

        [Test]
        public void NoFixedCountOfCamerasIsLeft()
        {
            string runtime = System.IO.Path.Combine(Application.dataPath, "GroupProject", "Runtime");
            var files = new[] { "Menu/MainMenu.Cameras.cs", "Menu/MainMenu.QuestPages.cs", "Menu/MainMenu.BoxPlace.cs", "Menu/MainMenu.Panels.cs",
                "TrainerTablet.Tracking.cs", "TrainerTablet.Feeds.cs", "TrainerTablet.Guided.cs", "Calibration/SensorStatus.cs" };
            var banned = new[] { "PerPage", "MaxFeeds", "MaxTiles", "MaxSensorRows", "Mathf.Min(3,", "Take(3)", "< 3; i++) placeFeeds" };
            foreach (var f in files)
            {
                string text = System.IO.File.ReadAllText(System.IO.Path.Combine(runtime, f));
                foreach (var b in banned) StringAssert.DoesNotContain(b, text, f + " keeps a fixed number of cameras: " + b);
            }
        }

        [Test]
        public void ARoomCameraNeverPlacedSaysSo()
        {
            Assert.AreEqual(("Not placed", UiTone.Caution), MainMenu.RoomCameraChip(false, false, new System.DateTime(2026, 12, 2, 10, 36, 0), false));
            Assert.AreEqual(("Kept, 10:36", UiTone.Resting), MainMenu.RoomCameraChip(false, false, new System.DateTime(2026, 12, 2, 10, 36, 0)));
            Assert.AreEqual(("All of the board", UiTone.Safe), MainMenu.RoomCameraChip(true, true, null, false));
        }
    }
}
