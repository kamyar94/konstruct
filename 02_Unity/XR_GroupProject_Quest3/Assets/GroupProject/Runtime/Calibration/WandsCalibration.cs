using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using UnityEngine;

namespace XRE.GroupProject
{
    // The main menu's one Calibrate press, with nobody in the room
    public sealed partial class WandsCalibration
    {
        public enum Phase { Idle, Reading, Posting, Waiting, Done }

        public const string PutAway = "Calibrated. You can put the board and wands away.";

        public const double SettleSeconds = 0.5, SampleSeconds = 1.5;
        public const float BoardTimeoutSeconds = 300f, WaitSeconds = 12f;

        public Phase State { get; private set; } = Phase.Idle;
        public bool Running => State == Phase.Reading || State == Phase.Posting || State == Phase.Waiting;

        // The stage while it runs, as the menu shows it
        public int Stage => State == Phase.Reading ? (boardDone ? 3 : 1) : State == Phase.Posting || State == Phase.Waiting ? 4 : 0;

        public static string StageLine(int stage) =>
            stage == 1 ? "Reading the board with every camera" : stage == 2 ? "Placing the phones" : stage == 3 ? "Fitting the board to the wands"
            : stage == 4 ? "Sending the placement" : "";
        public WandBoardFit.Result Fit { get; private set; }
        public BoardResult Board { get; private set; }
        public string Line { get; private set; } = "";
        public UiTone Tone { get; private set; } = UiTone.Resting;
        public DateTime? Finished { get; private set; }
        public bool Calibrated { get; private set; }

        readonly object gate = new object();
        TrackingHub hub;
        WandTips tips;
        double sampleFrom, sampleTo;
        bool boardSeenRunning, boardDone;
        float boardSince, waitUntil, nextAsk;
        volatile bool asking;
        string answer;
        bool answerOk, answerPending;
        string answerMessage = "";
        KinectPose before, after;
        public string SideLine { get; private set; } = "";
        BoardSide side;
        RoomAtCalibration keptRoom, roomNow;
        public string RoomLine { get; private set; } = "";
        public KinectPose KinectAfter { get { lock (gate) return after; } }

        public bool Start(TrackingHub trackingHub, SteamVrReader reader, WandTips wandTips)
        {
            if (Running) return false;
            quest = false;
            hub = trackingHub;
            tips = wandTips ?? WandTips.Load();
            Fit = null;
            Board = null;
            Calibrated = false;
            answer = null;
            boardSeenRunning = boardDone = false;
            if (reader == null || !reader.Answering) return Finish(VrCalibration.ReaderMissing, UiTone.Caution);
            if (hub == null) return Finish("The tracking is not set up in this scene.", UiTone.Caution);
            reader.Want(this, 30f);
            before = after = default;
            SideLine = RoomLine = "";
            side = null;
            keptRoom = RoomAtCalibration.Load();
            roomNow = null;
            string stateAddress = TrackingSettings.Join(TrackingSettings.Load(TrackingSettings.DefaultPath).skeletons, "/board_steamvr");
            new Thread(() =>
            {
                try
                {
                    if (TrackingHub.Get(stateAddress, 2000, out int code, out byte[] body) && code == 200 && body != null)
                    {
                        var k = KinectPose.FromState(System.Text.Encoding.UTF8.GetString(body));
                        lock (gate) before = k;
                    }
                }
                catch (Exception) { }
            }) { IsBackground = true, Name = "Wands on the board, before" }.Start();
            sampleFrom = SteamVrReader.Now + SettleSeconds;
            sampleTo = sampleFrom + SampleSeconds;
            if (!hub.BoardRunning) hub.ReadBoard();
            boardSince = Time.unscaledTime;
            State = Phase.Reading;
            Say("Reading the board with every camera, and the wands beside it. Keep out of the cameras' view.", UiTone.Resting);
            Debug.Log("[XRE] Calibrate: started.");
            return true;
        }

        public void Stop()
        {
            if (!Running) return;
            Finish("Stopped.", UiTone.Resting);
        }

        bool Finish(string line, UiTone tone, bool calibrated = false)
        {
            State = Phase.Done;
            Calibrated = calibrated;
            Finished = DateTime.Now;
            Say(line, tone);
            SteamVrReader.Active?.Want(this, 0f);
            Debug.Log("[XRE] Calibrate: " + line);
            return false;
        }

        void Say(string line, UiTone tone)
        {
            Line = line;
            Tone = tone;
        }

        public void Tick(SteamVrReader reader)
        {
            if (!Running) return;
            if (quest)
            {
                TickQuest();
                return;
            }
            if (State == Phase.Reading) TickReading(reader);
            else if (State == Phase.Posting) TickPosting();
            else if (State == Phase.Waiting) TickWaiting();
        }

        void TickReading(SteamVrReader reader)
        {
            if (Fit == null && reader != null && SteamVrReader.Now >= sampleTo + 0.1)
            {
                var readings = reader.Between(sampleFrom, sampleTo);
                Fit = FitFrom(readings, tips, MenuSettings.SlopeLimitDeg);
                roomNow = RoomAtCalibration.Take(readings, reader.Bounds(), reader.BoundsSetup, DateTime.Now);
            }
            if (!boardDone)
            {
                if (hub.BoardRunning) boardSeenRunning = true;
                else if (boardSeenRunning || Time.unscaledTime - boardSince > 3f)
                {
                    boardDone = true;
                    Board = hub.BoardResult;
                }
                if (Time.unscaledTime - boardSince > BoardTimeoutSeconds)
                {
                    Finish("The board reading took too long: start the camera service and calibrate again.", UiTone.Caution);
                    return;
                }
            }
            if (Fit == null || !boardDone) return;
            string refusal = Refusal(Fit, Board, hub.BoardStatus);
            if (refusal != null)
            {
                Finish(refusal, UiTone.Caution);
                return;
            }
            string body = WandBoardFit.Json(Fit, DateTime.Now);
            string address = TrackingSettings.Join(TrackingSettings.Load(TrackingSettings.DefaultPath).skeletons, "/board_steamvr");
            State = Phase.Posting;
            Say("Placing the cameras and the headset from the board.", UiTone.Resting);
            new Thread(() =>
            {
                string reply = BoardTouch.Post(address, body, out string error);
                lock (gate) answer = reply ?? "\u0000" + error;
            }) { IsBackground = true, Name = "Wands on the board" }.Start();
        }

        void TickPosting()
        {
            string reply;
            lock (gate) reply = answer;
            if (reply == null) return;
            if (reply.Length > 0 && reply[0] == '\u0000')
            {
                Finish("The skeleton service did not answer: " + reply.Substring(1), UiTone.Caution);
                return;
            }
            answerOk = BoardTouch.ParseAnswer(reply, out answerMessage, out _, out answerPending);
            side = BoardSide.From(reply);
            lock (gate) after = KinectPose.FromAnswer(reply);
            if (answerOk && answerPending)
            {
                State = Phase.Waiting;
                waitUntil = Time.unscaledTime + WaitSeconds;
                nextAsk = Time.unscaledTime + 1f;
                return;
            }
            Done();
        }

        void TickWaiting()
        {
            if (Time.unscaledTime >= waitUntil)
            {
                Done();
                return;
            }
            if (asking || Time.unscaledTime < nextAsk) return;
            nextAsk = Time.unscaledTime + 1f;
            asking = true;
            string address = TrackingSettings.Join(TrackingSettings.Load(TrackingSettings.DefaultPath).skeletons, "/board_steamvr");
            new Thread(() =>
            {
                try
                {
                    if (TrackingHub.Get(address, 2000, out int code, out byte[] body) && code == 200 && body != null
                        && PlacedFromBoard(System.Text.Encoding.UTF8.GetString(body), out bool pending) && !pending)
                        lock (gate) answerPending = false;
                }
                catch (Exception) { }
                finally { asking = false; }
            }) { IsBackground = true, Name = "Wands on the board, waiting" }.Start();
            bool still;
            lock (gate) still = answerPending;
            if (!still) Done();
        }

        void Done()
        {
            bool pending;
            KinectPose was, now;
            lock (gate)
            {
                pending = answerPending;
                was = before;
                now = after;
            }
            string line = Outcome(Fit, Board, answerOk, pending, answerMessage, out UiTone tone);
            bool placed = answerOk && !pending;
            string why = "";
            RoomLine = placed ? RoomSetupLine(keptRoom, roomNow, was, now, out why) : "";
            var (sideText, sideTone) = placed ? SideSentence(side) : ("", UiTone.Safe);
            SideLine = sideText;
            if (RoomLine.Length > 0)
            {
                line += " " + RoomLine;
                Debug.Log("[XRE] Calibrate: SteamVR's room changed since the last calibration: " + why + ".");
            }
            else if (placed && keptRoom != null)
                Debug.Log($"[XRE] Calibrate: SteamVR's room is the one of the calibration at {keptRoom.saved}" + (keptRoom.Of(was.Saved) ? "." : " (not the last calibration's)."));
            if (SideLine.Length > 0)
            {
                line += " " + SideLine;
                if (sideTone != UiTone.Safe) tone = UiTone.Caution;
                Debug.Log("[XRE] Calibrate: " + (side != null && side.Text.Length > 0 ? UiCopy.Clean(side.Text) : SideLine));
            }
            if (placed && roomNow != null) roomNow.Save();
            Finish(line, tone, placed);
        }

        public static string RoomSetupLine(RoomAtCalibration kept, RoomAtCalibration now, KinectPose was, KinectPose after, out string why)
        {
            why = "";
            if (now == null) return "";
            if (kept != null && kept.Of(was.Saved)) return kept.ChangedSince(now, out why) ? RoomAtCalibration.Words : "";
            if (!RoomAtCalibration.SetUpAfter(now.setup, was.Saved) || SideDoubt(was, after).Length == 0) return "";
            why = $"the boundary was set up {now.setup}, after the calibration at {was.Saved}, and the Kinect landed far from where it had it";
            return RoomAtCalibration.Words;
        }

        // The Kinect's place in SteamVR's standing space and whether the placement held
        public struct KinectPose
        {
            public bool Known, Held;
            public Vector3 P, Forward;
            public string Saved;

            static KinectPose From(Dictionary<string, object> d, bool held)
            {
                var k = new KinectPose();
                if (d == null || !d.TryGetValue("kinect", out object ko) || !(ko is Dictionary<string, object> kd)) return k;
                if (!Vec(kd, "p", out k.P) || !Vec(kd, "forward", out k.Forward)) return k;
                k.Known = true;
                k.Held = held;
                return k;
            }

            static bool Vec(Dictionary<string, object> d, string key, out Vector3 v)
            {
                v = Vector3.zero;
                if (!d.TryGetValue(key, out object o) || !(o is List<object> l) || l.Count < 3) return false;
                if (!(l[0] is double x) || !(l[1] is double y) || !(l[2] is double z)) return false;
                v = new Vector3((float)x, (float)y, (float)z);
                return true;
            }

            // GET /board_steamvr
            public static KinectPose FromState(string json)
            {
                var d = MiniJson.Parse(json) as Dictionary<string, object>;
                if (d == null) return default;
                string by = d.TryGetValue("placed_by", out object b) && b is string bs ? bs : "";
                string stale = d.TryGetValue("stale", out object st) && st is string ss ? ss : "";
                var k = From(d, (by == "board" || by == "joints") && stale.Length == 0);
                k.Saved = d.TryGetValue("saved", out object sv) && sv is string s ? s : "";
                return k;
            }

            public static KinectPose FromAnswer(string json) => From(MiniJson.Parse(json) as Dictionary<string, object>, true);
        }

        // Which way the board lies, as the skeleton service checked it
        public sealed class BoardSide
        {
            public bool Known, Turned;
            public string Edge = "", By = "", ReferenceAt = "", Text = "";
            public readonly SortedDictionary<string, float> Bases = new SortedDictionary<string, float>(), Reference = new SortedDictionary<string, float>();

            public static BoardSide From(string json)
            {
                if (!(MiniJson.Parse(json ?? "") is Dictionary<string, object> root)) return null;
                Dictionary<string, object> d = null;
                if (root.TryGetValue("board_side", out object o) && o is Dictionary<string, object> top) d = top;
                else if (root.TryGetValue("board", out object b) && b is Dictionary<string, object> board && board.TryGetValue("side", out object so)
                         && so is Dictionary<string, object> nested) d = nested;
                if (d == null) return null;
                var s = new BoardSide { Known = true };
                s.Edge = Str(d, "edge");
                s.By = Str(d, "by");
                s.ReferenceAt = Str(d, "reference_at");
                s.Text = Str(d, "text");
                s.Turned = d.TryGetValue("turned", out object t) && t is bool turned && turned;
                Read(d, "kinect_bases_m", s.Bases);
                Read(d, "reference_m", s.Reference);
                return s;
            }

            static string Str(Dictionary<string, object> d, string key) => d.TryGetValue(key, out object o) && o is string s ? s : "";

            static void Read(Dictionary<string, object> d, string key, SortedDictionary<string, float> into)
            {
                if (!d.TryGetValue(key, out object o) || !(o is Dictionary<string, object> m)) return;
                foreach (var kv in m)
                    if (kv.Value is double v) into[kv.Key] = (float)v;
                    else if (kv.Value is long l) into[kv.Key] = l;
            }
        }

        public const float SameBasesMetres = 0.3f;

        static string Metres(IEnumerable<float> m)
        {
            var parts = new List<string>();
            foreach (float v in m) parts.Add(v.ToString("0.00", CultureInfo.InvariantCulture));
            if (parts.Count <= 1) return parts.Count == 1 ? parts[0] : "";
            return string.Join(", ", parts.GetRange(0, parts.Count - 1)) + " and " + parts[parts.Count - 1];
        }

        public static (string sentence, UiTone tone) SideSentence(BoardSide s)
        {
            if (s == null || !s.Known) return ("", UiTone.Safe);
            if (s.By.Length == 0)
                return (s.Text.Length > 0 ? UiCopy.Clean(s.Text) : "Which way the board lay could not be checked.", UiTone.Caution);
            string turned = s.Turned ? "The board lay the other way round, so it was taken that way round. " : "";
            var now = new List<float>();
            var then = new List<float>();
            bool same = true;
            foreach (var kv in s.Bases)
            {
                if (!s.Reference.TryGetValue(kv.Key, out float r)) continue;
                now.Add(kv.Value);
                then.Add(r);
                if (Mathf.Abs(kv.Value - r) > SameBasesMetres) same = false;
            }
            string at = DateTime.TryParse(s.ReferenceAt, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)
                ? t.ToString("HH:mm", CultureInfo.InvariantCulture) : "";
            if (now.Count == 0)
                return s.Bases.Count > 0 ? (turned + $"The Kinect is {Metres(s.Bases.Values)} m from the base stations.", UiTone.Safe) : (turned.Trim(), UiTone.Safe);
            if (same)
                return (turned + $"The Kinect is {Metres(now)} m from the base stations, as at {(at.Length > 0 ? at : "the last calibration")}.", UiTone.Safe);
            return (turned + $"The Kinect is {Metres(now)} m from the base stations, against {Metres(then)} m at {(at.Length > 0 ? at : "the last calibration")}: "
                + "if neither moved, press both wands against the board's edge and calibrate again.", UiTone.Caution);
        }

        public const float DoubtMetres = 0.5f, DoubtDegrees = 45f;

        public static string SideDoubt(KinectPose was, KinectPose now)
        {
            if (!was.Known || !was.Held || !now.Known) return "";
            float metres = (now.P - was.P).magnitude;
            Vector3 a = new Vector3(was.Forward.x, 0f, was.Forward.z), b = new Vector3(now.Forward.x, 0f, now.Forward.z);
            float degrees = a.sqrMagnitude > 1e-6f && b.sqrMagnitude > 1e-6f ? Vector3.Angle(a, b) : 0f;
            if (metres <= DoubtMetres && degrees <= DoubtDegrees) return "";
            return $"The Kinect now lands {metres.ToString("0.0", CultureInfo.InvariantCulture)} m and {degrees.ToString("0", CultureInfo.InvariantCulture)}° from where the last calibration had it. "
                + "If it did not move, the board was taken on the wrong side of the wands: press both wands against its edge and calibrate again.";
        }

        // GET /board_steamvr
        public static bool PlacedFromBoard(string json, out bool pending)
        {
            pending = false;
            if (!(MiniJson.Parse(json) is Dictionary<string, object> d)) return false;
            if (d.TryGetValue("pending", out object p) && p is bool b) pending = b;
            return d.TryGetValue("placed_by", out object by) && by is string s && s == "board";
        }

        public static WandBoardFit.Result FitFrom(IReadOnlyList<SteamVrReader.Reading> readings, WandTips tips, float slopeLimitDeg = WandBoardFit.DefaultSlopeLimitDeg)
        {
            var rest = new Dictionary<string, SteamVrSpace.Device>();
            foreach (string wand in new[] { "left", "right" })
            {
                var poses = new List<SteamVrSpace.Device>();
                if (readings != null) foreach (var r in readings) if (r.Devices != null && r.Devices.TryGetValue(wand, out var d)) poses.Add(d);
                if (!WandBoardFit.Rest(poses, out var mean, out float metres, out float degrees)) continue;
                if (!WandBoardFit.Still(metres, degrees))
                {
                    var moving = new WandBoardFit.Result { Message = $"The {wand} wand moved while it was read: lay it down, let go of it and calibrate again." };
                    moving.Checks.Add(new WandBoardFit.Check { Key = "still", Ok = false, Line = moving.Message });
                    return moving;
                }
                rest[wand] = mean;
            }
            return WandBoardFit.Fit(rest, tips, slopeLimitDeg);
        }

        // Why the corners are not sent, or null to send them
        public static string Refusal(WandBoardFit.Result fit, BoardResult board, string boardStatus)
        {
            if (fit == null) return "The wands were not read: switch them on and calibrate again.";
            if (!fit.Ok) return fit.Message;
            if (board == null || !board.saved)
            {
                string why = UiCopy.Clean(board != null && board.message.Length > 0 ? board.message : boardStatus ?? "");
                return "The cameras did not read the board" + (why.Length > 0 ? ": " + why : ".") + " Lay it flat where every camera sees all of it and calibrate again.";
            }
            if (!board.KinectFound)
                return "The Kinect did not find the board. Nothing was changed: clear the board in the Kinect's picture and calibrate again.";
            return null;
        }

        // The line after the service answered
        public static string Outcome(WandBoardFit.Result fit, BoardResult board, bool ok, bool pending, string serviceMessage, out UiTone tone)
        {
            string said = UiCopy.Clean(serviceMessage ?? "");
            if (!ok)
            {
                tone = UiTone.Caution;
                return "The skeleton service did not take the board's corners" + (said.Length > 0 ? ": " + said : ".");
            }
            if (pending)
            {
                tone = UiTone.Caution;
                return "The board's corners are kept, but the skeleton service has not taken up the board reading yet: calibrate again in a moment.";
            }
            tone = UiTone.Safe;
            var read = new List<string>();
            var missed = new List<string>();
            if (board != null && board.cameras != null)
                foreach (var c in board.cameras)
                    (c != null && c.found ? read : missed).Add(UiCopy.DeviceName(c != null ? c.name : ""));
            string err = fit != null && !float.IsNaN(fit.ExpectedErrorCm) ? fit.ExpectedErrorCm.ToString("0.0", CultureInfo.InvariantCulture) : "?";
            var warned = fit != null ? fit.Warned : null;
            if (missed.Count == 0 && warned == null) return PutAway;
            string line = $"Calibrated, within about {err} cm. Placed from the board: {string.Join(", ", read)}, the headset and the wands.";
            if (missed.Count > 0)
            {
                tone = UiTone.Caution;
                line += $" {string.Join(" and ", missed)} did not find the board: the others were placed. Move the board toward the middle of {(missed.Count == 1 ? "its picture" : "their pictures")} to include {(missed.Count == 1 ? "it" : "them")}.";
            }
            if (warned != null)
            {
                tone = UiTone.Caution;
                line += " " + warned.Line;
            }
            return line;
        }
    }

    // Each wand's handle end, measured once by pivoting on it, used by the wands' fit
    public sealed class HandleEndPivot
    {
        public const float Seconds = 15f, CountdownSeconds = 3f;

        public bool Running { get; private set; }
        public string Line { get; private set; } = "";
        public UiTone Tone { get; private set; } = UiTone.Resting;

        float startAt = -1f;
        double from, to;

        public bool Start(SteamVrReader reader)
        {
            if (Running) return false;
            if (reader == null || !reader.Answering)
            {
                Line = VrCalibration.ReaderMissing;
                Tone = UiTone.Caution;
                return false;
            }
            reader.Want(this, 90f);
            Running = true;
            from = 0;
            startAt = Time.unscaledTime + CountdownSeconds;
            Line = "Stand a wand on its handle end in a small dent, such as a bottle cap on the floor. Turn it slowly about that end when it says start.";
            Tone = UiTone.Resting;
            return true;
        }

        public void Stop()
        {
            if (!Running) return;
            Running = false;
            Line = "Stopped.";
            SteamVrReader.Active?.Want(this, 0f);
        }

        public void Tick(SteamVrReader reader, WandTips tips)
        {
            if (!Running || reader == null) return;
            float now = Time.unscaledTime;
            if (now < startAt)
            {
                Line = $"Hold the handle end on the point. Starting in {Mathf.CeilToInt(startAt - now)}.";
                return;
            }
            if (from <= 0)
            {
                from = SteamVrReader.Now;
                to = from + Seconds;
            }
            double t = SteamVrReader.Now;
            if (t < to)
            {
                Line = $"Start: turn the wand about its handle end, every way, keeping the end still: {Mathf.CeilToInt((float)(to - t))} s.";
                return;
            }
            Running = false;
            SteamVrReader.Active?.Want(this, 0f);
            var best = Solve(reader.Between(from, to), out string why);
            if (best == null)
            {
                Line = why;
                Tone = UiTone.Caution;
                return;
            }
            tips.SetHandle(best);
            tips.Save();
            Line = $"{(best.wand == "left" ? "Left" : "Right")} wand's handle end measured: {best.residual_mm:0.0} mm residual over {best.poses} poses. Do the other wand too, once.";
            Tone = UiTone.Safe;
        }

        public static WandTip Solve(IReadOnlyList<SteamVrReader.Reading> readings, out string why)
        {
            why = "Neither wand turned enough about its handle end: turn it at least 30 degrees each way.";
            WandTip best = null;
            foreach (string wand in new[] { "left", "right" })
            {
                var poses = new List<SteamVrSpace.Device>();
                if (readings != null) foreach (var r in readings) if (r.Devices != null && r.Devices.TryGetValue(wand, out var d)) poses.Add(d);
                if (!PivotFit.Solve(poses, out Vector3 end, out _, out float rms, out float spread) || spread < PivotFit.MinSpreadDegrees) continue;
                if (best != null && spread <= best.turned_deg) continue;
                if (rms > PivotFit.MaxResidualMetres)
                {
                    why = $"The {wand} wand's handle end moved {rms * 1000f:0.0} mm while it turned: keep the end in the dent and try again.";
                    continue;
                }
                if ((end - WandBoardFit.ModelHandleEnd).magnitude > 0.03f)
                {
                    why = $"The {wand} wand turned about another point than its handle end: stand it on the end of its handle.";
                    continue;
                }
                best = new WandTip
                {
                    wand = wand, tip = new[] { end.x, end.y, end.z }, residual_mm = rms * 1000f, turned_deg = spread, poses = poses.Count,
                    saved = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                };
            }
            return best;
        }
    }
}
