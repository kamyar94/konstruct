using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // Tests board placement from two wands laid along the corner-1/corner-4 edge, level or sloped
    public class WandBoardFitTests
    {
        static readonly Vector3 Corner1 = new Vector3(0.8f, 0f, -1.2f);
        static readonly float Heading = 37f;

        internal static Vector3 AlongEdge(float headingDeg) => Quaternion.AngleAxis(headingDeg, Vector3.up) * new Vector3(0f, 0f, -1f);
        internal static Vector3 TowardBoard(Vector3 u) => Vector3.Cross(u, Vector3.down);

        static Vector3[] TrueCorners(Vector3 c1, Vector3 u, float y)
        {
            Vector3 x = TowardBoard(u);
            c1.y = y;
            return new[] { c1, c1 + WandBoardFit.Width * x, c1 + WandBoardFit.Width * x + WandBoardFit.Length * u, c1 + WandBoardFit.Length * u };
        }

        static float[] Rotation(Vector3 heading, float pitchDeg, float rollDeg = 0f)
        {
            heading = new Vector3(heading.x, 0f, heading.z).normalized;
            Vector3 f = Mathf.Cos(pitchDeg * Mathf.Deg2Rad) * heading + Mathf.Sin(pitchDeg * Mathf.Deg2Rad) * Vector3.up;
            Vector3 x = Vector3.Cross(heading, Vector3.up).normalized;      // the device's right, level
            Vector3 z = -f;
            Vector3 y = Vector3.Cross(z, x);
            var q = Quaternion.AngleAxis(rollDeg, f);
            x = q * x;
            y = q * y;
            return new[] { x.x, y.x, z.x, x.y, y.y, z.y, x.z, y.z, z.z };
        }

        internal static WandBoardFit.Wand Lying(string role, Vector3 corner, Vector3 ring, Vector3 toBoard, float toe, float floorY = 0f,
            float pitch = WandBoardFit.RestPitchDeg, float roll = 0f, float alongMiss = 0f)
        {
            Vector3 heading = (Mathf.Cos(toe * Mathf.Deg2Rad) * ring - Mathf.Sin(toe * Mathf.Deg2Rad) * toBoard).normalized;
            var R = Rotation(heading, pitch, roll);
            Vector3 end = corner - (WandBoardFit.EdgeGap + WandBoardFit.PaperMargin) * toBoard + alongMiss * ring;
            end.y = floorY + WandBoardFit.HandleEndHeight;
            var pose = new SteamVrSpace.Device { R = R };
            pose.P = end - SteamVrSpace.Rotate(R, WandBoardFit.ModelHandleEnd);
            return new WandBoardFit.Wand { Role = role, Pose = pose, HandleEnd = WandBoardFit.ModelHandleEnd };
        }

        static (WandBoardFit.Wand at1, WandBoardFit.Wand at4, Vector3 u) Laid(float toe1 = WandBoardFit.ToeInDeg, float toe4 = WandBoardFit.ToeInDeg,
            float floorY = 0f, float miss4 = 0f, float apart = 0f)
        {
            Vector3 u = AlongEdge(Heading), x = TowardBoard(u);
            Vector3 c1 = Corner1, c4 = Corner1 + (WandBoardFit.Length + apart) * u;
            var at1 = Lying("right", c1, u, x, toe1, floorY);
            var at4 = Lying("left", c4, -u, x, toe4, floorY, alongMiss: miss4);
            return (at1, at4, u);
        }

        static void AssertCorners(Vector3[] expected, Vector3[] got, float within, string why)
        {
            Assert.IsNotNull(got, why);
            for (int i = 0; i < 4; i++)
                Assert.Less((expected[i] - got[i]).magnitude, within, $"{why}: corner {i + 1} {(expected[i] - got[i]).magnitude * 1000f:0.0} mm off");
        }

        [Test]
        public void WandsLaidAlongTheEdgePlaceTheBoard()
        {
            var (a1, a4, u) = Laid();
            var r = WandBoardFit.Fit(a4, a1);                       // given left first
            Assert.IsTrue(r.Ok, r.Message);
            AssertCorners(TrueCorners(Corner1, u, WandBoardFit.BoardThickness), r.Corners, 0.002f, "laid as the guide shows");
            Assert.AreEqual("wands", r.SideFrom, "the side from the rings leaning away from the board");
            Assert.AreEqual("right", r.Corner1Wand);
            Assert.AreEqual("left", r.Corner4Wand);
            Assert.AreEqual(WandBoardFit.Length, r.ApartM, 0.001f);
            Assert.AreEqual(2f * WandBoardFit.ToeInDeg, r.BetweenWandsDeg, 0.1f, "two wands pressed flat meet at twice the toe-in");
            Assert.Less(r.AxesVsEndsDeg, 0.1f, "the axes' mean lies along the edge");
            Assert.AreEqual(WandBoardFit.ToeInDeg, r.ToeIn[0], 0.05f);
            Assert.AreEqual(0f, r.FloorY, 0.001f);
            Assert.AreEqual(WandBoardFit.RestPitchDeg, r.PitchDeg[0], 0.05f);
            Assert.That(r.ExpectedErrorCm, Is.InRange(0.5f, 2f), "about 1 to 2 cm with the model's handle ends");
            Assert.That(r.ExpectedTurnDeg, Is.InRange(0.05f, 0.5f), "the turn is known to a fraction of a degree");
            Assert.AreEqual(0f, r.TiltDeg, 0.05f, "both ends on one floor");
            Assert.AreEqual(0f, r.PitchSlopeDeg, 0.05f);
            Assert.AreEqual(0f, r.AlikeM, 0.0002f, "lying alike");
            Assert.AreEqual(WandBoardFit.DefaultSlopeLimitDeg, r.SlopeLimitDeg);
            StringAssert.StartsWith("Board placed from the wands", r.Message);
            StringAssert.Contains("floor slope 0.0°", r.Message);
            StringAssert.Contains("Measure each wand's handle end", r.Message);

            Assert.Less(Vector3.Angle(r.Rotation * Vector3.up, u), 0.1f);
            Assert.Less(Vector3.Angle(r.Rotation * Vector3.forward, Vector3.down), 0.1f);
            Assert.Less((r.Rotation * new Vector3(WandBoardFit.Width, WandBoardFit.Length, 0f) + r.Origin - r.Corners[2]).magnitude, 1e-4f);
            var fitAgain = BoardTouch.Fit(r.Corners, out _, out _, out float rms);
            Assert.IsTrue(fitAgain);
            Assert.Less(rms, 1e-4f, "the corners form the board exactly");
        }

        [Test]
        public void EitherWandMayLieAtCornerOneAndTheBoardOnEitherSide()
        {
            foreach (float heading in new[] { 0f, 90f, 200f, -60f })
            {
                Vector3 u = AlongEdge(heading), x = TowardBoard(u);
                Vector3 c1 = new Vector3(-0.4f, 0f, 0.9f);
                var left1 = Lying("left", c1, u, x, 4f);
                var right4 = Lying("right", c1 + WandBoardFit.Length * u, -u, x, 4f);
                var r = WandBoardFit.Fit(right4, left1);
                Assert.IsTrue(r.Ok, $"heading {heading}: {r.Message}");
                Assert.AreEqual("left", r.Corner1Wand);
                AssertCorners(TrueCorners(c1, u, WandBoardFit.BoardThickness), r.Corners, 0.003f, $"heading {heading}");
            }
        }

        [Test]
        public void AMissAlongTheEdgeShiftsTheBoardAndNeverTurnsIt()
        {
            var (a1, a4, u) = Laid(miss4: 0.02f);
            var r = WandBoardFit.Fit(a1, a4);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.Less(Vector3.Angle(r.Rotation * Vector3.up, u), 0.1f, "not turned");
            var truth = TrueCorners(Corner1, u, WandBoardFit.BoardThickness);
            for (int i = 0; i < 4; i++)
            {
                Vector3 off = r.Corners[i] - truth[i];
                Assert.AreEqual(-0.01f, Vector3.Dot(off, u), 0.001f, "half the miss, along the edge");
                Assert.Less((off - Vector3.Dot(off, u) * u).magnitude, 0.001f, "nothing across");
            }
        }

        [Test]
        public void TheChecksSayExactlyWhatToFix()
        {
            var (a1, a4, _) = Laid(toe4: WandBoardFit.ToeInDeg + 5f);
            var r = WandBoardFit.Fit(a1, a4);
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("flush", r.Failed.Key);
            Assert.AreEqual("Press the wand at corner 4 flat against the edge, then calibrate again.", r.Message);

            (a1, a4, _) = Laid(toe1: 1.8f, toe4: 4.8f);
            r = WandBoardFit.Fit(a1, a4);
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("parallel", r.Failed.Key);
            StringAssert.StartsWith("Press the wand at corner 4 flat against the edge, then calibrate again: the wands are 3.0° from parallel", r.Message);

            (a1, a4, _) = Laid(apart: -0.07f);
            r = WandBoardFit.Fit(a1, a4);
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("Slide the wands apart until each handle end is level with its corner (77 cm apart, now 70 cm).", r.Message);
            (a1, a4, _) = Laid(apart: 0.05f);
            StringAssert.StartsWith("Slide the wands closer", WandBoardFit.Fit(a1, a4).Message);

            Vector3 u = AlongEdge(Heading), x = TowardBoard(u);
            var out1 = Lying("right", Corner1 + 0.18f * u, -u, x, 3f);
            var out4 = Lying("left", Corner1 + (WandBoardFit.Length - 0.18f) * u, u, x, 3f);
            r = WandBoardFit.Fit(out1, out4);
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("rings", r.Failed.Key);
            StringAssert.Contains("rings point toward each other", r.Message);

            var upside = Lying("right", Corner1, u, x, 3f, roll: 180f);
            r = WandBoardFit.Fit(upside, Lying("left", Corner1 + WandBoardFit.Length * u, -u, x, 3f));
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("Lay the wand at corner 1 flat, trackpad up.", r.Message);

            var onBoard = Lying("left", Corner1 + WandBoardFit.Length * u, -u, x, 3f, floorY: 0.02f);
            r = WandBoardFit.Fit(Lying("right", Corner1, u, x, 3f), onBoard);
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("alike", r.Failed.Key);
            Assert.AreEqual("The wands do not lie alike: lift the wand at corner 1 off the board's edge or its strap, or the wand at corner 4 off the board.", r.Message);

            r = WandBoardFit.Fit(new Dictionary<string, SteamVrSpace.Device> { { "left", a4.Pose } }, null);
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("The right wand is not seen: press its system button until the light turns green.", r.Message);
        }

        [Test]
        public void SteamVrsFloorOffIsSaidAndTheBoardLiesOnTheRealFloor()
        {
            var (a1, a4, u) = Laid(floorY: -0.04f);
            var r = WandBoardFit.Fit(a1, a4);
            Assert.IsTrue(r.Ok, "a warning, not a refusal: the board is still where the wands are");
            Assert.AreEqual(-0.04f, r.FloorY, 0.001f);
            AssertCorners(TrueCorners(Corner1, u, -0.04f + WandBoardFit.BoardThickness), r.Corners, 0.002f, "on the real floor");
            StringAssert.Contains("SteamVR's floor is on average 4 cm above the real floor at the board", r.Message);
        }

        static WandBoardFit.Wand Turned(WandBoardFit.Wand w, Quaternion q, Vector3 about)
        {
            var R = w.Pose.R;
            Vector3 cx = q * new Vector3(R[0], R[3], R[6]), cy = q * new Vector3(R[1], R[4], R[7]), cz = q * new Vector3(R[2], R[5], R[8]);
            var pose = new SteamVrSpace.Device { R = new[] { cx.x, cy.x, cz.x, cx.y, cy.y, cz.y, cx.z, cy.z, cz.z }, P = about + q * (w.Pose.P - about) };
            return new WandBoardFit.Wand { Role = w.Role, Pose = pose, HandleEnd = w.HandleEnd, Measured = w.Measured };
        }

        static WandBoardFit.Wand Propped(WandBoardFit.Wand w, float h)
        {
            Vector3 ring = SteamVrSpace.PointOn(w.Pose, WandBoardFit.ModelRingContact), handle = SteamVrSpace.PointOn(w.Pose, WandBoardFit.ModelHandleContact);
            Vector3 v = handle - ring;
            return Turned(w, Quaternion.AngleAxis(Mathf.Asin(h / v.magnitude) * Mathf.Rad2Deg, Vector3.Cross(v, Vector3.up).normalized), ring);
        }

        static WandBoardFit.Wand Raised(WandBoardFit.Wand w, float h)
        {
            var pose = w.Pose;
            pose.P += new Vector3(0f, h, 0f);
            return new WandBoardFit.Wand { Role = w.Role, Pose = pose, HandleEnd = w.HandleEnd, Measured = w.Measured };
        }

        static float EndHeight(WandBoardFit.Wand w) => SteamVrSpace.PointOn(w.Pose, w.HandleEnd).y;

        // The usual lay on a floor sloping slopeDeg along the edge, rising from corner 1 to corner 4
        static (WandBoardFit.Wand at1, WandBoardFit.Wand at4, Vector3[] corners) OnSlope(float slopeDeg)
        {
            var (a1, a4, u) = Laid();
            Vector3 x = TowardBoard(u), about = Corner1;
            var q = Quaternion.AngleAxis(-slopeDeg, x);
            var corners = TrueCorners(Corner1, u, WandBoardFit.BoardThickness);
            for (int i = 0; i < 4; i++) corners[i] = about + q * (corners[i] - about);
            return (Turned(a1, q, about), Turned(a4, q, about), corners);
        }

        [Test]
        public void TheCarpetOf29NovemberPassesOnItsSlope()
        {
            var left = new SteamVrSpace.Device
            {
                R = new[] { 0.04506f, -0.2084f, -0.97701f, 0.03908f, 0.97762f, -0.20673f, 0.99822f, -0.02887f, 0.05219f },
                P = new Vector3(-0.282f, 0.1069f, -0.440f),
            };
            var right = new SteamVrSpace.Device
            {
                R = new[] { -0.01308f, 0.26429f, 0.96436f, -0.01183f, 0.96433f, -0.26444f, -0.99984f, -0.01487f, -0.00948f },
                P = new Vector3(0.154f, 0.0934f, -0.450f),
            };
            var l = WandBoardFit.Wand.Of("left", left, null);
            var rr = WandBoardFit.Wand.Of("right", right, null);
            Assert.Less((SteamVrSpace.PointOn(left, l.HandleEnd) - new Vector3(-0.4476f, 0.0573f, -0.4302f)).magnitude, 0.002f, "the left wand's handle end as read");
            Assert.Less((SteamVrSpace.PointOn(right, rr.HandleEnd) - new Vector3(0.320f, 0.034f, -0.4509f)).magnitude, 0.003f, "the right wand's handle end as read");

            var r = WandBoardFit.Fit(l, rr);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual("right", r.Corner1Wand);
            Assert.AreEqual("left", r.Corner4Wand);
            Assert.AreEqual("wands", r.SideFrom);
            Assert.AreEqual(1.74f, r.SlopeDeg, 0.02f, "the handle ends 2.33 cm apart in height over 0.766 m, corner 4 the higher");
            Assert.AreEqual(1.74f, r.TiltDeg, 0.02f);
            Assert.AreEqual(1.70f, r.PitchSlopeDeg, 0.02f, "half of 15.3 less 11.9 degrees: the same slope");
            Assert.Less(Mathf.Abs(r.AlikeM), 0.001f, $"both wands lie alike: {r.AlikeM * 1000f:0.00} mm");
            Assert.AreEqual(15.3f, r.PitchDeg[0], 0.05f);
            Assert.AreEqual(11.9f, r.PitchDeg[1], 0.05f);
            Assert.AreEqual(1.46f, r.CrossSlopeDeg, 0.05f, "the rolls' reading across, kept with the placement only");
            Assert.AreEqual(0.038f, r.FloorY, 0.001f);
            Assert.AreEqual("floor", r.Warned.Key, "SteamVR's floor 4 cm low is said, and does not block");
            StringAssert.Contains("floor slope 1.7°", r.Message);
            StringAssert.Contains("SteamVR's floor is on average 4 cm below the real floor at the board", r.Message);

            float end1 = EndHeight(rr), end4 = EndHeight(l), face = WandBoardFit.BoardThickness - WandBoardFit.HandleEndHeight;
            Assert.AreEqual(end1 + face, r.Corners[0].y, 0.001f);
            Assert.AreEqual(end4 + face, r.Corners[3].y, 0.001f);
            Assert.AreEqual(r.Corners[0].y, r.Corners[1].y, 1e-5f, "level across the edge");
            Assert.AreEqual(r.Corners[3].y, r.Corners[2].y, 1e-5f);
            Assert.AreEqual(WandBoardFit.Length, (r.Corners[3] - r.Corners[0]).magnitude, 1e-4f, "the board keeps its length on the slope");
            Assert.Less(Vector3.Angle(r.Rotation * Vector3.up, r.Corners[3] - r.Corners[0]), 0.01f, "the board's frame tilts with it");
            Assert.AreEqual(r.SlopeDeg, Vector3.Angle(r.Rotation * Vector3.forward, Vector3.down), 0.01f);
            Assert.Less((r.Rotation * new Vector3(WandBoardFit.Width, WandBoardFit.Length, 0f) + r.Origin - r.Corners[2]).magnitude, 1e-4f);
            Assert.IsTrue(BoardTouch.Fit(r.Corners, out _, out _, out float rms));
            Assert.Less(rms, 1e-4f, "the corners form the board exactly");

            var strict = WandBoardFit.Fit(l, rr, 1f);
            Assert.IsFalse(strict.Ok);
            Assert.AreEqual("slope", strict.Failed.Key);
            Assert.AreEqual("The floor slopes 1.7° under the wands, beyond the 1° limit: run SteamVR's Room Setup again if the floor is level, or raise the limit.", strict.Message);
            Assert.AreEqual(WandBoardFit.DefaultSlopeLimitDeg, WandBoardFit.Fit(l, rr, 0f).SlopeLimitDeg, "no limit set: the default");
            Assert.AreEqual(WandBoardFit.MaxSlopeLimitDeg, WandBoardFit.Fit(l, rr, 9f).SlopeLimitDeg);
            Assert.AreEqual(2, WandBoardFit.Fit(l, rr, 2f).SlopeLimitDeg);
            Assert.IsTrue(WandBoardFit.Fit(l, rr, 2f).Ok);

            var wands = (Dictionary<string, object>)((Dictionary<string, object>)MiniJson.Parse(WandBoardFit.Json(r, new System.DateTime(2026, 11, 29, 20, 0, 0))))["wands"];
            Assert.AreEqual(r.SlopeDeg, (double)wands["slope_deg"], 0.001);
            Assert.AreEqual(4.0, System.Convert.ToDouble(wands["slope_limit_deg"]), 1e-9);
            Assert.AreEqual(r.AlikeM, (double)wands["alike_m"], 1e-5);
            Assert.AreEqual(r.CrossSlopeDeg, (double)wands["cross_slope_deg_rolls"], 0.01);
        }

        [Test]
        public void ASlopedFloorPlacesTheBoardOnIt()
        {
            foreach (float slope in new[] { 1.74f, 3f, -2f })
            {
                var (a1, a4, truth) = OnSlope(slope);
                var r = WandBoardFit.Fit(a4, a1);
                Assert.IsTrue(r.Ok, $"{slope}°: {r.Message}");
                Assert.AreEqual(slope, r.SlopeDeg, 0.02f);
                Assert.AreEqual(slope, r.PitchSlopeDeg, 0.02f, "the pitches give the same slope");
                Assert.Less(Mathf.Abs(r.AlikeM), 0.0003f);
                AssertCorners(truth, r.Corners, 0.002f, $"on a {slope}° slope");
            }
            var (s1, s4, _) = OnSlope(4.5f);
            var steep = WandBoardFit.Fit(s1, s4);
            Assert.IsFalse(steep.Ok);
            Assert.AreEqual("slope", steep.Failed.Key);
            StringAssert.StartsWith("The floor slopes 4.5° under the wands, beyond the 4° limit", steep.Message);
            Assert.IsTrue(WandBoardFit.Fit(s1, s4, 5f).Ok);
        }

        [Test]
        public void AWandLyingOnSomethingIsRefusedAndNamed()
        {
            var (a1, a4, _) = Laid();
            var propped4 = Propped(a4, WandBoardFit.BoardThickness);
            Assert.AreEqual(WandBoardFit.BoardThickness, EndHeight(propped4) - EndHeight(a4), 0.0006f, "the handle end raised");
            var r = WandBoardFit.Fit(a1, propped4);
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("alike", r.Failed.Key);
            Assert.AreEqual("The wands do not lie alike: lift the wand at corner 4 off the board's edge or its strap, or the wand at corner 1 off the board.", r.Message);
            Assert.Less(r.TiltDeg, 0.5f, "the slope alone would not have told");

            r = WandBoardFit.Fit(Propped(a1, WandBoardFit.BoardThickness), a4);
            Assert.AreEqual("alike", r.Failed.Key);
            StringAssert.StartsWith("The wands do not lie alike: lift the wand at corner 1 off the board's edge", r.Message);

            foreach (float h in new[] { 0.005f, 0.010f })
            {
                r = WandBoardFit.Fit(a1, Raised(a4, h));
                Assert.IsFalse(r.Ok, $"{h * 1000f:0} mm");
                Assert.AreEqual("alike", r.Failed.Key);
                StringAssert.EndsWith("or the wand at corner 4 off the board.", r.Message);
            }

            var (t1, t4, _) = OnSlope(1.74f);
            r = WandBoardFit.Fit(t1, Propped(t4, WandBoardFit.BoardThickness));
            Assert.AreEqual("alike", r.Failed.Key);
            StringAssert.Contains("lift the wand at corner 4 off the board's edge", r.Message);

            // A crumb under a handle end is within the carpet's give
            Assert.IsTrue(WandBoardFit.Fit(a1, Propped(a4, 0.002f)).Ok);
        }

        [Test]
        public void TheSlopeLimitIsKeptInTheMenusSettings()
        {
            string file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "xre_main_menu_" + System.Guid.NewGuid().ToString("N") + ".json");
            MenuSettings.OverridePath = file;
            MenuSettings.Reload();
            try
            {
                Assert.AreEqual(WandBoardFit.DefaultSlopeLimitDeg, MenuSettings.SlopeLimitDeg, "4 degrees without the file");
                MenuSettings.StepSlopeLimit(1);
                Assert.AreEqual(5, MenuSettings.SlopeLimitDeg);
                Assert.IsTrue(System.IO.File.Exists(file), "kept at once");
                MenuSettings.StepSlopeLimit(5);
                Assert.AreEqual(WandBoardFit.MaxSlopeLimitDeg, MenuSettings.SlopeLimitDeg, "6 at most");
                MenuSettings.StepSlopeLimit(-20);
                Assert.AreEqual(WandBoardFit.MinSlopeLimitDeg, MenuSettings.SlopeLimitDeg, "1 at least");
                MenuSettings.StepSlopeLimit(2);
                MenuSettings.Reload();
                Assert.AreEqual(3, MenuSettings.SlopeLimitDeg, "read back from the file");
                Assert.IsFalse(MenuSettings.Current.calibrate_fallback_views, "the other setting kept");
                System.IO.File.WriteAllText(file, "{ \"calibrate_fallback_views\": false }");
                MenuSettings.Reload();
                Assert.AreEqual(WandBoardFit.DefaultSlopeLimitDeg, MenuSettings.SlopeLimitDeg, "a file without it: the default");
            }
            finally
            {
                MenuSettings.OverridePath = null;
                MenuSettings.Reload();
                if (System.IO.File.Exists(file)) System.IO.File.Delete(file);
            }
        }

        [Test]
        public void NotClearFromTheWandsCornerOneIsTheLeftWand()
        {
            Vector3 u = AlongEdge(Heading), x = TowardBoard(u);
            var l = Lying("left", Corner1, u, x, 0f);
            var rr = Lying("right", Corner1 + WandBoardFit.Length * u, -u, x, 0f);
            var r = WandBoardFit.Fit(rr, l);
            Assert.AreEqual("roles", r.SideFrom);
            Assert.AreEqual("left", r.Corner1Wand);
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("Press both wands flat against the edge, then calibrate again.", r.Message);
        }

        [Test]
        public void MeasuredHandleEndsAreUsedAndBringTheErrorDown()
        {
            var (a1, a4, u) = Laid();
            var model = WandBoardFit.Fit(a1, a4);
            Vector3 own = WandBoardFit.ModelHandleEnd + new Vector3(0f, 0f, 0.004f);
            var tips = new WandTips();
            tips.SetHandle(new WandTip { wand = "right", tip = new[] { own.x, own.y, own.z }, residual_mm = 1.2f });
            tips.SetHandle(new WandTip { wand = "left", tip = new[] { WandBoardFit.ModelHandleEnd.x, WandBoardFit.ModelHandleEnd.y, WandBoardFit.ModelHandleEnd.z } });
            var w1 = WandBoardFit.Wand.Of("right", a1.Pose, tips);
            var w4 = WandBoardFit.Wand.Of("left", a4.Pose, tips);
            Assert.IsTrue(w1.Measured);
            Assert.AreEqual(own, w1.HandleEnd);
            var measured = WandBoardFit.Fit(w1, w4);
            Assert.IsTrue(measured.Ok, measured.Message);
            Assert.IsTrue(measured.HandleEndsMeasured);
            Assert.Less(measured.ExpectedErrorCm, 1f);
            Assert.Less(measured.ExpectedErrorCm, model.ExpectedErrorCm);
            StringAssert.DoesNotContain("Measure each wand's handle end", measured.Message);
            Assert.IsNull(new WandTips().HandleOf("left"), "none measured");
        }

        [Test]
        public void LyingStillIsAveragedAndTheMessageGoesToTheService()
        {
            var (a1, a4, _) = Laid();
            var poses = new List<SteamVrSpace.Device>();
            for (int i = 0; i < 20; i++)
            {
                var jitter = Quaternion.Euler(0.1f * Mathf.Sin(i), 0.1f * Mathf.Cos(i), 0f);
                var R = (float[])a1.Pose.R.Clone();
                Vector3 cx = jitter * new Vector3(R[0], R[3], R[6]), cy = jitter * new Vector3(R[1], R[4], R[7]), cz = jitter * new Vector3(R[2], R[5], R[8]);
                poses.Add(new SteamVrSpace.Device
                {
                    P = a1.Pose.P + 0.0008f * new Vector3(Mathf.Sin(i * 1.7f), 0f, Mathf.Cos(i * 2.3f)),
                    R = new[] { cx.x, cy.x, cz.x, cx.y, cy.y, cz.y, cx.z, cy.z, cz.z },
                });
            }
            Assert.IsTrue(WandBoardFit.Rest(poses, out var mean, out float metres, out float degrees));
            Assert.IsTrue(WandBoardFit.Still(metres, degrees), $"{metres * 1000f:0.0} mm, {degrees:0.00}°");
            Assert.Less((mean.P - a1.Pose.P).magnitude, 0.001f);
            Assert.Less(SteamVrSpace.AngleBetween(mean.R, a1.Pose.R), 0.1f);
            poses.Add(new SteamVrSpace.Device { P = a1.Pose.P + new Vector3(0.02f, 0f, 0f), R = a1.Pose.R });
            WandBoardFit.Rest(poses, out _, out metres, out degrees);
            Assert.IsFalse(WandBoardFit.Still(metres, degrees), "moved 2 cm");
            Assert.IsFalse(WandBoardFit.Rest(poses.GetRange(0, 2), out _, out _, out _), "too few readings");

            var rest = new Dictionary<string, SteamVrSpace.Device> { { "right", mean }, { "left", a4.Pose } };
            var r = WandBoardFit.Fit(rest, new WandTips());
            Assert.IsTrue(r.Ok, r.Message);
            string json = WandBoardFit.Json(r, new System.DateTime(2026, 11, 26, 3, 0, 0));
            var root = MiniJson.Parse(json) as Dictionary<string, object>;
            Assert.IsNotNull(root, json);
            Assert.AreEqual("wands", root["by"]);
            Assert.AreEqual(4, ((List<object>)root["corners"]).Count);
            Assert.AreEqual(3, ((List<object>)root["board_R"]).Count);
            Assert.AreEqual("2026-11-26 03:00:00", root["time"]);
            var wands = (Dictionary<string, object>)root["wands"];
            Assert.AreEqual("right", wands["corner1"]);
            Assert.AreEqual("model", wands["handle_ends"]);
            Assert.AreEqual(r.ExpectedErrorCm / 100.0, (double)root["expected_error_m"], 1e-4);
        }
    }
}
