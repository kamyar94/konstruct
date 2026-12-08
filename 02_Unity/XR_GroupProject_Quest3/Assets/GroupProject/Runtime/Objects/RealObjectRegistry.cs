using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace XRE.GroupProject
{
    // How a registered real object is currently seen, for the main menu's list
    public struct RealObjectState
    {
        public bool Tracked, Held, Seen, Carried;
        public int Cameras, MarkersSeen;
        public float AgeS;
        public string Line;
        public UiTone Tone;
    }

    // Registry of real objects registered before training; teaching offers only these
    public static class RealObjectRegistry
    {
        public static List<ObjectSpec> Registered(string path = null)
        {
            try
            {
                return ObjectStore.Load(path).objects.Where(IsRegistered).ToList();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] Registered objects not read: " + e.Message);
                return new List<ObjectSpec>();
            }
        }

        public static bool IsRegistered(ObjectSpec o) => o != null && o.matched && o.markers != null && o.markers.Count > 0 && string.IsNullOrEmpty(o.retired)
            && string.IsNullOrEmpty(o.removed);

        public static bool IsRegistered(string id, string path = null) => Registered(path).Any(o => o.id == id);

        public static bool AllFitted(ObjectSpec o) => o?.markers != null && o.markers.Any(m => !Skipped(o, m.id) && !string.IsNullOrEmpty(m.touched))
            && o.markers.All(m => Skipped(o, m.id) || !string.IsNullOrEmpty(m.touched));

        public static bool Skipped(ObjectSpec o, int id) => o?.skipped != null && o.skipped.Contains(id);

        // Its markers no fit placed and not skipped
        public static List<int> ToFit(ObjectSpec o) => o?.markers == null || !o.markers.Any(m => !string.IsNullOrEmpty(m.touched)) ? new List<int>()
            : o.markers.Where(m => string.IsNullOrEmpty(m.touched) && !Skipped(o, m.id)).Select(m => m.id).OrderBy(i => i).ToList();

        public static ObjectSpec SetSkipped(string id, int code, bool skip, string path = null)
        {
            var o = ObjectStore.Load(path).objects.FirstOrDefault(x => x.id == id);
            if (o == null) return null;
            o.skipped ??= new List<int>();
            if (skip && !o.skipped.Contains(code)) o.skipped.Add(code);
            if (!skip) o.skipped.Remove(code);
            o.skipped.Sort();
            ObjectStore.Put(o, path);
            ObjectService.Reload();
            return o;
        }

        // Keeps the marker service reading while the list is shown
        public static void Watch()
        {
            ObjectService.Want();
            if (!ObjectService.Answering && TrackingHub.AllowProcesses) ObjectService.EnsureRunning();
        }

        // Remove on Real objects
        public static bool Remove(string id, string path = null)
        {
            if (!Registered(path).Any(o => o.id == id)) return false;
            ObjectStore.MarkRemoved(id, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), path);
            string real = Path.GetFullPath(Path.Combine(ProjectPaths.Root, "05_Data", "Objects", "objects.json"));
            if (string.Equals(Path.GetFullPath(path ?? ObjectStore.FilePath), real, StringComparison.OrdinalIgnoreCase) || KeptPlace.OverridePath != null)
                KeptPlace.Drop(id);
            ObjectService.Reload();
            return true;
        }

        public static bool IsRemoved(ObjectSpec o) => o != null && !string.IsNullOrEmpty(o.removed) && string.IsNullOrEmpty(o.retired)
            && o.markers != null && o.markers.Count > 0;

        // The removed objects Restore can bring back, the most recently removed first
        public static List<ObjectSpec> Removed(string path = null)
        {
            try
            {
                return ObjectStore.Load(path).objects.Where(IsRemoved).OrderByDescending(o => o.removed, StringComparer.Ordinal).ToList();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] Removed objects not read: " + e.Message);
                return new List<ObjectSpec>();
            }
        }

        public static string Restore(string id, string path = null)
        {
            var f = ObjectStore.Load(path);
            var o = f.objects.FirstOrDefault(x => x.id == id && IsRemoved(x));
            if (o == null) return null;
            var codes = new HashSet<int>(o.markers.Select(m => m.id));
            if (f.objects.Any(x => x.id != id && IsRegistered(x) && x.markers.Any(m => codes.Contains(m.id)))) return null;
            var names = new HashSet<string>(f.objects.Where(x => x.id != id && IsRegistered(x)).Select(x => (x.name ?? "").Trim()), StringComparer.OrdinalIgnoreCase);
            string name = (o.name ?? "").Trim();
            if (names.Contains(name))
            {
                int n = 2;
                while (names.Contains($"{name} {n}")) n++;
                o.name = $"{name} {n}";
            }
            o.removed = "";
            ObjectStore.Save(f, path);
            ObjectService.Reload();
            return o.name;
        }

        // The saved lessons whose recorded steps use the object, by title
        public static List<string> LessonsUsing(string id)
        {
            var titles = new List<string>();
            try
            {
                string root = TutorialStore.TutorialsRoot;
                if (string.IsNullOrEmpty(id) || !Directory.Exists(root)) return titles;
                foreach (string dir in Directory.GetDirectories(root).OrderBy(d => d, StringComparer.Ordinal))
                {
                    string objects = TutorialObjectsFile.PathOf(dir);
                    if (!File.Exists(objects)) continue;
                    var f = JsonUtility.FromJson<TutorialObjectsFile>(File.ReadAllText(objects));
                    if (f?.steps == null || !f.steps.Any(s => s?.objects != null && s.objects.Any(o => o != null && o.id == id))) continue;
                    string json = Path.Combine(dir, "tutorial.json");
                    var t = File.Exists(json) ? JsonUtility.FromJson<Tutorial>(File.ReadAllText(json)) : null;
                    titles.Add(t != null && !string.IsNullOrWhiteSpace(t.title) ? t.title.Trim() : Path.GetFileName(dir));
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] Lessons not read: " + e.Message);
            }
            return titles;
        }

        // "Box lift from the floor uses it.", "2 lessons use it
        public static string LessonsLine(IList<string> titles) => titles == null || titles.Count == 0 ? ""
            : titles.Count == 1 ? $"{titles[0]} uses it." : $"{titles.Count} lessons use it: {Join(titles)}.";

        public static string LastFit(ObjectSpec o) => o?.markers == null ? ""
            : o.markers.Select(m => m.touched ?? "").Where(t => t.Length > 0).OrderByDescending(t => t, StringComparer.Ordinal).FirstOrDefault() ?? "";

        public static string When(string stamp)
        {
            return DateTime.TryParseExact(stamp ?? "", "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)
                ? t.ToString("d MMM, HH:mm", CultureInfo.InvariantCulture) : stamp ?? "";
        }

        public static string Clock(string stamp) => stamp != null && stamp.Length >= 16 ? stamp.Substring(11, 5) : stamp ?? "";

        // What Restore says
        public static string RestoredLine(string before, ObjectSpec back)
        {
            if (back == null) return "";
            if (!string.Equals((before ?? "").Trim(), (back.name ?? "").Trim(), StringComparison.Ordinal))
                return $"{before} is back as {back.name}: the name was in use.";
            string fit = LastFit(back);
            return fit.Length > 0 ? $"{back.name} is back, with its fit from {When(fit)}. Show it to the cameras to check the fit."
                : $"{back.name} is back. Show it to the cameras to check the fit.";
        }

        // Its markers' codes as the cards say them
        public static string CodesLine(ObjectSpec o) => o?.markers == null || o.markers.Count == 0 ? "" : Codes(o.markers.Select(m => m.id));

        public static bool RetireReplaced(string id, string path = null)
        {
            var f = ObjectStore.Load(path);
            var o = f.objects.FirstOrDefault(x => x.id == id && IsRemoved(x));
            if (o == null) return false;
            o.retired = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            ObjectStore.Save(f, path);
            return true;
        }

        // The removed object whose stickers carry the most of these codes, or null
        public static ObjectSpec RemovedOwner(IEnumerable<int> codes, string path = null)
        {
            var ids = new HashSet<int>(codes ?? Enumerable.Empty<int>());
            return Removed(path).Where(o => o.markers.Any(m => ids.Contains(m.id)))
                .OrderByDescending(o => o.markers.Count(m => ids.Contains(m.id))).FirstOrDefault();
        }

        public static RealObjectState StateOf(ObjectSpec spec) => StateFrom(spec, ObjectService.Answering && TrainingObjects.ServiceFresh ? ObjectService.Find(spec.id) : null, ObjectService.Answering);

        public static RealObjectState StateFrom(ObjectSpec spec, TrackedObjectState s, bool answering)
        {
            var r = new RealObjectState { Tone = UiTone.Resting };
            if (!answering)
            {
                r.Line = "The marker service is starting.";
                return r;
            }
            if (s == null || s.state == "unseen")
            {
                r.Line = "Not seen: put it where the cameras see it.";
                return r;
            }
            r.Cameras = s.cameras;
            r.MarkersSeen = s.markers;
            r.AgeS = s.age_s;
            r.Seen = true;
            if (s.Tracked)
            {
                r.Tracked = true;
                r.Tone = UiTone.Safe;
                r.Line = s.cameras == 1 ? "Seen now by 1 camera" : $"Seen now by {s.cameras} cameras";
                if (s.markers > 0) r.Line += s.markers == 1 ? ", 1 marker" : $", {s.markers} markers";
            }
            else if (s.Carried)
            {
                r.Carried = true;
                r.Tone = UiTone.Safe;
                r.Line = "Carried, following the hands";
            }
            else if (s.state == "held")
            {
                r.Held = true;
                r.Tone = UiTone.Caution;
                r.Line = "Held at its last place for a moment";
            }
            else
            {
                r.Tone = UiTone.Caution;
                r.Line = s.age_s >= 0f ? $"Last seen {Ago(s.age_s)} ago" : "Seen before, not now";
            }
            return r;
        }

        static string Ago(float s) => s < 90f ? $"{s:0} s" : s < 5400f ? $"{s / 60f:0} min" : $"{s / 3600f:0} h";

        // A short line for the menu's status chip
        public static string Summary(IReadOnlyList<ObjectSpec> registered, Func<ObjectSpec, RealObjectState> state, out UiTone tone)
        {
            tone = UiTone.Resting;
            if (registered == null || registered.Count == 0) return "No real object registered";
            int seen = registered.Count(o => { var st = state(o); return st.Tracked || st.Carried; });
            tone = seen > 0 ? UiTone.Safe : UiTone.Caution;
            string names = registered.Count == 1 ? registered[0].name + " registered" : $"{registered.Count} registered";
            return seen == 0 ? names + ", not seen now" : registered.Count == 1 ? names + ", seen now" : $"{names}, {seen} seen now";
        }

        // The same without the cameras
        public static string Summary(IReadOnlyList<ObjectSpec> registered, out UiTone tone)
        {
            tone = UiTone.Resting;
            if (registered == null || registered.Count == 0) return "No real object registered";
            return registered.Count == 1 ? registered[0].name + " registered" : $"{registered.Count} registered";
        }

        static string Num(float v) => v.ToString("0.#", CultureInfo.InvariantCulture);

        // "40 × 30 × 28 cm · 8 kg"
        public static string SizeLine(ObjectSpec o)
        {
            var s = o.Size * 100f;
            string size = $"{Num(s.x)} × {Num(s.z)} × {Num(s.y)} cm";
            return o.weight_kg > 0f ? size + " · " + Num(o.weight_kg) + " kg" : size;
        }

        // how it stands for its print pages

        public static readonly string[] PairSide = { "top", "front", "right" };

        public const bool GripsClear = false;

        // Its size standing with pair `up` on top and pair `front` toward the person
        public static Vector3 Stood(Vector3 size, int up, int front)
        {
            float Across(int pair) => pair == 0 ? size.y : pair == 1 ? size.z : size.x;
            return new Vector3(Across(3 - up - front), Across(up), Across(front));
        }

        // The object as its pages stood it
        public static void TakeStood(ObjectSpec spec, PagesResult r)
        {
            if (spec == null || r == null || !r.turned || r.size == null || r.size.Length != 3) return;
            spec.Size = new Vector3(r.size[0], r.size[1], r.size[2]);
            spec.markers = r.registered != null ? new List<ObjectMarker>(r.registered) : new List<ObjectMarker>();
            ObjectLibrary.ResetGrab(spec);
        }

        public static string PairSize(Vector3 size, int pair)
        {
            var s = size * 100f;
            return pair == 0 ? $"{Num(s.x)} × {Num(s.z)} cm" : pair == 1 ? $"{Num(s.x)} × {Num(s.y)} cm" : $"{Num(s.z)} × {Num(s.y)} cm";
        }

        public static int[] FrontPairs(int up) => Enumerable.Range(0, 3).Where(p => p != up).ToArray();

        // "It stands 18 cm tall
        public static string StandLine(Vector3 stood)
        {
            var s = stood * 100f;
            return $"It stands {Num(s.y)} cm tall. Front {Num(s.x)} × {Num(s.y)} cm, top {Num(s.x)} × {Num(s.z)} cm.";
        }

        // "Marker 29", "Markers 29 and 30", "Markers 21 to 24", "Markers 21, 23 and 30"
        public static string Codes(IEnumerable<int> codes)
        {
            var c = (codes ?? Enumerable.Empty<int>()).Distinct().OrderBy(i => i).ToList();
            if (c.Count == 0) return "No markers";
            if (c.Count == 1) return "Marker " + c[0];
            if (c.Count >= 3 && c[c.Count - 1] - c[0] == c.Count - 1) return $"Markers {c[0]} to {c[c.Count - 1]}";
            return "Markers " + Join(c.Select(i => i.ToString(CultureInfo.InvariantCulture)).ToList());
        }

        // The codes for a chip beside other words
        public static string ShortCodes(IEnumerable<int> codes)
        {
            var c = (codes ?? Enumerable.Empty<int>()).Distinct().OrderBy(i => i).ToList();
            bool run = c.Count >= 3 && c[c.Count - 1] - c[0] == c.Count - 1;
            return c.Count <= 2 || run ? Codes(c) : $"{c.Count} markers";
        }

        // "Markers 21 to 24, one on each side"
        public static string MarkersLine(ObjectSpec o)
        {
            var ms = o.markers ?? new List<ObjectMarker>();
            if (ms.Count == 0) return "No markers";
            string line = Codes(ms.Select(m => m.id));
            var faces = ms.Select(m => m.face ?? "").ToList();
            bool own = faces.All(f => f.Length > 0 && f != "flag") && faces.Distinct().Count() == faces.Count;
            if (!own) return line;
            return ms.Count >= 4 ? line + ", one on each side" : line + ", on the " + Join(faces);
        }

        public static string Join(IList<string> words)
        {
            if (words == null || words.Count == 0) return "";
            return words.Count == 1 ? words[0] : string.Join(", ", words.Take(words.Count - 1)) + " and " + words[words.Count - 1];
        }

        // Object codes the cameras read that no registered object carries
        public static List<int> Unregistered(IEnumerable<SeenMarker> seen, IEnumerable<ObjectSpec> registered)
        {
            var mine = new HashSet<int>((registered ?? Enumerable.Empty<ObjectSpec>())
                .SelectMany(o => (o.markers ?? new List<ObjectMarker>()).Concat(o.planned ?? new List<ObjectMarker>())).Select(m => m.id));
            return (seen ?? Enumerable.Empty<SeenMarker>()).Where(s => s != null && s.id >= ObjectLibrary.FirstId && s.id <= ObjectLibrary.LastId && !mine.Contains(s.id))
                .Select(s => s.id).Distinct().OrderBy(i => i).ToList();
        }

        public static string SeenBy(IEnumerable<MarkerCameraState> cameras, ICollection<int> codes)
        {
            if (cameras == null || codes == null || codes.Count == 0) return "";
            var names = cameras.Where(c => c != null && c.markers != null && c.markers.Any(codes.Contains))
                .Select(c => c.name.StartsWith("Kinect", StringComparison.OrdinalIgnoreCase) ? "Kinect" : c.name).Distinct().ToList();
            return Join(names);
        }

        // The "In Teach" card
        public static string InTeachLine(IReadOnlyList<ObjectSpec> registered)
        {
            const string never = "An object that is not registered here never appears in Teach.";
            if (registered == null || registered.Count == 0) return "Nothing is registered yet. " + never;
            var names = registered.Select(o => o.name).ToList();
            if (names.Count > 4) names = names.Take(3).Concat(new[] { $"{names.Count - 3} more" }).ToList();
            return $"A lesson can use {Join(names)}. {never}";
        }

        // The kind the name says, a box otherwise
        public static string KindFromName(string name)
        {
            var words = System.Text.RegularExpressions.Regex.Split((name ?? "").ToLowerInvariant(), "[^a-z]+");
            foreach (var k in ObjectLibrary.Kinds)
            {
                string first = k.Name.Split(' ')[0].ToLowerInvariant();
                if (words.Any(w => w == k.Key || w == k.Key + "s" || w == first)) return k.Key;
            }
            return "box";
        }

        // The register panel's one line for a fit that did not take
        public static string FitLine(FitResult r)
        {
            string m = r?.message ?? "";
            if (r == null || m.StartsWith("The marker service does not answer") || m.StartsWith("No answer")) return "The marker service does not answer.";
            if (m.StartsWith("None of the object's markers")) return "None of its markers is seen: show it to the cameras.";
            if (m.StartsWith("Only one marker")) return "Turn it so the cameras see two of its sides.";
            if (m.Contains("too small in the pictures to place")) return "Its markers are too small in the pictures: bring it closer.";
            if (m.StartsWith("No such object")) return "Not fitted: press Register again.";
            int end = m.IndexOfAny(new[] { '.', ':' });
            string first = end > 0 ? m.Substring(0, end) + "." : m;
            return first.Length > 0 && first.Length <= 60 ? first : "Not fitted: turn it toward the cameras and press Register again.";
        }

        // A number typed in a field
        public static bool ReadNumber(string text, out float v)
        {
            string t = (text ?? "").Trim().Replace(',', '.');
            return float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        }

        // Why Register cannot be pressed yet, or "" when it can
        public static string Problem(string width, string depth, string height, string weight, string name, IEnumerable<ObjectSpec> registered,
            string editingId, bool needMarkers, int markersSeen, out Vector3 size, out float kg)
        {
            size = Vector3.zero;
            kg = -1f;
            if (needMarkers && markersSeen == 0) return "Show its markers to the cameras.";
            if (!ReadNumber(width, out float w) || !ReadNumber(depth, out float d) || !ReadNumber(height, out float h) ||
                w < 3f || d < 3f || h < 3f || w > 300f || d > 300f || h > 300f)
                return "Enter its width, depth and height, 3 to 300 cm.";
            if (!ReadNumber(weight, out kg) || kg <= 0f || kg > 200f)
            {
                kg = -1f;
                return "Enter its weight in kg.";
            }
            size = new Vector3(w, h, d) / 100f;
            string n = (name ?? "").Trim();
            if (n.Length == 0) return "Enter the name shown in Teach.";
            var same = (registered ?? Enumerable.Empty<ObjectSpec>()).FirstOrDefault(o => o.id != editingId && string.Equals((o.name ?? "").Trim(), n, StringComparison.OrdinalIgnoreCase));
            if (same != null) return $"{same.name} is registered already: give it another name.";
            return "";
        }
    }

    // Registering one real object without touching it
    public sealed class RealObjectRegistration
    {
        public ObjectSpec Draft { get; private set; }
        public string Status { get; private set; } = "";
        public UiTone Tone { get; private set; } = UiTone.Resting;
        public bool Fitting { get; private set; }
        public FitResult LastFit { get; private set; }
        public int Placed { get; private set; }
        public bool Fitted => LastFit != null && LastFit.ok && Placed > 0;
        public ObjectSpec Earlier { get; private set; }
        public string Replacing { get; private set; } = "";

        public void ReplaceRemoved(string id) => Replacing = id ?? "";

        readonly string path;
        HashSet<int> guessed = new HashSet<int>();
        volatile FitResult pending;
        bool savedForFitting;

        RealObjectRegistration(ObjectSpec draft, string path)
        {
            Draft = draft;
            this.path = path ?? ObjectStore.FilePath;
        }

        public static RealObjectRegistration Begin(string kind, string name, Vector3 size, float weightKg, string path = null)
        {
            var existing = ObjectStore.Load(path).objects;
            string title = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
            var spec = ObjectLibrary.Create(kind, size, title, existing, null, true);
            spec.weight_kg = weightKg >= 0f ? weightKg : -1f;
            return new RealObjectRegistration(spec, path);
        }

        // Changing a registered object
        public static RealObjectRegistration Edit(ObjectSpec spec, string path = null)
        {
            return new RealObjectRegistration(spec.Copy(), path) { Earlier = spec.Copy() };
        }

        public bool Editing => Earlier != null && Earlier.id == Draft.id;

        // Uses the markers of its planned print pages for the fit
        public bool UsePlanned()
        {
            if (Draft.planned == null || Draft.planned.Count == 0) return false;
            var planned = new HashSet<int>(Draft.planned.Select(m => m.id));
            Replaced = Draft.markers.Select(m => m.id).Where(id => !planned.Contains(id)).OrderBy(i => i).ToList();
            Draft.markers = Draft.planned.Select(m => JsonUtility.FromJson<ObjectMarker>(JsonUtility.ToJson(m))).ToList();
            Draft.matched = true;
            usingPlanned = true;
            guessed.Clear();
            LastFit = null;
            Placed = 0;
            Say($"{RealObjectRegistry.Codes(planned)}. Show each side to the cameras and fit.", UiTone.Resting);
            return true;
        }

        // The codes of its stickers the planned ones replace
        public List<int> Replaced { get; private set; } = new List<int>();
        bool usingPlanned;

        // Its name, size and weight as entered
        public void Describe(string name, Vector3 size, float kg)
        {
            if (!string.IsNullOrWhiteSpace(name)) Draft.name = name.Trim();
            if (size.x > 0f) Draft.Size = size;
            Draft.weight_kg = kg > 0f ? kg : -1f;
        }

        // The edits that need no fit
        public bool SaveEdit(string name, Vector3 size, float kg)
        {
            Draft.name = string.IsNullOrWhiteSpace(name) ? Draft.name : name.Trim();
            Draft.weight_kg = kg > 0f ? kg : -1f;
            if ((Draft.Size - size).magnitude > 0.001f)
            {
                Draft.Size = size;
                LastFit = null;
                Placed = 0;
                Say("A new size is fitted to its markers: put it where the cameras see it.", UiTone.Resting);
                return false;
            }
            if (string.IsNullOrEmpty(Draft.registered)) Draft.registered = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            Save();
            savedForFitting = false;
            Say($"{Draft.name} is saved.", UiTone.Safe);
            return true;
        }

        public bool UseMeasuredSizes()
        {
            if (LastFit?.sizes_seen_mm == null) return false;
            bool changed = false;
            var measured = new List<float>();
            foreach (var v in LastFit.sizes_seen_mm)
            {
                var m = Draft.markers.FirstOrDefault(x => x.id == v.id);
                if (m == null || v.mm < 10f || v.mm > 400f) continue;
                measured.Add(v.mm);
                float mm = m.size * 1000f;
                if (Mathf.Abs(v.mm - mm) <= 0.15f * mm) continue;
                m.size = (float)Math.Round(v.mm / 1000f, 4);
                changed = true;
            }
            if (changed && measured.Count > 0)
            {
                measured.Sort();
                float median = measured[measured.Count / 2];
                foreach (var m in Draft.markers)
                    if (guessed.Contains(m.id) && !LastFit.sizes_seen_mm.Any(v => v.id == m.id)) m.size = (float)Math.Round(median / 1000f, 4);
            }
            if (changed) Save();
            return changed;
        }

        // The markers of a printed set
        public bool UseSet(PrintedSet set)
        {
            if (set == null) return false;
            return Choose(set.markers.Select(m => new PrintedMarker { id = m.id, face = m.face, size = m.size, label = m.label }).ToList());
        }

        public bool UseSeen(IEnumerable<SeenMarker> seen = null)
        {
            seen ??= ObjectService.Latest?.markers_seen ?? new List<SeenMarker>();
            var codes = seen.Where(s => s.id >= ObjectLibrary.FirstId).GroupBy(s => s.id).Select(g => g.First()).OrderBy(s => s.id)
                .Select(s => new PrintedMarker { id = s.id, face = s.face ?? "", size = s.size > 0f ? s.size : 0.10f }).ToList();
            guessed = new HashSet<int>(seen.Where(s => s.id >= ObjectLibrary.FirstId && !(s.size > 0f)).Select(s => s.id));
            if (codes.Count == 0)
            {
                Say("No code is read yet: put the object where the cameras see it.", UiTone.Caution);
                return false;
            }
            return Choose(codes);
        }

        bool Choose(List<PrintedMarker> chosen)
        {
            var ids = new HashSet<int>(chosen.Select(m => m.id));
            var all = ObjectStore.Load(path).objects;
            var owner = all.Where(o => o.id != Draft.id && o.matched && string.IsNullOrEmpty(o.retired) && string.IsNullOrEmpty(o.removed)
                    && o.markers.Any(m => ids.Contains(m.id)))
                .OrderByDescending(o => o.markers.Count(m => ids.Contains(m.id))).FirstOrDefault();
            bool removed = false;
            if (owner == null)
            {
                owner = RealObjectRegistry.RemovedOwner(ids, path);
                if (owner != null && (owner.id == Draft.id || owner.id == Replacing)) owner = null;
                removed = owner != null;
            }
            var theirs = new HashSet<int>(all.Where(o => o != null && o.id != Draft.id && (owner == null || o.id != owner.id) && string.IsNullOrEmpty(o.retired)
                    && o.id != Replacing)
                .SelectMany(o => (o.markers ?? new List<ObjectMarker>()).Concat(o.planned ?? new List<ObjectMarker>())).Select(m => m.id));
            chosen.RemoveAll(m => theirs.Contains(m.id));
            if (owner == null && chosen.Count == 0)
            {
                Say("The codes in view are other objects' markers: none is free for this one.", UiTone.Caution);
                return false;
            }
            string note = "";
            if (owner != null)
            {
                Earlier = owner.Copy();
                Draft.id = owner.id;
                Draft.name = owner.name;
                Draft.removed = "";
                note = removed ? $"These are {owner.name}'s stickers (removed {RealObjectRegistry.Clock(owner.removed)}). " : $"These markers are {owner.name}'s: it is set up again. ";
                foreach (var m in owner.markers)
                    if (!ids.Contains(m.id)) chosen.Add(new PrintedMarker { id = m.id, face = m.face, size = m.size, label = m.label });
            }
            else if (Replacing.Length > 0)
            {
                var old = all.FirstOrDefault(o => o.id == Replacing);
                if (old != null && old.markers.Any(m => ids.Contains(m.id)))
                    note = $"These are {old.name}'s stickers. Registering them as a new object retires {old.name} for good. ";
            }
            ObjectLibrary.UseMarkers(Draft, chosen);
            LastFit = null;
            Placed = 0;
            Say(note + $"Codes {string.Join(", ", Draft.markers.Select(m => m.id))}. Put it where the cameras see it, two sides toward them, and fit.", UiTone.Resting);
            return true;
        }

        // The black square as printed
        public bool SetPrintedSize(float mm)
        {
            if (Draft.markers.Count == 0 || mm < 10f || mm > 300f) return false;
            float largest = Draft.markers.Max(m => m.size);
            float k = mm / 1000f / largest;
            if (Mathf.Abs(k - 1f) < 0.005f) return false;
            foreach (var m in Draft.markers) m.size = (float)Math.Round(m.size * k, 4);
            return true;
        }

        // The cameras watch it for a few seconds and the markers are fitted to its sides
        public bool StartFit(float seconds = 2.5f)
        {
            if (Fitting || Draft.markers.Count == 0) return false;
            Save();
            savedForFitting = true;
            Fitting = true;
            pending = null;
            Say("Watching the markers for a few seconds. Keep the object still.", UiTone.Resting);
            ObjectService.Fit(Draft.id, seconds, r => { pending = r; });
            return true;
        }

        // On the main thread, every frame while fitting
        public bool Poll()
        {
            var r = pending;
            if (r == null) return false;
            pending = null;
            Take(r);
            return true;
        }

        // The fit's markers into the draft
        public void Take(FitResult r)
        {
            Fitting = false;
            LastFit = r;
            int moved = 0;
            if (r?.markers != null)
                foreach (var f in r.markers)
                {
                    var m = Draft.markers.FirstOrDefault(x => x.id == f.id);
                    if (m == null || f.center == null || f.center.Length < 3 || r.used == null || !r.used.Contains(f.id)) continue;
                    m.face = f.face;
                    m.center = f.center;
                    m.normal = f.normal;
                    m.up = f.up;
                    m.touched = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    Draft.skipped?.Remove(m.id);
                    moved++;
                }
            Placed = moved;
            string sizes = r?.sizes_seen_mm != null && r.sizes_seen_mm.Count > 0
                ? $" Measured: {r.sizes_seen_mm.Select(s => s.mm).OrderBy(v => v).ElementAt(r.sizes_seen_mm.Count / 2):0} mm." : "";
            string msg = r == null ? "No answer from the marker service." : string.IsNullOrEmpty(r.message) ? (r.ok ? "Fitted." : "Not fitted.") : r.message;
            Say(msg + sizes, Fitted ? UiTone.Safe : UiTone.Caution);
            if (moved > 0)
            {
                Save();
                savedForFitting = true;
            }
        }

        public List<int> Unplaced => RealObjectRegistry.ToFit(Draft);

        // Why the last fit did not place a marker
        public string WhyUnplaced(int id)
        {
            var st = LastFit?.status?.FirstOrDefault(x => x.id == id);
            if (st != null && !string.IsNullOrEmpty(st.words) && st.status != "fitted") return st.words;
            var u = LastFit?.unplaced?.FirstOrDefault(x => x.id == id);
            return u != null && !string.IsNullOrEmpty(u.why) ? u.why : "not seen";
        }

        public HashSet<int> Skipped => new HashSet<int>(Draft.skipped ?? new List<int>());

        public void Skip(IEnumerable<int> ids)
        {
            Draft.skipped ??= new List<int>();
            foreach (int id in ids)
                if (Draft.markers.Any(m => m.id == id) && !Draft.skipped.Contains(id)) Draft.skipped.Add(id);
            Draft.skipped.Sort();
            if (savedForFitting) Save();
        }

        public void Undo(int id)
        {
            Draft.skipped?.Remove(id);
            if (savedForFitting) Save();
        }

        public bool Finish()
        {
            if (!Fitted)
            {
                Say("Fit it to the markers the cameras see first.", UiTone.Caution);
                return false;
            }
            if (Unplaced.Count > 0 || !Draft.markers.Any(m => !RealObjectRegistry.Skipped(Draft, m.id) && !string.IsNullOrEmpty(m.touched)))
            {
                Say("Place or skip every marker first.", UiTone.Caution);
                return false;
            }
            Draft.matched = true;
            if (!Editing || string.IsNullOrEmpty(Draft.registered)) Draft.registered = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            if (usingPlanned) Draft.planned.Clear();
            Save();
            if (Replacing.Length > 0 && Replacing != Draft.id) RealObjectRegistry.RetireReplaced(Replacing, path);
            savedForFitting = false;
            Say($"{Draft.name} is registered.", UiTone.Safe);
            return true;
        }

        public void Cancel()
        {
            if (!savedForFitting) return;
            savedForFitting = false;
            if (Earlier != null) ObjectStore.Put(Earlier, path);
            else ObjectStore.Remove(Draft.id, path);
            ObjectService.Reload();
        }

        void Save()
        {
            try
            {
                ObjectStore.Put(Draft, path);
                ObjectService.Reload();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] Object not saved: " + e.Message);
            }
        }

        void Say(string text, UiTone tone)
        {
            Status = text;
            Tone = tone;
        }
    }
}
