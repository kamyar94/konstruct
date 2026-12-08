using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;

namespace XRE.GroupProject
{
    // Runs the Calibration page steps: room, wand tip, board, cameras and check
    public sealed class VrCalibration : MonoBehaviour
    {
        public enum Step { Room, Tip, Board, Cameras, Check, Look }

        public const float TipSeconds = 15f, CountdownSeconds = 3f;
        public const float StillMetres = 0.006f, BoardFitLimit = 0.012f, CheckReach = 0.5f;

        public sealed class StepState
        {
            public string Name = "";
            public bool Running;
            public string Line = "";
            public string When = "";
            public void Done(string line)
            {
                Running = false;
                Line = line;
                When = DateTime.Now.ToString("HH:mm:ss");
                Debug.Log($"[XRE] Calibration, {Name}: {line}");
            }
        }

        readonly StepState[] steps =
        {
            new StepState { Name = "room" }, new StepState { Name = "wand tip" }, new StepState { Name = "board" },
            new StepState { Name = "cameras" }, new StepState { Name = "check" }, new StepState { Name = "look" },
        };
        readonly BoardLook.Runner look = new BoardLook.Runner();
        readonly HeadsetView headsetView = new HeadsetView();

        public HeadsetView HeadsetView => headsetView;
        // What to do to place the board by looking
        public const string LookGuide = "Crouch beside the board, about 1 m from it, and look straight down at it until its corners show green on the view.";

        public BoardLook.Runner Look => look;
        // While the board is being looked at
        public string LookLine => BoardLook.Running(look.Status, look.Progress);
        InputAction leftTrigger, rightTrigger;
        WandTips tips;
        RoomAligner aligner;
        TrainerTablet tablet;
        Transform realRoom;
        readonly Dictionary<string, Transform> tipMarks = new Dictionary<string, Transform>();

        int boundsAsked = -1;
        float roomUntil;
        double tipFrom, tipTo;
        float tipStartAt = -1f;
        readonly List<Vector3> touched = new List<Vector3>();
        string boardWand = "";
        volatile string boardAnswer;
        volatile bool posting, answerOk, answerPending;
        float lookAt = -1f, touchAt = -1f;
        bool touchOk, touchPending;
        string touchLine = "";
        float nextViewTry;
        bool boardSeenRunning;
        float camerasUntil;
        readonly Dictionary<string, float> checks = new Dictionary<string, float>();

        public StepState this[Step s] => steps[(int)s];
        public int CornerIndex => touched.Count;
        // The touch check's distances so far, in metres, by the sensor touched
        public IReadOnlyDictionary<string, float> Touched => checks;
        public WandTips Tips => tips;
        public string Prompt { get; private set; } = "";

        public static VrCalibration Ensure(GameObject host)
        {
            var c = host.GetComponent<VrCalibration>();
            return c != null ? c : host.AddComponent<VrCalibration>();
        }

        void Awake()
        {
            leftTrigger = new InputAction(binding: "<XRController>{LeftHand}/{TriggerButton}");
            rightTrigger = new InputAction(binding: "<XRController>{RightHand}/{TriggerButton}");
            leftTrigger.Enable();
            rightTrigger.Enable();
            tips = WandTips.Load();
            var t = tips.wands.Count > 0 ? tips.wands[tips.wands.Count - 1] : null;
            if (t != null) steps[(int)Step.Tip].Line = TipLine(t);
        }

        void OnDestroy()
        {
            leftTrigger?.Dispose();
            rightTrigger?.Dispose();
            headsetView.Stop();
            look.Stop();
            SteamVrReader.Active?.Want(this, 0f);
        }

        void Start()
        {
            aligner = FindFirstObjectByType<RoomAligner>();
            tablet = GetComponent<TrainerTablet>();
            var origin = FindFirstObjectByType<XROrigin>();
            Transform space = origin != null ? (origin.CameraFloorOffsetObject != null ? origin.CameraFloorOffsetObject.transform : origin.transform) : null;
            realRoom = space != null ? space.Find("Real Room") ?? space : null;
        }

        public void Run(Step s)
        {
            var reader = SteamVrReader.Active;
            Debug.Log($"[XRE] Calibration, {steps[(int)s].Name}: {(steps[(int)s].Running ? "stopped" : "started")}" + (reader == null || reader.Answering ? "." : " (SteamVR's poses are not coming)."));
            switch (s)
            {
                case Step.Room:
                    steps[0].Running = true;
                    boundsAsked = reader != null ? reader.BoundsVersion : -1;
                    reader?.ReadBoundsNow();
                    aligner?.SpaceCheck?.Run();
                    roomUntil = Time.unscaledTime + 2f;
                    break;
                case Step.Tip:
                    tipFrom = 0;
                    if (steps[1].Running) { steps[1].Done("Stopped."); tipStartAt = -1f; Prompt = ""; break; }
                    if (reader == null || !reader.Answering) { steps[1].Done(ReaderMissing); break; }
                    steps[1].Running = true;
                    tipStartAt = Time.unscaledTime + CountdownSeconds;
                    Say("Hold a wand's tip on a fixed point, such as a floor tile's corner. Turn the wand slowly about the tip when it says start.");
                    break;
                case Step.Board:
                    if (steps[2].Running) { steps[2].Done("Stopped."); touched.Clear(); Prompt = ""; break; }
                    if (reader == null || !reader.Answering) { steps[2].Done(ReaderMissing); break; }
                    if (tips.wands.Count == 0) { steps[2].Done("Calibrate the wand's tip first (step 2)."); break; }
                    touched.Clear();
                    boardWand = "";
                    steps[2].Running = true;
                    Say(CornerPrompt(0));
                    break;
                case Step.Cameras:
                    tablet?.Hub?.ReadBoard();
                    CameraStands.Active?.RefreshSoon();
                    steps[3].Running = true;
                    boardSeenRunning = false;
                    camerasUntil = Time.unscaledTime + 90f;
                    break;
                case Step.Look:
                    if (steps[5].Running)
                    {
                        look.Stop();
                        break;
                    }
                    if (!look.Start())
                    {
                        if (look.Result != null) lookAt = Time.realtimeSinceStartup;
                        steps[5].Done(TrackingHub.AllowProcesses ? BoardLook.Line(look.Result) : "The board look runs only in the trainer.");
                        break;
                    }
                    steps[5].Running = true;
                    Say(LookGuide);
                    break;
                case Step.Check:
                    if (steps[4].Running) { steps[4].Done(CheckLine()); Prompt = ""; break; }
                    if (reader == null || !reader.Answering) { steps[4].Done(ReaderMissing); break; }
                    if (tips.wands.Count == 0) { steps[4].Done("Calibrate the wand's tip first (step 2)."); break; }
                    checks.Clear();
                    steps[4].Running = true;
                    Say("Touch the Kinect's colour lens, or a phone's lens, with the wand tip and pull the trigger.");
                    break;
            }
        }

        public const string ReaderMissing = "The headset's poses are not coming: wake the headset and connect it to this laptop.";

        public static string CornerPrompt(int i) => $"Touch corner {i + 1} of 4, {BoardTouch.CornerNames[Mathf.Clamp(i, 0, 3)]}, with the wand tip and pull its trigger.";

        void Say(string line)
        {
            Prompt = line;
            Narrator.Announce(line);
            Debug.Log("[XRE] Calibration: " + line);
        }

        void Update()
        {
            var reader = SteamVrReader.Active;
            var page = tablet != null ? tablet.SetupPage : TrainerTablet.Page.Home;
            bool open = page == TrainerTablet.Page.Calibration;
            bool busy = steps[1].Running || steps[2].Running || steps[4].Running;
            reader?.Want(this, busy ? 90f : open ? 30f : 0f);
            bool hosted = tablet != null && tablet.Hosted;
            bool wantView = look.Running || (!hosted && (page == TrainerTablet.Page.Calibration || page == TrainerTablet.Page.Calibrating || page == TrainerTablet.Page.Feeds));
            if (wantView && !headsetView.Running && TrackingHub.AllowProcesses && Time.unscaledTime >= nextViewTry)
            {
                nextViewTry = Time.unscaledTime + 10f;
                headsetView.Start();
            }
            else if (!wantView && headsetView.Running) headsetView.Stop();
            ShowTips(open || busy, reader);
            if (reader == null) return;

            float now = Time.unscaledTime;
            if (steps[0].Running && (reader.BoundsVersion != boundsAsked || now > roomUntil)
                && (aligner == null || aligner.SpaceCheck == null || aligner.SpaceCheck.Done || now > roomUntil + TrackingSpaceCheck.Seconds + 2f))
                steps[0].Done(RoomLine(reader));
            if (steps[1].Running) UpdateTip(reader);
            if (steps[2].Running) UpdateBoard(reader);
            if (steps[3].Running && tablet != null && tablet.Hub != null)
            {
                if (tablet.Hub.BoardRunning) boardSeenRunning = true;
                else if (boardSeenRunning || now > camerasUntil) steps[3].Done(TrainerTablet.BoardLine(tablet.Hub.BoardStatus, tablet.Hub.BoardResult));
            }
            if (steps[4].Running) UpdateCheck(reader);
            if (steps[5].Running && !look.Running)
            {
                var r = look.Result;
                lookAt = Time.realtimeSinceStartup;
                string line = BoardLook.Line(r);
                if (r == null || !r.Ok) line += " Or touch the board's corners with the wand tip.";
                steps[5].Done(line);
                Say(line);
                if (r != null && r.Ok)
                {
                    CameraStands.Active?.RefreshSoon();
                    aligner?.AdoptHeadsetPlacement();
                }
            }
        }

        public string RoomLine(SteamVrReader reader)
        {
            var b = reader.Bounds();
            int bases = 0;
            if (reader.Latest(out var r)) foreach (var k in r.Devices.Keys) if (k.StartsWith("base", StringComparison.Ordinal)) bases++;
            string room = b == null ? "SteamVR's boundary could not be read."
                : $"Boundary {b.Count} corners, {Mathf.Abs(RealRoom.SignedArea(b)):0.0} m², set up {TrainerTablet.SetupTime(reader.BoundsSetup)}; {bases} base stations.";
            var check = aligner != null ? aligner.SpaceCheck : null;
            return check != null && check.Line.Length > 0 ? room + " " + check.Line : room;
        }

        void UpdateTip(SteamVrReader reader)
        {
            float now = Time.unscaledTime;
            if (now < tipStartAt)
            {
                Prompt = $"Hold the tip on a fixed point. Starting in {Mathf.CeilToInt(tipStartAt - now)}.";
                return;
            }
            if (tipFrom <= 0)
            {
                tipFrom = SteamVrReader.Now;
                tipTo = tipFrom + TipSeconds;
                Say("Start: turn the wand slowly about its tip, every way, keeping the tip still.");
            }
            double t = SteamVrReader.Now;
            if (t < tipTo)
            {
                Prompt = $"Turn the wand about its tip, keeping the tip still: {Mathf.CeilToInt((float)(tipTo - t))} s.";
                return;
            }
            var readings = reader.Between(tipFrom, tipTo);
            tipFrom = 0;
            tipStartAt = -1f;
            WandTip best = null;
            string why = "Neither wand turned enough about its tip: turn it at least 30 degrees each way.";
            foreach (string wand in new[] { "left", "right" })
            {
                var poses = new List<SteamVrSpace.Device>();
                foreach (var r in readings) if (r.Devices.TryGetValue(wand, out var d)) poses.Add(d);
                if (!PivotFit.Solve(poses, out Vector3 tip, out _, out float rms, out float spread) || spread < PivotFit.MinSpreadDegrees) continue;
                if (best != null && spread <= best.turned_deg) continue;
                if (rms > PivotFit.MaxResidualMetres || tip.magnitude > 0.4f)
                {
                    why = $"The {wand} wand's tip moved {rms * 1000f:0.0} mm while it turned: keep the tip on the point and try again.";
                    continue;
                }
                best = new WandTip
                {
                    wand = wand, tip = new[] { tip.x, tip.y, tip.z }, residual_mm = rms * 1000f, turned_deg = spread, poses = poses.Count,
                    saved = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                };
            }
            if (best == null)
            {
                steps[1].Done(why);
                Say(why);
                return;
            }
            tips.Set(best);
            tips.Save();
            string line = TipLine(best);
            steps[1].Done(line);
            Say(line);
        }

        public static string TipLine(WandTip t) =>
            $"{(t.wand == "left" ? "Left" : "Right")} wand tip: {t.residual_mm:0.0} mm residual over {t.poses} poses, turned {t.turned_deg:0}°.";

        bool Touch(SteamVrReader reader, out string wand, out Vector3 point, out string problem)
        {
            wand = "";
            point = Vector3.zero;
            problem = "";
            bool left = leftTrigger.WasPressedThisFrame(), right = rightTrigger.WasPressedThisFrame();
            if (!left && !right) return false;
            wand = right ? "right" : "left";
            var tip = tips.Of(wand);
            if (tip == null)
            {
                problem = $"The {wand} wand's tip is not calibrated: use the other wand or calibrate this one (step 2).";
                return false;
            }
            double now = SteamVrReader.Now;
            var pts = new List<Vector3>();
            foreach (var r in reader.Between(now - 0.6, now - 0.1))
                if (r.Devices.TryGetValue(wand, out var d)) pts.Add(SteamVrSpace.PointOn(d, tip.Tip));
            if (!BoardTouch.StillPoint(pts, out point, out float spread))
            {
                problem = "SteamVR's poses are not coming for that wand.";
                return false;
            }
            if (spread > StillMetres)
            {
                problem = $"The tip moved {spread * 1000f:0} mm: hold it still on the point, then pull the trigger.";
                return false;
            }
            return true;
        }

        void UpdateBoard(SteamVrReader reader)
        {
            if (posting) return;
            if (boardAnswer != null)
            {
                string answer = boardAnswer;
                boardAnswer = null;
                touchAt = Time.realtimeSinceStartup;
                touchOk = answerOk;
                touchPending = answerPending;
                touchLine = answer;
                steps[2].Done(answer);
                Say(answer);
                CameraStands.Active?.RefreshSoon();
                aligner?.AdoptHeadsetPlacement();
                return;
            }
            if (!Touch(reader, out string wand, out Vector3 point, out string problem))
            {
                if (problem.Length > 0) Say(problem);
                return;
            }
            if (boardWand.Length > 0 && wand != boardWand)
            {
                Say($"Use the same wand for all four corners: the {boardWand} one.");
                return;
            }
            boardWand = wand;
            touched.Add(point);
            if (touched.Count < 4)
            {
                Say(CornerPrompt(touched.Count));
                return;
            }
            var corners = new List<Vector3>(touched);
            touched.Clear();
            bool fitted = BoardTouch.Fit(corners, out Quaternion rotation, out Vector3 origin, out float rms);
            float worstMiss = 0f;
            int worst = -1;
            if (fitted) worst = BoardTouch.WorstCorner(corners, rotation, origin, out worstMiss);
            if (!fitted || BoardTouch.Refused(corners, rotation, origin))
            {
                string line = !fitted ? "The corners could not be fitted: touch them again in the order shown."
                    : $"The corners do not fit the board (corner {worst + 1} is {worstMiss * 1000f:0} mm off): touch them again in the order shown.";
                Say(line + " " + CornerPrompt(0));
                return;
            }
            var tip = tips.Of(wand);
            string body = BoardTouch.Json(corners, rotation, origin, rms, tip != null ? tip.residual_mm / 1000f : 0f, DateTime.Now);
            Save(body);
            string fit = $"Corners fitted within {rms * 1000f:0.0} mm.";
            Prompt = fit + " Placing the Kinect from the board.";
            string address = TrackingSettings.Join(TrackingSettings.Load(TrackingSettings.DefaultPath).skeletons, "/board_steamvr");
            posting = true;
            new Thread(() =>
            {
                string text = BoardTouch.Post(address, body, out string error);
                string line;
                bool ok = false, pending = false;
                if (text == null) line = fit + " The skeleton service did not answer (" + error + "); the touch is kept in 05_Data\\Calibration\\board_touch.json.";
                else if (BoardTouch.ParseAnswer(text, out string message, out float placedRms, out pending))
                {
                    ok = true;
                    line = fit + " " + (message.Length > 0 ? UiCopy.Clean(message) : pending ? "Corners kept: now read the board." : "Kinect placed from the board.")
                        + (pending || float.IsNaN(placedRms) ? "" : $" Within {placedRms * 100f:0.0} cm.");
                }
                else line = fit + " The skeleton service refused: " + (message.Length > 0 ? message : text.Length > 120 ? text.Substring(0, 120) : text);
                answerOk = ok;
                answerPending = ok && pending;
                boardAnswer = line;
                posting = false;
            }) { IsBackground = true, Name = "Board to SteamVR" }.Start();
        }

        static void Save(string body)
        {
            try
            {
                string path = Path.Combine(TutorialStore.DataRoot, "Calibration", "board_touch.json");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, body);
            }
            catch (Exception e) { Debug.LogWarning("[XRE] The board touch could not be saved: " + e.Message); }
        }

        void UpdateCheck(SteamVrReader reader)
        {
            if (!Touch(reader, out _, out Vector3 point, out string problem))
            {
                if (problem.Length > 0) Say(problem);
                return;
            }
            Vector3 at = SteamVrSpace.ToTracking(point);
            if (!Nearest(at, out string name, out float metres))
            {
                bool linked = aligner == null || aligner.CurrentCalibration != null;
                Say(linked ? $"No placed sensor within {CheckReach * 100f:0} cm of the tip." : KinectTwin.NotInRoomText + ": calibrate on the main menu first.");
                return;
            }
            checks[name] = metres;
            string line = $"{UiCopy.DeviceName(name)}: {metres * 100f:0.0} cm from its twin.";
            steps[4].Line = CheckLine();
            steps[4].When = DateTime.Now.ToString("HH:mm:ss");
            Say(line);
        }

        // The placed twin lens nearest a point in tracking space
        public static bool Nearest(Vector3 at, out string name, out float metres)
        {
            name = "";
            metres = float.PositiveInfinity;
            var twin = KinectTwin.Active;
            if (twin != null && twin.Placed)
            {
                float d = (twin.Pose.position + twin.Pose.rotation * KinectTwin.LensOnSensor - at).magnitude;
                if (d < metres) { metres = d; name = "Kinect"; }
            }
            var stands = CameraStands.Active;
            if (stands != null)
                foreach (var s in stands.Stands)
                {
                    if (s.Dimmed || s.Body == null || !s.Root.gameObject.activeSelf) continue;
                    float d = (s.Body.localPosition - at).magnitude;
                    if (d < metres) { metres = d; name = s.Place.Name; }
                }
            return metres <= CheckReach;
        }

        // The room's placement in the tablet's words, or "" without a tablet
        public string PlacementLine() => tablet != null ? tablet.RoomNow().Status : "";

        // The touch check's distances
        string CheckLine()
        {
            var parts = new List<string>();
            foreach (var kv in checks) parts.Add($"{UiCopy.DeviceName(kv.Key)} {kv.Value * 100f:0.0} cm");
            return parts.Count == 0 ? "Nothing touched yet." : string.Join(" · ", parts) + " from their twins.";
        }

        public RoomAttempt LastAttempt()
        {
            float now = Time.realtimeSinceStartup;
            var r = look.Result;
            if (r != null && lookAt >= 0f && lookAt >= touchAt)
                return new RoomAttempt
                {
                    ByLook = true, Ok = r.Ok, Pending = r.Ok && r.Pending, Reason = r.Reason ?? "", Line = BoardLook.Line(r), AgeSeconds = now - lookAt,
                    TouchDiffCm = float.IsNaN(r.TouchMaxMm) ? -1f : r.TouchMaxMm / 10f,
                };
            if (touchAt >= 0f) return new RoomAttempt { ByLook = false, Ok = touchOk, Pending = touchPending, Line = touchLine, AgeSeconds = now - touchAt };
            return null;
        }

        void ShowTips(bool on, SteamVrReader reader)
        {
            SteamVrReader.Reading latest = default;
            bool have = on && reader != null && reader.Latest(out latest) && realRoom != null;
            foreach (var t in tips.wands)
            {
                if (!tipMarks.TryGetValue(t.wand, out var mark) || mark == null)
                {
                    if (!have) continue;
                    var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    go.name = "Wand Tip " + t.wand;
                    Destroy(go.GetComponent<Collider>());
                    go.transform.SetParent(realRoom, false);
                    go.transform.localScale = Vector3.one * 0.012f;
                    tipMarks[t.wand] = mark = go.transform;
                }
                bool show = have && latest.Devices.TryGetValue(t.wand, out var d);
                if (mark.gameObject.activeSelf != show) mark.gameObject.SetActive(show);
                if (show) mark.localPosition = SteamVrSpace.ToTracking(SteamVrSpace.PointOn(latest.Devices[t.wand], t.Tip));
            }
        }
    }
}
