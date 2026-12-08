using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // The main menu's Cameras views
    public class CamerasViewTests
    {
        static CameraServiceState State(params (string name, string source, string state)[] cams)
        {
            var s = new CameraServiceState { cams = new CameraEntry[cams.Length] };
            for (int i = 0; i < cams.Length; i++) s.cams[i] = new CameraEntry { name = cams[i].name, source = cams[i].source, state = cams[i].state };
            return s;
        }

        [Test]
        public void TheKinectComesFirstThenEachPhone()
        {
            var none = MainMenu.CamerasView.Slots(null);
            Assert.AreEqual(1, none.Count, "without the camera service: the Kinect alone");
            Assert.IsTrue(none[0].Kinect && none[0].Index == 0);

            var s = State(("Galaxy Note9", "phone:a", "streaming"), ("Kinect colour", "kinect:color", "streaming"), ("Iphone 13 promax", "phone:b", "disconnected"));
            var slots = MainMenu.CamerasView.Slots(s);
            Assert.AreEqual(3, slots.Count);
            Assert.IsTrue(slots[0].Kinect && slots[0].Index == 2, "the Kinect by its number in the camera service");
            Assert.AreEqual(1, slots[1].Index);
            Assert.AreEqual(3, slots[2].Index, "a phone that is not connected keeps its tile");

            var kinectOnly = MainMenu.CamerasView.Slots(State(("Kinect colour", "kinect:color", "streaming")));
            Assert.AreEqual(2, kinectOnly.Count, "no phone yet: one to join");
            Assert.IsTrue(!kinectOnly[1].Kinect && kinectOnly[1].Index == 0);

            var phonesOnly = MainMenu.CamerasView.Slots(State(("Galaxy Note9", "phone:a", "streaming")));
            Assert.IsTrue(phonesOnly[0].Kinect && phonesOnly[0].Index == 0, "the Kinect's tile stays, not listed");
        }

        [Test]
        public void OnlyAShownPhoneThatStoppedIsAFix()
        {
            var s = State(("Kinect colour", "kinect:color", "streaming"), ("Door phone", "phone:a", "streaming"), ("Old iPhone 8", "phone:b", "disconnected"),
                ("Door phone", "phone:c", "disconnected"));
            CollectionAssert.AreEqual(new[] { "Old iPhone 8" }, MainMenu.CamerasView.NotStreaming(s),
                "the stopped phone is a fix; Door phone's ghost beside its live self is not");
            s.cams[2].stale = true;
            s.cams[2].gone_s = 600f;
            CollectionAssert.IsEmpty(MainMenu.CamerasView.NotStreaming(s), "let go by the service: no fix left");
            CollectionAssert.IsEmpty(MainMenu.CamerasView.NotStreaming(null));
        }

        [Test]
        public void APhonesGhostGivesWayToItsLiveSelf()
        {
            var s = State(("Kinect colour", "kinect:color", "ready"), ("i phone 13 promax", "phone:ae3cc87e", "disconnected"),
                ("Galaxy Note9", "phone:e02f4ff4", "ready"), ("i phone 13 promax", "phone:cb342fcc", "calibrating"));
            var slots = MainMenu.CamerasView.Slots(s);
            Assert.AreEqual(3, slots.Count, "the Kinect, the Note9 and the live iPhone: no ghost");
            Assert.IsTrue(slots[0].Kinect && slots[0].Index == 1);
            Assert.AreEqual(3, slots[1].Index);
            Assert.AreEqual(4, slots[2].Index, "the live iPhone by its own number");
            CollectionAssert.AreEqual(new[] { 0, 2, 3 }, MainMenu.CamerasView.Shown(s));
            CollectionAssert.AreEqual(new[] { 1, 3, 4 }, MainMenu.CamerasView.ShownKinectFirst(s));
            Assert.IsTrue(MainMenu.CamerasView.Ghost(s.cams, 1));
            Assert.IsFalse(MainMenu.CamerasView.Ghost(s.cams, 3));

            var later = State(("iPhone 13 Pro Max", "phone:new", "streaming"), ("i-phone 13 promax", "phone:old", "disconnected"));
            CollectionAssert.AreEqual(new[] { 0 }, MainMenu.CamerasView.Shown(later));

            var gone = State(("Kinect colour", "kinect:color", "ready"), ("Galaxy Note9", "phone:a", "disconnected"));
            Assert.AreEqual(2, MainMenu.CamerasView.Slots(gone).Count);
            Assert.AreEqual(2, MainMenu.CamerasView.Slots(gone)[1].Index);

            var twice = State(("Galaxy Note9", "phone:a", "disconnected"), ("Galaxy Note9", "phone:b", "disconnected"));
            CollectionAssert.AreEqual(new[] { 1 }, MainMenu.CamerasView.Shown(twice));

            var two = State(("Phone", "phone:a", "streaming"), ("Phone", "phone:b", "streaming"), ("Phone", "phone:c", "disconnected"));
            CollectionAssert.AreEqual(new[] { 0, 1 }, MainMenu.CamerasView.Shown(two));

            var many = State(("Kinect colour", "kinect:color", "ready"), ("Pixel 8", "phone:p", "disconnected"), ("Galaxy Note9", "phone:a", "ready"),
                ("Cam 4", "phone:4", "ready"), ("Cam 5", "phone:5", "ready"), ("Cam 6", "phone:6", "ready"), ("Cam 7", "phone:7", "ready"));
            Assert.AreEqual(7, MainMenu.CamerasView.Slots(many).Count);
            Assert.IsFalse(MainMenu.CamerasView.SameName(many.cams[1], many.cams[2]));
            Assert.IsTrue(MainMenu.CamerasView.SameName(later.cams[0], later.cams[1]));

            var blank = State(("", "phone:a", "disconnected"), ("", "phone:b", "streaming"));
            CollectionAssert.AreEqual(new[] { 0, 1 }, MainMenu.CamerasView.Shown(blank));
        }

        [Test]
        public void StaleCamerasAreLeftOut()
        {
            var s = State(("Kinect colour", "kinect:color", "ready"), ("Pixel 8", "phone:p", "disconnected"), ("Galaxy Note9", "phone:a", "ready"),
                ("Left tripod", "phone:l", "ready"), ("Left tripod", "phone:m", "ready"));
            s.cams[1].stale = true;
            s.cams[1].gone_s = 700f;
            s.cams[4].name = s.cams[4].device = "Left tripod 2";
            s.cams[4].given = "Left tripod";
            CollectionAssert.AreEqual(new[] { 0, 2, 3, 4 }, MainMenu.CamerasView.Shown(s), "the stale Pixel left out, numbers kept");
            var slots = MainMenu.CamerasView.Slots(s);
            Assert.AreEqual(4, slots.Count);
            Assert.AreEqual(5, slots[3].Index);
            Assert.AreEqual("Left tripod 2", UiCopy.DeviceName(s.cams[4].Label), "device is the name shown");
            Assert.IsFalse(MainMenu.CamerasView.SameName(s.cams[3], s.cams[4]), "two live phones under one name are two cameras");

            var gone = State(("Kinect colour", "kinect:color", "ready"), ("Pixel 8", "phone:p", "disconnected"));
            gone.cams[1].stale = true;
            Assert.AreEqual(2, MainMenu.CamerasView.Slots(gone).Count);
            Assert.AreEqual(0, MainMenu.CamerasView.Slots(gone)[1].Index);

            var live = State(("Kinect colour", "kinect:color", "ready"), ("i phone 13 promax", "phone:ae3cc87e", "disconnected"),
                ("Galaxy Note9", "phone:e02f4ff4", "ready"), ("i phone 13 promax", "phone:cb342fcc", "ready"), ("Pixel 8", "phone:p", "disconnected"));
            live.cams[4].stale = true;
            var chip = MenuStatus.Cameras(live, new System.Collections.Generic.List<BoardView>(), false, 3);
            Assert.AreEqual("3 of 3", chip.Word);
            Assert.AreEqual(UiTone.Safe, chip.Tone, "the ghost iPhone and the stale Pixel are not 'not connected'");
            Assert.AreEqual("3 cameras connected", MenuStatus.Cameras(live, new System.Collections.Generic.List<BoardView>()).Line);
        }

        static BoardView Board(int points, bool seen, bool readable, bool whole, params string[] edges) =>
            new BoardView { Points = points, PointsOf = 92, Seen = seen, Readable = readable, Whole = whole, OffEdges = edges };

        [Test]
        public void TheChipCountsTheBoardOrSaysWhatTheCameraDoes()
        {
            Assert.AreEqual(("Not connected", UiTone.Caution), MainMenu.CamerasView.Chip("disconnected", null));
            Assert.AreEqual(("Standby", UiTone.Resting), MainMenu.CamerasView.Chip("standby", Board(92, true, true, true)));
            Assert.AreEqual(("Live", UiTone.Resting), MainMenu.CamerasView.Chip("streaming", null), "no count known");
            Assert.AreEqual(("No board", UiTone.Caution), MainMenu.CamerasView.Chip("streaming", Board(0, false, false, false)));
            Assert.AreEqual(("92 of 92", UiTone.Safe), MainMenu.CamerasView.Chip("streaming", Board(92, true, true, true)));
            Assert.AreEqual(("55 of 92", UiTone.Caution), MainMenu.CamerasView.Chip("streaming", Board(55, true, true, false, "left")));
        }

        [Test]
        public void TheFooterSaysWhatIsWrongWithTheBoard()
        {
            Assert.AreEqual("", MainMenu.CamerasView.Problem(null));
            Assert.AreEqual("", MainMenu.CamerasView.Problem(Board(92, true, true, true)));
            Assert.AreEqual("No board in the picture", MainMenu.CamerasView.Problem(Board(0, false, false, false)));
            Assert.AreEqual("Board not readable", MainMenu.CamerasView.Problem(Board(12, true, false, false)));
            Assert.AreEqual("Board cut off at the left edge", MainMenu.CamerasView.Problem(Board(60, true, true, false, "left")));
            Assert.AreEqual("Board cut off at the left and top edges", MainMenu.CamerasView.Problem(Board(50, true, true, false, "left", "top")));

            Assert.AreEqual("30 frames a second · 40 ms", MainMenu.CamerasView.Rate("streaming", 29.6f, 40.2f));
            Assert.AreEqual("1 frame a second", MainMenu.CamerasView.Rate("streaming", 1f, -1f), "delay not measured yet");
            Assert.AreEqual("", MainMenu.CamerasView.Rate("standby", 0f, -1f));

            Assert.AreEqual("Colour 1920 × 1080", MainMenu.CamerasView.Resolution(new BoardView { Width = 1920, Height = 1080 }, true));
            Assert.AreEqual("1280 × 720", MainMenu.CamerasView.Resolution(new BoardView { Width = 1280, Height = 720 }, false));
            Assert.AreEqual("", MainMenu.CamerasView.Resolution(new BoardView(), false));
        }

        [Test]
        public void APhoneSaysWhenItWasLastSeen()
        {
            Assert.AreEqual("Not seen yet", MainMenu.CamerasView.LastSeen(-1f));
            Assert.AreEqual("Not seen yet", MainMenu.CamerasView.LastSeen(float.NaN));
            Assert.AreEqual("Last seen just now", MainMenu.CamerasView.LastSeen(20f));
            Assert.AreEqual("Last seen 10 min ago", MainMenu.CamerasView.LastSeen(600f));
            Assert.AreEqual("Last seen 2 h ago", MainMenu.CamerasView.LastSeen(7300f));
        }

        [Test]
        public void TheSummaryLineCountsThePictures()
        {
            StringAssert.EndsWith("in all three pictures.", MainMenu.CamerasView.SummaryLine(3));
            StringAssert.EndsWith("in both pictures.", MainMenu.CamerasView.SummaryLine(2));
            StringAssert.EndsWith("in every picture.", MainMenu.CamerasView.SummaryLine(5));
            StringAssert.StartsWith("Each camera must read all 92 points of the board.", MainMenu.CamerasView.SummaryLine(1));
        }

        [Test]
        public void APictureFillsItsFrameOnlyWhenItsShapeIsClose()
        {
            var box = new Vector2(434f, 228f);
            var size = MainMenu.CamerasView.FitPicture(16f / 9f, box, out Rect uv);
            Assert.AreEqual(box, size, "a 16:9 picture fills the frame");
            Assert.AreEqual(1f, uv.width, 1e-4f);
            Assert.Less(uv.height, 1f);
            Assert.AreEqual((1f - uv.height) / 2f, uv.y, 1e-4f, "cropped evenly top and bottom");

            size = MainMenu.CamerasView.FitPicture(9f / 16f, box, out uv);
            Assert.AreEqual(228f, size.y, 1e-3f, "a portrait picture shows whole");
            Assert.AreEqual(228f * 9f / 16f, size.x, 1e-3f);
            Assert.AreEqual(new Rect(0f, 0f, 1f, 1f), uv);

            size = MainMenu.CamerasView.FitPicture(0f, box, out uv);
            Assert.AreEqual(box, size, "no shape known");
        }

        [Test]
        public void TheKinectStandsInOnlyForABodyFromTheCameras()
        {
            int kinect = TrainerBody.Choices.Length - 1;
            Assert.IsTrue(MainMenu.CamerasView.KinectStandsIn(true, false, 0));
            Assert.IsFalse(MainMenu.CamerasView.KinectStandsIn(true, false, kinect), "the Kinect chosen");
            Assert.IsFalse(MainMenu.CamerasView.KinectStandsIn(true, true, 0), "the fused body in use");
            Assert.IsFalse(MainMenu.CamerasView.KinectStandsIn(false, false, 0), "not the live Kinect");
        }

        [Test]
        public void TheStandInLineNamesWhatTheChosenBodyWaitsFor()
        {
            int camerasHeadset = System.Array.FindIndex(TrainerBody.Choices, c => c.Label == "Cameras + headset");
            int cameras = System.Array.FindIndex(TrainerBody.Choices, c => c.Label == "Cameras");
            Assert.AreEqual("The Kinect stands in until the skeleton service answers.", MainMenu.CamerasView.StandInLine(camerasHeadset, false, false, false));
            Assert.AreEqual("The Kinect stands in until the cameras find a body.", MainMenu.CamerasView.StandInLine(camerasHeadset, true, false, false));
            Assert.AreEqual("The Kinect stands in until the headset is tracked.", MainMenu.CamerasView.StandInLine(camerasHeadset, true, true, false));
            Assert.AreEqual("The Kinect stands in until the chosen body arrives.", MainMenu.CamerasView.StandInLine(cameras, true, true, false), "no headset needed");
            Assert.AreEqual("The Kinect stands in until the chosen body arrives.", MainMenu.CamerasView.StandInLine(camerasHeadset, true, true, true));
        }
    }
}
