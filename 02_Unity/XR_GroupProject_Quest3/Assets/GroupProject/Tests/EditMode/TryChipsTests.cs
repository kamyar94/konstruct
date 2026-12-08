using NUnit.Framework;

namespace XRE.GroupProject.Tests
{
    // The try's chip rows
    public class TryChipsTests
    {
        static void Inside((float x, int line, float w)[] laid)
        {
            foreach (var c in laid) Assert.LessOrEqual(c.x + c.w, TrainerTablet.ChipsWidth + 0.01f, "inside the content's edge");
        }

        [Test]
        public void ARowThatFitsKeepsItsPaddingOnce()
        {
            var laid = TrainerTablet.LayChips(new[] { 150f, 110f, 160f, 190f }, out float pad, out int lines);
            Assert.AreEqual(TrainerTablet.ChipPad, pad);
            Assert.AreEqual(1, lines);
            Assert.AreEqual(190f, laid[0].w, "the word and 20 a side, not twice");
            Assert.AreEqual(190f + TrainerTablet.ChipGap, laid[1].x);
            Inside(laid);
        }

        [Test]
        public void ATooWideRowGivesUpPaddingEvenly()
        {
            var words = new[] { 180f, 190f, 200f, 190f };
            var laid = TrainerTablet.LayChips(words, out float pad, out int lines);
            Assert.AreEqual(1, lines, "fits once trimmed");
            Assert.AreEqual(15f, pad, 1e-3f);
            for (int i = 0; i < words.Length; i++) Assert.AreEqual(words[i] + 2f * pad, laid[i].w, 1e-3f, "the same padding on every chip");
            Inside(laid);
        }

        [Test]
        public void AChipThatStillDoesNotFitWraps()
        {
            var laid = TrainerTablet.LayChips(new[] { 260f, 260f, 260f, 200f }, out float pad, out int lines);
            Assert.AreEqual(TrainerTablet.ChipMinPad, pad, "no less than 10 a side");
            Assert.AreEqual(2, lines);
            Assert.AreEqual(0, laid[2].line);
            Assert.AreEqual(1, laid[3].line, "the last chip on the second line");
            Assert.AreEqual(0f, laid[3].x);
            Inside(laid);
        }
    }
}
