using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // The trainer's voice
    public class SpeechTests
    {
        // A 16-bit WAV
        public static byte[] Wav(int rate, short[] samples, bool streamed, int channels = 1)
        {
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            uint data = (uint)(samples.Length * 2);
            w.Write(Encoding.ASCII.GetBytes("RIFF"));
            w.Write(streamed ? 0xFFFFFFFFu : 36u + data);
            w.Write(Encoding.ASCII.GetBytes("WAVE"));
            w.Write(Encoding.ASCII.GetBytes("fmt "));
            w.Write(16u);
            w.Write((short)1);
            w.Write((short)channels);
            w.Write(rate);
            w.Write(rate * 2 * channels);
            w.Write((short)(2 * channels));
            w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data"));
            w.Write(streamed ? 0xFFFFFFFFu : data);
            foreach (var s in samples) w.Write(s);
            w.Flush();
            return ms.ToArray();
        }

        [Test]
        public void KokorosStreamedWavIsRead()
        {
            var samples = new short[] { 0, 16384, -16384, 32767 };
            foreach (bool streamed in new[] { true, false })
            {
                Assert.IsTrue(Narrator.ReadWav(Wav(24000, samples, streamed), out int channels, out int rate, out float[] read), streamed ? "streamed" : "whole");
                Assert.AreEqual(1, channels);
                Assert.AreEqual(24000, rate);
                Assert.AreEqual(4, read.Length);
                Assert.AreEqual(0.5f, read[1], 1e-4f);
                Assert.AreEqual(-0.5f, read[2], 1e-4f);
            }
            var cut = Wav(24000, samples, true);
            Array.Resize(ref cut, cut.Length - 1);
            Assert.IsTrue(Narrator.ReadWav(cut, out _, out _, out float[] partial));
            Assert.AreEqual(3, partial.Length);
            Assert.IsFalse(Narrator.ReadWav(Encoding.UTF8.GetBytes("{\"detail\":\"voice not found, please choose another one\"}"), out _, out _, out _));
            Assert.IsFalse(Narrator.ReadWav(null, out _, out _, out _));
        }

        [Serializable]
        class SpeechRequest
        {
            public string model, input, voice, response_format;
            public float speed;
        }

        [Test]
        public void TheRequestIsKokorosSpeechRequest()
        {
            var culture = CultureInfo.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
                string text = "Lift with your knees, \"not\" your back.\nC:\\Data\tdone";
                string body = KokoroClient.RequestBody(text, "af_heart", 1.25f);
                StringAssert.Contains("\"speed\":1.25", body);
                var r = JsonUtility.FromJson<SpeechRequest>(body);
                Assert.AreEqual("kokoro", r.model);
                Assert.AreEqual(text, r.input, "the text arrives as written");
                Assert.AreEqual("af_heart", r.voice);
                Assert.AreEqual("wav", r.response_format);
                Assert.AreEqual(1.25f, r.speed, 1e-4f);
                StringAssert.Contains("\"speed\":1.0", KokoroClient.RequestBody("Hi", "af_heart", 1f));
            }
            finally { Thread.CurrentThread.CurrentCulture = culture; }
        }

        [Test]
        public void KokoroSpeaksWhenReadyAndTheWindowsVoiceCoversAWait()
        {
            const float wait = 1.5f;
            Assert.AreEqual(Narrator.Choice.Kokoro, Narrator.Pick(true, true, false, false, 0.2f, wait), "Kokoro's line as soon as it is ready");
            Assert.AreEqual(Narrator.Choice.Kokoro, Narrator.Pick(true, true, true, true, 2f, wait), "Kokoro's line before the Windows voice's");
            Assert.AreEqual(Narrator.Choice.Wait, Narrator.Pick(false, false, true, true, 0.5f, wait), "a short wait for Kokoro");
            Assert.AreEqual(Narrator.Choice.Windows, Narrator.Pick(false, false, true, true, 1.6f, wait), "the Windows voice after the wait");
            Assert.AreEqual(Narrator.Choice.Windows, Narrator.Pick(false, true, true, true, 0.2f, wait), "the Windows voice at once when Kokoro failed");
            Assert.AreEqual(Narrator.Choice.Wait, Narrator.Pick(false, true, false, false, 0.2f, wait), "the Windows voice is still rendering");
            Assert.AreEqual(Narrator.Choice.Nothing, Narrator.Pick(false, true, false, true, 3f, wait), "both failed");
        }

        [Test]
        public void KeptLinesAreNamedByVoiceSpeedAndText()
        {
            string a = Narrator.KokoroKey("af_heart", 1f, "Lift the box");
            Assert.AreEqual(a, Narrator.KokoroKey("af_heart", 1f, "Lift the box"), "the same line keeps its name across runs");
            StringAssert.StartsWith("kokoro_", a);
            Assert.AreNotEqual(a, Narrator.KokoroKey("af_bella", 1f, "Lift the box"), "another voice");
            Assert.AreNotEqual(a, Narrator.KokoroKey("af_heart", 1.1f, "Lift the box"), "another speed");
            Assert.AreNotEqual(a, Narrator.KokoroKey("af_heart", 1f, "Lift the crate"), "another text");
            foreach (char c in Path.GetInvalidFileNameChars()) Assert.IsFalse(a.Contains(c.ToString()), "a file name");
        }

        [Test]
        public void SpeechSettingsDefaultAndFromFile()
        {
            var d = SpeechSettings.Load("Z:/no/such/speech.json");
            Assert.IsTrue(d.UseKokoro);
            Assert.AreEqual("http://127.0.0.1:8456", d.url);
            Assert.AreEqual("af_heart", d.voice);
            Assert.AreEqual(0.85f, d.speed, 1e-6f, "slower than Kokoro's own pace");
            Assert.AreEqual(1500, d.wait_ms);
            Assert.AreEqual(400, d.backup_after_ms);
            Assert.AreEqual("Heart", d.VoiceName);

            string path = Path.Combine(Path.GetTempPath(), "xre_speech_test.json");
            File.WriteAllText(path, "{\"engine\":\"windows\",\"voice\":\" \",\"speed\":9}");
            try
            {
                var s = SpeechSettings.Load(path);
                Assert.IsFalse(s.UseKokoro, "the Windows voice only");
                Assert.AreEqual("af_heart", s.voice, "an empty voice is the default");
                Assert.AreEqual(0.85f, s.speed, 1e-6f, "a speed out of range is the default");
                File.WriteAllText(path, "{\"voice\":\"bm_george\",\"speed\":0.9}");
                s = SpeechSettings.Load(path);
                Assert.AreEqual("George", s.VoiceName);
                Assert.AreEqual(0.9f, s.speed, 1e-4f);
                Assert.IsTrue(s.UseKokoro);
            }
            finally { File.Delete(path); }

            string file = Path.Combine(ProjectPaths.Root, "05_Data", "Settings", "speech.json");
            if (!File.Exists(file)) Assert.Ignore("No speech.json in this copy of the project.");
            var project = SpeechSettings.Load(file);
            Assert.IsTrue(project.UseKokoro);
            Assert.AreEqual("http://127.0.0.1:8456", project.url);
            StringAssert.Contains("Caches", project.cache, "spoken lines are kept with the other caches");
        }

        [Test]
        public void KokoroSpeechIsAPartOnTheTrackingPage()
        {
            TrackingSettings.FindRoot();
            var d = TrackingSettings.Load("Z:/no/such/tracking.json");
            var speech = d.Part("speech");
            Assert.IsNotNull(speech);
            Assert.AreEqual("Kokoro speech", speech.name);
            Assert.AreEqual("http://127.0.0.1:8456/health", speech.check);
            Assert.AreEqual("8456:127.0.0.1:8880", speech.match, "found by its tunnel to PEQCUFA");
            string start = TrackingHub.StartCommand(speech);
            StringAssert.StartsWith("/c start \"Kokoro speech\" /min cmd /c \"\"", start);
            StringAssert.EndsWith("Start Kokoro on PEQCUFA.cmd\"\"", start);
            string stop = TrackingHub.StopCommand(speech);
            StringAssert.StartsWith("/c \"\"", stop);
            StringAssert.EndsWith("Stop Kokoro on PEQCUFA.cmd\"\"", stop);
            Assert.IsTrue(Path.IsPathRooted(stop.Substring(5, stop.Length - 7)), "the project's file, by its full path");
            Assert.AreEqual("/c ssh host \"docker stop x\"", TrackingHub.StopCommand(new TrackingPart { stop_first = "ssh host \"docker stop x\"" }));
            Assert.IsNull(TrackingHub.StopCommand(new TrackingPart()));
            string file = Path.Combine(TrackingSettings.Root, "05_Data", "Settings", "tracking.json");
            if (File.Exists(file)) Assert.IsNotNull(TrackingSettings.Load(file).Part("speech"), "the project's settings file has the part");
            foreach (var script in new[] { speech.exe, speech.stop_first })
                Assert.IsTrue(File.Exists(TrackingSettings.Resolve(script)), script);

            Assert.AreEqual(88f, TrainerTablet.SetupRowPitch(5));
            float pitch = TrainerTablet.SetupRowPitch(6);
            Assert.Less(pitch, 88f);
            Assert.GreaterOrEqual(pitch - 8f, 64f, "a row still holds its name and its state line");
            Assert.LessOrEqual(120f + 6 * pitch + 76f + 60f, 728f);
        }
    }
}
