using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using L = XRE.GroupProject.TrainingRoomLayout;

namespace XRE.GroupProject.Tests
{
    // The training hall and the real testing space
    public class EnvironmentTests
    {
        static List<Vector3> Boundary => RealRoom.BoundaryScene();

        [Test]
        public void TrackingSpaceMapsOntoTheSceneFrameAsMeasured()
        {
            Vector3 p1 = RealRoom.TrackingToScene(RealRoom.BoundaryTracking[0]);
            Assert.AreEqual(-0.853f, p1.x, 0.003f);
            Assert.AreEqual(1.691f, p1.z, 0.003f);
            Vector3 kinect = RealRoom.TrackingToScene(RealRoom.KinectTracking);
            Assert.AreEqual(-StandSpot.DefaultSide, kinect.x, 0.02f, "the Kinect ahead, the STAND 0.17 m to its left");
            Assert.AreEqual(StandSpot.DefaultDistance, kinect.z, 0.02f, "at the STAND distance");
            Assert.AreEqual(1.42f, kinect.y, 0.02f, "at its height");
            Assert.Less(RealRoom.TrackingToScene(RealRoom.StandInTracking).magnitude, 1e-5f);
            Assert.Less((RealRoom.SceneToTracking(RealRoom.TrackingToScene(RealRoom.KinectTracking)) - RealRoom.KinectTracking).magnitude, 1e-5f);
            Assert.AreEqual(TrainingRoomLayout.KinectSpot.x, kinect.x, 0.02f, "the virtual Kinect stands where the real one does");
            Assert.AreEqual(TrainingRoomLayout.KinectSpot.z, kinect.z, 0.02f);
            var rig = new GameObject("Rig Test");
            try
            {
                rig.transform.SetPositionAndRotation(RealRoom.OriginInScene, RealRoom.OriginRotationInScene);
                Assert.Less((rig.transform.TransformPoint(RealRoom.KinectTracking) - kinect).magnitude, 1e-4f);
            }
            finally { Object.DestroyImmediate(rig); }
        }

        [Test]
        public void WalkableAreaHasTheMeasuredSize()
        {
            Assert.AreEqual(4.57f, RealRoom.SignedArea(Boundary), 0.05f, "counter-clockwise, 4.57 square metres (2026-11-24)");
            Assert.IsTrue(RealRoom.Contains(Boundary, Vector3.zero), "the STAND spot is on the real floor");
            Assert.Greater(RealRoom.DistanceToEdge(Boundary, Vector3.zero), 0.6f, "the STAND spot well inside it, room to step on every side");
            Assert.IsFalse(RealRoom.Contains(Boundary, TrainingRoomLayout.KinectSpot), "the Kinect is past the front edge");
        }

        const string Chaperone = @"{
  ""jsonid"" : ""chaperone_info"",
  ""universes"" : [
    { ""collision_bounds"" : [ [ [ 0, 0, 0 ], [ 0, 2.43, 0 ], [ 9, 2.43, 0 ], [ 9, 0, 0 ] ] ],
      ""play_area"" : [ 2, 1 ], ""time"" : ""Mon Nov  2 10:00:00 2026"", ""universeID"" : ""1"" },
    { ""collision_bounds"" : [
        [ [ -1.17539799, 0, 0.644631147 ], [ -1.17539799, 2.43000007, 0.644631147 ], [ -0.756511331, 2.43000007, 1.01775348 ], [ -0.756511331, 0, 1.01775348 ] ],
        [ [ -0.756511331, 0, 1.01775348 ], [ -0.756511331, 2.43000007, 1.01775348 ], [ 1.1569711, 2.43000007, 0.849278748 ], [ 1.1569711, 0, 0.849278748 ] ],
        [ [ 1.1569711, 0, 0.849278748 ], [ 1.1569711, 2.43, 0.849278748 ], [ 1.26, 2.43, 0.756 ], [ 1.26, 0, 0.756 ] ],
        [ [ 1.26, 0, 0.756 ], [ 1.26, 2.43, 0.756 ], [ 1.158, 2.43, -0.706 ], [ 1.158, 0, -0.706 ] ],
        [ [ 1.158, 0, -0.706 ], [ 1.158, 2.43, -0.706 ], [ 0.723, 2.43, -0.981 ], [ 0.723, 0, -0.981 ] ],
        [ [ 0.723, 0, -0.981 ], [ 0.723, 2.43, -0.981 ], [ -1.206, 2.43, -0.749 ], [ -1.206, 0, -0.749 ] ],
        [ [ -1.206, 0, -0.749 ], [ -1.206, 2.43, -0.749 ], [ -1.17539799, 2.43, 0.644631147 ], [ -1.17539799, 0, 0.644631147 ] ] ],
      ""play_area"" : [ 2.10000038, 1.50000048 ],
      ""standing"" : { ""translation"" : [ -0.0537521839, 2.30899692, 2.15093374 ], ""yaw"" : -0.715585232 },
      ""time"" : ""Thu Nov 12 01:45:02 2026"", ""universeID"" : ""1765262908"" }
  ],
  ""version"" : 5
}";

        [Test]
        public void ReadsTheNewestBoundaryFromTheRoomSetup()
        {
            List<Vector3> corners = RealRoom.ParseBoundary(Chaperone);
            Assert.IsNotNull(corners);
            Assert.AreEqual(7, corners.Count, "one floor corner per wall");
            var want = new[]
            {
                new Vector2(-1.175f, -0.645f), new Vector2(-0.757f, -1.018f), new Vector2(1.157f, -0.849f), new Vector2(1.260f, -0.756f),
                new Vector2(1.158f, 0.706f), new Vector2(0.723f, 0.981f), new Vector2(-1.206f, 0.749f),
            };
            for (int i = 0; i < 7; i++)
            {
                Assert.AreEqual(want[i].x, corners[i].x, 0.002f, $"corner {i + 1} x");
                Assert.AreEqual(want[i].y, corners[i].z, 0.002f, $"corner {i + 1} z, turned round into tracking space");
                Assert.AreEqual(0f, corners[i].y);
            }
        }

        [Test]
        public void UnreadableRoomSetupGivesNoBoundary()
        {
            Assert.IsNull(RealRoom.ParseBoundary(null));
            Assert.IsNull(RealRoom.ParseBoundary("not json"));
            Assert.IsNull(RealRoom.ParseBoundary("{\"universes\": []}"));
            Assert.IsNull(RealRoom.ParseBoundary("{\"universes\": [{\"collision_bounds\": [[[0,0,0],[0,2,0],[0.1,2,0],[0.1,0,0]]]}]}"), "fewer than three corners");
        }

        [Test]
        public void ReadsSteamVrTimes()
        {
            Assert.AreEqual(new System.DateTime(2026, 11, 12, 1, 45, 2), RealRoom.ParseTime("Thu Nov 12 01:45:02 2026"));
            Assert.AreEqual(new System.DateTime(2026, 11, 2, 10, 0, 0), RealRoom.ParseTime("Mon Nov  2 10:00:00 2026"));
            Assert.AreEqual(System.DateTime.MinValue, RealRoom.ParseTime("yesterday"));
        }

        [Test]
        public void MiniJsonReadsNestedValues()
        {
            var d = MiniJson.Parse("{\"a\": [1, -2.5e1, [true, null]], \"b\": \"x\\\"y\\u0041\"}") as Dictionary<string, object>;
            Assert.IsNotNull(d);
            var a = (List<object>)d["a"];
            Assert.AreEqual(1.0, a[0]);
            Assert.AreEqual(-25.0, a[1]);
            Assert.AreEqual(true, ((List<object>)a[2])[0]);
            Assert.IsNull(((List<object>)a[2])[1]);
            Assert.AreEqual("x\"yA", d["b"]);
            Assert.IsNull(MiniJson.Parse("{\"a\": [1, 2}"));
            Assert.IsNull(MiniJson.Parse("[1] trailing"));
        }

        static float FromStand(Vector3 p) => new Vector2(p.x, p.z).magnitude;

        [Test]
        public void PlayAreaLandsInsideTheClearRingAfterAnyRecentre()
        {
            Assert.AreEqual(3.2f, L.ClearRing, 1e-4f);
            Assert.AreEqual(4.8f, L.WalkInRing, 1e-4f);
            Assert.AreEqual(2.5f, L.PlayArea.x, 1e-4f, "SteamVR's play area, across");
            Assert.AreEqual(1.9f, L.PlayArea.y, 1e-4f, "and along");
            var spots = L.StandingSpots();
            Assert.AreEqual(5, spots.Length, "the middle and the four corners");
            var pieces = L.FloorPieces();
            float widest = 0f;
            foreach (Vector2 spot in spots)
                for (int k = 0; k < 8; k++)
                {
                    float heading = 45f * k;
                    Vector3[] area = L.PlayAreaCorners(spot, heading);
                    string where = $"standing at {spot}, turned {heading} degrees";
                    Assert.AreEqual(L.PlayArea.x * L.PlayArea.y, RealRoom.SignedArea(area), 1e-3f, where + ": counter-clockwise, the play area's size");
                    Assert.IsTrue(RealRoom.Contains(area, Vector3.zero), where + ": the STAND mark is on the play area");
                    foreach (var c in area)
                    {
                        widest = Mathf.Max(widest, FromStand(c));
                        Assert.Less(FromStand(c), L.ClearRing, $"{where}: the corner {c} inside the clear ring");
                    }
                    foreach (var p in pieces)
                        Assert.Greater(L.Clearance(p.Corners(), area), 0f, $"{where}: {p.Name} off the play area");
                }
            Assert.Greater(widest, 2.7f, "standing at a corner puts the far corner near the ring");
        }

        // The hall's props, the rack and the columns stand in the hall band
        [Test]
        public void HallPiecesStandBeyondTheWalkInRing()
        {
            var hall = L.HallPieces();
            Assert.AreEqual(L.Props.Count(p => p.OnFloor) + 1 + L.Columns.Length, hall.Count, "the floor props, the rack and the columns");
            foreach (var p in hall)
                Assert.GreaterOrEqual(L.FromStand(p.Corners()), L.WalkInRing, $"{p.Name} at {p.At} stands beyond the walk-in ring");
            foreach (var p in L.Props.Where(p => !p.OnFloor))
                Assert.GreaterOrEqual(L.FromStand(p.Corners()), L.WalkInRing, $"{p.Name} sits on a piece in the hall band");
        }

        // Columns stand only on the walls
        [Test]
        public void ColumnsStandOnlyOnTheWalls()
        {
            Assert.AreEqual(8, L.Columns.Length);
            float h = L.ColumnSize / 2f;
            foreach (var c in L.Columns)
            {
                float toWall = Mathf.Min(Mathf.Min(c.x - h - L.RoomLeft, L.RoomRight - (c.x + h)), Mathf.Min(c.y - h - L.RoomBack, L.RoomFront - (c.y + h)));
                Assert.AreEqual(0f, toWall, 1e-3f, $"the column at {c} stands against a wall");
            }
        }

        // Within the clear ring only the trainee's own pieces
        [Test]
        public void ClearRingHoldsOnlyTheMarksTheBoxAndThePanels()
        {
            Rect s = L.StandMark;
            Assert.IsTrue(s.Contains(Vector2.zero), "the STAND mark round the origin");
            Assert.Greater(L.BoxCentre.z - L.BoxSize.z / 2f, s.yMax, "the box in front of the STAND mark");
            Assert.Less(L.BoxCentre.z + L.BoxSize.z / 2f, 1f, "within a step of it");
            Assert.Less(FromStand(L.TabletCentre), 0.7f, "the tablet within reach");
            Assert.Less(FromStand(L.KeyboardCentre), 0.5f, "the keyboard within reach");
            foreach (var p in L.FloorPieces())
                Assert.Greater(L.FromStand(p.Corners()), L.ClearRing, $"{p.Name} stands outside the clear ring");
        }

        // The work cell in the walk-in ring's front arc
        [Test]
        public void WorkCellStandsInTheWalkInRingsFrontArc()
        {
            Assert.AreEqual(3.3f, L.WorkCellDistance, 1e-4f);
            foreach (var at in new[] { L.Demonstrator, L.MirrorFigure, L.MonitorCentre })
            {
                Assert.GreaterOrEqual(FromStand(at), L.WorkCellDistance, $"{at} at least 3.3 m from the STAND mark");
                Assert.Less(FromStand(at), L.WalkInRing, $"{at} in the walk-in ring");
                Assert.Less(Mathf.Abs(L.Seen(at).x), 45f, $"{at} in its front arc");
            }
            foreach (var at in new[] { L.Demonstrator, L.MirrorFigure })
                Assert.Greater(FromStand(at) - L.FigureWidth / 2f, L.ClearRing, "the figure's body outside the clear ring");
            Assert.AreEqual(1.3f, Vector3.Distance(L.Demonstrator, L.MirrorFigure), 1e-4f, "the figures 1.3 m apart");
            foreach (var c in L.PanelCorners(L.MonitorCentre, L.MonitorSize + Vector2.one * 2f * L.MonitorFrame, 0f))
                Assert.GreaterOrEqual(FromStand(c), L.WorkCellDistance, "the display's edges");
            foreach (var p in L.WorkCellPieces())
            {
                Assert.GreaterOrEqual(L.FromStand(p.Corners()), L.WorkCellDistance, $"{p.Name} at least 3.3 m from the STAND mark");
                Assert.LessOrEqual(L.FromStand(p.Corners()), L.WalkInRing, $"{p.Name} in the walk-in ring");
            }
            Rect st = L.Stage;
            Assert.IsTrue(st.Contains(new Vector2(L.MirrorFigure.x, L.MirrorFigure.z)));
            Assert.IsTrue(st.Contains(new Vector2(L.Demonstrator.x, L.Demonstrator.z)));
            Assert.Less(L.StageThickness, 0.02f, "the stage is a flat mat, flat as tape where it reaches into the clear ring");
            Assert.Less(PlatformMath.RimHeight, 0.02f, "and so are the figures' discs");
            Assert.Greater(L.BackdropZ, L.MirrorFigure.z + PlatformMath.RimRadius, "the backdrop behind the figures' discs");
            Assert.LessOrEqual(L.BackdropZ + L.BackdropDepth, st.yMax, "its feet on the stage");
        }

        [Test]
        public void PropsStayInsideTheHallAndUnderTheRails()
        {
            foreach (var p in L.FloorPieces().Concat(L.Props))
            {
                foreach (var c in p.Corners())
                {
                    Assert.That(c.x, Is.InRange(L.RoomLeft - 0.001f, L.RoomRight + 0.001f), $"{p.Name} inside the side walls");
                    Assert.That(c.z, Is.InRange(L.RoomBack - 0.001f, L.RoomFront + 0.001f), $"{p.Name} inside the front and back walls");
                }
                Assert.LessOrEqual(p.At.y + p.Height, L.RoomHeight, p.Name);
            }
            foreach (var p in L.Props.Append(L.Rack))
                Assert.Less(p.At.y + p.Height, L.RailUnderside - 0.5f, $"{p.Name} well under the rails");
        }

        // The materials zone lies in the hall band against the right wall
        [Test]
        public void MaterialsZoneLiesLowInTheHallBand()
        {
            Rect zone = L.MaterialsZone;
            Assert.GreaterOrEqual(zone.xMin, L.WalkInRing, "the zone in the hall band");
            Assert.Less(L.RoomRight - zone.xMax, 0.5f, "against the right wall");
            float displayBottom = L.MonitorCentre.y - L.MonitorSize.y / 2f;
            var inZone = L.Props.Where(p => zone.Contains(new Vector2(p.At.x, p.At.z))).ToList();
            Assert.GreaterOrEqual(inZone.Count, 5, "the pallet and its loads");
            foreach (var p in inZone)
                Assert.Less(p.At.y + p.Height, displayBottom, $"{p.Name} stays under the posture display's bottom edge");
            foreach (var cone in L.Props.Where(p => p.Model.Contains("Cone")))
                Assert.Greater(cone.At.x, zone.xMax, $"{cone.Name} at the zone's far side");
        }

        [Test]
        public void BrightPropsStayOutOfTheForwardView()
        {
            Rect display = L.SeenBox(L.PanelCorners(L.MonitorCentre, L.MonitorSize + Vector2.one * 2f * L.MonitorFrame, 0f));
            var bright = L.Props.Where(p => p.Model.Contains("Cone") || p.Model.Contains("Fire_Extinguisher")).ToList();
            Assert.AreEqual(3, bright.Count);
            foreach (var p in bright)
                foreach (var c in p.Corners())
                    Assert.Greater(Mathf.Abs(L.Seen(c).x), Mathf.Max(display.xMax, -display.xMin) + 5f, $"{p.Name} out of the forward view");
            var extinguisher = bright.First(p => p.Model.Contains("Fire_Extinguisher"));
            Assert.Less(extinguisher.At.x, L.RoomLeft + 0.5f, "the extinguisher stands along the left wall");
        }

        [Test]
        public void PanelsAndFiguresDoNotOverlapFromTheStandMark()
        {
            Assert.GreaterOrEqual(L.SightGap, 3f);
            var seen = L.SightLines();
            for (int i = 0; i < seen.Count; i++)
                for (int j = i + 1; j < seen.Count; j++)
                    foreach (Rect a in seen[i].boxes)
                        foreach (Rect b in seen[j].boxes)
                            Assert.GreaterOrEqual(L.AngularGap(a, b), L.SightGap, $"{seen[i].name} and {seen[j].name} apart: {a} and {b}");
        }

        [Test]
        public void SightLinesCountTheArmsAndTheTabletTilt()
        {
            Rect[] figure = L.FigureSeen(new Vector3(0f, 0f, 3f));
            Assert.AreEqual(2, figure.Length);
            Assert.AreEqual(Mathf.Atan2(L.ArmReach, 3f) * Mathf.Rad2Deg, figure[1].xMax, 1e-3f, "the arms reach 0.4 m to the side");
            Assert.Greater(figure[1].width, figure[0].width, "the arms reach wider than the body");
            Rect upright = L.SeenBox(L.PanelCorners(L.TabletCentre, L.TabletSize, 0f));
            Rect tilted = L.SeenBox(L.PanelCorners(L.TabletCentre, L.TabletSize, L.TabletTilt));
            Assert.Greater(tilted.width, upright.width, "the tilted tablet's near bottom edge looks wider");
            Assert.AreEqual(-5f, L.AngularGap(new Rect(0f, 0f, 10f, 10f), new Rect(5f, 5f, 10f, 10f)), 1e-4f);
            Assert.AreEqual(2f, L.AngularGap(new Rect(0f, 0f, 10f, 10f), new Rect(12f, 0f, 1f, 1f)), 1e-4f);
            Assert.AreEqual(3f, L.AngularGap(new Rect(0f, 0f, 10f, 10f), new Rect(0f, -4f, 10f, 1f)), 1e-4f, "one above the other");
        }

        // Under the 4.6 m ceiling the rail grid runs clear from wall to wall
        [Test]
        public void OverheadPiecesHangBetweenTheRails()
        {
            Assert.AreEqual(4.6f, L.RoomHeight, 1e-4f, "a 4.6 m shell");
            Assert.AreEqual(4.2f, L.RailUnderside, 1e-4f, "the rails' undersides at 4.2 m");
            Assert.AreEqual(1f, L.RailPitch, 1e-4f, "a rail every metre");
            Rect grid = L.RailGrid;
            Assert.That(grid.xMin - L.RoomLeft, Is.InRange(0f, 0.6f), "the grid reaches across the hall");
            Assert.That(L.RoomRight - grid.xMax, Is.InRange(0f, 0.6f));
            Assert.That(grid.yMin - L.RoomBack, Is.InRange(0f, 0.6f));
            Assert.That(L.RoomFront - grid.yMax, Is.InRange(0f, 0.6f));
            Assert.AreEqual(4.0f, L.LampHeight, 0.05f, "lamps at about 4.0 m");
            Assert.Less(L.LampHeight + 0.05f, L.RailUnderside, "the lamps' housings under the rails");
            Assert.Less(L.LampLength / 2f, (L.RailPitch - L.RailWidth) / 2f, "a lamp fits in its grid cell");
            Assert.Less(L.LampWidth / 2f, (L.RailPitch - L.RailWidth) / 2f);
            foreach (var lamp in L.Lamps)
            {
                Assert.AreEqual(0.5f, Mathf.Repeat(lamp.x, L.RailPitch), 1e-4f, $"the lamp at {lamp} in the middle of a cell, across");
                Assert.AreEqual(0.5f, Mathf.Repeat(lamp.y, L.RailPitch), 1e-4f, $"the lamp at {lamp} in the middle of a cell, along");
                foreach (float x in new[] { lamp.x - L.LampRodOffset, lamp.x + L.LampRodOffset })
                    Assert.GreaterOrEqual(L.FromRails(x, lamp.y), 0.1f, $"the lamp at {lamp}: its rods rise between the rails");
                Assert.Less(lamp.magnitude, L.ClearRing, "the lamps light the clear ring");
                Assert.IsFalse(L.Skylight.Contains(lamp), "no lamp in the skylight's opening");
            }
            foreach (var (at, _) in L.Washes())
            {
                Assert.GreaterOrEqual(L.FromRails(at.x, at.z), 0.1f, $"the wash at {at}: its rod rises between the rails");
                Assert.Less(at.y, L.RailUnderside - 1f, "the wash hangs well under the rails");
            }
        }

        [Test]
        public void SkylightLightsTheStageAndNotTheClearRing()
        {
            Rect sky = L.Skylight, st = L.Stage;
            Assert.AreEqual(st.xMin, sky.xMin, 1e-4f, "the skylight over the stage");
            Assert.AreEqual(st.xMax, sky.xMax, 1e-4f);
            Assert.AreEqual(st.yMin, sky.yMin, 1e-4f);
            Assert.AreEqual(st.yMax, sky.yMax, 1e-4f);
            Assert.Greater(L.SkylightPaneHeight, L.RoomHeight, "the panes above the ceiling");
            Vector2 shift = L.SunPatchShift();
            Assert.Greater(shift.y, 0f, "the sun shines away from the trainee");
            Assert.Greater(sky.yMin + shift.y, L.ClearRing, "the skylight's sunlit patch stays out of the clear ring");
            Assert.Less(sky.yMin + shift.y, L.MirrorFigure.z, "and reaches the figures' feet");
        }

        [Test]
        public void RackStandsClearOfThePostureDisplay()
        {
            Rect display = L.SeenBox(L.PanelCorners(L.MonitorCentre, L.MonitorSize + Vector2.one * 2f * L.MonitorFrame, 0f));
            foreach (var c in L.Rack.Corners())
            {
                float bearing = L.Seen(c).x;
                Assert.IsTrue(bearing > display.xMax + 0.5f || bearing < display.xMin - 0.5f,
                    $"the rack's upright at {c} ({bearing:0.0} degrees) is not seen under the display ({display.xMin:0.0} to {display.xMax:0.0})");
            }
            foreach (var foot in L.MonitorFeet())
            {
                Assert.AreEqual(L.MonitorFootFront + L.MonitorFootBack, foot.Size.y, 1e-4f);
                Assert.Greater(L.FromStand(foot.Corners()), L.ClearRing, $"{foot.Name} outside the clear ring");
            }
            Assert.AreEqual(2, L.WorkCellPieces().Count(p => p.Name.StartsWith("Display Foot")), "the display's feet are checked with the work cell");
            Assert.AreEqual(2, L.FloorPieces().Count(p => p.Name.StartsWith("Display Foot")), "and with the floor pieces");
        }

        // Whether a point lies on a wall of the hall or on a face of one of its columns
        static bool OnWallOrColumn(Vector3 p)
        {
            const float e = 0.005f;
            if (Mathf.Abs(p.x - L.RoomLeft) < e || Mathf.Abs(p.x - L.RoomRight) < e || Mathf.Abs(p.z - L.RoomBack) < e || Mathf.Abs(p.z - L.RoomFront) < e)
                return true;
            float h = L.ColumnSize / 2f;
            return L.Columns.Any(c => Mathf.Abs(p.x - c.x) <= h + e && Mathf.Abs(p.z - c.y) <= h + e);
        }

        static bool InColumn(Vector3 p) => L.Columns.Any(c => Mathf.Abs(p.x - c.x) < L.ColumnSize / 2f && Mathf.Abs(p.z - c.y) < L.ColumnSize / 2f);

        [Test]
        public void SignsHangHighInTheHallBandAndReadFromTheStand()
        {
            Assert.GreaterOrEqual(L.SignTitleCap, 0.14f - 1e-4f);
            float lineEmMm = L.SignLineCap / 0.733f * 1000f;
            foreach (var s in L.Signs)
            {
                float distance = (s.Centre - new Vector3(0f, L.EyeHeight, 0f)).magnitude;
                Assert.GreaterOrEqual(lineEmMm / distance, 18f, $"{s.Name}'s line is at least 18 dmm");
                Assert.GreaterOrEqual(s.Centre.y - s.Height / 2f, 2.5f, $"{s.Name} hangs high, well above the head");
                Assert.LessOrEqual(s.Centre.y + s.Height / 2f, L.RailUnderside - 0.1f, $"{s.Name} under the rails");
                Assert.GreaterOrEqual(FromStand(s.Centre), L.WalkInRing, $"{s.Name} in the hall band");
                Quaternion turn = Quaternion.Euler(0f, s.Yaw, 0f);
                Vector3 back = s.Centre + turn * Vector3.forward * 0.01f;
                Assert.IsTrue(OnWallOrColumn(back), $"{s.Name} fixed to a wall or a column's face, its back at {back}");
                Vector3 facing = turn * Vector3.back;
                Assert.Greater(Vector3.Dot(facing, -new Vector3(s.Centre.x, 0f, s.Centre.z).normalized), 0.3f, $"{s.Name} faces into the hall");
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 end = back + turn * Vector3.right * (side * (s.Width / 2f + 0.05f));
                    Assert.IsFalse(InColumn(end), $"{s.Name}'s end at {end} clear of the columns");
                    Assert.That(end.x, Is.InRange(L.RoomLeft - 0.001f, L.RoomRight + 0.001f), $"{s.Name} inside the hall");
                    Assert.That(end.z, Is.InRange(L.RoomBack - 0.001f, L.RoomFront + 0.001f), $"{s.Name} inside the hall");
                }
            }
            var front = L.Signs.First(s => s.Name == "Sign Front");
            float signBottom = L.Seen(new Vector3(0f, front.Centre.y - front.Height / 2f, front.Centre.z)).y;
            float backdropTop = L.Seen(new Vector3(0f, L.Backdrop.z + L.BackdropCapHeight, L.BackdropZ)).y;
            Assert.Greater(signBottom, backdropTop + 2f, "the front sign is seen clear above the backdrop");
            foreach (var at in new[] { L.MirrorFigure, L.Demonstrator })
            {
                float captionTop = L.Seen(at + Vector3.up * (SkeletonView.CaptionHeight + L.CaptionHalfHeight)).y;
                Assert.Less(captionTop, signBottom - 2f, "the caption sits well under the front sign");
                Assert.Greater(SkeletonView.CaptionHeight - L.CaptionHalfHeight, L.FigureHeight, "the caption clears the head");
            }
            Assert.Greater(front.Centre.y - front.Height / 2f, L.Backdrop.z + 0.1f, "the front sign hangs over the backdrop");
        }

        [Test]
        public void WashLightsAimAtTheBackdrop()
        {
            var washes = L.Washes();
            Assert.AreEqual(2, washes.Length);
            Vector3 b = L.Backdrop;
            foreach (var (at, aim) in washes)
            {
                Assert.AreEqual(L.WashHeight, at.y, 1e-4f);
                Assert.That(aim.x, Is.InRange(b.x, b.y));
                Assert.Less(aim.y, b.z);
                Assert.AreEqual(L.WashAimHeight, aim.y, 1e-4f, "aimed at torso height");
                Assert.AreEqual(L.BackdropZ, aim.z, 1e-4f, "on the boards' face");
                Assert.That(at.z, Is.InRange(L.MirrorFigure.z, L.BackdropZ), "hung between the figures and the boards");
                Assert.IsFalse(L.Skylight.Contains(new Vector2(at.x, at.z)), "the wash hangs from the ceiling, not in the skylight's opening");
            }
            Assert.AreEqual(L.Seen(L.Demonstrator).x, L.Seen(washes[0].aim).x, 0.01f, "the pool behind the demonstrator");
            Assert.AreEqual(L.Seen(L.MirrorFigure).x, L.Seen(washes[1].aim).x, 0.01f, "the pool behind the mirror figure");
            Assert.Greater(L.WashIntensity, 3f, "bright enough that the backdrop renders near wall-paint");
        }

        [Test]
        public void BackdropJointsRunEverySixtyCentimetres()
        {
            var joints = L.BackdropJoints();
            Vector3 b = L.Backdrop;
            Assert.GreaterOrEqual(joints.Count, 4);
            for (int i = 1; i < joints.Count; i++)
                Assert.AreEqual(L.BackdropJointPitch, joints[i] - joints[i - 1], 1e-4f);
            Assert.AreEqual(b.x + b.y, joints[0] + joints[joints.Count - 1], 1e-4f, "symmetric about the backdrop's middle");
            Assert.GreaterOrEqual(joints[0] - b.x, L.BackdropJointPitch / 2f - 1e-4f, "no sliver of a board at the ends");
            Assert.AreEqual(0.008f, L.BackdropJointWidth, 1e-6f);
            Assert.AreEqual(0.003f, L.BackdropJointDepth, 1e-6f);
            Assert.AreEqual(0.04f, L.BackdropCapHeight, 1e-6f);
        }

        [Test]
        public void WashLightsHangClearOfTheFrontSign()
        {
            var sign = L.Signs.First(s => s.Name == "Sign Front");
            float left = sign.Centre.x - sign.Width / 2f, right = sign.Centre.x + sign.Width / 2f;
            foreach (var (at, _) in L.Washes())
            {
                float onSign = at.x * sign.Centre.z / at.z;
                float margin = 0.045f * sign.Centre.z / at.z + 0.05f;
                Assert.IsTrue(onSign < left - margin || onSign > right + margin,
                    $"the wash at x {at.x:0.00} m shows at x {onSign:0.00} m on the sign, which runs from {left:0.00} to {right:0.00} m");
            }
        }

        [Test]
        public void ClearanceMeasuresGapsAndOverlaps()
        {
            var square = new List<Vector3> { new Vector3(1, 0, -1), new Vector3(1, 0, 1), new Vector3(-1, 0, 1), new Vector3(-1, 0, -1) };
            Vector3[] Box(float x, float z, float h) => new[] { new Vector3(x + h, 0, z - h), new Vector3(x + h, 0, z + h), new Vector3(x - h, 0, z + h), new Vector3(x - h, 0, z - h) };
            Assert.AreEqual(1f, L.Clearance(Box(2.5f, 0f, 0.5f), square), 1e-4f);
            Assert.Less(L.Clearance(Box(1.2f, 0f, 0.5f), square), 0f, "overlapping");
            Assert.Less(L.Clearance(Box(0f, 0f, 0.2f), square), 0f, "inside");
            var bar = new[] { new Vector3(3, 0, -0.1f), new Vector3(3, 0, 0.1f), new Vector3(-3, 0, 0.1f), new Vector3(-3, 0, -0.1f) };
            Assert.Less(L.Clearance(bar, square), 0f, "a bar across the square with no corner inside it");
            Assert.AreEqual(0.5f, L.Distance(Box(0f, 0f, 0.5f), new Vector3(1f, 0f, 0f)), 1e-4f);
            Assert.AreEqual(2f, L.FromStand(Box(2.5f, 0f, 0.5f)), 1e-4f, "from the STAND mark to the nearest edge");
            Assert.AreEqual(0f, L.FromStand(Box(0f, 0f, 0.5f)), 1e-6f, "a footprint over the mark");
        }

        // The ring helpers
        [Test]
        public void RingHelpersMeasureAsDrawn()
        {
            Assert.AreEqual(0.5f, L.FromRails(0.5f, 0.5f), 1e-5f, "the middle of a cell");
            Assert.AreEqual(0.2f, L.FromRails(1.2f, 3.5f), 1e-5f, "nearest the rail along x = 1");
            Assert.AreEqual(0.25f, L.FromRails(-1.6f, 3.75f), 1e-5f, "nearest the rail along z = 4");
            Assert.AreEqual(0f, L.FromRails(2f, 0.3f), 1e-5f, "on a rail");
            Vector3[] straight = L.PlayAreaCorners(Vector2.zero, 0f);
            Assert.Less((straight[0] - new Vector3(1.25f, 0f, -0.95f)).magnitude, 1e-4f, "standing in the middle, facing along it");
            Vector3[] turned = L.PlayAreaCorners(Vector2.zero, 90f);
            Assert.Less((turned[0] - new Vector3(-0.95f, 0f, -1.25f)).magnitude, 1e-4f, "a quarter turn to the right");
            Vector2 corner = L.StandingSpots()[1];
            Assert.AreEqual(1.0f, corner.x, 1e-5f, "a quarter metre in from the side");
            Assert.AreEqual(0.7f, corner.y, 1e-5f, "and from the end");
            Vector3[] fromCorner = L.PlayAreaCorners(corner, 0f);
            Assert.AreEqual(0.25f, fromCorner[1].x, 1e-5f, "the near corner a quarter metre away");
            Assert.AreEqual(0.25f, fromCorner[1].z, 1e-5f);
        }

        static void AssertFacesUp(Mesh mesh)
        {
            var v = mesh.vertices;
            var t = mesh.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 n = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                if (n.sqrMagnitude < 1e-14f) continue;
                Assert.Greater(n.y, 0f, $"triangle {i / 3} of {mesh.name} faces up");
            }
        }

        [Test]
        public void BoundaryStripeHasItsInnerEdgeOnTheLine()
        {
            Mesh m = RoomMeshes.PolygonBand(RealRoom.BoundaryTracking, 0f, 0.05f, 0.003f);
            int n = RealRoom.BoundaryTracking.Length;
            Assert.AreEqual(2 * n, m.vertexCount);
            for (int i = 0; i < n; i++)
            {
                Vector3 inner = m.vertices[i], outer = m.vertices[n + i];
                Assert.AreEqual(RealRoom.BoundaryTracking[i].x, inner.x, 1e-5f);
                Assert.AreEqual(RealRoom.BoundaryTracking[i].z, inner.z, 1e-5f);
                Assert.IsFalse(RealRoom.Contains(RealRoom.BoundaryTracking, outer), "the stripe lies outside the walkable area");
                Assert.AreEqual(0.003f, inner.y, 1e-6f);
            }
            AssertFacesUp(m);
            var reversed = RealRoom.BoundaryTracking.Reverse().ToArray();
            Mesh r = RoomMeshes.PolygonBand(reversed, 0f, 0.05f, 0.003f);
            AssertFacesUp(r);
            Assert.IsFalse(RealRoom.Contains(reversed, r.vertices[n]));
        }

        [Test]
        public void CornerBracketsAndBandsFaceUp()
        {
            AssertFacesUp(RoomMeshes.CornerBrackets(RealRoom.BoundaryTracking, 0.05f, 0.3f, 0.004f));
            AssertFacesUp(RoomMeshes.RoundedRectBand(0.25f, 0.175f, 0.05f, new[] { -0.04f, 0f }, null, 0.004f));
            foreach (bool left in new[] { true, false })
            {
                List<Vector3> outer = RoomMeshes.Footprint(0.21f, 0.085f, left), inner = RoomMeshes.Footprint(0.21f, 0.085f, left, 0.011f);
                Assert.Greater(RealRoom.SignedArea(outer), 0f, "counter-clockwise");
                foreach (var p in inner) Assert.IsTrue(RealRoom.Contains(outer, p), "the inner outline lies inside the outer one");
                AssertFacesUp(RoomMeshes.RingBand(inner, outer, 0.004f));
                AssertFacesUp(RoomMeshes.FlatFill(outer, 0f));
                Assert.AreEqual(0.21f, outer.Max(p => p.z) - outer.Min(p => p.z), 1e-4f, "heel to toes");
            }
            float archSide = RoomMeshes.Footprint(0.21f, 0.085f, true).Where(p => p.z > 0.08f && p.z < 0.1f).Max(p => p.x);
            float outerSide = -RoomMeshes.Footprint(0.21f, 0.085f, true).Where(p => p.z > 0.08f && p.z < 0.1f).Min(p => p.x);
            Assert.Less(archSide, outerSide, "the left foot's arch is on its inner (right) side");
            Mesh glow = RoomMeshes.RoundedRectBand(0.25f, 0.175f, 0.05f, new[] { 0f, 0.03f, 0.08f, 0.16f }, new[] { 0f, 1f, 0.3f, 0f }, 0.006f);
            AssertFacesUp(glow);
            Assert.AreEqual(4 * RoomMeshes.RoundedRect(1f, 1f, 0.1f, 6).Count, glow.vertexCount);
            Assert.AreEqual(0f, glow.colors[0].a);
            Assert.AreEqual(0.25f + 0.16f, glow.bounds.extents.x, 1e-4f);
        }

        [Test]
        public void TapeOutlineHasTheMarkSize()
        {
            Mesh outline = RoomMeshes.RoundedRectBand(0.25f, 0.175f, 0.05f, new[] { -0.04f, 0f }, null, 0.004f);
            Assert.AreEqual(0.5f, outline.bounds.size.x, 1e-4f);
            Assert.AreEqual(0.35f, outline.bounds.size.z, 1e-4f);
            Assert.AreEqual(0.004f, outline.bounds.center.y, 1e-6f);
        }

        [Test]
        public void SolidsHaveTheirSize()
        {
            Mesh slab = RoomMeshes.RoundedSlab(1.0f, 0.76f, 0.012f, 0.032f);
            Assert.AreEqual(new Vector3(1.0f, 0.76f, 0.012f).ToString("F3"), slab.bounds.size.ToString("F3"));
            Mesh pole = RoomMeshes.Cylinder(0.013f, 1f);
            Assert.AreEqual(1f, pole.bounds.size.y, 1e-5f);
            Assert.AreEqual(0f, pole.bounds.center.y, 1e-5f, "centred, so a height of 1 scales to any length");
            Mesh door = RoomMeshes.Ribbed(1.65f, 2.4f, 0.09f, 0.012f);
            Assert.AreEqual(2.4f, door.bounds.size.y, 1e-4f);
            Assert.LessOrEqual(door.bounds.max.z, 1e-5f, "the ribs stand out toward -z, into the room");
            var t = new GameObject("Span").transform;
            try
            {
                RoomMeshes.Span(t, new Vector3(0f, 0.6f, 0f), new Vector3(0.3f, 0f, 0.4f));
                Assert.AreEqual(new Vector3(0.15f, 0.3f, 0.2f).ToString("F4"), t.localPosition.ToString("F4"));
                Assert.AreEqual(Mathf.Sqrt(0.09f + 0.36f + 0.16f), t.localScale.y, 1e-4f);
            }
            finally { Object.DestroyImmediate(t.gameObject); }
        }

        // the STAND mark's glow

        [Test]
        public void GlowShowsUntilThePersonStandsOnTheMarkForTwoSeconds()
        {
            var cue = new GlowCue();
            Assert.AreEqual(0f, cue.Step(false, false, 0.1f), "nothing in the menu");
            for (int i = 0; i < 10; i++) cue.Step(true, false, 0.1f);
            Assert.AreEqual(1f, cue.Alpha, 1e-4f, "full while the person is off the mark");
            for (int i = 0; i < 19; i++) cue.Step(true, true, 0.1f);
            Assert.AreEqual(0f, cue.Alpha, 1e-4f, "fades as soon as they stand on the mark");
            Assert.IsFalse(cue.Done, "not yet two seconds on the mark");
            for (int i = 0; i < 2; i++) cue.Step(true, true, 0.1f);
            Assert.IsTrue(cue.Done);
            for (int i = 0; i < 10; i++) cue.Step(true, true, 0.1f);
            Assert.AreEqual(0f, cue.Alpha, 1e-4f, "faded out");
            for (int i = 0; i < 10; i++) cue.Step(true, false, 0.1f);
            Assert.AreEqual(0f, cue.Alpha, 1e-4f, "shown once: stepping off later does not bring it back");
            cue.Step(false, false, 0.1f);
            Assert.IsFalse(cue.Done, "back in the menu it is ready for the next time");
            for (int i = 0; i < 10; i++) cue.Step(true, false, 0.1f);
            Assert.AreEqual(1f, cue.Alpha, 1e-4f);
        }

        [Test]
        public void SteppingOffBeforeTwoSecondsBringsTheGlowBack()
        {
            var cue = new GlowCue();
            for (int i = 0; i < 15; i++) cue.Step(true, true, 0.1f);
            Assert.AreEqual(0f, cue.Alpha, 1e-4f, "on the mark: no glow");
            for (int i = 0; i < 10; i++) cue.Step(true, false, 0.1f);
            Assert.AreEqual(1f, cue.Alpha, 1e-4f, "off the mark before two seconds: the glow shows the place");
            for (int i = 0; i < 15; i++) cue.Step(true, true, 0.1f);
            Assert.IsFalse(cue.Done, "the two seconds start again");
            Assert.AreEqual(0f, cue.Alpha, 1e-4f);
        }

        [Test]
        public void PersonStandingOnTheMarkNeverSeesTheGlow()
        {
            var cue = new GlowCue();
            for (int trial = 0; trial < 3; trial++)
            {
                for (int i = 0; i < 40; i++)
                    Assert.AreEqual(0f, cue.Step(true, true, 0.1f), 1e-6f, $"trial {trial + 1}: no glow while on the mark");
                Assert.IsTrue(cue.Done);
                cue.Step(false, true, 0.1f);   // feedback, then the next trial
            }
        }

        // the carry grip

        [Test]
        public void CapsuleHasItsSizeAndFacesOut()
        {
            Mesh m = RoomMeshes.Capsule(TrainingRoomLayout.GripLength, TrainingRoomLayout.GripRadius);
            Assert.AreEqual(0.30f, m.bounds.size.x, 1e-4f, "0.30 m from tip to tip");
            Assert.AreEqual(0.03f, m.bounds.size.y, 1e-4f, "0.03 m across");
            Assert.AreEqual(0.03f, m.bounds.size.z, 1e-4f);
            Assert.Less(m.bounds.center.magnitude, 1e-5f, "centred on the origin");
            var v = m.vertices;
            var n = m.normals;
            float half = TrainingRoomLayout.GripLength / 2f - TrainingRoomLayout.GripRadius;
            for (int i = 0; i < v.Length; i++)
            {
                var axis = new Vector3(Mathf.Clamp(v[i].x, -half, half), 0f, 0f);
                Assert.AreEqual(TrainingRoomLayout.GripRadius, (v[i] - axis).magnitude, 1e-4f, "every point on the surface");
                Assert.GreaterOrEqual(Vector3.Dot(n[i], v[i] - axis), -1e-6f, "normals point out");
            }
            var t = m.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 c = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                if (c.sqrMagnitude < 1e-16f) continue;   // the slivers at the tips
                Vector3 mid = (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f;
                Assert.Greater(Vector3.Dot(c, mid - new Vector3(Mathf.Clamp(mid.x, -half, half), 0f, 0f)), 0f, $"triangle {i / 3} faces out");
            }
            Assert.Less(TrainingRoomLayout.GripRadius * 2f, TrainingRoomLayout.GripGap, "the stems show between the grip and the panel");
        }

        // the caption plate

        [Test]
        public void CaptionPlateFitsRoundItsText()
        {
            Assert.AreEqual(new Vector2(380f, 140f), CaptionPlate.PlateSize(new Vector2(300f, 108f), new Vector2(40f, 16f)));
            Assert.AreEqual(new Vector2(80f, 32f), CaptionPlate.PlateSize(new Vector2(-5f, -1f), new Vector2(40f, 16f)), "never smaller than its padding");
        }

        // the demonstrator's carton

        [Test]
        public void CartonHoldsAreOnItsSidesNearTheTop()
        {
            Assert.AreEqual(2, DemoBoxCarry.Holds.Length);
            for (int side = 0; side < 2; side++)
            {
                var g = DemoBoxCarry.Holds[side];
                Assert.AreEqual(TrainingRoomLayout.DemoBoxSize.x / 2f, Mathf.Abs(g.Point.x), 1e-4f, g.name + " on a side face");
                Assert.AreEqual(Mathf.Sign(g.Point.x), g.Normal.x, 1e-4f, g.name + " faces out of its side");
                Assert.Greater(g.Point.y, TrainingRoomLayout.DemoBoxSize.y * 0.6f, g.name + " near the top");
                Assert.Less(g.Point.y, TrainingRoomLayout.DemoBoxSize.y, g.name + " below the top");
            }
            Assert.Greater(DemoBoxCarry.Holds[0].Point.x, 0f, "the left hold on the demonstrator's left (+x)");
        }

        [Test]
        public void BoxOutOfReachOffTheRealFloor()
        {
            var go = new GameObject("Boundary Test");
            try
            {
                var boundary = go.AddComponent<RoomBoundary>();
                go.transform.SetPositionAndRotation(RealRoom.OriginInScene, RealRoom.OriginRotationInScene);
                Vector3 home = TrainingRoomLayout.BoxCentre + Vector3.up * 0.15f;
                Assert.IsFalse(GrabbableBox.OutOfReach(home, home, boundary));
                Assert.IsFalse(GrabbableBox.OutOfReach(new Vector3(-0.5f, 0.15f, 1.2f), home, boundary), "dropped on the real floor");
                Assert.IsTrue(GrabbableBox.OutOfReach(new Vector3(0f, 0.15f, -1.5f), home, boundary), "behind the back edge");
                Assert.IsTrue(GrabbableBox.OutOfReach(new Vector3(2.0f, 0.15f, 0.6f), home, boundary), "to the right, off the real floor");
                Assert.IsFalse(GrabbableBox.OutOfReach(new Vector3(0f, 0.15f, -1.5f), new Vector3(0f, 0.15f, -1.4f), boundary), "near its own mark");
                Assert.IsTrue(GrabbableBox.OutOfReach(new Vector3(0f, 0f, 2.5f), Vector3.zero, null), "far from the mark without a boundary");
                Assert.IsFalse(GrabbableBox.OutOfReach(new Vector3(0.5f, 0f, 0.8f), Vector3.zero, null));
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
