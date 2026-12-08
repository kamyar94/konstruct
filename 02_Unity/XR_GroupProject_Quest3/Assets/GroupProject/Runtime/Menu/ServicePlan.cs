using System;
using System.Collections.Generic;
using System.Globalization;

namespace XRE.GroupProject
{
    // The services the trainer uses as the main menu's Services view shows them
    public static class ServicePlan
    {
        // Start all's stages
        public static readonly string[] StageNames = { "SteamVR and the Kinect bridge", "the camera service", "the skeleton service", "the other services" };

        public static bool Shown(string key) => !(HeadsetLinkStatus.Active && (key == "steamvr" || key == "devices"));

        // A stage's name as shown
        public static string StageName(int stage)
        {
            int s = Math.Max(0, Math.Min(stage, StageNames.Length - 1));
            return s == 0 && HeadsetLinkStatus.Active ? "the Kinect bridge" : StageNames[s];
        }

        public static int Stage(string key)
        {
            switch (key)
            {
                case "steamvr":
                case "bridge": return 0;
                case "cameras": return 1;
                case "skeletons": return 2;
                default: return 3;
            }
        }

        public static double StageWait(int stage) => stage == 0 ? 25.0 : stage == 1 ? 20.0 : stage == 2 ? 60.0 : 0.0;

        public static bool Counts(string key) => key != "kinesync" && Shown(key);

        // The services the training cannot do without
        public static bool Required(string key) => (key == "bridge" || key == "skeletons" || key == "devices") && Shown(key);

        // Start all starts only a service with nothing running
        public static bool NeedsStart(TrackingHub.PartState state) => state == TrackingHub.PartState.Stopped;

        // The services to start, stage by stage, in their order within each stage
        public static List<List<string>> StartOrder(IList<(string key, TrackingHub.PartState state)> parts)
        {
            var stages = new List<List<string>>();
            for (int s = 0; s < StageNames.Length; s++)
            {
                var keys = new List<string>();
                if (parts != null)
                    foreach (var (key, state) in parts)
                        if (Stage(key) == s && NeedsStart(state) && Shown(key)) keys.Add(key);
                if (keys.Count > 0) stages.Add(keys);
            }
            return stages;
        }

        public struct Row
        {
            public string Word, Reason;
            public UiTone Tone;
            public bool CanStart, CanStop;
        }

        // One service's row
        public static Row Describe(string key, TrackingHub.PartState state, string check, string note, string detail)
        {
            var r = new Row();
            switch (state)
            {
                case TrackingHub.PartState.Running:
                    r.Word = "Running";
                    r.Tone = UiTone.Safe;
                    r.Reason = !string.IsNullOrWhiteSpace(detail) ? Sentence(UiCopy.Clean(detail)) : string.IsNullOrEmpty(check) ? "Running on this laptop." : "Answering.";
                    r.CanStop = true;
                    break;
                case TrackingHub.PartState.Starting:
                    r.Word = "Starting";
                    r.Tone = UiTone.Caution;
                    r.Reason = "Loading, this can take up to a minute.";
                    break;
                case TrackingHub.PartState.Stopping:
                    r.Word = "Stopping";
                    r.Tone = UiTone.Caution;
                    r.Reason = "";
                    break;
                case TrackingHub.PartState.NotAnswering:
                    r.Word = "Not answering";
                    r.Tone = UiTone.High;
                    r.Reason = "Its window is open but it does not answer.";
                    r.CanStop = true;
                    break;
                default:
                    r.Word = "Stopped";
                    r.Tone = UiTone.Resting;
                    r.Reason = StoppedHint(key);
                    r.CanStart = true;
                    break;
            }
            if (!string.IsNullOrEmpty(note) && state == TrackingHub.PartState.Stopped)
            {
                string why = UiCopy.Clean(note);
                if (why.Length > 0) r.Reason = why;
                r.Tone = UiTone.High;
            }
            return r;
        }

        // What starting a stopped service brings with it, or needs
        static string StoppedHint(string key)
        {
            switch (key)
            {
                case "skeletons": return "Start opens the tunnel to PEQCUFA and the headset reader too.";
                case "devices": return "It answers once SteamVR runs.";
                case "speech": return "Docker Desktop must be open on PEQCUFA.";
                default: return "";
            }
        }

        static string Sentence(string s)
        {
            s = (s ?? "").Trim();
            if (s.Length == 0) return s;
            char last = s[s.Length - 1];
            return last == '.' || last == '!' || last == '?' || last == '…' ? s : s + ".";
        }

        // "5 of 6 running"
        public static string CountLine(IList<(string key, TrackingHub.PartState state)> parts)
        {
            int n = parts != null ? parts.Count : 0, running = 0;
            if (parts != null) foreach (var (_, s) in parts) if (s == TrackingHub.PartState.Running) running++;
            return $"{running} of {n} running";
        }

        // How each service is named in a sentence
        public static string SentenceName(string key)
        {
            switch (key)
            {
                case "bridge": return "the Kinect bridge";
                case "cameras": return "the camera service";
                case "skeletons": return "the skeleton service";
                case "devices": return "the headset and wands reader";
                case "objects": return "the object marker service";
                case "speech": return "Kokoro speech";
                case "steamvr": return "SteamVR";
                case "kinesync": return "Kinesync";
                default: return "the " + key + " service";
            }
        }

        // The summary
        public static string Sentence(IList<(string key, TrackingHub.PartState state)> parts)
        {
            if (parts == null || parts.Count == 0) return "No service is set up.";
            var kinds = new[]
            {
                (TrackingHub.PartState.NotAnswering, "not answering"), (TrackingHub.PartState.Stopped, "stopped"),
                (TrackingHub.PartState.Starting, "starting"), (TrackingHub.PartState.Stopping, "stopping"),
            };
            string first = "";
            var rest = new List<string>();
            foreach (var (kind, word) in kinds)
            {
                var names = new List<string>();
                foreach (var (key, st) in parts) if (st == kind) names.Add(SentenceName(key));
                if (names.Count == 0) continue;
                if (first.Length == 0)
                {
                    first = names.Count >= 3 ? $"{names.Count} services are {word}"
                        : string.Join(" and ", names) + (names.Count == 1 ? " is " : " are ") + word;
                    first = char.ToUpperInvariant(first[0]) + first.Substring(1) + ".";
                }
                else rest.Add($"{names.Count} {word}");
            }
            if (first.Length == 0) return "Everything is running.";
            return rest.Count == 0 ? first : first + " " + string.Join(", ", rest) + ".";
        }

        // The host and port of an address, or ""
        public static string Address(string check)
        {
            if (string.IsNullOrEmpty(check)) return "";
            try
            {
                var u = new Uri(check);
                return u.IsDefaultPort ? u.Host : u.Host + ":" + u.Port.ToString(CultureInfo.InvariantCulture);
            }
            catch (UriFormatException)
            {
                return "";
            }
        }

        // The services stopped among those the training needs
        public static List<string> RequiredStopped(IList<(string key, TrackingHub.PartState state)> parts)
        {
            var list = new List<string>();
            if (parts != null) foreach (var (key, s) in parts) if (Required(key) && s == TrackingHub.PartState.Stopped) list.Add(key);
            return list;
        }
    }
}
