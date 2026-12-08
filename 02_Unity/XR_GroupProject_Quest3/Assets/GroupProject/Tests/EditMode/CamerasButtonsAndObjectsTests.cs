using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject.Tests
{
    // Tests camera placements, hands-free control, real box use, cleaned object path, box placement
    public class CamerasButtonsAndObjectsTests
    {
        static CameraServiceState Cams(params string[] states)
        {
            var s = new CameraServiceState { cams = new CameraEntry[states.Length] };
            for (int i = 0; i < states.Length; i++)
                s.cams[i] = new CameraEntry { name = i == 0 ? "Kinect colour" : "Phone " + i, source = i == 0 ? "kinect:colour" : "phone:" + i, state = states[i] };
            return s;
        }

        [Test]
        public void CamerasCountTheirPlacementsOutsideCalibrating()
        {
            var state = Cams("streaming", "streaming", "streaming");
            var none = new List<BoardView> { new BoardView { Seen = false }, new BoardView { Seen = false }, new BoardView { Seen = false } };
            var all = MenuStatus.Cameras(state, none, false, 3);
            Assert.AreEqual("3 of 3", all.Word, "the sidebar's chip");
            Assert.AreEqual("3 of 3 placed", all.Line);
            Assert.AreEqual(UiTone.Safe, all.Tone, "the board put away is no problem once placed");
            var two = MenuStatus.Cameras(state, none, false, 2);
            Assert.AreEqual("2 of 3", two.Word);
            Assert.AreEqual(UiTone.Caution, two.Tone);
            StringAssert.Contains("not placed yet", two.Line);
            var off = MenuStatus.Cameras(Cams("streaming", "disconnected", "streaming"), none, false, 2);
            Assert.AreEqual("2 of 2", off.Word);
            Assert.AreEqual(UiTone.Safe, off.Tone);
            StringAssert.Contains("Phone 1 not connected", off.Line);
            Assert.AreEqual(UiTone.Caution, MenuStatus.Cameras(Cams("streaming", "disconnected", "streaming"), none, false, 1).Tone, "one live camera not placed");
            var reading = MenuStatus.Cameras(state, none, true, 3);
            Assert.AreEqual("0 of 3", reading.Word);
            Assert.AreEqual(UiTone.Caution, reading.Tone);
        }

        [Test]
        public void CameraTilesShowPlacedOutsideCalibrating()
        {
            var noBoard = new BoardView { Seen = false };
            Assert.AreEqual(("Placed", UiTone.Safe), MainMenu.CamerasView.Chip("streaming", noBoard, false, true));
            Assert.AreEqual(("Not placed", UiTone.Caution), MainMenu.CamerasView.Chip("streaming", noBoard, false, false));
            Assert.AreEqual(("Live", UiTone.Resting), MainMenu.CamerasView.Chip("streaming", noBoard, false, null));
            Assert.AreEqual(("Not connected", UiTone.Caution), MainMenu.CamerasView.Chip("disconnected", noBoard, false, true));
            Assert.AreEqual(("No board", UiTone.Caution), MainMenu.CamerasView.Chip("streaming", noBoard, true, true), "while calibrating: the board");
        }

        [Test]
        public void PlacementsAreMatchedToTheCameraServicesCameras()
        {
            var cam = new CameraEntry { name = "i phone 13 promax", source = "phone:ae3cc87e", device = "iPhone 13 Pro Max" };
            Assert.IsTrue(MainMenu.SameCamera(new CameraPlace { Name = "x", Source = "phone:ae3cc87e" }, cam), "by source");
            Assert.IsTrue(MainMenu.SameCamera(new CameraPlace { Name = "I phone 13 Pro Max" }, cam), "by name, case and spaces aside");
            Assert.IsFalse(MainMenu.SameCamera(new CameraPlace { Name = "Galaxy Note9" }, cam));
        }

        [Test]
        public void ButtonsAnswerToTheirLabels()
        {
            Assert.AreEqual("Start", VoiceWords.WordOf("Start"));
            Assert.AreEqual("Add step", VoiceWords.WordOf("Add step"), "two words at most");
            Assert.AreEqual("Play back", VoiceWords.WordOf("Play back this"));
            Assert.IsTrue(VoiceWords.IsMarked("Teach"));
            Assert.IsTrue(VoiceWords.IsMarked("Corner"), "Back or Home");
            Assert.IsFalse(VoiceWords.IsMarked("Delete"), "Delete step: by hand or by look only");
            Assert.IsFalse(VoiceWords.IsMarked("Back To Setup"));
            Assert.IsFalse(VoiceWords.IsMarked("Read"));
            Assert.IsFalse(VoiceWords.IsMarked("Objects"));
            Assert.IsTrue(VoiceWords.Alike("Start", "start"));
            Assert.IsTrue(VoiceWords.Alike("Start", "Start the step"));
            Assert.IsFalse(VoiceWords.Alike("Start", "Stop"));
            Assert.AreEqual("Heard: Start", VoiceUi.HeardWords("Start"));
            Assert.AreEqual("Listening: press to stop", VoiceUi.TipOf(ListenLook.Listening));
            Assert.AreEqual("", VoiceUi.TipOf(ListenLook.Hidden), "voice control off: no icon");
        }

        [Test]
        public void SpokenWordsPressTheButtonThatShows()
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                int pressed = 0;
                var b = UiKit.Button(canvas.transform, "Start", "Start", Vector2.zero, new Vector2(300f, 72f), UiVariant.Primary, () => pressed++);
                var other = UiKit.Button(canvas.transform, "Next", "Next", new Vector2(0f, 100f), new Vector2(300f, 72f), UiVariant.Secondary, () => { });
                VoiceWords.Add(b);
                VoiceWords.Add(other);
                Assert.AreEqual("Start", VoiceWords.WordNow(b));
                Assert.IsNull(b.transform.Find("Voice Mark"), "no microphone mark on the button");
                var words = VoiceWords.Listening(false);
                CollectionAssert.Contains(words, "start");
                CollectionAssert.Contains(words, "next");
                CollectionAssert.Contains(words, VoiceCommands.StartRecording, "the kept phrases");
                CollectionAssert.Contains(words, VoiceWords.MenuWord);
                CollectionAssert.DoesNotContain(words, VoiceCommands.StopRecording, "stop recording only during a recording");
                CollectionAssert.AreEqual(new[] { "stop", "reset", VoiceCommands.StopRecording, VoiceCommands.KeepGoing, "continue", "not yet" }, VoiceWords.Listening(true),
                    "only Stop and Reset during a recording or a try, and keep going for its end count");
                Assert.IsTrue(VoiceWords.Heard("start"));
                Assert.AreEqual(1, pressed);
                b.interactable = false;
                Assert.IsFalse(VoiceWords.Heard("start"), "not when it cannot be pressed");
                CollectionAssert.DoesNotContain(VoiceWords.Listening(false), "start", "nor listened for");
                b.interactable = true;
                b.gameObject.SetActive(false);
                Assert.IsFalse(VoiceWords.Heard("start"), "not when it does not show");
                Assert.AreEqual(1, pressed);
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        [Test]
        public void LookingAtAButtonPressesItAfterTheDwell()
        {
            Selectable target = null, pressed = null;
            float held = 0f;
            var a = new GameObject("A", typeof(RectTransform), typeof(Button)).GetComponent<Button>();
            var b = new GameObject("B", typeof(RectTransform), typeof(Button)).GetComponent<Button>();
            try
            {
                int presses = 0;
                for (int i = 0; i < 29; i++) if (LookSelect.Dwell(ref target, ref held, ref pressed, a, 0.1f, 3f)) presses++;
                Assert.AreEqual(0, presses, "not before 3 s");
                Assert.AreSame(a, target);
                Assert.IsTrue(LookSelect.Dwell(ref target, ref held, ref pressed, a, 0.1f, 3f), "pressed at 3 s");
                for (int i = 0; i < 50; i++) Assert.IsFalse(LookSelect.Dwell(ref target, ref held, ref pressed, a, 0.1f, 3f), "once, until the gaze leaves it");
                LookSelect.Dwell(ref target, ref held, ref pressed, null, 0.1f, 3f);
                for (int i = 0; i < 20; i++) LookSelect.Dwell(ref target, ref held, ref pressed, b, 0.1f, 3f);
                LookSelect.Dwell(ref target, ref held, ref pressed, null, 0.1f, 3f);
                Assert.AreEqual(0f, held);
                for (int i = 0; i < 20; i++) Assert.IsFalse(LookSelect.Dwell(ref target, ref held, ref pressed, b, 0.1f, 3f), "started over");
            }
            finally
            {
                Object.DestroyImmediate(a.gameObject);
                Object.DestroyImmediate(b.gameObject);
            }
        }

        [Test]
        public void TheGazeRayFindsTheButtonItMeets()
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                canvas.transform.position = new Vector3(0f, 1.5f, 1f);
                canvas.transform.localScale = Vector3.one * 0.001f;
                var go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(canvas.transform, false);
                var rt = (RectTransform)go.transform;
                rt.sizeDelta = new Vector2(200f, 100f);         // 20 cm by 10 cm
                var list = new List<Selectable> { go.GetComponent<Button>() };
                Assert.AreSame(list[0], LookSelect.Under(list, new Vector3(0f, 1.5f, 0f), Vector3.forward, out float d));
                Assert.AreEqual(1f, d, 1e-4f);
                Assert.IsNull(LookSelect.Under(list, new Vector3(0.15f, 1.5f, 0f), Vector3.forward, out _), "past its edge");
                Assert.IsNull(LookSelect.Under(list, new Vector3(0f, 1.5f, 0f), Vector3.back, out _), "behind the head");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        [Test]
        public void LookToSelectOnlyOutsideRecordingsAndTries()
        {
            Assert.IsTrue(LookSelect.Allowed(null, false, HandsFreeRecording.Phase.Idle));
            Assert.IsFalse(LookSelect.Allowed(null, true, HandsFreeRecording.Phase.Idle), "never while a step records");
            Assert.IsFalse(LookSelect.Allowed(null, false, HandsFreeRecording.Phase.Countdown), "nor while a countdown counts");
            Assert.IsFalse(LookSelect.Allowed(null, false, HandsFreeRecording.Phase.Recording));
        }

        [Test]
        public void TheLaptopsControlsFollowTheTraining()
        {
            CollectionAssert.AreEqual(new[] { "Teach", "Learn", "Start", "Stop" }, MainMenu.LaptopControls);
            CollectionAssert.AreEqual(new[] { true, true, false, false }, MainMenu.ControlsUsable(TrainingState.Menu, false, false));
            CollectionAssert.AreEqual(new[] { false, false, true, false }, MainMenu.ControlsUsable(TrainingState.Demonstration, true, false));
            CollectionAssert.AreEqual(new[] { false, false, false, true }, MainMenu.ControlsUsable(TrainingState.Practice, false, true));
        }

        [Test]
        public void HandsFreeSettingsAreKeptPerTrainee()
        {
            var c = new CueSettings();
            Assert.IsTrue(c.lookSelect, "look to select on by default");
            Assert.AreEqual(3f, c.lookSeconds, "3 s by default");
            Assert.IsTrue(c.voiceControl, "voice control on by default");
            Assert.AreEqual(2.5f, LookSelect.ClampSeconds(2.4f), "half seconds");
            Assert.AreEqual(1f, LookSelect.ClampSeconds(0.2f));
            Assert.AreEqual(5f, LookSelect.ClampSeconds(9f));
            Assert.AreEqual("2.5 s", LookSelect.Words(2.5f));
            Assert.AreEqual("3 s", LookSelect.Words(3f));
            var d = c.Copy();
            Assert.IsTrue(c.Same(d));
            d.lookSeconds = 4.5f;
            Assert.IsFalse(c.Same(d), "the time counts");
            d = c.Copy();
            d.voiceControl = false;
            Assert.IsFalse(c.Same(d));
            var during = c.Copy();
            during.NoteDuring(d);
            Assert.IsFalse(during.voiceControl, "noted off when it was off at any moment");
            var json = JsonUtility.FromJson<CueSettings>(JsonUtility.ToJson(new CueSettings { lookSelect = false, lookSeconds = 1.5f }));
            Assert.IsFalse(json.lookSelect);
            Assert.AreEqual(1.5f, json.lookSeconds);
        }

        [Test]
        public void ARealBoxStaysFadedAtItsLastPlaceUntilSeenAgain()
        {
            TrackedObjectState S(string state) => new TrackedObjectState { id = "box", state = state };
            Assert.IsTrue(TrainingObjects.RealLook(S("tracked"), true, true, false, out var look, out bool live));
            Assert.AreEqual(ObjectView.Look.Solid, look);
            Assert.IsTrue(live);
            Assert.IsTrue(TrainingObjects.RealLook(S("carried"), true, true, true, out look, out live), "carried on the hands: live");
            Assert.IsTrue(live);
            Assert.IsTrue(TrainingObjects.RealLook(S("lost"), true, true, true, out look, out live), "lost once seen: shown");
            Assert.AreEqual(ObjectView.Look.Lost, look, "faded");
            Assert.IsFalse(live, "at its last place, not where the service guesses");
            Assert.IsTrue(TrainingObjects.RealLook(null, true, true, true, out look, out live), "the service quiet: still shown");
            Assert.IsFalse(TrainingObjects.RealLook(S("lost"), true, true, false, out _, out _), "never seen: not shown");
            Assert.IsFalse(TrainingObjects.RealLook(S("tracked"), false, false, true, out _, out _), "no placement: not shown");
        }

        [Test]
        public void ARealBoxNeverTeleports()
        {
            Assert.AreEqual(1f, TrainingObjects.GlideShare(Vector3.zero, new Vector3(0.1f, 0f, 0f), 0.011f), "a small move: straight there");
            float k = TrainingObjects.GlideShare(Vector3.zero, new Vector3(1f, 0f, 0f), 0.011f);
            Assert.Greater(k, 0f);
            Assert.Less(k, 0.2f, "a jump glides");
        }

        static ObjectTrackFrame F(float t, Vector3 p, int state = 1) =>
            new ObjectTrackFrame { t = t, id = "box", state = state, p = p, left = p + new Vector3(-0.2f, 0.1f, 0f), right = p + new Vector3(0.2f, 0.1f, 0f) };

        [Test]
        public void TheObjectPathIsCleanedOnSave()
        {
            const float dt = 1f / 30f;
            var frames = new List<ObjectTrackFrame>();
            Vector3 At(int i) => new Vector3(i * 0.01f, 0.5f, 2f);          // 0.3 m/s along x
            for (int i = 0; i < 120; i++) frames.Add(F(i * dt, At(i)));
            frames[10].p += new Vector3(0f, 0.4f, 0f);
            for (int i = 30; i < 38; i++) frames[i].state = 0;
            for (int i = 58; i <= 81; i++) { frames[i].hands = true; frames[i].handP = new Vector3(0f, -0.1f, 0.2f); }
            for (int i = 60; i < 80; i++) { frames[i].state = 0; frames[i].p = Vector3.zero; }
            for (int i = 95; i < 110; i++) frames[i].state = 0;

            var sum = ObjectPathClean.Clean(frames);
            Assert.AreEqual(1, sum.Jumps);
            Assert.AreEqual(At(10).y, frames[10].p.y, 1e-3f, "the jump put back between its neighbours");
            Assert.AreEqual(8, sum.Filled);
            for (int i = 30; i < 38; i++)
            {
                Assert.AreEqual(1, frames[i].state, "filled");
                Assert.AreEqual(At(i).x, frames[i].p.x, 0.005f, "smoothly, keeping the speed");
            }
            Assert.AreEqual(20, sum.Carried);
            for (int i = 60; i < 80; i++)
            {
                Assert.IsTrue(frames[i].hands, "carried: on the hands");
                Assert.AreEqual(1, frames[i].state);
                Assert.AreEqual(At(i).x, frames[i].p.x, 0.01f, "following the recorded hands");
            }
            Assert.AreEqual(15, sum.Lost);
            for (int i = 95; i < 110; i++)
            {
                Assert.AreEqual(2, frames[i].state, "marked lost");
                Assert.AreEqual(At(94), frames[i].p, "at its last place, not jumped across");
            }
            StringAssert.Contains("1 jumps put back", sum.ToString());
        }

        [Test]
        public void EachObjectIsCleanedOnItsOwn()
        {
            var frames = new List<ObjectTrackFrame>();
            for (int i = 0; i < 10; i++)
            {
                frames.Add(F(i * 0.1f, new Vector3(i * 0.01f, 0f, 2f)));
                var other = F(i * 0.1f, new Vector3(1f, 0f, 2f));
                other.id = "crate";
                frames.Add(other);
            }
            var sum = ObjectPathClean.Clean(frames);
            Assert.IsFalse(sum.Any, "two objects a metre apart are no jump");
        }

        const string PlacementJson = @"{
            ""best"": {""p"": [0.1, 0.0, 2.0], ""q"": [0, 0, 0, 1], ""kinect_p"": [0.1, 0.9, 2.0], ""map_xy"": [0.4, 1.8], ""yaw_deg"": 30,
                       ""cameras"": 3, ""reads"": 7, ""seen_by"": [{""name"": ""Kinect colour"", ""index"": 0, ""markers"": 3, ""px"": 64}],
                       ""footprint_uv"": {""0"": [[100, 200], [300, 200], [320, 260], [90, 260]], ""1"": [[10, 20], [30, 20], [30, 40]]},
                       ""words"": ""Seen by 3 cameras, 7 markers.""},
            ""cameras"": [{""name"": ""Kinect colour"", ""index"": 0, ""map_xy"": [0, 0], ""facing_deg"": 0, ""size"": [1920, 1080]},
                          {""name"": ""Galaxy Note9"", ""index"": 1, ""map_xy"": [-1.5, 1.0], ""facing_deg"": 80, ""size"": [405, 720]}],
            ""map"": {""origin"": [0, 0, 0], ""right"": [1, 0, 0], ""forward"": [0, 0, 1], ""cell_m"": 0.5, ""x0"": -1, ""y0"": 0, ""cols"": 4, ""rows"": 2,
                      ""cameras"": [0, 1, 2, 3, 1, 1, 2, 3], ""reads"": [0, 2, 4, 7, 2, 2, 4, 7]},
            ""now"": {""state"": ""tracked"", ""map_xy"": [0.2, 1.4], ""yaw_deg"": 10, ""cameras"": [""Kinect colour"", ""Galaxy Note9""], ""seen"": [105, 107],
                      ""to_best_m"": 0.35, ""turn_deg"": 20, ""words"": ""Seen by 2 of 3 cameras. 35 cm from the best spot.""}
        }";

        [Test]
        public void ThePlacementAnswerIsRead()
        {
            var v = BoxPlacementView.Parse(PlacementJson);
            Assert.IsNotNull(v);
            Assert.IsTrue(v.Best.Known);
            Assert.AreEqual(new Vector2(0.4f, 1.8f), v.Best.MapXY);
            Assert.AreEqual(30f, v.Best.YawDeg);
            Assert.AreEqual(3, v.Best.Cameras);
            Assert.AreEqual("Seen by 3 cameras, 7 markers.", v.Best.Words);
            Assert.AreEqual(4, v.Best.Footprint[0].Length);
            Assert.AreEqual(new Vector2(320f, 260f), v.Best.Footprint[0][2]);
            Assert.AreEqual(2, v.Cameras.Count);
            Assert.AreEqual("Galaxy Note9", v.Cameras[1].Name);
            Assert.IsTrue(v.Map.Known);
            Assert.AreEqual(3, v.Map.At(3, 0));
            Assert.AreEqual(2, v.Map.At(2, 1));
            Assert.AreEqual(0, v.Map.At(9, 9), "off the map");
            Assert.IsTrue(v.Now.Known);
            Assert.AreEqual(2, v.Now.Cameras, "the cameras that see it now");
            Assert.AreEqual(0.35f, v.Now.ToBestM, 1e-5f);
            Assert.AreEqual("Seen by 2 cameras", BoxPlacementView.SeenBy(v.Now.Cameras));
            Assert.IsNull(BoxPlacementView.Parse("not json"));
        }

        [Test]
        public void TheMapAndTheFootprintFitTheirPictures()
        {
            var v = BoxPlacementView.Parse(PlacementJson);
            Assert.AreEqual(200f, BoxPlacementView.Scale(v.Map, 400f, 300f), 1e-4f);
            Vector2 corner = BoxPlacementView.ToPicture(v.Map, new Vector2(-1f, 1f), 400f, 300f);
            Assert.AreEqual(0f, corner.x, 1e-3f);
            Assert.AreEqual(50f, corner.y, 1e-3f, "the far edge at the top");
            Vector2 near = BoxPlacementView.ToPicture(v.Map, new Vector2(1f, 0f), 400f, 300f);
            Assert.AreEqual(new Vector2(400f, 250f), near);
            Vector2 uv = BoxPlacementView.InTile(new Vector2(960f, 540f), 1920, 1080, 300f, 200f);
            Assert.AreEqual(new Vector2(150f, 100f), uv);
            Assert.Less(MainMenu.CellColour(1).a, MainMenu.CellColour(2).a);
            Assert.Less(MainMenu.CellColour(2).a, MainMenu.CellColour(3).a);
        }
    }
}
