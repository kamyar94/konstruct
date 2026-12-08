using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace XRE.GroupProject
{
    [Serializable]
    public sealed class TutorialStep
    {
        public string title = "";
        public string description = "";
        public string framesFile = "";
        public float seconds;
        public int frames;
        public string recorded = "";
        public string computer = "";
        public string[] sensors = new string[0];
        public string take = "";
        public double started_unix, stopped_unix, kept_from_unix, kept_to_unix;

        public string refine_job = "", refine_state = "", refine_choice = "", refine_message = "", refine_live_file = "";
        public double refine_started_unix;
        public int refine_rows, refine_replaced;
        public float refine_median_cm = -1f, refine_p95_cm = -1f, refine_head_median_cm = -1f, refine_head_p95_cm = -1f;
        [NonSerialized] public int refine_place;
        [NonSerialized] public float refine_progress;
        [NonSerialized] public string refine_stage = "";
        [NonSerialized] public string[] refine_stages;
        [NonSerialized] public string refine_stage_text = "";
        // The lab computer's minutes left for the running job
        [NonSerialized] public float refine_minutes_left = -1f;

        public void ForgetRefine()
        {
            refine_job = refine_state = refine_choice = refine_message = refine_stage = refine_stage_text = "";
            refine_stages = null;
            refine_minutes_left = -1f;
            refine_started_unix = 0;
            refine_rows = refine_replaced = refine_place = 0;
            refine_progress = 0f;
            refine_median_cm = refine_p95_cm = refine_head_median_cm = refine_head_p95_cm = -1f;
        }
    }

    // When, where and with which sensors a recording was made
    public static class RecordingInfo
    {
        public static string Now() => DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

        public static string Computer => Environment.MachineName;

        public static string[] Sensors()
        {
            var list = new List<string> { "Kinect v2" };
            if (CameraFusion.Instance != null)
                foreach (var d in CameraFusion.Instance.CameraDevices)
                    if (!list.Contains(d)) list.Add(d);
            return list.ToArray();
        }

        public static string[] Union(string[] a, string[] b)
        {
            var list = new List<string>(a ?? new string[0]);
            foreach (var d in b ?? new string[0]) if (!list.Contains(d)) list.Add(d);
            return list.ToArray();
        }
    }

    // A task recorded by a teacher
    [Serializable]
    public sealed class Tutorial
    {
        public string id = "";
        public string title = "";
        public string description = "";
        public string author = "";
        public string created = "";
        public string modified = "";
        public string format = "xre-recording-1";
        public List<TutorialStep> steps = new List<TutorialStep>();
        [NonSerialized] public bool BuiltIn;
    }

    // One recorded instant
    public sealed class RecordedFrame
    {
        public float t;
        public readonly Vector3[] Joints = new Vector3[KJ.Count];
        public readonly int[] States = new int[KJ.Count];
        public Vector4 Floor;
        public bool Xr;
        public Pose Head = Pose.identity, Left = Pose.identity, Right = Pose.identity;
        public double Unix;
        public float Age;
        // The controllers' tracking
        public bool LeftTracked, RightTracked;
        public int LeftState, RightState;
        public string LeftMeta = "", RightMeta = "";
        public HandPose LeftHand = HandPose.None, RightHand = HandPose.None;

        public static RecordedFrame From(BodySample s, float t)
        {
            var f = new RecordedFrame { t = t, Floor = s.Floor };
            Array.Copy(s.Positions, f.Joints, KJ.Count);
            Array.Copy(s.States, f.States, KJ.Count);
            return f;
        }

        public void Keep(TrackedPoses p)
        {
            Xr = p.Xr;
            Head = p.Head;
            Left = p.Left.Pose;
            Right = p.Right.Pose;
            LeftTracked = p.Left.Tracked;
            RightTracked = p.Right.Tracked;
            LeftState = p.Left.State;
            RightState = p.Right.State;
            LeftMeta = p.Left.Meta ?? "";
            RightMeta = p.Right.Meta ?? "";
            LeftHand = p.LeftHand;
            RightHand = p.RightHand;
        }
    }

    // Record, pause and stop
    public sealed class StepRecorder
    {
        public enum Mode { Idle, Recording, Paused }

        public const double SameMoment = 0.001;

        public Mode State { get; private set; } = Mode.Idle;
        public List<RecordedFrame> Frames { get; private set; } = new List<RecordedFrame>();
        public float Seconds => (float)elapsed;

        double elapsed, lastAt = double.NaN, unixOffset = double.NaN;

        public void Start(double unixMinusClock = double.NaN)
        {
            Frames = new List<RecordedFrame>();
            elapsed = 0;
            lastAt = double.NaN;
            unixOffset = unixMinusClock;
            State = Mode.Recording;
        }

        // The moment a body shows
        public static double MomentOf(BodySample s, double now) => now - Math.Max(0f, s.Age);

        // The step's clock at a moment on Unity's clock
        public float ClockAt(double at) => double.IsNaN(lastAt) ? (float)elapsed : (float)(elapsed + Math.Max(0.0, at - lastAt));

        public void Pause()
        {
            if (State == Mode.Recording) State = Mode.Paused;
        }

        public void Resume()
        {
            if (State != Mode.Paused) return;
            lastAt = double.NaN;
            State = Mode.Recording;
        }

        public List<RecordedFrame> Stop()
        {
            State = Mode.Idle;
            return Frames;
        }

        public void Add(BodySample s, double now, bool xr, Pose head, Pose left, Pose right)
        {
            var p = TrackedPoses.None;
            p.Xr = xr;
            p.Head = head;
            p.Left.Pose = left;
            p.Right.Pose = right;
            Add(s, now, p);
        }

        // A body as it arrives, with the headset's devices at its moment
        public bool Add(BodySample s, double now, TrackedPoses poses)
        {
            if (State != Mode.Recording || !s.HasBody) return false;
            double at = MomentOf(s, now);
            if (!double.IsNaN(lastAt))
            {
                if (at <= lastAt + SameMoment) return false;
                elapsed += at - lastAt;
            }
            lastAt = at;
            var f = RecordedFrame.From(s, (float)elapsed);
            f.Keep(poses);
            f.Age = Math.Max(0f, s.Age);
            f.Unix = double.IsNaN(unixOffset) ? 0.0 : at + unixOffset;
            Frames.Add(f);
            return true;
        }

        // The laptop time of rows' t = 0
        public static double RowsStartUnix(List<RecordedFrame> rows, double takeStartedUnix, float firstT)
        {
            if (rows != null && rows.Count > 0 && rows[0].Unix > 0) return rows[0].Unix;
            return takeStartedUnix + firstT;
        }
    }

    // Plays recorded frames as a body source at their own times, looping
    public sealed class RecordingBodySource : IBodySource, IStepClock
    {
        public const double HeldEverySeconds = 0.25;

        readonly List<RecordedFrame> frames;
        double start = double.NaN, givenAt = double.NegativeInfinity, shownAt;
        int index = -1;

        public RecordingBodySource(List<RecordedFrame> frames) { this.frames = frames ?? new List<RecordedFrame>(); }

        public bool IsSynthetic => true;
        public string Status => frames.Count > 0 ? "Recorded motion" : "No recording";
        public float FramesPerSecond => 30f;
        public float Duration => frames.Count > 0 ? frames[frames.Count - 1].t : 0f;
        public float Progress { get; private set; }
        public int StepIndex { get; set; }
        public float StepTime => index >= 0 && index < frames.Count ? frames[index].t : 0f;

        public void Restart() => start = double.NaN;

        public bool Poll(BodySample sample, double now)
        {
            if (frames.Count == 0) return false;
            if (double.IsNaN(start)) start = now;
            float duration = Mathf.Max(Duration, 0.001f);
            float t = (float)((now - start) % (duration + 0.5));
            int i = 0;
            while (i + 1 < frames.Count && frames[i + 1].t <= t) i++;
            Progress = Mathf.Clamp01(t / duration);
            if (i == index && now - givenAt < HeldEverySeconds) return false;
            if (i != index) shownAt = now;
            index = i;
            givenAt = now;
            var f = frames[i];
            Array.Copy(f.Joints, sample.Positions, KJ.Count);
            Array.Copy(f.States, sample.States, KJ.Count);
            sample.Floor = f.Floor;
            sample.BodyId = 7;
            sample.HasBody = true;
            sample.Age = (float)(now - shownAt);
            return true;
        }

        public void Dispose() { }
    }

    // Tutorials and learner sessions stored on disk
    public static class TutorialStore
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public const string BuiltInId = "builtin_box_lift";

        // Tests point this at a folder of their own
        public static string OverrideRoot;

        public static string DataRoot
        {
            get
            {
                if (!string.IsNullOrEmpty(OverrideRoot)) return OverrideRoot;
                string team = ProjectPaths.Data;
                return Directory.Exists(team) ? team : Path.Combine(Application.persistentDataPath, "Data");
            }
        }

        public static string TutorialsRoot => Path.Combine(DataRoot, "Tutorials");
        public static string SessionsRoot => Path.Combine(DataRoot, "Sessions");
        public static string DraftsRoot => Path.Combine(DataRoot, "TutorialDrafts");

        // The reference lift that comes with the trainer, played from the built-in motion
        public static Tutorial BuiltIn() => new Tutorial
        {
            id = BuiltInId, title = "Box lift from the floor", author = UiCopy.TrainerName, BuiltIn = true,
            description = "Lift the box from the floor to waist height. Bend your knees. Keep your back straight.",
            steps = new List<TutorialStep>
            {
                new TutorialStep { title = "Squat and lift", description = "Stand close to the box. Feet shoulder-width apart. Bend your knees. Keep your back straight. Grip the box with both hands. Hold it close to your body. Stand up by straightening your legs." },
            },
        };

        public static List<Tutorial> All()
        {
            var list = new List<Tutorial> { BuiltIn() };
            if (!Directory.Exists(TutorialsRoot)) return list;
            foreach (string dir in Directory.GetDirectories(TutorialsRoot).OrderBy(d => d))
            {
                var t = Load(dir);
                if (t != null) list.Add(t);
            }
            return list;
        }

        static Tutorial Load(string dir)
        {
            try
            {
                string json = Path.Combine(dir, "tutorial.json");
                return File.Exists(json) ? JsonUtility.FromJson<Tutorial>(File.ReadAllText(json)) : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static string NewId(string title)
        {
            string slug = new string((title ?? "task").ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray()).Trim('_');
            if (slug.Length > 32) slug = slug.Substring(0, 32);
            return $"{DateTime.Now:yyyyMMdd_HHmmss}_{(slug.Length > 0 ? slug : "task")}";
        }

        // Writes tutorial.json and one CSV of frames per recorded step
        public static string Save(Tutorial t, IDictionary<int, List<RecordedFrame>> framesByStep, string root = null,
            IDictionary<int, List<RecordedFrame>> liveByStep = null)
        {
            if (string.IsNullOrEmpty(t.id)) t.id = NewId(t.title);
            if (string.IsNullOrEmpty(t.created)) t.created = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            t.modified = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            string dir = Path.Combine(root ?? TutorialsRoot, t.id);
            Directory.CreateDirectory(Path.Combine(dir, "steps"));
            for (int i = 0; i < t.steps.Count; i++)
            {
                if (framesByStep == null || !framesByStep.TryGetValue(i, out var frames) || frames == null) continue;
                var step = t.steps[i];
                step.framesFile = $"steps/step_{i + 1:00}.csv";
                step.frames = frames.Count;
                step.seconds = frames.Count > 0 ? frames[frames.Count - 1].t : 0f;
                WriteFrames(Path.Combine(dir, step.framesFile), frames);
            }
            if (liveByStep != null) WriteLive(t, liveByStep, dir);
            File.WriteAllText(Path.Combine(dir, "tutorial.json"), JsonUtility.ToJson(t, true));
            return dir;
        }

        // The recordings kept beside refined steps
        static void WriteLive(Tutorial t, IDictionary<int, List<RecordedFrame>> liveByStep, string dir)
        {
            foreach (var step in t.steps)
            {
                if (string.IsNullOrEmpty(step.refine_live_file)) continue;
                string old = Path.Combine(dir, step.refine_live_file);
                if (File.Exists(old)) File.Delete(old);
                step.refine_live_file = "";
            }
            for (int i = 0; i < t.steps.Count; i++)
            {
                if (!liveByStep.TryGetValue(i, out var live) || live == null || live.Count == 0) continue;
                t.steps[i].refine_live_file = LiveFile(i);
                WriteFrames(Path.Combine(dir, t.steps[i].refine_live_file), live);
            }
        }

        // "steps/step_02_live.csv"
        public static string LiveFile(int stepIndex) => $"steps/step_{stepIndex + 1:00}_live.csv";

        public static List<RecordedFrame> LoadFrames(Tutorial t, int stepIndex, string root = null)
        {
            if (t == null || t.BuiltIn || stepIndex < 0 || stepIndex >= t.steps.Count) return null;
            string file = t.steps[stepIndex].framesFile;
            if (string.IsNullOrEmpty(file)) return null;
            string path = Path.Combine(root ?? TutorialsRoot, t.id, file);
            return File.Exists(path) ? ReadFrames(path) : null;
        }

        // The recording kept beside a step that plays its refined motion, or null
        public static List<RecordedFrame> LoadLiveFrames(Tutorial t, int stepIndex, string root = null)
        {
            if (t == null || t.BuiltIn || stepIndex < 0 || stepIndex >= t.steps.Count) return null;
            string file = t.steps[stepIndex].refine_live_file;
            if (string.IsNullOrEmpty(file)) return null;
            string path = Path.Combine(root ?? TutorialsRoot, t.id, file);
            return File.Exists(path) ? ReadFrames(path) : null;
        }

        static readonly string[] JointNames =
        {
            "SpineBase", "SpineMid", "Neck", "Head", "ShoulderLeft", "ElbowLeft", "WristLeft", "HandLeft", "ShoulderRight", "ElbowRight",
            "WristRight", "HandRight", "HipLeft", "KneeLeft", "AnkleLeft", "FootLeft", "HipRight", "KneeRight", "AnkleRight", "FootRight",
            "SpineShoulder", "HandTipLeft", "ThumbLeft", "HandTipRight", "ThumbRight",
        };

        static string Header()
        {
            var sb = new StringBuilder("t,floor_x,floor_y,floor_z,floor_w");
            foreach (string j in JointNames) sb.Append($",{j}_x,{j}_y,{j}_z,{j}_state");
            sb.Append(",xr");
            foreach (string d in new[] { "head", "left", "right" }) sb.Append($",{d}_px,{d}_py,{d}_pz,{d}_qx,{d}_qy,{d}_qz,{d}_qw");
            sb.Append(",trunk_flexion,knee_left,knee_right");
            sb.Append(",unix,body_age,left_tracked,left_state,left_pos,right_tracked,right_state,right_pos");
            foreach (string h in new[] { "left_hand", "right_hand" })
                sb.Append($",{h}_tracked,{h}_conf,{h}_hifi,{h}_wrist_tracked,{h}_palm_tracked")
                  .Append($",{h}_wrist_px,{h}_wrist_py,{h}_wrist_pz,{h}_wrist_qx,{h}_wrist_qy,{h}_wrist_qz,{h}_wrist_qw")
                  .Append($",{h}_palm_x,{h}_palm_y,{h}_palm_z,{h}_tip_x,{h}_tip_y,{h}_tip_z,{h}_thumb_x,{h}_thumb_y,{h}_thumb_z");
            return sb.ToString();
        }

        const int PoseColumns = 21, AngleColumns = 3, DeviceColumns = 8, HandColumns = 21;

        public static void WriteFrames(string path, List<RecordedFrame> frames)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var w = new StreamWriter(path, false, new UTF8Encoding(false))) WriteFrames(w, frames);
        }

        // A step's frames as the text of its CSV
        public static string FramesCsv(List<RecordedFrame> frames)
        {
            using (var w = new StringWriter(Inv) { NewLine = "\n" })
            {
                WriteFrames(w, frames ?? new List<RecordedFrame>());
                return w.ToString();
            }
        }

        // The rows, with the angles computed from each frame's joints
        static void WriteFrames(TextWriter w, List<RecordedFrame> frames)
        {
            var angles = new BodyAngles();
            var quality = new JointQuality[KJ.Count];
            w.WriteLine(Header());
            var sb = new StringBuilder(1024);
            foreach (var f in frames)
            {
                sb.Clear();
                sb.Append(F(f.t)).Append(',').Append(F(f.Floor.x)).Append(',').Append(F(f.Floor.y)).Append(',').Append(F(f.Floor.z)).Append(',').Append(F(f.Floor.w));
                for (int k = 0; k < KJ.Count; k++)
                    sb.Append(',').Append(F(f.Joints[k].x)).Append(',').Append(F(f.Joints[k].y)).Append(',').Append(F(f.Joints[k].z)).Append(',').Append(f.States[k].ToString(Inv));
                sb.Append(',').Append(f.Xr ? '1' : '0');
                foreach (var p in new[] { f.Head, f.Left, f.Right }) AppendPose(sb, p);
                for (int k = 0; k < KJ.Count; k++) quality[k] = f.States[k] == 0 ? JointQuality.Lost : JointQuality.Ok;
                JointAngles.Compute(f.Joints, quality, new Ground(f.Floor, f.Joints).Up, angles);
                sb.Append(',').Append(F(angles.TrunkFlexion.Value)).Append(',').Append(F(angles.KneeFlexion[0].Value)).Append(',').Append(F(angles.KneeFlexion[1].Value));
                sb.Append(',').Append(D(f.Unix)).Append(',').Append(F(f.Age))
                  .Append(',').Append(f.LeftTracked ? '1' : '0').Append(',').Append(f.LeftState.ToString(Inv)).Append(',').Append(W(f.LeftMeta))
                  .Append(',').Append(f.RightTracked ? '1' : '0').Append(',').Append(f.RightState.ToString(Inv)).Append(',').Append(W(f.RightMeta));
                AppendHand(sb, f.LeftHand);
                AppendHand(sb, f.RightHand);
                w.WriteLine(sb.ToString());
            }
        }

        static void AppendHand(StringBuilder sb, HandPose h)
        {
            sb.Append(',').Append(h.Tracked ? '1' : '0').Append(',').Append(W(h.Confidence)).Append(',').Append(F(h.HighFidelity))
              .Append(',').Append(h.WristTracked ? '1' : '0').Append(',').Append(h.PalmTracked ? '1' : '0');
            AppendPose(sb, h.Wrist);
            foreach (var v in new[] { h.Palm, h.MiddleTip, h.ThumbTip })
                sb.Append(',').Append(F(v.x)).Append(',').Append(F(v.y)).Append(',').Append(F(v.z));
        }

        static void AppendPose(StringBuilder sb, Pose p) =>
            sb.Append(',').Append(F(p.position.x)).Append(',').Append(F(p.position.y)).Append(',').Append(F(p.position.z))
              .Append(',').Append(F(p.rotation.x)).Append(',').Append(F(p.rotation.y)).Append(',').Append(F(p.rotation.z)).Append(',').Append(F(p.rotation.w));

        public static List<RecordedFrame> ReadFrames(string path)
        {
            var list = new List<RecordedFrame>();
            foreach (string line in File.ReadLines(path).Skip(1))
            {
                string[] c = line.Split(',');
                if (c.Length < 5 + KJ.Count * 4 + 1) continue;
                var f = new RecordedFrame { t = P(c[0]), Floor = new Vector4(P(c[1]), P(c[2]), P(c[3]), P(c[4])) };
                int i = 5;
                for (int k = 0; k < KJ.Count; k++, i += 4)
                {
                    f.Joints[k] = new Vector3(P(c[i]), P(c[i + 1]), P(c[i + 2]));
                    f.States[k] = (int)P(c[i + 3]);
                }
                f.Xr = c[i++] == "1";
                if (c.Length >= i + PoseColumns)
                {
                    f.Head = ReadPose(c, i);
                    f.Left = ReadPose(c, i + 7);
                    f.Right = ReadPose(c, i + 14);
                }
                i += PoseColumns + AngleColumns;
                if (c.Length >= i + DeviceColumns)
                {
                    f.Unix = double.Parse(c[i], Inv);
                    f.Age = P(c[i + 1]);
                    f.LeftTracked = c[i + 2] == "1";
                    f.LeftState = (int)P(c[i + 3]);
                    f.LeftMeta = c[i + 4];
                    f.RightTracked = c[i + 5] == "1";
                    f.RightState = (int)P(c[i + 6]);
                    f.RightMeta = c[i + 7];
                }
                i += DeviceColumns;
                if (c.Length >= i + 2 * HandColumns)
                {
                    f.LeftHand = ReadHand(c, i);
                    f.RightHand = ReadHand(c, i + HandColumns);
                }
                list.Add(f);
            }
            return list;
        }

        static HandPose ReadHand(string[] c, int i) => new HandPose
        {
            Tracked = c[i] == "1", Confidence = c[i + 1], HighFidelity = P(c[i + 2]), WristTracked = c[i + 3] == "1", PalmTracked = c[i + 4] == "1",
            Wrist = ReadPose(c, i + 5), Palm = ReadPoint(c, i + 12), MiddleTip = ReadPoint(c, i + 15), ThumbTip = ReadPoint(c, i + 18),
        };

        // A word in a column, never splitting the row
        static string W(string s) => (s ?? "").Replace(',', ' ').Replace('\n', ' ').Replace('\r', ' ');

        static Vector3 ReadPoint(string[] c, int i) => new Vector3(P(c[i]), P(c[i + 1]), P(c[i + 2]));
        static Pose ReadPose(string[] c, int i) => new Pose(ReadPoint(c, i), new Quaternion(P(c[i + 3]), P(c[i + 4]), P(c[i + 5]), P(c[i + 6])));
        static string F(float v) => float.IsNaN(v) || float.IsInfinity(v) ? "0" : v.ToString("0.#####", Inv);
        // The laptop's clock to a tenth of a millisecond
        static string D(double v) => double.IsNaN(v) || double.IsInfinity(v) ? "0" : v.ToString("0.####", Inv);
        static float P(string s) => float.Parse(s, Inv);

        public static string SaveSession(string learner, Tutorial t, IList<TrialStats> trials, IList<List<RecordedFrame>> trialFrames,
            IList<string> trialStarts = null, string[] sensors = null)
        {
            string id = $"{DateTime.Now:yyyyMMdd_HHmmss}_{(string.IsNullOrEmpty(learner) ? "learner" : NewId(learner).Substring(16))}";
            string dir = Path.Combine(SessionsRoot, id);
            Directory.CreateDirectory(dir);
            var session = new SessionRecord { id = id, learner = learner, tutorialId = t != null ? t.id : "", tutorialTitle = t != null ? t.title : "", date = RecordingInfo.Now(),
                computer = RecordingInfo.Computer, sensors = sensors ?? RecordingInfo.Sensors() };
            for (int i = 0; i < trials.Count; i++)
            {
                string file = $"trial_{i + 1}.csv";
                if (trialFrames != null && i < trialFrames.Count && trialFrames[i] != null) WriteFrames(Path.Combine(dir, file), trialFrames[i]);
                var s = trials[i];
                session.trials.Add(new SessionTrial
                {
                    index = i + 1, seconds = s.Seconds, trackedSeconds = s.TrackedSeconds, peakTrunk = s.PeakTrunk, peakKnee = s.PeakKnee,
                    shareTrunkAbove20 = s.ShareTrunkAbove20, framesFile = file,
                    recorded = trialStarts != null && i < trialStarts.Count ? trialStarts[i] : "",
                });
            }
            File.WriteAllText(Path.Combine(dir, "session.json"), JsonUtility.ToJson(session, true));
            return dir;
        }
    }

    [Serializable]
    public sealed class SessionTrial
    {
        public int index;
        public float seconds, trackedSeconds, peakTrunk, peakKnee, shareTrunkAbove20;
        public string framesFile;
        public string recorded = "";
    }

    [Serializable]
    public sealed class SessionRecord
    {
        public string id, learner, tutorialId, tutorialTitle, date;
        public string computer = "";
        public string[] sensors = new string[0];
        public List<SessionTrial> trials = new List<SessionTrial>();
    }

    // Names of the people who use the trainer, kept in 05_Data/Profiles/profiles.json
    [Serializable]
    public sealed class Profiles
    {
        public List<string> names = new List<string>();

        static string PathOnDisk => Path.Combine(TutorialStore.DataRoot, "Profiles", "profiles.json");

        public static Profiles Load()
        {
            try
            {
                return File.Exists(PathOnDisk) ? JsonUtility.FromJson<Profiles>(File.ReadAllText(PathOnDisk)) ?? new Profiles() : new Profiles();
            }
            catch (Exception)
            {
                return new Profiles();
            }
        }

        public void Add(string name)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0 || names.Contains(name)) return;
            names.Add(name);
            Directory.CreateDirectory(Path.GetDirectoryName(PathOnDisk));
            File.WriteAllText(PathOnDisk, JsonUtility.ToJson(this, true));
        }
    }
}
