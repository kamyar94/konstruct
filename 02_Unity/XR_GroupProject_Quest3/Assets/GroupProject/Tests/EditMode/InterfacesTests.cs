using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject.Tests
{
    public class InterfacesTests
    {
        [Test]
        public void TheGraceMarginHoldsATargetUnderHeadTremor()
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                canvas.transform.position = new Vector3(0f, 1.5f, 1f);
                canvas.transform.localScale = Vector3.one * 0.001f;           // 1 unit = 1 mm
                var go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(canvas.transform, false);
                ((RectTransform)go.transform).sizeDelta = new Vector2(200f, 100f);
                var b = go.GetComponent<Button>();
                var list = new List<Selectable> { b };
                float tremor = Mathf.Tan(0.3f * Mathf.Deg2Rad);
                var origin = new Vector3(0.1f + tremor, 1.5f, 0f);
                Assert.IsNull(LookSelect.Under(list, origin, Vector3.forward, out _), "a fresh look past the edge misses");
                Assert.AreSame(b, LookSelect.Under(list, origin, Vector3.forward, out _, b), "while filling, the grown rectangle keeps it");
                Assert.IsNull(LookSelect.Under(list, new Vector3(0.1f + 0.02f, 1.5f, 0f), Vector3.forward, out _, b), "20 mm off: looking off empties it");
                Assert.AreEqual(0.012f, LookSelect.GraceMetres);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvas);
            }
        }

        [Test]
        public void TheDwellPressesAtTheTimeSetAndOnlyOnce()
        {
            Selectable target = null, pressed = null;
            float held = 0f;
            var a = new GameObject("A", typeof(RectTransform), typeof(Button)).GetComponent<Button>();
            try
            {
                for (int i = 0; i < 24; i++) Assert.IsFalse(LookSelect.Dwell(ref target, ref held, ref pressed, a, 0.1f, 2.5f), "not before 2.5 s");
                Assert.IsTrue(LookSelect.Dwell(ref target, ref held, ref pressed, a, 0.1f, 2.5f), "at 2.5 s");
                Assert.IsFalse(LookSelect.Dwell(ref target, ref held, ref pressed, a, 10f, 2.5f), "no second press until the gaze leaves");
                LookSelect.Dwell(ref target, ref held, ref pressed, null, 0.1f, 2.5f);
                Assert.IsNull(pressed, "the gaze left");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(a.gameObject);
            }
        }

        [Test]
        public void LookToSelectIsOffDuringRecordingsTriesAndCounts()
        {
            Assert.IsFalse(LookSelect.Allowed(null, true, HandsFreeRecording.Phase.Idle));
            Assert.IsFalse(LookSelect.Allowed(null, false, HandsFreeRecording.Phase.Countdown), "from the start pose's count");
            Assert.IsFalse(LookSelect.Allowed(null, false, HandsFreeRecording.Phase.Ending));
            Assert.IsTrue(LookSelect.Allowed(null, false, HandsFreeRecording.Phase.Idle));
            Assert.IsTrue(AskInPlace.Wants(new GameObject("Delete", typeof(RectTransform), typeof(Button)).GetComponent<Button>()), "Delete step asks first");
            Assert.AreEqual("Leave the headset?", AskInPlace.Questions[1].question);
            Assert.IsFalse(LookSelect.IsTarget(new GameObject("F", typeof(RectTransform), typeof(InputField)).GetComponent<InputField>()), "not text fields");
        }

        [Test]
        public void EveryMarkedLabelIsOneOrTwoWordsAndNoneSoundAlike()
        {
            string[] pages = { "Teach Learn Recentre", "Add step|Save|Back", "Start|Stop|Play|Done|Back", "Start|Stop|Again|Next|Home" };
            foreach (var page in pages)
            {
                var words = page.Contains("|") ? page.Split('|') : page.Split(' ');
                foreach (var w in words) Assert.LessOrEqual(w.Split(' ').Length, 2, w);
                for (int i = 0; i < words.Length; i++)
                    for (int j = i + 1; j < words.Length; j++) Assert.IsFalse(VoiceWords.Alike(words[i], words[j]), words[i] + " and " + words[j]);
            }
        }

        static BoxPlacementView View(Vector2 now, float nowYaw, int cameras, Vector2 best, float bestYaw, float toBest, float turn)
        {
            string json = "{\"best\": {\"map_xy\": [" + F(best.x) + ", " + F(best.y) + "], \"yaw_deg\": " + F(bestYaw) + ", \"cameras\": 3, \"reads\": 9, \"words\": \"\"},"
                          + "\"cameras\": [{\"name\": \"Kinect colour\", \"index\": 1, \"map_xy\": [0, 0], \"facing_deg\": 0},"
                          + "{\"name\": \"Galaxy Note9\", \"index\": 2, \"map_xy\": [-1.5, 4.0], \"facing_deg\": 160},"
                          + "{\"name\": \"i phone 13 promax\", \"index\": 3, \"map_xy\": [1.5, 4.0], \"facing_deg\": 200}],"
                          + "\"map\": {\"cell_m\": 0.15, \"x0\": -2, \"y0\": 0.6, \"cols\": 2, \"rows\": 1, \"cameras\": [1, 2]},"
                          + "\"now\": {\"state\": \"tracked\", \"map_xy\": [" + F(now.x) + ", " + F(now.y) + "], \"yaw_deg\": " + F(nowYaw) + ", \"cameras\": " + cameras
                          + ", \"seen\": [105, 107, 109], \"to_best_m\": " + F(toBest) + ", \"turn_deg\": " + F(turn) + "}}";
            return BoxPlacementView.Parse(json);
        }

        static string F(float v) => v.ToString(System.Globalization.CultureInfo.InvariantCulture);

        [Test]
        public void TheGuidanceNamesARealThingOrTheLine()
        {
            var v = View(new Vector2(0f, 2.43f), 0f, 2, new Vector2(0f, 2.0f), 0f, 0.43f, 0f);
            var a = PlaceGuide.Advise(v, new Vector2(0f, 1.2f), 3);
            Assert.AreEqual("Seen by 2 cameras", a.Headline);
            StringAssert.StartsWith("Move it 43 cm toward ", a.First);
            Assert.IsFalse(a.First.Contains("left") || a.First.Contains("right"), "never left or right");
            Assert.AreEqual("2 of 3 cameras", a.SeenChip);
            Assert.AreEqual(UiTone.Caution, a.SeenTone);
            Assert.AreEqual("43 cm away", a.SpotChip);
            v = View(new Vector2(-1.0f, 2.0f), 0f, 3, new Vector2(1.0f, 2.0f), 0f, 2.0f, 0f);
            a = PlaceGuide.Advise(v, null, 3);
            Assert.AreEqual("Move it 200 cm along the line on the map.", a.First);
            v = View(new Vector2(0f, 2.05f), 5f, 3, new Vector2(0f, 2.0f), 0f, 0.05f, 5f);
            a = PlaceGuide.Advise(v, null, 3);
            Assert.IsTrue(a.OnSpot);
            Assert.AreEqual("On the spot.", a.First);
            Assert.AreEqual("Keep it here.", a.Second);
            Assert.AreEqual("Within 10 cm", a.SpotChip);
            Assert.AreEqual("Within 20°", a.FrontChip, "20 degrees, as /placement's best spot");
            Assert.AreEqual(UiTone.Safe, a.SeenTone, "3 of 3 cameras");
            v = View(new Vector2(0f, 2.0f), 0f, 0, new Vector2(0f, 2.0f), 0f, 0f, 0f);
            Assert.AreEqual("Not seen yet", PlaceGuide.Advise(v, null, 3).Headline);
            Assert.AreEqual("the Kinect", PlaceGuide.Named("Kinect colour"));
        }

        [Test]
        public void TheTurnNamesWhatTheFrontShouldFace()
        {
            var v = View(new Vector2(0f, 2.0f), 90f, 3, new Vector2(0f, 2.0f), 0f, 0.0f, 90f);
            var a = PlaceGuide.Advise(v, null, 3);
            Assert.AreEqual("Then turn it until its front faces the Kinect.", a.Second);
            Assert.AreEqual("Front faces the Kinect", a.FrontRow);
            Assert.AreEqual("90° off", a.FrontChip);
            Assert.AreEqual(new Vector2(0f, -1f).ToString(), PlaceGuide.FrontOf(0f).ToString());
        }

        [Test]
        public void KeepingIsKeptAndTheChipFollowsIt()
        {
            string path = Path.Combine(Path.GetTempPath(), "xre_object_place.json");
            KeptPlace.OverridePath = path;
            try
            {
                if (File.Exists(path)) File.Delete(path);
                KeptPlace.Reload();
                Assert.IsNull(KeptPlace.Current);
                var calibrated = new DateTime(2026, 11, 29, 15, 34, 0);
                Assert.AreEqual(("To do", UiTone.Caution), KeptPlace.Chip(true, null, "box_2", calibrated, false, Vector2.zero, 0f));
                Assert.AreEqual(("", UiTone.Resting), KeptPlace.Chip(false, null, "box_2", calibrated, false, Vector2.zero, 0f), "no real object: no chip");
                var k = KeptPlace.Keep("box_2", "Box", new Vector2(-0.8f, 1.8f), 180f, new Vector3(0.8f, 0.9f, 1.8f), new DateTime(2026, 11, 29, 14, 40, 0));
                Assert.AreEqual("14:40", k.Clock);
                Assert.AreEqual(("To do", UiTone.Caution), KeptPlace.Chip(true, k, "box_2", calibrated, false, Vector2.zero, 0f), "kept before the calibration");
                k = KeptPlace.Keep("box_2", "Box", new Vector2(-0.8f, 1.8f), 180f, new Vector3(0.8f, 0.9f, 1.8f), new DateTime(2026, 11, 29, 16, 0, 0));
                KeptPlace.Reload();
                Assert.AreEqual("box_2", KeptPlace.Current.id, "read back from the file");
                Assert.AreEqual(("Kept", UiTone.Safe), KeptPlace.Chip(true, KeptPlace.Current, "box_2", calibrated, true, new Vector2(-0.75f, 1.82f), 170f));
                Assert.AreEqual(("Moved", UiTone.Caution), KeptPlace.Chip(true, KeptPlace.Current, "box_2", calibrated, true, new Vector2(-0.5f, 1.8f), 180f), "30 cm away");
                Assert.AreEqual(("Moved", UiTone.Caution), KeptPlace.Chip(true, KeptPlace.Current, "box_2", calibrated, true, new Vector2(-0.8f, 1.8f), 150f), "turned 30 degrees");
                Assert.AreEqual(("Kept", UiTone.Safe), KeptPlace.Chip(true, KeptPlace.Current, "box_2", calibrated, false, Vector2.zero, 0f), "not seen: no sign it moved");
            }
            finally
            {
                KeptPlace.OverridePath = null;
                KeptPlace.Reload();
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [Test]
        public void LabelsArePlacedWithNoOverlap()
        {
            var area = new Rect(0f, 0f, 400f, 300f);
            var taken = new List<Rect>();
            var first = LabelPlacer.Place(taken, new Vector2(100f, 100f), new Vector2(5f, 5f), new Vector2(80f, 18f), 6f, area);
            Assert.IsTrue(first.HasValue);
            Assert.Greater(first.Value.xMin, 100f, "to the right first");
            taken.Add(first.Value);
            var second = LabelPlacer.Place(taken, new Vector2(100f, 104f), new Vector2(5f, 5f), new Vector2(80f, 18f), 6f, area);
            Assert.IsTrue(second.HasValue);
            Assert.Less(second.Value.xMax, 100f, "then to the left");
            taken.Add(second.Value);
            var third = LabelPlacer.Place(taken, new Vector2(100f, 104f), new Vector2(5f, 5f), new Vector2(80f, 18f), 6f, area);
            Assert.IsTrue(third.HasValue);
            foreach (var t in taken) Assert.IsFalse(t.Overlaps(third.Value), "never over another");
            Assert.IsNull(LabelPlacer.Place(new List<Rect> { area }, new Vector2(100f, 100f), Vector2.zero, new Vector2(80f, 18f), 6f, area), "none clear");
            Assert.AreEqual("Sees the right side and the top", PlaceGuide.Sides(new ObjectSpec
            {
                markers = new List<ObjectMarker> { new ObjectMarker { id = 105, face = "right" }, new ObjectMarker { id = 107, face = "top" } },
            }, new[] { 105, 107 }));
            Assert.AreEqual(("2 markers", UiTone.Safe), PlaceGuide.MarkersChip(2));
            Assert.AreEqual(("1 marker", UiTone.Caution), PlaceGuide.MarkersChip(1));
            Assert.AreEqual(("Not in view", UiTone.Resting), PlaceGuide.MarkersChip(0));
        }

        [Test]
        public void ThePlaceStepIsTheEighthSection()
        {
            Assert.AreEqual(MainMenu.Section.Place, (MainMenu.Section)6);
            Assert.AreEqual("Start VR", MainMenu.SectionNames[(int)MainMenu.Section.Start]);
            Assert.AreEqual(MainMenu.CoverColour(3).a, 0.20f, 1e-4f);
            Assert.AreEqual(MainMenu.CoverColour(2).a, 0.11f, 1e-4f);
            Assert.AreEqual(MainMenu.CoverColour(1).a, 0.05f, 1e-4f);
        }

        [Test]
        public void RoomsCloseThingsShareOneLabel()
        {
            var names = new List<MainMenu.RoomName>
            {
                new MainMenu.RoomName("iPhone 13 Pro Max", new Vector2(100f, 100f), 16f, false),
                new MainMenu.RoomName("Base station 1", new Vector2(110f, 112f), 14f, true),
                new MainMenu.RoomName("Kinect", new Vector2(300f, 100f), 16f, false),
            };
            var groups = MainMenu.RoomName.Group(names, MainMenu.ShareUnits);
            Assert.AreEqual(2, groups.Count, "closer than 24 units: one label");
            Assert.AreEqual(2, groups[0].Count);
            Assert.AreEqual("Kinect", groups[1][0].Text);
        }

        [Test]
        public void ThePlaceLinesFollowTheBox()
        {
            var v = View(new Vector2(0f, 2.0f), 0f, 0, new Vector2(0f, 2.0f), 0f, 0f, 0f);
            Assert.AreEqual("On the spot the cameras read 9 markers.", PlaceGuide.Advise(v, null, 3).Line, "not seen");
            v = View(new Vector2(0f, 2.02f), 3f, 3, new Vector2(0f, 2.0f), 0f, 0.02f, 3f);
            Assert.AreEqual("9 markers read in all.", PlaceGuide.Advise(v, null, 3).Line, "on the spot");
            Assert.AreEqual(20f, PlaceGuide.OnDegrees);
        }

        [Test]
        public void TheLaptopsBarsSayWhatIsGoingOn()
        {
            Assert.AreEqual(("Recording 0:07", UiTone.High), MainMenu.StateChip(true, 7.4f, false, true));
            Assert.AreEqual(("Trying", UiTone.Accent), MainMenu.StateChip(false, 0f, true, true));
            Assert.AreEqual(("Ready", UiTone.Safe), MainMenu.StateChip(false, 0f, false, true));
            Assert.AreEqual(("Not ready", UiTone.Caution), MainMenu.StateChip(false, 0f, false, false));
            Assert.AreEqual("Look to select: 3 s · Voice: listening", MainMenu.HandsFreeLine(true, 3f, true, true));
            Assert.AreEqual("Look to select: off · Voice: off", MainMenu.HandsFreeLine(false, 3f, false, false));
            Assert.AreEqual(4, MainMenu.LaptopControls.Length);
        }

        [Test]
        public void TheStepPageSaysReadyCountingOrRecording()
        {
            Assert.AreEqual(("Ready", "Not recording yet. Set the box, then Start."), TrainerTablet.StepState(0, 0f, 0f, ""));
            Assert.AreEqual(("Starting in 2", "Hold the start pose"), TrainerTablet.StepState(3, 0f, 0f, "2"));
            Assert.AreEqual(("Recording", "0:07"), TrainerTablet.StepState(1, 7.9f, 0f, ""));
            Assert.AreEqual(("Ready", "4.2 s recorded. Start records it again."), TrainerTablet.StepState(2, 0f, 4.2f, ""));
            Assert.AreEqual("Placed 15:34", MainMenu.CamerasView.PlacedWord("Placed", new DateTime(2026, 11, 29, 15, 34, 0)));
            Assert.AreEqual("Not placed", MainMenu.CamerasView.PlacedWord("Not placed", new DateTime(2026, 11, 29, 15, 34, 0)));
            CollectionAssert.AreEqual(new[] { Cue.Guide, Cue.You, Cue.Demonstrator, Cue.OnBody }, TrainerTablet.ShowCues);
            CollectionAssert.AreEqual(new[] { Cue.HeadsUp, Cue.VoiceGuide, Cue.Corrections, Cue.ColoursOnYou }, TrainerTablet.HelpCues);
        }
    }
}
