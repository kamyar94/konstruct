using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using UnityEngine;

namespace XRE.GroupProject
{
    // The skeleton service's sensor states and self-test
    public sealed class SensorService : MonoBehaviour
    {
        public const float KeepAskingSeconds = 2f, StaleSeconds = 5f;

        public static SensorService Instance { get; private set; }

        readonly object gate = new object();
        List<SensorRow> rows = new List<SensorRow>();
        string address = "http://127.0.0.1:8452";
        List<BoardView> boards = new List<BoardView>();
        string camerasAddress = "http://127.0.0.1:8444";
        double boardsWantedUntil = double.NegativeInfinity, boardsTriedAt = double.NegativeInfinity, boardsAt = double.NegativeInfinity;
        float boardsEvery = 0.5f;
        bool boardsAnswering;
        volatile bool running;
        volatile int generation;
        double wantedUntil = double.NegativeInfinity, triedAt = double.NegativeInfinity;
        float every = 1f;
        bool known, answering;
        SelfTest lastTest;
        bool testUnanswered;
        volatile bool testing, keeping;
        string keepMessage = "";
        double keptAt = double.NegativeInfinity;

        static double Now => DateTime.UtcNow.Ticks / 1e7;

        public static SensorService Ensure(GameObject host)
        {
            var s = host.GetComponent<SensorService>();
            return s != null ? s : host.AddComponent<SensorService>();
        }

        void Awake()
        {
            Instance = this;
            TrackingSettings.FindRoot();
            var settings = TrackingSettings.Load(TrackingSettings.DefaultPath);
            address = settings.skeletons;
            camerasAddress = settings.cameras;
        }

        void OnEnable()
        {
            running = true;
            int gen = ++generation;
            new Thread(() => Loop(gen)) { IsBackground = true, Name = "Sensor states" }.Start();
            new Thread(() => BoardsLoop(gen)) { IsBackground = true, Name = "Board counts" }.Start();
        }

        void OnDisable() => running = false;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // Asks for the sensor states every 'seconds' for the next two seconds
        public void Want(float seconds)
        {
            lock (gate)
            {
                every = Mathf.Max(0.25f, seconds);
                wantedUntil = Now + KeepAskingSeconds;
            }
        }

        // Asks the camera service for its board counts every 'seconds' for the next two seconds
        public void WantBoards(float seconds = 0.5f)
        {
            lock (gate)
            {
                boardsEvery = Mathf.Max(0.25f, seconds);
                boardsWantedUntil = Now + KeepAskingSeconds;
            }
        }

        // The camera service's board counts while its last answer is recent
        public List<BoardView> Boards { get { lock (gate) return BoardsFresh ? new List<BoardView>(boards) : new List<BoardView>(); } }
        public bool BoardsAnswering { get { lock (gate) return BoardsFresh; } }
        bool BoardsFresh => boardsAnswering && Now - boardsAt < StaleSeconds;

        // The sensors of the last answer
        public List<SensorRow> Rows { get { lock (gate) return new List<SensorRow>(rows); } }
        public bool Known { get { lock (gate) return known; } }
        public bool Answering { get { lock (gate) return answering; } }
        public bool Fresh { get { lock (gate) return known && Now - triedAt < StaleSeconds; } }

        public bool TestRunning => testing;
        public SelfTest LastTest { get { lock (gate) return lastTest; } }
        public bool TestUnanswered { get { lock (gate) return testUnanswered; } }
        public bool Keeping => keeping;
        public string KeepMessage { get { lock (gate) return Now - keptAt < 15.0 ? keepMessage : ""; } }

        bool Live(int gen) => running && gen == generation;

        void Loop(int gen)
        {
            while (Live(gen))
            {
                bool due;
                lock (gate) due = Now <= wantedUntil && Now - triedAt >= every;
                if (!due)
                {
                    Thread.Sleep(50);
                    continue;
                }
                lock (gate) triedAt = Now;
                List<SensorRow> got = null;
                if (Send("GET", address.TrimEnd('/') + "/cameras", 1500, out int code, out byte[] body) && code == 200 && body != null)
                    got = SensorStatus.ParseCameras(Encoding.UTF8.GetString(body));
                lock (gate)
                {
                    known = true;
                    answering = got != null;
                    if (got != null) rows = got;
                }
            }
        }

        void BoardsLoop(int gen)
        {
            while (Live(gen))
            {
                bool due;
                lock (gate) due = Now <= boardsWantedUntil && Now - boardsTriedAt >= boardsEvery;
                if (!due)
                {
                    Thread.Sleep(50);
                    continue;
                }
                lock (gate) boardsTriedAt = Now;
                List<BoardView> got = null;
                if (Send("GET", camerasAddress.TrimEnd('/') + "/boards", 1500, out int code, out byte[] body) && code == 200 && body != null)
                    got = SensorStatus.ParseBoards(Encoding.UTF8.GetString(body));
                lock (gate)
                {
                    boardsAnswering = got != null;
                    if (got != null)
                    {
                        boards = got;
                        boardsAt = Now;
                    }
                }
            }
        }

        public void RunTest()
        {
            if (testing) return;
            testing = true;
            string url = address.TrimEnd('/') + "/selftest";
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    SelfTest t = null;
                    if (Send("GET", url, 20000, out int code, out byte[] body) && code == 200 && body != null)
                        t = SensorStatus.ParseSelfTest(Encoding.UTF8.GetString(body));
                    lock (gate)
                    {
                        testUnanswered = t == null;
                        if (t != null)
                        {
                            lastTest = t;
                            known = true;
                            answering = true;
                            if (t.Cameras.Count > 0) rows = t.Cameras;
                        }
                    }
                }
                catch (Exception e) { Debug.LogWarning("[XRE] Self-test failed: " + e.Message); }
                finally { testing = false; }
            });
        }

        public void KeepReference(string camera)
        {
            if (keeping) return;
            keeping = true;
            string url = address.TrimEnd('/') + "/selftest_reference" + (string.IsNullOrEmpty(camera) ? "" : "?camera=" + Uri.EscapeDataString(camera));
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    string message;
                    if (Send("POST", url, 15000, out int code, out byte[] body) && body != null && body.Length > 0)
                    {
                        bool ok = SensorStatus.ParseAnswer(Encoding.UTF8.GetString(body), out message);
                        if (message.Length == 0) message = ok ? "Picture kept as the test's reference." : "The picture was not kept.";
                    }
                    else message = "The posture service did not answer.";
                    lock (gate)
                    {
                        keepMessage = message;
                        keptAt = Now;
                    }
                }
                catch (Exception e) { Debug.LogWarning("[XRE] Keeping the reference picture failed: " + e.Message); }
                finally { keeping = false; }
            });
        }

        static bool Send(string method, string url, int timeoutMs, out int code, out byte[] body)
        {
            code = 0;
            body = null;
            try
            {
                var request = (HttpWebRequest)WebRequest.Create(url);
                request.Method = method;
                request.Timeout = timeoutMs;
                request.ReadWriteTimeout = timeoutMs;
                request.Proxy = null;
                if (method == "POST") request.ContentLength = 0;
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var stream = response.GetResponseStream())
                using (var copy = new MemoryStream())
                {
                    stream.CopyTo(copy);
                    body = copy.ToArray();
                    code = (int)response.StatusCode;
                    return true;
                }
            }
            catch (WebException e) when (e.Response is HttpWebResponse r)
            {
                code = (int)r.StatusCode;
                try
                {
                    using (var stream = r.GetResponseStream())
                    using (var copy = new MemoryStream())
                    {
                        stream.CopyTo(copy);
                        body = copy.ToArray();
                    }
                }
                catch (Exception) { }
                r.Close();
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
