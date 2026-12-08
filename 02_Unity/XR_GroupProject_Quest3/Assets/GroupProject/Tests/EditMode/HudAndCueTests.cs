using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace XRE.GroupProject.Tests
{
    // The heads-up display's rectangle
    public class HudTests
    {
        const float Fps = 90f;
        static readonly HudView[] Views = { HudView.Avatar, HudView.Posture };

        static void Run(HudFollow f, float yaw, float pitch, float seconds)
        {
            for (int i = 0; i < Mathf.RoundToInt(seconds * Fps); i++) f.Step(yaw, pitch, 1f / Fps);
        }

        static Vector2 InView(HudFollow f, float headYaw, float headPitch, Vector2 at) =>
            HudMath.InView(headYaw, headPitch, HudMath.PanelDirection(f.Yaw, f.Pitch, at.x, at.y));

        [Test]
        public void TheRectangleIsSmallAndSitsInTheLowerRight()
        {
            Assert.AreEqual(8.6f, HudMath.DegreesOf(HudMath.PanelHeight, HudMath.Distance), 0.1f, "0.18 m at 1.2 m");
            Assert.AreEqual(HudMath.PanelHeight, HudMath.WidthAt(HudMath.DegreesOf(HudMath.PanelHeight, HudMath.Distance), HudMath.Distance), 1e-5f);
            float before = 0.34f * 0.34f + 0.40f * 0.34f;
            Assert.Less(HudMath.AvatarWidth * HudMath.PanelHeight, before / 8f, "a small part of the two earlier panels");
            Assert.Less(HudMath.PostureWidth * HudMath.PanelHeight, before / 4f);
            Assert.AreEqual(1.6f, HudMath.PictureAspect(HudView.Posture), 1e-4f, "the posture copy keeps the display's 16 to 10");
            Assert.AreEqual((float)HudPostureCopy.Width / HudPostureCopy.Height, HudMath.PictureAspect(HudView.Posture), 1e-3f, "and so does its picture");
            Assert.Less(HudMath.PictureAspect(HudView.Avatar), 1f, "the figures' picture is taller than wide");
            Assert.AreEqual((float)HudFigureCamera.Width / HudFigureCamera.Height, HudMath.PictureAspect(HudView.Avatar), 0.01f);
            foreach (var v in Views)
            {
                Vector2 c = HudMath.Centre(v);
                float halfWidth = HudMath.DegreesOf(HudMath.WidthOf(v), HudMath.Distance) / 2f;
                float halfHeight = HudMath.DegreesOf(HudMath.PanelHeight, HudMath.Distance) / 2f;
                Assert.Greater(c.x, 0f, v + ": right of the centre");
                Assert.Less(c.y, 0f, v + ": below it");
                Assert.AreEqual(HudMath.RightDegrees, c.x + halfWidth, 1e-3f, v + ": its right edge");
                Assert.AreEqual(HudMath.BottomDegrees, c.y - halfHeight, 1e-3f, v + ": its bottom edge");
                var nearest = new Vector2(c.x - halfWidth, c.y + halfHeight);
                Assert.GreaterOrEqual(nearest.magnitude, HudMath.ClearDegrees / 2f, v + ": the middle 30 degrees stay clear");
                var f = new HudFollow();
                f.Step(30f, -20f, 1f / Fps);
                var seen = InView(f, 30f, -20f, c);
                Assert.AreEqual(c.x, seen.x, 0.05f, v + ": in head space even while looking down");
                Assert.AreEqual(c.y, seen.y, 0.05f, v.ToString());
            }
            Assert.AreEqual(HudMath.Centre(HudView.Avatar).y, HudMath.Centre(HudView.Posture).y, 1e-4f, "one rectangle: only its width changes");
            Assert.Greater(HudMath.Centre(HudView.Avatar).x, HudMath.Centre(HudView.Posture).x, "the wider one grows to the left");
        }

        [Test]
        public void ItStaysInViewForHeadTurnsAndPitches()
        {
            foreach (var view in Views)
            {
                Vector2 at = HudMath.Centre(view);
                foreach (var (yaw, pitch) in new[] { (90f, 0f), (-90f, 0f), (0f, -60f), (90f, -60f), (-90f, -60f) })
                    foreach (bool sudden in new[] { true, false })
                    {
                        var f = new HudFollow();
                        Run(f, 0f, 0f, 1f);
                        float headYaw = 0f, headPitch = 0f;
                        for (int i = 0; i < Fps * 3f; i++)
                        {
                            float t = i / Fps, k = sudden ? 1f : Mathf.Clamp01(t / 0.3f);
                            headYaw = yaw * k;
                            headPitch = pitch * k;
                            f.Step(headYaw, headPitch, 1f / Fps);
                            var v = InView(f, headYaw, headPitch, at);
                            string when = $"{view}, turn {yaw}, pitch {pitch}, {(sudden ? "sudden" : "quick")}, {t:0.00} s";
                            Assert.LessOrEqual(Mathf.Abs(v.x), Mathf.Abs(at.x) + HudMath.MaxLag + 2f, when);
                            Assert.LessOrEqual(Mathf.Abs(v.y), Mathf.Abs(at.y) + HudMath.MaxLag + 2f, when);
                        }
                        var settled = InView(f, headYaw, headPitch, at);
                        Assert.AreEqual(at.x, settled.x, 0.5f, "settled back at its place");
                        Assert.AreEqual(at.y, settled.y, 0.5f);
                    }
            }
        }

        [Test]
        public void ItIgnoresThreeDegreeJitter()
        {
            var f = new HudFollow();
            Run(f, 10f, -20f, 3f);
            float yaw = f.Yaw, pitch = f.Pitch;
            var random = new System.Random(7);
            for (int i = 0; i < Fps * 5f; i++)
            {
                double a = random.NextDouble() * Math.PI * 2.0, r = random.NextDouble() * 3.0;
                f.Step(10f + (float)(r * Math.Cos(a)), -20f + (float)(r * Math.Sin(a)), 1f / Fps);
                Assert.AreEqual(yaw, f.Yaw, 1e-5f, "a nod or a breath does not move the rectangle");
                Assert.AreEqual(pitch, f.Pitch, 1e-5f);
            }
            Assert.IsFalse(f.Moving);
        }

        [Test]
        public void ItFollowsWithAQuarterSecondTimeConstant()
        {
            var f = new HudFollow();
            Run(f, 0f, 0f, 1f);
            Run(f, 12f, 0f, HudMath.Tau);
            Assert.AreEqual(12f * Mathf.Exp(-1f), 12f - f.Yaw, 0.3f, "a 12-degree turn is a third left after 0.25 s");
            Run(f, 12f, 0f, 3f);
            Assert.AreEqual(12f, f.Yaw, HudMath.Settle);
            Assert.IsFalse(f.Moving);
        }

        [Test]
        public void ARecentreOrATeleportMovesItAtOnce()
        {
            var f = new HudFollow();
            Run(f, 0f, 0f, 1f);
            f.Forget();
            f.Step(120f, -10f, 1f / Fps);
            Assert.AreEqual(120f, f.Yaw, 1e-4f);
            Assert.AreEqual(-10f, f.Pitch, 1e-4f);
        }

        [Test]
        public void ItDimsWhileTheHeadFacesTheStage()
        {
            Vector3 eye = new Vector3(0f, 1.6f, 0f), stage = new Vector3(0f, 0.9f, 3.6f);
            Vector3 toStage = (stage - eye).normalized;
            Assert.IsTrue(HudMath.FacesStage(toStage, eye, stage));
            Assert.IsTrue(HudMath.FacesStage(Quaternion.Euler(0f, 20f, 0f) * toStage, eye, stage));
            Assert.IsFalse(HudMath.FacesStage(Quaternion.Euler(0f, 30f, 0f) * toStage, eye, stage));
            Assert.IsFalse(HudMath.FacesStage(Vector3.down, eye, stage), "looking down at the box");
            float a = 1f;
            for (int i = 0; i < Fps * 0.15f; i++) a = HudMath.Dim(a, true, 1f / Fps);
            Assert.AreEqual(0.75f, a, 0.02f, "halfway after 0.15 s");
            for (int i = 0; i < Fps * 0.2f; i++) a = HudMath.Dim(a, true, 1f / Fps);
            Assert.AreEqual(HudMath.Dimmed, a, 1e-4f);
            for (int i = 0; i < Fps * 0.31f; i++) a = HudMath.Dim(a, false, 1f / Fps);
            Assert.AreEqual(1f, a, 1e-4f, "looking away brings it back to full");
        }

        [Test]
        public void TheFiguresCameraFramesTheWholeBodyFromTheFrontALittleToTheSide()
        {
            foreach (float size in new[] { 1f, 0.6f, 1.4f })
                foreach (float turn in new[] { 0f, 135f, -60f })
                {
                    var rot = Quaternion.Euler(0f, turn, 0f);
                    var feet = new Vector3(1f, 0.05f, 3f);
                    var pose = HudMath.FigureCamera(feet, rot, size);
                    string at = $"size {size}, turn {turn}";
                    Vector3 middle = feet + Vector3.up * (HudMath.FigureCentre * size);
                    Vector3 away = pose.position - middle;
                    Assert.AreEqual(HudMath.FigureDistance * size, away.magnitude, 1e-3f, at);
                    Assert.Less(Vector3.Angle(pose.rotation * Vector3.forward, -away), 0.1f, at + ": it looks at the body's middle");
                    Vector3 flat = Vector3.ProjectOnPlane(away, Vector3.up);
                    Assert.AreEqual(HudMath.FigureYaw, Vector3.Angle(rot * Vector3.back, flat), 0.05f, at + ": 30 degrees to the side of the figure's front");
                    Assert.AreEqual(HudMath.FigurePitch, Vector3.Angle(flat, away), 0.05f, at + ": 10 degrees above");
                    Assert.AreEqual(0f, (pose.rotation * Vector3.right).y, 1e-4f, at + ": no roll");
                    float half = HudMath.FigureDistance * size * Mathf.Tan(HudMath.FigureFov * 0.5f * Mathf.Deg2Rad);
                    Assert.AreEqual(HudMath.FigureFrame * size * 0.5f, half, 1e-3f, at + ": the same frame at any platform size");
                }
            Assert.Greater(HudMath.FigureCentre + HudMath.FigureFrame * 0.5f, 1.95f, "room over the head");
            Assert.Less(HudMath.FigureCentre - HudMath.FigureFrame * 0.5f, 0f, "and under the feet");
            Assert.Greater(HudMath.FigureFrame * HudMath.PictureAspect(HudView.Avatar), 1.6f, "a bent body and its arms fit across");
            Assert.Less(HudMath.FigureNear, HudMath.FigureDistance - 1.2f, "the body is between the clip planes");
            Assert.Greater(HudMath.FigureFar, HudMath.FigureDistance + 1.2f);
            Assert.AreEqual(1f, HudMath.SizeOrLife(0f), 1e-6f, "a figure without a size is at life size");
        }

        [Test]
        public void ThePicturesLayersAreTheirOwn()
        {
            Assert.AreNotEqual(HudLayers.Figures, HudLayers.Panel);
            foreach (int layer in new[] { HudLayers.Figures, HudLayers.Panel })
            {
                Assert.GreaterOrEqual(layer, 8, "a user layer");
                Assert.Less(layer, 30, "not one the tests borrow");
                Assert.AreEqual("", LayerMask.LayerToName(layer), "unnamed, so no scene object is on it");
            }
            Assert.AreEqual(~0 & ~HudLayers.Both, HudLayers.Without(~0), "another camera leaves both out");
            Assert.AreEqual(1 << 5, HudLayers.Without(1 << 5), "and keeps its own layers");
        }
    }

    // Tests the watch panel opening and closing on its wand: 35 degrees, 0.6 m, 0.2 s, 150 ms
    public class WatchPanelRuleTests
    {
        const float Dt = 1f / 90f;

        static void Run(WatchRule r, float up, float distance, bool holding, float seconds)
        {
            for (int i = 0; i < Mathf.RoundToInt(seconds / Dt); i++) r.Step(up, distance, holding, Dt);
        }

        [Test]
        public void ItOpensWhenTheRingFacesTheEyesForAFifthOfASecond()
        {
            var r = new WatchRule();
            Run(r, 20f, 0.4f, false, 0.15f);
            Assert.IsFalse(r.Open, "not before 0.2 s");
            Run(r, 20f, 0.4f, false, 0.06f);
            Assert.IsTrue(r.Open);
            Assert.Less(r.Openness, 1f);
            Run(r, 20f, 0.4f, false, 0.16f);
            Assert.AreEqual(1f, r.Openness, 1e-4f, "open over 150 ms");
        }

        [Test]
        public void ItNeedsTheAngleAndTheReach()
        {
            var r = new WatchRule();
            Run(r, 40f, 0.4f, false, 1f);
            Assert.IsFalse(r.Open, "the up axis 40 degrees from the eyes");
            Run(r, 20f, 0.7f, false, 1f);
            Assert.IsFalse(r.Open, "the wand 0.7 m from the head");
            Run(r, 20f, 0.4f, false, 0.1f);
            Run(r, 50f, 0.4f, false, Dt);
            Run(r, 20f, 0.4f, false, 0.15f);
            Assert.IsFalse(r.Open, "the hold starts again when it is broken");
        }

        [Test]
        public void NeverWhileItsHandHoldsSomething()
        {
            var r = new WatchRule();
            Run(r, 10f, 0.3f, true, 1f);
            Assert.IsFalse(r.Open);
            Run(r, 10f, 0.3f, false, 0.3f);
            Assert.IsTrue(r.Open);
            r.Step(10f, 0.3f, true, Dt);
            Assert.IsFalse(r.Open, "taking hold of the box closes it");
        }

        [Test]
        public void LoweredItCloses()
        {
            var r = new WatchRule();
            Run(r, 10f, 0.3f, false, 0.5f);
            Assert.IsTrue(r.Open);
            Run(r, 45f, 0.5f, false, 1f);
            Assert.IsTrue(r.Open, "a wrist that turns a little while the other hand points stays open");
            Run(r, 100f, 0.6f, false, 0.1f);
            Assert.IsTrue(r.Open, "a moment's dip does not close it");
            Run(r, 100f, 0.6f, false, 0.15f);
            Assert.IsFalse(r.Open, "lowered for 0.2 s, it closes");
            Run(r, 100f, 0.6f, false, 0.2f);
            Assert.AreEqual(0f, r.Openness, 1e-4f);
        }
    }

    // The trial's switches
    public class CueSwitchTests
    {
        static readonly Cue[] All = (Cue[])Enum.GetValues(typeof(Cue));

        [Test]
        public void EachSwitchSetsExactlyItsOwnPart()
        {
            foreach (var cue in All)
            {
                var s = new CueSettings { corrections = true, onBody = true };
                CueSwitches.Set(s, cue, false);
                Assert.IsFalse(CueSwitches.Get(s, cue), cue.ToString());
                foreach (var other in All.Where(o => o != cue)) Assert.IsTrue(CueSwitches.Get(s, other), $"{cue} off leaves {other} on");
                Assert.AreEqual(HudView.Avatar, s.View, cue + " off leaves the display's view");
                CueSwitches.Set(s, cue, true);
                Assert.IsTrue(s.Same(new CueSettings { corrections = true, onBody = true }), cue + " back on");
            }
        }

        [Test]
        public void EachFigureSwitchHidesOnlyItsFigure()
        {
            var roles = new[] { FigurePlatform.Role.Guide, FigurePlatform.Role.You, FigurePlatform.Role.Demonstrator };
            foreach (var cue in All)
            {
                var s = new CueSettings();
                CueSwitches.Set(s, cue, false);
                bool figure = CueSwitches.IsFigure(cue, out var own);
                Assert.AreEqual(cue == Cue.Guide || cue == Cue.You || cue == Cue.Demonstrator, figure, cue.ToString());
                foreach (var role in roles)
                    Assert.AreEqual(!(figure && role == own), CueSwitches.Shows(s, role), $"{cue} off and the {role}");
            }
        }

        [Test]
        public void TheSwitchesKeepTheirOrder()
        {
            CollectionAssert.AreEqual(new[] { Cue.HeadsUp, Cue.VoiceGuide, Cue.Corrections, Cue.Guide, Cue.You, Cue.Demonstrator }, CueSwitches.Watch);
            CollectionAssert.AreEqual(CueSwitches.Watch.Concat(new[] { Cue.ColoursOnYou, Cue.OnBody }).ToArray(), CueSwitches.Chips);
            CollectionAssert.AreEqual(new[] { "Heads-up display", "Voice guide", "Joint corrections", "Guide", "You", "Demonstrator", "Colours on you", "Avatar on my body" },
                CueSwitches.Chips.Select(CueSwitches.Label).ToArray());
            CollectionAssert.AreEquivalent(All, CueSwitches.Chips, "every switch is a chip on the practice page");
        }

        [Test]
        public void JointCorrectionsAreOffByDefaultAndDimmedWithoutTheVoiceGuide()
        {
            var s = new CueSettings();
            Assert.IsFalse(s.corrections);
            Assert.AreEqual(20, CueSwitches.Threshold(s));
            Assert.IsFalse(CueSwitches.CorrectionsSpeak(s));
            s.corrections = true;
            Assert.IsTrue(CueSwitches.CorrectionsSpeak(s));
            Assert.IsTrue(CueSwitches.Usable(s, Cue.Corrections));
            s.voiceGuide = false;
            Assert.IsFalse(CueSwitches.Usable(s, Cue.Corrections), "dimmed while the voice guide is off");
            Assert.IsFalse(CueSwitches.CorrectionsSpeak(s), "and silent");
            Assert.IsTrue(s.corrections, "it keeps its setting");
            Assert.IsTrue(CueSwitches.Usable(s, Cue.Guide));
        }

        [Test]
        public void TheThresholdKnobGoesFromTenToFortyFiveInStepsOfFive()
        {
            Assert.AreEqual(20, JointCorrectionRule.ClampThreshold(0), "nothing set is the default");
            Assert.AreEqual(10, JointCorrectionRule.ClampThreshold(3));
            Assert.AreEqual(45, JointCorrectionRule.ClampThreshold(60));
            Assert.AreEqual(25, JointCorrectionRule.ClampThreshold(23));
            Assert.AreEqual(20, JointCorrectionRule.ClampThreshold(22));
            var steps = Enumerable.Range(0, 12).Select(i => JointCorrectionRule.StepThreshold(10, i)).Distinct().ToArray();
            CollectionAssert.AreEqual(new[] { 10, 15, 20, 25, 30, 35, 40, 45 }, steps);
            Assert.AreEqual(10, JointCorrectionRule.StepThreshold(10, -1), "held at its ends");
            Assert.AreEqual(45, JointCorrectionRule.StepThreshold(45, 1));
            var s = new CueSettings();
            CueSwitches.StepThreshold(s, 2);
            Assert.AreEqual(30, CueSwitches.Threshold(s));
            var rule = new JointCorrectionRule { Threshold = 7 };
            Assert.AreEqual(10, rule.Threshold);
        }

        [Test]
        public void ATryNotesWhatWasShownAllThrough()
        {
            var shown = new CueSettings();
            var now = new CueSettings();
            now.guide = false;
            shown.NoteDuring(now);
            now.guide = true;
            shown.NoteDuring(now);
            Assert.IsFalse(shown.guide, "a try with the guide hidden for a while is not one with the guide");
            Assert.IsTrue(shown.you && shown.demonstrator && shown.headsUp);
            Assert.IsFalse(shown.corrections);
            now.corrections = true;
            now.correctionDegrees = 30;
            shown.NoteDuring(now);
            now.correctionDegrees = 25;
            shown.NoteDuring(now);
            now.corrections = false;
            shown.NoteDuring(now);
            Assert.IsTrue(shown.corrections, "corrections on at any moment mark the try");
            Assert.AreEqual(25, shown.correctionDegrees, "at the smallest threshold used");
            now.headsUp = false;
            shown.NoteDuring(now);
            Assert.IsFalse(shown.headsUp, "the heads-up display switched off for a while");
            var start = new CueSettings { View = HudView.Posture };
            start.NoteDuring(new CueSettings());
            Assert.AreEqual(HudView.Posture, start.View, "the view the try started with");
        }
    }

    // Each trainee keeps their switches, the heads-up display's view, the joint corrections and the threshold
    public class CueProfileTests
    {
        string root;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "xre_cues_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(root);
            TutorialStore.OverrideRoot = root;
            ProfileStore.OverrideRoot = Path.Combine(root, "Profiles");
        }

        [TearDown]
        public void TearDown()
        {
            ProfileStore.OverrideRoot = null;
            TutorialStore.OverrideRoot = null;
            try { Directory.Delete(root, true); } catch (Exception) { }
        }

        void WriteOld(string name, string cues)
        {
            string dir = Path.Combine(ProfileStore.Root, name);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, ProfileStore.ProfileFile), "{\"format\":\"ite-trainee-1\",\"name\":\"" + name + "\",\"cues\":" + cues + "}");
        }

        [Test]
        public void EachTraineeKeepsTheirSwitchesAndThreshold()
        {
            var a = ProfileStore.Create("Ana");
            var b = ProfileStore.Create("Ben");
            StringAssert.StartsWith(root, a.Folder);
            a.Cues.corrections = true;
            a.Cues.correctionDegrees = 35;
            a.Cues.headsUp = false;
            a.Cues.View = HudView.Posture;
            ProfileStore.Save(a);
            b.Cues.demonstrator = false;
            ProfileStore.Save(b);
            var a2 = ProfileStore.Find("ANA");
            var b2 = ProfileStore.Find("ben");
            Assert.IsTrue(a2.Cues.corrections);
            Assert.AreEqual(35, CueSwitches.Threshold(a2.Cues));
            Assert.IsFalse(a2.Cues.headsUp);
            Assert.AreEqual(HudView.Posture, a2.Cues.View);
            Assert.IsTrue(a2.Cues.Same(a.Cues));
            StringAssert.Contains("\"hudView\": \"posture\"", File.ReadAllText(Path.Combine(a2.Folder, ProfileStore.ProfileFile)), "the view is kept as a word");
            Assert.IsFalse(b2.Cues.corrections);
            Assert.AreEqual(20, CueSwitches.Threshold(b2.Cues));
            Assert.IsFalse(b2.Cues.demonstrator);
            Assert.IsTrue(b2.Cues.guide && b2.Cues.you && b2.Cues.headsUp);
            Assert.AreEqual(HudView.Avatar, b2.Cues.View, "My avatar by default");
        }

        [Test]
        public void AnOlderProfileReadsWithTheCorrectionsOff()
        {
            WriteOld("Old", "{\"headsUp\":true,\"voiceGuide\":true,\"guide\":false,\"you\":true,\"demonstrator\":true,\"mirrorPanel\":true,\"posturePanel\":true,\"coloursOnYou\":true}");
            var p = ProfileStore.Find("Old");
            Assert.IsNotNull(p);
            Assert.IsFalse(p.Cues.guide);
            Assert.IsFalse(p.Cues.corrections);
            Assert.AreEqual(20, CueSwitches.Threshold(p.Cues));
            Assert.IsTrue(p.Cues.headsUp);
            Assert.AreEqual(HudView.Avatar, p.Cues.View, "both panels on: My avatar");
        }

        [Test]
        public void AnOlderProfilesPanelsGiveTheDisplaysView()
        {
            WriteOld("Posture Only", "{\"headsUp\":true,\"voiceGuide\":false,\"mirrorPanel\":false,\"posturePanel\":true}");
            WriteOld("Mirror Only", "{\"headsUp\":true,\"mirrorPanel\":true,\"posturePanel\":false}");
            WriteOld("Neither", "{\"headsUp\":true,\"mirrorPanel\":false,\"posturePanel\":false}");
            WriteOld("Off", "{\"headsUp\":false,\"mirrorPanel\":false,\"posturePanel\":true}");
            WriteOld("Bare", "{\"guide\":false}");

            var posture = ProfileStore.Find("Posture Only");
            Assert.AreEqual(HudView.Posture, posture.Cues.View, "only the posture panel on");
            Assert.IsTrue(posture.Cues.headsUp);
            Assert.IsFalse(posture.Cues.voiceGuide, "the other switches read as before");
            Assert.AreEqual(HudView.Avatar, ProfileStore.Find("Mirror Only").Cues.View);
            var neither = ProfileStore.Find("Neither");
            Assert.IsFalse(neither.Cues.headsUp, "both panels off: the display off");
            Assert.AreEqual(HudView.Avatar, neither.Cues.View);
            var off = ProfileStore.Find("Off");
            Assert.IsFalse(off.Cues.headsUp);
            Assert.AreEqual(HudView.Posture, off.Cues.View, "switched off, it keeps the view for when it comes back on");
            var bare = ProfileStore.Find("Bare");
            Assert.IsTrue(bare.Cues.headsUp, "without any of the display's switches: on");
            Assert.AreEqual(HudView.Avatar, bare.Cues.View);
            Assert.IsFalse(bare.Cues.guide);

            ProfileStore.Save(posture);
            string text = File.ReadAllText(Path.Combine(posture.Folder, ProfileStore.ProfileFile));
            StringAssert.Contains("\"hudView\": \"posture\"", text);
            var again = ProfileStore.Find("Posture Only");
            Assert.AreEqual(HudView.Posture, again.Cues.View);
            Assert.IsTrue(again.Cues.mirrorPanel && again.Cues.posturePanel, "the old panel switches no longer say anything");
            again.Cues.View = HudView.Avatar;
            ProfileStore.Save(again);
            Assert.AreEqual(HudView.Avatar, ProfileStore.Find("Posture Only").Cues.View, "a new choice wins");
        }

        [Test]
        public void ATrysRecordKeepsTheViewItWasMadeWith()
        {
            var record = new TryRecord { shown = new CueSettings { View = HudView.Posture } };
            var back = JsonUtility.FromJson<TryRecord>(JsonUtility.ToJson(record));
            Assert.AreEqual(HudView.Posture, back.shown.View);
            var old = JsonUtility.FromJson<TryRecord>("{\"step\":1,\"shown\":{\"headsUp\":true,\"mirrorPanel\":false,\"posturePanel\":true}}");
            Assert.AreEqual(HudView.Posture, old.shown.View, "an older session's try");
        }
    }

    // Tests the switches through the Learn flow and the try's record
    public class FlowCueTests
    {
        string root;
        GameObject go;
        TrainingFlowManager flow;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "xre_flowcues_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(root);
            TutorialStore.OverrideRoot = root;
            ProfileStore.OverrideRoot = Path.Combine(root, "Profiles");
            go = new GameObject("Flow");
            flow = go.AddComponent<TrainingFlowManager>();
            go.AddComponent<JointCorrections>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(go);
            Narrator.GuideOff = false;
            ProfileStore.OverrideRoot = null;
            TutorialStore.OverrideRoot = null;
            try { Directory.Delete(root, true); } catch (Exception) { }
        }

        [Test]
        public void TheVoiceGuideSwitchHoldsBackAutomaticSpeechDuringTheSession()
        {
            flow.StartLearn();
            Assert.IsFalse(Narrator.GuideOff);
            flow.SetCue(Cue.VoiceGuide, false);
            Assert.IsFalse(flow.Cues.voiceGuide);
            Assert.IsTrue(Narrator.GuideOff, "nothing said by itself during the trial");
            flow.BackToMenu();
            Assert.IsFalse(Narrator.GuideOff, "back in the menu the voice follows the home page's switch");
            flow.StartLearn();
            Assert.IsTrue(Narrator.GuideOff, "the next session starts as the last one ended");
            flow.SetCue(Cue.VoiceGuide, true);
            Assert.IsFalse(Narrator.GuideOff);
        }

        [Test]
        public void TheHomePagesHeadsUpChoicesAreKeptForTheTrainee()
        {
            var ana = ProfileStore.Create("Ana");
            flow.ChooseTrainee(ana);
            Assert.AreEqual(TrainingMode.None, flow.Mode, "in the menu");
            Assert.IsTrue(flow.Cues.headsUp, "on by default");
            Assert.AreEqual(HudView.Avatar, flow.HeadsUpView, "My avatar by default");
            flow.SetHeadsUpView(HudView.Posture);
            flow.SetHeadsUp(false);
            var kept = ProfileStore.Find("ana");
            Assert.AreEqual(HudView.Posture, kept.Cues.View, "kept at once, also in the menu");
            Assert.IsFalse(kept.Cues.headsUp);
            flow.SetHeadsUp(true);
            Assert.IsTrue(ProfileStore.Find("ana").Cues.headsUp);
            Assert.AreEqual(HudView.Posture, ProfileStore.Find("ana").Cues.View, "the view stays through off and on");

            var ben = ProfileStore.Create("Ben");
            flow.ChooseTrainee(ben);
            Assert.AreEqual(HudView.Avatar, flow.HeadsUpView, "each trainee has their own");
            flow.ChooseTrainee(ProfileStore.Find("Ana"));
            Assert.AreEqual(HudView.Posture, flow.HeadsUpView);
        }

        [Test]
        public void TheCorrectionsSpokenAndWhatWasShownGoInTheTrysRecord()
        {
            flow.StartLearn();
            flow.SetCue(Cue.Corrections, true);
            flow.StepCorrectionThreshold(2);
            Assert.AreEqual(30, flow.CorrectionThreshold);
            flow.Next();
            Assert.AreEqual(TrainingState.Practice, flow.State);
            var spoken = JointCorrections.Of(flow);
            Assert.IsNotNull(spoken);
            spoken.Note(new JointCorrection { Joint = CorrectionJoint.Elbow, Side = 0, Direction = -1, Deviation = -34.04f, Threshold = 30, Phrase = "Bend your left elbow more." }, 2.4f, flow.Step);
            spoken.Note(new JointCorrection { Joint = CorrectionJoint.Back, Side = -1, Direction = 1, Deviation = 31f, Threshold = 30, Phrase = "Keep your back straighter." }, 4.1f, flow.Step);
            flow.SetCue(Cue.Guide, false);
            flow.Next();
            Assert.AreEqual(TrainingState.Feedback, flow.State);
            var t = flow.LastTry;
            Assert.AreEqual(2, t.Corrections.Count);
            var r = t.Record.corrections;
            Assert.AreEqual(2, r.Count, "each spoken correction is in the try's record");
            Assert.AreEqual(2.4f, r[0].at, 1e-4f);
            Assert.AreEqual(0, r[0].step);
            Assert.AreEqual("elbow", r[0].joint);
            Assert.AreEqual("left", r[0].side);
            Assert.AreEqual("less bent", r[0].direction);
            Assert.AreEqual(-34f, r[0].degrees, 1e-4f);
            Assert.AreEqual(30, r[0].threshold);
            Assert.AreEqual("Bend your left elbow more.", r[0].phrase);
            Assert.AreEqual("", r[1].side);
            Assert.AreEqual("more bent", r[1].direction);
            Assert.IsTrue(t.Record.shown.corrections, "the try is marked as one with corrections on");
            Assert.AreEqual(30, t.Record.shown.correctionDegrees);
            Assert.IsTrue(t.Record.shown.guide, "the guide was shown when the try started (each frame of a running try notes it too)");
            Assert.AreEqual(HudView.Avatar, t.Record.shown.View, "the heads-up display's view is noted");
            Assert.AreEqual("2 corrections spoken: left elbow once, back once.", JointCorrectionRule.Summary(t.Corrections));
            Assert.IsEmpty(spoken.Spoken, "the next try starts with none");

            var back = JsonUtility.FromJson<TryRecord>(JsonUtility.ToJson(t.Record));
            Assert.AreEqual(2, back.corrections.Count);
            Assert.AreEqual("Keep your back straighter.", back.corrections[1].phrase);
            Assert.IsTrue(back.shown.corrections);
            Assert.AreEqual(30, back.shown.correctionDegrees);

            flow.TryStepAgain();
            flow.Next();
            flow.Next();
            Assert.IsEmpty(flow.LastTry.Corrections, "a try without corrections has none");
            Assert.AreEqual("", JointCorrectionRule.Summary(flow.LastTry.Corrections));
        }
    }
}
