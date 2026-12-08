using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace XRE.GroupProject
{
    // Calibrate's "Align with the box", in plain numbers so it runs without a scene
    public sealed class AlignAnswer
    {
        public sealed class Cam
        {
            public int Index;
            public string Name = "";
            public bool Seen;
            public float OffsetCm = -1f, Px;
            public int[] Codes = new int[0];
        }

        public sealed class Spot
        {
            public int N, Cameras, Reads;
            public string Height = "floor";
        }

        public bool Ok, Still, Measured;
        public float AgreeCm = -1f;
        public string Message = "", Reach = "";
        // The service's own "Align" rule, when it gives it
        public bool Disagree, HasDisagree;
        public readonly List<Cam> Cameras = new List<Cam>();
        public readonly List<Spot> Spots = new List<Spot>();
        public bool RefineOn, RefineAtLimit;
        public bool RefineApplies = true;
        public string RefineLast = "", RefineState = "", RefineText = "", RefineMode = "";
        public float RefineCm = -1f;

        public int SeenCount => Cameras.Count(c => c.Seen);

        public static AlignAnswer Parse(string json)
        {
            if (!(MiniJson.Parse(json) is Dictionary<string, object> root)) return null;
            var a = new AlignAnswer { Ok = !root.ContainsKey("ok") || Bool(root, "ok"), Still = Bool(root, "still"), Measured = Bool(root, "measured") };
            a.AgreeCm = root.ContainsKey("agree_cm") ? AlignJson.Num(root, "agree_cm") : -1f;
            a.Message = AlignJson.Str(root, "message");
            a.Reach = AlignJson.Str(root, "reach");
            a.HasDisagree = root.ContainsKey("disagree");
            a.Disagree = Bool(root, "disagree");
            if (root.TryGetValue("cameras", out object c) && c is List<object> cams)
                foreach (var o in cams)
                    if (o is Dictionary<string, object> cam)
                        a.Cameras.Add(new Cam
                        {
                            Index = (int)AlignJson.Num(cam, "index"), Name = AlignJson.Str(cam, "name"), Seen = Bool(cam, "seen"),
                            OffsetCm = cam.ContainsKey("offset_cm") ? AlignJson.Num(cam, "offset_cm") : -1f, Px = AlignJson.Num(cam, "px"), Codes = AlignJson.Ints(cam, "codes"),
                        });
            if (root.TryGetValue("spots", out object s) && s is List<object> spots)
                foreach (var o in spots)
                    if (o is Dictionary<string, object> spot)
                        a.Spots.Add(new Spot { N = (int)AlignJson.Num(spot, "n"), Cameras = (int)AlignJson.Num(spot, "cameras"), Reads = (int)AlignJson.Num(spot, "reads"), Height = AlignJson.Str(spot, "height") });
            ReadRefine(root, a);
            return a;
        }

        // The refinement's block, in /align or in /status
        public static void ReadRefine(Dictionary<string, object> root, AlignAnswer into)
        {
            if (!(root.TryGetValue("refine", out object r) && r is Dictionary<string, object> refine)) return;
            into.RefineOn = Bool(refine, "on");
            into.RefineMode = AlignJson.Str(refine, "mode");
            into.RefineApplies = !refine.ContainsKey("applies") || Bool(refine, "applies");
            into.RefineAtLimit = Bool(refine, "at_limit") || AlignJson.Str(refine, "state") == "at limit";
            into.RefineState = AlignJson.Str(refine, "state");
            into.RefineText = AlignJson.Str(refine, "text");
            into.RefineLast = AlignJson.Str(refine, "last");
            into.RefineCm = refine.ContainsKey("cm") ? AlignJson.Num(refine, "cm") : -1f;
        }

        internal static bool Bool(Dictionary<string, object> d, string key) => d.TryGetValue(key, out object o) && o is bool b && b;
    }

    public sealed class SolveAnswer
    {
        public sealed class Cam
        {
            public int Index;
            public string Name = "";
            public float BeforeCm = -1f, AfterCm = -1f;
        }

        public bool Ok, Better;
        public float AgreeCm = -1f;
        public string Message = "";
        public readonly List<Cam> Cameras = new List<Cam>();

        public static SolveAnswer Parse(string json)
        {
            if (!(MiniJson.Parse(json) is Dictionary<string, object> root)) return null;
            var a = new SolveAnswer { Ok = !root.ContainsKey("ok") || AlignAnswer.Bool(root, "ok"), Message = AlignJson.Str(root, "message") };
            a.AgreeCm = root.ContainsKey("agree_cm") ? AlignJson.Num(root, "agree_cm") : -1f;
            if (root.TryGetValue("cameras", out object c) && c is List<object> cams)
                foreach (var o in cams)
                    if (o is Dictionary<string, object> cam)
                        a.Cameras.Add(new Cam { Index = (int)AlignJson.Num(cam, "index"), Name = AlignJson.Str(cam, "name"), BeforeCm = AlignJson.Num(cam, "before_cm"), AfterCm = AlignJson.Num(cam, "after_cm") });
            a.Better = AlignAnswer.Bool(root, "better") && a.Cameras.All(x => x.AfterCm <= x.BeforeCm + 1e-4f);
            return a;
        }
    }

    public static class AlignRules
    {
        public const string Tab = "Align with the box";
        // Up to 1 cm is safe
        public const float SafeCm = 1f, SidebarCm = 2f;
        public const float HoldSeconds = 3f;
        public const int SpotCount = 4, SolveFrom = 3, MinCameras = 2;
        public const float SpotsApartM = 1f, ClearM = 0.3f, StandHalfM = 0.2f;

        public const string NeedsBoxWords = "Align needs a registered Box with its markers fitted.";

        // The needs-a-Box card's line
        public static string NeedsLine(string name, bool registered, IList<int> toFit)
        {
            if (!registered || string.IsNullOrEmpty(name)) return "Register it on Real objects and fit its markers.";
            if (toFit == null || toFit.Count == 0) return $"{name}: fit its markers on Real objects.";
            string list = toFit.Count == 1 ? toFit[0].ToString() : string.Join(", ", toFit.Take(toFit.Count - 1)) + " and " + toFit[toFit.Count - 1];
            return $"{name}: fit {list} on Real objects, or skip {(toFit.Count == 1 ? "it" : "them")}.";
        }
        public const string SpotsLine = "Four places at least 1 m apart, each seen by two cameras or more.";
        public const string SolveLine = "Solve works from 3 spots; 4 is better.";
        public const string NotBetterWords = "Not better than now for every camera.";
        public const string NoSpotsWords = "No place is seen by two cameras with the Box clear of the boundary and STAND.";
        public const string Line = "Put the Box in four places so every camera agrees on it.";

        static string Cm(float cm) => cm.ToString("0.0", CultureInfo.InvariantCulture);

        // The header chip
        public static (string word, UiTone tone) AgreeChip(bool measured, float agreeCm) =>
            !measured || agreeCm < 0f ? ("Not aligned yet", UiTone.Resting)
            : ($"Agree within {Cm(agreeCm)} cm", agreeCm <= SafeCm + 1e-4f ? UiTone.Safe : UiTone.Caution);

        // A tile's chip
        public static (string word, UiTone tone) OffsetChip(bool seen, float offsetCm) =>
            !seen || offsetCm < 0f ? ("Not in view", UiTone.Resting) : ($"{Cm(offsetCm)} cm off", offsetCm <= SafeCm + 1e-4f ? UiTone.Safe : UiTone.Caution);

        public static bool SidebarAlign(AlignAnswer a) =>
            a != null && (a.HasDisagree ? a.Disagree : a.Measured && a.Still && a.AgreeCm > SidebarCm);

        // The refinement's chip
        public static (string word, UiTone tone) RefineChip(AlignAnswer a) =>
            a == null || !a.RefineOn || a.RefineMode == "off" ? ("Off", UiTone.Resting)
            : !a.RefineApplies ? ("Reported, not applied", UiTone.Resting)
            : a.RefineAtLimit ? ("At its limit", UiTone.Caution) : ("Refining", UiTone.Resting);

        // The progress card's line from the service when it cannot say how the Box is
        public static string ServiceLine(AlignAnswer a) =>
            a == null ? null : a.Reach.Length > 0 ? a.Reach : !a.Ok && a.Message.Length > 0 ? a.Message : null;

        public static bool CanSolve(int done) => done >= SolveFrom;

        public const string UsedWords = "The new placements are in use.";

        // Why a call to the skeleton service got no answer it could read
        public static string ShortError(long code) => code == 404 ? "it has no align step yet." : code > 0 ? $"error {code}." : "no answer.";

        // POST /align/use's answer
        public static (bool written, string words) UseResult(bool answered, long code, string text)
        {
            var root = string.IsNullOrEmpty(text) ? null : MiniJson.Parse(text) as Dictionary<string, object>;
            string said = root != null ? AlignJson.Str(root, "message") : "";
            if (answered && (root == null || !root.ContainsKey("ok") || AlignAnswer.Bool(root, "ok"))) return (true, UsedWords);
            if (said.Length > 0) return (false, said);
            return (false, answered ? "The placements were not written." : "The placements were not written: " + ShortError(code));
        }

        // "Reads 122, 123 and 126 · 31 px"
        public static string Footer(int[] codes, float px)
        {
            if (codes == null || codes.Length == 0) return "";
            string list = codes.Length == 1 ? codes[0].ToString() : string.Join(", ", codes.Take(codes.Length - 1)) + " and " + codes[codes.Length - 1];
            return "Reads " + list + (px > 0f ? $" · {Mathf.RoundToInt(px)} px" : "");
        }

        // The progress card's status line
        public const string NotSeenWords = "Not seen: bring the Box into the cameras' view.";
        public const string OneCameraWords = "Seen by only 1 camera: a spot needs two.";
        public const string MovingWords = "Moving: hold it still.";

        public static (string line, UiTone tone) Status(bool seen, bool still, int cameras)
        {
            if (!seen || cameras <= 0) return (NotSeenWords, UiTone.Caution);
            if (cameras < MinCameras) return (OneCameraWords, UiTone.Caution);
            if (!still) return (MovingWords, UiTone.Resting);
            return ($"Seen by {cameras} cameras · still", UiTone.Safe);
        }

        // A tile's chip
        public const string NoMarkersWords = "No markers read";

        public static (string word, UiTone tone) TileChip(bool counted, float offsetCm, int codes, bool picture, string state, int boxReads, bool boxInPicture = false)
        {
            if (counted) return offsetCm >= 0f ? OffsetChip(true, offsetCm) : PlaceGuide.MarkersChip(codes);
            if (!picture) return ("No picture", UiTone.Caution);
            if (state == "calibrating") return ("Calibrating", UiTone.Caution);
            if (boxReads > 0) return ("Not counted", UiTone.Caution);
            if (boxInPicture) return (NoMarkersWords, UiTone.Caution);
            return ("Not in view", UiTone.Resting);
        }

        // Whether the Box lies in a camera's picture
        public static bool InPicture(float[] uv, float w, float h)
        {
            if (uv == null || uv.Length < 16 || w <= 0f || h <= 0f) return false;
            float x = 0f, y = 0f;
            for (int k = 0; k < 8; k++)
            {
                x += uv[2 * k];
                y += uv[2 * k + 1];
            }
            x /= 8f;
            y /= 8f;
            return x >= 0f && x <= w && y >= 0f && y <= h;
        }

        // The log's line for a spot not taken
        public static string WhyNotLine(int spot, int count, string status, IEnumerable<(string name, string chip, int[] codes)> cameras, bool still, int seenBy)
        {
            var parts = new List<string>();
            foreach (var c in cameras)
                parts.Add(c.name + ": " + c.chip.ToLowerInvariant() + (c.codes != null && c.codes.Length > 0 ? ", reads " + string.Join(" ", c.codes) : ""));
            return $"Align, spot {spot} of {count} not taken: {status} {string.Join("; ", parts)}. Skeleton service: seen by {seenBy}, {(still ? "still" : "not still")}.";
        }

        public static bool Chest(int n, int count) => n == count && count >= SpotCount;

        public static string Instruction(int n, int count) =>
            Chest(n, count) ? $"Hold the Box still at chest height on spot {n}." : $"Put the Box on spot {n}, then step back.";

        public static string How(int n, int count) => Chest(n, count) ? "Held at chest height" : "On the floor";

        public static string DoneChip(int cameras, int reads) => $"Done · {cameras} {(cameras == 1 ? "camera" : "cameras")}, {reads} {(reads == 1 ? "read" : "reads")}";

        // After a solve
        public static (string chip, UiTone tone, string line, bool usePrimary) Solved(SolveAnswer s)
        {
            if (s == null || !s.Ok) return ("Not solved", UiTone.Caution, s != null && s.Message.Length > 0 ? s.Message : "The solve did not finish.", false);
            bool safe = s.Better && s.AgreeCm >= 0f && s.AgreeCm <= SafeCm + 1e-4f;
            string chip = s.AgreeCm >= 0f ? $"Within {Cm(s.AgreeCm)} cm" : "Solved";
            return (chip, safe ? UiTone.Safe : UiTone.Caution, s.Better ? "How far each camera put the Box from the others:" : NotBetterWords, s.Better);
        }

        public static string Before(float cm) => $"{Cm(cm)} cm before";
        public static (string word, UiTone tone) After(float cm) => ($"{Cm(cm)} cm now", cm <= SafeCm + 1e-4f ? UiTone.Safe : UiTone.Caution);

        // The refinement's line
        public static string RefineLine(AlignAnswer a)
        {
            const string head = "When the Box is still and seen by two cameras, the placements are refined a little.";
            if (a != null && a.RefineOn && !a.RefineApplies)
                return a.RefineText.Length > 0 ? a.RefineText : "When the Box is still and seen by two cameras, a small refinement is worked out and reported. It is not applied.";
            if (a == null || string.IsNullOrEmpty(a.RefineLast)) return head;
            string clock = DateTime.TryParse(a.RefineLast, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t.ToString("HH:mm", CultureInfo.InvariantCulture) : a.RefineLast;
            return head + $" Last: {clock}" + (a.RefineCm >= 0f ? $", {Cm(a.RefineCm)} cm." : ".");
        }

        public sealed class SpotPlan
        {
            public readonly List<Vector2> Spots = new List<Vector2>();
            public readonly List<bool> Chest = new List<bool>();
            public int Floor;
            public string Why = "";
        }

        public static readonly (float apart, float clear)[] Levels = { (SpotsApartM, ClearM), (0.7f, 0.15f), (0.5f, 0.05f) };

        public const string TooSmallWords = "Only 1 place fits in this room, so Solve (3 spots) cannot run. Turn a camera to see more floor, or draw a larger boundary.";

        public static SpotPlan PlanSpots(BoxPlacementView.Grid g, IList<Vector2> boundary, Vector2? stand, float footRadius)
        {
            var plan = new SpotPlan();
            List<Vector2> floor = null, three = null;
            foreach (var (apart, clear) in Levels)
            {
                var s = ChooseSpots(g, boundary, stand, footRadius, SpotCount, apart, clear);
                if (s.Count >= SpotCount) { floor = s; break; }
                if (three == null && s.Count >= SolveFrom) three = s;
                if (floor == null || s.Count > floor.Count) floor = s;
            }
            if (floor.Count < SpotCount && three != null) floor = three;
            plan.Floor = floor.Count;
            foreach (var p in floor)
            {
                plan.Spots.Add(p);
                plan.Chest.Add(false);
            }
            if (plan.Spots.Count >= SpotCount) plan.Chest[SpotCount - 1] = true;
            else if (plan.Spots.Count >= 1)
            {
                plan.Spots.Add(plan.Spots[0]);
                plan.Chest.Add(true);
            }
            if (plan.Spots.Count < SolveFrom) plan.Why = plan.Floor == 0 ? NoSpotsWords : TooSmallWords;
            return plan;
        }

        // The spots, from /placement's coverage map
        public static List<Vector2> ChooseSpots(BoxPlacementView.Grid g, IList<Vector2> boundary, Vector2? stand, float footRadius, int count = SpotCount,
            float apart = SpotsApartM, float clear = ClearM)
        {
            var chosen = new List<Vector2>();
            if (g == null || !g.Known || count <= 0) return chosen;
            var candidates = new List<(Vector2 p, int cams)>();
            bool bounded = boundary != null && boundary.Count >= 3;
            for (int row = 0; row < g.Rows; row++)
                for (int col = 0; col < g.Cols; col++)
                {
                    int n = g.At(col, row);
                    if (n < MinCameras) continue;
                    var p = new Vector2(g.X0 + (col + 0.5f) * g.CellM, g.Y0 + (row + 0.5f) * g.CellM);
                    if (bounded && (!Inside(boundary, p) || EdgeDistance(boundary, p) < clear + footRadius)) continue;
                    if (stand.HasValue && StandClearance(stand.Value, p) < clear + footRadius) continue;
                    candidates.Add((p, n));
                }
            if (candidates.Count == 0) return chosen;
            Vector2 middle = Vector2.zero;
            foreach (var c in candidates) middle += c.p;
            middle /= candidates.Count;
            int most = candidates.Max(c => c.cams);
            chosen.Add(candidates.Where(c => c.cams == most).OrderBy(c => (c.p - middle).sqrMagnitude).First().p);
            while (chosen.Count < count)
            {
                float bestScore = float.NegativeInfinity;
                Vector2? best = null;
                foreach (var c in candidates)
                {
                    float near = chosen.Min(q => (q - c.p).magnitude);
                    if (near < apart - 1e-4f) continue;
                    float score = Mathf.Min(near, 3f) + 0.25f * c.cams;
                    if (score > bestScore) { bestScore = score; best = c.p; }
                }
                if (!best.HasValue) break;
                chosen.Add(best.Value);
            }
            return chosen;
        }

        // How far a point is from STAND's square
        public static float StandClearance(Vector2 stand, Vector2 p)
        {
            Vector2 d = new Vector2(Mathf.Max(0f, Mathf.Abs(p.x - stand.x) - StandHalfM), Mathf.Max(0f, Mathf.Abs(p.y - stand.y) - StandHalfM));
            return d.magnitude;
        }

        public static bool Inside(IList<Vector2> poly, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y) && p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            return inside;
        }

        public static float EdgeDistance(IList<Vector2> poly, Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                Vector2 a = poly[j], b = poly[i], ab = b - a;
                float t = ab.sqrMagnitude > 1e-9f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                best = Mathf.Min(best, (a + ab * t - p).magnitude);
            }
            return best;
        }
    }

    // The 3-second hold
    public sealed class HoldRing
    {
        public float Seconds { get; private set; }
        public float Progress => Mathf.Clamp01(Seconds / AlignRules.HoldSeconds);
        public bool Full => Seconds >= AlignRules.HoldSeconds - 1e-4f;

        public bool Step(float dt, bool still, int cameras)
        {
            bool was = Full;
            if (still && cameras >= AlignRules.MinCameras) Seconds = Mathf.Min(AlignRules.HoldSeconds, Seconds + Mathf.Max(0f, dt));
            else Seconds = 0f;
            return Full && !was;
        }

        public void Empty() => Seconds = 0f;
    }

    // The spots' progress
    public sealed class AlignSession
    {
        public readonly List<Vector2> Spots = new List<Vector2>();
        readonly List<bool> chest = new List<bool>();
        readonly Dictionary<int, (int cameras, int reads)> done = new Dictionary<int, (int, int)>();
        public int Now { get; private set; }
        public string Why { get; private set; } = "";
        public int Count => Spots.Count;
        public int DoneCount => done.Count;
        public bool CanSolve => AlignRules.CanSolve(DoneCount);
        public bool AllDone => Count > 0 && DoneCount >= Count;

        // Spots on the floor, the last of four held at chest height
        public void SetSpots(IList<Vector2> spots)
        {
            var plan = new AlignRules.SpotPlan();
            foreach (var p in spots ?? new Vector2[0])
            {
                plan.Spots.Add(p);
                plan.Chest.Add(false);
            }
            for (int i = 0; i < plan.Chest.Count; i++) plan.Chest[i] = AlignRules.Chest(i + 1, plan.Spots.Count);
            SetPlan(plan);
        }

        public void SetPlan(AlignRules.SpotPlan plan)
        {
            Spots.Clear();
            chest.Clear();
            if (plan != null)
            {
                Spots.AddRange(plan.Spots);
                chest.AddRange(plan.Chest);
            }
            Why = plan != null ? plan.Why : "";
            done.Clear();
            Now = Count > 0 ? 1 : 0;
        }

        // Whether spot n is the Box held at chest height, and the floor spot it is held over
        public bool Chest(int n) => n >= 1 && n <= chest.Count && chest[n - 1];

        public int Over(int n)
        {
            if (!Chest(n)) return 0;
            for (int k = 1; k < n; k++)
                if (!Chest(k) && (Spots[k - 1] - Spots[n - 1]).sqrMagnitude < 1e-4f) return k;
            return 0;
        }

        // What to do at spot n
        public string Instruction(int n)
        {
            if (!Chest(n)) return $"Put the Box on spot {n}, then step back.";
            int over = Over(n);
            return over > 0 ? $"Hold the Box still at chest height over spot {over}." : $"Hold the Box still at chest height on spot {n}.";
        }

        public string How(int n) => Chest(n) ? "Held at chest height" : "On the floor";

        public string DoneLine => CanSolve ? "All the spots are done: press Solve." : Why.Length > 0 ? Why : $"Solve needs {AlignRules.SolveFrom} spots.";

        public bool IsDone(int n) => done.ContainsKey(n);
        public (int cameras, int reads) Reads(int n) => done.TryGetValue(n, out var r) ? r : (0, 0);

        // Spot n kept
        public void Mark(int n, int cameras, int reads)
        {
            if (n < 1 || n > Count) return;
            done[n] = (cameras, reads);
            Now = 0;
            for (int i = 1; i <= Count; i++)
            {
                int k = (n - 1 + i) % Count + 1;
                if (!done.ContainsKey(k)) { Now = k; break; }
            }
        }

        public void Again(int n)
        {
            if (n < 1 || n > Count) return;
            done.Remove(n);
            Now = n;
        }

        public void Reset()
        {
            done.Clear();
            Now = Count > 0 ? 1 : 0;
        }
    }

    // Reading MiniJson's dictionaries
    static class AlignJson
    {
        public static float D(object o) => o is double d ? (float)d : o is long l ? l : o is int i ? i : 0f;
        public static float Num(Dictionary<string, object> d, string key) => d.TryGetValue(key, out object o) ? D(o) : 0f;
        public static string Str(Dictionary<string, object> d, string key) => d.TryGetValue(key, out object o) && o is string s ? s : "";
        public static int[] Ints(Dictionary<string, object> d, string key)
        {
            if (!(d.TryGetValue(key, out object o) && o is List<object> l)) return new int[0];
            var a = new int[l.Count];
            for (int i = 0; i < l.Count; i++) a[i] = (int)D(l[i]);
            return a;
        }
    }
}
