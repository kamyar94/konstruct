using System.Text.RegularExpressions;
using UnityEngine;

namespace XRE.GroupProject
{
    // Words and numbers as the trainee reads them
    public static class UiCopy
    {
        public const string TrainerName = "Lift Trainer";

        const string FileTypes = "py|pyw|cmd|bat|exe|ps1|sh|json|jsonl|txt|csv|log|cfg|ini|yaml|yml|dll";

        static readonly Regex FileAside = new Regex(@"\s*\([^()]*?\b[\w.-]+\.(?:" + FileTypes + @")\b[^()]*\)", RegexOptions.IgnoreCase);
        static readonly Regex WindowsPath = new Regex(@"\s*\b[A-Za-z]:[\\/](?:[^\s,;()]*[^\s,;().])?", RegexOptions.IgnoreCase);
        static readonly Regex FileName = new Regex(@"\s*\b[\w-]+(?:\.[\w-]+)*\.(?:" + FileTypes + @")\b", RegexOptions.IgnoreCase);

        // Where the services are started
        public const string TrackingPage = "on the Cameras and tracking page", MenuServices = "under Status, Services in the main menu";

        public static string ServicesPlace(string s) => ServicesPlace(s, MainMenu.Active != null);

        public static string ServicesPlace(string s, bool menu) =>
            string.IsNullOrEmpty(s) || !menu ? s ?? "" : s.Replace(TrackingPage, MenuServices);

        // A line as the main menu itself shows it
        public static string MenuText(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            foreach (var place in new[] { " " + TrackingPage, " " + MenuServices, " on the main menu", " in the main menu" })
                s = s.Replace(place, "");
            return s;
        }

        public static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = Regex.Replace(s, @"\s*\((?:press |key )[^)]*\)", "", RegexOptions.IgnoreCase);
            s = FileAside.Replace(s, "");
            s = WindowsPath.Replace(s, "");
            s = FileName.Replace(s, "");
            s = Regex.Replace(s, @",?\s*(?:\b(?:placed|from|at|on)\b)?\s*\d{4}-\d{2}-\d{2}(?:[ T]\d{1,2}:\d{2}(?::\d{2})?)?", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\(\s*\)", "");
            s = Regex.Replace(s, @"\s+([;,.)])", "$1");
            s = Regex.Replace(s, @"\(\s+", "(");
            s = Regex.Replace(s, @"\s{2,}", " ");
            return s.Trim();
        }

        // The room line of the home page
        public static string RoomLine(string alignerStatus, bool fromHeadset, float rmsMetres)
        {
            string s = alignerStatus ?? "";
            if (fromHeadset && rmsMetres > 0f && s.StartsWith("Room lined up")) return $"Room lined up with the Kinect, within {rmsMetres * 100f:0.0} cm.";
            if (fromHeadset && rmsMetres > 0f && s.StartsWith("Kinect placement")) return $"Kinect placed from the headset and wands, within {rmsMetres * 100f:0.0} cm.";
            return Clean(s);
        }

        public static string Plural(int n, string one, string many = null) => $"{n} {(n == 1 ? one : many ?? one + "s")}";

        // A live number in steady-width digits
        public static string Live(string s) => $"<mspace=0.6em>{s}</mspace>";

        public static string Degrees(float v) => $"{Mathf.RoundToInt(v)}°";

        // "Built-in · 3 steps" or "By Sam · 1 step"
        public static string TaskMeta(bool builtIn, string author, int steps) =>
            (builtIn ? "Built-in" : string.IsNullOrWhiteSpace(author) ? "Recorded" : "By " + author.Trim()) + " · " + Plural(steps, "step");

        public static UiTone Steady(UiTone previous, float value, System.Func<float, UiTone> toneOf, float margin = 3f)
        {
            var now = toneOf(value);
            if (now == previous) return now;
            return toneOf(value - margin) == now && toneOf(value + margin) == now ? now : previous;
        }

        // A device name as typed on a phone, with the makers' own spelling
        public static string DeviceName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "Camera";
            string s = name.Trim();
            s = Regex.Replace(s, @"(?<![A-Za-z])i\s+phone(?![A-Za-z])", "iphone", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\biphone\b", "iPhone", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\bipad\b", "iPad", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\bpro\s*max\b", "Pro Max", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\b(pro|plus|mini|ultra|galaxy|pixel|samsung|xiaomi|redmi|oneplus)\b",
                m => char.ToUpperInvariant(m.Value[0]) + m.Value.Substring(1).ToLowerInvariant(), RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\bOneplus\b", "OnePlus");
            return s.StartsWith("iP") ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
        }

        // A camera's name short enough for a button
        public static string ShortDeviceName(string name, bool compact = false)
        {
            string s = DeviceName(name);
            if (s.StartsWith("Kinect", System.StringComparison.OrdinalIgnoreCase)) return "Kinect";
            s = Regex.Replace(s, @"^(?:Samsung|Apple|Google|Xiaomi|Motorola)\s+", "", RegexOptions.IgnoreCase);
            string bare = Regex.Replace(s, @"(?:\s+(?:Pro Max|Pro|Plus|Ultra|Max|Mini|Lite|FE|5G))+$", "", RegexOptions.IgnoreCase).Trim();
            if (bare.IndexOf(' ') > 0) s = bare;
            s = Regex.Replace(s, @"\bNote\s+(\d+)\b", "Note$1");
            if (compact) s = Regex.Replace(s, @"^(?:Galaxy|Redmi|Moto)\s+", "", RegexOptions.IgnoreCase);
            s = s.Trim();
            return s.Length > 0 ? s : "Camera";
        }

        public const string HeadsetNotConnected = "Not connected. Wake the headset and connect it to this laptop.";

        public static string HeadsetLine(string vr)
        {
            string s = (vr ?? "").Trim();
            if (s.Length == 0) return "";
            s = Regex.Replace(s, @"^Headset and wands\s*:\s*", "", RegexOptions.IgnoreCase);
            if (Regex.IsMatch(s, @"^(?:not connected|not running|no headset|nothing connected)", RegexOptions.IgnoreCase)) return HeadsetNotConnected;
            s = Clean(s);
            return s.Length > 0 ? char.ToUpperInvariant(s[0]) + s.Substring(1) : "";
        }

        public static Vector2 SpreadRow(int index, int count, float x0 = 48f, float width = 904f, float gap = 16f)
        {
            int n = Mathf.Max(1, count);
            float w = (width - gap * (n - 1)) / n;
            return new Vector2(x0 + index * (w + gap), w);
        }

        // The camera pictures' grid in the area
        public static Rect CameraTile(int index, int count)
        {
            const float x0 = 48f, y0 = 120f, w = 904f, h = 600f, gap = 16f;
            if (count <= 3)
            {
                int n = Mathf.Max(1, count);
                float tw = (w - gap * (n - 1)) / n;
                return new Rect(x0 + index * (tw + gap), y0, tw, h);
            }
            const float cw = 290f, ch = 292f;
            return new Rect(x0 + (index % 3) * (cw + 17f), y0 + (index / 3) * (ch + gap), cw, ch);
        }
    }
}
