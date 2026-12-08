using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // Tests the laptop parts of surface placing: room scan dot, Virtual hall block, bottom bar line
    public class SurfacePlacingTests
    {
        [Test]
        public void TheLaptopsViewLeavesTheSurfaceOverlayToTheHeadset()
        {
            int mask = LaptopView.SpectatorMask(~0);
            Assert.AreEqual(0, mask & (1 << RealSurfacesView.Layer), "the real room's surface overlay: the headset's eyes only");
            Assert.AreEqual(0, mask & (1 << 5), "not the screen's own interface");
            Assert.AreNotEqual(0, mask & (1 << BodyOverlay.SelfLayer), "the grey blocks under figures on tables stay in the Virtual hall");
            Assert.AreNotEqual(0, mask & 1, "the hall itself");
        }

        [Test]
        public void TheRoomScanDotNeverBlocks()
        {
            Assert.AreEqual(("Room scan · no table", UiTone.Resting, RealSurfaces.NoSurfacesLine), MainMenu.RoomScanDot(RealSurfaces.ScanState.NoSurfaces, false),
                "read with no table: grey, and how to add one");
            var none = MainMenu.RoomScanDot(RealSurfaces.ScanState.NoScan, false);
            Assert.AreEqual("No room scan", none.words);
            Assert.AreEqual(UiTone.Resting, none.tone, "grey: never amber, never a fix");
            Assert.AreEqual(RealSurfaces.RoomScanDotLine, none.line);
            Assert.AreEqual(RealSurfaces.AllowSpatialData, MainMenu.RoomScanDot(RealSurfaces.ScanState.Unavailable, true).line, "spatial data refused: how to allow it");
            Assert.AreEqual(("Room scan", UiTone.Resting, ""), MainMenu.RoomScanDot(RealSurfaces.ScanState.Unknown, false), "nothing to say yet");
            Assert.AreEqual(("Reading the room scan", UiTone.Accent, ""), MainMenu.RoomScanDot(RealSurfaces.ScanState.Loading, false), "being read: cyan, pulsing");
            Assert.AreEqual(("Reading the room scan", UiTone.Accent, RealSurfaces.RoomScanNotAnsweringLine), MainMenu.RoomScanDot(RealSurfaces.ScanState.Loading, false, true, 1),
                "from the first try not answered: still being read, with what to check");
            Assert.AreEqual(("Reading the room scan", UiTone.Accent, RealSurfaces.RoomScanNotAnsweringLine), MainMenu.RoomScanDot(RealSurfaces.ScanState.Loading, false, true, 6));
            Assert.AreEqual(("No room scan", UiTone.Resting, RealSurfaces.RoomScanDotLine), MainMenu.RoomScanDot(RealSurfaces.ScanState.Unavailable, false), "the read failed: no scan");
            Assert.AreEqual(RealSurfaces.AllowSpatialData, MainMenu.RoomScanDot(RealSurfaces.ScanState.Loading, true, true, 5).line, "refused: how to allow it, first");
            Assert.AreEqual("Room scan · no table", MainMenu.RoomScanDot(RealSurfaces.ScanState.Ready, false, false, 0, new RealSurfaces.Surface[0]).words);
        }

        [Test]
        public void TheBlockIsTheSurfacesSizeAndHeight()
        {
            var mesh = new Mesh();
            var outline = new[] { new Vector3(0f, 0.74f, 0f), new Vector3(1.2f, 0.74f, 0f), new Vector3(1.2f, 0.74f, 0.6f), new Vector3(0f, 0.74f, 0.6f) };
            SurfaceBlocks.BuildPrism(mesh, outline, 0.74f, 0f);
            Assert.AreEqual(2, mesh.subMeshCount, "the top and the sides");
            Assert.AreEqual(new Vector3(0.6f, 0.37f, 0.3f), mesh.bounds.center);
            Assert.AreEqual(new Vector3(1.2f, 0.74f, 0.6f), mesh.bounds.size, "from the floor to the table's top, the table's size");
            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void TheBottomBarSaysWhereItWasPlaced()
        {
            MainMenu.OnPlaced(null, "placed on the table");
            Assert.AreEqual("The figure placed on the table.", MainMenu.PlacedLine);
            MainMenu.OnPlaced(null, "back on the floor");
            Assert.AreEqual("The figure back on the floor.", MainMenu.PlacedLine);
        }
    }
}
