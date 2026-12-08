using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace XRE.GroupProject
{
    // A room camera's position and lens direction in the Kinect's space (metres)
    public sealed class CameraPlace
    {
        public enum Look { Placed, PlaceAgain, Hidden }

        public string Name = "", Source = "", PlacedBy = "", Saved = "";
        public bool HasPose;
        public Vector3 Centre, Forward = Vector3.forward, Down = Vector3.down;   // Kinect space
        public float Fx = 560f, Fy = 560f;
        public int Width = 405, Height = 720;
        public Look State = Look.Placed;

        public bool IsKinect => Source.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase) ||
                                Name.IndexOf("Kinect", StringComparison.OrdinalIgnoreCase) >= 0;

        public CameraPlace Copy() => (CameraPlace)MemberwiseClone();
    }

    // Camera places and board reading from the skeleton service, and the maths into tracking space
    public static class CameraPlaces
    {
        // The printed board read by board_verticals.py
        public const float BoardSquare = 0.1097f;
        public static readonly Vector2 BoardSize = new Vector2(5 * BoardSquare, 7 * BoardSquare);
        public static readonly Vector3 ColourOffset = new Vector3(-0.0529f, 0f, 0f);

        // From the service's pose
        public static void FromServicePose(float[] r, Vector3 t, out Vector3 centre, out Vector3 forward, out Vector3 down)
        {
            Vector3 row0 = new Vector3(r[0], r[1], r[2]), row1 = new Vector3(r[3], r[4], r[5]), row2 = new Vector3(r[6], r[7], r[8]);
            centre = -(row0 * t.x + row1 * t.y + row2 * t.z);
            forward = row2.normalized;
            down = row1.normalized;
        }

        // From a placement fit
        public static void FromFit(float[] r, Vector3 t, out Vector3 centre, out Vector3 forward, out Vector3 down)
        {
            centre = t;
            forward = new Vector3(r[2], r[5], r[8]).normalized;
            down = new Vector3(r[1], r[4], r[7]).normalized;
        }

        // A camera's place in tracking space
        public static Pose ToTracking(KinectCalibration cal, Vector3 centre, Vector3 forward, Vector3 down)
        {
            Vector3 f = cal.rotation * KinectCalibration.ToUnity(forward);
            Vector3 up = cal.rotation * KinectCalibration.ToUnity(-down);
            if (f.sqrMagnitude < 1e-8f) f = Vector3.forward;
            if (up.sqrMagnitude < 1e-8f || Vector3.Cross(f, up).sqrMagnitude < 1e-8f) up = Vector3.up;
            return new Pose(cal.ToTracking(centre), Quaternion.LookRotation(f, up));
        }

        public static KinectCalibration Measured()
        {
            Vector3 look = RealRoom.StandInTracking - RealRoom.KinectTracking;
            look.y = 0f;
            return new KinectCalibration
            {
                rotation = Quaternion.LookRotation(look.normalized, Vector3.up), translation = RealRoom.KinectTracking,
                rmsMetres = -1f, date = "measured",
            };
        }

        // The half-angles of the view across and up from the lens
        public static Vector2 HalfAngles(float fx, float fy, int width, int height) =>
            new Vector2(Mathf.Atan2(width / 2f, Mathf.Max(1f, fx)), Mathf.Atan2(height / 2f, Mathf.Max(1f, fy)));

        public static List<(CameraPlace place, Pose pose)> Fallback()
        {
            var list = new List<(CameraPlace, Pose)>();
            foreach (var (name, foot, height) in RealRoom.Tripods)
            {
                Vector3 look = RealRoom.StandInTracking - foot;
                look.y = 0f;
                var at = new Vector3(foot.x, height, foot.z);
                list.Add((new CameraPlace { Name = name, HasPose = true }, new Pose(at, Quaternion.LookRotation(look.normalized, Vector3.up))));
            }
            return list;
        }

        // The cameras in /bodies
        public static List<CameraPlace> ParseBodies(string json)
        {
            if (!(MiniJson.Parse(json) is Dictionary<string, object> root) || !root.TryGetValue("phones", out object ph) || !(ph is List<object> phones))
                return null;
            var list = new List<CameraPlace>();
            foreach (object o in phones)
            {
                if (!(o is Dictionary<string, object> p)) continue;
                var c = new CameraPlace { Name = Text(p, "name"), Source = Text(p, "source"), PlacedBy = Text(p, "placed_by") };
                bool aligned = (p.TryGetValue("aligned", out object al) && al is bool b1 && b1) || (p.TryGetValue("placed", out object pl) && pl is bool b2 && b2);
                if (p.TryGetValue("pose", out object po) && po is Dictionary<string, object> pose)
                {
                    float[] r = Matrix(pose, "R");
                    float[] t = Numbers(pose, "t", 3);
                    if (r != null && t != null)
                    {
                        FromServicePose(r, new Vector3(t[0], t[1], t[2]), out c.Centre, out c.Forward, out c.Down);
                        c.HasPose = true;
                    }
                    float[] k = Matrix(pose, "K");
                    if (k != null && k[0] > 1f && k[4] > 1f)
                    {
                        c.Fx = k[0];
                        c.Fy = k[4];
                    }
                    float[] size = Numbers(pose, "size", 2);
                    if (size != null && size[0] > 1f && size[1] > 1f)
                    {
                        c.Width = Mathf.RoundToInt(size[0]);
                        c.Height = Mathf.RoundToInt(size[1]);
                    }
                }
                c.State = aligned && c.HasPose ? CameraPlace.Look.Placed : CameraPlace.Look.PlaceAgain;
                list.Add(c);
            }
            return list;
        }

        // The fits in a placement file by camera name
        public static Dictionary<string, CameraPlace> ParsePlacement(string json)
        {
            if (!(MiniJson.Parse(json) is Dictionary<string, object> root)) return null;
            var all = new Dictionary<string, CameraPlace>();
            foreach (var kv in root)
            {
                if (!(kv.Value is Dictionary<string, object> e)) continue;
                float[] r = Matrix(e, "R");
                float[] t = Numbers(e, "t", 3);
                if (r == null || t == null) continue;
                var c = new CameraPlace { Name = kv.Key, Saved = Text(e, "saved"), PlacedBy = Text(e, "method"), HasPose = true };
                if (Text(e, "board") == "the Kinect") c.Source = "kinect:color";
                FromFit(r, new Vector3(t[0], t[1], t[2]), out c.Centre, out c.Forward, out c.Down);
                all[kv.Key] = c;
            }
            return all;
        }

        public static List<CameraPlace> Recent(Dictionary<string, CameraPlace> placement, double hours = 12)
        {
            var list = new List<CameraPlace>();
            if (placement == null) return list;
            DateTime newest = DateTime.MinValue;
            foreach (var c in placement.Values)
                if (!c.IsKinect && ParseSaved(c.Saved, out DateTime s) && s > newest) newest = s;
            foreach (var c in placement.Values)
            {
                if (c.IsKinect) continue;
                bool dated = ParseSaved(c.Saved, out DateTime s);
                if (newest == DateTime.MinValue || (dated && (newest - s).TotalHours <= hours)) list.Add(c);
            }
            list.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            return list;
        }

        // The cameras the camera service lists, by device name, with whether each is disconnected
        public static Dictionary<string, bool> ParseCameraState(string json)
        {
            if (!(MiniJson.Parse(json) is Dictionary<string, object> root) || !root.TryGetValue("cams", out object cs) || !(cs is List<object> cams))
                return null;
            var gone = new Dictionary<string, bool>();
            foreach (object o in cams)
            {
                if (!(o is Dictionary<string, object> c)) continue;
                string name = Text(c, "device");
                if (name.Length == 0) name = Text(c, "name");
                if (name.Length == 0) continue;
                bool disconnected = Text(c, "state") == "disconnected";
                gone[name] = gone.TryGetValue(name, out bool before) ? before && disconnected : disconnected;
            }
            return gone;
        }

        // The stands to draw, from what is known
        public static List<CameraPlace> Choose(List<CameraPlace> service, Dictionary<string, CameraPlace> placement,
            Dictionary<string, bool> cameraState, Dictionary<string, CameraPlace> lastSeen)
        {
            List<CameraPlace> list;
            if (service != null)
            {
                list = new List<CameraPlace>();
                foreach (var s in service)
                {
                    if (s.IsKinect) continue;
                    var c = s.Copy();
                    if (c.State == CameraPlace.Look.PlaceAgain)
                    {
                        CameraPlace before = null;
                        if (lastSeen != null) lastSeen.TryGetValue(c.Name, out before);
                        if (before == null && placement != null) placement.TryGetValue(c.Name, out before);
                        if (before == null) continue;
                        c.Centre = before.Centre;
                        c.Forward = before.Forward;
                        c.Down = before.Down;
                        c.HasPose = true;
                    }
                    list.Add(c);
                }
            }
            else if (placement != null && cameraState != null)
            {
                list = new List<CameraPlace>();
                foreach (var kv in cameraState)
                    if (placement.TryGetValue(kv.Key, out var c) && !c.IsKinect) list.Add(c.Copy());
            }
            else if (placement != null) list = Recent(placement).ConvertAll(c => c.Copy());
            else return null;
            if (cameraState != null)
                foreach (var c in list)
                    if (cameraState.TryGetValue(c.Name, out bool gone) && gone) c.State = CameraPlace.Look.Hidden;
            return list;
        }

        public static Dictionary<string, Pose> ParseBaseStations(string json)
        {
            if (!(MiniJson.Parse(json) is Dictionary<string, object> root) || !root.TryGetValue("devices", out object dv) || !(dv is Dictionary<string, object> devices))
                return null;
            var bases = new Dictionary<string, Pose>();
            foreach (var kv in devices)
            {
                if (!kv.Key.StartsWith("base", StringComparison.Ordinal) || !(kv.Value is Dictionary<string, object> d)) continue;
                if (d.TryGetValue("valid", out object v) && v is bool ok && !ok) continue;
                float[] p = Numbers(d, "p", 3);
                float[] r = Matrix(d, "R");
                if (p == null || r == null) continue;
                bases[kv.Key] = BaseStationPose(p, r);
            }
            return bases;
        }

        public static Pose BaseStationPose(float[] p, float[] r)
        {
            var forward = new Vector3(-r[2], -r[5], r[8]);
            var up = new Vector3(r[1], r[4], -r[7]);             // F * second column
            if (forward.sqrMagnitude < 1e-8f) forward = Vector3.forward;
            if (up.sqrMagnitude < 1e-8f || Vector3.Cross(forward, up).sqrMagnitude < 1e-8f) up = Vector3.up;
            return new Pose(new Vector3(p[0], p[1], -p[2]), Quaternion.LookRotation(forward, up));
        }

        // The board's four corners in Kinect space from a board reading
        public static bool BoardCorners(string json, Vector3 colourOffset, out Vector3[] corners, out string saved)
        {
            corners = null;
            saved = "";
            if (!(MiniJson.Parse(json) is Dictionary<string, object> root)) return false;
            foreach (var kv in root)
            {
                if (!(kv.Value is Dictionary<string, object> e) || !Text(e, "source").StartsWith("kinect:", StringComparison.OrdinalIgnoreCase)) continue;
                float[] axes = Matrix(e, "axes_on_board");
                float[] at = Numbers(e, "camera_on_board_m", 3);
                if (axes == null || at == null) continue;
                Vector3 pk = new Vector3(at[0], at[1], at[2]);
                corners = new Vector3[4];
                Vector2 s = BoardSize;
                var board = new[] { Vector3.zero, new Vector3(s.x, 0f, 0f), new Vector3(s.x, s.y, 0f), new Vector3(0f, s.y, 0f) };
                for (int i = 0; i < 4; i++)
                {
                    Vector3 d = board[i] - pk;
                    var cam = new Vector3(axes[0] * d.x + axes[3] * d.y + axes[6] * d.z,
                                          axes[1] * d.x + axes[4] * d.y + axes[7] * d.z,
                                          axes[2] * d.x + axes[5] * d.y + axes[8] * d.z);
                    corners[i] = new Vector3(-cam.x, -cam.y, cam.z) + colourOffset;   // picture axes into Kinect space
                }
                saved = Text(e, "saved");
                return true;
            }
            return false;
        }

        public static bool ParseSaved(string s, out DateTime t) =>
            DateTime.TryParseExact(s ?? "", "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out t);

        static string Text(Dictionary<string, object> d, string key) => d.TryGetValue(key, out object v) && v is string s ? s : "";

        static float[] Numbers(Dictionary<string, object> d, string key, int count)
        {
            if (!d.TryGetValue(key, out object v) || !(v is List<object> list) || list.Count < count) return null;
            var f = new float[count];
            for (int i = 0; i < count; i++)
            {
                if (!(list[i] is double x)) return null;
                f[i] = (float)x;
            }
            return f;
        }

        // A 3 x 3 matrix given as three rows, row by row
        static float[] Matrix(Dictionary<string, object> d, string key)
        {
            if (!d.TryGetValue(key, out object v) || !(v is List<object> rows) || rows.Count < 3) return null;
            var m = new float[9];
            for (int r = 0; r < 3; r++)
            {
                if (!(rows[r] is List<object> row) || row.Count < 3) return null;
                for (int c = 0; c < 3; c++)
                {
                    if (!(row[c] is double x)) return null;
                    m[r * 3 + c] = (float)x;
                }
            }
            return m;
        }
    }
}
