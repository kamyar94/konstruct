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
    // The narrator against a stand-in Kokoro service on this computer's loopback address
    public class KokoroNarratorTests
    {
        // Answers GET /health and POST /v1/audio/speech as Kokoro-FastAPI does
        sealed class StandInKokoro : IDisposable
        {
            readonly TcpListener listener;
            readonly bool silent;
            readonly List<TcpClient> held = new List<TcpClient>();
            public readonly List<string> Spoken = new List<string>();

            public StandInKokoro(bool silent = false)
            {
                this.silent = silent;
                listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                new Thread(Serve) { IsBackground = true, Name = "Stand-in Kokoro" }.Start();
            }

            public string Url => "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port;

            void Serve()
            {
                while (true)
                {
                    TcpClient client;
                    try { client = listener.AcceptTcpClient(); }
                    catch (Exception) { return; }
                    if (silent) { lock (held) held.Add(client); continue; }
                    ThreadPool.QueueUserWorkItem(_ => Answer(client));
                }
            }

            void Answer(TcpClient client)
            {
                try
                {
                    using (client)
                    using (var stream = client.GetStream())
                    {
                        stream.ReadTimeout = 5000;
                        var head = new StringBuilder();
                        int b;
                        while ((b = stream.ReadByte()) >= 0)
                        {
                            head.Append((char)b);
                            if (head.Length > 4 && head[head.Length - 1] == '\n' && head.ToString().EndsWith("\r\n\r\n")) break;
                        }
                        string[] lines = head.ToString().Split(new[] { "\r\n" }, StringSplitOptions.None);
                        int length = 0;
                        foreach (var line in lines)
                        {
                            if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) int.TryParse(line.Substring(15).Trim(), out length);
                            if (line.StartsWith("Expect:", StringComparison.OrdinalIgnoreCase)) Write(stream, "HTTP/1.1 100 Continue\r\n\r\n");
                        }
                        var body = new byte[length];
                        for (int read = 0; read < length;)
                        {
                            int n = stream.Read(body, read, length - read);
                            if (n <= 0) break;
                            read += n;
                        }
                        if (lines[0].StartsWith("GET /health"))
                        {
                            byte[] json = Encoding.UTF8.GetBytes("{\"status\":\"healthy\"}");
                            Write(stream, $"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {json.Length}\r\nConnection: close\r\n\r\n");
                            stream.Write(json, 0, json.Length);
                        }
                        else if (lines[0].StartsWith("POST /v1/audio/speech"))
                        {
                            string request = Encoding.UTF8.GetString(body);
                            lock (Spoken) Spoken.Add(request);
                            byte[] wav = Tone();
                            Write(stream, "HTTP/1.1 200 OK\r\nContent-Type: audio/wav\r\nTransfer-Encoding: chunked\r\nConnection: close\r\n\r\n");
                            int half = wav.Length / 2;
                            Chunk(stream, wav, 0, half);
                            Chunk(stream, wav, half, wav.Length - half);
                            Write(stream, "0\r\n\r\n");
                        }
                        else Write(stream, "HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                        stream.Flush();
                    }
                }
                catch (Exception) { }
            }

            static void Write(Stream s, string text)
            {
                byte[] b = Encoding.ASCII.GetBytes(text);
                s.Write(b, 0, b.Length);
            }

            static void Chunk(Stream s, byte[] data, int from, int count)
            {
                Write(s, count.ToString("x") + "\r\n");
                s.Write(data, from, count);
                Write(s, "\r\n");
            }

            // A third of a second of a quiet tone, as Kokoro streams it
            static byte[] Tone()
            {
                var samples = new short[8000];
                for (int i = 0; i < samples.Length; i++) samples[i] = (short)(3000 * Math.Sin(2 * Math.PI * 220 * i / 24000.0));
                var ms = new MemoryStream();
                var w = new BinaryWriter(ms);
                w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(0xFFFFFFFFu); w.Write(Encoding.ASCII.GetBytes("WAVE"));
                w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16u); w.Write((short)1); w.Write((short)1); w.Write(24000); w.Write(48000);
                w.Write((short)2); w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data")); w.Write(0xFFFFFFFFu);
                foreach (var s in samples) w.Write(s);
                w.Flush();
                return ms.ToArray();
            }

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
            folder = Path.Combine(Path.GetTempPath(), "xre_speech_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(Path.Combine(folder, "lines"));
        }

        [TearDown]
        public void TearDown()
        {
            SpeechSettings.OverridePath = null;
            foreach (var go in made) if (go != null) Object.Destroy(go);
            made.Clear();
            try { Directory.Delete(folder, true); } catch (Exception) { }
        }

        // A narrator reading its settings from a file of the test's own
        Narrator NewNarrator(string url)
        {
            string path = Path.Combine(folder, "speech.json");
            File.WriteAllText(path, "{\"engine\":\"kokoro\",\"url\":\"" + url + "\",\"voice\":\"af_heart\",\"speed\":1.0," +
                                    "\"wait_ms\":1500,\"backup_after_ms\":400,\"cache\":\"" + Path.Combine(folder, "lines").Replace('\\', '/') + "\"}");
            SpeechSettings.OverridePath = path;
            var go = new GameObject("Test Narrator", typeof(AudioSource), typeof(Narrator));
            made.Add(go);
            return go.GetComponent<Narrator>();
        }

        static IEnumerator Said(int before, float seconds, Action<double> longestFrame)
        {
            var clock = Stopwatch.StartNew();
            double last = 0, longest = 0;
            while (Narrator.LinesSaid == before && clock.Elapsed.TotalSeconds < seconds)
            {
                yield return null;
                double now = clock.Elapsed.TotalSeconds;
                longest = Math.Max(longest, now - last);
                last = now;
            }
            longestFrame(longest);
        }

        [UnityTest]
        public IEnumerator ALineIsSaidInKokorosVoiceAndKept()
        {
            using (var kokoro = new StandInKokoro())
            {
                var narrator = NewNarrator(kokoro.Url);
                yield return null;
                string line = "Keep the box close " + Guid.NewGuid().ToString("N").Substring(0, 6) + ".";
                int before = Narrator.LinesSaid;
                narrator.Speak(line);
                double longest = 0;
                yield return Said(before, 6f, d => longest = d);
                Assert.AreEqual(Narrator.KokoroEngine, Narrator.LastEngine, "Kokoro said the line");
                Assert.Less(longest, 0.5, "no frame waited for the service");
                Assert.AreEqual(1, kokoro.Spoken.Count);
                StringAssert.Contains("\"voice\":\"af_heart\"", kokoro.Spoken[0]);
                StringAssert.Contains("\"response_format\":\"wav\"", kokoro.Spoken[0]);
                Assert.IsTrue(File.Exists(Path.Combine(folder, "lines", Narrator.KokoroKey("af_heart", 1f, SpeechLines.Split(Narrator.Plain(line))[0]) + ".wav")), "its first sentence is kept, each sentence its own clip");
                yield return new WaitForSecondsRealtime(0.2f);
                Assert.AreEqual(KokoroClient.Health.Up, Narrator.Kokoro.State);

                var phrases = new[] { "Well done.", "Try once more." };
                Narrator.Prepare(phrases);
                var clock = Stopwatch.StartNew();
                while (kokoro.Spoken.Count < 3 && clock.Elapsed.TotalSeconds < 6) yield return null;
                yield return null;
                Assert.AreEqual(3, kokoro.Spoken.Count, "each prepared phrase asked for once");
                narrator.Stop();
                yield return new WaitForSecondsRealtime(SpeechLines.LinePauseSeconds + 0.05f);
                before = Narrator.LinesSaid;
                narrator.Speak("Well done.");
                Assert.AreEqual(before + 1, Narrator.LinesSaid, "a prepared phrase plays in the same frame");
                Assert.AreEqual(Narrator.KokoroEngine, Narrator.LastEngine);
                narrator.Stop();
                yield return new WaitForSecondsRealtime(SpeechLines.LinePauseSeconds + 0.05f);
                narrator.Speak(line);
                Assert.AreEqual(before + 2, Narrator.LinesSaid, "so does a line said before");
                Assert.AreEqual(Narrator.KokoroEngine, Narrator.LastEngine);
                Assert.AreEqual(3, kokoro.Spoken.Count, "a line said before is not asked for again");

                Object.Destroy(narrator.gameObject);
                yield return null;
                kokoro.Dispose();
                var later = NewNarrator("http://127.0.0.1:9");
                yield return null;
                before = Narrator.LinesSaid;
                later.Speak(line);
                yield return Said(before, 3f, d => longest = d);
                Assert.AreEqual(Narrator.KokoroEngine, Narrator.LastEngine, "the kept line in Kokoro's voice");
            }
        }

        [UnityTest]
        public IEnumerator TheWindowsVoiceSaysTheLineWhenKokoroIsAway()
        {
            var narrator = NewNarrator("http://127.0.0.1:9");
            yield return null;
            int before = Narrator.LinesSaid;
            narrator.Speak("Keep your back straight. " + Guid.NewGuid().ToString("N").Substring(0, 6));
            double longest = 0;
            yield return Said(before, 12f, d => longest = d);
            Assert.AreEqual(Narrator.WindowsEngine, Narrator.LastEngine, "the Windows voice said it");
            Assert.Less(longest, 0.5, "no frame waited for the service");
            Assert.AreEqual(KokoroClient.Health.Down, Narrator.Kokoro.State);
        }

        [UnityTest]
        public IEnumerator TheWindowsVoiceCoversAServiceThatDoesNotAnswer()
        {
            using (var kokoro = new StandInKokoro(silent: true))
            {
                var narrator = NewNarrator(kokoro.Url);
                yield return null;
                var clock = Stopwatch.StartNew();
                int before = Narrator.LinesSaid;
                narrator.Speak("Turn with your feet, not your back. " + Guid.NewGuid().ToString("N").Substring(0, 6));
                double longest = 0;
                yield return Said(before, 12f, d => longest = d);
                Assert.AreEqual(Narrator.WindowsEngine, Narrator.LastEngine, "the Windows voice said it");
                Assert.GreaterOrEqual(clock.Elapsed.TotalSeconds, 1.4, "after the wait for Kokoro");
                Assert.Less(longest, 0.5, "no frame waited for the service");
            }
        }
    }
}
