using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // Frame times of the AR scene in the log
    public sealed class ArFrameTiming : MonoBehaviour
    {
        sealed class Series
        {
            public readonly List<float> Interval = new List<float>(), Cpu = new List<float>(), Gpu = new List<float>(), Ours = new List<float>();
            public int Long;

            public void Clear()
            {
                Interval.Clear();
                Cpu.Clear();
                Gpu.Clear();
                Ours.Clear();
                Long = 0;
            }
        }

        ArSettings settings;
        PassthroughView view;
        readonly Series on = new Series(), off = new Series();
        readonly FrameTiming[] timings = new FrameTiming[1];
        float nextLog, refresh = 90f;
        bool timingOn;

        // The last report, for the tablet's status and the tests
        public string Last { get; private set; } = "";

        public void Init(ArSettings s, PassthroughView v)
        {
            settings = s;
            view = v;
        }

        void Start()
        {
            timingOn = FrameTimingManager.IsFeatureEnabled();
            var displays = new List<UnityEngine.XR.XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(displays);
            foreach (var d in displays)
                if (d.running && d.TryGetDisplayRefreshRate(out float rate) && rate > 30f) refresh = rate;
            nextLog = Time.unscaledTime + Mathf.Max(2f, settings != null ? settings.timing_log_seconds : 10f);
        }

        void Update()
        {
            if (settings == null || settings.timing_log_seconds <= 0f) return;
            bool shown = view != null && view.Showing && !view.Suppressed;
            var s = shown ? on : off;
            float ms = Time.unscaledDeltaTime * 1000f;
            s.Interval.Add(ms);
            float budget = 1000f / refresh;
            if (ms > budget * 1.5f) s.Long++;
            if (view != null) s.Ours.Add(view.MainThreadMs);
            if (timingOn)
            {
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timings) > 0)
                {
                    s.Cpu.Add((float)timings[0].cpuMainThreadFrameTime);
                    s.Gpu.Add((float)timings[0].gpuFrameTime);
                }
            }
            if (Time.unscaledTime < nextLog) return;
            nextLog = Time.unscaledTime + settings.timing_log_seconds;
            Last = $"AR frame times over {settings.timing_log_seconds:0} s: room shown {Report(on, budget)}; room not shown {Report(off, budget)}.";
            Debug.Log("[XRE] " + Last);
            on.Clear();
            off.Clear();
        }

        static string Report(Series s, float budget)
        {
            if (s.Interval.Count == 0) return "no frames";
            string text = $"{s.Interval.Count} frames, {Median(s.Interval):0.0} ms apart (95% within {Percentile(s.Interval, 0.95f):0.0}; {s.Long} over {budget * 1.5f:0.0})";
            if (s.Cpu.Count > 0) text += $", main thread {Median(s.Cpu):0.0} ms (95% {Percentile(s.Cpu, 0.95f):0.0}), graphics {Median(s.Gpu):0.0} ms";
            if (s.Ours.Count > 0) text += $", pass-through {Median(s.Ours):0.00} ms (95% {Percentile(s.Ours, 0.95f):0.00})";
            return text;
        }

        public static float Median(List<float> v) => Percentile(v, 0.5f);

        public static float Percentile(List<float> v, float p)
        {
            if (v.Count == 0) return 0f;
            var a = v.ToArray();
            System.Array.Sort(a);
            return a[Mathf.Clamp(Mathf.RoundToInt(p * (a.Length - 1)), 0, a.Length - 1)];
        }
    }
}
