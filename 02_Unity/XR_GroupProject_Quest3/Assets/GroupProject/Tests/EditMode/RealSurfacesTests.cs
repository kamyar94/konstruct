using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // The real room's surfaces for standing a figure on a table in the AR mode
    public class RealSurfacesTests
    {
        [TearDown]
        public void After() => RealSurfaces.Reset();

        static Vector3[] Rect(float x0, float z0, float x1, float z1, float y) =>
            new[] { new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1) };

        [Test]
        public void ATableIsASurfaceAndSpecksWallsAndTheFloorAreNot()
        {
            var table = RealSurfaces.FromCorners(Rect(1f, 2f, 2.2f, 2.8f, 0.74f), "table", 0f);
            Assert.IsNotNull(table);
            Assert.AreEqual("table", table.Label);
            Assert.AreEqual(0.74f, table.Height, 1e-5f);
            Assert.AreEqual(1.2f, table.Size.x, 1e-4f);
            Assert.AreEqual(0.8f, table.Size.y, 1e-4f);
            Assert.IsNull(RealSurfaces.FromCorners(Rect(1f, 2f, 1.28f, 2.8f, 0.74f), "table", 0f), "under 30 cm across");
            Assert.AreEqual(0.74f, table.Above, 1e-5f);
            Assert.AreEqual("Table \u00B7 74 cm", table.Tag);
            Assert.IsNull(RealSurfaces.FromCorners(Rect(1f, 2f, 2f, 3f, 0.02f), "surface", 0f), "the floor itself");
            Assert.IsNull(RealSurfaces.FromCorners(Rect(1f, 2f, 2f, 3f, 2.4f), "surface", 0f), "out of reach");
            var wall = new[] { new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 2, 0), new Vector3(0, 2, 0) };
            Assert.IsNull(RealSurfaces.FromCorners(wall, "surface", 0f), "upright");
            float t12 = Mathf.Tan(12f * Mathf.Deg2Rad), t5 = Mathf.Tan(5f * Mathf.Deg2Rad);
            var tilted = new[] { new Vector3(0, 0.7f, 0), new Vector3(1, 0.7f + t12, 0), new Vector3(1, 0.7f + t12, 1), new Vector3(0, 0.7f, 1) };
            Assert.IsNull(RealSurfaces.FromCorners(tilted, "table", 0f));
            var slight = new[] { new Vector3(0, 0.7f, 0), new Vector3(1, 0.7f + t5, 0), new Vector3(1, 0.7f + t5, 1), new Vector3(0, 0.7f, 1) };
            var s = RealSurfaces.FromCorners(slight, "table", 0f);
            Assert.IsNotNull(s);
            foreach (var p in s.Outline) Assert.AreEqual(s.Height, p.y, 1e-5f);
            Assert.IsNotNull(RealSurfaces.FromCorners(Rect(0f, 0f, 1f, 1f, 1.24f), "table", 0.5f));
        }

        [Test]
        public void ARayLandsOnTheNearestSurfaceInsideItsOutline()
        {
            var table = RealSurfaces.FromCorners(Rect(1f, 2f, 2f, 3f, 0.75f), "table", 0f);
            var shelf = RealSurfaces.FromCorners(Rect(1f, 2f, 2f, 3f, 0.40f), "shelf", 0f);
            RealSurfaces.Set(new List<RealSurfaces.Surface> { shelf, table }, RealSurfaces.ScanState.Ready, "room scan");
            var eye = new Vector3(0f, 1.6f, 0f);
            Assert.IsTrue(RealSurfaces.TryHit(new Ray(eye, new Vector3(1.5f, 0.75f, 2.5f) - eye), 10f, out var hit, out var s));
            Assert.AreEqual("table", s.Label, "the top one, nearer along the ray");
            Assert.AreEqual(1.5f, hit.x, 1e-4f);
            Assert.AreEqual(0.75f, hit.y, 1e-4f);
            Assert.AreEqual(2.5f, hit.z, 1e-4f);
            Assert.IsFalse(RealSurfaces.TryHit(new Ray(eye, new Vector3(3f, 0.75f, 2.5f) - eye), 10f, out _, out _), "beside the table");
            Assert.IsFalse(RealSurfaces.TryHit(new Ray(eye, Vector3.up), 10f, out _, out _), "pointing up");
            Assert.IsFalse(RealSurfaces.TryHit(new Ray(new Vector3(1.5f, 0.2f, 2.5f), Vector3.up), 10f, out _, out _), "from under the table");
            Assert.IsFalse(RealSurfaces.TryHit(new Ray(eye, new Vector3(1.5f, 0.75f, 2.5f) - eye), 1f, out _, out _), "too far for the ray");
            Assert.IsTrue(RealSurfaces.Inside(table.Outline, 1.01f, 2.99f));
            Assert.IsFalse(RealSurfaces.Inside(table.Outline, 0.99f, 2.5f));
        }

        [Test]
        public void TheLineSaysWhatToDoWithoutAScan()
        {
            Assert.AreEqual("", RealSurfaces.Line);
            int v = RealSurfaces.Version;
            RealSurfaces.SetState(RealSurfaces.ScanState.NoScan);
            Assert.Greater(RealSurfaces.Version, v);
            StringAssert.Contains("Settings \u2192 Physical space \u2192 Space setup", RealSurfaces.Line);
            Assert.AreEqual(RealSurfaces.OnlyFloorCarrying, RealSurfaces.OnlyFloorLine);
            Assert.AreEqual("Only the floor: the headset has no room scan", RealSurfaces.OnlyFloorLine);
            Assert.AreEqual(RealSurfaces.NoScanSteps, RealSurfaces.NoSurfaceSteps);
            RealSurfaces.Refused = true;
            StringAssert.Contains("Allow spatial data for the trainer", RealSurfaces.NoSurfaceSteps);
            RealSurfaces.Refused = false;
            RealSurfaces.SetState(RealSurfaces.ScanState.NoSurfaces);
            StringAssert.Contains("add the table", RealSurfaces.Line);
            Assert.AreEqual(RealSurfaces.OnlyFloorNoSurface, RealSurfaces.OnlyFloorLine);
            RealSurfaces.SetState(RealSurfaces.ScanState.Ready);
            Assert.AreEqual("", RealSurfaces.Line);
            Assert.IsFalse(RealSurfaces.Offered, "no surfaces, only the floor");
            foreach (var line in new[] { RealSurfaces.NoScanLine, RealSurfaces.NoSurfacesLine, RealSurfaces.HoverHint, RealSurfaces.AllowSpatialData })
                Assert.IsFalse(line.Contains("TODO"), line);
        }

        [Test]
        public void TheDesignsWordsForATable()
        {
            var table = RealSurfaces.FromCorners(Rect(1f, 2f, 2.2f, 2.8f, 0.74f), "table", 0f);
            var shelf = RealSurfaces.FromCorners(Rect(3f, 2f, 3.6f, 2.4f, 0.92f), "shelf", 0f);
            var other = RealSurfaces.FromCorners(Rect(3f, 3f, 3.6f, 3.4f, 0.45f), "surface", 0f);
            Assert.AreEqual("Pinch and move: onto the floor or a table", RealSurfaces.HoverHint);
            Assert.AreEqual("Let go to put it on the table", RealSurfaces.LetGoLine(table));
            Assert.AreEqual("Let go to put it on the shelf", RealSurfaces.LetGoLine(shelf));
            Assert.AreEqual("Let go to put it on the floor", RealSurfaces.LetGoLine(null));
            Assert.AreEqual("On the table \u00B7 74 cm", RealSurfaces.OnLine(table));
            Assert.AreEqual("Shelf \u00B7 92 cm", shelf.Tag);
            Assert.AreEqual("Surface \u00B7 45 cm", other.Tag);
            Assert.AreEqual("The table isn't where it was: back on the floor.", RealSurfaces.GoneLine("table"));
        }

        [Test]
        public void TheDiscLandsInsideTheEdgeOrCentredOnANarrowTop()
        {
            var table = RealSurfaces.FromCorners(Rect(1f, 2f, 2.2f, 2.8f, 0.74f), "table", 0f);
            var at = RealSurfaces.KeepInside(table, new Vector3(1.05f, 0.74f, 2.02f), 0.3f);
            Assert.AreEqual(1.3f, at.x, 1e-4f);
            Assert.AreEqual(2.3f, at.z, 1e-4f);
            Assert.AreEqual(0.74f, at.y, 1e-5f);
            at = RealSurfaces.KeepInside(table, new Vector3(1.6f, 0.74f, 2.4f), 0.3f);
            Assert.AreEqual(1.6f, at.x, 1e-4f);
            Assert.AreEqual(2.4f, at.z, 1e-4f);
            var shelf = RealSurfaces.FromCorners(Rect(3f, 2f, 4.5f, 2.4f, 0.92f), "shelf", 0f);
            at = RealSurfaces.KeepInside(shelf, new Vector3(3.1f, 0.92f, 2.05f), 0.3f);
            Assert.AreEqual(3.3f, at.x, 1e-4f);
            Assert.AreEqual(2.2f, at.z, 1e-4f, "centred across the narrow side");
            var q = Quaternion.Euler(0f, 30f, 0f);
            var turned = new Vector3[4];
            var local = Rect(0f, 0f, 1.2f, 0.8f, 0.74f);
            for (int i = 0; i < 4; i++) turned[i] = q * local[i] + new Vector3(5f, 0f, 5f);
            var t = RealSurfaces.FromCorners(turned, "table", 0f);
            at = RealSurfaces.KeepInside(t, turned[0], 0.3f);
            var back = Quaternion.Inverse(q) * (at - new Vector3(5f, 0f, 5f));
            Assert.AreEqual(0.3f, back.x, 1e-3f);
            Assert.AreEqual(0.3f, back.z, 1e-3f);
        }

        [Test]
        public void AKeptPlaceFindsItsSurfaceWithinFiveCentimetres()
        {
            var table = RealSurfaces.FromCorners(Rect(1f, 2f, 2.2f, 2.8f, 0.74f), "table", 0f);
            RealSurfaces.Set(new List<RealSurfaces.Surface> { table }, RealSurfaces.ScanState.Ready, "room scan");
            Assert.AreSame(table, RealSurfaces.Under(new Vector3(1.5f, 0.8f, 2.5f), 0.76f));
            Assert.IsNull(RealSurfaces.Under(new Vector3(1.5f, 0.8f, 2.5f), 0.66f), "moved down 8 cm: not the same surface");
            Assert.IsNull(RealSurfaces.Under(new Vector3(3.5f, 0.8f, 2.5f), 0.74f), "not over it");
            Assert.IsTrue(RealSurfaces.Offered);
        }

        [Test]
        public void AnUnlabelledPlaneAtATablesHeightIsATable()
        {
            var t = RealSurfaces.FromCorners(Rect(1f, 2f, 2.2f, 2.8f, 0.74f), "surface", 0f);
            Assert.AreEqual("table", t.Label);
            Assert.AreEqual("Table \u00B7 74 cm", t.Tag);
            Assert.AreEqual("table", RealSurfaces.FromCorners(Rect(1f, 2f, 2.2f, 2.8f, 0.95f), null, 0f).Label, "a counter's height, no label");
            Assert.AreEqual("surface", RealSurfaces.FromCorners(Rect(1f, 2f, 2.2f, 2.8f, 0.45f), "surface", 0f).Label, "a coffee table's height");
            Assert.AreEqual("surface", RealSurfaces.FromCorners(Rect(1f, 2f, 2.2f, 2.8f, 1.30f), "surface", 0f).Label, "above a table's height");
            Assert.AreEqual("surface", RealSurfaces.FromCorners(Rect(1f, 2f, 2.2f, 2.35f, 0.74f), "surface", 0f).Label, "35 cm deep: a shelf board");
            Assert.AreEqual("shelf", RealSurfaces.FromCorners(Rect(1f, 2f, 2.2f, 2.8f, 0.74f), "shelf", 0f).Label, "its own label kept");
            Assert.AreEqual("couch", RealSurfaces.LabelFor("couch", 0.74f, 1f, 1f));
        }
    }
}
