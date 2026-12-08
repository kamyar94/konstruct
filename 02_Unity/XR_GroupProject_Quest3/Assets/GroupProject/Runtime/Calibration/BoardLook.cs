using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using UnityEngine;

namespace XRE.GroupProject
{
    // "Look at the board"
    public static class BoardLook
    {
        public const float TimeoutSeconds = 60f;
        public const string MovedLine = "Hold your head still and look at the board.";

        public sealed class Progress
        {
            public int Pictures, Used, Needed;
            public float SpreadMm = float.NaN;
            public float Fraction => Needed > 0 ? Mathf.Clamp01((float)Used / Needed) : float.NaN;
        }

        // The tool's result
        public sealed class Result
        {
            public bool Ok, Posted;
            public string Message = "", ServiceMessage = "", Reason = "";
            public Vector3[] Corners;
            public float SpreadMm = float.NaN, FitRmsMm = float.NaN, TouchMaxMm = float.NaN, ServiceRmsM = float.NaN;
            public int Pictures, Used;
            public bool Pending;
        }

        public static bool TryParseProgress(string line, out Progress p)
        {
            p = null;
            if (line == null || !line.StartsWith("PROGRESS ", StringComparison.Ordinal)) return false;
            if (!(MiniJson.Parse(line.Substring(9)) is Dictionary<string, object> d)) return false;
            p = new Progress
            {
                Pictures = Int(d, "pictures"), Used = Int(d, "used"), Needed = Int(d, "needed"), SpreadMm = Num(d, "spread_mm"),
            };
            return true;
        }

        public static bool TryParseResult(string line, out Result r)
        {
            r = null;
            if (line == null || !line.StartsWith("RESULT ", StringComparison.Ordinal)) return false;
            if (!(MiniJson.Parse(line.Substring(7)) is Dictionary<string, object> d)) return false;
            r = new Result
            {
                Ok = Bool(d, "ok"), Posted = Bool(d, "posted"), Message = Text(d, "message"), Reason = Text(d, "reason"),
                SpreadMm = Num(d, "spread_mm"), FitRmsMm = Num(d, "fit_rms_mm"), Pictures = Int(d, "pictures"), Used = Int(d, "used"),
            };
            if (d.TryGetValue("corners", out object c) && c is List<object> list && list.Count == 4)
            {
                var corners = new Vector3[4];
                bool good = true;
                for (int i = 0; i < 4 && good; i++)
                {
                    if (list[i] is List<object> xyz && xyz.Count >= 3 && xyz[0] is double x && xyz[1] is double y && xyz[2] is double z)
                        corners[i] = new Vector3((float)x, (float)y, (float)z);
                    else good = false;
                }
                if (good) r.Corners = corners;
            }
            if (d.TryGetValue("touch_differs_mm", out object t) && t is Dictionary<string, object> td) r.TouchMaxMm = Num(td, "max");
            if (d.TryGetValue("service", out object s) && s is Dictionary<string, object> sd)
            {
                r.ServiceMessage = Text(sd, "message");
                r.ServiceRmsM = Num(sd, "rms_m");
                r.Pending = Bool(sd, "pending");
            }
            return true;
        }

        // The tablet's line for a finished look
        public static string Line(Result r)
        {
            if (r == null) return MovedLine;
            if (!r.Ok) return r.Message.Length > 0 ? UiCopy.Clean(r.Message) : MovedLine;
            string line = r.Pending ? PendingLine : r.Message.Length > 0 ? UiCopy.Clean(r.Message) : "Board placed by looking.";
            if (!float.IsNaN(r.SpreadMm)) line += $" Spread {r.SpreadMm.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} mm.";
            if (!float.IsNaN(r.TouchMaxMm)) line += $" {(r.TouchMaxMm / 10f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} cm from the corner touch.";
            if (!r.Pending && r.ServiceMessage.Length > 0 && r.ServiceMessage != r.Message) line += " " + UiCopy.Clean(r.ServiceMessage);
            return line;
        }

        public const string PendingLine = "Board found by looking. Read the board to place it in your room.";

        // The tablet's line while it runs
        public static string Running(string status, Progress p)
        {
            string line = string.IsNullOrEmpty(status) ? "Look at the board and keep your head still." : UiCopy.Clean(status);
            if (p == null) return line;
            if (p.Needed > 0) line += $" {p.Used} of {p.Needed} pictures.";
            if (!float.IsNaN(p.SpreadMm)) line += $" Spread {p.SpreadMm:0.0} mm.";
            return line;
        }

        static int Int(Dictionary<string, object> d, string k) => d.TryGetValue(k, out object v) && v is double x ? (int)x : 0;
        static float Num(Dictionary<string, object> d, string k) => d.TryGetValue(k, out object v) && v is double x ? (float)x : float.NaN;
        static bool Bool(Dictionary<string, object> d, string k) => d.TryGetValue(k, out object v) && v is bool b && b;
        static string Text(Dictionary<string, object> d, string k) => d.TryGetValue(k, out object v) && v is string s ? s : "";

        // Runs the tool on a thread of its own
        public sealed class Runner
        {
            readonly object gate = new object();
            volatile bool running;
            Process process;
            string status = "";
            Progress progress;
            Result result;

            public bool Running => running;
            public string Status { get { lock (gate) return status; } }
            public Progress Progress { get { lock (gate) return progress; } }
            public Result Result { get { lock (gate) return result; } }

            public bool Start(float seconds = 3f)
            {
                if (running || !TrackingHub.AllowProcesses || Application.isBatchMode) return false;
                var settings = TrackingSettings.Load(TrackingSettings.DefaultPath);
                string python = TrackingSettings.Resolve(settings.tools_python), script = TrackingSettings.Resolve(settings.board_look_script);
                lock (gate)
                {
                    status = "Look at the board and keep your head still.";
                    progress = null;
                    result = null;
                }
                if (!File.Exists(python) || !File.Exists(script))
                {
                    Finish(new Result { Message = "The board look tool was not found: " + (!File.Exists(python) ? python : script) });
                    return false;
                }
                running = true;
                UnityEngine.Debug.Log("[XRE] Board look: started (" + Path.GetFileName(script) + ").");
                new Thread(() => Run(python, script, seconds)) { IsBackground = true, Name = "Board look" }.Start();
                return true;
            }

            public void Stop()
            {
                try { if (process != null && !process.HasExited) process.Kill(); } catch (Exception) { }
            }

            void Finish(Result r)
            {
                lock (gate)
                {
                    result = r;
                    status = Line(r);
                }
                running = false;
                UnityEngine.Debug.Log("[XRE] Board look: " + Line(r));
            }

            void Run(string python, string script, float seconds)
            {
                Result found = null;
                var errors = new List<string>();
                try
                {
                    var info = new ProcessStartInfo(python, $"-u \"{script}\" --seconds {seconds.ToString(System.Globalization.CultureInfo.InvariantCulture)}")
                    {
                        UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                        WorkingDirectory = Path.GetDirectoryName(script),
                    };
                    info.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
                    using (var p = Process.Start(info))
                    {
                        process = p;
                        p.OutputDataReceived += (_, e) =>
                        {
                            if (string.IsNullOrWhiteSpace(e.Data)) return;
                            string line = e.Data.Trim();
                            if (TryParseResult(line, out var r)) found = r;
                            else if (TryParseProgress(line, out var pr)) lock (gate) progress = pr;
                            else
                            {
                                lock (gate) status = line;
                                UnityEngine.Debug.Log("[XRE] Board look: " + line);
                            }
                        };
                        p.ErrorDataReceived += (_, e) =>
                        {
                            if (string.IsNullOrWhiteSpace(e.Data)) return;
                            lock (errors) { errors.Add(e.Data.Trim()); if (errors.Count > 6) errors.RemoveAt(0); }
                        };
                        p.BeginOutputReadLine();
                        p.BeginErrorReadLine();
                        if (!p.WaitForExit((int)(TimeoutSeconds * 1000)))
                        {
                            try { p.Kill(); } catch (Exception) { }
                            Finish(new Result { Message = "The board look took longer than a minute and was stopped. " + MovedLine });
                            return;
                        }
                        p.WaitForExit();
                    }
                }
                catch (Exception e)
                {
                    Finish(new Result { Message = "The board look did not run: " + e.Message });
                    return;
                }
                finally { process = null; }
                if (errors.Count > 0) UnityEngine.Debug.LogWarning("[XRE] Board look tool's errors:\n" + string.Join("\n", errors));
                Finish(found ?? new Result { Message = errors.Count > 0 ? "The board look ended without a result: " + errors[errors.Count - 1] : MovedLine });
            }
        }
    }
}
