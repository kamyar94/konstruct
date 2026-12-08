using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // The desktop scene's arithmetic
    public class DesktopTests
    {
        static readonly Vector3 TvCentre = new Vector3(0.1f, 1.05f, 2.4f);
        const float W = 1.2096f, H = 0.6804f;

        static Vector3[] Corners(Vector3 centre, Quaternion turn, float w = W, float h = H)
        {
            Vector3 r = turn * Vector3.right, u = turn * Vector3.up;
            return new[]
            {
                centre - r * w / 2f + u * h / 2f, centre + r * w / 2f + u * h / 2f,
                centre + r * w / 2f - u * h / 2f, centre - r * w / 2f - u * h / 2f,
            };
        }

        [Test]
        public void FitsTheRectangleOfFourCorners()
        {
            var tv = TvScreen.Fit(Corners(TvCentre, Quaternion.identity));
            Assert.AreEqual(0f, (tv.centre - TvCentre).magnitude, 1e-4f);
            Assert.AreEqual(W, tv.width, 1e-4f);
            Assert.AreEqual(H, tv.height, 1e-4f);
            Assert.AreEqual(1f, Vector3.Dot(tv.right, Vector3.right), 1e-4f);
            Assert.AreEqual(1f, Vector3.Dot(tv.up, Vector3.up), 1e-4f);
            Assert.AreEqual(1f, Vector3.Dot(tv.Inward, Vector3.forward), 1e-4f, "into the picture is away from the person");
            Assert.Less(tv.fitRms, 1e-4f);
            Assert.AreEqual(55f, tv.DiagonalInches, 0.5f);
            Assert.AreEqual(16f / 9f, tv.Aspect, 0.01f);
        }

        [Test]
        public void KeepsTheEdgesLevelWhenTheCornersAreUneven()
        {
            var turn = Quaternion.Euler(8f, 25f, 0f);
            var c = Corners(TvCentre, turn);
            c[0] += new Vector3(0.01f, 0.012f, -0.005f);
            c[1] += new Vector3(-0.004f, -0.015f, 0.006f);
            c[2] += new Vector3(0.008f, 0.004f, 0f);
            c[3] += new Vector3(-0.01f, -0.006f, 0.004f);
            var tv = TvScreen.Fit(c);
            Assert.AreEqual(0f, tv.right.y, 1e-4f, "the picture's horizontal edges stay level");
            Assert.Less(Vector3.Angle(tv.Inward, turn * Vector3.forward), 1.5f);
            Assert.AreEqual(W, tv.width, 0.015f);
            Assert.AreEqual(H, tv.height, 0.015f);
            Assert.Less(tv.fitRms, 0.02f);
        }

        [Test]
        public void RefusesCornersInTheWrongOrder()
        {
            var c = Corners(TvCentre, Quaternion.identity);
            Vector3 eye = new Vector3(0f, 1.6f, 0f);
            Assert.DoesNotThrow(() => TvScreen.Fit(c, eye), "in order, seen from the STAND");
            Assert.Throws<System.ArgumentException>(() => TvScreen.Fit(new[] { c[1], c[0], c[3], c[2] }, eye), "mirrored");
            Assert.Throws<System.ArgumentException>(() => TvScreen.Fit(new[] { c[3], c[2], c[1], c[0] }, eye), "upside down");
            Assert.Throws<System.ArgumentException>(() => TvScreen.Fit(new[] { c[0], c[0], c[0], c[0] }), "one point");
        }

        [Test]
        public void AWandRayLandsOnThePicture()
        {
            var tv = TvScreen.Fit(Corners(TvCentre, Quaternion.Euler(0f, 20f, 0f)));
            Vector3 hand = new Vector3(0.25f, 1.15f, 0.3f);
            foreach (var uv in new[] { new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(1f, 0f), new Vector2(0.2f, 0.7f) })
            {
                Vector3 p = tv.PointAt(uv);
                Assert.IsTrue(tv.Hit(new Ray(hand, p - hand), out Vector2 got, out float d), $"ray to {uv}");
                Assert.AreEqual(uv.x, got.x, 1e-4f);
                Assert.AreEqual(uv.y, got.y, 1e-4f);
                Assert.AreEqual((p - hand).magnitude, d, 1e-3f);
            }
            Assert.IsFalse(tv.Hit(new Ray(hand, -(tv.centre - hand)), out _, out _), "pointing away from the TV");
            Vector3 behind = tv.centre + tv.Inward * 0.5f;
            Assert.IsFalse(tv.Hit(new Ray(behind, tv.centre - behind + Vector3.up * 0.01f), out _, out _), "from behind the TV");
            Assert.IsFalse(tv.Hit(new Ray(hand, tv.right), out _, out _), "along the screen");
        }

        [Test]
        public void TheRingTipIsAheadAndBelowTheAim()
        {
            var s = new WandState { Tracked = true, Aim = new Pose(new Vector3(0f, 1f, 0f), Quaternion.identity) };
            Vector3 tip = s.Tip - s.Aim.position;
            Assert.Greater(tip.z, 0.02f, "ahead of the trackpad");
            Assert.Less(tip.y, -0.02f, "below the aim line");
            Assert.Less(tip.magnitude, 0.08f);
        }

        [Test]
        public void SavesAndReadsThePlacement()
        {
            string dir = Path.Combine(Path.GetTempPath(), "xre_tv_test_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                string path = Path.Combine(dir, TvScreen.FileName);
                var tv = TvScreen.Fit(Corners(TvCentre, Quaternion.Euler(0f, -10f, 0f)));
                tv.placed = "2026-11-13 10:00";
                tv.wand = "right";
                tv.Save(path);
                var back = TvScreen.Load(path);
                Assert.IsNotNull(back);
                Assert.AreEqual(tv.width, back.width, 1e-5f);
                Assert.AreEqual(0f, (tv.centre - back.centre).magnitude, 1e-5f);
                Assert.AreEqual(4, back.corners.Length);
                Assert.AreEqual("right", back.wand);
                Assert.IsNull(TvScreen.Load(Path.Combine(dir, "missing.json")));
                File.WriteAllText(path, "{ not json");
                Assert.IsNull(TvScreen.Load(path), "a broken file reads as no placement");
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Test]
        public void TheLensPutsTheStageInItsPartOfThePicture()
        {
            var box = new Bounds(new Vector3(-0.075f, 0.98f, 3.2f), new Vector3(2.3f, 2.1f, 0.6f));
            Vector3 at = new Vector3(-0.075f, 1.35f, 0f);
            float aspect = 16f / 9f;
            foreach (var rect in new[] { new Rect(0.57f, 0.07f, 0.41f, 0.80f), new Rect(0.02f, 0.05f, 0.54f, 0.86f) })
            {
                var lens = ScreenFraming.Fit(at, Quaternion.identity, box, rect, aspect);
                float minX = 1f, maxX = 0f, minY = 1f, maxY = 0f;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = box.center + Vector3.Scale(box.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector2 v = ScreenFraming.ToViewport(at, Quaternion.identity, lens, aspect, c);
                    minX = Mathf.Min(minX, v.x); maxX = Mathf.Max(maxX, v.x); minY = Mathf.Min(minY, v.y); maxY = Mathf.Max(maxY, v.y);
                }
                Assert.GreaterOrEqual(minX, rect.xMin - 1e-3f);
                Assert.LessOrEqual(maxX, rect.xMax + 1e-3f);
                Assert.GreaterOrEqual(minY, rect.yMin - 1e-3f);
                Assert.LessOrEqual(maxY, rect.yMax + 1e-3f);
                bool fillsOne = Mathf.Abs((maxX - minX) - rect.width) < 2e-3f || Mathf.Abs((maxY - minY) - rect.height) < 2e-3f;
                Assert.IsTrue(fillsOne, "as large as it goes");
                Assert.AreEqual(rect.center.x, (minX + maxX) / 2f, 2e-3f, "centred across");
                Assert.AreEqual(rect.center.y, (minY + maxY) / 2f, 2e-3f, "centred up and down");

                Matrix4x4 p = ScreenFraming.Projection(lens, aspect, 0.05f, 60f);
                Vector3 world = box.center + new Vector3(0.4f, 0.5f, 0f);
                Vector3 view = new Vector3(world.x - at.x, world.y - at.y, -(world.z - at.z));   // camera space looks along -z
                Vector4 clip = p * new Vector4(view.x, view.y, view.z, 1f);
                Vector2 ndc = new Vector2(clip.x / clip.w, clip.y / clip.w);
                Vector2 expect = ScreenFraming.ToViewport(at, Quaternion.identity, lens, aspect, world) * 2f - Vector2.one;
                Assert.AreEqual(expect.x, ndc.x, 1e-4f);
                Assert.AreEqual(expect.y, ndc.y, 1e-4f);
            }
        }

        [Test]
        public void APanelFillsItsPartOfThePicture()
        {
            var box = new Bounds(new Vector3(-0.075f, 0.98f, 3.2f), new Vector3(2.3f, 2.1f, 0.6f));
            Vector3 at = new Vector3(-0.075f, 1.35f, 0f);
            float aspect = 16f / 9f;
            var lens = ScreenFraming.Fit(at, Quaternion.identity, box, new Rect(0.57f, 0.07f, 0.41f, 0.80f), aspect);
            var rect = new Rect(0.025f, 0.05f, 0.52f, 0.90f);
            Vector2 size = new Vector2(1.0f, 0.76f);
            ScreenFraming.PlacePanel(at, Quaternion.identity, lens, aspect, rect, 0.8f, size, out Vector3 centre, out float scale, 0f, 0.5f);
            Vector3 half = new Vector3(size.x * scale / 2f, size.y * scale / 2f, 0f);
            Vector2 lo = ScreenFraming.ToViewport(at, Quaternion.identity, lens, aspect, centre - half);
            Vector2 hi = ScreenFraming.ToViewport(at, Quaternion.identity, lens, aspect, centre + half);
            Assert.AreEqual(0.8f, centre.z - at.z, 1e-4f);
            Assert.AreEqual(rect.xMin, lo.x, 1e-3f, "aligned to the left edge");
            Assert.GreaterOrEqual(lo.y, rect.yMin - 1e-3f);
            Assert.LessOrEqual(hi.y, rect.yMax + 1e-3f);
            Assert.LessOrEqual(hi.x, rect.xMax + 1e-3f);
            Assert.IsTrue(Mathf.Abs((hi.x - lo.x) - rect.width) < 1e-3f || Mathf.Abs((hi.y - lo.y) - rect.height) < 1e-3f);
        }

        [Test]
        public void LayoutsKeepTheirPartsApartAndOnTheScreen()
        {
            foreach (var view in new[] { DesktopStage.View.Menu, DesktopStage.View.Training })
                for (float column = DesktopStage.ColumnMin; column <= DesktopStage.ColumnMax + 1e-4f; column += 0.01f)
                {
                    var l = DesktopStage.Target(view, column);
                    var bar = new Rect(view == DesktopStage.View.Menu ? 0.55f : 0.017f, 0.904f, 0.45f, 0.066f);   // the overlay's bar
                    Assert.IsFalse(l.Figures.Overlaps(bar), $"{view}: figures and the bar");
                    if (l.DisplayShown) Assert.IsFalse(l.Display.Overlaps(bar), $"{view}: display and the bar");
                    foreach (var r in new[] { l.Figures, l.Tablet, l.Display })
                    {
                        Assert.GreaterOrEqual(r.xMin, 0f);
                        Assert.GreaterOrEqual(r.yMin, 0f);
                        Assert.LessOrEqual(r.xMax, 1f);
                        Assert.LessOrEqual(r.yMax, 1f);
                    }
                    Assert.IsFalse(l.Figures.Overlaps(l.Tablet), $"{view}: figures and tablet");
                    if (l.DisplayShown)
                    {
                        Assert.IsFalse(l.Figures.Overlaps(l.Display), $"{view}: figures and display");
                        Assert.IsFalse(l.Tablet.Overlaps(l.Display), $"{view}: tablet and display");
                    }
                }
        }

        [Test]
        public void TextIsLargeEnoughAtTvDistance()
        {
            float aspect = 16f / 9f;
            float menu = DesktopStage.TabletBodyTextDegrees(DesktopStage.Target(DesktopStage.View.Menu, 0.38f).Tablet, aspect, H, 2.4f);
            float training = DesktopStage.TabletBodyTextDegrees(DesktopStage.Target(DesktopStage.View.Training, DesktopStage.ColumnMax).Tablet, aspect, H, 2.4f);
            Assert.GreaterOrEqual(menu, 0.5f, "menu view");
            Assert.GreaterOrEqual(training, DesktopStage.MinBodyTextDegrees, "training view");
            Assert.AreEqual(1f, ScreenFraming.Degrees(2f * Mathf.Tan(0.5f * Mathf.Deg2Rad), 1f), 1e-4f);
        }

        [Test]
        public void PlacingTakesFourCornersThenChecks()
        {
            var placer = new TvPlacer { Viewer = new Vector3(0f, 1.6f, 0f) };
            var c = Corners(TvCentre, Quaternion.Euler(0f, 15f, 0f));
            placer.Begin();
            Assert.AreEqual(TvPlacer.Step.Corner, placer.Current);
            Assert.IsTrue(placer.Offer(c[0]));
            Assert.IsFalse(placer.Offer(c[0] + new Vector3(0.05f, 0f, 0f)), "too close to the first corner");
            StringAssert.Contains("top right", placer.Message);
            Assert.IsTrue(placer.Offer(c[1]));
            Assert.IsTrue(placer.Offer(c[2]));
            Assert.IsTrue(placer.Offer(c[3]));
            Assert.AreEqual(TvPlacer.Step.Check, placer.Current);
            Assert.IsNotNull(placer.Result);
            Assert.AreEqual(55f, placer.Result.DiagonalInches, 0.5f);

            placer.Begin();
            placer.Offer(c[0]);
            placer.Offer(c[1]);
            placer.Offer(c[2] + new Vector3(0f, 0.3f, 0f));
            placer.Offer(c[3]);
            Assert.AreEqual(TvPlacer.Step.Corner, placer.Current);
            Assert.AreEqual(0, placer.CornerIndex);
            StringAssert.Contains("rectangle", placer.Message);
            placer.Cancel();
            Assert.IsFalse(placer.Running);
        }

        [Test]
        public void SmoothingHoldsStillAndFollowsQuickly()
        {
            var f = new OneEuroFilter(1.2f, 10f);
            Vector2 v = Vector2.zero;
            var rng = new System.Random(3);
            float spread = 0f;
            for (int i = 0; i < 180; i++)
            {
                var noisy = new Vector2(0.5f, 0.5f) + new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 0.004f;
                v = f.Filter(noisy, 1f / 90f);
                if (i > 90) spread = Mathf.Max(spread, (v - new Vector2(0.5f, 0.5f)).magnitude);
            }
            Assert.Less(spread, 0.0015f, "a still hand's tremor is smoothed");
            for (int i = 0; i < 18; i++) v = f.Filter(new Vector2(0.9f, 0.5f), 1f / 90f);
            Assert.Greater(v.x, 0.85f, "a quick move arrives within a fifth of a second");
        }

        [Test]
        public void ProductTextHasNoKeyNamesOrNotes()
        {
            foreach (string s in new[] { "Place the screen", "Point at the ring", "Wands not seen", "Screen not placed", "Wands ready", "Training view", "Menu view" })
            {
                Assert.AreEqual(s, UiCopy.Clean(s));
                StringAssert.DoesNotMatch(@"(?i)\b(escape|esc|ctrl|key|debug|todo|tba)\b", s);
            }
        }
    }
}
