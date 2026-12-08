using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Threading;
using UnityEngine;

namespace XRE.GroupProject
{
    // The headset's own view of the board, for the calibration pages
    public sealed class HeadsetView
    {
        public const int Port = 8487;
        const double PollSeconds = 0.2;

        readonly object gate = new object();
        volatile bool running;
        Process process;
        byte[] bytes;
        int version;
        string state = "", message = "";

        public bool Running => running;
        public int Version { get { lock (gate) return version; } }
        public string State { get { lock (gate) return state; } }
        public string Message { get { lock (gate) return message; } }

        public byte[] Picture(out int ver)
        {
            lock (gate)
            {
                ver = version;
                return bytes;
            }
        }

        public bool Start()
        {
            if (running || !TrackingHub.AllowProcesses || Application.isBatchMode) return false;
            var settings = TrackingSettings.Load(TrackingSettings.DefaultPath);
            string python = TrackingSettings.Resolve(settings.tools_python), script = TrackingSettings.Resolve(settings.board_look_script);
            if (!File.Exists(python) || !File.Exists(script)) return false;
            try
            {
                int pid = Process.GetCurrentProcess().Id;
                process = Process.Start(new ProcessStartInfo(python, $"-u \"{script}\" --preview --parent {pid} --port {Port}")
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    WorkingDirectory = Path.GetDirectoryName(script),
                });
                process.OutputDataReceived += (_, e) => { };
                process.ErrorDataReceived += (_, e) => { };
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning("[XRE] The headset view did not start: " + e.Message);
                return false;
            }
            running = true;
            lock (gate) { state = "starting"; message = "Starting the headset's cameras."; }
            UnityEngine.Debug.Log("[XRE] Headset view: started.");
            new Thread(Poll) { IsBackground = true, Name = "Headset view" }.Start();
            return true;
        }

        public void Stop()
        {
            if (!running) return;
            running = false;
            try { if (process != null && !process.HasExited) process.Kill(); } catch (Exception) { }
            process = null;
            lock (gate) { bytes = null; state = ""; message = ""; }
            UnityEngine.Debug.Log("[XRE] Headset view: stopped.");
        }

        void Poll()
        {
            string baseUrl = $"http://127.0.0.1:{Port}";
            while (running)
            {
                byte[] jpg = Get(baseUrl + "/view.jpg", out int code);
                string json = Get(baseUrl + "/view.json", out _) is byte[] j ? System.Text.Encoding.UTF8.GetString(j) : null;
                lock (gate)
                {
                    if (code == 200 && jpg != null && jpg.Length > 0)
                    {
                        bytes = jpg;
                        version++;
                    }
                    if (json != null && ParseState(json, out string s, out string m))
                    {
                        state = s;
                        message = m;
                    }
                }
                Thread.Sleep((int)(PollSeconds * 1000));
            }
        }

        // view.json's state and message
        public static bool ParseState(string json, out string state, out string message)
        {
            state = message = "";
            if (!(MiniJson.Parse(json) is Dictionary<string, object> d)) return false;
            if (d.TryGetValue("state", out object s) && s is string st) state = st;
            if (d.TryGetValue("message", out object m) && m is string ms) message = ms;
            return true;
        }

        // The line under the view
        public static string Line(string state, string message, bool picture)
        {
            if (!string.IsNullOrEmpty(message)) return UiCopy.Clean(message);
            switch (state)
            {
                case "waiting": return "The headset's cameras send no pictures: wear the headset.";
                case "starting": return "Starting the headset's cameras.";
                case "looking": return "Looking at the board.";
                default: return picture ? "The headset's view: the board's corners show green when they are read." : "No picture from the headset yet.";
            }
        }

        static byte[] Get(string url, out int code)
        {
            code = 0;
            try
            {
                var request = (HttpWebRequest)WebRequest.Create(url);
                request.Timeout = 800;
                request.ReadWriteTimeout = 800;
                request.Proxy = null;
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var ms = new MemoryStream())
                {
                    code = (int)response.StatusCode;
                    response.GetResponseStream().CopyTo(ms);
                    return ms.ToArray();
                }
            }
            catch (WebException e) when (e.Response is HttpWebResponse r)
            {
                code = (int)r.StatusCode;
                return null;
            }
            catch (Exception) { return null; }
        }
    }
}
