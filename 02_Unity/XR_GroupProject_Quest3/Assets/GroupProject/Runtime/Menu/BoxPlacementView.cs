using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace XRE.GroupProject
{
    // The object service's placement answer: best floor spot, camera map and visibility grid
    public sealed class BoxPlacementView
    {
        public sealed class Spot
        {
            public bool Known;
            public Vector2 MapXY;
            public float YawDeg;
            public int Cameras, Reads;
            public string Words = "";
            public Vector3 KinectP;
            // False when no spot keeps 0.3 m clear of the boundary and STAND given
            public bool Clear = true;
            // The box's base in each camera's served picture, by camera index
            public readonly Dictionary<int, Vector2[]> Footprint = new Dictionary<int, Vector2[]>();
            public readonly Dictionary<int, int[]> SeenBy = new Dictionary<int, int[]>();
            // Its underside's 4 corners on the map, when the service gives them
            public Vector2[] FootprintXY = new Vector2[0];
            // True when its own best spot went to another object
            public bool GaveWay;
        }

        public sealed class Cam
        {
            public string Name = "";
            public int Index;
            public Vector2 MapXY;
            public float FacingDeg;
            public Vector2 Size;
        }

        public sealed class Grid
        {
            public float CellM, X0, Y0;
            public int Cols, Rows;
            // The map's frame in the Kinect's space
            public Vector3 Origin, Right = Vector3.right, Forward = Vector3.forward;
            public Vector2 ToMap(Vector3 kinect) => new Vector2(Vector3.Dot(kinect - Origin, Right), Vector3.Dot(kinect - Origin, Forward));
            public int[] Cameras = new int[0];         // row-major
            public bool Known => Cols > 0 && Rows > 0 && CellM > 0f && Cameras.Length >= Cols * Rows;
            public int At(int col, int row) => col >= 0 && col < Cols && row >= 0 && row < Rows ? Cameras[row * Cols + col] : 0;
            public float Width => Cols * CellM;
            public float Height => Rows * CellM;
        }

        public sealed class Live
        {
            public bool Known;
            public string State = "", Words = "";
            public Vector2 MapXY;
            public float YawDeg, ToBestM = -1f, TurnDeg;
            public int Cameras, Reads;
            public int[] Seen = new int[0];
            public Vector2[] FootprintXY = new Vector2[0];
            public readonly Dictionary<int, int[]> SeenBy = new Dictionary<int, int[]>();
            public bool PerCamera;

            public int ReadCount
            {
                get
                {
                    if (!PerCamera) return Seen.Length;
                    int n = 0;
                    foreach (var kv in SeenBy) n += kv.Value != null ? kv.Value.Length : 0;
                    return n;
                }
            }
        }

        public readonly Spot Best = new Spot();
        public readonly List<Cam> Cameras = new List<Cam>();
        public readonly Grid Map = new Grid();
        public readonly Live Now = new Live();
        // From the answer for several objects
        public string Id = "", Name = "";
        public int Order;
        public bool Kept;

        public static BoxPlacementView Parse(string json) => MiniJson.Parse(json ?? "") is Dictionary<string, object> root ? FromRoot(root) : null;

        public static BoxPlacementView FromRoot(Dictionary<string, object> root)
        {
            if (root == null) return null;
            var v = new BoxPlacementView { Id = Str(root, "id"), Name = Str(root, "name"), Order = (int)Num(root, "order") };
            v.Kept = root.TryGetValue("kept", out object kp) && kp is bool kept && kept;
            if (root.TryGetValue("best", out object b) && b is Dictionary<string, object> best)
            {
                v.Best.Known = true;
                v.Best.MapXY = V2(best, "map_xy");
                v.Best.YawDeg = Num(best, "yaw_deg");
                v.Best.Cameras = (int)Num(best, "cameras");
                v.Best.Reads = (int)Num(best, "reads");
                v.Best.Words = Str(best, "words");
                v.Best.KinectP = V3(best, "kinect_p");
                v.Best.Clear = !(best.TryGetValue("clear", out object cl) && cl is bool clear) || clear;
                v.Best.GaveWay = best.TryGetValue("gave_way", out object gw) && gw is bool gave && gave;
                v.Best.FootprintXY = Points(best, "footprint_xy");
                if (best.TryGetValue("seen_by", out object sb) && sb is List<object> seenBy) ReadSeenBy(seenBy, v.Best.SeenBy);
                if (best.TryGetValue("footprint_uv", out object fp) && fp is Dictionary<string, object> feet)
                    foreach (var kv in feet)
                        if (int.TryParse(kv.Key, NumberStyles.Integer, CultureInfo.InvariantCulture, out int index) && kv.Value is List<object> pts)
                        {
                            var list = new List<Vector2>();
                            foreach (var p in pts) if (p is List<object> uv && uv.Count >= 2) list.Add(new Vector2(D(uv[0]), D(uv[1])));
                            if (list.Count >= 3) v.Best.Footprint[index] = list.ToArray();
                        }
            }
            if (root.TryGetValue("cameras", out object c) && c is List<object> cams)
                foreach (var o in cams)
                    if (o is Dictionary<string, object> cam)
                        v.Cameras.Add(new Cam { Name = Str(cam, "name"), Index = (int)Num(cam, "index"), MapXY = V2(cam, "map_xy"), FacingDeg = Num(cam, "facing_deg"), Size = V2(cam, "size") });
            if (root.TryGetValue("map", out object m) && m is Dictionary<string, object> map)
            {
                v.Map.CellM = Num(map, "cell_m");
                v.Map.X0 = Num(map, "x0");
                v.Map.Y0 = Num(map, "y0");
                v.Map.Cols = (int)Num(map, "cols");
                v.Map.Rows = (int)Num(map, "rows");
                v.Map.Origin = V3(map, "origin");
                if (map.ContainsKey("right")) v.Map.Right = V3(map, "right");
                if (map.ContainsKey("forward")) v.Map.Forward = V3(map, "forward");
                if (map.TryGetValue("cameras", out object cells) && cells is List<object> counts)
                {
                    v.Map.Cameras = new int[counts.Count];
                    for (int i = 0; i < counts.Count; i++) v.Map.Cameras[i] = (int)D(counts[i]);
                }
            }
            if (root.TryGetValue("now", out object n) && n is Dictionary<string, object> now)
            {
                v.Now.State = Str(now, "state");
                v.Now.Known = now.ContainsKey("map_xy") && now["map_xy"] is List<object> && v.Now.State != "unseen";
                v.Now.MapXY = V2(now, "map_xy");
                v.Now.YawDeg = Num(now, "yaw_deg");
                v.Now.Cameras = now.TryGetValue("cameras", out object nc) && nc is List<object> seenBy ? seenBy.Count : (int)Num(now, "cameras");
                if (now.TryGetValue("seen_by", out object nsb) && nsb is List<object> nowSeenBy)
                {
                    v.Now.PerCamera = true;
                    ReadSeenBy(nowSeenBy, v.Now.SeenBy);
                    v.Now.Cameras = v.Now.SeenBy.Count;
                }
                int reads = 0;
                foreach (var kv in v.Now.SeenBy) reads += kv.Value.Length;
                v.Now.Reads = now.ContainsKey("reads") ? (int)Num(now, "reads") : reads;
                v.Now.ToBestM = now.ContainsKey("to_best_m") ? Num(now, "to_best_m") : -1f;
                v.Now.TurnDeg = Num(now, "turn_deg");
                v.Now.Words = Str(now, "words");
                v.Now.FootprintXY = Points(now, "footprint_xy");
                if (now.TryGetValue("seen", out object sn) && sn is List<object> seen)
                {
                    v.Now.Seen = new int[seen.Count];
                    for (int i = 0; i < seen.Count; i++) v.Now.Seen[i] = (int)D(seen[i]);
                }
            }
            return v;
        }

        static void ReadSeenBy(List<object> list, Dictionary<int, int[]> into)
        {
            foreach (var o in list)
                if (o is Dictionary<string, object> sbc && sbc.TryGetValue("markers", out object mk) && mk is List<object> codes)
                {
                    var read = new List<int>();
                    foreach (var code in codes) read.Add((int)D(code));
                    into[(int)Num(sbc, "index")] = read.ToArray();
                }
        }

        public static string Query(IList<Vector2> boundary, Vector2? stand)
        {
            var q = new System.Text.StringBuilder();
            if (boundary != null && boundary.Count >= 3)
            {
                q.Append("&boundary=");
                for (int i = 0; i < boundary.Count; i++)
                {
                    if (i > 0) q.Append(';');
                    q.Append(Cm(boundary[i].x)).Append(',').Append(Cm(boundary[i].y));
                }
            }
            if (stand.HasValue) q.Append("&stand=").Append(Cm(stand.Value.x)).Append(',').Append(Cm(stand.Value.y));
            return q.ToString();
        }

        static string Cm(float metres) => (Mathf.Round(metres * 100f) / 100f).ToString("0.00", CultureInfo.InvariantCulture);

        public static Vector2 InTile(Vector2 uv, float servedW, int texW, int texH, float tileW, float tileH) =>
            InTile(servedW > 1f && texW > 0 ? uv * (texW / servedW) : uv, texW, texH, tileW, tileH);

        // A marker's 4 corners in a tile
        public static List<Vector2> MarkInTile(float[] uv, float servedW, int texW, int texH, float tileW, float tileH)
        {
            if (uv == null || uv.Length < 8) return null;
            var pts = new List<Vector2>(4);
            for (int i = 0; i < 4; i++) pts.Add(InTile(new Vector2(uv[2 * i], uv[2 * i + 1]), servedW, texW, texH, tileW, tileH));
            return pts;
        }

        public static Vector2 ToPicture(Grid g, Vector2 mapXY, float w, float h)
        {
            if (g == null || !g.Known) return new Vector2(w / 2f, h / 2f);
            float scale = Mathf.Min(w / g.Width, h / g.Height);
            float ox = (w - g.Width * scale) / 2f, oy = (h - g.Height * scale) / 2f;
            return new Vector2(ox + (mapXY.x - g.X0) * scale, oy + (g.Y0 + g.Height - mapXY.y) * scale);
        }

        public static float Scale(Grid g, float w, float h) => g == null || !g.Known ? 1f : Mathf.Min(w / g.Width, h / g.Height);

        // A picture's footprint in a tile that shows it fitted inside
        public static Vector2 InTile(Vector2 uv, int pictureW, int pictureH, float tileW, float tileH)
        {
            if (pictureW <= 0 || pictureH <= 0) return uv;
            float k = Mathf.Min(tileW / pictureW, tileH / pictureH);
            float ox = (tileW - pictureW * k) / 2f, oy = (tileH - pictureH * k) / 2f;
            return new Vector2(ox + uv.x * k, oy + uv.y * k);
        }

        // The live line
        public static string SeenBy(int cameras) => cameras == 1 ? "Seen by 1 camera" : $"Seen by {cameras} cameras";

        // [[x, y], ...] as points
        static Vector2[] Points(Dictionary<string, object> d, string key)
        {
            if (!d.TryGetValue(key, out object o) || !(o is List<object> list)) return new Vector2[0];
            var pts = new List<Vector2>();
            foreach (var p in list) if (p is List<object> xy && xy.Count >= 2) pts.Add(new Vector2(D(xy[0]), D(xy[1])));
            return pts.Count >= 3 ? pts.ToArray() : new Vector2[0];
        }

        static float D(object o) => o is double d ? (float)d : o is long l ? l : o is int i ? i : 0f;
        static float Num(Dictionary<string, object> d, string key) => d.TryGetValue(key, out object o) ? D(o) : 0f;
        static string Str(Dictionary<string, object> d, string key) => d.TryGetValue(key, out object o) && o is string s ? s : "";
        static Vector3 V3(Dictionary<string, object> d, string key) =>
            d.TryGetValue(key, out object o) && o is List<object> l && l.Count >= 3 ? new Vector3(D(l[0]), D(l[1]), D(l[2])) : Vector3.zero;
        static Vector2 V2(Dictionary<string, object> d, string key) =>
            d.TryGetValue(key, out object o) && o is List<object> l && l.Count >= 2 ? new Vector2(D(l[0]), D(l[1])) : Vector2.zero;
    }
}
