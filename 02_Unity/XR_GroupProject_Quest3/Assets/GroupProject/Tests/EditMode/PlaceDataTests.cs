using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // Tests placement data on the Place object page: per-camera markers, clearance and requests
    public class PlaceDataTests
    {
        const string Answer = "{\"best\": {\"map_xy\": [-0.8, 1.8], \"yaw_deg\": 180, \"cameras\": 3, \"reads\": 9, \"clear\": false,"
            + "\"seen_by\": [{\"name\": \"Kinect colour\", \"index\": 1, \"markers\": [107, 108, 109]}]},"
            + "\"cameras\": [{\"name\": \"Kinect colour\", \"index\": 1, \"map_xy\": [0, 0], \"facing_deg\": 0, \"size\": [1920, 1080]}],"
            + "\"now\": {\"state\": \"tracked\", \"map_xy\": [-0.6, 2.2], \"yaw_deg\": 150, \"cameras\": 2, \"reads\": 3, \"seen\": [107, 109],"
            + "\"seen_by\": [{\"name\": \"Kinect colour\", \"index\": 1, \"markers\": [107, 109], \"px\": [41.2, 38.0]},"
            + "{\"name\": \"Galaxy Note9\", \"index\": 3, \"markers\": [109], \"px\": [30.0]}]}}";

        [Test]
        public void TheMarkersEachCameraReadsNowAreRead()
        {
            var v = BoxPlacementView.Parse(Answer);
            Assert.IsTrue(v.Now.PerCamera);
            Assert.AreEqual(2, v.Now.Cameras, "the cameras now are the ones in seen_by");
            Assert.AreEqual(3, v.Now.Reads);
            CollectionAssert.AreEqual(new[] { 107, 109 }, v.Now.SeenBy[1]);
            CollectionAssert.AreEqual(new[] { 109 }, v.Now.SeenBy[3]);
            Assert.IsFalse(v.Now.SeenBy.ContainsKey(2));
            Assert.IsFalse(v.Best.Clear, "no spot 30 cm clear");
            CollectionAssert.AreEqual(new[] { 107, 108, 109 }, v.Best.SeenBy[1]);
        }

        [Test]
        public void TheHeadlineTheLineAndTheTilesCountOneNow()
        {
            var v = BoxPlacementView.Parse("{\"best\": {\"map_xy\": [-0.5, 1.65], \"yaw_deg\": 135, \"cameras\": 3, \"reads\": 15},"
                + "\"cameras\": [{\"name\": \"Kinect colour\", \"index\": 1, \"map_xy\": [0, 0], \"facing_deg\": 0, \"size\": [1920, 1080]},"
                + "{\"name\": \"i phone 13 promax\", \"index\": 2, \"map_xy\": [1.5, 3.5], \"facing_deg\": 200, \"size\": [540, 720]},"
                + "{\"name\": \"Galaxy Note9\", \"index\": 3, \"map_xy\": [-1.5, 3.5], \"facing_deg\": 160, \"size\": [540, 720]}],"
                + "\"now\": {\"state\": \"held\", \"map_xy\": [0.34, 2.08], \"yaw_deg\": 41, \"cameras\": 2, \"seen\": [], \"reads\": 10,"
                + "\"seen_by\": [{\"name\": \"Kinect colour\", \"index\": 1, \"markers\": [120, 121, 122, 126, 127]},"
                + "{\"name\": \"Galaxy Note9\", \"index\": 3, \"markers\": [123, 124, 125, 126, 127]}],"
                + "\"to_best_m\": 0.92, \"turn_deg\": 96}}");
            Assert.AreEqual(10, v.Now.ReadCount, "the reads of seen_by, not the pose's markers");
            var a = PlaceGuide.Advise(v, null, 3);
            Assert.AreEqual("Seen by 2 cameras", a.Headline);
            Assert.AreEqual("2 of 3 cameras", a.SeenChip);
            Assert.AreEqual("10 markers read in all. On the spot: 15, and larger.", a.Line);
            Assert.AreEqual("5 markers", PlaceGuide.Tile(v, 1, null).chip);
            Assert.AreEqual("Not in view", PlaceGuide.Tile(v, 2, null).chip);
            Assert.AreEqual("5 markers", PlaceGuide.Tile(v, 3, null).chip);
            var old = BoxPlacementView.Parse("{\"best\": {\"map_xy\": [0, 1], \"reads\": 6}, \"now\": {\"state\": \"tracked\", \"map_xy\": [0.5, 1], \"cameras\": 1, \"seen\": [107, 109]}}");
            Assert.AreEqual(2, old.Now.ReadCount);
        }

        [Test]
        public void AnAnswerWithoutTheNewFieldsReadsAsBefore()
        {
            var v = BoxPlacementView.Parse("{\"best\": {\"map_xy\": [0, 1]}, \"now\": {\"state\": \"tracked\", \"map_xy\": [0, 1], \"cameras\": 2}}");
            Assert.IsTrue(v.Best.Clear, "clear unless told otherwise");
            Assert.IsFalse(v.Now.PerCamera);
            Assert.AreEqual(2, v.Now.Cameras);
            Assert.IsFalse(PlaceGuide.Tile(v, 1, null).shown, "no chip and no footer without a count per camera");
        }

        [Test]
        public void ATileCountsWhatItsCameraReadsNow()
        {
            var v = BoxPlacementView.Parse(Answer);
            var kinect = PlaceGuide.Tile(v, 1, null);
            Assert.IsTrue(kinect.shown);
            Assert.AreEqual("2 markers", kinect.chip);
            Assert.AreEqual(UiTone.Safe, kinect.tone);
            Assert.AreEqual("Reads 107 and 109", kinect.footer, "the codes when the object's sides are not known");
            var phone = PlaceGuide.Tile(v, 3, null);
            Assert.AreEqual("1 marker", phone.chip);
            Assert.AreEqual(UiTone.Caution, phone.tone);
            var none = PlaceGuide.Tile(v, 2, null);
            Assert.IsTrue(none.shown);
            Assert.AreEqual("Not in view", none.chip);
            Assert.AreEqual("", none.footer);
        }

        [Test]
        public void PlacementIsAskedWithTheBoundaryAndStandInMapMetres()
        {
            var keep = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
                var corners = new List<Vector2> { new Vector2(-1.504f, 0.6f), new Vector2(1.5f, 0.6f), new Vector2(1.5f, 3.6f), new Vector2(-1.5f, 3.6f) };
                Assert.AreEqual("&boundary=-1.50,0.60;1.50,0.60;1.50,3.60;-1.50,3.60&stand=0.00,4.20", BoxPlacementView.Query(corners, new Vector2(0f, 4.2f)));
                Assert.AreEqual("&stand=0.25,1.00", BoxPlacementView.Query(new List<Vector2>(), new Vector2(0.249f, 1f)), "no boundary with fewer than 3 corners");
                Assert.AreEqual("", BoxPlacementView.Query(null, null));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = keep;
            }
        }

        [Test]
        public void AMarkersCornersLandOnTheTileFromTheServedPicturesWidth()
        {
            var q = BoxPlacementView.MarkInTile(new[] { 960f, 540f, 1920f, 540f, 1920f, 1080f, 960f, 1080f }, 1920f, 480, 270, 286f, 161f);
            Assert.AreEqual(4, q.Count);
            float k = Mathf.Min(286f / 480f, 161f / 270f), ox = (286f - 480f * k) / 2f, oy = (161f - 270f * k) / 2f;
            Assert.AreEqual(ox + 240f * k, q[0].x, 1e-3f);
            Assert.AreEqual(oy + 135f * k, q[0].y, 1e-3f);
            Assert.AreEqual(ox + 480f * k, q[2].x, 1e-3f, "the picture's right edge at the tile's");
            Assert.IsNull(BoxPlacementView.MarkInTile(new[] { 1f, 2f }, 1920f, 480, 270, 286f, 161f), "fewer than 4 corners");
        }
    }
}
