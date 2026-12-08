using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;

namespace XRE.GroupProject
{
    // The board as one camera's newest picture shows it
    public sealed class BoardInView
    {
        public bool Checked;
        public int Points, PointsOf = 92, Corners, CornersOf = 24, Of = 24, Codes, CodesOf = 17;
        public bool Seen, Readable, Whole;
        public string[] OffEdges = new string[0];
        public string Message = "", Fix = "";
    }

    // One camera's board as the camera service counts it at full size by the board reader's own rule
    public sealed class BoardView
    {
        public int N, Points, PointsOf = 92, Corners, CornersOf = 24, Codes, CodesOf = 17, Width, Height;
        public string Name = "", Source = "", Message = "", Fix = "";
        public bool Seen, Readable, Whole;
        public string[] OffEdges = new string[0];
        public float AgeSeconds = -1f;

        public string Count => $"{Points} of {PointsOf} board points";
    }

    // Where a camera stands, most specific cause first
    public enum CameraState { None, NotConnected, Waiting, NoPictures, ReadingBoard, BoardNotInView, NotPlaced, Placing, NotInRoom, NotRecognised, InRoom, Checked, PersonNotFollowed }

    // States of the headset, wands and room link, from not tracked to placed and checked by the body
    public enum RoomState { None, NotTracked, NotWorn, TipNotCalibrated, BoardNotInRoom, Looking, Touching, Placing, Stale, NotRecognised, Placed, Checked }

    // The room's link to the Kinect
    public enum RoomLink { None, Stale, Current }

    // One sensor's line
    public sealed class SensorLine
    {
        public CameraState Camera;
        public RoomState Room;
        public string Status = "", Fix = "", Reason = "";
        public UiTone Tone;
        public bool Toned;
        public float ErrorCm = -1f;
        public int Step;
        public HelpKind Help;
    }

    // Which calibration steps are running, which changes what a status line says
    public struct RunningSteps
    {
        public bool BoardReading;
        public bool BoardInRoom;
        public bool TouchCheck;
        public bool Tip, Looking, Touching;
        public int Corner;
        public string LookLine;      // the board look's status while it runs
    }

    // Records the last attempt to place the board in the room: outcome, reason, age and look error (cm)
    public sealed class RoomAttempt
    {
        public bool ByLook, Ok, Pending;
        public string Reason = "", Line = "";
        public float AgeSeconds = -1f, TouchDiffCm = -1f;
    }

    // What the camera rows are worked out from besides the skeleton service's rows
    public sealed class CameraContext
    {
        public Func<string, float> TouchCm;
        public IList<BoardView> Live;
        public BoardResult Read;
        public float ReadAgeSeconds = -1f;
        public RoomLink Room;
        public RunningSteps Running;
    }

    // One sensor as the skeleton service's GET /cameras lists it
    public sealed class SensorRow
    {
        public string Name = "", Source = "", State = "", Reason = "", Fix = "", PlacedBy = "";
        public bool Detected;
        public float Fps, DelayMs = -1f, FitCm = -1f;
        public BoardInView Board;

        public bool IsKinectBody => Source == "kinect:body";
        public bool IsKinectColour => Source.StartsWith("kinect:", StringComparison.Ordinal) && !IsKinectBody;
        public bool IsPhone => !Source.StartsWith("kinect:", StringComparison.Ordinal);
        public bool Placed => PlacedBy.Length > 0;
    }

    // The skeleton service's GET /selftest
    public sealed class SelfTest
    {
        public bool Ok, ModelOk;
        public string Message = "", ModelMessage = "", Picture = "", Gpu = "";
        public int Persons, JointsFound = -1;
        public float TotalMs = -1f, DelayMs = -1f;
        public List<SensorRow> Cameras = new List<SensorRow>();
    }

    public enum SensorKind { Kinect, Phone, Headset, BaseStations }

    // Why a sensor is not seen, each with its own Show me how page
    public enum HelpKind { None, Phone, Kinect, BoardCutOff, Wands, Headset, HeadsetReader, BaseStation, PostureService, NotWorn }

    // How one of the four progress segments of a sensor's row is drawn
    public enum SegmentLook { Todo, Current, Done, Problem }

    // One row of the Calibrating page
    public sealed class SensorProgress
    {
        public SensorKind Kind;
        public string Key = "", Name = "", KindText = "";
        public int Step;
        public bool NotSeen, LeftOut;
        public HelpKind Help;
        public CameraState Camera;
        public RoomState Room;
        public string State = "", Reason = "", Fix = "";
        public string Status = "";
        public UiTone Tone;
        public bool Toned;
        public float ErrorCm = -1f;
        public string ServiceName = "";
        public BoardView Live;
        public int Missing, MissingCount;

        // The error is past the caution band
        public bool PlaceAgain => !LeftOut && !NotSeen && Step >= 3 && ErrorCm > SensorStatus.CautionUpToCm;
        public bool Waiting => !NotSeen && Step == 0;
    }

    // The words and colours of the guided calibration and the system check, worked out from what the services say
    public static class SensorStatus
    {
        // Error bands
        public const float SafeBelowCm = 2f, CautionUpToCm = 5f;
        public const float CheckedWithinCm = 10f;
        public const int BoardSquares = 35, BoardPoints = 92;
        public const float PlacingSeconds = 30f, BoardViewFreshSeconds = 5f, BoardReadFreshSeconds = 1800f;

        public const string RoomFix = "Calibrate on the main menu.";
        public const string StaleFix = "Calibrate again on the main menu.";
        public const string AgainFix = "Calibrate again on the main menu.";
        public const string KinectFix = "Check the Kinect is plugged in and the Kinect bridge is running.";
        public const string PhoneFix = "Open the camera page on the phone and press Start camera.";

        static readonly string[] NotSeenStates = { "not connected", "waiting for permission", "paused", "starting", "no pictures", "no frames" };

        public static bool Seen(SensorRow r) => r != null && Array.IndexOf(NotSeenStates, r.State) < 0;

        // Resting or opening
        public static bool Settling(SensorRow r) => r != null && (r.State == "paused" || r.State == "starting");

        public static UiTone Band(float cm) => cm < SafeBelowCm ? UiTone.Safe : cm <= CautionUpToCm ? UiTone.Caution : UiTone.High;

        public static bool CheckedBy(float touchCm, float fitCm) => touchCm >= 0f || (fitCm >= 0f && fitCm <= CheckedWithinCm);

        // The error a row shows
        public static float ErrorOf(float touchCm, float fitCm) => touchCm >= 0f ? touchCm : fitCm;

        static string Cm(float cm) => cm.ToString("0.0", CultureInfo.InvariantCulture) + " cm";

        static string Str(Dictionary<string, object> d, string key) => d.TryGetValue(key, out object v) && v is string s ? s : "";
        static float Num(Dictionary<string, object> d, string key, float otherwise) => d.TryGetValue(key, out object v) && v is double x ? (float)x : otherwise;
        static bool Flag(Dictionary<string, object> d, string key) => d.TryGetValue(key, out object v) && v is bool b && b;

        static SensorRow Row(Dictionary<string, object> d)
        {
            var r = new SensorRow
            {
                Name = Str(d, "name"), Source = Str(d, "source"), State = Str(d, "state"), Detected = Flag(d, "detected"),
                Reason = Str(d, "reason"), Fix = Str(d, "fix"), Fps = Num(d, "fps", 0f), DelayMs = Num(d, "delay_ms", -1f),
                PlacedBy = Str(d, "placed_by"), FitCm = Num(d, "fit_cm", -1f),
            };
            if (d.TryGetValue("board", out object b) && b is Dictionary<string, object> board)
            {
                bool judged = board.ContainsKey("checked");
                var v = new BoardInView
                {
                    Checked = Flag(board, "checked"),
                    Corners = (int)Num(board, "corners", 0f), Of = (int)Num(board, "of", judged ? BoardPoints : 24f),
                    Codes = (int)Num(board, "codes", 0f), CodesOf = (int)Num(board, "codes_of", 17f),
                    Seen = Flag(board, "seen"), Whole = Flag(board, "whole"), OffEdges = Edges(board),
                    Message = Str(board, "message"), Fix = Str(board, "fix"),
                };
                v.Points = (int)Num(board, "points", v.Corners);
                v.PointsOf = (int)Num(board, "points_of", judged ? v.Of : BoardPoints);
                v.CornersOf = (int)Num(board, "corners_of", judged ? v.PointsOf : 24f);
                v.Readable = board.ContainsKey("readable") ? Flag(board, "readable") : v.Whole;
                r.Board = v;
            }
            return r;
        }

        static string[] Edges(Dictionary<string, object> d)
        {
            var names = new List<string>();
            if (d.TryGetValue("off_edges", out object e) && e is List<object> edges)
                foreach (var x in edges) if (x is string s && s.Length > 0) names.Add(s);
            return names.ToArray();
        }

        // The camera service's GET /boards
        public static List<BoardView> ParseBoards(string json)
        {
            if (!(MiniJson.Parse(json) is Dictionary<string, object> root) || !root.TryGetValue("cameras", out object cams) || !(cams is List<object> items)) return null;
            var list = new List<BoardView>();
            foreach (var item in items)
            {
                if (!(item is Dictionary<string, object> d)) continue;
                var v = new BoardView
                {
                    N = (int)Num(d, "n", 0f), Name = Str(d, "name"), Source = Str(d, "source"),
                    Points = (int)Num(d, "points", 0f), PointsOf = (int)Num(d, "points_of", BoardPoints),
                    Corners = (int)Num(d, "corners", 0f), CornersOf = (int)Num(d, "corners_of", 24f),
                    Codes = (int)Num(d, "codes", 0f), CodesOf = (int)Num(d, "codes_of", 17f),
                    Seen = Flag(d, "seen"), Whole = Flag(d, "whole"), Message = Str(d, "message"), Fix = Str(d, "fix"),
                    AgeSeconds = Num(d, "age_s", -1f), OffEdges = Edges(d),
                };
                v.Readable = d.ContainsKey("readable") ? Flag(d, "readable") : v.Whole;
                if (d.TryGetValue("size", out object sz) && sz is List<object> size && size.Count >= 2 && size[0] is double w && size[1] is double h)
                {
                    v.Width = (int)w;
                    v.Height = (int)h;
                }
                list.Add(v);
            }
            return list;
        }

        // The full-size board count of the camera with this source, or null
        public static BoardView LiveFor(IList<BoardView> live, string source, string name)
        {
            if (live == null) return null;
            if (!string.IsNullOrEmpty(source))
                foreach (var v in live) if (v != null && v.Source == source) return v;
            if (!string.IsNullOrEmpty(name))
                foreach (var v in live) if (v != null && string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase)) return v;
            return null;
        }

        // The board reader's entry for the camera with this source, or null
        public static BoardCamera ReadFor(BoardResult read, string source, string name)
        {
            if (read == null || read.cameras == null) return null;
            if (!string.IsNullOrEmpty(source))
                foreach (var c in read.cameras) if (c != null && c.source == source) return c;
            if (!string.IsNullOrEmpty(name))
                foreach (var c in read.cameras) if (c != null && string.Equals(c.name, name, StringComparison.OrdinalIgnoreCase)) return c;
            return null;
        }

        public static BoardView NowInView(BoardView live, BoardInView service)
        {
            if (live != null && (live.AgeSeconds < 0f || live.AgeSeconds <= BoardViewFreshSeconds)) return live;
            if (service == null || !service.Checked) return null;
            string message = service.Message.Length > 0 ? service.Message : service.Fix;
            string fix = service.Message.Length > 0 && service.Fix.StartsWith(service.Message, StringComparison.Ordinal)
                ? service.Fix.Substring(service.Message.Length).Trim() : service.Message.Length > 0 ? service.Fix : "";
            return new BoardView
            {
                Points = service.Points, PointsOf = service.PointsOf > 0 ? service.PointsOf : BoardPoints, Seen = service.Seen,
                Corners = service.Corners, CornersOf = service.CornersOf, Codes = service.Codes, CodesOf = service.CodesOf,
                Readable = service.Readable, Whole = service.Whole, OffEdges = service.OffEdges ?? new string[0], Message = message, Fix = fix,
            };
        }

        // Whether a readable board runs off the picture
        public static bool RunsOff(BoardView v) => v != null && v.Readable && !v.Whole && v.OffEdges != null && v.OffEdges.Length > 0;

        // "the left edge", "the left and top edges"
        public static string EdgesText(string[] edges)
        {
            if (edges == null || edges.Length == 0) return "an edge";
            if (edges.Length == 1) return $"the {edges[0]} edge";
            return "the " + string.Join(", ", edges, 0, edges.Length - 1) + " and " + edges[edges.Length - 1] + " edges";
        }

        static List<SensorRow> Rows(object cameras)
        {
            var list = new List<SensorRow>();
            if (cameras is List<object> items)
                foreach (var item in items)
                    if (item is Dictionary<string, object> d) list.Add(Row(d));
            return list;
        }

        // GET /cameras
        public static List<SensorRow> ParseCameras(string json)
        {
            if (!(MiniJson.Parse(json) is Dictionary<string, object> root) || !root.TryGetValue("cameras", out object cams) || !(cams is List<object>)) return null;
            return Rows(cams);
        }

        // GET /selftest
        public static SelfTest ParseSelfTest(string json)
        {
            if (!(MiniJson.Parse(json) is Dictionary<string, object> root) || !root.ContainsKey("model")) return null;
            var t = new SelfTest { Ok = Flag(root, "ok"), Message = Str(root, "message") };
            if (root.TryGetValue("model", out object m) && m is Dictionary<string, object> model)
            {
                t.ModelOk = Flag(model, "ok");
                t.ModelMessage = Str(model, "message");
                t.Picture = Str(model, "picture");
                t.Persons = (int)Num(model, "persons", 0f);
                t.JointsFound = (int)Num(model, "joints_found", -1f);
                t.TotalMs = Num(model, "total_ms", -1f);
            }
            if (root.TryGetValue("gpu", out object g) && g is Dictionary<string, object> gpu) t.Gpu = Str(gpu, "name");
            if (root.TryGetValue("live", out object l) && l is Dictionary<string, object> live) t.DelayMs = Num(live, "delay_ms", -1f);
            if (root.TryGetValue("cameras", out object c)) t.Cameras = Rows(c);
            return t;
        }

        // The answer of POST /selftest_reference
        public static bool ParseAnswer(string json, out string message)
        {
            message = "";
            if (!(MiniJson.Parse(json) is Dictionary<string, object> root)) return false;
            message = Str(root, "message");
            return Flag(root, "ok");
        }

        public static string AddressIn(string text)
        {
            var m = Regex.Match(text ?? "", @"https?://[^\s,;()]+");
            return m.Success ? m.Value.TrimEnd('.', ',', ';', ':') : "";
        }

        // the checklist of the Calibrate page

        public static bool EveryBoardWhole(IList<SensorRow> rows)
        {
            int cameras = 0;
            if (rows != null)
                foreach (var r in rows)
                {
                    if (r.IsKinectBody) continue;
                    cameras++;
                    if (r.Board == null || !r.Board.Whole) return false;
                }
            return cameras > 0;
        }

        // Every camera has the board in view
        public static bool EveryBoardInView(IList<SensorRow> rows, IList<BoardView> live, BoardResult read, float readAgeSeconds)
        {
            int cameras = 0;
            if (rows != null)
                foreach (var r in rows)
                {
                    if (r.IsKinectBody) continue;
                    cameras++;
                    string source = r.Source.Length > 0 ? r.Source : r.IsKinectColour ? "kinect:color" : "";
                    var c = ReadFor(read, source, r.Name);
                    var now = NowInView(LiveFor(live, source, r.Name), r.Board);
                    bool recent = c != null && (readAgeSeconds < 0f || readAgeSeconds <= BoardReadFreshSeconds);
                    bool inView = recent && c.Seen ? true : now != null ? now.Readable : c != null ? c.Seen : r.Board != null && r.Board.Whole;
                    if (!inView) return false;
                }
            return cameras > 0;
        }

        // Every phone the service knows sends pictures
        public static bool EveryPhoneStreaming(IList<SensorRow> rows)
        {
            int phones = 0;
            if (rows != null)
                foreach (var r in rows)
                {
                    if (!r.IsPhone) continue;
                    phones++;
                    if (!Seen(r)) return false;
                }
            return phones > 0;
        }

        static string Or(string a, string b) => string.IsNullOrEmpty(a) ? b : a;
        static string Then(string what, string then) => what.TrimEnd('.', ' ') + ", then " + then + ".";
        static string LowerFirst(string s) => string.IsNullOrEmpty(s) ? "" : char.ToLowerInvariant(s[0]) + s.Substring(1);

        // One camera's line, most specific cause first
        public static SensorLine ForCamera(SensorRow row, bool kinect, BoardView live, BoardCamera read, float readAgeSeconds, RoomLink room, float touchCm, RunningSteps running)
        {
            var l = new SensorLine();
            if (row == null || Settling(row))
            {
                l.Camera = CameraState.Waiting;
                l.Status = "Waiting to be seen";
                l.Fix = "It starts by itself in a few seconds.";
                return l;
            }
            if (row.State == "not connected" || row.State == "waiting for permission" || row.State == "no frames" || row.State == "no pictures")
            {
                bool asking = row.State == "waiting for permission", none = row.State == "no pictures";
                l.Camera = none ? CameraState.NoPictures : CameraState.NotConnected;
                l.Help = kinect ? HelpKind.Kinect : HelpKind.Phone;
                l.Status = asking ? "Waiting for Allow on the phone" : none ? "No pictures" : "Not connected";
                l.Reason = UiCopy.Clean(row.Reason);
                l.Fix = Or(UiCopy.Clean(row.Fix), kinect ? KinectFix : asking ? "Tap Allow on the phone." : none ? "Keep the camera page in front on the phone, with the screen on." : PhoneFix);
                Tone(l, UiTone.Caution);
                return l;
            }
            if (running.BoardReading)
            {
                l.Camera = CameraState.ReadingBoard;
                l.Step = 2;
                l.Status = "Reading the board";
                l.Fix = "Keep the board still until the reading ends.";
                return l;
            }

            var now = NowInView(live, row.Board);
            bool placed = row.Placed || touchCm >= 0f || (kinect && room == RoomLink.Current);
            bool found = read != null && read.Seen, missed = read != null && !read.Seen;
            bool recent = read != null && (readAgeSeconds < 0f || readAgeSeconds <= BoardReadFreshSeconds);
            bool nowReadable = now != null && now.Readable, nowNot = now != null && !now.Readable;
            bool notInView = missed ? !nowReadable : found && recent ? false : nowNot && !placed;
            if (notInView)
            {
                l.Camera = CameraState.BoardNotInView;
                l.Step = 1;
                l.Help = HelpKind.BoardCutOff;
                l.Status = "Board not in view" + (now != null ? ": " + now.Count : "");
                l.Reason = now != null && now.Message.Length > 0 ? UiCopy.Clean(now.Message)
                    : now != null ? $"The board reader can read only {now.Count}; it needs 30."
                    : "The last board reading did not find the board in its picture.";
                l.Fix = Then(now != null && now.Fix.Length > 0 ? UiCopy.Clean(now.Fix) : $"Stand the board so all {BoardSquares} squares show", missed ? "read the board again" : "read the board");
                Tone(l, UiTone.Caution);
                return l;
            }
            if (!placed)
            {
                l.Camera = CameraState.NotPlaced;
                l.Step = 1;
                if (found && readAgeSeconds >= 0f && readAgeSeconds < PlacingSeconds)
                {
                    l.Camera = CameraState.Placing;
                    l.Step = 2;
                    l.Status = "Placing from the board";
                    l.Fix = "Wait a few seconds.";
                    return l;
                }
                if (found && recent) { l.Status = "Board read, not placed"; l.Fix = "Read the board again."; }
                else if (missed) { l.Status = "Board in view now, not read"; l.Fix = "Read the board again."; }
                else if (nowReadable) { l.Status = "Board in view, not placed yet"; l.Fix = "Read the board."; }
                else if (found) { l.Status = "Board read, not placed"; l.Fix = "Read the board again."; }
                else { l.Status = "Not placed yet"; l.Fix = "Lay the board where it sees all of it, then read the board."; }
                if (!found && RunsOff(now))
                {
                    l.Status = "Board in view, runs off " + EdgesText(now.OffEdges);
                    l.Reason = UiCopy.Clean(now.Message);
                    l.Fix = (missed ? "Read the board again" : "Read the board") + ", or move it inward first.";
                }
                if (found || missed || nowReadable) Tone(l, UiTone.Caution);
                return l;
            }
            if (room != RoomLink.Current)
            {
                l.Camera = CameraState.NotInRoom;
                l.Step = 2;
                l.Status = KinectTwin.NotInRoomText;
                l.Fix = running.BoardInRoom ? "Wait while the board is placed in your room." : room == RoomLink.Stale ? StaleFix : RoomFix;
                Tone(l, UiTone.Caution);
                return l;
            }
            if (row.State == "not recognised")
            {
                l.Camera = CameraState.NotRecognised;
                l.Step = 2;
                l.Status = NotRecognisedText;
                l.Reason = Or(UiCopy.Clean(row.Reason), NotRecognisedReason);
                l.Fix = StaleFix;
                Tone(l, UiTone.Caution);
                return l;
            }
            float fit = row.Placed ? row.FitCm : -1f;
            string again = kinect ? AgainFix : "Place it again.";
            if (touchCm >= 0f || (fit >= 0f && fit <= CheckedWithinCm))
            {
                l.Camera = CameraState.Checked;
                l.Step = 4;
                l.ErrorCm = touchCm >= 0f ? touchCm : fit;
                l.Status = (touchCm >= 0f ? "Checked, within " : "Checked by the board, within ") + Cm(l.ErrorCm);
                l.Fix = l.ErrorCm > CautionUpToCm ? again : "";
                Tone(l, Band(l.ErrorCm));
            }
            else
            {
                l.Camera = CameraState.InRoom;
                l.Step = 3;
                l.ErrorCm = fit;
                l.Status = "In your room" + (fit >= 0f ? ", fit " + Cm(fit) : "");
                l.Fix = fit > CautionUpToCm ? again : running.TouchCheck ? "Touch its lens with the wand tip and pull the trigger." : "Touch its lens with the wand tip to check it.";
                if (fit >= 0f) Tone(l, Band(fit));
            }
            if (row.State == "outside the room" || row.State == "someone else in view")
            {
                bool outside = row.State == "outside the room";
                l.Camera = CameraState.PersonNotFollowed;
                l.Status = outside ? "You are outside the boundary" : "Someone else in view";
                l.Reason = UiCopy.Clean(row.Reason);
                l.Fix = Or(UiCopy.Clean(row.Fix), outside ? "Come back inside the boundary." : "The person wearing the headset should step into view.");
                Tone(l, UiTone.Caution);
            }
            return l;
        }

        public const string NotRecognisedText = "Placement may be off";
        public const string NotRecognisedReason = "The person in view is not where the headset is, so the placement may be off.";

        static void Tone(SensorLine l, UiTone t)
        {
            l.Tone = t;
            l.Toned = true;
        }

        static void Tone(SensorProgress p, UiTone t)
        {
            p.Tone = t;
            p.Toned = true;
        }

        // A row takes its line
        static SensorProgress Apply(SensorProgress p, SensorLine l)
        {
            p.Camera = l.Camera;
            p.Room = l.Room;
            p.Status = l.Status;
            p.Fix = l.Fix;
            p.Reason = l.Reason;
            p.Help = l.Help;
            p.ErrorCm = l.ErrorCm;
            p.Step = l.Step;
            p.Tone = l.Tone;
            p.Toned = l.Toned;
            p.NotSeen = l.Camera == CameraState.NotConnected || l.Camera == CameraState.NoPictures || l.Room == RoomState.NotTracked;
            return p;
        }

        static float TouchOf(CameraContext c, string name) => c.TouchCm != null ? c.TouchCm(name) : -1f;

        // A phone's row
        public static SensorProgress Camera(SensorRow r, CameraContext c)
        {
            c ??= new CameraContext();
            var p = new SensorProgress
            {
                Kind = SensorKind.Phone, Key = r.Source.Length > 0 ? r.Source : r.Name, Name = UiCopy.DeviceName(r.Name), KindText = "Phone camera",
                ServiceName = r.Name, State = r.State,
            };
            p.Live = NowInView(LiveFor(c.Live, r.Source, r.Name), r.Board);
            return Apply(p, ForCamera(r, false, p.Live, ReadFor(c.Read, r.Source, r.Name), c.ReadAgeSeconds, c.Room, TouchOf(c, r.Name), c.Running));
        }

        // The Kinect's row
        public static SensorProgress Kinect(SensorRow body, SensorRow colour, CameraContext c)
        {
            c ??= new CameraContext();
            var p = new SensorProgress { Kind = SensorKind.Kinect, Key = "kinect", Name = "Kinect", KindText = "Colour and depth", ServiceName = colour != null ? colour.Name : "Kinect colour" };
            var row = KinectRow(body, colour);
            p.State = row != null ? row.State : "";
            string source = colour != null && colour.Source.Length > 0 ? colour.Source : "kinect:color";
            p.Live = NowInView(LiveFor(c.Live, source, p.ServiceName), row?.Board);
            return Apply(p, ForCamera(row, true, p.Live, ReadFor(c.Read, source, p.ServiceName), c.ReadAgeSeconds, c.Room, TouchOf(c, "Kinect"), c.Running));
        }

        // The Kinect as one camera
        static SensorRow KinectRow(SensorRow body, SensorRow colour)
        {
            if (body == null && colour == null) return null;
            bool bodySeen = Seen(body), colourSeen = Seen(colour);
            SensorRow said;
            if (bodySeen || colourSeen) said = colourSeen && colour.State == "not recognised" ? colour : bodySeen ? body : colour;
            else said = body != null && !Settling(body) ? body : colour ?? body;
            return new SensorRow
            {
                Name = colour != null ? colour.Name : "Kinect colour", Source = colour != null && colour.Source.Length > 0 ? colour.Source : "kinect:color",
                State = said.State, Detected = said.Detected, Reason = said.Reason, Fix = said.Fix,
                PlacedBy = colour != null ? colour.PlacedBy : "", FitCm = colour != null ? colour.FitCm : -1f, Board = colour?.Board,
            };
        }

        // A camera row while the skeleton service does not answer
        public static SensorProgress ServiceDown(SensorProgress p)
        {
            p.NotSeen = true;
            p.Help = HelpKind.PostureService;
            p.Camera = CameraState.NotConnected;
            p.Step = 0;
            p.ErrorCm = -1f;
            p.Reason = "The posture service is not answering.";
            p.Fix = SystemChecks.StartService;
            p.Status = "Posture service not answering";
            Tone(p, UiTone.Caution);
            return p;
        }

        public static SensorLine ForRoom(RoomLink link, VrPlacement placement, string staleWhy, RoomAttempt last, bool notRecognised,
            bool tipKnown, bool lookAvailable, RunningSteps running)
        {
            var l = new SensorLine();
            if (running.Tip)
            {
                l.Room = RoomState.TipNotCalibrated;
                l.Step = 1;
                l.Status = "Turn the wand about its tip";
                l.Fix = "Keep the tip on one point while the wand turns.";
                return l;
            }
            if (running.Looking)
            {
                l.Room = RoomState.Looking;
                l.Step = 2;
                l.Status = "Looking at the board";
                l.Fix = Or(running.LookLine, "Keep your head still and look at the board.");
                return l;
            }
            if (running.Touching)
            {
                l.Room = RoomState.Touching;
                l.Step = 2;
                l.Status = $"Touch corner {Mathf.Clamp(running.Corner, 0, 3) + 1} of 4";
                l.Fix = "Hold the wand tip on it and pull the trigger.";
                return l;
            }
            bool lookFailed = last != null && last.ByLook && !last.Ok;
            if (link == RoomLink.Current)
            {
                if (notRecognised)
                {
                    l.Room = RoomState.NotRecognised;
                    l.Step = 2;
                    l.Status = NotRecognisedText;
                    l.Reason = NotRecognisedReason;
                    l.Fix = StaleFix;
                    Tone(l, UiTone.Caution);
                    return l;
                }
                if (placement != null && placement.check_cm >= 0f && !placement.stale)
                {
                    l.Room = RoomState.Checked;
                    l.Step = 4;
                    l.ErrorCm = placement.check_cm;
                    l.Status = "Checked, within " + Cm(l.ErrorCm);
                    l.Fix = l.ErrorCm > CautionUpToCm ? AgainFix : "";
                    Tone(l, Band(l.ErrorCm));
                    return l;
                }
                l.Room = RoomState.Placed;
                l.Step = 3;
                l.ErrorCm = placement != null ? placement.quality_cm : -1f;
                l.Status = "Placed" + How(placement, last) + (l.ErrorCm >= 0f ? ", within " + Cm(l.ErrorCm) : "")
                    + (last != null && last.ByLook && last.Ok && last.TouchDiffCm >= 0f ? ", " + Cm(last.TouchDiffCm) + " from the corner touch" : "");
                l.Fix = l.ErrorCm > CautionUpToCm ? AgainFix : "It is checked by itself once you stand in the Kinect's view with the headset on.";
                if (l.ErrorCm >= 0f) Tone(l, Band(l.ErrorCm));
                return l;
            }
            if (link == RoomLink.Stale)
            {
                l.Room = RoomState.Stale;
                l.Step = 2;
                l.Status = MovedLine(staleWhy);
                l.Reason = string.IsNullOrEmpty(staleWhy) ? "" : UiCopy.Clean(staleWhy);
                l.Fix = StaleFix;
                Tone(l, UiTone.Caution);
                return l;
            }
            if (last != null && last.Ok && last.Pending)
            {
                l.Room = RoomState.Placing;
                l.Step = 2;
                l.Status = "Waiting for a board reading";
                l.Fix = "Read the board.";
                return l;
            }
            if ((last != null && last.Ok && last.AgeSeconds >= 0f && last.AgeSeconds < PlacingSeconds)
                || (placement != null && !string.IsNullOrEmpty(placement.by) && !placement.stale))
            {
                l.Room = RoomState.Placing;
                l.Step = 2;
                l.Status = "Placing the board in your room";
                l.Fix = "Wait a few seconds.";
                return l;
            }
            string told = lookFailed ? UiCopy.Clean(last.Line.Length > 0 ? last.Line : BoardLook.MovedLine) : "";
            Tone(l, UiTone.Caution);
            l.Step = 1;
            if (lookFailed && last.Reason == "no_pictures")
            {
                l.Room = RoomState.NotWorn;
                l.Help = HelpKind.NotWorn;
                l.Status = "No pictures from the headset";
                l.Reason = "The headset's cameras send no pictures: it is not worn, or they are off.";
                l.Fix = Or(told, "Put on the headset.");
                return l;
            }
            if (!tipKnown && !lookAvailable)
            {
                l.Room = RoomState.TipNotCalibrated;
                l.Status = "Wand tip not calibrated";
                l.Fix = lookFailed ? told.TrimEnd('.', ' ') + ". Or calibrate the wand tip and touch the board's corners." : "Calibrate the wand tip, then touch the board's corners.";
                return l;
            }
            l.Room = RoomState.BoardNotInRoom;
            if (lookFailed && last.Reason == "service")
            {
                l.Status = "The posture service did not place the board";
                l.Reason = told;
                l.Fix = "Start the posture service on the main menu, then calibrate again.";
                return l;
            }
            l.Status = BoardNotInRoomText;
            l.Fix = lookFailed ? told.TrimEnd('.', ' ') + ". Or touch the board's corners."
                : last != null && !last.Ok && last.Line.Length > 0 ? UiCopy.Clean(last.Line) : RoomFix;
            return l;
        }

        public const string BoardNotInRoomText = "Board not placed in your room";

        static string How(VrPlacement p, RoomAttempt last)
        {
            string by = p != null ? p.by ?? "" : "";
            bool lookOk = last != null && last.Ok && last.ByLook, touchOk = last != null && last.Ok && !last.ByLook;
            if (by == "look" || (by == "board" && lookOk)) return " by looking";
            if (by == "touch" || (by == "board" && touchOk)) return " by touching the board";
            if (by == "board") return " from the board";
            if (by == "joints" || by == "body") return " from your body";
            return "";
        }

        // What moved, from the skeleton service's reason for a placement out of date
        public static string MovedLine(string why)
        {
            string w = why ?? "";
            bool kinect = w.IndexOf("Kinect", StringComparison.OrdinalIgnoreCase) >= 0, room = w.IndexOf("room", StringComparison.OrdinalIgnoreCase) >= 0;
            return kinect && !room ? "The Kinect moved" : room && !kinect ? "The room moved" : "The Kinect or the room moved";
        }

        // The room's link as both the trainer and the skeleton service see it
        public static RoomLink EffectiveLink(RoomLink trainer, VrPlacement service) =>
            trainer == RoomLink.Current && service != null && service.stale ? RoomLink.Stale : trainer;

        public static SensorProgress Headset(bool readerAnswering, bool hmd, bool left, bool right, bool worn, bool lookAvailable, SensorLine room)
        {
            var p = new SensorProgress { Kind = SensorKind.Headset, Key = "headset", Name = "Headset and wands", KindText = "SteamVR" };
            if (!readerAnswering || !hmd || !left || !right)
            {
                p.Room = RoomState.NotTracked;
                p.NotSeen = true;
                p.Help = !readerAnswering ? HelpKind.HeadsetReader : !hmd ? HelpKind.Headset : HelpKind.Wands;
                p.Reason = !readerAnswering ? "The trainer gets no poses from SteamVR." : !hmd ? "The base stations do not see the headset." : WandsReason(left, right);
                p.Status = !readerAnswering ? "No poses from the headset" : !hmd ? "Headset not tracked"
                    : !left && !right ? "Wands not tracked" : !left ? "Left wand not tracked" : "Right wand not tracked";
                p.Fix = !readerAnswering ? "Wake the headset and connect it to this laptop." : !hmd ? "Put on the headset and look round once."
                    : "Press the wand's system button until its light turns green.";
                Tone(p, UiTone.Caution);
                return p;
            }
            room ??= new SensorLine { Room = RoomState.BoardNotInRoom, Step = 1, Status = BoardNotInRoomText, Fix = RoomFix };
            bool forLook = room.Room == RoomState.Looking
                || (lookAvailable && (room.Room == RoomState.BoardNotInRoom || room.Room == RoomState.Stale || room.Room == RoomState.NotRecognised));
            if (!worn && forLook)
            {
                p.Room = RoomState.NotWorn;
                p.Step = 1;
                p.Help = HelpKind.NotWorn;
                p.Status = "Headset not worn";
                p.Reason = "The headset's cameras show the board only while it is worn.";
                p.Fix = "Put on the headset to look at the board.";
                Tone(p, UiTone.Caution);
                return p;
            }
            return Apply(p, room);
        }

        public static string WandsReason(bool left, bool right) =>
            !left && !right ? "SteamVR does not see either wand." : !left ? "SteamVR does not see the left wand." : "SteamVR does not see the right wand.";

        public static SensorProgress Bases(bool readerAnswering, int seen, int expected, bool roomKnown, bool roomReading, bool steady)
        {
            expected = Mathf.Max(1, expected);
            var p = new SensorProgress { Kind = SensorKind.BaseStations, Key = "bases", Name = "Base stations", KindText = $"{Mathf.Min(seen, expected)} of {expected}, SteamVR" };
            if (!readerAnswering || seen < expected)
            {
                p.NotSeen = true;
                p.Help = !readerAnswering ? HelpKind.HeadsetReader : HelpKind.BaseStation;
                p.Missing = Mathf.Clamp(seen + 1, 1, expected);
                p.MissingCount = Mathf.Max(1, expected - seen);
                p.Reason = !readerAnswering ? "The trainer gets no poses from SteamVR." : p.MissingCount == 1 ? "SteamVR does not see it." : "SteamVR does not see them.";
                p.Status = !readerAnswering ? "No poses from the headset" : p.MissingCount == 1 ? $"Not seen: base station {p.Missing}" : $"Not seen: {p.MissingCount} of {expected}";
                p.Fix = !readerAnswering ? "Wake the headset and connect it to this laptop."
                    : p.MissingCount == 1 ? "Check its green light and that nothing blocks it." : "Check their green lights and that nothing blocks them.";
                Tone(p, UiTone.Caution);
                return p;
            }
            if (roomReading)
            {
                p.Step = 2;
                p.Status = "Reading SteamVR's room";
            }
            else if (!roomKnown)
            {
                p.Step = 1;
                p.Status = "Seen";
            }
            else if (steady)
            {
                p.Step = 4;
                p.Status = "Checked, steady for 2 s";
                Tone(p, UiTone.Safe);
            }
            else
            {
                p.Step = 3;
                p.Status = "Placed by SteamVR's room";
            }
            return p;
        }

        // Every row in the page's order
        public static List<SensorProgress> Build(IList<SensorRow> rows, bool serviceKnown, bool answering, CameraContext context,
            SensorProgress headset, SensorProgress bases, ICollection<string> leftOut, int maxRows = 0)
        {
            var list = new List<SensorProgress>();
            SensorRow body = null, colour = null;
            if (rows != null)
                foreach (var r in rows)
                {
                    if (r.IsKinectBody) body = r;
                    else if (r.IsKinectColour && colour == null) colour = r;
                }
            var kinect = Kinect(answering ? body : null, answering ? colour : null, context);
            if (serviceKnown && !answering) ServiceDown(kinect);
            list.Add(kinect);
            int room = maxRows <= 0 ? int.MaxValue : Mathf.Max(0, maxRows - 1 - (headset != null ? 1 : 0) - (bases != null ? 1 : 0));
            if (rows != null)
                foreach (var r in rows)
                {
                    if (!r.IsPhone || room <= 0) continue;
                    var p = Camera(r, context);
                    if (!answering) ServiceDown(p);
                    list.Add(p);
                    room--;
                }
            if (headset != null) list.Add(headset);
            if (bases != null) list.Add(bases);
            if (leftOut != null)
                foreach (var p in list)
                    if (leftOut.Contains(p.Key))
                    {
                        p.LeftOut = true;
                        p.Status = "Left out";
                        p.Toned = false;
                    }
            return list;
        }

        // The four segments
        public static SegmentLook[] Segments(SensorProgress p)
        {
            var s = new SegmentLook[4];
            if (p.LeftOut) return s;
            if (p.NotSeen)
            {
                s[0] = SegmentLook.Problem;
                return s;
            }
            for (int i = 0; i < 4; i++) s[i] = i < p.Step ? SegmentLook.Done : i == p.Step ? SegmentLook.Current : SegmentLook.Todo;
            return s;
        }

        // Done waits until every sensor that is seen is checked, and needs at least one seen
        public static bool DoneReady(IList<SensorProgress> rows)
        {
            int seen = 0;
            foreach (var p in rows)
            {
                if (p.LeftOut || p.NotSeen || p.Step == 0) continue;
                seen++;
                if (p.Step < 4) return false;
            }
            return seen > 0;
        }

        public static void Count(IList<SensorProgress> rows, out int checkedCount, out int total)
        {
            checkedCount = total = 0;
            foreach (var p in rows)
            {
                if (p.LeftOut) continue;
                total++;
                if (!p.NotSeen && p.Step >= 4) checkedCount++;
            }
        }

        public static bool WaitsForRoom(SensorProgress p) =>
            ((p.Kind == SensorKind.Kinect || p.Kind == SensorKind.Phone) && p.Camera == CameraState.NotInRoom)
            || (p.Kind == SensorKind.Headset && (p.Room == RoomState.BoardNotInRoom || p.Room == RoomState.Stale));

        // The Calibrating page's chip
        public static (string word, UiTone tone) Overall(IList<SensorProgress> rows, bool running, bool boardFailed)
        {
            Count(rows, out int done, out int total);
            if (running) return ($"{done} of {total} checked", UiTone.Accent);
            if (total > 0 && done == total) return ("All checked", UiTone.Safe);
            if (boardFailed) return ("Board not read", UiTone.Caution);
            int placed = 0, notSeen = 0, notInRoom = 0, unplaced = 0;
            foreach (var p in rows)
            {
                if (p.LeftOut) continue;
                if (p.NotSeen) notSeen++;
                else if (p.Step >= 3) placed++;
                else if (WaitsForRoom(p)) notInRoom++;
                else unplaced++;
            }
            var parts = new List<string> { $"{placed} placed" };
            if (notInRoom > 0) parts.Add($"{notInRoom} not in your room");
            if (notSeen > 0) parts.Add($"{notSeen} not seen");
            if (unplaced > 0) parts.Add($"{unplaced} not placed");
            return (string.Join(", ", parts), UiTone.Caution);
        }

        // What a row shows
        public static string RowLine(SensorProgress p)
        {
            if (p.LeftOut) return "Left out";
            if (p.Fix.Length == 0 || p.NotSeen || p.Help == HelpKind.BoardCutOff || p.Help == HelpKind.NotWorn || p.PlaceAgain) return p.Status;
            bool waits = p.Kind == SensorKind.Kinect || p.Kind == SensorKind.Phone
                ? (p.Camera >= CameraState.Waiting && p.Camera <= CameraState.NotRecognised) || p.Camera == CameraState.PersonNotFollowed
                : p.Kind == SensorKind.Headset && p.Room >= RoomState.TipNotCalibrated && p.Room <= RoomState.NotRecognised;
            return waits ? p.Status.TrimEnd('.') + ". " + p.Fix : p.Status;
        }

        public static string Join(string prefix, string status, string fix) =>
            (prefix ?? "") + (string.IsNullOrEmpty(fix) ? status : status.TrimEnd('.') + ". " + fix);

        public static string RoomNeededLine(RoomLink link, string step) =>
            link == RoomLink.Current ? ""
            : KinectTwin.NotInRoomText + ": " + LowerFirst(link == RoomLink.Stale ? StaleFix : RoomFix).TrimEnd('.') + (string.IsNullOrEmpty(step) ? "" : " " + step) + ".";

        public const int CamerasLineChars = 140;

        public static string CamerasLine(IList<SensorProgress> rows, string roomStep)
        {
            var order = new List<string>();
            var names = new Dictionary<string, List<string>>();
            int n = 0, placed = 0, needing = 0;
            if (rows != null)
                foreach (var p in rows)
                {
                    if (p.LeftOut || (p.Kind != SensorKind.Kinect && p.Kind != SensorKind.Phone)) continue;
                    n++;
                    if (p.Camera == CameraState.InRoom || p.Camera == CameraState.Checked)
                    {
                        placed++;
                        continue;
                    }
                    string s = p.Camera == CameraState.NotInRoom || p.Camera == CameraState.NotRecognised
                        ? p.Status + ", " + LowerFirst(p.Fix).TrimEnd('.') + (string.IsNullOrEmpty(roomStep) ? "" : " " + roomStep)
                        : p.Status;
                    if (!names.TryGetValue(s, out var list)) { names[s] = list = new List<string>(); order.Add(s); }
                    list.Add(p.Name);
                    needing++;
                }
            if (n == 0) return "";
            string line = $"{placed} of {n} placed.";
            int shown = 0;
            foreach (string s in order)
            {
                var put = new List<string>();
                foreach (var name in names[s])
                {
                    put.Add(name);
                    string trial = line + " " + s + ": " + string.Join(", ", put) + (needing - shown - 1 > 0 ? " and " + (needing - shown - 1) + " more." : ".");
                    if (trial.Length > CamerasLineChars && shown > 0)
                    {
                        put.RemoveAt(put.Count - 1);
                        if (put.Count > 0) line += " " + s + ": " + string.Join(", ", put);
                        return line + (put.Count > 0 ? " and " : " And ") + (needing - shown) + " more.";
                    }
                    shown++;
                }
                line += " " + s + ": " + string.Join(", ", put) + ".";
            }
            return line;
        }

        // the Home status row

        public struct StatusLine
        {
            public string Chip, Sentence;
            public UiTone Tone;
        }

        // The Home row's sentence for the room's link
        public static string RoomSentence(RoomLink link, string staleWhy) =>
            link == RoomLink.None ? "Sensors not in your room yet: " + LowerFirst(RoomFix)
            : link == RoomLink.Stale ? MovedLine(staleWhy) + ": " + LowerFirst(StaleFix)
            : "";

        public static (int rank, string text) HomeProblemRanked(SensorProgress p)
        {
            if (p.LeftOut || p.Help == HelpKind.PostureService || p.Help == HelpKind.HeadsetReader) return (0, "");
            if (HeadsetLinkStatus.Active && (p.Kind == SensorKind.BaseStations || p.Kind == SensorKind.Headset)) return (0, "");
            if (p.Kind == SensorKind.BaseStations)
                return p.NotSeen ? (0, p.MissingCount == 1 ? $"Base station {p.Missing} not seen." : "The base stations are not seen.") : (0, "");
            if (p.Kind == SensorKind.Headset)
            {
                if (WaitsForRoom(p) || p.Room == RoomState.NotRecognised) return (4, p.Status.TrimEnd('.') + ": " + LowerFirst(p.Fix));
                return p.PlaceAgain ? (5, $"The headset is {Cm(p.ErrorCm)} off: {LowerFirst(AgainFix)}") : (0, "");
            }
            switch (p.Camera)
            {
                case CameraState.NotConnected:
                    return (0, p.Status == "Not connected" ? $"{p.Name} is not connected." : $"{p.Name}: {LowerFirst(p.Status)}.");
                case CameraState.NoPictures: return (1, $"{p.Name} sends no pictures.");
                case CameraState.BoardNotInView: return (2, $"The board is not in view of the {p.Name}.");
                case CameraState.NotPlaced: return (3, $"{p.Name} is not placed: {LowerFirst(p.Fix)}");
                case CameraState.NotInRoom:
                case CameraState.NotRecognised: return (4, p.Status + ": " + LowerFirst(p.Fix));
            }
            return p.PlaceAgain ? (5, $"{p.Name} is {Cm(p.ErrorCm)} off: {LowerFirst(p.Fix)}") : (0, "");
        }

        public static string HomeProblem(SensorProgress p) => HomeProblemRanked(p).text;

        public static List<string> HomeProblems(IList<SensorProgress> rows, RoomLink link, string staleWhy)
        {
            var ranked = new List<(int rank, int at, string text)>();
            string room = RoomSentence(link, staleWhy);
            if (rows != null)
                foreach (var p in rows)
                {
                    var (rank, text) = HomeProblemRanked(p);
                    if (text.Length == 0) continue;
                    if (rank == 4 && room.Length > 0 && p.Room != RoomState.NotRecognised && p.Camera != CameraState.NotRecognised) text = room;
                    ranked.Add((rank, ranked.Count, text));
                }
            if (room.Length > 0) ranked.Add((4, ranked.Count, room));
            ranked.Sort((a, b) => a.rank != b.rank ? a.rank.CompareTo(b.rank) : a.at.CompareTo(b.at));
            var list = new List<string>();
            foreach (var r in ranked) if (!list.Contains(r.text)) list.Add(r.text);
            return list;
        }

        // The status row, in this order
        public static StatusLine HomeStatus(bool calibrating, int checkedCount, int total, IList<string> sensorProblems, IList<string> checkProblems, string readyLine)
        {
            if (calibrating) return new StatusLine { Chip = "Calibrating", Tone = UiTone.Caution, Sentence = $"Calibrating: {checkedCount} of {total} checked." };
            if (sensorProblems != null && sensorProblems.Count > 0)
                return new StatusLine { Chip = $"{sensorProblems.Count} to fix", Tone = UiTone.Caution, Sentence = sensorProblems[0] };
            if (checkProblems != null && checkProblems.Count > 0)
                return new StatusLine { Chip = $"{checkProblems.Count} to fix", Tone = UiTone.Caution, Sentence = checkProblems[0] };
            return new StatusLine { Chip = "Ready", Tone = UiTone.Safe, Sentence = readyLine ?? "" };
        }

        // The ready row's word on the calibration, shown only while the room's link is current
        public static string CalibratedLine(DateTime? at, DateTime now)
        {
            if (!at.HasValue) return "Placed in your room.";
            string time = at.Value.ToString("HH:mm", CultureInfo.InvariantCulture);
            if (at.Value.Date == now.Date) return $"Calibrated today {time}.";
            if (at.Value.Date == now.Date.AddDays(-1)) return $"Calibrated yesterday {time}.";
            return $"Calibrated on {at.Value.ToString("d MMM", CultureInfo.InvariantCulture)}.";
        }

        public static string ReadyLine(bool voice, bool model) =>
            voice && model ? "Voice and posture model ready." : voice ? "Voice ready." : model ? "Posture model ready." : "";

        // Show me how

        public sealed class Help
        {
            public string Title = "", Reason = "", Waiting = "";
            public string[] Steps = new string[0];
            public bool CanLeaveOut = true;
            public string Address = "";
        }

        const string WholeBoardStep = "Stand it so the whole board is in its picture.";

        // The page for a sensor that is not seen
        public static Help Explain(SensorProgress p, string address)
        {
            var h = new Help();
            switch (p.Help)
            {
                case HelpKind.Phone:
                    h.Title = p.Camera == CameraState.NoPictures ? $"{p.Name} sends no pictures"
                        : p.State == "waiting for permission" ? $"{p.Name} is asking for its camera" : $"{p.Name} is not connected";
                    h.Reason = p.Reason.Length > 0 ? p.Reason
                        : p.Camera == CameraState.NoPictures ? "No new picture comes from it." : "Its camera page is not running, so the trainer gets no picture from it.";
                    h.Address = address ?? "";
                    bool serviceFix = p.Fix.Length > 0 && p.Fix != PhoneFix;
                    if ((p.State == "" || p.State == "not connected") && !serviceFix)
                        h.Steps = new[]
                        {
                            h.Address.Length > 0 ? $"On the phone, open this address: {h.Address}." : "On the phone, open the camera page.",
                            "Press Start camera.", WholeBoardStep,
                        };
                    else h.Steps = p.Fix.Length > 0 ? new[] { p.Fix, WholeBoardStep } : new[] { WholeBoardStep };
                    h.Waiting = "Waiting for the phone";
                    break;
                case HelpKind.Kinect:
                    h.Title = p.Camera == CameraState.NoPictures ? "The Kinect sends no pictures" : "The Kinect is not connected";
                    h.Reason = p.Reason.Length > 0 ? p.Reason : "The trainer gets no picture from the Kinect.";
                    var steps = new List<string>
                    {
                        "Plug the Kinect straight into the laptop, or into the long active cable. The USB hub and short extensions do not carry it.",
                        "Check its power light.",
                    };
                    if (p.Fix.Length > 0 && p.Fix != KinectFix) steps.Add(p.Fix);
                    h.Steps = steps.ToArray();
                    h.Waiting = "Waiting for the Kinect";
                    break;
                case HelpKind.BoardCutOff:
                    h.Title = $"The board is not in view of the {p.Name}";
                    h.Reason = p.Reason.Length > 0 ? p.Reason : "The board reader cannot read the board in its picture.";
                    h.Steps = new[] { p.Fix.Length > 0 ? p.Fix : $"Stand the board so all {BoardSquares} squares show, then read the board." };
                    h.Waiting = "Waiting for the board";
                    break;
                case HelpKind.NotWorn:
                    h.Title = "The headset is not worn";
                    h.Reason = p.Reason.Length > 0 ? p.Reason : "The headset's cameras show the board only while it is worn.";
                    h.Steps = new[] { "Put on the headset.", "Press Look at board, then " + LowerFirst(VrCalibration.LookGuide) };
                    h.Waiting = "Waiting for the headset";
                    break;
                case HelpKind.Wands:
                    h.Title = "The wands are asleep";
                    h.Reason = p.Reason.Length > 0 ? p.Reason : "SteamVR does not see the wands.";
                    h.Steps = new[] { "Press the system button under the trackpad until the light turns green." };
                    h.Waiting = "Waiting for the wands";
                    break;
                case HelpKind.Headset:
                    h.Title = "The headset is not tracked";
                    h.Reason = "The base stations do not see the headset.";
                    h.Steps = new[] { "Put on the headset and look round once." };
                    h.Waiting = "Waiting for the headset";
                    break;
                case HelpKind.HeadsetReader:
                    h.Title = "The headset is not tracked";
                    h.Reason = "The trainer gets no poses from the headset.";
                    h.Steps = new[] { "Wake the headset.", "Connect it to this laptop with its cable." };
                    h.Waiting = "Waiting for the headset";
                    break;
                case HelpKind.BaseStation:
                    bool one = p.MissingCount <= 1;
                    h.Title = one ? $"Base station {Mathf.Max(1, p.Missing)} is not seen" : "The base stations are not seen";
                    h.Reason = one ? "SteamVR does not see it." : "SteamVR does not see them.";
                    h.Steps = new[] { one ? "Check its green light and that nothing blocks it." : "Check their green lights and that nothing blocks them." };
                    h.Waiting = one ? "Waiting for the base station" : "Waiting for the base stations";
                    break;
                case HelpKind.PostureService:
                    h.Title = "The posture service is not answering";
                    h.Reason = "The posture service on the lab computer does not answer, so nothing can be placed.";
                    h.Steps = new[] { "Start it on the Cameras and tracking page. Calibration waits; the other rows show what they can." };
                    h.Waiting = "Waiting for the posture service";
                    h.CanLeaveOut = false;
                    break;
                default:
                    h.Title = $"{p.Name} is not seen";
                    h.Reason = p.Reason;
                    h.Waiting = "Waiting";
                    break;
            }
            return h;
        }

        // Whether the Show me how page's wait is over
        public static bool Resolved(HelpKind shown, SensorProgress now)
        {
            if (now == null) return false;
            if (now.LeftOut) return true;
            if (shown == HelpKind.BoardCutOff) return !now.NotSeen && now.Camera != CameraState.BoardNotInView;
            if (shown == HelpKind.NotWorn) return !now.NotSeen && now.Room != RoomState.NotWorn;
            return !now.NotSeen && now.Step > 0;
        }
    }
}
