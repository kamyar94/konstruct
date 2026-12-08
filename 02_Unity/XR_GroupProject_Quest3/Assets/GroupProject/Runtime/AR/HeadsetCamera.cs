using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;
using UnityEngine.Rendering;

namespace XRE.GroupProject
{
    // Reads the headset's front cameras through SteamVR's OpenVR tracked-camera interface
    public sealed class HeadsetCamera : IHeadsetCamera
    {
        public enum State { Off, Starting, Running, NoSteamVR, NoCamera, Failed }

        const int Background = 3, Standing = 1, Hmd = 0, Undistorted = 1;

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr LoadLibraryW(string path);

        [DllImport("kernel32", CharSet = CharSet.Ansi, BestFitMapping = false)]
        static extern IntPtr GetProcAddress(IntPtr module, string name);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate uint InitFn(ref int error, int type, IntPtr startupInfo);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr InterfaceFn([MarshalAs(UnmanagedType.LPStr)] string version, ref int error);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void ShutdownFn();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int HasCameraFn(uint device, [MarshalAs(UnmanagedType.I1)] ref bool has);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FrameSizeFn(uint device, int type, ref uint width, ref uint height, ref uint bytes);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int IntrinsicsFn(uint device, uint camera, int type, ref Vector2 focal, ref Vector2 centre);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int AcquireFn(uint device, ref ulong handle);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int ReleaseFn(ulong handle);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FrameFn(ulong handle, int type, IntPtr buffer, uint size, ref FrameHeader header, uint headerSize);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int TextureD3D11Fn(ulong handle, int type, IntPtr deviceOrResource, ref IntPtr shaderResourceView, ref FrameHeader header, uint headerSize);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void SpaceFn(int universe);

        [StructLayout(LayoutKind.Sequential)]
        public struct DevicePose
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 12)] public float[] m;
            public Vector3 velocity, angularVelocity;
            public int result;
            [MarshalAs(UnmanagedType.I1)] public bool valid;
            [MarshalAs(UnmanagedType.I1)] public bool connected;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 8)]
        public struct FrameHeader
        {
            public int type;
            public uint width, height, bytesPerPixel, sequence;
            public DevicePose pose;
            public ulong exposure;
        }

        public State Status { get; private set; } = State.Off;
        public string Message { get; private set; } = "";
        public int Width { get; private set; }
        public int Height { get; private set; }
        public Vector2[] Focal { get; } = new Vector2[2];
        public Vector2[] Centre { get; } = new Vector2[2];
        public int Cameras { get; private set; }
        public Texture Texture { get; private set; }
        public uint Sequence { get; private set; }
        public bool OnGraphicsCard { get; private set; }
        public int LastError { get; private set; }
        public Pose CapturePose { get; private set; } = Pose.identity;
        public bool CapturePoseValid { get; private set; }
        public float FramesPerSecond { get; private set; }
        public float PictureAgeMs => -1f;

        Thread thread;
        volatile bool running;
        readonly object gate = new object();
        byte[] latest, spare;
        FrameHeader latestHeader;
        bool fresh;
        TextureD3D11Fn textureD3D11;
        volatile bool gpuReady;
        ulong handle;
        Texture2D deviceTexture, cpuTexture;
        int counted;
        float countSince;

        public static string RuntimeFolder()
        {
            try
            {
                string vrpath = Path.Combine(Environment.GetEnvironmentVariable("LOCALAPPDATA") ?? "", "openvr", "openvrpaths.vrpath");
                if (File.Exists(vrpath) && MiniJson.Parse(File.ReadAllText(vrpath)) is System.Collections.Generic.Dictionary<string, object> d
                    && d.TryGetValue("runtime", out var r) && r is System.Collections.Generic.List<object> list && list.Count > 0)
                    return list[0] as string;
            }
            catch (Exception) { }
            return @"D:\Program Files (x86)\Steam\steamapps\common\SteamVR";
        }

        public void Start()
        {
            if (running) return;
            running = true;
            Status = State.Starting;
            OnGraphicsCard = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11;
            string dll = Path.Combine(RuntimeFolder() ?? "", "bin", "win64", "openvr_api.dll");
            bool gpu = OnGraphicsCard;
            thread = new Thread(() => Run(dll, gpu)) { IsBackground = true, Name = "Headset cameras" };
            thread.Start();
        }

        public void Dispose()
        {
            gpuReady = false;
            running = false;
            thread?.Join(500);
            thread = null;
            if (cpuTexture != null) UnityEngine.Object.Destroy(cpuTexture);
            if (Texture != null && Texture != cpuTexture) UnityEngine.Object.Destroy(Texture);
            if (deviceTexture != null) UnityEngine.Object.Destroy(deviceTexture);
            Texture = cpuTexture = deviceTexture = null;
        }

        static T Fn<T>(IntPtr table, int slot) where T : Delegate =>
            Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(table, slot * IntPtr.Size));

        void Fail(State s, string message)
        {
            Status = s;
            Message = message;
        }

        void Run(string dll, bool gpu)
        {
            ShutdownFn shutdown = null;
            ReleaseFn release = null;
            ulong acquired = 0;
            try
            {
                if (!File.Exists(dll)) { Fail(State.NoSteamVR, "SteamVR is not installed here."); return; }
                IntPtr lib = LoadLibraryW(dll);
                if (lib == IntPtr.Zero) { Fail(State.Failed, "SteamVR's library could not be loaded."); return; }
                var init = Marshal.GetDelegateForFunctionPointer<InitFn>(GetProcAddress(lib, "VR_InitInternal2"));
                var get = Marshal.GetDelegateForFunctionPointer<InterfaceFn>(GetProcAddress(lib, "VR_GetGenericInterface"));
                shutdown = Marshal.GetDelegateForFunctionPointer<ShutdownFn>(GetProcAddress(lib, "VR_ShutdownInternal"));
                int err = 0;
                init(ref err, Background, IntPtr.Zero);
                if (err != 0)
                {
                    shutdown = null;
                    Fail(State.NoSteamVR, err == 121 ? "SteamVR is not running." : $"SteamVR could not be joined (error {err}).");
                    return;
                }
                IntPtr table = get("FnTable:IVRTrackedCamera_006", ref err);
                if (table == IntPtr.Zero) { Fail(State.NoCamera, "This SteamVR offers no camera interface."); return; }
                var hasCamera = Fn<HasCameraFn>(table, 1);
                var frameSize = Fn<FrameSizeFn>(table, 2);
                var intrinsics = Fn<IntrinsicsFn>(table, 3);
                var acquire = Fn<AcquireFn>(table, 5);
                release = Fn<ReleaseFn>(table, 6);
                var frame = Fn<FrameFn>(table, 7);
                var space = Fn<SpaceFn>(table, 12);
                bool has = false;
                if (hasCamera(Hmd, ref has) != 0 || !has)
                {
                    Fail(State.NoCamera, "SteamVR finds no camera on the headset. Turn on its camera in SteamVR's settings and restart SteamVR.");
                    return;
                }
                uint w = 0, h = 0, n = 0;
                if (frameSize(Hmd, Undistorted, ref w, ref h, ref n) != 0 || n == 0) { Fail(State.NoCamera, "The headset's camera gives no picture size."); return; }
                Width = (int)w;
                Height = (int)h;
                int cams = 0;
                for (uint c = 0; c < 2; c++)
                {
                    Vector2 f = default, ctr = default;
                    if (intrinsics(Hmd, c, Undistorted, ref f, ref ctr) == 0 && f.x > 0f)
                    {
                        Focal[c] = f;
                        Centre[c] = ctr;
                        cams++;
                    }
                }
                Cameras = cams;
                space(Standing);
                if (acquire(Hmd, ref acquired) != 0 || acquired == 0) { Fail(State.NoCamera, "The headset's camera stream could not be opened."); return; }
                handle = acquired;
                Status = State.Running;
                Message = "";
                if (gpu)
                {
                    textureD3D11 = Fn<TextureD3D11Fn>(table, 9);
                    gpuReady = true;
                    while (running) Thread.Sleep(50);
                    gpuReady = false;
                    Thread.Sleep(30);
                    return;
                }
                var buffer = Marshal.AllocHGlobal((int)n);
                try
                {
                    var header = NewHeader();
                    uint headerSize = (uint)Marshal.SizeOf<FrameHeader>();
                    uint last = uint.MaxValue;
                    while (running)
                    {
                        int e = frame(acquired, Undistorted, buffer, n, ref header, headerSize);
                        if (e == 0 && header.sequence != last)
                        {
                            last = header.sequence;
                            lock (gate)
                            {
                                if (spare == null || spare.Length != n) spare = new byte[n];
                                Marshal.Copy(buffer, spare, 0, (int)n);
                                (latest, spare) = (spare, latest);
                                latestHeader = header;
                                fresh = true;
                            }
                        }
                        else if (e != 0) LastError = e;
                        Thread.Sleep(4);
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
            catch (Exception e)
            {
                Fail(State.Failed, "The headset's cameras could not be read: " + e.Message);
            }
            finally
            {
                gpuReady = false;
                try { if (acquired != 0) release?.Invoke(acquired); } catch (Exception) { }
                try { shutdown?.Invoke(); } catch (Exception) { }
                if (Status == State.Running) Status = State.Off;
            }
        }

        static FrameHeader NewHeader() => new FrameHeader { pose = new DevicePose { m = new float[12] } };

        // On the main thread
        public bool Upload()
        {
            bool got = OnGraphicsCard ? PollGraphicsCard() : UploadCopy();
            if (got) counted++;
            float now = Time.unscaledTime;
            if (now - countSince >= 2f)
            {
                FramesPerSecond = counted / Mathf.Max(0.001f, now - countSince);
                counted = 0;
                countSince = now;
            }
            return got;
        }

        bool PollGraphicsCard()
        {
            if (!gpuReady || textureD3D11 == null) return false;
            if (deviceTexture == null) deviceTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Headset Cameras Device" };
            IntPtr view = IntPtr.Zero;
            var header = NewHeader();
            int e;
            try
            {
                e = textureD3D11(handle, Undistorted, deviceTexture.GetNativeTexturePtr(), ref view, ref header, (uint)Marshal.SizeOf<FrameHeader>());
            }
            catch (Exception ex)
            {
                Fail(State.Failed, "The headset's camera pictures could not be shown: " + ex.Message);
                gpuReady = false;
                return false;
            }
            if (e != 0 || view == IntPtr.Zero)
            {
                LastError = e;
                return false;
            }
            if (Texture != null && header.sequence == Sequence) return false;
            int w = (int)header.width, h = (int)header.height;
            if (w <= 0 || h <= 0) return false;
            if (Texture is Texture2D t && t.width == w && t.height == h) t.UpdateExternalTexture(view);
            else
            {
                Texture = Texture2D.CreateExternalTexture(w, h, TextureFormat.RGBA32, false, false, view);
                Texture.name = "Headset Cameras";
                Texture.wrapMode = TextureWrapMode.Clamp;
            }
            TakeHeader(header);
            return true;
        }

        bool UploadCopy()
        {
            byte[] data;
            FrameHeader header;
            lock (gate)
            {
                if (!fresh || latest == null) return false;
                fresh = false;
                data = latest;
                header = latestHeader;
                latest = null;
            }
            int w = (int)header.width, h = (int)header.height;
            if (w <= 0 || h <= 0 || data.Length < w * h * 4) return false;
            if (cpuTexture == null || cpuTexture.width != w || cpuTexture.height != h)
            {
                if (cpuTexture != null) UnityEngine.Object.Destroy(cpuTexture);
                cpuTexture = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Headset Cameras", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            }
            cpuTexture.LoadRawTextureData(data);
            cpuTexture.Apply(false, false);
            Texture = cpuTexture;
            lock (gate) if (spare == null) spare = data;
            TakeHeader(header);
            return true;
        }

        void TakeHeader(FrameHeader header)
        {
            Sequence = header.sequence;
            Width = (int)header.width;
            Height = (int)header.height;
            CapturePoseValid = header.pose.valid && header.pose.m != null && header.pose.m.Length == 12;
            if (CapturePoseValid) CapturePose = ToUnity(header.pose.m);
        }

        // An OpenVR 3 x 4 pose as a pose in Unity's tracking space
        public static Pose ToUnity(float[] m)
        {
            var position = new Vector3(m[3], m[7], -m[11]);
            var forward = new Vector3(-m[2], -m[6], m[10]);
            var up = new Vector3(m[1], m[5], -m[9]);
            if (forward.sqrMagnitude < 1e-6f || up.sqrMagnitude < 1e-6f) return new Pose(position, Quaternion.identity);
            return new Pose(position, Quaternion.LookRotation(forward, up));
        }
    }
}
