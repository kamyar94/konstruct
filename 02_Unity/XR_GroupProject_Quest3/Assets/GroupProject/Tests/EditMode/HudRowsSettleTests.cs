using System.Linq;
using NUnit.Framework;
using XRE.GroupProject.Anatomy;

namespace XRE.GroupProject.Tests
{
    // A heads-up row is dim only while it passes over a row ranked above it
    public class HudRowsSettleTests
    {
        [TestCase(3)]
        [TestCase(5)]
        public void NoRowStaysDimOnceItsSlideEnds(int count)
        {
            var rnd = new System.Random(29);
            var order = Enumerable.Range(0, Joints.Count).Select(i => (JointId)i).ToArray();
            var m = new HudRowMotion(Joints.Count);
            int settled = 0, dimWhileMoving = 0;
            for (int f = 0; f < 900; f++)
            {
                double now = f / 90.0;
                if (f % 7 == 0)
                {
                    int a = rnd.Next(0, count + 1), b = rnd.Next(0, Joints.Count);
                    (order[a], order[b]) = (order[b], order[a]);
                }
                m.Step(order, count, now);
                bool done = now - m.SortedAt >= HudRows.SlideSeconds;
                for (int j = 0; j < Joints.Count; j++)
                {
                    if (done)
                    {
                        if (m.Slot(j) >= 0) Assert.AreEqual(1f, m.Alpha(j), 1e-3f, $"{(JointId)j} whole once its slide ended ({now:0.000} s)");
                        else Assert.AreEqual(0f, m.Alpha(j), 1e-3f, $"{(JointId)j} gone once its slide ended ({now:0.000} s)");
                    }
                    else if (m.Slot(j) >= 0 && m.Alpha(j) < 0.999f) dimWhileMoving++;
                }
                if (done) settled++;
            }
            Assert.Greater(m.Sorts, 10, "re-sorted all through");
            Assert.Greater(settled, 0);
            Assert.Greater(dimWhileMoving, 0, "a row passing another is dim only meanwhile");
        }
    }
}
