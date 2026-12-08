using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System.Runtime.InteropServices;
#endif

namespace XRE.GroupProject
{
    // The computer's sound devices as Windows lists them
    public static class SoundDevices
    {
        // Every active output or microphone, by name
        public static List<string> Names(bool capture)
        {
            var list = new List<string>();
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try
            {
                var e = CoreAudio.Enumerator();
                if (e.EnumAudioEndpoints(capture ? 1 : 0, CoreAudio.Active, out var c) != 0 || c == null) return list;
                c.GetCount(out int n);
                for (int i = 0; i < n; i++)
                    if (c.Item(i, out var d) == 0 && d != null) list.Add(CoreAudio.Name(d));
            }
            catch (Exception) { }
#endif
            return list;
        }

        // Windows' default output or microphone
        public static string DefaultName(bool capture)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try
            {
                var e = CoreAudio.Enumerator();
                if (e.GetDefaultAudioEndpoint(capture ? 1 : 0, 0, out var d) == 0 && d != null) return CoreAudio.Name(d);
            }
            catch (Exception) { }
#endif
            return "";
        }

        // The Quest's own devices over Link
        public const string QuestDevice = "Oculus Virtual Audio Device";

        public static bool IsHeadset(string name) => (name ?? "").IndexOf(QuestDevice, StringComparison.OrdinalIgnoreCase) >= 0;

        // Sound the graphics card sends down a display cable
        public static bool OnGraphicsCard(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            return n.Contains("nvidia") || n.Contains("high definition audio") || n.Contains("display audio") || n.Contains("amd hdmi");
        }

        // The headset's headphones among the outputs
        public static string HeadsetOutput(IList<string> outputs)
        {
            if (outputs == null) return null;
            foreach (var n in outputs)
                if (IsHeadset(n) && !OnGraphicsCard(n)) return n;
            return null;
        }

        // The headset's microphone among the microphones
        public static string HeadsetMicrophone(IList<string> microphones)
        {
            if (microphones == null) return null;
            foreach (var n in microphones)
                if (IsHeadset(n)) return n;
            return null;
        }

        // Unity's name for a Windows microphone
        public static string UnityMicrophone(IList<string> unityNames, string windowsName)
        {
            if (unityNames == null || string.IsNullOrEmpty(windowsName)) return null;
            foreach (var u in unityNames) if (string.Equals(u, windowsName, StringComparison.OrdinalIgnoreCase)) return u;
            foreach (var u in unityNames)
                if (!string.IsNullOrEmpty(u) && (u.IndexOf(windowsName, StringComparison.OrdinalIgnoreCase) >= 0 || windowsName.IndexOf(u, StringComparison.OrdinalIgnoreCase) >= 0))
                    return u;
            return null;
        }

        // The short name people know a device by
        public static string Short(string name)
        {
            name = name ?? "";
            int a = name.IndexOf('('), b = name.LastIndexOf(')');
            return a >= 0 && b > a + 1 ? name.Substring(a + 1, b - a - 1).Trim() : name.Trim();
        }

        public static float ToneOn(string output, float freq, float seconds)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try { return CoreAudio.LoopbackTone(output, freq, seconds); }
            catch (Exception) { return -1f; }
#else
            return -1f;
#endif
        }
    }

    // Plays sound on one output, whatever Windows' default is
    public sealed class SoundOut : IDisposable
    {
        public const float MaxQueueSeconds = 0.12f, KeepQueueSeconds = 0.05f, BufferSeconds = 0.1f;

        public string Name { get; private set; } = "";
        public int Rate { get; private set; }
        public int Channels { get; private set; }
        public bool Running => thread != null && thread.IsAlive && !failed;
        public string Problem { get; private set; } = "";

        readonly float[] ring;
        int readAt, count;
        readonly object gate = new object();
        Thread thread;
        volatile bool stop, failed;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        CoreAudio.IAudioClient client;
        CoreAudio.IAudioRenderClient render;
        int bufferFrames;
#endif

        SoundOut(int rate, int channels)
        {
            Rate = rate;
            Channels = channels;
            ring = new float[rate * channels];
        }

        // Opens the output named for sound at rate Hz in channels
        public static SoundOut Open(string name, int rate, int channels, out string why)
        {
            why = "";
            if (string.IsNullOrEmpty(name) || rate <= 0 || channels <= 0)
            {
                why = "no output";
                return null;
            }
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            var o = new SoundOut(rate, channels) { Name = name };
            try
            {
                if (!o.Start(out why)) return null;
                return o;
            }
            catch (Exception e)
            {
                why = e.Message;
                o.Dispose();
                return null;
            }
#else
            why = "not on Windows";
            return null;
#endif
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        bool Start(out string why)
        {
            why = "";
            var device = CoreAudio.Find(0, Name);
            if (device == null)
            {
                why = "not found";
                return false;
            }
            client = CoreAudio.Activate<CoreAudio.IAudioClient>(device);
            IntPtr format = CoreAudio.FloatFormat(Rate, Channels);
            try
            {
                int hr = client.Initialize(0, CoreAudio.AutoConvert | CoreAudio.SrcQuality, (long)(BufferSeconds * 1e7), 0, format, IntPtr.Zero);
                if (hr != 0)
                {
                    why = "the output did not take the sound's format (" + hr.ToString("X8") + ")";
                    return false;
                }
            }
            finally { Marshal.FreeHGlobal(format); }
            client.GetBufferSize(out bufferFrames);
            var iid = typeof(CoreAudio.IAudioRenderClient).GUID;
            if (client.GetService(ref iid, out object svc) != 0 || !(svc is CoreAudio.IAudioRenderClient r))
            {
                why = "no render service";
                return false;
            }
            render = r;
            if (client.Start() != 0)
            {
                why = "the output did not start";
                return false;
            }
            thread = new Thread(Pump) { IsBackground = true, Name = "Headset sound" };
            thread.Start();
            return true;
        }

        void Pump()
        {
            var chunk = new float[bufferFrames * Channels];
            while (!stop)
            {
                Thread.Sleep(5);
                try
                {
                    if (client.GetCurrentPadding(out int padding) != 0) { failed = true; Problem = "the output stopped"; return; }
                    int free = bufferFrames - padding, frames;
                    lock (gate)
                    {
                        frames = Math.Min(free, count / Channels);
                        for (int i = 0; i < frames * Channels; i++)
                        {
                            chunk[i] = ring[readAt];
                            readAt = (readAt + 1) % ring.Length;
                        }
                        count -= frames * Channels;
                    }
                    if (frames <= 0) continue;
                    if (render.GetBuffer(frames, out IntPtr data) != 0) continue;
                    Marshal.Copy(chunk, 0, data, frames * Channels);
                    render.ReleaseBuffer(frames, 0);
                }
                catch (Exception e)
                {
                    failed = true;
                    Problem = e.Message;
                    return;
                }
            }
        }
#endif

        // From the audio thread
        public void Write(float[] data, int channels)
        {
            if (data == null || channels <= 0) return;
            int frames = data.Length / channels;
            int max = (int)(MaxQueueSeconds * Rate) * Channels, keep = (int)(KeepQueueSeconds * Rate) * Channels;
            lock (gate)
            {
                if (count + frames * Channels > max)
                {
                    int drop = Math.Min(count, count + frames * Channels - keep);
                    drop -= drop % Channels;
                    readAt = (readAt + drop) % ring.Length;
                    count -= drop;
                }
                int writeAt = (readAt + count) % ring.Length;
                for (int f = 0; f < frames; f++)
                    for (int k = 0; k < Channels; k++)
                    {
                        ring[writeAt] = data[f * channels + (k < channels ? k : k % channels)];
                        writeAt = (writeAt + 1) % ring.Length;
                    }
                count = Math.Min(ring.Length, count + frames * Channels);
            }
        }

        public float Queued
        {
            get { lock (gate) return count / (float)(Channels * Rate); }
        }

        public void Dispose()
        {
            stop = true;
            try { thread?.Join(200); }
            catch (Exception) { }
            thread = null;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try { client?.Stop(); }
            catch (Exception) { }
            if (render != null) { try { Marshal.ReleaseComObject(render); } catch (Exception) { } }
            if (client != null) { try { Marshal.ReleaseComObject(client); } catch (Exception) { } }
            render = null;
            client = null;
#endif
        }
    }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    // Windows' Core Audio as far as the trainer needs it
    static class CoreAudio
    {
        public const int Active = 1, AutoConvert = unchecked((int)0x80000000), SrcQuality = 0x08000000, Loopback = 0x00020000;

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        class MMDeviceEnumeratorCo { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
        }

        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IMMDeviceCollection
        {
            [PreserveSig] int GetCount(out int count);
            [PreserveSig] int Item(int index, out IMMDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object found);
            [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore store);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
            [PreserveSig] int GetState(out int state);
        }

        [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IPropertyStore
        {
            [PreserveSig] int GetCount(out int count);
            [PreserveSig] int GetAt(int index, out PropertyKey key);
            [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct PropertyKey
        {
            public Guid Format;
            public int Id;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct PropVariant
        {
            [FieldOffset(0)] public short Type;
            [FieldOffset(8)] public IntPtr Pointer;
        }

        [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IAudioClient
        {
            [PreserveSig] int Initialize(int shareMode, int flags, long bufferDuration, long periodicity, IntPtr format, IntPtr session);
            [PreserveSig] int GetBufferSize(out int frames);
            [PreserveSig] int GetStreamLatency(out long latency);
            [PreserveSig] int GetCurrentPadding(out int padding);
            [PreserveSig] int IsFormatSupported(int shareMode, IntPtr format, out IntPtr closest);
            [PreserveSig] int GetMixFormat(out IntPtr format);
            [PreserveSig] int GetDevicePeriod(out long defaultPeriod, out long minimumPeriod);
            [PreserveSig] int Start();
            [PreserveSig] int Stop();
            [PreserveSig] int Reset();
            [PreserveSig] int SetEventHandle(IntPtr handle);
            [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object service);
        }

        [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IAudioRenderClient
        {
            [PreserveSig] int GetBuffer(int frames, out IntPtr data);
            [PreserveSig] int ReleaseBuffer(int frames, int flags);
        }

        [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IAudioCaptureClient
        {
            [PreserveSig] int GetBuffer(out IntPtr data, out int frames, out int flags, out long devicePosition, out long counterPosition);
            [PreserveSig] int ReleaseBuffer(int frames);
            [PreserveSig] int GetNextPacketSize(out int frames);
        }

        public static IMMDeviceEnumerator Enumerator() => (IMMDeviceEnumerator)new MMDeviceEnumeratorCo();

        static readonly Guid NameFormat = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0");

        public static string Name(IMMDevice d)
        {
            if (d.OpenPropertyStore(0, out var store) != 0 || store == null) return "";
            var key = new PropertyKey { Format = NameFormat, Id = 14 };
            if (store.GetValue(ref key, out var v) != 0) return "";
            return v.Type == 31 && v.Pointer != IntPtr.Zero ? Marshal.PtrToStringUni(v.Pointer) : "";
        }

        // The active device of that flow with that whole name
        public static IMMDevice Find(int flow, string name)
        {
            var e = Enumerator();
            if (e.EnumAudioEndpoints(flow, Active, out var c) != 0 || c == null) return null;
            c.GetCount(out int n);
            for (int i = 0; i < n; i++)
                if (c.Item(i, out var d) == 0 && d != null && string.Equals(Name(d), name, StringComparison.OrdinalIgnoreCase)) return d;
            return null;
        }

        public static T Activate<T>(IMMDevice d) where T : class
        {
            var iid = typeof(T).GUID;
            int hr = d.Activate(ref iid, 23, IntPtr.Zero, out object o);
            if (hr != 0) throw new InvalidOperationException("the device did not open (" + hr.ToString("X8") + ")");
            return (T)o;
        }

        // 32-bit float samples, freed by the caller
        public static IntPtr FloatFormat(int rate, int channels)
        {
            IntPtr p = Marshal.AllocHGlobal(18);
            Marshal.WriteInt16(p, 0, 3);
            Marshal.WriteInt16(p, 2, (short)channels);
            Marshal.WriteInt32(p, 4, rate);
            Marshal.WriteInt32(p, 8, rate * channels * 4);
            Marshal.WriteInt16(p, 12, (short)(channels * 4));
            Marshal.WriteInt16(p, 14, 32);
            Marshal.WriteInt16(p, 16, 0);
            return p;
        }

        public static float LoopbackTone(string output, float freq, float seconds)
        {
            var device = Find(0, output);
            if (device == null) return -1f;
            var client = Activate<IAudioClient>(device);
            try
            {
                client.GetMixFormat(out IntPtr mix);
                int channels = Marshal.ReadInt16(mix, 2), rate = Marshal.ReadInt32(mix, 4), bits = Marshal.ReadInt16(mix, 14);
                if (bits != 32) return -1f;
                if (client.Initialize(0, Loopback, (long)(0.2 * 1e7), 0, mix, IntPtr.Zero) != 0) return -1f;
                var iid = typeof(IAudioCaptureClient).GUID;
                if (client.GetService(ref iid, out object svc) != 0 || !(svc is IAudioCaptureClient capture)) return -1f;
                var samples = new List<float>();
                client.Start();
                var until = DateTime.UtcNow.AddSeconds(seconds);
                var buf = new float[0];
                while (DateTime.UtcNow < until)
                {
                    Thread.Sleep(10);
                    capture.GetNextPacketSize(out int next);
                    while (next > 0)
                    {
                        if (capture.GetBuffer(out IntPtr data, out int frames, out int flags, out _, out _) != 0) break;
                        if (buf.Length < frames * channels) buf = new float[frames * channels];
                        if ((flags & 2) != 0) Array.Clear(buf, 0, frames * channels);
                        else Marshal.Copy(data, buf, 0, frames * channels);
                        for (int f = 0; f < frames; f++) samples.Add(buf[f * channels]);
                        capture.ReleaseBuffer(frames);
                        capture.GetNextPacketSize(out next);
                    }
                }
                client.Stop();
                Marshal.ReleaseComObject(capture);
                if (samples.Count < 64) return 0f;
                double w = 2.0 * Math.PI * freq / rate, cw = 2.0 * Math.Cos(w), s1 = 0, s2 = 0;
                foreach (float x in samples)
                {
                    double s0 = x + cw * s1 - s2;
                    s2 = s1;
                    s1 = s0;
                }
                double power = s1 * s1 + s2 * s2 - cw * s1 * s2;
                return (float)(2.0 * Math.Sqrt(Math.Max(0.0, power)) / samples.Count);
            }
            finally { Marshal.ReleaseComObject(client); }
        }
    }
#endif
}
