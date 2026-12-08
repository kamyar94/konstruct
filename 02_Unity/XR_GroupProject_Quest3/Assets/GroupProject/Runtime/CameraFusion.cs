using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace XRE.GroupProject
{
    // Link to the webcam pose service
    public sealed class CameraFusion : MonoBehaviour
    {
        public const int ListenPort = 9301, ServicePort = 9302;
        const double FreshSeconds = 0.2;
        const float TrackedSigma = 0.06f;

        [Serializable]
        sealed class Settings
        {
            public bool autostart = true;
            public string python = "";
            public string script = "03_Tools/PoseCams/pose_cams.py";
            public string models = "";
            public string[] sources = { "auto" };
            public int phone_port = 8443;
            public string cert_dir = "";
        }

        [Serializable]
        sealed class CameraState
        {
            public string name = "", source = "", device = "", state = "";
            public float progress, fps;
        }

        [Serializable]
        sealed class ServiceMessage
        {
            public double t;
            public string phone_url = "";
            public CameraState[] cams = new CameraState[0];
        }

        [Serializable]
        sealed class KinectMessage
        {
            public double t;
            public string id;
            public float[] j;
        }

        public static CameraFusion Instance { get; private set; }
        public static bool AllowServiceStart = true;

        readonly object gate = new object();
        readonly float[] fused = new float[KJ.Count * 4];   // x, y, z, sigma
        CameraState[] cameras = new CameraState[0];
        string phoneUrl = "";
        double fusedAt = double.NegativeInfinity, heardAt = double.NegativeInfinity;
        UdpClient listener, sender;
        Thread thread;
        volatile bool running;
        Process service;
        readonly KinectMessage outgoing = new KinectMessage { j = new float[KJ.Count * 4] };

        int ready, calibrating;
        float progress;
        public int CamerasReady { get { lock (gate) return ready; } }
        public int CamerasCalibrating { get { lock (gate) return calibrating; } }
        public float CalibrationProgress { get { lock (gate) return progress; } }
        public bool ServiceHeard => Now - heardAt < 2.0;
        public int JointsFused { get; private set; }

        public string[] CameraDevices
        {
            get
            {
                var list = new System.Collections.Generic.List<string>();
                lock (gate)
                {
                    if (Now - heardAt > 2.0) return list.ToArray();
                    foreach (var c in cameras)
                        if (c.state != "disconnected" && c.state != "not used" && c.state != "not found" && c.state != "no picture")
                        {
                            string d = string.IsNullOrEmpty(c.device) ? c.name : c.device;
                            if (!list.Contains(d)) list.Add(d);
                        }
                }
                return list.ToArray();
            }
        }

        public string PhoneAddress { get { lock (gate) return ServiceHeard ? phoneUrl : ""; } }

        public string Status
        {
            get
            {
                if (!ServiceHeard) return "";
                if (CamerasReady > 0) return CamerasReady == 1 ? "1 camera" : $"{CamerasReady} cameras";
                if (CamerasCalibrating > 0) return $"cameras {CalibrationProgress * 100f:0}%";
                return "no camera";
            }
        }

        static double Now => DateTime.UtcNow.Ticks / 1e7;

        void OnEnable()
        {
            Instance = this;
            try
            {
                listener = new UdpClient(new IPEndPoint(IPAddress.Loopback, ListenPort));
                sender = new UdpClient();
                running = true;
                thread = new Thread(Listen) { IsBackground = true, Name = "pose service" };
                thread.Start();
            }
            catch (SocketException e)
            {
                Debug.LogWarning("[XRE] Camera link not started: " + e.Message);
            }
            if (Application.isPlaying && AllowServiceStart && !Application.isBatchMode) StartService();
        }

        void OnDisable()
        {
            running = false;
            listener?.Close();
            sender?.Close();
            listener = sender = null;
            StopService();
            if (Instance == this) Instance = null;
        }

        static string Root => ProjectPaths.Root;

        void StartService()
        {
            string file = SettingsFile;
            if (!File.Exists(file)) return;
            Settings s = ReadSettings(file);
            if (s == null) { Debug.LogWarning("[XRE] pose_cams.json could not be read."); return; }
            if (!s.autostart || string.IsNullOrEmpty(s.python) || !File.Exists(s.python))
            {
                if (s.autostart) Debug.LogWarning("[XRE] Webcam pose service not started: Python not found at " + s.python);
                return;
            }
            if (ServiceRunning()) { Debug.Log("[XRE] Webcam pose service already running."); return; }
            string script = Path.IsPathRooted(s.script) ? s.script : Path.Combine(Root, s.script);
            var args = new StringBuilder($"\"{script}\" --sources");
            foreach (var src in s.sources) args.Append(' ').Append(src);
            if (!string.IsNullOrEmpty(s.models)) args.Append($" --models \"{s.models}\"");
            args.Append($" --phone-port {s.phone_port}");
            if (!string.IsNullOrEmpty(s.cert_dir)) args.Append($" --cert-dir \"{s.cert_dir}\"");
            string log = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "pose_cams.log"));
            try
            {
                var info = new ProcessStartInfo(s.python, args.ToString())
                {
                    CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
                    WorkingDirectory = Path.GetDirectoryName(script),
                };
                service = Process.Start(info);
                if (service == null) return;
                var writer = new StreamWriter(log, false) { AutoFlush = true };
                service.OutputDataReceived += (_, e) => { if (e.Data != null) lock (writer) writer.WriteLine(e.Data); };
                service.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (writer) writer.WriteLine(e.Data); };
                service.Exited += (_, __) => { lock (writer) writer.Dispose(); };
                service.EnableRaisingEvents = true;
                service.BeginOutputReadLine();
                service.BeginErrorReadLine();
                Debug.Log("[XRE] Webcam pose service started (log in Logs/pose_cams.log).");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] Webcam pose service not started: " + e.Message);
                service = null;
            }
        }

        static Settings ReadSettings(string file)
        {
            try { return JsonUtility.FromJson<Settings>(File.ReadAllText(file)); }
            catch (Exception) { return null; }
        }

        public static string SettingsFile => Path.Combine(Root, "05_Data", "Settings", "pose_cams.json");

        // The Python the settings file names, or an empty string when the file cannot be read
        public static string SettingsPython(string file) => ReadSettings(file)?.python ?? "";

        // The service owns its port while it runs
        static bool ServiceRunning()
        {
            try
            {
                using (new UdpClient(new IPEndPoint(IPAddress.Loopback, ServicePort))) return false;
            }
            catch (SocketException)
            {
                return true;
            }
        }

        void StopService()
        {
            if (service == null) return;
            try { if (!service.HasExited) service.Kill(); }
            catch (Exception) { }
            service.Dispose();
            service = null;
        }

        void Listen()
        {
            var from = new IPEndPoint(IPAddress.Any, 0);
            while (running)
            {
                byte[] data;
                try { data = listener.Receive(ref from); }
                catch (Exception) { if (!running) return; continue; }
                Parse(Encoding.UTF8.GetString(data));
            }
        }

        // One message from the service
        public void Receive(string json) => Parse(json);

        void Parse(string json)
        {
            ServiceMessage msg;
            try { msg = JsonUtility.FromJson<ServiceMessage>(json); }
            catch (Exception) { return; }
            var values = new float[KJ.Count * 4];
            int count = ParseJoints(json, values);
            lock (gate)
            {
                heardAt = Now;
                cameras = msg?.cams ?? new CameraState[0];
                phoneUrl = msg?.phone_url ?? "";
                ready = calibrating = 0;
                progress = 0f;
                foreach (var c in cameras)
                {
                    if (c.state == "ready") ready++;
                    else if (c.state == "calibrating") { calibrating++; progress = Mathf.Max(progress, c.progress); }
                }
                if (count > 0)
                {
                    Array.Copy(values, fused, values.Length);
                    fusedAt = Now;
                }
            }
        }

        // The joints come as "j"
        public static int ParseJoints(string json, float[] into)
        {
            int count = 0;
            int at = json.IndexOf("\"j\"", StringComparison.Ordinal);
            if (at < 0) return 0;
            int start = json.IndexOf('[', at), end = json.LastIndexOf(']');
            if (start < 0 || end <= start) return 0;
            foreach (var row in json.Substring(start + 1, end - start - 1).Split(new[] { "]" }, StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = row.Trim(' ', ',', '[').Split(',');
                if (parts.Length < 5 || !int.TryParse(parts[0].Trim(), out int k) || k < 0 || k >= KJ.Count) continue;
                if (!TryFloat(parts[1], out float x) || !TryFloat(parts[2], out float y) || !TryFloat(parts[3], out float z) || !TryFloat(parts[4], out float sigma)) continue;
                into[k * 4] = x;
                into[k * 4 + 1] = y;
                into[k * 4 + 2] = z;
                into[k * 4 + 3] = Mathf.Max(sigma, 1e-4f);
                count++;
            }
            return count;
        }

        static bool TryFloat(string s, out float v) =>
            float.TryParse(s.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v);

        public void Exchange(BodySample sample)
        {
            if (sender == null || !sample.HasBody) return;
            for (int k = 0; k < KJ.Count; k++)
            {
                outgoing.j[k * 4] = sample.Positions[k].x;
                outgoing.j[k * 4 + 1] = sample.Positions[k].y;
                outgoing.j[k * 4 + 2] = sample.Positions[k].z;
                outgoing.j[k * 4 + 3] = sample.States[k];
            }
            outgoing.t = Now;
            outgoing.id = sample.BodyId.ToString();
            try
            {
                byte[] data = Encoding.UTF8.GetBytes(JsonUtility.ToJson(outgoing));
                sender.Send(data, data.Length, new IPEndPoint(IPAddress.Loopback, ServicePort));
            }
            catch (Exception) { }
            JointsFused = Merge(sample);
        }

        int Merge(BodySample sample)
        {
            lock (gate)
            {
                if (Now - fusedAt > FreshSeconds) return 0;
                return Apply(fused, sample);
            }
        }

        // Puts joints given as x, y, z, sigma per Kinect joint into a body
        public static int Apply(float[] joints, BodySample sample)
        {
            int n = 0;
            for (int k = 0; k < KJ.Count; k++)
            {
                float sigma = joints[k * 4 + 3];
                if (sigma <= 0f) continue;
                sample.Positions[k] = new Vector3(joints[k * 4], joints[k * 4 + 1], joints[k * 4 + 2]);
                sample.States[k] = sigma <= TrackedSigma ? 2 : Mathf.Max(sample.States[k], 1);
                n++;
            }
            return n;
        }
    }
}
