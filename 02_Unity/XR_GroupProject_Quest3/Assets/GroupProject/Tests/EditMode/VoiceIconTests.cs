using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject.Tests
{
    // Tests the listening icon states and the page-words pill while listening
    public class VoiceIconTests
    {
        [Test]
        public void TheIconsStateFollowsVoiceControlTheRecogniserThePauseAndTheMicrophone()
        {
            Assert.AreEqual(ListenLook.Hidden, VoiceUi.LookOf(false, true, false, false), "voice control off: hidden");
            Assert.AreEqual(ListenLook.Hidden, VoiceUi.LookOf(false, false, true, true), "off: hidden, whatever else");
            Assert.AreEqual(ListenLook.Listening, VoiceUi.LookOf(true, true, false, false));
            Assert.AreEqual(ListenLook.Ready, VoiceUi.LookOf(true, true, true, false), "paused from the icon: Ready");
            Assert.AreEqual(ListenLook.Offline, VoiceUi.LookOf(true, false, false, false), "no microphone or no speech recognition");
            Assert.AreEqual(ListenLook.Offline, VoiceUi.LookOf(true, false, true, false), "also while paused");
            Assert.AreEqual(ListenLook.Offline, VoiceUi.LookOf(true, true, false, true), "a microphone that sends no sound");
            Assert.AreEqual(ListenLook.Offline, VoiceUi.LookOf(true, true, true, true));
        }

        [Test]
        public void EachStateHasItsColourAndTooltip()
        {
            Assert.AreEqual(UiKit.Hex("#4FD6FF"), VoiceUi.ColourOf(ListenLook.Ready), "accent");
            Assert.AreEqual(UiKit.Hex("#3FCF8E"), VoiceUi.ColourOf(ListenLook.Listening), "safe");
            Assert.AreEqual(UiKit.Hex("#FF6B6B"), VoiceUi.ColourOf(ListenLook.Offline), "high");
            Assert.AreEqual("Ready: press to listen", VoiceUi.TipOf(ListenLook.Ready));
            Assert.AreEqual("Listening: press to stop", VoiceUi.TipOf(ListenLook.Listening));
            Assert.AreEqual("Offline: press to try again", VoiceUi.TipOf(ListenLook.Offline));
            Assert.AreEqual(Color.Lerp(UiKit.Surface, UiKit.Accent, 0.14f), VoiceUi.FillOf(ListenLook.Ready));
            Assert.AreEqual(Color.Lerp(UiKit.Surface, UiKit.Safe, 0.16f), VoiceUi.FillOf(ListenLook.Listening));
            Assert.AreEqual(Color.Lerp(UiKit.Surface, UiKit.High, 0.14f), VoiceUi.FillOf(ListenLook.Offline));
            Assert.AreEqual(Color.Lerp(UiKit.Surface, UiKit.Safe, 0.10f), VoiceUi.WordsFill);
        }

        [Test]
        public void ListeningAtFirstAndWantedOnlyWhenOnNotPausedAndNotTyping()
        {
            Assert.IsTrue(VoiceCommands.WantedOf(true, false, false));
            Assert.IsFalse(VoiceCommands.WantedOf(true, true, false), "paused from the icon, voice control still on");
            Assert.IsFalse(VoiceCommands.WantedOf(false, false, false), "voice control off");
            Assert.IsFalse(VoiceCommands.WantedOf(true, false, true), "while typing");
            var go = new GameObject("Voice Commands");
            try
            {
                Assert.IsFalse(go.AddComponent<VoiceCommands>().Paused, "listening at first: a spoken Start works without a press");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TheIconSitsLeftOfBackAndTheTitleKeepsClearOfIt()
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var page = UiKit.Rect(canvas.transform, "Page", Vector2.zero, new Vector2(1000f, 760f));
                var chip = VoiceUi.Chip(page, new Vector2(808f - VoiceUi.IconGap, 32f));
                var r = chip.Rect;
                Assert.AreEqual(new Vector2(732f, -32f), r.anchoredPosition, "64 round, 12 left of Back (at 808), at the header's top");
                Assert.AreEqual(new Vector2(64f, 64f), r.sizeDelta);
                Assert.AreEqual(732f, chip.Left);
                Assert.AreEqual(ListenLook.Ready, chip.Look);
                Assert.AreEqual("", chip.WordsShown, "Ready: the icon alone");
                Assert.IsFalse(VoiceWords.IsMarked(chip.Icon.name), "the icon is not a word button");
                chip.TopRight = new Vector2(952f, 32f);
                Assert.AreEqual(952f - 64f, chip.Left, "other pages move it through TopRight");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        [Test]
        public void ThePillListsThePagesWordsInTheOrderOfItsButtons()
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var page = UiKit.Rect(canvas.transform, "Step Page", Vector2.zero, new Vector2(1000f, 760f));
                var other = UiKit.Rect(canvas.transform, "Home Page", Vector2.zero, new Vector2(1000f, 760f));
                UiKit.Button(page, "Corner", "Back", new Vector2(808f, 32f), new Vector2(144f, 64f), UiVariant.Quiet, null);
                SpeakerButton.Build(page, "Read", new Vector2(888f, 204f), () => "Lift the box");
                var rec = UiKit.Button(page, "Start", "Start", new Vector2(48f, 324f), new Vector2(168f, 168f), UiVariant.Secondary, null);
                var play = UiKit.Button(page, "Play", "Play", new Vector2(48f, 532f), new Vector2(444f, 72f), UiVariant.Secondary, null);
                UiKit.Button(page, "Objects", "Objects", new Vector2(508f, 532f), new Vector2(444f, 72f), UiVariant.Secondary, null);
                UiKit.Button(page, "Delete", "Delete step", new Vector2(48f, 632f), new Vector2(290f, 88f), UiVariant.QuietDanger, null);
                UiKit.Button(page, "Done", "Done", new Vector2(355f, 632f), new Vector2(597f, 88f), UiVariant.Primary, null);
                UiKit.Button(other, "Teach", "Teach", new Vector2(48f, 200f), new Vector2(444f, 160f), UiVariant.Secondary, null);
                VoiceWords.MarkTablet(canvas.transform);

                var words = VoiceWords.PageWords(page, null);
                CollectionAssert.AreEqual(new[] { "Start", "Play", "Done", "Back" }, words,
                    "the page's word buttons, top to bottom and left to right, Back last; not Objects, Delete step, the speaker or another page's");
                Assert.AreEqual("Say Start · Play · Done · Back", VoiceUi.WordsLine(words));
                Assert.AreEqual("", VoiceUi.WordsLine(new List<string>()), "no words, no pill");

                play.interactable = false;
                CollectionAssert.AreEqual(new[] { "Start", "Done", "Back" }, VoiceWords.PageWords(page, null), "only the buttons that can be pressed now");
                play.interactable = true;

                UiKit.SetLabel(rec, "Stop");
                CollectionAssert.AreEqual(new[] { "Stop" }, VoiceWords.PageWords(page, VoiceWords.Listening(true)), "during a recording: Stop alone");
                CollectionAssert.AreEqual(new[] { "Stop", "Play", "Done", "Back" }, VoiceWords.PageWords(page, null), "each exactly as its button reads now");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        [Test]
        public void DuringATryTheWordsAreResetAndStop()
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var page = UiKit.Rect(canvas.transform, "Practice Page", Vector2.zero, new Vector2(1000f, 760f));
                UiKit.Button(page, "Corner", "Home", new Vector2(808f, 32f), new Vector2(144f, 64f), UiVariant.Quiet, null);
                UiKit.Button(page, "Reset", "Reset", new Vector2(48f, 652f), new Vector2(288f, 84f), UiVariant.Secondary, null);
                UiKit.Button(page, "Finish", "Stop", new Vector2(352f, 652f), new Vector2(600f, 84f), UiVariant.Primary, null);
                VoiceWords.MarkTablet(canvas.transform);
                CollectionAssert.Contains(VoiceWords.Listening(true), VoiceWords.ResetWord, "Reset is heard during a try");
                CollectionAssert.AreEqual(new[] { "Reset", "Stop" }, VoiceWords.PageWords(page, VoiceWords.Listening(true)), "not Home during a try");
                CollectionAssert.AreEqual(new[] { "Reset", "Stop", "Home" }, VoiceWords.PageWords(page, VoiceWords.Listening(false)));
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        [Test]
        public void TheMarkedWordsAreShownAndTheWatchWordsGone()
        {
            foreach (var w in new[] { "Reset", "Tasks", "Home", "Again", "Finish", "Next" }) Assert.IsTrue(VoiceWords.IsMarked(w), w);
            foreach (var w in new[] { "Teach", "Learn", "Recentre", "Add Step", "Save", "Corner", "Start", "Stop", "Play", "Done", "Try Again" })
                Assert.IsTrue(VoiceWords.IsMarked(w), w + " kept");
            Assert.IsFalse(VoiceWords.IsMarked("Watch Again"));
            Assert.IsFalse(VoiceWords.IsMarked("Watch Task"));
            string[][] pages = { new[] { "Reset", "Stop" }, new[] { "Again", "Finish", "Home" }, new[] { "Again", "Next", "Home" }, new[] { "Tasks", "Home" } };
            foreach (var words in pages)
                for (int i = 0; i < words.Length; i++)
                    for (int j = i + 1; j < words.Length; j++) Assert.IsFalse(VoiceWords.Alike(words[i], words[j]), words[i] + " and " + words[j]);
        }

        [Test]
        public void NoButtonCarriesAMicrophone()
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var b = UiKit.Button(canvas.transform, "Start", "Start", Vector2.zero, new Vector2(300f, 72f), UiVariant.Primary, null);
                int parts = b.GetComponentsInChildren<Transform>(true).Length;
                VoiceWords.Add(b);
                Assert.IsNull(b.transform.Find("Voice Mark"), "no mark");
                Assert.AreEqual(parts, b.GetComponentsInChildren<Transform>(true).Length, "nothing added to the button");
                Assert.AreEqual("Start", VoiceWords.WordNow(b), "it still answers to its word");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        [Test]
        public void ThePillsWidthFollowsItsWordsAndTheTitleStepsDown()
        {
            Assert.AreEqual(24f + 40f + 10f + 300f + 12f + 64f, VoiceUi.PillWidth(40f, 300f));
            Assert.AreEqual(660f, VoiceUi.TitleRoom(744f, 732f, 48f), "the Teach step's title ends 24 before the icon");
            Assert.AreEqual(300f, VoiceUi.TitleRoom(300f, 732f, 48f));
            Assert.AreEqual(269f, VoiceUi.TitleRoom(660f, 341f, 48f), "with the pill");
            Assert.AreEqual(0f, VoiceUi.TitleRoom(660f, 40f, 48f));
            Assert.AreEqual(44f, VoiceUi.TitleSizeFor(44f, 230f, 269f), "fits: as built");
            Assert.AreEqual(40f, VoiceUi.TitleSizeFor(44f, 300f, 269f), "the words don't leave room: 44 steps down to 40");
            Assert.AreEqual(40f, VoiceUi.TitleSizeFor(40f, 300f, 269f), "never below 40, never up");
        }

        [Test]
        public void EveryPageWithBackOrHomeListsItAndSayingItPressesIt()
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var area = UiKit.Rect(canvas.transform, "Area", Vector2.zero, new Vector2(1000f, 760f));
                VoiceWords.MarkTablet(area);
                var pressed = new List<string>();
                RectTransform Page(Transform parent, string name, string corner)
                {
                    var page = UiKit.Rect(parent, name, Vector2.zero, new Vector2(1000f, 760f));
                    UiKit.Fill(page);
                    UiKit.Button(page, "Corner", corner, new Vector2(808f, 32f), new Vector2(144f, 64f), UiVariant.Quiet, () => pressed.Add(name));
                    VoiceUi.Chip(page, new Vector2(808f - VoiceUi.IconGap, 32f));
                    return page;
                }
                var trainees = Page(area, "Trainees Page", "Back");
                UiKit.Button(trainees, "Trainee 0", "Alex", new Vector2(48f, 124f), new Vector2(904f, 88f), UiVariant.Row, null);
                var catcher = UiKit.Rect(trainees, "Elsewhere", Vector2.zero, new Vector2(1000f, 760f));
                UiKit.Fill(catcher);
                catcher.gameObject.AddComponent<Image>().color = Color.clear;
                var tasks = Page(area, "Tasks Page", "Back");
                var practice = Page(area, "Practice Page", "Home");
                var step = Page(area, "TeachStep Page", "Back");
                var objectPages = UiKit.Rect(area, "Object Pages", Vector2.zero, new Vector2(1000f, 760f));
                UiKit.Fill(objectPages);
                var list = Page(objectPages, "List Objects Page", "Back");
                var library = Page(objectPages, "Library Objects Page", "Back");
                VoiceWords.AddOverlay(objectPages);
                var all = new[] { trainees, tasks, practice, step, list, library };

                void Only(params RectTransform[] shown)
                {
                    objectPages.gameObject.SetActive(System.Array.IndexOf(shown, list) >= 0 || System.Array.IndexOf(shown, library) >= 0);
                    foreach (var p in all) p.gameObject.SetActive(System.Array.IndexOf(shown, p) >= 0);
                }

                foreach (var p in new[] { trainees, tasks, practice, step })
                {
                    Only(p);
                    string word = p == practice ? "Home" : "Back";
                    CollectionAssert.AreEqual(new[] { word }, VoiceWords.PageWords(p, null), p.name + " lists its " + word);
                    pressed.Clear();
                    Assert.IsTrue(VoiceWords.Heard(word.ToLowerInvariant()), p.name + ": " + word + " is heard");
                    CollectionAssert.AreEqual(new[] { p.name }, pressed, p.name + ": its own " + word + " is pressed");
                }

                foreach (var p in new[] { list, library })
                {
                    Only(step, p);
                    CollectionAssert.AreEqual(new[] { "Back" }, VoiceWords.PageWords(p, null), p.name + " lists Back");
                    CollectionAssert.IsEmpty(VoiceWords.PageWords(step, null), "the Teach step under the object pages lists nothing");
                    pressed.Clear();
                    Assert.IsTrue(VoiceWords.Heard("back"));
                    CollectionAssert.AreEqual(new[] { p.name }, pressed, p.name + "'s Back, not the step's under it");
                }
                Only(step);
                pressed.Clear();
                Assert.IsTrue(VoiceWords.Heard("back"));
                CollectionAssert.AreEqual(new[] { step.name }, pressed, "the object pages closed: the step's Back again");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }
    }
}
