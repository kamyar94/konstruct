using NUnit.Framework;

namespace XRE.GroupProject.Tests
{
    // The body on the person shows only while it sits on the person wearing the headset
    public class BodyOverlayRuleTests
    {
        const float Dt = 1f / 90f;

        static BodyOverlay.Gate Run(BodyOverlay.Gate g, float seconds, bool ready, bool worn, float gap)
        {
            for (float t = 0f; t < seconds; t += Dt) g = BodyOverlay.Next(g, ready, worn, gap, Dt);
            return g;
        }

        static BodyOverlay.Gate Shown() => Run(default, 1.1f, true, true, 0.08f);

        [Test]
        public void ShowsOnlyOnAWornHeadsetWithTheHeadAtIt()
        {
            Assert.IsTrue(Shown().Shown, "worn, head 8 cm away: on the person");
            Assert.IsFalse(Run(default, 2f, true, false, 0.08f).Shown, "the headset not worn");
            Assert.IsFalse(Run(default, 2f, true, true, 1.0f).Shown, "a figure 1 m from the headset (the headset not on this person)");
            Assert.IsFalse(Run(default, 2f, false, true, 0.08f).Shown, "not ready: no current placement or no live body");
            Assert.IsFalse(Run(default, 2f, true, true, float.NaN).Shown, "nothing to compare");
        }

        [Test]
        public void WaitsASecondBeforeItShows()
        {
            var g = Run(default, 0.9f, true, true, 0.1f);
            Assert.IsFalse(g.Shown, "0.9 s at the headset: not yet");
            g = Run(g, 0.15f, true, true, 0.1f);
            Assert.IsTrue(g.Shown, "1.05 s: shown");
            g = Run(default, 0.6f, true, true, 0.1f);
            g = Run(g, 0.1f, true, true, 0.3f);
            Assert.IsFalse(g.Shown);
            g = Run(g, 0.6f, true, true, 0.1f);
            Assert.IsFalse(g.Shown, "the wait starts again after the head left 25 cm");
        }

        [Test]
        public void KeepsWhatItWasBetween25And35Centimetres()
        {
            Assert.IsTrue(Run(Shown(), 2f, true, true, 0.30f).Shown, "shown, head at 30 cm: stays");
            Assert.IsFalse(Run(default, 2f, true, true, 0.30f).Shown, "hidden, head at 30 cm: stays hidden");
        }

        [Test]
        public void HidesOnlyAfterASecondBeyond35Centimetres()
        {
            var g = Run(Shown(), 0.9f, true, true, 0.36f);
            Assert.IsTrue(g.Shown, "0.9 s at 36 cm: still shown");
            g = Run(g, 0.15f, true, true, 0.36f);
            Assert.IsFalse(g.Shown, "over a second at 36 cm: hidden");

            g = Run(g, 0.6f, true, true, 0.1f);
            Assert.IsFalse(g.Shown);
            g = Run(g, 0.5f, true, true, 0.1f);
            Assert.IsTrue(g.Shown);

            g = Run(Shown(), 0.7f, true, true, 0.40f);
            g = Run(g, Dt, true, true, 0.30f);
            g = Run(g, 0.7f, true, true, 0.40f);
            Assert.IsTrue(g.Shown, "0.7 s beyond, back, 0.7 s beyond: still shown");
        }

        [Test]
        public void StandingUpQuicklyAgainAndAgainLeavesItShown()
        {
            var g = Shown();
            for (int lift = 0; lift < 10; lift++)
            {
                g = Run(g, 0.4f, true, true, 0.36f);
                Assert.IsTrue(g.Shown, $"lift {lift + 1}: the head trailing past 35 cm");
                g = Run(g, 0.1f, true, true, 0.45f);
                Assert.IsTrue(g.Shown, $"lift {lift + 1}: the head trailing 45 cm");
                g = Run(g, 1.5f, true, true, 0.08f);
                Assert.IsTrue(g.Shown, $"lift {lift + 1}: standing");
            }
        }

        [Test]
        public void HidesAtOnceFarFromTheHeadsetOrWithTheHeadsetOff()
        {
            var shown = Shown();
            Assert.IsFalse(BodyOverlay.Next(shown, true, true, 0.7f, Dt).Shown, "70 cm: another body, not this person's");
            Assert.IsFalse(BodyOverlay.Next(shown, true, false, 0.1f, Dt).Shown, "taken off: hidden at once");
            Assert.IsFalse(BodyOverlay.Next(shown, false, true, 0.1f, Dt).Shown, "no live body or placement: hidden at once");
            Assert.IsFalse(BodyOverlay.Next(shown, true, true, float.NaN, Dt).Shown, "nothing to compare: hidden at once");
        }

        [Test]
        public void WithoutAHeadsetSensorTheHeadsetCountsAsWorn()
        {
            Assert.IsTrue(BodyOverlay.HeadsetWorn());
        }
    }
}
