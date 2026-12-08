using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // What the heads-up display shows
    public class HudContentTests
    {
        static HudMoment At(TrainingMode mode, TrainingState state, bool youReplays = false, bool demonstrator = false,
            bool preview = false, bool recording = false, bool watching = false) =>
            new HudMoment
            {
                Mode = mode, State = state, YouReplays = youReplays, DemonstratorPlays = demonstrator, GuidePreviews = preview,
                Recording = recording, Watching = watching,
            };

        static void Expect(HudMoment m, HudFigure figure, bool overlaid, string caption, string what)
        {
            Assert.IsTrue(HudContent.Shows(true, false, HudView.Avatar, m), what + ": it shows");
            Assert.AreEqual(figure, HudContent.Figure(m), what);
            Assert.AreEqual(overlaid, HudContent.GuideOverlaid(m), what + ": the guide over the figure");
            Assert.AreEqual(caption, HudContent.Caption(HudView.Avatar, figure, overlaid, m), what + ": its line");
        }

        [Test]
        public void ItIsOnWithMyAvatarByDefault()
        {
            var s = new CueSettings();
            Assert.IsTrue(s.headsUp, "on by default");
            Assert.AreEqual(HudView.Avatar, s.View, "My avatar by default");
            Assert.AreEqual(HudView.Avatar, CueSwitches.View(s));
            Assert.AreEqual(HudView.Avatar, CueSwitches.View(null), "without a trainee too");
            CollectionAssert.AreEqual(new[] { "My avatar", "Posture" }, HudContent.ViewLabels, "the home page's choice, the default first");
            Assert.AreEqual("Heads-up display", CueSwitches.Label(Cue.HeadsUp));
        }

        [Test]
        public void DuringATryMyAvatarShowsYouWithTheGuideOverYou()
        {
            Expect(At(TrainingMode.Learn, TrainingState.Practice), HudFigure.You, true, "You and the guide", "a try");
            Expect(At(TrainingMode.Learn, TrainingState.Retry), HudFigure.You, true, "You and the guide", "the next trial's page");
            var trial = At(TrainingMode.Learn, TrainingState.Practice);
            Assert.AreEqual("You", HudContent.Caption(HudView.Avatar, HudFigure.You, false, trial), "with the guide switched off");
            Expect(At(TrainingMode.Learn, TrainingState.Practice, youReplays: true), HudFigure.You, true, "You and the guide",
                "a recording standing in for the trainee during a try");
        }

        [Test]
        public void DuringPlaybackOnlyTheFigureThatPlaysTheRecordingShows()
        {
            Expect(At(TrainingMode.Learn, TrainingState.Demonstration, demonstrator: true), HudFigure.Demonstrator, false, "The correct way",
                "a first try's step start: the correct way on the demonstrator");
            Expect(At(TrainingMode.Learn, TrainingState.Demonstration, youReplays: true, demonstrator: true), HudFigure.You, false, "Your try",
                "a later step start: the last try on You beside the correct way");
            Expect(At(TrainingMode.Learn, TrainingState.Feedback, youReplays: true, demonstrator: true), HudFigure.You, false, "Your try",
                "a step's end: the try just made");
            Expect(At(TrainingMode.Learn, TrainingState.Feedback, demonstrator: true), HudFigure.Demonstrator, false, "The correct way",
                "a step's end with nothing of the body recorded");
            Expect(At(TrainingMode.Learn, TrainingState.Demonstration, demonstrator: true, preview: true), HudFigure.Guide, false, "The whole task",
                "Watch the task at a step's start");
            Expect(At(TrainingMode.Learn, TrainingState.Retry, preview: true), HudFigure.Guide, false, "The whole task",
                "Watch the task before the next trial: the guide alone, not over You");
            Expect(At(TrainingMode.Teach, TrainingState.Demonstration, demonstrator: true), HudFigure.Demonstrator, false, "Recorded step",
                "Teach: a step played back on the demonstrator");
            Expect(At(TrainingMode.None, TrainingState.Menu, youReplays: true, demonstrator: true, watching: true), HudFigure.You, false, "Your try",
                "a saved session from the history");
        }

        [Test]
        public void TheTeacherSeesThemselvesWhileRecording()
        {
            Expect(At(TrainingMode.Teach, TrainingState.Demonstration), HudFigure.You, false, "You", "Teach");
            Expect(At(TrainingMode.Teach, TrainingState.Demonstration, recording: true, demonstrator: true), HudFigure.You, false, "You",
                "recording, even with the demonstrator still shown");
            Expect(At(TrainingMode.Learn, TrainingState.Demonstration), HudFigure.You, false, "You", "a step's start with nothing playing");
        }

        [Test]
        public void ItShowsInTrainingWithTheSwitchOnAndNeverOnTheDesktop()
        {
            var trial = At(TrainingMode.Learn, TrainingState.Practice);
            foreach (var view in new[] { HudView.Avatar, HudView.Posture })
            {
                Assert.IsTrue(HudContent.Shows(true, false, view, trial), view.ToString());
                Assert.IsFalse(HudContent.Shows(false, false, view, trial), view + ": switched off");
                Assert.IsFalse(HudContent.Shows(true, true, view, trial), view + ": never in the desktop scene");
                Assert.IsFalse(HudContent.Shows(true, false, view, At(TrainingMode.None, TrainingState.Menu)), view + ": not in the menu");
                Assert.IsTrue(HudContent.Shows(true, false, view, At(TrainingMode.None, TrainingState.Menu, youReplays: true, watching: true)),
                    view + ": a saved session playing in the menu");
                foreach (TrainingState state in System.Enum.GetValues(typeof(TrainingState)))
                {
                    if (state == TrainingState.Menu) continue;
                    Assert.IsTrue(HudContent.Shows(true, false, view, At(TrainingMode.Learn, state)), $"{view}: Learn, {state}");
                }
                Assert.IsTrue(HudContent.Shows(true, false, view, At(TrainingMode.Teach, TrainingState.Demonstration)), view + ": Teach");
            }
            Assert.AreEqual(HudFigure.None, HudContent.Figure(At(TrainingMode.None, TrainingState.Menu)));
        }

        [Test]
        public void ThePostureViewShowsTheCopyWithItsOwnTitle()
        {
            var trial = At(TrainingMode.Learn, TrainingState.Practice);
            Assert.AreEqual("", HudContent.Caption(HudView.Posture, HudFigure.None, false, trial), "the copy has the display's own title");
            Assert.AreEqual("", HudContent.Caption(HudView.Posture, HudFigure.You, true, trial));
            Assert.AreEqual("Recording", HudContent.RecordingWord);
            Assert.AreEqual(1600f / 1000f, HudMath.PostureAspect, 1e-5f, "the whole display, at its own shape");
        }

        [Test]
        public void TheViewIsKeptAsAWord()
        {
            Assert.AreEqual("avatar", HudContent.WordOf(HudView.Avatar));
            Assert.AreEqual("posture", HudContent.WordOf(HudView.Posture));
            Assert.AreEqual(HudView.Posture, HudContent.ViewOf("posture"));
            Assert.AreEqual(HudView.Posture, HudContent.ViewOf(" Posture "));
            Assert.AreEqual(HudView.Avatar, HudContent.ViewOf("avatar"));
            Assert.AreEqual(HudView.Avatar, HudContent.ViewOf(""));
            Assert.AreEqual(HudView.Avatar, HudContent.ViewOf(null));
            Assert.AreEqual(HudView.Avatar, HudContent.ViewOf("mirror"), "an unknown word is My avatar");
            var s = new CueSettings { View = HudView.Posture };
            Assert.AreEqual("posture", s.hudView);
            Assert.IsFalse(s.Same(new CueSettings()), "the view counts");
            Assert.IsTrue(s.Same(s.Copy()));
            Assert.AreEqual(HudView.Posture, s.Copy().View);
            var json = JsonUtility.ToJson(new CueSettings());
            StringAssert.Contains("\"hudView\":\"avatar\"", json, "a new profile is written with My avatar");
            Assert.AreEqual(HudView.Posture, JsonUtility.FromJson<CueSettings>(JsonUtility.ToJson(s)).View);
        }

        [Test]
        public void AnOlderProfilesTwoPanelsGiveTheView()
        {
            Assert.AreEqual(HudView.Avatar, HudContent.ViewFromPanels(true, true));
            Assert.AreEqual(HudView.Avatar, HudContent.ViewFromPanels(true, false));
            Assert.AreEqual(HudView.Posture, HudContent.ViewFromPanels(false, true));
            Assert.AreEqual(HudView.Avatar, HudContent.ViewFromPanels(false, false));
            Assert.IsTrue(HudContent.OffFromPanels(false, false));
            Assert.IsFalse(HudContent.OffFromPanels(true, false));
            Assert.IsFalse(HudContent.OffFromPanels(false, true));
            var posture = JsonUtility.FromJson<CueSettings>("{\"headsUp\":true,\"mirrorPanel\":false,\"posturePanel\":true}");
            Assert.AreEqual(HudView.Posture, posture.View);
            Assert.IsTrue(posture.headsUp);
            Assert.AreEqual("posture", posture.hudView);
            var neither = JsonUtility.FromJson<CueSettings>("{\"headsUp\":true,\"mirrorPanel\":false,\"posturePanel\":false}");
            Assert.IsFalse(neither.headsUp, "the earlier display showed nothing");
            Assert.AreEqual(HudView.Avatar, neither.View);
            var chosen = JsonUtility.FromJson<CueSettings>("{\"hudView\":\"posture\",\"mirrorPanel\":false,\"posturePanel\":false}");
            Assert.AreEqual(HudView.Posture, chosen.View, "a chosen view wins over the old panels");
            Assert.IsTrue(chosen.headsUp);
            var plain = JsonUtility.FromJson<CueSettings>("{\"voiceGuide\":false}");
            Assert.IsTrue(plain.headsUp);
            Assert.AreEqual(HudView.Avatar, plain.View);
        }
    }

    // The tablet's home page
    public class HomePageTests
    {
        [Test]
        public void TheHomePagesControlsDoNotOverlap()
        {
            foreach (bool hosted in new[] { true, false })
            {
                var all = TrainerTablet.HomeControls(hosted);
                string at = hosted ? "with the main menu" : "without it";
                foreach (var r in all)
                {
                    Assert.GreaterOrEqual(r.height, UiKit.MinTarget, $"{at}: {r} is a large enough target");
                    Assert.GreaterOrEqual(r.xMin, 48f, at);
                    Assert.LessOrEqual(r.xMax, 952f, at);
                    Assert.GreaterOrEqual(r.yMin, r == TrainerTablet.HomeGear ? 32f : 96f + 16f, at + ": under the header");
                    Assert.LessOrEqual(r.yMax, 760f, at + ": on the page");
                }
                for (int i = 0; i < all.Length; i++)
                    for (int j = i + 1; j < all.Length; j++)
                        Assert.IsFalse(all[i].Overlaps(all[j]), $"{at}: {all[i]} and {all[j]}");
            }
            Assert.IsTrue(TrainerTablet.HomeControls(true).Contains(TrainerTablet.HomeBackToSetup), "Back to setup with the main menu");
            Assert.IsFalse(TrainerTablet.HomeControls(false).Contains(TrainerTablet.HomeBackToSetup));
        }
    }
}
