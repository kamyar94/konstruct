using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using XRE.GroupProject.Anatomy;

namespace XRE.GroupProject.Tests
{
    // The heads-up display in its corner
    public class HudSectionSevenTests
    {
        static readonly string[] AllCaptions =
        {
            HudContent.YouAndGuideCaption, HudContent.YouCaption, HudContent.YourTryCaption, HudContent.CorrectWayCaption,
            HudContent.RecordedStepCaption, HudContent.WholeTaskCaption, HudContent.PostureTitle,
        };

        static readonly JointId[] First = { JointId.KneeR, JointId.KneeL, JointId.Back, JointId.UpperArmR, JointId.Neck };
        static readonly JointId[] TopTwoSwapped = { JointId.KneeL, JointId.KneeR, JointId.Back, JointId.UpperArmR, JointId.Neck };
        static readonly JointId[] Reversed = { JointId.Neck, JointId.UpperArmR, JointId.Back, JointId.KneeL, JointId.KneeR };
        static readonly JointId[] OneJoinsOnTop = { JointId.WristL, JointId.Neck, JointId.UpperArmR, JointId.Back, JointId.KneeL };
        static readonly JointId[] SeveralChange = { JointId.Back, JointId.WristL, JointId.AnkleR, JointId.Neck, JointId.ElbowR };

        const double Frame = 1.0 / 90.0;

        // captions

        [Test]
        public void TheThreeCaptionsFitWholeAtFourteenBoldInTheCaptionWidth()
        {
            Assert.AreEqual(14f, HudCaptions.Size);
            Assert.AreEqual(272f, HudCaptions.Width);
            foreach (var c in new[] { HudContent.YouAndGuideCaption, HudContent.YouCaption, HudContent.YourTryCaption })
            {
                Assert.LessOrEqual(HudCaptions.BoldWidth(c, HudCaptions.Size), HudCaptions.Width, c + ": within 272 at 14 bold");
                Assert.AreEqual(c, HudCaptions.Fit(c, HudCaptions.Width, out float size), c + ": whole");
                Assert.AreEqual(HudCaptions.Size, size, c + ": at 14");
            }
            Assert.AreEqual(HudCaptions.Size, Fit(HudContent.YouAndGuideCaption, 1000f, out _));
        }

        static float Fit(string caption, float room, out string shown)
        {
            shown = HudCaptions.Fit(caption, room, out float size);
            return size;
        }

        [Test]
        public void YouAndTheGuideTakesTwoLinesInTheAvatarPictureAtFourteenBold()
        {
            Assert.IsTrue(HudCaptions.TwoHalves(HudContent.YouAndGuideCaption));
            Assert.IsFalse(HudCaptions.TwoHalves(HudContent.YourTryCaption), "one part");
            Assert.AreEqual("You and\nthe guide", HudCaptions.TwoLines(HudContent.YouAndGuideCaption), "\"You and\" over \"the guide\"");
            Assert.AreEqual(HudContent.YourTryCaption, HudCaptions.TwoLines(HudContent.YourTryCaption), "one part stays on one line");
            Assert.AreEqual(2, HudCaptions.LineCount("You and\nthe guide"));
            Assert.AreEqual(1, HudCaptions.LineCount(HudContent.YouCaption));
            Assert.AreEqual(0, HudCaptions.LineCount(""));

            float room = HeadsUpDisplay.CaptionRoom(HudView.Avatar);
            Assert.AreEqual(125f, HudMath.AvatarWidth / HeadsUpDisplay.Unit, 1e-3f);
            Assert.Greater(HudCaptions.BoldWidth(HudContent.YouAndGuideCaption, HudCaptions.Size), room, "too long for one line there");
            string shown = HudCaptions.Fit(HudContent.YouAndGuideCaption, room, out float size);
            Assert.AreEqual("You and\nthe guide", shown, "two lines, not \"You\"");
            Assert.AreEqual(HudCaptions.Size, size, "both lines fit at 14 bold");
            Assert.LessOrEqual(HudCaptions.WidestLine(shown, size), room);

            Assert.AreEqual(HudContent.YouCaption, HudCaptions.Fit(HudContent.YouCaption, room, out size));
            Assert.AreEqual(HudCaptions.Size, size);
            Assert.AreEqual(HudContent.YourTryCaption, HudCaptions.Fit(HudContent.YourTryCaption, room, out size));
            Assert.AreEqual(HudCaptions.Size, size);
            Assert.AreEqual(HudContent.PostureTitle, HudCaptions.Fit(HudContent.PostureTitle, HeadsUpDisplay.CaptionRoom(HudView.Posture), out _));

            float atFourteen = HudCaptions.WidestLine("You and\nthe guide", HudCaptions.Size);
            shown = HudCaptions.Fit(HudContent.YouAndGuideCaption, atFourteen - 1f, out size);
            Assert.AreEqual("You and\nthe guide", shown);
            Assert.Less(size, HudCaptions.Size, "a step smaller");
            Assert.LessOrEqual(HudCaptions.WidestLine(shown, size), atFourteen - 1f);
        }

        [Test]
        public void TwoLinesFitTheBandAndThePicture()
        {
            float two = HeadsUpDisplay.BandHeightFor(2, HudCaptions.Size);
            Assert.AreEqual(HeadsUpDisplay.BandHeight, HeadsUpDisplay.BandHeightFor(1, HudCaptions.Size), 1e-4f, "one line keeps its height");
            Assert.LessOrEqual(2f * HudCaptions.Size * UiKit.LineHeight, two, "two lines at 14 inside the pill");
            Assert.LessOrEqual(HeadsUpDisplay.InsetUnits + HeadsUpDisplay.BandInset + two, HeadsUpDisplay.HeightUnits / 2f, "in the top half of the picture");
            float room = HeadsUpDisplay.CaptionRoom(HudView.Avatar);
            Assert.LessOrEqual(HeadsUpDisplay.InsetUnits + HeadsUpDisplay.BandInset + 2f * HeadsUpDisplay.BandPad + room,
                HudMath.AvatarWidth / HeadsUpDisplay.Unit - HeadsUpDisplay.InsetUnits - HeadsUpDisplay.BandInset + 1e-3f, "and inside its width");
        }

        [Test]
        public void AShownCaptionIsNeverWiderThanItsRoomNorCut()
        {
            foreach (var c in AllCaptions)
                for (float room = 0f; room <= 300f; room += 0.5f)
                {
                    string shown = HudCaptions.Fit(c, room, out float size);
                    string what = $"\"{c}\" in {room}";
                    Assert.IsFalse(shown.Contains("…") || shown.Contains("..."), what + ": no ellipsis");
                    Assert.IsTrue(shown == "" || shown == c || shown == HudCaptions.TwoLines(c), what + ": whole, on two lines or nothing, not \"" + shown + "\"");
                    Assert.LessOrEqual(HudCaptions.WidestLine(shown, size), Mathf.Min(room, HudCaptions.Width) + 1e-3f, what + ": within its room");
                    Assert.LessOrEqual(size, HudCaptions.Size, what);
                    if (HudCaptions.TwoHalves(c))
                    {
                        Assert.AreNotEqual(HudCaptions.FirstHalf(c), shown, what);
                        if (room > 0f) Assert.IsNotEmpty(shown, what + ": never left out");
                        Assert.Greater(size, 0f, what);
                    }
                    else Assert.That(size, Is.InRange(HudCaptions.MinSize, HudCaptions.Size), what);
                }
        }

        [Test]
        public void TheRecordingMarkKeepsItsPlaceAtTheTop()
        {
            float mark = HeadsUpDisplay.RecordingWidth(HudCaptions.BoldWidth(HudContent.RecordingWord, HudCaptions.Size));
            foreach (var view in new[] { HudView.Avatar, HudView.Posture })
            {
                float room = HeadsUpDisplay.CaptionRoom(view);
                Assert.LessOrEqual(mark, room, view + ": the dot and \"Recording\" always fit");
                foreach (var c in AllCaptions)
                {
                    string shown = HudCaptions.Fit(c, room - mark - HeadsUpDisplay.BandGap, out float size);
                    float used = mark + (shown.Length > 0 ? HeadsUpDisplay.BandGap + HudCaptions.WidestLine(shown, size) : 0f);
                    Assert.LessOrEqual(used, room + 1e-3f, view + ": \"" + c + "\" beside the mark");
                }
            }
            Assert.LessOrEqual(HeadsUpDisplay.InsetUnits + HeadsUpDisplay.BandInset + HeadsUpDisplay.BandHeight, HudJointRows.ListTop);
            Assert.LessOrEqual(HeadsUpDisplay.InsetUnits + HeadsUpDisplay.BandInset + 2f * HeadsUpDisplay.BandPad + HeadsUpDisplay.CaptionRoom(HudView.Posture),
                HudJointRows.HeaderX - HeadsUpDisplay.BandGap + 1e-3f, "the line ends before the joints' title");
        }

        // rows

        [Test]
        public void TheCornerShowsThreeRowsAndTheWingFive()
        {
            Assert.AreEqual(3, HudRows.Count(0f), "in the corner");
            Assert.AreEqual(3, HudRows.Count(0.5f), "on the way to the wing");
            Assert.AreEqual(5, HudRows.Count(1f), "docked on the canvas");
            Assert.AreEqual("Top 3 of 12 joints", HudRows.Caption(HudRows.Count(0f)));
            Assert.AreEqual("Top 5 of 12 joints", HudRows.Caption(HudRows.Count(1f)));
            Assert.AreEqual(14f, HudRows.NameSize);
            Assert.AreEqual(12f, HudRows.GuideSize);
            Assert.AreEqual(24f, HudRows.ValueSize);
            Assert.AreEqual(1f, HudRows.TextScale(3), 1e-6f, "the corner's words at their own sizes");
            Assert.AreEqual(0.6f, HudRows.TextScale(5), 1e-6f, "three fifths of them in rows three fifths as high");
            foreach (int rows in new[] { HudRows.Corner, HudRows.Docked })
            {
                float pitch = HudJointRows.Pitch(rows), k = HudRows.TextScale(rows);
                Assert.AreEqual(HudJointRows.ListBottom - HudJointRows.ListTop, pitch * rows, 1e-3f, rows + ": each row 1/" + rows + " of the list's height");
                Assert.LessOrEqual((HudRows.NameSize + HudRows.GuideSize) * k * UiKit.LineHeight, HudRows.Fill * pitch + 1e-3f, rows + ": the name over the guide fit a row");
                Assert.LessOrEqual(HudRows.ValueSize * k * UiKit.LineHeight, HudRows.Fill * pitch + 1e-3f, rows + ": the value fits a row");
            }
        }

        [Test]
        public void TheRowsWordsFitTheirBoxesAndTheRowsTheRectangle()
        {
            float width = HudJointRows.ListRight - HudJointRows.ListX;
            float words = width - 2f * HudJointRows.Pad - HudJointRows.ValueBox - HudJointRows.Gap;
            for (int j = 0; j < Joints.Count; j++)
            {
                var id = (JointId)j;
                Assert.LessOrEqual(HudCaptions.BoldWidth(HudJointRows.NameOf(id), HudRows.NameSize), words, HudJointRows.NameOf(id));
                Assert.LessOrEqual(HudCaptions.BoldWidth(Joints.Of(id).Spec.ZeroText, HudRows.GuideSize), words, Joints.Of(id).Spec.ZeroText);
            }
            Assert.AreEqual("Knee R", HudJointRows.NameOf(JointId.KneeR));
            Assert.AreEqual("Back bend", HudJointRows.NameOf(JointId.Back));
            Assert.LessOrEqual(HudCaptions.BoldWidth(AngleDial.ElbowRelaxed.ZeroText, HudRows.GuideSize), words);
            for (int g = 0; g <= 180; g++) Assert.LessOrEqual(HudCaptions.BoldWidth($"guide {g}°", HudRows.GuideSize), words, "guide " + g);
            Assert.LessOrEqual(3f * 0.6f * HudRows.ValueSize + HudCaptions.BoldWidth("°", HudRows.ValueSize), HudJointRows.ValueBox, "\"180°\" at 24");
            Assert.LessOrEqual(HudCaptions.BoldWidth(HudRows.Caption(HudRows.Docked), HudJointRows.HeaderSize), HudJointRows.ListRight - HudJointRows.HeaderX);

            float right = HudMath.PostureWidth / HeadsUpDisplay.Unit - HeadsUpDisplay.InsetUnits, bottom = HeadsUpDisplay.HeightUnits - HeadsUpDisplay.InsetUnits;
            Vector2 at = HudJointRows.FiguresTopLeft, size = HudJointRows.FiguresSize;
            Assert.LessOrEqual(at.x + size.x, HudJointRows.ListX, "the figures stop before the rows");
            Assert.GreaterOrEqual(at.x, HeadsUpDisplay.InsetUnits);
            Assert.GreaterOrEqual(at.y, HudJointRows.ListTop - 1e-3f);
            Assert.LessOrEqual(at.y + size.y, HudJointRows.ListBottom + 1e-3f);
            Assert.AreEqual(HudPostureCopy.Figures.width / HudPostureCopy.Figures.height, size.x / size.y, 1e-4f, "the figures keep their shape");
            Assert.LessOrEqual(HudJointRows.ListRight, right);
            Assert.LessOrEqual(HudJointRows.ListBottom, bottom);
            Rect uv = HudPostureCopy.FiguresUv;
            Assert.IsTrue(uv.xMin >= 0f && uv.yMin >= 0f && uv.xMax <= 1f && uv.yMax <= 1f, "a part of the copy's picture");
        }

        [Test]
        public void EachJointHasOnePlaceAndNoTwoShareOne()
        {
            var slots = new int[Joints.Count];
            HudRows.Slots(First, 3, slots);
            Assert.AreEqual(0, slots[(int)JointId.KneeR]);
            Assert.AreEqual(1, slots[(int)JointId.KneeL]);
            Assert.AreEqual(2, slots[(int)JointId.Back]);
            Assert.AreEqual(-1, slots[(int)JointId.UpperArmR], "beyond the three");
            Assert.AreEqual(-1, slots[(int)JointId.Neck]);

            HudRows.Slots(new[] { JointId.KneeR, JointId.KneeR, JointId.Back, JointId.KneeR, JointId.Neck }, 5, slots);
            Assert.AreEqual(0, slots[(int)JointId.KneeR]);
            Assert.AreEqual(1, slots[(int)JointId.Back]);
            Assert.AreEqual(2, slots[(int)JointId.Neck]);
            AssertDistinct(slots, 5, "with a joint named twice");

            HudRows.Slots(null, 3, slots);
            foreach (int s in slots) Assert.AreEqual(-1, s, "no ranking, no rows");
            HudRows.Slots(new JointId[0], 3, slots);
            foreach (int s in slots) Assert.AreEqual(-1, s);

            foreach (var order in new[] { First, TopTwoSwapped, Reversed, OneJoinsOnTop, SeveralChange })
                foreach (int rows in new[] { HudRows.Corner, HudRows.Docked })
                {
                    HudRows.Slots(order, rows, slots);
                    AssertDistinct(slots, rows, rows + " rows");
                }
        }

        static void AssertDistinct(int[] slots, int rows, string what)
        {
            var taken = new HashSet<int>();
            foreach (int s in slots)
            {
                if (s < 0) continue;
                Assert.Less(s, rows, what + ": a place in the list");
                Assert.IsTrue(taken.Add(s), what + ": place " + s + " given twice");
            }
        }

        [Test]
        public void ReSortingNeverPutsTwoRowsInOnePlace()
        {
            foreach (int rows in new[] { HudRows.Corner, HudRows.Docked })
            {
                var m = new HudRowMotion(Joints.Count);
                int frame = 0;
                foreach (var order in new[] { First, TopTwoSwapped, Reversed, OneJoinsOnTop, SeveralChange, First })
                    for (int i = 0; i < 60; i++, frame++)
                    {
                        double t = frame * Frame;
                        m.Step(order, rows, t);
                        CheckPlaces(m, rows, $"{rows} rows at {t:0.000} s");
                    }
                Assert.GreaterOrEqual(m.Sorts, 5, rows + ": every new order was taken");
            }
        }

        // The places given are distinct, and two rows that both show are at least a row apart
        static void CheckPlaces(HudRowMotion m, int rows, string when)
        {
            var slots = new int[m.JointCount];
            for (int j = 0; j < slots.Length; j++) slots[j] = m.Slot(j);
            AssertDistinct(slots, rows, when);
            for (int a = 0; a < m.JointCount; a++)
                for (int b = a + 1; b < m.JointCount; b++)
                    if (m.Alpha(a) > 0f && m.Alpha(b) > 0f)
                        Assert.GreaterOrEqual(Mathf.Abs(m.Y(a) - m.Y(b)), HudRows.Fill - 1e-4f,
                            $"{when}: {(JointId)a} at {m.Y(a):0.000} and {(JointId)b} at {m.Y(b):0.000} both show");
        }

        [Test]
        public void EachRowSlidesToItsNewPlaceInAFifthOfASecond()
        {
            Assert.AreEqual(0.2f, HudRows.SlideSeconds);
            var m = new HudRowMotion(Joints.Count);
            m.Step(First, 3, 0.0);
            Assert.AreEqual(0f, m.Y((int)JointId.KneeR), "the first rows in place at once");
            Assert.AreEqual(1f, m.Alpha((int)JointId.KneeR));
            Assert.AreEqual(2f, m.Y((int)JointId.Back));
            Assert.AreEqual(0f, m.Alpha((int)JointId.Neck), "not in the three");

            m.Step(TopTwoSwapped, 3, 1.0);
            Assert.AreEqual(1, m.Sorts);
            Assert.AreEqual(0, m.Slot((int)JointId.KneeL));
            Assert.AreEqual(1, m.Slot((int)JointId.KneeR));
            m.Step(TopTwoSwapped, 3, 1.1);
            float halfway = m.Y((int)JointId.KneeL);
            Assert.That(halfway, Is.GreaterThan(0f).And.LessThan(1f), "on its way up");
            Assert.AreEqual(1f, m.Alpha((int)JointId.KneeL), "the row moving up shows");
            Assert.AreEqual(0f, m.Alpha((int)JointId.KneeR), "the row it passes is hidden meanwhile");
            Assert.AreEqual(2f, m.Y((int)JointId.Back), "a row that keeps its place stays");
            m.Step(TopTwoSwapped, 3, 1.19);
            Assert.Greater(m.Y((int)JointId.KneeL), 0f, "not there before 0.2 s");
            m.Step(TopTwoSwapped, 3, 1.2);
            Assert.AreEqual(0f, m.Y((int)JointId.KneeL), 1e-5f, "there in 0.2 s");
            Assert.AreEqual(1f, m.Y((int)JointId.KneeR), 1e-5f);
            Assert.AreEqual(1f, m.Alpha((int)JointId.KneeL), 1e-5f);
            Assert.AreEqual(1f, m.Alpha((int)JointId.KneeR), 1e-5f, "both show again");

            m.Step(OneJoinsOnTop, 3, 2.0);
            m.Step(OneJoinsOnTop, 3, 2.2);
            Assert.AreEqual(0f, m.Y((int)JointId.WristL), 1e-5f);
            Assert.AreEqual(1f, m.Alpha((int)JointId.WristL), 1e-5f);
            Assert.AreEqual(0f, m.Alpha((int)JointId.KneeR), "left the three");
            Assert.AreEqual(0f, m.Alpha((int)JointId.KneeL));
        }

        [Test]
        public void TheListReSortsAtMostTwiceASecond()
        {
            Assert.AreEqual(0.5f, HudRows.SortSeconds);
            Assert.IsFalse(HudRows.MaySort(0.0, 0.49));
            Assert.IsTrue(HudRows.MaySort(0.0, 0.5));
            var m = new HudRowMotion(Joints.Count);
            int sorts = 0;
            double last = double.NegativeInfinity;
            for (int i = 0; i < 270; i++)
            {
                double t = i * Frame;
                m.Step(i % 2 == 0 ? First : TopTwoSwapped, 3, t);
                if (m.Sorts == sorts) continue;
                sorts = m.Sorts;
                Assert.GreaterOrEqual(m.SortedAt - last, HudRows.SortSeconds - 1e-6, $"re-sorted again at {t:0.000} s");
                last = m.SortedAt;
            }
            Assert.LessOrEqual(m.Sorts, 6, "at most twice a second over three seconds");
            Assert.GreaterOrEqual(m.Sorts, 5, "and as often as that while the order keeps changing");
        }

        [Test]
        public void DockingPutsFiveRowsInPlaceAtOnce()
        {
            var m = new HudRowMotion(Joints.Count);
            m.Step(First, HudRows.Count(0f), 0.0);
            m.Step(First, HudRows.Count(1f), 0.05);
            Assert.AreEqual(5, m.Rows);
            for (int k = 0; k < First.Length; k++)
            {
                Assert.AreEqual(k, m.Slot((int)First[k]), First[k] + ": its place in five");
                Assert.AreEqual(k, m.Y((int)First[k]), 1e-5f, First[k] + ": there at once");
                Assert.AreEqual(1f, m.Alpha((int)First[k]), 1e-5f, First[k] + ": shown");
            }
            m.Step(First, HudRows.Count(0f), 0.1);
            Assert.AreEqual(3, m.Rows, "back in the corner, three");
            Assert.AreEqual(0f, m.Alpha((int)JointId.UpperArmR));
            Assert.AreEqual(0f, m.Alpha((int)JointId.Neck));
        }

        [Test]
        public void TheRowsSitOnTheDisplaysFill()
        {
            Assert.AreEqual(0.92f, HeadsUpDisplay.FillAlpha, 1e-6f, "the display's 92 % fill");
            Rect fill = HudJointRows.FillArea;
            float inner = HudMath.PostureWidth / HeadsUpDisplay.Unit - HeadsUpDisplay.InsetUnits;
            Assert.LessOrEqual(fill.xMin, HudJointRows.ListX, "from the rows' left edge");
            Assert.AreEqual(inner, fill.xMax, 1e-3f, "out to the face's inner edge, over the rows' side");
            Assert.GreaterOrEqual(fill.xMax, HudJointRows.ListRight);
            Assert.LessOrEqual(fill.yMin, HudJointRows.ListTop);
            Assert.GreaterOrEqual(fill.yMax, HudJointRows.ListBottom);
            Assert.GreaterOrEqual(fill.xMin, HudJointRows.FiguresTopLeft.x + HudJointRows.FiguresSize.x, "beside the figures, not over them");
        }

        // the stage's posture board

        static readonly JointId[] BoardFirst = { JointId.WristR, JointId.WristL, JointId.Neck, JointId.KneeR, JointId.KneeL };
        static readonly JointId[] BoardBackJoins = { JointId.Back, JointId.KneeR, JointId.KneeL, JointId.AnkleR, JointId.WristR };

        [Test]
        public void TheStageBoardNeverPutsTwoCardsInOnePlace()
        {
            var m = JointCards.NewMotion();
            Assert.AreEqual(JointCards.H / JointCards.Step, m.Fill, 1e-6f, "a card covers its height of each step");
            Assert.AreEqual(JointCards.Fill, m.Fill, 1e-6f);
            double clock = 0.0;
            foreach (var order in new[] { BoardFirst, BoardBackJoins, First, TopTwoSwapped, Reversed, OneJoinsOnTop, SeveralChange, BoardFirst })
                for (int i = 0; i < 60; i++)
                {
                    m.Step(order, JointRanking.Shown, clock);
                    string when = $"the board at {clock:0.000} s";
                    var slots = new int[m.JointCount];
                    for (int j = 0; j < slots.Length; j++) slots[j] = m.Slot(j);
                    AssertDistinct(slots, JointRanking.Shown, when);
                    for (int a = 0; a < m.JointCount; a++)
                        for (int b = a + 1; b < m.JointCount; b++)
                            if (m.Alpha(a) > 0f && m.Alpha(b) > 0f)
                                Assert.GreaterOrEqual(Mathf.Abs(JointCards.TopOf(m.Y(a)) - JointCards.TopOf(m.Y(b))), JointCards.H - 1e-2f,
                                    $"{when}: the {(JointId)a} and {(JointId)b} cards both show, one over the other");
                    clock = JointCards.Advance(clock, (float)Frame);
                }
            Assert.AreEqual(JointRanking.Shown, m.Rows, "five cards");
            Assert.GreaterOrEqual(m.Sorts, 7, "every new order was taken");
        }

        [Test]
        public void TheStageBoardSlidesInAFifthOfASecondAndReSortsAtMostTwiceASecond()
        {
            var m = JointCards.NewMotion();
            m.Step(BoardFirst, JointRanking.Shown, 0.0);
            float below = JointCards.TopOf(m.Y((int)JointId.Back));
            Assert.AreEqual(JointCards.Y + JointRanking.Shown * JointCards.Step + JointCards.BelowGap, below, 1e-3f, "a card not shown waits under the five");
            Assert.AreEqual(0f, m.Alpha((int)JointId.Back));
            Assert.AreEqual(JointCards.Y, JointCards.TopOf(m.Y((int)JointId.WristR)), 1e-3f, "the first cards in place at once");
            Assert.AreEqual(1f, m.Alpha((int)JointId.WristR));

            m.Step(BoardBackJoins, JointRanking.Shown, 1.0);
            m.Step(BoardBackJoins, JointRanking.Shown, 1.1);
            Assert.That(JointCards.TopOf(m.Y((int)JointId.Back)), Is.LessThan(below).And.GreaterThan(JointCards.Y), "on its way up");
            m.Step(BoardBackJoins, JointRanking.Shown, 1.19);
            Assert.Greater(JointCards.TopOf(m.Y((int)JointId.Back)), JointCards.Y, "not there before 0.2 s");
            m.Step(BoardBackJoins, JointRanking.Shown, 1.2);
            Assert.AreEqual(JointCards.Y, JointCards.TopOf(m.Y((int)JointId.Back)), 1e-3f, "at the top in 0.2 s");
            Assert.AreEqual(1f, m.Alpha((int)JointId.Back), 1e-5f);
            Assert.AreEqual(JointCards.TopOf(1f), JointCards.TopOf(m.Y((int)JointId.KneeR)), 1e-3f, "the knee one place down");
            Assert.AreEqual(0f, m.Alpha((int)JointId.Neck));
            Assert.AreEqual(below, JointCards.TopOf(m.Y((int)JointId.Neck)), 1e-3f);

            var n = JointCards.NewMotion();
            int sorts = 0;
            double last = double.NegativeInfinity;
            for (int i = 0; i < 270; i++)
            {
                double t = i * Frame;
                n.Step(i % 2 == 0 ? BoardFirst : BoardBackJoins, JointRanking.Shown, t);
                if (n.Sorts == sorts) continue;
                sorts = n.Sorts;
                Assert.GreaterOrEqual(n.SortedAt - last, HudRows.SortSeconds - 1e-6, $"the board re-sorted again at {t:0.000} s");
                last = n.SortedAt;
            }
            Assert.LessOrEqual(n.Sorts, 6, "at most twice a second over three seconds");
        }

        [Test]
        public void ALongFrameDoesNotSkipTheBoardsSlide()
        {
            Assert.AreEqual(JointCards.MaxStep, (float)(JointCards.Advance(10.0, 1f) - 10.0), 1e-6f, "a one-second frame moves the slide on 1/30 s");
            Assert.AreEqual(0.0, JointCards.Advance(10.0, -1f) - 10.0, 1e-9, "never back");
            var m = JointCards.NewMotion();
            m.Step(BoardFirst, JointRanking.Shown, 0.0);
            double clock = 1.0;
            m.Step(BoardBackJoins, JointRanking.Shown, clock);
            clock = JointCards.Advance(clock, 1f);
            m.Step(BoardBackJoins, JointRanking.Shown, clock);
            float top = JointCards.TopOf(m.Y((int)JointId.Back));
            Assert.That(top, Is.GreaterThan(JointCards.Y).And.LessThan(JointCards.TopOf(JointRanking.Shown)), "still on its way after a hitch");
        }
    }
}
