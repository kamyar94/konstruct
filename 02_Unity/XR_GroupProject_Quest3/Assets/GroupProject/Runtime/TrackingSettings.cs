using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace XRE.GroupProject
{
    // One part of the tracking that runs outside the trainer
    [Serializable]
    public sealed class TrackingPart
    {
        public string key = "";
        public string name = "";
        public string check = "";        // answers while the part runs
        public string exe = "";          // program or .cmd file
        public string args = "";
        public string cwd = "";
        public string match = "";
        public string stop_first = "";

        public TrackingPart() { }

        public TrackingPart(string key, string name, string check, string exe, string args, string cwd, string match, string stopFirst = "")
        {
            this.key = key;
            this.name = name;
            this.check = check;
            this.exe = exe;
            this.args = args;
            this.cwd = cwd;
            this.match = match;
            stop_first = stopFirst;
        }
    }

    // The tracking pages' settings, from 05_Data/Settings/tracking.json
    [Serializable]
    public sealed class TrackingSettings
    {
        public string skeletons = "http://127.0.0.1:8452";
        public string cameras = "http://127.0.0.1:8444";
        public int picture_width = 400;
        public float pictures_per_second = 5f;
        public float lease_seconds = 20f;
        public string tools_python = "D:/Caches/venvs/instanthmr_quest3/Scripts/python.exe";
        public string board_script = "03_Tools/InstantHMR_Test/board_verticals.py";
        public string board_look_script = "03_Tools/HeadsetCamera/board_look.py";
        public string[] headset_placement = { "E:/XRE_InstantHMR_Quest3/data/steamvr_placement.json", "05_Data/InstantHMR_Test/steamvr_placement.json" };
        public string[] phone_placement = { "E:/XRE_InstantHMR_Quest3/data/phone_placement.json", "05_Data/InstantHMR_Test/phone_placement.json" };
        public string[] board_reading = { "E:/XRE_InstantHMR_Quest3/data/verticals_2026-11-08.json", "05_Data/InstantHMR_Test/verticals_2026-11-08.json" };
        public TrackingPart[] parts = DefaultParts();

        // Tests point this at their own file
        public static string OverridePath;

        public static string Root { get; private set; } = "";

        public static void FindRoot()
        {
            if (Root.Length == 0) Root = ProjectPaths.Root;
        }

        public static string DefaultPath
        {
            get
            {
                FindRoot();
                return OverridePath ?? Path.Combine(Root, "05_Data", "Settings", "tracking.json");
            }
        }

        public static TrackingPart[] DefaultParts() => new[]
        {
            new TrackingPart("bridge", "Kinect bridge", "http://127.0.0.1:18500/", "03_Tools/KinectLive/bin/KinectBridge.exe",
                "--port 18500 --kinect", "03_Tools/KinectLive/bin", "KinectBridge.exe"),
            new TrackingPart("cameras", "Camera service", "http://127.0.0.1:8444/state", "D:/Caches/Python/xre-pose-quest3/Scripts/python.exe",
                "pose_cams.py", "03_Tools/PoseCams", "pose_cams.py"),
            new TrackingPart("skeletons", "Skeleton service on PEQCUFA", "http://127.0.0.1:8452/status",
                "03_Tools/InstantHMR_Test/Start camera skeletons on PEQCUFA.cmd", "", "03_Tools/InstantHMR_Test", "8452:127.0.0.1:8452",
                "ssh -o BatchMode=yes -o ConnectTimeout=5 %GPU_HOST% E:\\XRE_InstantHMR_Quest3\\app\\peqcufa_stop.cmd"),
            new TrackingPart("devices", "Headset and wands reader", "http://127.0.0.1:8453/devices", "D:/Caches/venvs/instanthmr_quest3/Scripts/python.exe",
                "tracked_devices.py", "03_Tools/InstantHMR_Test", "tracked_devices.py"),
            new TrackingPart("objects", "Object marker service", "http://127.0.0.1:8480/status", "D:/Caches/venvs/instanthmr_quest3/Scripts/python.exe",
                "object_markers.py", "03_Tools/ObjectMarkers", "object_markers.py"),
            new TrackingPart("speech", "Kokoro speech", "http://127.0.0.1:8456/health", "03_Tools/KokoroTTS/Start Kokoro on PEQCUFA.cmd",
                "", "03_Tools/KokoroTTS", "8456:127.0.0.1:8880", "03_Tools/KokoroTTS/Stop Kokoro on PEQCUFA.cmd"),
            new TrackingPart("steamvr", "SteamVR", "", "D:/Program Files (x86)/Steam/steamapps/common/SteamVR/bin/win64/vrstartup.exe",
                "", "D:/Program Files (x86)/Steam/steamapps/common/SteamVR/bin/win64", "steamapps\\common\\SteamVR\\bin"),
            new TrackingPart("kinesync", "Kinesync", "http://127.0.0.1:8470/api/config", "D:/Caches/venvs/instanthmr_quest3/Scripts/python.exe",
                "kinesync.py", "03_Tools/Kinesync", "kinesync.py"),
        };

        public static TrackingSettings Load(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    var s = JsonUtility.FromJson<TrackingSettings>(File.ReadAllText(path));
                    if (s != null)
                    {
                        if (s.parts == null || s.parts.Length == 0) s.parts = DefaultParts();
                        return s;
                    }
                }
            }
            catch (Exception) { }
            return new TrackingSettings();
        }

        public TrackingPart Part(string key)
        {
            foreach (var p in parts) if (p.key == key) return p;
            return null;
        }

        // A path from the settings
        public static string Resolve(string path) =>
            string.IsNullOrEmpty(path) ? path : Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(Root, path));

        public static string Join(string address, string path) => address.TrimEnd('/') + path;
    }

    // The choice of body the trainer uses, kept in 05_Data/Settings/body_source.json
    public static class TrainerBody
    {
        public sealed class Choice
        {
            public readonly string Label, Live, Order;
            public Choice(string label, string live, string order) { Label = label; Live = live; Order = order; }
        }

        public static readonly Choice[] Choices =
        {
            new Choice("Combined + headset", "fused", "combined_vr,combined,kinect"),
            new Choice("Combined", "fused", "combined,kinect"),
            new Choice("Cameras + headset", "fused", "cameras_vr,cameras,kinect"),
            new Choice("Cameras", "fused", "cameras,kinect"),
            new Choice("Kinect", "kinect", ""),
        };

        public static int Current(BodySourceSettings s)
        {
            if (s == null || s.live != "fused") return Choices.Length - 1;
            string first = (s.order ?? "").Split(',')[0].Trim();
            for (int i = 0; i < Choices.Length; i++)
                if (Choices[i].Live == "fused" && Choices[i].Order.Split(',')[0] == first) return i;
            return 0;
        }

        // Sets the choice
        public static void Apply(BodySourceSettings s, int index)
        {
            var c = Choices[Mathf.Clamp(index, 0, Choices.Length - 1)];
            s.live = c.Live;
            if (c.Order.Length > 0) s.order = c.Order;
        }
    }

    // what the services send

    // One camera as the skeleton service's /views gives it
    [Serializable]
    public sealed class ViewPhone
    {
        public string name = "";
        public string source = "";
        public int picture;
        public float fps;
        public float delay_ms = -1;       // -1 not measured yet
        public bool placed;
        public float fit_cm = -1;
        public bool seen;
        public float[] uv = new float[0];
        public int[] vis = new int[0];

        public bool HasJoints => uv != null && uv.Length >= KJ.Count * 2;
        public bool Visible(int joint) => vis != null && joint < vis.Length && vis[joint] != 0;
    }

    [Serializable]
    public sealed class ViewBody
    {
        public string name = "";
        public float[] p = new float[0];
        public int[] q = new int[0];       // 2 seen, 1 estimated
        public int[] src = new int[0];

        public bool Complete => p != null && p.Length >= KJ.Count * 3 && q != null && q.Length >= KJ.Count;
        public Vector3 Joint(int k) => new Vector3(p[3 * k], p[3 * k + 1], p[3 * k + 2]);
        public int Source(int k) => src != null && k < src.Length ? src[k] : (name == "kinect" ? 1 : 0);
    }

    // The skeleton service's headset placement
    [Serializable]
    public sealed class VrPlacement
    {
        public string by = "";
        public string saved = "";
        public float quality_cm = -1f;
        public float check_cm = -1f;
        public string wand_hands = "";
        public bool hands_decided;
        public bool offsets_found;
        public bool stale;
        public string flag = "";
        public int bases_saved;
        public string bases_state = "";
        public string base_moved = "";
        public float base_moved_cm = -1f, base_turned_deg = -1f;
        public float room_shift_cm = -1f;
        public string bases_text = "";
        public string refine_text = "";
        public string offsets_note = "";

        public bool BaseMoved => bases_state == "moved";

        // The service's own account in one line, without the room's link
        public string Line()
        {
            if (string.IsNullOrEmpty(by)) return "";
            string how = by == "board" ? "from the board" : by == "look" ? "by looking" : "from the body";
            string line = $"Placed {how}" + (string.IsNullOrEmpty(saved) ? "" : $" ({saved})");
            if (check_cm >= 0f) line += $", body check {check_cm.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} cm";
            line += ".";
            if (stale) line += " The Kinect moved since: " + LowerFirst(SensorStatus.StaleFix);
            if (!string.IsNullOrEmpty(flag)) line += " " + UiCopy.Clean(flag);
            return line;
        }

        static string LowerFirst(string s) => string.IsNullOrEmpty(s) ? "" : char.ToLowerInvariant(s[0]) + s.Substring(1);
    }

    // The skeleton service's /views
    [Serializable]
    public sealed class ViewsMessage
    {
        public double t;
        public string status = "";
        public string vr = "";
        public string room = "";
        public string follow = "";                     // whom the service follows
        public VrPlacement vr_placement = new VrPlacement();   // the headset placement's state
        // Who is in the room
        public int people_total = -1;
        public bool nobody;
        public string people_text = "";

        // Whom the service follows, for the Calibration page
        public static string FollowLine(string follow) =>
            follow == "wearer" ? "Following the person wearing the headset." : follow == "stand spot" ? "Following the person on the STAND spot." : "";
        public string[] devices = new string[0];
        public float[] floor = new float[0];
        public ViewPhone[] phones = new ViewPhone[0];
        public ViewBody[] bodies = new ViewBody[0];

        public static ViewsMessage Parse(string json)
        {
            try { return JsonUtility.FromJson<ViewsMessage>(json); }
            catch (Exception) { return null; }
        }

        public Vector4 Floor => floor != null && floor.Length >= 4 ? new Vector4(floor[0], floor[1], floor[2], floor[3]) : Vector4.zero;

        public ViewBody Body(string name)
        {
            if (bodies != null)
                foreach (var b in bodies)
                    if (b != null && b.name == name && b.Complete) return b;
            return null;
        }

        // The camera the skeleton service reads as picture number index of the camera service
        public ViewPhone PhoneFor(int index, string source)
        {
            if (phones == null) return null;
            foreach (var p in phones) if (p != null && p.picture > 0 && p.picture == index) return p;
            foreach (var p in phones) if (p != null && !string.IsNullOrEmpty(source) && p.source == source) return p;
            return null;
        }
    }

    // One camera of the camera service's /state
    [Serializable]
    public sealed class CameraEntry
    {
        public string name = "";
        public string source = "";
        public string device = "";
        public string state = "";
        public float fps;
        public int rotation;
        // A phone that stopped answering
        public string stopped_at = "", fix = "";
        // A phone the camera service has let go
        public bool stale;
        public float gone_s = -1f;
        // The phone's own name when the service shows it under another
        public string given = "";

        public string Label => string.IsNullOrEmpty(device) || device == source ? name : device;
        public bool IsKinect => source != null && source.StartsWith("kinect:");
    }

    [Serializable]
    public sealed class CameraServiceState
    {
        public string phone_url = "";
        public bool kinect;
        public CameraEntry[] cams = new CameraEntry[0];
        public bool wanted;
        public float wanted_left_s = -1;

        public static CameraServiceState Parse(string json)
        {
            try { return JsonUtility.FromJson<CameraServiceState>(json); }
            catch (Exception) { return null; }
        }

        public bool HasLease => wanted_left_s >= 0f;
    }

    // The board tool's last line
    [Serializable]
    public sealed class BoardCamera
    {
        public string name = "";
        public string source = "";
        public bool found;
        public float focal = -1;
        public float height_m = -1;
        public float sensor_differs_deg = -1;
        public float turned_deg = -1;
        public float moved_cm = -1;
        public bool place_again;       // the board tool's judgement

        public bool Seen => found || focal > 0f;
    }

    [Serializable]
    public sealed class BoardResult
    {
        public bool saved;
        public string file = "";
        public string message = "";
        public BoardCamera[] cameras = new BoardCamera[0];
        // When the trainer read the result line
        [NonSerialized] public DateTime ReadAt = DateTime.Now;

        static readonly Regex Null = new Regex(@":\s*null\b");

        public const double PlaceAgainFreshSeconds = 240.0;

        public static bool IsKinect(BoardCamera c) => c != null && (c.source ?? "").StartsWith("kinect:", StringComparison.Ordinal);

        public bool KinectFound
        {
            get
            {
                if (cameras == null) return false;
                foreach (var c in cameras) if (c != null && c.found && IsKinect(c)) return true;
                return false;
            }
        }

        public List<string> PhonesToPlaceAgain()
        {
            var list = new List<string>();
            if (!saved || !KinectFound || cameras == null) return list;
            foreach (var c in cameras) if (c != null && c.found && c.place_again && !IsKinect(c)) list.Add(c.name);
            return list;
        }

        public List<string> MovedButKept()
        {
            var list = new List<string>();
            if (KinectFound || cameras == null) return list;
            foreach (var c in cameras) if (c != null && c.found && c.place_again && !IsKinect(c)) list.Add(c.name);
            return list;
        }

        public static bool MayPlacePhoneAgain(BoardResult r, string phone, DateTime now)
        {
            if (r == null || !r.saved || !r.KinectFound || string.IsNullOrEmpty(phone) || r.cameras == null) return false;
            if ((now - r.ReadAt).TotalSeconds > PlaceAgainFreshSeconds) return false;
            foreach (var c in r.cameras)
                if (c != null && !IsKinect(c) && c.found && string.Equals((c.name ?? "").Trim(), phone.Trim(), StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        // The result's line for the tablet
        public string Line()
        {
            string done = string.IsNullOrEmpty(message) ? "Board read." : message;
            if (!saved) return done;
            var placing = PhonesToPlaceAgain();
            var kept = MovedButKept();
            if (kept.Count > 0)
                return done + " " + string.Join(" and ", kept) + (kept.Count == 1 ? " keeps its placement" : " keep their placements")
                    + ": the Kinect must read the board in the same reading to place " + (kept.Count == 1 ? "it" : "them")
                    + " again. Put all of the board in the Kinect's view and read it again.";
            if (placing.Count > 0) return done + " The skeleton service places " + string.Join(", ", placing) + " from the board.";
            return done + (KinectFound ? " No camera moved." : "");
        }

        public static bool TryParseLine(string line, out BoardResult result)
        {
            result = null;
            if (string.IsNullOrEmpty(line)) return false;
            int at = line.IndexOf("RESULT", StringComparison.Ordinal);
            if (at < 0) return false;
            int brace = line.IndexOf('{', at);
            if (brace < 0) return false;
            try
            {
                result = JsonUtility.FromJson<BoardResult>(Null.Replace(line.Substring(brace), ":-1"));
            }
            catch (Exception) { result = null; }
            if (result != null && result.cameras == null) result.cameras = new BoardCamera[0];
            if (result != null) result.ReadAt = DateTime.Now;
            return result != null;
        }
    }
}
