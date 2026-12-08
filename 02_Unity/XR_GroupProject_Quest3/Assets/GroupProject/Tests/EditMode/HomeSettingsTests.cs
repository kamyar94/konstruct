using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Hand = XRE.GroupProject.WatchPanel.Hand;

namespace XRE.GroupProject.Tests
{
    // Tests which wand the watch panel opens on and when it stays or moves
    public class WandPanelHandTests
    {
        static Hand Panel(bool leftOnPanel, bool rightOnPanel, Hand lastPressed, bool leftTracked = true, bool rightTracked = true,
            Hand openOn = Hand.None, Hand pressedNow = Hand.None) =>
            WatchPanel.PanelHand(leftTracked, rightTracked, leftOnPanel, rightOnPanel, lastPressed, openOn, pressedNow);

        [Test]
        public void TheLeftWandByDefault()
        {
            Assert.AreEqual(Hand.Right, WatchPanel.Pointing(false, false, Hand.None), "before any press the right points");
            Assert.AreEqual(Hand.Left, Panel(false, false, Hand.None));
        }

        [Test]
        public void NeverOnTheWandThatPoints()
        {
            Assert.AreEqual(Hand.Left, Panel(false, true, Hand.None), "the right wand's ray on a panel");
            Assert.AreEqual(Hand.Right, Panel(true, false, Hand.None), "the left wand's ray on a panel");
            Assert.AreEqual(Hand.Left, Panel(false, false, Hand.Right), "the right wand pressed last");
            Assert.AreEqual(Hand.Right, Panel(false, false, Hand.Left), "the left wand pressed last");
            Assert.AreEqual(Hand.None, Panel(true, true, Hand.Right), "both rays on panels: neither");
            Assert.AreEqual(Hand.None, Panel(true, true, Hand.None));
        }

        [Test]
        public void ItFollowsTheWandsWhenTheirRolesSwap()
        {
            Assert.AreEqual(Hand.Left, WatchPanel.Pointing(true, false, Hand.Right), "the ray on a panel points, whatever pressed last");
            Assert.AreEqual(Hand.Right, Panel(true, false, Hand.Right), "the panel goes on the wand named right");
            Assert.AreEqual(Hand.Right, Panel(false, false, Hand.Left));
        }

        [Test]
        public void ItDoesNotOpenOnAWandThatIsNotTracked()
        {
            Assert.AreEqual(Hand.None, Panel(false, false, Hand.None, leftTracked: false), "never on the pointing wand instead");
            Assert.AreEqual(Hand.None, Panel(false, true, Hand.Right, leftTracked: false));
            Assert.AreEqual(Hand.None, Panel(false, false, Hand.Left, rightTracked: false));
            Assert.AreEqual(Hand.Left, Panel(false, false, Hand.None, rightTracked: false), "the pointing wand need not be tracked");
        }

        [Test]
        public void AnOpenPanelStaysUntilItsWandPressesOrIsLost()
        {
            Assert.AreEqual(Hand.Left, Panel(true, false, Hand.Right, openOn: Hand.Left), "its ray passing over a panel does not move it");
            Assert.AreEqual(Hand.Left, Panel(false, true, Hand.Right, openOn: Hand.Left, pressedNow: Hand.Right), "the other wand presses its switches");
            Assert.AreEqual(Hand.Right, Panel(true, false, Hand.Left, openOn: Hand.Left, pressedNow: Hand.Left), "its own wand pressed: it points now");
            Assert.AreEqual(Hand.None, Panel(false, false, Hand.Right, leftTracked: false, openOn: Hand.Left), "its wand lost");
        }
    }

    // Tests the Home buttons and Settings layout
    public class HomeButtonsTests
    {
        [Test]
        public void HomesButtonsAreWhereTheSpecPutsThem()
        {
            Assert.AreEqual(new Rect(888f, 32f, 64f, 64f), TrainerTablet.HomeGear, "the gear at the header's right");
            Assert.AreEqual(new Vector2(876f, 32f), TrainerTablet.HomeListeningTopRight, "the listening icon 12 left of the gear");
            Assert.AreEqual(876f - 64f - 12f, TrainerTablet.HomeBodyChipRight, 1e-3f, "the tracking chip 12 left of the icon");
            Assert.AreEqual(40f, TrainerTablet.HomeTitleSize);
            Assert.LessOrEqual(48f + TrainerTablet.HomeTitleWidth, TrainerTablet.HomeBodyChipRight - 280f, "the title clear of the widest chip");
            Assert.AreEqual(new Rect(48f, 200f, 444f, 160f), TrainerTablet.HomeTeach);
            Assert.AreEqual(new Rect(508f, 200f, 444f, 160f), TrainerTablet.HomeLearn);
            Assert.AreEqual(new Rect(48f, 380f, 444f, 72f), TrainerTablet.HomeSystemCheck);
            Assert.AreEqual(new Rect(508f, 380f, 444f, 72f), TrainerTablet.HomeResetFigures);
            Assert.AreEqual(new Rect(48f, 468f, 444f, 72f), TrainerTablet.HomeRecycleBin);
            Assert.AreEqual(new Rect(508f, 468f, 444f, 72f), TrainerTablet.HomeBackToSetup);
            Assert.AreEqual(668f, TrainerTablet.HomeStatus.y, "the status line");
            Assert.AreEqual(904f, TrainerTablet.HomeStatus.width);
            Assert.AreEqual(TrainerTablet.HomeTeach.yMax + 20f, TrainerTablet.HomeSystemCheck.y, 1e-3f);
        }

        [Test]
        public void RecentreIsTheFramesTabNotHomes()
        {
            Assert.AreEqual(498f, TrainerTablet.RecentreTabX);
            Assert.AreEqual(190f, TrainerTablet.RecentreTabWidth);
            Assert.AreEqual("Recentre", TrainerTablet.RecentreWord, "its voice word, and its button's name");
            Assert.Less(TrainerTablet.WandsTabX + TrainerTablet.WandsTabWidth, TrainerTablet.RecentreTabX, "after the wands' use");
            Assert.Less(TrainerTablet.RecentreTabX + TrainerTablet.RecentreTabWidth, TrainerTablet.DockTabX, "before Predict hands");
            Assert.IsTrue(VoiceWords.IsMarked(TrainerTablet.RecentreWord));
        }

        [Test]
        public void TheRecycleBinShowsItsCountAndDimsWhenEmpty()
        {
            Assert.AreEqual((false, ""), TrainerTablet.RecycleBinLook(0), "empty: dimmed, no count");
            Assert.AreEqual((true, "2"), TrainerTablet.RecycleBinLook(2));
            Assert.AreEqual((true, "12"), TrainerTablet.RecycleBinLook(12));
        }

        [Test]
        public void SystemChecksDotIsTheStatusColour()
        {
            Assert.AreEqual(UiKit.Safe, TrainerTablet.StatusDotColour(UiTone.Safe));
            Assert.AreEqual(UiKit.Caution, TrainerTablet.StatusDotColour(UiTone.Caution));
            Assert.AreEqual(UiKit.High, TrainerTablet.StatusDotColour(UiTone.High));
            Assert.AreEqual(UiKit.Resting, TrainerTablet.StatusDotColour(UiTone.Resting));
        }

        [Test]
        public void SettingsHasFourGroupsTheHudsFramed()
        {
            var all = TrainerTablet.SettingsControls();
            foreach (var r in all)
            {
                Assert.GreaterOrEqual(r.xMin, 48f, r.ToString());
                Assert.LessOrEqual(r.xMax, 952f, r.ToString());
                Assert.GreaterOrEqual(r.yMin, 96f + TrainerTablet.GroupLabelGap + TrainerTablet.GroupLabelHeight, r + ": under the header and its group's label");
                Assert.LessOrEqual(r.yMax, 760f, r.ToString());
            }
            for (int i = 0; i < all.Length; i++)
                for (int j = i + 1; j < all.Length; j++)
                    Assert.IsFalse(all[i].Overlaps(all[j]), $"{all[i]} and {all[j]}");
            foreach (var r in new[] { TrainerTablet.SettingsVoice, TrainerTablet.SettingsVoiceControl, TrainerTablet.SettingsHelp, TrainerTablet.SettingsLookSelect,
                         TrainerTablet.SettingsSystemCheck, TrainerTablet.SettingsResetFigures })
                Assert.AreEqual(new Vector2(444f, 64f), r.size, r.ToString());
            var hud = TrainerTablet.SettingsHud;
            foreach (var r in new[] { TrainerTablet.SettingsHudPicture, TrainerTablet.SettingsHeadsUp, TrainerTablet.SettingsShows, TrainerTablet.SettingsHeadsUpView })
            {
                Assert.IsTrue(hud.Contains(r.min) && hud.Contains(r.max), r + " in the heads-up display's frame");
                Assert.GreaterOrEqual(r.yMin, TrainerTablet.SettingsHeadsUp.yMin);
            }
            Assert.AreEqual(new Vector2(64f, 64f), TrainerTablet.SettingsHudPicture.size);
            Assert.AreEqual(684f, TrainerTablet.SettingsHeadsUpView.width);
            Assert.Greater(TrainerTablet.SettingsHeadsUpView.y, TrainerTablet.SettingsHeadsUp.y, "the choice under the switch");
            Assert.AreEqual(0.35f, TrainerTablet.HudFrameBorder.a, 1e-3f);
            Assert.AreEqual("In the corner of your view", TrainerTablet.HeadsUpWords);
        }

        [Test]
        public void TheTrackingChipSitsLeftOfThePillAndTheTitleKeepsClear()
        {
            Assert.AreEqual(800f, TrainerTablet.HomeChipRight(812f), 1e-3f, "12 left of the icon at rest");
            Assert.AreEqual(584f, TrainerTablet.HomeChipRight(596f), 1e-3f, "12 left of the pill while it lists the words");
            Assert.AreEqual(876f, TrainerTablet.HomeChipRight(TrainerTablet.HomeGear.x), 1e-3f, "12 left of the gear while the icon is hidden");
            Assert.AreEqual(TrainerTablet.HomeTitleWidth, TrainerTablet.HomeTitleRoom(800f - 270f), 1e-3f, "as built while there is room");
            Assert.AreEqual(314f - 24f - 48f, TrainerTablet.HomeTitleRoom(314f), 1e-3f, "24 short of the chip");
            Assert.AreEqual(0f, TrainerTablet.HomeTitleRoom(40f));
        }

        [Test]
        public void WithTheHudOffTheChosenViewDims()
        {
            Assert.AreEqual(UiVariant.Chosen, TrainerTablet.HeadsUpViewLook(true, true));
            Assert.AreEqual(UiVariant.ChosenOff, TrainerTablet.HeadsUpViewLook(true, false));
            Assert.AreEqual(UiVariant.Segment, TrainerTablet.HeadsUpViewLook(false, true));
            Assert.AreEqual(UiVariant.Segment, TrainerTablet.HeadsUpViewLook(false, false));
            var off = UiSkin.LookOf(UiVariant.ChosenOff, false, false, true, UiKit.Surface);
            Assert.AreEqual(UiKit.Surface3, off.Fill, "surface-3");
            Assert.AreEqual(UiKit.Muted, off.Label, "muted words");
            Assert.AreEqual(0f, off.BorderWidth, "no accent border");
            Assert.AreEqual(1f, off.Alpha, "not see-through, so no border shows through it");
            var on = UiSkin.LookOf(UiVariant.Chosen, false, false, false, UiKit.Surface);
            float Luma(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
            Assert.Less(Luma(off.Fill), Luma(on.Fill), "never brighter than when on");
            Assert.Less(Luma(off.Label), Luma(on.Label));
        }

        [Test]
        public void TheTrainersNameIsOneString()
        {
            Assert.AreEqual("Lift Trainer", UiCopy.TrainerName, "until a name is picked");
            Assert.AreEqual(UiCopy.TrainerName, TutorialStore.BuiltIn().author, "the built-in task's author");
        }
    }
}
