using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // Where everything in the training hall stands, in the scene frame
    public static class TrainingRoomLayout
    {
        // Hall shell, metres
        public const float RoomLeft = -6.5f, RoomRight = 6.5f, RoomBack = -5.5f, RoomFront = 7.5f, RoomHeight = 4.6f;

        public const float ClearRing = 3.2f, WalkInRing = 4.8f;
        public const float WorkCellDistance = 3.3f;
        public static readonly Vector2 PlayArea = new Vector2(2.5f, 1.9f);
        public const float PlayCornerInset = 0.25f;

        // The rail grid under the ceiling
        public const float RailUnderside = 4.2f, RailPitch = 1.0f, RailWidth = 0.08f;
        public static readonly Rect RailGrid = Rect.MinMaxRect(-6f, -5f, 6f, 7f);

        public static readonly Vector3 KinectSpot = new Vector3(-0.17f, 0f, 2.00f);
        public const float KinectHeight = 1.40f, KinectTilt = 16f;

        // The work cell
        public static readonly Rect StandMark = Rect.MinMaxRect(-0.25f, -0.05f, 0.25f, 0.30f);
        public static readonly Vector3 BoxCentre = new Vector3(0f, 0f, 0.555f);
        public static readonly Vector3 BoxSize = new Vector3(0.45f, 0.30f, 0.35f);

        public const float SightGap = 3f;
        public static readonly Vector3 TabletCentre = new Vector3(-0.60f, 1.33f, 0.26f);
        public const float TabletTilt = 20f;
        public static readonly Vector2 TabletSize = new Vector2(1.00f, 0.76f);
        public static readonly Vector3 MonitorCentre = new Vector3(2.20f, 1.60f, 3.40f);
        public static readonly Vector2 MonitorSize = new Vector2(1.60f, 1.00f);
        public const float MonitorFrame = 0.024f;
        public static readonly Vector3 KeyboardCentre = new Vector3(-0.28f, 0.95f, 0.20f);
        public static readonly Vector3 MirrorFigure = new Vector3(0.65f, 0f, 3.60f);
        public static readonly Vector3 Demonstrator = new Vector3(-0.65f, 0f, 3.60f);
        public const float FigureWidth = 0.55f, FigureHeight = 1.85f;
        public const float ArmReach = 0.40f;
        public const float HandLow = 0.60f, HandHigh = 1.00f;
        public const float EyeHeight = 1.60f;

        public static readonly Vector3 DemoBoxSize = new Vector3(0.40f, 0.30f, 0.28f);
        public const float DemoBoxAhead = 0.40f, DemoBoxGrip = 0.57f;

        // The carry grip above the tablet and the keyboard
        public const float GripLength = 0.30f, GripRadius = 0.015f, GripGap = 0.045f, StemRadius = 0.006f, StemSpacing = 0.20f;

        public const float MonitorPostOffset = 0.55f, MonitorPostRadius = 0.02f, MonitorPostDepth = 0.035f;
        public const float MonitorFootFront = 0.14f, MonitorFootBack = 0.30f, MonitorFootWidth = 0.07f, MonitorFootHeight = 0.035f;

        // Captions over the figures
        public const float CaptionHalfHeight = 0.11f;

        public static readonly Rect Stage = Rect.MinMaxRect(-1.40f, 3.00f, 1.40f, 4.90f);
        public const float StageThickness = 0.006f;
        // The painted boards behind the figures
        public static readonly Vector3 Backdrop = new Vector3(-1.55f, 1.55f, 2.40f);
        public const float BackdropZ = 4.60f, BackdropDepth = 0.28f;
        public const float WashHeight = 2.60f, WashOut = 0.85f, WashSide = 1.60f, WashAngle = 70f, WashInner = 40f, WashIntensity = 4.4f, WashAimHeight = 1.20f;
        public const float BackdropJointPitch = 0.60f, BackdropJointWidth = 0.008f, BackdropJointDepth = 0.003f, BackdropCapHeight = 0.04f;
        public static readonly Rect Skylight = Rect.MinMaxRect(-1.40f, 3.00f, 1.40f, 4.90f);
        public const float SkylightPaneHeight = RoomHeight + 0.15f;
        public static readonly Vector3 SunAngles = new Vector3(84f, 10f, 0f);
        public static readonly Rect MaterialsZone = Rect.MinMaxRect(5.00f, -2.15f, 6.10f, 0.20f);

        public static readonly Vector2[] Columns =
        {
            new Vector2(RoomLeft + 0.2f, RoomBack + 0.2f), new Vector2(RoomLeft + 0.2f, 1.00f), new Vector2(RoomLeft + 0.2f, RoomFront - 0.2f),
            new Vector2(RoomRight - 0.2f, RoomBack + 0.2f), new Vector2(RoomRight - 0.2f, 1.00f), new Vector2(RoomRight - 0.2f, RoomFront - 0.2f),
            new Vector2(0f, RoomBack + 0.2f), new Vector2(0f, RoomFront - 0.2f),
        };
        public const float ColumnSize = 0.4f;

        public static readonly Vector2[] Lamps =
        {
            new Vector2(-1.50f, -1.50f), new Vector2(1.50f, -1.50f), new Vector2(-1.50f, 1.50f), new Vector2(1.50f, 1.50f),
        };
        public const float LampHeight = 4.00f, LampLength = 0.90f, LampWidth = 0.11f, LampRodOffset = 0.30f;

        public static readonly Vector3 RollerDoor = new Vector3(4.30f, 5.95f, 3.00f);

        public static readonly Prop Rack = new Prop("Pallet Rack", "", new Vector3(6.05f, 0f, 3.00f), 90f, new Vector2(1.40f, 0.80f), 2.10f);

        // Wall signs
        public const float SignTitleCap = 0.160f, SignLineCap = 0.110f;
        public static readonly Sign[] Signs =
        {
            new Sign("Sign Front", "LIFT WITH YOUR LEGS", "Keep your back straight and\nthe load close to your body",
                new Vector3(0f, 3.60f, RoomFront - ColumnSize - 0.01f), 0f, 3.10f, 0.70f),
            new Sign("Sign Materials", "MATERIALS", "Check the weight first",
                new Vector3(RoomRight - 0.01f, 3.20f, -0.95f), 90f, 1.90f, 0.52f),
            new Sign("Sign Lift Zone", "LIFT ZONE", "Bend your knees and\nkeep the load close",
                new Vector3(-3.00f, 3.20f, RoomBack + 0.01f), 180f, 2.00f, 0.70f),
        };

        public static readonly Prop[] Props =
        {
            // Right wall
            new Prop("Materials Pallet", "scan:vh1icei", new Vector3(5.55f, 0f, -0.90f), 90f, new Vector2(1.16f, 0.76f), 0.13f),
            new Prop("Carton A", "xf:Cardboard_Boxes_01/Cardboard_Box_02", new Vector3(5.40f, 0.13f, -1.18f), 0f, new Vector2(0.43f, 0.43f), 0.23f),
            new Prop("Carton B", "xf:Cardboard_Boxes_01/Cardboard_Box_02", new Vector3(5.69f, 0.13f, -1.19f), 8f, new Vector2(0.43f, 0.43f), 0.23f),
            new Prop("Carton C", "xf:Cardboard_Boxes_01/Cardboard_Box_01", new Vector3(5.43f, 0.13f, -0.64f), 90f, new Vector2(0.25f, 0.50f), 0.35f),
            new Prop("Carton D", "xf:Cardboard_Boxes_01/Cardboard_Box_03", new Vector3(5.75f, 0.13f, -0.63f), 0f, new Vector2(0.30f, 0.38f), 0.18f),
            new Prop("Carton E", "xf:Cardboard_Boxes_01/Cardboard_Box_03", new Vector3(5.40f, 0.36f, -1.18f), 6f, new Vector2(0.30f, 0.38f), 0.18f),
            new Prop("Cinder Block 1", "scan:vk2sdis", new Vector3(5.55f, 0f, -1.78f), 0f, new Vector2(0.40f, 0.20f), 0.20f),
            new Prop("Cinder Block 2", "scan:vk2vcdl", new Vector3(5.55f, 0f, -2.01f), 3f, new Vector2(0.40f, 0.20f), 0.20f),
            new Prop("Cinder Block 3", "scan:vk2sdis", new Vector3(5.55f, 0.20f, -1.89f), 90f, new Vector2(0.40f, 0.20f), 0.20f),
            new Prop("Cone Front", "xf:Cone_01a/Cone_01a", new Vector3(MaterialsZone.xMax + 0.10f, 0f, MaterialsZone.yMax + 0.12f), 10f, new Vector2(0.37f, 0.37f), 0.66f),
            new Prop("Cone Back", "xf:Cone_01a/Cone_01a", new Vector3(MaterialsZone.xMax + 0.10f, 0f, MaterialsZone.yMin - 0.12f), -10f, new Vector2(0.37f, 0.37f), 0.66f),
            new Prop("Hand Truck", "xf:Handtruck_01/Handtruck_01", new Vector3(6.05f, 0f, -3.30f), -100f, new Vector2(0.51f, 0.53f), 1.21f),

            // The rack's loads
            new Prop("Rack Load Bottom", "xf:Wrapped_Boxes_01/Wrapped_Boxes_01", new Vector3(6.05f, 0f, 3.00f), 90f, new Vector2(1.00f, 0.78f), 1.10f),
            new Prop("Rack Load Middle A", "xf:Box_01a/Box_01a", new Vector3(6.05f, 1.30f, 2.75f), 90f, new Vector2(0.74f, 0.42f), 0.32f),
            new Prop("Rack Load Middle B", "xf:Box_Small_01a/Box_Small_01a", new Vector3(6.02f, 1.30f, 3.40f), 84f, new Vector2(0.29f, 0.38f), 0.21f),

            // Left wall
            new Prop("Fire Extinguisher", "xf:Fire_Extinguisher_01/Fire_Extinguisher_01", new Vector3(-6.25f, 0f, 1.45f), 90f, new Vector2(0.30f, 0.30f), 0.70f),
            new Prop("Low Carton A", "xf:Box_Small_01a/Box_Small_01a", new Vector3(-6.15f, 0f, 3.10f), 0f, new Vector2(0.29f, 0.38f), 0.21f),
            new Prop("Low Carton B", "xf:Cardboard_Boxes_01/Cardboard_Box_03", new Vector3(-6.10f, 0f, 3.55f), 12f, new Vector2(0.30f, 0.38f), 0.18f),
            new Prop("Low Carton C", "xf:Cardboard_Boxes_01/Cardboard_Box_03", new Vector3(-6.16f, 0.21f, 3.11f), -8f, new Vector2(0.30f, 0.38f), 0.18f),

            // Back wall
            new Prop("Block Pallet", "scan:vh1icei", new Vector3(-4.60f, 0f, -4.95f), 0f, new Vector2(1.16f, 0.76f), 0.13f),
            new Prop("Cinder Block 4", "scan:vk2sdis", new Vector3(-4.90f, 0.13f, -5.00f), 0f, new Vector2(0.40f, 0.20f), 0.20f),
            new Prop("Cinder Block 5", "scan:vk2vcdl", new Vector3(-4.47f, 0.13f, -5.00f), 0f, new Vector2(0.40f, 0.20f), 0.20f),
            new Prop("Cinder Block 6", "scan:vk2sdis", new Vector3(-4.69f, 0.33f, -4.97f), 90f, new Vector2(0.40f, 0.20f), 0.20f),
            new Prop("Barrel", "scan:uizhacnga", new Vector3(-5.80f, 0f, -3.40f), 0f, new Vector2(0.62f, 0.62f), 0.88f),

            // Front wall
            new Prop("Bulk Bag", "scan:ukxkbesqa", new Vector3(-4.70f, 0f, 6.60f), 8f, new Vector2(1.29f, 1.19f), 1.12f),
        };

        public readonly struct Prop
        {
            public readonly string Name, Model;
            public readonly Vector3 At;
            public readonly float Yaw, Height;
            public readonly Vector2 Size;
            public Prop(string name, string model, Vector3 at, float yaw, Vector2 size, float height)
            {
                Name = name; Model = model; At = at; Yaw = yaw; Size = size; Height = height;
            }
            public bool OnFloor => At.y < 0.01f;

            // Footprint corners on the floor, counter-clockwise
            public Vector3[] Corners()
            {
                Quaternion r = Quaternion.Euler(0f, Yaw, 0f);
                float hx = Size.x / 2f, hz = Size.y / 2f;
                var c = new Vector3(At.x, 0f, At.z);
                return new[] { c + r * new Vector3(hx, 0f, -hz), c + r * new Vector3(hx, 0f, hz), c + r * new Vector3(-hx, 0f, hz), c + r * new Vector3(-hx, 0f, -hz) };
            }
        }

        public readonly struct Sign
        {
            public readonly string Name, Title, Line;
            public readonly Vector3 Centre;
            public readonly float Yaw, Width, Height;
            public Sign(string name, string title, string line, Vector3 centre, float yaw, float width, float height)
            {
                Name = name; Title = title; Line = line; Centre = centre; Yaw = yaw; Width = width; Height = height;
            }
        }

        // The hall's floor-standing pieces
        public static List<Prop> HallPieces()
        {
            var list = new List<Prop>();
            foreach (var p in Props) if (p.OnFloor) list.Add(p);
            list.Add(Rack);
            foreach (var c in Columns) list.Add(new Prop("Column", "", new Vector3(c.x, 0f, c.y), 0f, new Vector2(ColumnSize, ColumnSize), RoomHeight));
            return list;
        }

        // The work cell's floor-standing pieces in the walk-in ring
        public static List<Prop> WorkCellPieces()
        {
            var list = new List<Prop>(MonitorFeet());
            list.Add(new Prop("Backdrop", "", new Vector3((Backdrop.x + Backdrop.y) / 2f, 0f, BackdropZ + BackdropDepth / 2f), 0f,
                new Vector2(Backdrop.y - Backdrop.x, BackdropDepth), Backdrop.z + BackdropCapHeight));
            return list;
        }

        public static List<Prop> FloorPieces()
        {
            var list = HallPieces();
            list.AddRange(WorkCellPieces());
            return list;
        }

        public static Prop[] MonitorFeet()
        {
            float yaw = YawFacingStand(MonitorCentre);
            Quaternion r = Quaternion.Euler(0f, yaw, 0f);
            var feet = new Prop[2];
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -MonitorPostOffset : MonitorPostOffset;
                Vector3 local = new Vector3(x, 0f, MonitorPostDepth + (MonitorFootBack - MonitorFootFront) / 2f);
                Vector3 at = new Vector3(MonitorCentre.x, 0f, MonitorCentre.z) + r * local;
                feet[i] = new Prop(i == 0 ? "Display Foot Left" : "Display Foot Right", "", at, yaw,
                    new Vector2(MonitorFootWidth, MonitorFootFront + MonitorFootBack), MonitorFootHeight);
            }
            return feet;
        }

        // The two wash lights over the stage
        public static (Vector3 at, Vector3 aim)[] Washes()
        {
            var list = new (Vector3, Vector3)[2];
            for (int i = 0; i < 2; i++)
            {
                Vector3 figure = i == 0 ? Demonstrator : MirrorFigure;
                float aim = figure.x * BackdropZ / figure.z;
                list[i] = (new Vector3(i == 0 ? -WashSide : WashSide, WashHeight, BackdropZ - WashOut), new Vector3(aim, WashAimHeight, BackdropZ));
            }
            return list;
        }

        // Where the backdrop's joints run, in x
        public static List<float> BackdropJoints()
        {
            float cx = (Backdrop.x + Backdrop.y) / 2f, half = (Backdrop.y - Backdrop.x) / 2f;
            var list = new List<float>();
            for (int k = -(int)(half / BackdropJointPitch); k <= (int)(half / BackdropJointPitch); k++)
            {
                float x = cx + k * BackdropJointPitch;
                if (x - Backdrop.x >= BackdropJointPitch / 2f && Backdrop.y - x >= BackdropJointPitch / 2f) list.Add(x);
            }
            return list;
        }

        public static Vector2[] StandingSpots()
        {
            float x = PlayArea.x / 2f - PlayCornerInset, z = PlayArea.y / 2f - PlayCornerInset;
            return new[] { Vector2.zero, new Vector2(x, z), new Vector2(-x, z), new Vector2(-x, -z), new Vector2(x, -z) };
        }

        public static Vector3[] PlayAreaCorners(Vector2 standing, float heading)
        {
            Quaternion r = Quaternion.Euler(0f, heading, 0f);
            float hx = PlayArea.x / 2f, hz = PlayArea.y / 2f;
            var list = new Vector3[4];
            int k = 0;
            foreach (var c in new[] { new Vector2(hx, -hz), new Vector2(hx, hz), new Vector2(-hx, hz), new Vector2(-hx, -hz) })
                list[k++] = r * new Vector3(c.x - standing.x, 0f, c.y - standing.y);
            return list;
        }

        // Shortest distance on the floor from the STAND mark to a footprint
        public static float FromStand(Vector3[] footprint) => Distance(footprint, Vector3.zero);

        // Distance on the floor plan from a point to the nearest rail of the grid under the ceiling
        public static float FromRails(float x, float z)
        {
            float best = float.PositiveInfinity;
            if (z >= RailGrid.yMin && z <= RailGrid.yMax)
                best = Mathf.Min(best, Mathf.Abs(x - Mathf.Clamp(Mathf.Round(x / RailPitch) * RailPitch, RailGrid.xMin, RailGrid.xMax)));
            if (x >= RailGrid.xMin && x <= RailGrid.xMax)
                best = Mathf.Min(best, Mathf.Abs(z - Mathf.Clamp(Mathf.Round(z / RailPitch) * RailPitch, RailGrid.yMin, RailGrid.yMax)));
            return best;
        }

        // A point's bearing and elevation seen from the eyes over the STAND mark
        public static Vector2 Seen(Vector3 p)
        {
            float d = new Vector2(p.x, p.z).magnitude;
            return new Vector2(Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg, Mathf.Atan2(p.y - EyeHeight, d) * Mathf.Rad2Deg);
        }

        // The smallest box of bearings and elevations that holds all the points
        public static Rect SeenBox(IEnumerable<Vector3> points)
        {
            float x0 = float.PositiveInfinity, y0 = float.PositiveInfinity, x1 = float.NegativeInfinity, y1 = float.NegativeInfinity;
            foreach (var p in points)
            {
                Vector2 s = Seen(p);
                x0 = Mathf.Min(x0, s.x); x1 = Mathf.Max(x1, s.x);
                y0 = Mathf.Min(y0, s.y); y1 = Mathf.Max(y1, s.y);
            }
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        public static Vector3[] PanelCorners(Vector3 centre, Vector2 size, float tilt)
        {
            Quaternion r = Quaternion.Euler(0f, YawFacingStand(centre), 0f) * Quaternion.Euler(tilt, 0f, 0f);
            var list = new Vector3[4];
            int k = 0;
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sy in new[] { -1f, 1f })
                    list[k++] = centre + r * new Vector3(sx * size.x / 2f, sy * size.y / 2f, 0f);
            return list;
        }

        // A figure as seen from the STAND
        public static Rect[] FigureSeen(Vector3 at)
        {
            Quaternion r = Quaternion.Euler(0f, YawFacingStand(at), 0f);
            Rect Box(float half, float y0, float y1) => SeenBox(new[]
            {
                at + r * new Vector3(-half, y0, 0f), at + r * new Vector3(half, y0, 0f),
                at + r * new Vector3(-half, y1, 0f), at + r * new Vector3(half, y1, 0f),
            });
            return new[] { Box(FigureWidth / 2f, 0f, FigureHeight), Box(ArmReach, HandLow, HandHigh) };
        }

        // The angular gap between two boxes, in degrees
        public static float AngularGap(Rect a, Rect b) =>
            Mathf.Max(Mathf.Max(b.xMin - a.xMax, a.xMin - b.xMax), Mathf.Max(b.yMin - a.yMax, a.yMin - b.yMax));

        // What the trainee sees from the STAND
        public static List<(string name, Rect[] boxes)> SightLines() => new List<(string, Rect[])>
        {
            ("tablet", new[] { SeenBox(PanelCorners(TabletCentre, TabletSize, TabletTilt)) }),
            ("posture display", new[] { SeenBox(PanelCorners(MonitorCentre, MonitorSize + Vector2.one * 2f * MonitorFrame, 0f)) }),
            ("demonstrator", FigureSeen(Demonstrator)),
            ("mirror figure", FigureSeen(MirrorFigure)),
        };

        // Shortest distance on the floor between a footprint and a polygon
        public static float Clearance(Vector3[] footprint, IList<Vector3> poly)
        {
            foreach (var c in footprint) if (RealRoom.Contains(poly, c)) return -1f;
            foreach (var p in poly) if (RealRoom.Contains(footprint, p)) return -1f;
            float best = float.PositiveInfinity;
            for (int i = 0; i < footprint.Length; i++)
            {
                Vector2 a = RealRoom.Flat(footprint[i]), b = RealRoom.Flat(footprint[(i + 1) % footprint.Length]);
                for (int j = 0; j < poly.Count; j++)
                {
                    Vector2 c = RealRoom.Flat(poly[j]), d = RealRoom.Flat(poly[(j + 1) % poly.Count]);
                    if (RealRoom.SegmentsCross(a, b, c, d)) return -1f;
                    best = Mathf.Min(best, Mathf.Min(Mathf.Min(RealRoom.PointToSegment(a, c, d), RealRoom.PointToSegment(b, c, d)),
                                                     Mathf.Min(RealRoom.PointToSegment(c, a, b), RealRoom.PointToSegment(d, a, b))));
                }
            }
            return best;
        }

        // Shortest distance on the floor from a point to a footprint
        public static float Distance(Vector3[] footprint, Vector3 point)
        {
            if (RealRoom.Contains(footprint, point)) return 0f;
            return RealRoom.DistanceToEdge(footprint, point);
        }

        public static Vector2 SeenFromStand(Vector3 centre, float width)
        {
            float bearing = Mathf.Atan2(centre.x, centre.z) * Mathf.Rad2Deg;
            float distance = new Vector2(centre.x, centre.z).magnitude;
            float half = Mathf.Atan2(width / 2f, distance) * Mathf.Rad2Deg;
            return new Vector2(bearing - half, bearing + half);
        }

        // How far the sun's light moves on the floor between the skylight's panes and the floor
        public static Vector2 SunPatchShift()
        {
            Vector3 d = Quaternion.Euler(SunAngles) * Vector3.forward;
            float drop = SkylightPaneHeight / Mathf.Max(0.01f, -d.y);
            return new Vector2(d.x * drop, d.z * drop);
        }

        public static float YawFacingStand(Vector3 pos) => Mathf.Atan2(pos.x, pos.z) * Mathf.Rad2Deg;
    }
}
