using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // Tests design system colours, button looks, angle dials, camera grid, keyboard and speech
    public class UiDesignTests
    {
        static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

        [Test]
        public void TokensAreTheDesignsColours()
        {
            Assert.AreEqual("#0B1016", Hex(UiKit.Backdrop));
            Assert.AreEqual("#121921", Hex(UiKit.Surface));
            Assert.AreEqual("#19222C", Hex(UiKit.Surface2));
            Assert.AreEqual("#212C38", Hex(UiKit.Surface3));
            Assert.AreEqual("#0E141B", Hex(UiKit.Inset));
            Assert.AreEqual("#E5ECF2", Hex(UiKit.Text));
            Assert.AreEqual("#9AA9BA", Hex(UiKit.Muted));
            Assert.AreEqual("#4FD6FF", Hex(UiKit.Accent));
            Assert.AreEqual("#04202B", Hex(UiKit.AccentInk));
            Assert.AreEqual("#3B4A63", Hex(UiKit.Resting));
            Assert.AreEqual("#3FCF8E", Hex(UiKit.Safe));
            Assert.AreEqual("#F5B942", Hex(UiKit.Caution));
            Assert.AreEqual("#FF6B6B", Hex(UiKit.High));
            Assert.AreEqual("#DFF4FF", Hex(UiKit.Reference));
            Assert.AreEqual(UiKit.Accent, UiKit.Green, "the earlier primary colour is the accent now");
            Assert.AreEqual(UiKit.Inset, UiKit.Field);
        }

        [Test]
        public void TonesFollowTheRiskBands()
        {
            Assert.AreEqual(UiTone.Safe, UiKit.ToneOf(Band.Good));
            Assert.AreEqual(UiTone.Caution, UiKit.ToneOf(Band.Warn));
            Assert.AreEqual(UiTone.High, UiKit.ToneOf(Band.Bad));
            Assert.AreEqual(UiTone.Resting, UiKit.ToneOf(Band.Neutral));
            Assert.AreEqual("#1E3A3A", Hex(UiKit.ToneFill(UiTone.Safe)));
            Assert.AreEqual("#804348", Hex(UiKit.ToneBorder(UiTone.High)));
            Assert.AreEqual(UiKit.Muted, UiKit.ToneText(UiTone.Resting), "resting words read as muted text");
        }

        [Test]
        public void TextAndTargetsAreLargeEnoughForTheHeadset()
        {
            Assert.GreaterOrEqual(UiKit.SizeCaption, UiKit.MinTextSize);
            Assert.GreaterOrEqual(UiKit.MinTextSize, 22f);
            Assert.GreaterOrEqual(UiKit.ButtonHeight, UiKit.MinTarget);
            Assert.AreEqual(88f, UiKit.PrimaryHeight);
        }

        [Test]
        public void TheRoundedSpriteHasSoftEdges()
        {
            float size = 100f, r = 48f;
            Assert.AreEqual(1f, UiSprites.Coverage(50f, 50f, size, r), 1e-4f, "inside");
            Assert.AreEqual(0f, UiSprites.Coverage(1f, 1f, size, r), 1e-4f, "outside the rounded corner");
            Assert.AreEqual(0.5f, UiSprites.Coverage(0f, 50f, size, r), 0.01f, "half on the straight edge");
            Assert.AreEqual(3f, UiSprites.MultiplierFor(16f), 1e-4f, "a 16-unit corner");
            Assert.AreEqual(UiSprites.RadiusPx / 0.5f, UiSprites.MultiplierFor(0f), 1e-4f, "never divides by zero");
        }

        [Test]
        public void ButtonsLookAsTheirVariant()
        {
            var primary = UiSkin.LookOf(UiVariant.Primary, false, false, false, UiKit.Surface);
            Assert.AreEqual(UiKit.Accent, primary.Fill);
            Assert.AreEqual(UiKit.AccentInk, primary.Label);
            Assert.AreEqual(UiKit.AccentHover, UiSkin.LookOf(UiVariant.Primary, true, false, false, UiKit.Surface).Fill);
            Assert.AreEqual(UiKit.AccentPressed, UiSkin.LookOf(UiVariant.Primary, true, true, false, UiKit.Surface).Fill);
            var off = UiSkin.LookOf(UiVariant.Primary, false, false, true, UiKit.Surface);
            Assert.AreEqual(UiKit.Surface3, off.Fill, "a disabled primary button loses the accent");
            Assert.AreEqual(UiKit.Faint, off.Label);
            Assert.AreEqual(1f, off.Alpha);

            var hover = UiSkin.LookOf(UiVariant.Secondary, true, false, false, UiKit.Surface);
            Assert.AreEqual(UiKit.SurfaceHover, hover.Fill);
            Assert.AreEqual(UiKit.Accent, hover.Border);
            Assert.AreEqual(2f, hover.BorderWidth);
            Assert.AreEqual(UiSkin.DisabledAlpha, UiSkin.LookOf(UiVariant.Secondary, false, false, true, UiKit.Surface).Alpha, 1e-4f);

            Assert.AreEqual(UiKit.Muted, UiSkin.LookOf(UiVariant.Quiet, false, false, false, UiKit.Surface).Label);
            Assert.AreEqual(UiKit.Surface, UiSkin.LookOf(UiVariant.Quiet, false, false, false, UiKit.Surface).Fill, "a quiet button shows what is behind it");
            Assert.AreEqual(UiKit.Text, UiSkin.LookOf(UiVariant.Quiet, true, false, false, UiKit.Surface).Label);
            Assert.AreEqual(UiKit.High, UiSkin.LookOf(UiVariant.QuietDanger, false, false, false, UiKit.Surface).Label);
            Assert.AreEqual(UiKit.AccentSoft, UiSkin.LookOf(UiVariant.Chosen, false, false, false, UiKit.Surface).Fill);
            Assert.AreEqual(3f, UiSkin.LookOf(UiVariant.Tile, true, false, false, UiKit.Surface).BorderWidth, "a tile under the ray");
        }

        [Test]
        public void DialsTurnTheBodyPart()
        {
            var back = JointPictogram.Back;
            Vector2 up = JointPictogram.TipOf(back, 0f) - back.Pivot, forward = JointPictogram.TipOf(back, 90f) - back.Pivot;
            Assert.Less(up.y, -60f, "upright: the trunk points up (y down in the drawing)");
            Assert.AreEqual(0f, up.x, 1e-3f);
            Assert.Greater(forward.x, 60f, "bent forward: the trunk points ahead, to the right");
            var knee = JointPictogram.Knee;
            Assert.Greater((JointPictogram.TipOf(knee, 0f) - knee.Pivot).y, 40f, "a straight leg hangs down");
            Assert.Less((JointPictogram.TipOf(knee, 90f) - knee.Pivot).x, -40f, "a bent knee swings the shank back");
            var arms = JointPictogram.Arms;
            Assert.Less((JointPictogram.TipOf(arms, 180f) - arms.Pivot).y, -50f, "arms straight up");
            Assert.AreEqual(JointPictogram.TipOf(back, 100f), JointPictogram.TipOf(back, 140f), "clamped at the end of the arc");
        }

        [Test]
        public void DialsUseTheRebaBandsAndTheGuideForKnees()
        {
            var back = JointPictogram.Back;
            Assert.AreEqual(UiTone.Safe, JointPictogram.ToneOf(back, 10f, null));
            Assert.AreEqual(UiTone.Caution, JointPictogram.ToneOf(back, 30f, null));
            Assert.AreEqual(UiTone.High, JointPictogram.ToneOf(back, 75f, null));
            Assert.AreEqual(UiTone.Caution, JointPictogram.ToneOf(back, -25f, null));
            Assert.AreEqual(UiTone.Caution, JointPictogram.ToneOf(back, 30f, 30f), "the back keeps the REBA bands with a guide");
            var knee = JointPictogram.Knee;
            Assert.AreEqual(UiTone.High, JointPictogram.ToneOf(knee, 70f, null), "no guide: REBA");
            Assert.AreEqual(UiTone.Safe, JointPictogram.ToneOf(knee, 70f, 80f), "within 15° of the guide");
            Assert.AreEqual(UiTone.Caution, JointPictogram.ToneOf(knee, 55f, 80f));
            Assert.AreEqual(UiTone.High, JointPictogram.ToneOf(knee, 20f, 80f));
            var bands = JointPictogram.KneeBandsAround(10f);
            Assert.AreEqual(0f, bands[0].From);
            Assert.AreEqual(150f, bands[bands.Length - 1].To);
            for (int i = 1; i < bands.Length; i++) Assert.AreEqual(bands[i - 1].To, bands[i].From, 1e-4f, "contiguous bands");
        }

        [Test]
        public void ColoursChangeOnlyPastTheBandEdge()
        {
            System.Func<float, UiTone> trunk = v => JointPictogram.ToneOf(JointPictogram.Back, v, null);
            var t = UiTone.Safe;
            t = UiCopy.Steady(t, 21f, trunk);
            Assert.AreEqual(UiTone.Safe, t, "one degree past the edge: unchanged");
            t = UiCopy.Steady(t, 24f, trunk);
            Assert.AreEqual(UiTone.Caution, t, "well past the edge");
            t = UiCopy.Steady(t, 18f, trunk);
            Assert.AreEqual(UiTone.Caution, t, "back just under the edge: unchanged");
            t = UiCopy.Steady(t, 15f, trunk);
            Assert.AreEqual(UiTone.Safe, t);
        }

        [Test]
        public void StatusLinesCarryNoDatesOrKeys()
        {
            Assert.AreEqual("Kinect placement from the headset and wands (within 1.6 cm); the room lines up with it in the headset.",
                UiCopy.Clean("Kinect placement from the headset and wands (within 1.6 cm, placed 2026-11-12 01:45:28); the room lines up with it in the headset."));
            Assert.AreEqual("Kinect calibration; waiting for the headset and wands' placement.",
                UiCopy.Clean("Kinect calibration from 2026-11-12 01:45; waiting for the headset and wands' placement."));
            Assert.AreEqual("Reference motion in place of the Kinect", UiCopy.Clean("Reference motion in place of the Kinect (key D switches back)"));
            Assert.AreEqual("Room lined up with the Kinect, within 1.6 cm.",
                UiCopy.RoomLine("Room lined up with the real Kinect from the headset and wands (within 1.6 cm, placed 2026-11-12 01:45:28).", true, 0.016f));
            Assert.AreEqual("", UiCopy.Clean(null));
        }

        [Test]
        public void TaskRowsAndDeviceNamesReadWell()
        {
            Assert.AreEqual("Built-in · 3 steps", UiCopy.TaskMeta(true, "", 3));
            Assert.AreEqual("By Sam · 1 step", UiCopy.TaskMeta(false, " Sam ", 1));
            Assert.AreEqual("Recorded · 2 steps", UiCopy.TaskMeta(false, "", 2));
            Assert.AreEqual("iPhone 13 Pro Max", UiCopy.DeviceName("Iphone 13 promax"));
            Assert.AreEqual("iPhone 13 Pro Max", UiCopy.DeviceName("i phone 13 promax"), "as typed on the phone");
            Assert.AreEqual("Pixel 7", UiCopy.DeviceName("pixel 7"));
            Assert.AreEqual("Kinect colour", UiCopy.DeviceName("Kinect colour"));
            Assert.AreEqual("Camera", UiCopy.DeviceName(" "));
            Assert.AreEqual("<mspace=0.6em>26°</mspace>", UiCopy.Live(UiCopy.Degrees(25.6f)));
        }

        [Test]
        public void CameraPicturesFillTheirArea()
        {
            Assert.AreEqual(new Rect(48, 120, 904, 600), UiCopy.CameraTile(0, 1));
            Assert.AreEqual(444f, UiCopy.CameraTile(1, 2).width, 1e-3f);
            Assert.AreEqual(508f, UiCopy.CameraTile(1, 2).x, 1e-3f);
            var third = UiCopy.CameraTile(2, 3);
            Assert.AreEqual(952f, third.xMax, 1e-3f, "the row ends at the content edge");
            var fourth = UiCopy.CameraTile(3, 4);
            Assert.AreEqual(new Rect(48, 428, 290, 292), fourth, "the second row of three");
            Assert.AreEqual(720f, UiCopy.CameraTile(5, 6).yMax, 1e-3f);
        }

        [Test]
        public void TheKeyboardOpensBelowTheFieldInFrontOfThePerson()
        {
            var eye = new Vector3(0f, 1.6f, 0f);
            var gaze = Quaternion.Euler(30f, -45f, 0f) * Vector3.forward;
            var p = SpatialTyping.KeyboardPose(eye, gaze, 12f, 0.3f);
            Vector3 d = p.position - eye;
            Assert.AreEqual(SpatialTyping.Distance, d.magnitude, 1e-3f);
            float down = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            float half = Mathf.Atan2(0.15f, SpatialTyping.Distance) * Mathf.Rad2Deg;
            Assert.GreaterOrEqual(down - half, 12f, "its top edge stays below the field");
            Assert.LessOrEqual(down, SpatialTyping.MaxDownDeg + 1e-3f);
            Assert.AreEqual(-45f, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0.5f, "turned to where the person looks");
            Assert.Greater(Vector3.Dot(p.rotation * Vector3.forward, d.normalized), 0.999f, "faces the eyes");
            var level = SpatialTyping.KeyboardPose(eye, Vector3.forward, -20f, 0.1f);
            float levelDown = -Mathf.Atan2((level.position - eye).y, (level.position - eye).z) * Mathf.Rad2Deg;
            Assert.AreEqual(SpatialTyping.MinDownDeg, levelDown, 0.01f, "never higher than the comfortable minimum");
        }

        [Test]
        public void SpeechSaysAUsefulThingOnce()
        {
            var p = new SpeechPolicy();
            Assert.IsFalse(p.Allow("The Kinect cannot see you. Step back onto the stand mark.", "Learn|0|0|1", 0f, false), "no spoken prompt to move");
            Assert.IsTrue(SpeechPolicy.IsNag("Check that the Kinect can see your whole body."), "nothing about tracking");
            Assert.IsFalse(SpeechPolicy.IsNag("Stand with your feet apart and lift."), "a teacher's step text is spoken");
            Assert.IsTrue(p.Allow("Trial 1. Follow the see-through figure.", "Learn|0|0|1", 0f, false));
            Assert.IsFalse(p.Allow("Trial 1. Follow the see-through figure.", "Learn|0|0|1", 3f, false), "once per moment");
            Assert.IsTrue(p.Allow(PracticeCoach.BackCue, "Learn|0|0|1", 5f, false));
            Assert.IsFalse(p.Allow(PracticeCoach.KneesCue, "Learn|0|0|1", 9f, false), "at most one hint every 8 seconds");
            Assert.IsTrue(p.Allow(PracticeCoach.KneesCue, "Learn|0|0|1", 14f, false));
            Assert.IsFalse(p.Allow(PracticeCoach.BackCue, "Learn|0|0|1", 40f, false), "each hint once per trial");
            Assert.IsTrue(p.Allow(PracticeCoach.BackCue, "Learn|0|0|2", 50f, false), "again in the next trial");
            Assert.IsFalse(p.Allow("Lift with your legs.", "Learn|0|0|2", 60f, true), "nothing while typing");
            p.Forget();
            Assert.IsTrue(p.Allow("Trial 1. Follow the see-through figure.", "Learn|0|0|1", 70f, false), "a new session");
            Assert.AreEqual("Lift the box", Narrator.Plain("<b>Lift</b>   the box "));
        }

        [Test]
        public void ChipsAndBoardLinesUseFewWords()
        {
            Assert.AreEqual(("Running", UiTone.Safe), TrainerTablet.PartChip(TrackingHub.PartState.Running));
            Assert.AreEqual(("Not answering", UiTone.High), TrainerTablet.PartChip(TrackingHub.PartState.NotAnswering));
            Assert.AreEqual(("Stopped", UiTone.Resting), TrainerTablet.PartChip(TrackingHub.PartState.Stopped));
            Assert.AreEqual(("Looking for you", UiTone.Caution), TrainerTablet.BodyChip(null));
            StringAssert.StartsWith("Lay the board flat", TrainerTablet.BoardLine("", null));
            var result = new BoardResult
            {
                cameras = new[]
                {
                    new BoardCamera { name = "iphone 12", found = true, height_m = 1.21f, place_again = false },
                    new BoardCamera { name = "Kinect colour", found = false },
                },
            };
            string line = TrainerTablet.BoardLine("Board read by 1 of 2 cameras.", result);
            StringAssert.Contains("iPhone 12 1.21 m", line);
            StringAssert.Contains("Kinect colour did not see it", line);
        }

        [Test]
        public void PagesThatSayNothingHoldBackAutomaticSpeech()
        {
            Assert.IsTrue(TrainerTablet.QuietPageOf(TrainerTablet.Page.TeachStep), "Teach pages do not speak");
            Assert.IsTrue(TrainerTablet.QuietPageOf(TrainerTablet.Page.TeachTutorial));
            Assert.IsTrue(TrainerTablet.QuietPageOf(TrainerTablet.Page.Calibration), "nor do the tracking pages");
            Assert.IsTrue(TrainerTablet.QuietPageOf(TrainerTablet.Page.Home));
            Assert.IsTrue(TrainerTablet.QuietPageOf(TrainerTablet.Page.Retry), "the next trial is shown on the floor, not said");
            Assert.IsFalse(TrainerTablet.QuietPageOf(TrainerTablet.Page.Demo));
            Assert.IsFalse(TrainerTablet.QuietPageOf(TrainerTablet.Page.Practice));
            Assert.IsFalse(TrainerTablet.QuietPageOf(TrainerTablet.Page.Feedback));
            var p = new SpeechPolicy();
            Assert.IsFalse(p.Allow("Stand with your feet apart and lift.", "Teach|0|0|0", 0f, false, true));
            StringAssert.StartsWith("quiet page", p.LastHeldBack);
            Assert.IsTrue(p.Allow("Stand with your feet apart and lift.", "Learn|0|0|0", 1f, false, false), "the same words on a speaking page");
            Assert.AreEqual("Read aloud", TrainerTablet.ReadLabel, "without a reading of its own the button offers to read");
        }

        [Test]
        public void ServiceLinesCarryNoFileNames()
        {
            const string vr = "Headset and wands: not connected (start SteamVR and tracked_devices.py on the laptop).";
            Assert.AreEqual(UiCopy.HeadsetNotConnected, UiCopy.HeadsetLine(vr));
            Assert.AreEqual("Not connected. Wake the headset and connect it to this laptop.", UiCopy.HeadsetNotConnected);
            Assert.AreEqual(UiCopy.HeadsetNotConnected, TrainerTablet.HeadsetStep(vr, true), "the same words with the reader running");
            Assert.AreEqual(UiCopy.HeadsetNotConnected, TrainerTablet.HeadsetStep(vr, false));
            Assert.AreEqual("Placed within 2.1 cm, tracking headset, left wand, right wand.",
                TrainerTablet.HeadsetStep("Headset and wands: placed within 2.1 cm, tracking hmd, left, right.", true));
            Assert.AreEqual("Board read by 2 of 3 cameras.", UiCopy.Clean("Board read by 2 of 3 cameras (see board_verticals.py output)."));
            Assert.AreEqual("Saved.", UiCopy.Clean("Saved E:\\XRE_InstantHMR_Quest3\\data\\steamvr_placement.json."));
            Assert.AreEqual("Started the camera service.", UiCopy.Clean("Started the camera service pose_cams.py."));
            Assert.AreEqual("Room lined up with the Kinect, within 1.6 cm.", UiCopy.Clean("Room lined up with the Kinect, within 1.6 cm."), "numbers are not file names");
        }

        [Test]
        public void CameraButtonsShareTheRowWithShortNames()
        {
            Assert.AreEqual("Kinect", UiCopy.ShortDeviceName("Kinect colour"));
            Assert.AreEqual("iPhone 13", UiCopy.ShortDeviceName("Iphone 13 promax"));
            Assert.AreEqual("Galaxy Note9", UiCopy.ShortDeviceName("Galaxy Note9"));
            Assert.AreEqual("Galaxy Note9", UiCopy.ShortDeviceName("Samsung Galaxy Note 9"));
            Assert.AreEqual("Pixel 7", UiCopy.ShortDeviceName("pixel 7 pro"));
            Assert.AreEqual("S25 Ultra", UiCopy.ShortDeviceName("S25 Ultra"), "a model name of one word keeps its suffix");
            Assert.AreEqual("Galaxy S25", UiCopy.ShortDeviceName("Samsung Galaxy S25 Ultra"));
            Assert.AreEqual("Note9", UiCopy.ShortDeviceName("Galaxy Note9", true), "the compact form for a narrow button");
            Assert.AreEqual("iPhone 13", UiCopy.ShortDeviceName("Iphone 13 promax", true));
            Assert.AreEqual("Camera", UiCopy.ShortDeviceName(""));
            for (int n = 1; n <= 5; n++)
            {
                var first = UiCopy.SpreadRow(0, n);
                var last = UiCopy.SpreadRow(n - 1, n);
                Assert.AreEqual(48f, first.x, 1e-3f);
                Assert.AreEqual(952f, last.x + last.y, 1e-3f, "the row ends at the content edge with " + n);
                if (n > 1) Assert.AreEqual(16f, UiCopy.SpreadRow(1, n).x - (first.x + first.y), 1e-3f, "16 units apart");
            }
            Assert.AreEqual(214f, UiCopy.SpreadRow(0, 4).y, 1e-3f, "four buttons of 214 instead of 171");
        }

        [Test]
        public void TrackingCaptionsAreShortAndOnOneLineEach()
        {
            Assert.AreEqual("Trainer body: Combined + headset. The Kinect stands in for now.",
                TrainerTablet.TrainerBodyLine("Combined + headset", true));
            Assert.AreEqual("Trainer body: Kinect.", TrainerTablet.TrainerBodyLine("Kinect", false));
            Assert.AreEqual("Phone cameras on · join at https://192.168.1.20:8443", TrainerTablet.PhonesLine(true, true, "https://192.168.1.20:8443"));
            Assert.AreEqual("Phone cameras on standby", TrainerTablet.PhonesLine(true, false, ""));
            Assert.AreEqual("Phones join at https://x", TrainerTablet.PhonesLine(false, false, "https://x"));
            Assert.AreEqual("13 frames a second", TrainerTablet.CameraMeta("ready", 13.2f));
            Assert.AreEqual("1 frame a second", TrainerTablet.CameraMeta("ready", 1f));
            Assert.AreEqual("Standby", TrainerTablet.CameraMeta("standby", 0f));
        }

        [Test]
        public void BodyViewsDrawBelowTheirNames()
        {
            Vector2 area = TrainerTablet.ViewDrawingSize;
            Assert.AreEqual(136f, area.y, 1e-3f, "the top 44 of 180 units hold the view's name");
            foreach (var corner in new[] { new Vector3(-1f, 0f, -1f), new Vector3(1f, 0f, 1f), new Vector3(-1f, 0f, 1f), new Vector3(1f, 0f, -1f) })
            {
                Vector2 p = TrainerTablet.ToView(corner, 0f, 90f);
                Assert.That(p.y, Is.InRange(0f, area.y), "above " + corner);
                Assert.That(p.x, Is.InRange(0f, area.x), "above " + corner);
            }
            // From the front, a 1.9 m tall person's head stays under the name
            Assert.Less(TrainerTablet.ToView(new Vector3(0f, 1.9f, 0f), 0f, 0f).y, area.y);
            Assert.Greater(TrainerTablet.ToView(Vector3.zero, 0f, 0f).y, 0f, "the feet stand above the bottom edge");
        }

        [Test]
        public void OneAngleHasOneToneOnTheTabletAndTheDisplay()
        {
            var pairs = new[] { JointPictogram.Back, JointPictogram.Knee, JointPictogram.Neck, JointPictogram.Arms };
            foreach (var spec in pairs)
            {
                Assert.IsNotNull(spec.Dial, spec.Name + " names the display's dial");
                for (float v = spec.Min - 20f; v <= spec.Max + 20f; v += 2.5f)
                {
                    float x = v + 0.37f;
                    Assert.AreEqual(UiKit.ToneOf(Anatomy.AngleDial.BandOf(spec.Dial, x, float.NaN)), JointPictogram.ToneOf(spec, x, null), $"{spec.Name} {x}");
                    if (spec.FollowsGuide)
                        foreach (float g in new[] { 0f, 35f, 80f, 120f })
                            Assert.AreEqual(UiKit.ToneOf(Anatomy.AngleDial.BandOf(spec.Dial, x, g)), JointPictogram.ToneOf(spec, x, g), $"{spec.Name} {x} guide {g}");
                }
            }
            Assert.AreSame(JointPictogram.KneeBandsAround(80.2f), JointPictogram.KneeBandsAround(79.8f), "knee bands are made once per degree of the guide");
        }

        [Test]
        public void DialsAreDrawnAgainOnlyWhenTheyMove()
        {
            Assert.IsFalse(TrainerTablet.DialMoved(10.2f, 10f), "a fifth of a degree: the drawing stays");
            Assert.IsTrue(TrainerTablet.DialMoved(10.3f, 10f), "a quarter of a degree or more: drawn again");
            Assert.IsTrue(TrainerTablet.DialMoved(9.7f, 10f));
            Assert.IsFalse(TrainerTablet.DialMoved(float.NaN, float.NaN), "no body, still no body");
            Assert.IsTrue(TrainerTablet.DialMoved(float.NaN, 5f), "the body went away");
            Assert.IsTrue(TrainerTablet.DialMoved(5f, float.NaN), "the body came back");
        }

        [Test]
        public void DialsDrawTheFixedPartQuietlyAndTheBandsClearly()
        {
            Assert.AreEqual(10f, JointPictogram.ArcWidth);
            Assert.AreEqual(14f, JointPictogram.ActiveArcWidth);
            Assert.AreEqual(0.55f, JointPictogram.ArcAlpha, 1e-4f);
            Assert.AreEqual("#66768A", Hex(UiKit.Faint), "the fixed part is drawn in faint, darker than the white guide");
        }

        [Test]
        public void TitlesShareOneBaselineAndBoldIsNotSpacedOut()
        {
            Assert.AreEqual(0x201, UiKit.AlignmentOnLineBox(0x1001), "centred on the line box, not on the letters");
            Assert.AreEqual(0x204, UiKit.AlignmentOnLineBox(0x1004));
            Assert.AreEqual(0x202, UiKit.AlignmentOnLineBox(0x1002));
            Assert.AreEqual(0x101, UiKit.AlignmentOnLineBox(0x101), "top-left stays");
            Assert.LessOrEqual(UiKit.BoldSpacing, 1.5f);
            Assert.AreEqual(0.55f, UiKit.BoldStyle, 0.05f);
            Assert.AreEqual(UiKit.SizeButton, 28f, "primary labels are bold 28 like the others");
        }

        [Test]
        public void TheKeyboardsKeysAreLargeEnoughForTheRay()
        {
            Assert.AreEqual(0.60f, SpatialTyping.Distance, 1e-4f);
            Assert.AreEqual(45f, SpatialTyping.MaxDownDeg, 1e-4f);
            Assert.GreaterOrEqual(SpatialTyping.KeyPitch, SpatialTyping.MinKeyPitch);
            Assert.GreaterOrEqual(SpatialTyping.MinKeyPitch, 0.030f);
            float degrees = 2f * Mathf.Atan2(SpatialTyping.MinKeyPitch / 2f, SpatialTyping.Distance) * Mathf.Rad2Deg;
            Assert.GreaterOrEqual(degrees, 2.85f, "the smallest key pitch is about 2.9 degrees at the keyboard's distance");
            Assert.AreEqual(0.024f, SpatialTyping.PlateMarginMetres, 1e-5f);
            Assert.AreEqual(0.92f, SpatialTyping.PlateAlpha, 1e-5f);
        }
    }
}
