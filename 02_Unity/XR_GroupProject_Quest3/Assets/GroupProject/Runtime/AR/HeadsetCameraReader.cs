using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace XRE.GroupProject
{
    // The headset's cameras as the trainer shows them, from either reader
    public interface IHeadsetCamera : IDisposable
    {
        HeadsetCamera.State Status { get; }
        string Message { get; }
        int Width { get; }
        int Height { get; }
        Vector2[] Focal { get; }
        int Cameras { get; }
        Texture Texture { get; }
        Pose CapturePose { get; }
        bool CapturePoseValid { get; }
        float FramesPerSecond { get; }
        float PictureAgeMs { get; }
        void Start();
        bool Upload();
    }

    // The headset's cameras from the camera reader, a process of its own
    public sealed class HeadsetCameraReader : IHeadsetCamera
    {
        public const string MapName = "ITE_HeadsetCamera2";
        const int Header = 4096, SlotHead = 512, SlotStride = 192, Magic = 0x43455449, Version = 2, FormatI420 = 1;
        const uint FileMapRead = 4;

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr OpenFileMappingW(uint access, bool inherit, string name);

        [DllImport("kernel32", SetLastError = true)]
        static extern IntPtr MapViewOfFile(IntPtr map, uint access, uint offsetHigh, uint offsetLow, UIntPtr bytes);

        [DllImport("kernel32")]
        static extern bool UnmapViewOfFile(IntPtr view);

        [DllImport("kernel32")]
        static extern bool CloseHandle(IntPtr handle);

        readonly ArSettings settings;
        Process process;
        IntPtr map, view;
        float nextOpen, nextStart;
        long shown = -1;
        Texture2D texY, texU, texV;
        readonly float[] ages = new float[120];
        int ageCount, ageNext;
        float lastLog;
        readonly Stopwatch watch = new Stopwatch();
        float smoothLuma = -1f;
        int skippedInRow;

        public HeadsetCamera.State Status { get; private set; } = HeadsetCamera.State.Off;
        public string Message { get; private set; } = "";
        // The whole shared picture
        public int Width { get; private set; }
        public int Height { get; private set; }
        public Vector2[] Focal { get; } = new Vector2[2];
        // Each camera's centre, in pixels of its own half
        public Vector2[] Centre { get; } = new Vector2[2];
        // Each camera's place on the headset
        public Matrix4x4[] CameraToHead { get; } = { Matrix4x4.identity, Matrix4x4.identity };
        public bool CamerasFromSteamVR { get; private set; }
        public int Cameras { get; private set; }
        public Texture Texture => texY;
        public Texture2D PlaneY => texY;
        public Texture2D PlaneU => texU;
        public Texture2D PlaneV => texV;
        // The head's pose for the newest picture
        public Matrix4x4 HeadPose { get; private set; } = Matrix4x4.identity;
        public bool HeadAtExposure { get; private set; }
        public Pose CapturePose { get; private set; } = Pose.identity;
        public bool CapturePoseValid { get; private set; }
        public float FramesPerSecond { get; private set; }
        public float PictureAgeMs { get; private set; } = -1f;
        // The newest picture's mean brightness for each camera and mean colour
        public float Luma0 { get; private set; } = -1f;
        public float Luma1 { get; private set; } = -1f;
        public Vector2 MeanUV { get; private set; }
        public float SteamVRPoseLagMs { get; private set; } = float.NaN;
        public int SteamVRPoseLagSamples { get; private set; }
        public float UploadMs { get; private set; }
        public int SkippedFlashes { get; private set; }
        public long Uploaded { get; private set; }
        public float MedianAgeMs
        {
            get
            {
                if (ageCount == 0) return -1f;
                var a = new float[ageCount];
                Array.Copy(ages, a, ageCount);
                Array.Sort(a);
                return a[ageCount / 2];
            }
        }

        public HeadsetCameraReader(ArSettings settings) => this.settings = settings ?? new ArSettings();

        static double UnixNow => (DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds;

        public void Start()
        {
            Status = HeadsetCamera.State.Starting;
            Message = "Starting the camera reader.";
            if (!Open() || !WriterAlive()) StartReader();
        }

        // Starts the reader unless one runs already
        void StartReader()
        {
            if (Time.unscaledTime < nextStart) return;
            nextStart = Time.unscaledTime + 10f;
            if (process != null && !process.HasExited) return;
            string py = ObjectMarkerSettings.Resolve(settings.reader_python), script = ObjectMarkerSettings.Resolve(settings.reader_script);
            if (!File.Exists(py) || !File.Exists(script))
            {
                Status = HeadsetCamera.State.Failed;
                Message = "The camera reader is missing.";
                Debug.LogWarning($"[XRE] Camera reader not started: {py} or {script} is missing.");
                return;
            }
            try
            {
                int me = Process.GetCurrentProcess().Id;
                string half = settings.full_size ? "" : " --half";
                process = Process.Start(new ProcessStartInfo(py, $"\"{script}\" --parent {me}{half}")
                {
                    UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(script),
                });
                Debug.Log("[XRE] Camera reader started.");
            }
            catch (Exception e)
            {
                Status = HeadsetCamera.State.Failed;
                Message = "The camera reader could not be started.";
                Debug.LogWarning("[XRE] Camera reader not started: " + e.Message);
            }
        }

        bool Open()
        {
            if (view != IntPtr.Zero) return true;
            map = OpenFileMappingW(FileMapRead, false, MapName);
            if (map == IntPtr.Zero) return false;
            view = MapViewOfFile(map, FileMapRead, 0, 0, UIntPtr.Zero);
            if (view == IntPtr.Zero)
            {
                CloseHandle(map);
                map = IntPtr.Zero;
                return false;
            }
            return true;
        }

        void Close()
        {
            if (view != IntPtr.Zero) UnmapViewOfFile(view);
            if (map != IntPtr.Zero) CloseHandle(map);
            view = map = IntPtr.Zero;
        }

        bool WriterAlive() => view != IntPtr.Zero && Marshal.ReadInt32(view, 0) == Magic && UnixNow - ReadDouble(40) < 3.0;

        double ReadDouble(int offset) => BitConverter.Int64BitsToDouble(Marshal.ReadInt64(view, offset));
        float ReadFloat(int offset) => BitConverter.Int32BitsToSingle(Marshal.ReadInt32(view, offset));
        static float ReadFloat(IntPtr at, int offset) => BitConverter.Int32BitsToSingle(Marshal.ReadInt32(at, offset));

        // An OpenVR 3 x 4 matrix at a place in the memory, as a 4 x 4 matrix
        static Matrix4x4 Read34(IntPtr at, int offset)
        {
            var m = Matrix4x4.identity;
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 4; c++)
                    m[r, c] = ReadFloat(at, offset + 4 * (4 * r + c));
            return m;
        }

        public bool Upload()
        {
            if (view == IntPtr.Zero)
            {
                if (Time.unscaledTime >= nextOpen)
                {
                    nextOpen = Time.unscaledTime + 0.5f;
                    if (!Open()) StartReader();
                }
                if (view == IntPtr.Zero) return false;
            }
            if (Marshal.ReadInt32(view, 0) != Magic) return false;
            if (UnixNow - ReadDouble(40) > 3.0)
            {
                Status = HeadsetCamera.State.Failed;
                Message = "The camera reader stopped.";
                Close();
                StartReader();
                return false;
            }
            if (Marshal.ReadInt32(view, 4) != Version || Marshal.ReadInt32(view, 84) != FormatI420)
            {
                Status = HeadsetCamera.State.Failed;
                Message = "The camera reader is of another version.";
                return false;
            }
            int state = Marshal.ReadInt32(view, 12);
            Width = Marshal.ReadInt32(view, 16);
            Height = Marshal.ReadInt32(view, 20);
            int slots = Marshal.ReadInt32(view, 24), newest = Marshal.ReadInt32(view, 28);
            long published = Marshal.ReadInt64(view, 32);
            for (int c = 0; c < 2; c++)
            {
                Focal[c] = new Vector2(ReadFloat(48 + 8 * c), ReadFloat(52 + 8 * c));
                Centre[c] = new Vector2(ReadFloat(64 + 8 * c), ReadFloat(68 + 8 * c));
                CameraToHead[c] = Read34(view, 352 + 48 * c);
            }
            CamerasFromSteamVR = Marshal.ReadInt32(view, 344) != 0;
            Cameras = Focal[0].x > 0f ? 2 : 0;
            FramesPerSecond = ReadFloat(80);
            SteamVRPoseLagMs = ReadFloat(448);
            SteamVRPoseLagSamples = Marshal.ReadInt32(view, 452);
            var bytes = new byte[256];
            Marshal.Copy(view + 88, bytes, 0, 256);
            int len = Array.IndexOf(bytes, (byte)0);
            Message = Encoding.UTF8.GetString(bytes, 0, len < 0 ? 256 : len);
            Status = state switch
            {
                0 => HeadsetCamera.State.Starting,
                1 or 2 => HeadsetCamera.State.Running,
                3 => HeadsetCamera.State.NoSteamVR,
                4 => HeadsetCamera.State.NoCamera,
                6 => HeadsetCamera.State.Off,
                _ => HeadsetCamera.State.Failed,
            };
            if (published == shown || newest < 0 || newest >= slots || Width <= 0 || Height <= 0) return false;
            watch.Restart();
            IntPtr slot = view + SlotHead + SlotStride * newest;
            float luma0 = ReadFloat(slot, 132), luma1 = ReadFloat(slot, 136);
            float luma = 0.5f * (luma0 + luma1);
            if (settings.skip_flashes && smoothLuma > 0f && skippedInRow < 3 &&
                ((luma > 1.6f * smoothLuma && luma > 0.75f) || luma < 0.4f * smoothLuma))
            {
                shown = published;
                skippedInRow++;
                SkippedFlashes++;
                return false;
            }
            skippedInRow = 0;
            smoothLuma = smoothLuma < 0f ? luma : Mathf.Lerp(smoothLuma, luma, 0.1f);
            Luma0 = luma0;
            Luma1 = luma1;
            MeanUV = new Vector2(ReadFloat(slot, 140), ReadFloat(slot, 144));
            int planeY = Width * Height, planeC = planeY / 4, frame = planeY + 2 * planeC;
            int cw = Width / 2, ch = Height / 2;
            if (texY == null || texY.width != Width || texY.height != Height)
            {
                DestroyTextures();
                texY = new Texture2D(Width, Height, TextureFormat.R8, false, true) { name = "Headset Cameras Y", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                texU = new Texture2D(cw, ch, TextureFormat.R8, false, true) { name = "Headset Cameras U", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                texV = new Texture2D(cw, ch, TextureFormat.R8, false, true) { name = "Headset Cameras V", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            }
            IntPtr pic = view + Header + newest * frame;
            texY.LoadRawTextureData(pic, planeY);
            texU.LoadRawTextureData(pic + planeY, planeC);
            texV.LoadRawTextureData(pic + planeY + planeC, planeC);
            texY.Apply(false, false);
            texU.Apply(false, false);
            texV.Apply(false, false);
            shown = published;
            Uploaded++;
            long seq = Marshal.ReadInt64(slot, 0);
            double taken = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(slot, 8));
            float delay = ReadFloat(slot, 24);
            bool steamPoseValid = Marshal.ReadInt32(slot, 28) != 0;
            bool exposureValid = Marshal.ReadInt32(slot, 80) != 0;
            bool useExposure = exposureValid && settings.capture_pose != "steamvr";
            if (useExposure || steamPoseValid)
            {
                HeadPose = Read34(slot, useExposure ? 84 : 32);
                HeadAtExposure = useExposure;
                var m = new float[12];
                for (int i = 0; i < 12; i++) m[i] = HeadPose[i / 4, i % 4];
                CapturePose = HeadsetCamera.ToUnity(m);
            }
            CapturePoseValid = useExposure || steamPoseValid;
            PictureAgeMs = (float)((UnixNow - taken) * 1000.0) + Mathf.Max(0f, delay);
            ages[ageNext] = PictureAgeMs;
            ageNext = (ageNext + 1) % ages.Length;
            ageCount = Mathf.Min(ageCount + 1, ages.Length);
            UploadMs = (float)watch.Elapsed.TotalMilliseconds;
            if (Time.unscaledTime - lastLog > 30f)
            {
                lastLog = Time.unscaledTime;
                string lag = float.IsNaN(SteamVRPoseLagMs) ? "" : $"; SteamVR's own pose {SteamVRPoseLagMs:0} ms after the exposure ({SteamVRPoseLagSamples} turns)";
                Debug.Log($"[XRE] Headset cameras: {FramesPerSecond:0} pictures a second at {Width} x {Height / 2} each, {MedianAgeMs:0} ms old when taken up " +
                          $"(median of the last {ageCount}, " + (delay > 0f ? "from SteamVR's exposure" : "from when the reader took them") +
                          $"); upload {UploadMs:0.00} ms; head pose {(HeadAtExposure ? "at the exposure" : "SteamVR's")}{lag}; " +
                          $"camera places {(CamerasFromSteamVR ? "from SteamVR" : "as stored")}; {SkippedFlashes} flashes left out.");
            }
            return seq >= 0;
        }

        // A camera's place in OpenVR's standing space for the newest picture
        public Matrix4x4 CameraPose(int k) => HeadPose * CameraToHead[k];

        void DestroyTextures()
        {
            if (texY != null) UnityEngine.Object.Destroy(texY);
            if (texU != null) UnityEngine.Object.Destroy(texU);
            if (texV != null) UnityEngine.Object.Destroy(texV);
            texY = texU = texV = null;
        }

        // Stops the reader this started
        public void Dispose()
        {
            int writer = view != IntPtr.Zero && Marshal.ReadInt32(view, 0) == Magic ? Marshal.ReadInt32(view, 8) : 0;
            Close();
            if (process != null)
            {
                try
                {
                    if (writer > 0 && writer != process.Id) Process.GetProcessById(writer).Kill();
                }
                catch (Exception) { }
                try
                {
                    if (!process.HasExited) process.Kill();
                }
                catch (Exception) { }
            }
            process = null;
            DestroyTextures();
        }
    }
}
