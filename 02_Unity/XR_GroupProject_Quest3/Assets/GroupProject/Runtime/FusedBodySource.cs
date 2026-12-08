using System;
using System.IO;
using System.Net;
using System.Threading;
using UnityEngine;

namespace XRE.GroupProject
{
    // Which live body the trainer uses, from 05_Data/Settings/body_source.json
    [Serializable]
    public sealed class BodySourceSettings
    {
        public string live = "fused";
        public string url = "http://127.0.0.1:8452/body";
        public string order = "combined_vr,combined,kinect";

        public static string DefaultPath =>
            Path.Combine(ProjectPaths.Data, "Settings", "body_source.json");

        public static BodySourceSettings Load(string path)
        {
            try
            {
                if (File.Exists(path)) return JsonUtility.FromJson<BodySourceSettings>(File.ReadAllText(path)) ?? new BodySourceSettings();
            }
            catch (Exception) { }
            return new BodySourceSettings();
        }

        // Writes the settings
        public bool Save(string path)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, JsonUtility.ToJson(this, true) + "\n");
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    // One body from the camera skeleton service's /body address, as it sends it
    [Serializable]
    public sealed class FusedBodyMessage
    {
        public string name = "";      // which body
        public float age;
        public float[] p = new float[0];
        public int[] q = new int[0];       // 2 seen, 1 estimated
        public float[] floor = new float[0];
        public string status = "";
        public float[] p_ahead = new float[0];
        public float ahead_ms;

        // Writes the body into sample
        public bool Fill(BodySample sample)
        {
            if (string.IsNullOrEmpty(name) || p == null || p.Length < KJ.Count * 3 || q == null || q.Length < KJ.Count)
            {
                sample.HasBody = false;
                return false;
            }
            for (int k = 0; k < KJ.Count; k++)
            {
                sample.Positions[k] = new Vector3(p[3 * k], p[3 * k + 1], p[3 * k + 2]);
                sample.States[k] = q[k];
            }
            sample.Floor = floor != null && floor.Length >= 4 ? new Vector4(floor[0], floor[1], floor[2], floor[3]) : Vector4.zero;
            sample.HasAhead = p_ahead != null && p_ahead.Length >= KJ.Count * 3;
            for (int k = 0; k < KJ.Count; k++)
                sample.Ahead[k] = sample.HasAhead ? new Vector3(p_ahead[3 * k], p_ahead[3 * k + 1], p_ahead[3 * k + 2]) : sample.Positions[k];
            sample.BodyId = 1;
            sample.HasBody = true;
            sample.Age = age + KinectBodySource.Latency;
            return true;
        }
    }

    // Reads the camera skeleton service about 30 times a second on its own thread
    public sealed class FusedBodySource : IBodySource
    {
        public const int RequestTimeoutMs = 1000, QuickRetryMs = 150, QuickRetries = 5;
        int failures;
        readonly string address;
        readonly object gate = new object();
        readonly Thread thread;
        volatile bool running = true;
        FusedBodyMessage latest;
        double heardAt = double.NegativeInfinity;
        int fresh, framesThisSecond;
        double secondStart = double.NaN;
        float fps;

        // The address with the order of bodies
        public static string Address(string url, string order) =>
            url + (url.Contains("?") ? "&" : "?") + "order=" + Uri.EscapeDataString(order ?? "").Replace("%2C", ",").Replace("%2c", ",");

        // Hands only
        public static volatile bool SkipDevices;
        readonly string addressWithoutDevices;
        // How far ahead the service last pushed the hands
        public static float AheadMs { get; private set; }

        public static string HandsOnlyAddress(string url, string order) => Address(url, WithoutDevices(order)) + "&ahead=1";

        public static string WithoutDevices(string order)
        {
            var kept = new System.Collections.Generic.List<string>();
            foreach (var part in (order ?? "").Split(','))
            {
                string p = part.Trim();
                if (p.Length > 0 && !p.EndsWith("_vr", StringComparison.Ordinal)) kept.Add(p);
            }
            return kept.Count > 0 ? string.Join(",", kept) : order;
        }

        public FusedBodySource(string url, string order)
        {
            address = Address(url, order);
            addressWithoutDevices = HandsOnlyAddress(url, order);
            thread = new Thread(Run) { IsBackground = true, Name = "Camera skeletons" };
            thread.Start();
        }

        public bool IsSynthetic => false;
        public float FramesPerSecond => fps;
        public string BodyName { get { lock (gate) return latest?.name ?? ""; } }
        // Whether the service answered within the last two seconds
        public bool Answering => Now - heardAt < 2.0;
        public bool HasBody { get { lock (gate) return Answering && latest != null && !string.IsNullOrEmpty(latest.name); } }
        public string Status
        {
            get
            {
                if (!Answering) return "Camera skeleton service not running";
                lock (gate) return latest == null ? "Waiting for the camera skeleton service" : latest.status;
            }
        }

        static double Now => DateTime.UtcNow.Ticks / 1e7;

        void Run()
        {
            while (running)
            {
                try
                {
                    var request = (HttpWebRequest)WebRequest.Create(SkipDevices ? addressWithoutDevices : address);
                    request.Timeout = RequestTimeoutMs;
                    request.ReadWriteTimeout = RequestTimeoutMs;
                    request.Proxy = null;
                    using (var response = (HttpWebResponse)request.GetResponse())
                    using (var reader = new StreamReader(response.GetResponseStream()))
                    {
                        var message = JsonUtility.FromJson<FusedBodyMessage>(reader.ReadToEnd());
                        AheadMs = message != null ? message.ahead_ms : 0f;
                        lock (gate)
                        {
                            latest = message;
                            heardAt = Now;
                            fresh++;
                        }
                    }
                    if (failures > 0)
                    {
                        Debug.Log($"[XRE] Camera skeleton service: answering again after {failures} failed request{(failures == 1 ? "" : "s")}.");
                        failures = 0;
                    }
                    Thread.Sleep(30);
                }
                catch (Exception e)
                {
                    if (failures++ == 0) Debug.Log("[XRE] Camera skeleton service: a request failed (" + e.GetType().Name + "): asking again.");
                    Thread.Sleep(failures <= QuickRetries ? QuickRetryMs : 1000);
                }
            }
        }

        // What the last Poll took
        public bool LastFresh { get; private set; }
        public string LastName { get; private set; } = "";
        public string LastStatus { get; private set; } = "";

        public bool Poll(BodySample sample, double now)
        {
            if (double.IsNaN(secondStart)) secondStart = now;
            bool got = false;
            LastFresh = false;
            lock (gate)
            {
                if (fresh > 0 && latest != null && Answering)
                {
                    fresh = 0;
                    got = latest.Fill(sample);
                    if (got) sample.Age += (float)Math.Max(0.0, Now - heardAt);
                    LastFresh = true;
                    LastName = latest.name ?? "";
                    LastStatus = latest.status ?? "";
                }
            }
            if (got) framesThisSecond++;
            if (now - secondStart >= 1.0)
            {
                fps = (float)(framesThisSecond / (now - secondStart));
                framesThisSecond = 0;
                secondStart = now;
            }
            return got;
        }

        public void Dispose()
        {
            running = false;
        }
    }

    // Which of the service's bodies the trainer shows, held steady
    public sealed class ServiceBodyHold
    {
        public const double HoldSeconds = 1.5, UpSeconds = 0.5, BreakSeconds = 0.3;
        public enum Use { Fresh, Held, None }

        readonly string[] order;
        double shownAt = double.NegativeInfinity, risingSince = double.NaN, risingAt = double.NegativeInfinity;
        string rising = "";

        public ServiceBodyHold(string order)
        {
            var names = new System.Collections.Generic.List<string>();
            foreach (var part in (order ?? "").Split(',')) if (part.Trim().Length > 0) names.Add(part.Trim());
            this.order = names.ToArray();
        }

        public string Shown { get; private set; } = "";
        public int Switches { get; private set; }

        int Rank(string name)
        {
            int i = System.Array.IndexOf(order, name);
            return i < 0 ? order.Length : i;
        }

        // One frame
        public Use Update(bool fresh, string name, double now)
        {
            if (fresh && !string.IsNullOrEmpty(name))
            {
                if (Shown.Length == 0 || name == Shown) return Take(name, now);
                if (Rank(name) < Rank(Shown))
                {
                    if (rising != name || now - risingAt > BreakSeconds)
                    {
                        rising = name;
                        risingSince = now;
                    }
                    risingAt = now;
                    if (now - risingSince >= UpSeconds) return Take(name, now);
                }
                if (now - shownAt > HoldSeconds) return Take(name, now);
            }
            if (Shown.Length == 0) return Use.None;
            if (now - shownAt <= HoldSeconds) return Use.Held;
            if (fresh) Shown = "";
            return Use.None;
        }

        Use Take(string name, double now)
        {
            if (Shown.Length > 0 && name != Shown) Switches++;
            Shown = name;
            shownAt = now;
            rising = "";
            return Use.Fresh;
        }

        public bool Holding(double now) => Shown.Length > 0 && now - shownAt <= HoldSeconds;
    }

    // The trainer's live body
    public sealed class LiveBodySource : IBodySource
    {
        public const double HeldEverySeconds = 0.25;

        readonly FusedBodySource fused;
        readonly IBodySource kinect;
        readonly ServiceBodyHold hold;
        readonly BodySample spare = new BodySample();   // where the unused source's frames go
        readonly BodySample shown = new BodySample();
        double shownGivenAt = double.NegativeInfinity, shownAt = double.NegativeInfinity;
        string shownStatus = "";

        public LiveBodySource() : this(BodySourceSettings.Load(BodySourceSettings.DefaultPath)) { }

        public LiveBodySource(BodySourceSettings settings) : this(settings, null) { }

        public LiveBodySource(BodySourceSettings settings, IBodySource direct)
        {
            if (settings != null && settings.live == "fused") fused = new FusedBodySource(settings.url, settings.order);
            hold = new ServiceBodyHold(settings != null ? settings.order : "");
            kinect = direct ?? new KinectBodySource();
        }

        // True while the frames come from the camera skeleton service
        public bool UsingFused { get; private set; }
        public bool IsSynthetic => false;
        public float FramesPerSecond => UsingFused ? fused.FramesPerSecond : kinect.FramesPerSecond;
        public string Status => !UsingFused ? kinect.Status : shownStatus.Length > 0 ? shownStatus : fused.Status;
        public int Switches => hold.Switches;
        public string ShownBody => hold.Shown;

        public bool Poll(BodySample sample, double now)
        {
            UsingFused = fused != null && fused.Answering;
            if (!UsingFused)
            {
                if (fused != null) fused.Poll(spare, now);
                return kinect.Poll(sample, now);
            }
            kinect.Poll(spare, now);
            bool got = fused.Poll(spare, now);
            var use = hold.Update(fused.LastFresh, fused.LastName, now);
            if (use == ServiceBodyHold.Use.Fresh && got && spare.HasBody)
            {
                Copy(spare, shown);
                shownAt = now;
                shownGivenAt = now;
                shownStatus = fused.LastStatus;
                Copy(shown, sample);
                return true;
            }
            if (hold.Holding(now) && shown.HasBody && now - shownGivenAt >= HeldEverySeconds)
            {
                shownGivenAt = now;
                Copy(shown, sample);
                sample.Age = shown.Age + (float)(now - shownAt);
                return true;
            }
            if (hold.Shown.Length == 0) shownStatus = "";
            return false;
        }

        static void Copy(BodySample from, BodySample to)
        {
            System.Array.Copy(from.Positions, to.Positions, from.Positions.Length);
            System.Array.Copy(from.States, to.States, from.States.Length);
            System.Array.Copy(from.Ahead, to.Ahead, from.Ahead.Length);
            to.HasAhead = from.HasAhead;
            to.Floor = from.Floor;
            to.BodyId = from.BodyId;
            to.HasBody = from.HasBody;
            to.Age = from.Age;
        }

        public void Dispose()
        {
            fused?.Dispose();
            kinect.Dispose();
        }
    }
}
