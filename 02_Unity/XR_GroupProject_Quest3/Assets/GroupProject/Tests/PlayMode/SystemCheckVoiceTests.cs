using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace XRE.GroupProject.Tests
{
    // Tests the system check's voice test against a stand-in speech server that never answers
    public class SystemCheckVoiceTests
    {
        // Takes connections and never answers, as a voice service that hangs
        sealed class SilentKokoro : IDisposable
        {
            readonly TcpListener listener;
            readonly List<TcpClient> held = new List<TcpClient>();

            public SilentKokoro()
            {
                listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                new Thread(() =>
                {
                    while (true)
                    {
                        try
                        {
                            var c = listener.AcceptTcpClient();
                            lock (held) held.Add(c);
                        }
                        catch (Exception) { return; }
                    }
                }) { IsBackground = true, Name = "Silent Kokoro" }.Start();
            }

            public string Url => "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port;

            public void Dispose()
            {
                listener.Stop();
                lock (held) foreach (var c in held) c.Close();
            }
        }

        string folder;
        readonly List<GameObject> made = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "xre_voicecheck_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(Path.Combine(folder, "lines"));
            TrackingHub.AllowProcesses = false;
            foreach (var n in Object.FindObjectsByType<Narrator>(FindObjectsSortMode.None))
            {
                n.StopAllCoroutines();
                var source = n.GetComponent<AudioSource>();
                if (source != null) source.Stop();
                n.enabled = false;
            }
        }

        [TearDown]
        public void TearDown()
        {
            SpeechSettings.OverridePath = null;
            TrackingHub.AllowProcesses = true;
            foreach (var go in made) if (go != null) Object.Destroy(go);
            made.Clear();
            try { Directory.Delete(folder, true); } catch (Exception) { }
        }

        // The narrator names the Windows voice's kept lines by their text
        static string WindowsKey(string text)
        {
            ulong h = 14695981039346656037UL;
            foreach (char c in text) { h ^= c; h *= 1099511628211UL; }
            return "say_" + h.ToString("x16");
        }

        // A quarter of a second of a quiet tone as a 16-bit mono WAV
        static byte[] Tone()
        {
            var samples = new short[5500];
            for (int i = 0; i < samples.Length; i++) samples[i] = (short)(2000 * Math.Sin(2 * Math.PI * 330 * i / 22050.0));
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + samples.Length * 2); w.Write(Encoding.ASCII.GetBytes("WAVE"));
            w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(22050); w.Write(44100);
            w.Write((short)2); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(samples.Length * 2);
            foreach (var s in samples) w.Write(s);
            w.Flush();
            return ms.ToArray();
        }

        [UnityTest]
        public IEnumerator TheVoiceCheckReportsTheWindowsVoiceWhenKokoroDoesNotAnswer()
        {
            using (var kokoro = new SilentKokoro())
            {
                string lines = Path.Combine(folder, "lines");
                File.WriteAllBytes(Path.Combine(lines, WindowsKey(Narrator.Plain(VoiceCheck.Line)) + ".wav"), Tone());
                string path = Path.Combine(folder, "speech.json");
                File.WriteAllText(path, "{\"engine\":\"kokoro\",\"url\":\"" + kokoro.Url + "\",\"voice\":\"af_heart\",\"speed\":1.0," +
                                        "\"wait_ms\":1500,\"backup_after_ms\":400,\"cache\":\"" + lines.Replace('\\', '/') + "\"}");
                SpeechSettings.OverridePath = path;
                var go = new GameObject("Test Narrator", typeof(AudioSource), typeof(Narrator));
                made.Add(go);
                yield return null;

                var check = new VoiceCheck();
                var clock = Stopwatch.StartNew();
                check.Begin(Time.unscaledTime);
                while (check.Running && clock.Elapsed.TotalSeconds < 10)
                {
                    yield return null;
                    check.Tick(Time.unscaledTime);
                }
                Assert.IsTrue(check.HasResult, "the check ended");
                Assert.AreEqual(Narrator.WindowsEngine, Narrator.LastEngine, "the Windows voice said the test line");
                Assert.AreEqual("Windows voice", check.Result.Chip);
                Assert.AreEqual(UiTone.Caution, check.Result.Tone);
                StringAssert.Contains("did not answer within 1.5 s, so the Windows voice spoke", check.Result.Line);
                Assert.AreEqual("The voice service is off.", check.Result.Problem);
                Assert.GreaterOrEqual(clock.Elapsed.TotalSeconds, 1.4, "after the wait for Kokoro");
            }
        }
    }
}
