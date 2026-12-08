using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace XRE.GroupProject
{
    // A marker stuck on a physical object
    [Serializable]
    public sealed class ObjectMarker
    {
        public int id;
        public float size;
        public string face = "";
        public float[] center = new float[3];
        public float[] normal = new float[3];
        public float[] up = new float[3];
        public string label = "";
        public string touched = "";

        public Vector3 Center { get => V(center); set => center = A(value); }
        public Vector3 Normal => V(normal);
        public Vector3 Up => V(up);
        internal static Vector3 V(float[] a) => a != null && a.Length >= 3 ? new Vector3(a[0], a[1], a[2]) : Vector3.zero;
        internal static float[] A(Vector3 v) => new[] { (float)Math.Round(v.x, 5), (float)Math.Round(v.y, 5), (float)Math.Round(v.z, 5) };
    }

    // Where a hand holds the object, in its frame, and the direction the hand comes from
    [Serializable]
    public sealed class GrabPoint
    {
        public string name = "";
        public float[] p = new float[3];
        public float[] n = new float[3];

        public Vector3 Point { get => ObjectMarker.V(p); set => p = ObjectMarker.A(value); }
        public Vector3 Normal { get => ObjectMarker.V(n); set => n = ObjectMarker.A(value); }
    }

    // One object of the library or a real object matched to one
    [Serializable]
    public sealed class ObjectSpec
    {
        public string id = "";
        public string name = "";
        public string kind = "box";
        public float[] size = { 0.4f, 0.3f, 0.3f };
        public bool matched;
        // The weight the trainer entered, for the posture score's load term
        public float weight_kg = -1f;
        public bool shock;
        public List<ObjectMarker> markers = new List<ObjectMarker>();
        public List<GrabPoint> grab = new List<GrabPoint>();
        public string created = "";
        public string sheet = "";
        public string registered = "";
        public List<ObjectMarker> planned = new List<ObjectMarker>();
        public string prints = "";
        // Its pages keep its grip spots clear of markers
        public bool grips_clear;
        public string retired = "";
        public string removed = "";
        public List<int> skipped = new List<int>();
        // Letting go of a virtual object in a step
        public float release_share = DefaultReleaseShare;
        public float release_seconds = DefaultReleaseSeconds;
        public const float DefaultReleaseShare = 0.20f, DefaultReleaseSeconds = 0.4f;
        public const float MinReleaseShare = 0.10f, MaxReleaseShare = 0.30f, MinReleaseSeconds = 0.3f, MaxReleaseSeconds = 0.5f;

        // The values to apply
        public float ReleaseShare => Usable(release_share) ? Mathf.Clamp(release_share, MinReleaseShare, MaxReleaseShare) : DefaultReleaseShare;
        public float ReleaseSeconds => Usable(release_seconds) ? Mathf.Clamp(release_seconds, MinReleaseSeconds, MaxReleaseSeconds) : DefaultReleaseSeconds;
        static bool Usable(float v) => v > 0f && !float.IsNaN(v) && !float.IsInfinity(v);

        public Vector3 Size
        {
            get => ObjectMarker.V(size);
            set => size = ObjectMarker.A(value);
        }

        public ObjectSpec Copy() => JsonUtility.FromJson<ObjectSpec>(JsonUtility.ToJson(this));
    }

    // 05_Data/Objects/objects.json
    [Serializable]
    public sealed class ObjectFile
    {
        public string format = ObjectLibrary.Format;
        public string dictionary = ObjectLibrary.Dictionary;
        public List<ObjectSpec> objects = new List<ObjectSpec>();
    }

    // A marker of a printed set
    [Serializable]
    public sealed class PrintedMarker
    {
        public int id;
        public string face = "";
        public float size;
        public string label = "";
    }

    [Serializable]
    public sealed class PrintedSet
    {
        public string name = "", file = "", paper = "", made = "";
        public List<PrintedMarker> markers = new List<PrintedMarker>();

        public string Codes
        {
            get
            {
                var ids = markers.Select(m => m.id).OrderBy(i => i).ToList();
                if (ids.Count == 0) return "";
                bool run = ids.Last() - ids.First() == ids.Count - 1;
                return run && ids.Count > 2 ? $"codes {ids.First()} to {ids.Last()}" : "codes " + string.Join(", ", ids);
            }
        }

        public string Sizes
        {
            get
            {
                var mm = markers.Select(m => Mathf.RoundToInt(m.size * 1000f)).Distinct().OrderBy(v => v).ToList();
                if (mm.Count == 0) return "";
                return mm.Count == 1 ? mm[0] + " mm" : mm.First() + " to " + mm.Last() + " mm";
            }
        }
    }

    [Serializable]
    public sealed class PrintedSets
    {
        public List<PrintedSet> sets = new List<PrintedSet>();
    }

    // The library of objects a step can use, and how markers are laid out on them
    public static class ObjectLibrary
    {
        public const string Format = "ite-objects-1";
        public const string Dictionary = "DICT_4X4_1000";
        public const int FirstId = 100, LastId = 999;
        public const float Quiet = 1f / 6f;
        public const float EdgeMargin = 0.01f;
        public const float MaxPrint = 0.14f;
        public const float Flag = 0.08f;
        public static readonly float[] MarkerSizes = { 0.14f, 0.12f, 0.10f, 0.08f, 0.06f, 0.05f, 0.04f };

        public sealed class Kind
        {
            public string Key, Name, Material;
            public Vector3 Size;
            public string[] Faces;
            public bool Round;
            public float[] Flags = new float[0];
            public (string name, Vector3 share, Vector3 normal)[] Grab;
        }

        public static readonly Kind[] Kinds =
        {
            new Kind { Key = "box", Name = "Box", Material = "cardboard", Size = new Vector3(0.40f, 0.30f, 0.30f), Faces = new[] { "top", "front", "back", "left", "right" },
                Grab = new[] { ("Left hand", new Vector3(-0.5f, 0.45f, 0f), Vector3.left), ("Right hand", new Vector3(0.5f, 0.45f, 0f), Vector3.right) } },
            new Kind { Key = "crate", Name = "Crate with handles", Material = "plastic", Size = new Vector3(0.60f, 0.32f, 0.40f), Faces = new[] { "top", "front", "back", "left", "right" },
                Grab = new[] { ("Left handle", new Vector3(-0.5f, 0.8f, 0f), Vector3.left), ("Right handle", new Vector3(0.5f, 0.8f, 0f), Vector3.right) } },
            new Kind { Key = "beam", Name = "Beam", Material = "wood", Size = new Vector3(1.80f, 0.10f, 0.10f), Faces = new[] { "top", "front", "back", "left", "right" },
                Grab = new[] { ("Left hand", new Vector3(-0.3f, 1f, 0f), Vector3.up), ("Right hand", new Vector3(0.3f, 1f, 0f), Vector3.up) } },
            new Kind { Key = "rod", Name = "Rod", Material = "steel", Size = new Vector3(1.50f, 0.05f, 0.05f), Faces = new[] { "left", "right" }, Round = true, Flags = new[] { -0.3f, 0.3f },
                Grab = new[] { ("Left hand", new Vector3(-0.25f, 0.5f, 0f), Vector3.up), ("Right hand", new Vector3(0.25f, 0.5f, 0f), Vector3.up) } },
            new Kind { Key = "panel", Name = "Panel", Material = "wood", Size = new Vector3(1.20f, 0.80f, 0.02f), Faces = new[] { "front", "back" },
                Grab = new[] { ("Left edge", new Vector3(-0.5f, 0.5f, 0f), Vector3.left), ("Right edge", new Vector3(0.5f, 0.5f, 0f), Vector3.right) } },
            new Kind { Key = "sack", Name = "Sack", Material = "cloth", Size = new Vector3(0.50f, 0.15f, 0.80f), Faces = new[] { "top" },
                Grab = new[] { ("Near end", new Vector3(0f, 0.6f, -0.5f), Vector3.back), ("Far end", new Vector3(0f, 0.6f, 0.5f), Vector3.forward) } },
            new Kind { Key = "drum", Name = "Drum", Material = "steel", Size = new Vector3(0.45f, 0.70f, 0.45f), Faces = new[] { "top" }, Round = true,
                Grab = new[] { ("Left rim", new Vector3(-0.5f, 1f, 0f), Vector3.left), ("Right rim", new Vector3(0.5f, 1f, 0f), Vector3.right) } },
        };

        public static Kind Get(string key) => Kinds.FirstOrDefault(k => k.Key == key) ?? Kinds[0];

        static readonly Dictionary<string, (Vector3 normal, Vector3 up)> faces = new Dictionary<string, (Vector3, Vector3)>
        {
            { "front", (Vector3.back, Vector3.up) }, { "back", (Vector3.forward, Vector3.up) },
            { "left", (Vector3.left, Vector3.up) }, { "right", (Vector3.right, Vector3.up) },
            { "top", (Vector3.up, Vector3.forward) }, { "bottom", (Vector3.down, Vector3.forward) },
        };

        public static IEnumerable<string> FaceNames => faces.Keys;

        public static string FaceWords(string face) => face switch
        {
            "left" => "left side", "right" => "right side", "bottom" => "underside", "flag" => "flag", _ => face ?? "",
        };

        public static (Vector3 normal, Vector3 up) Face(string face) => faces.TryGetValue(face, out var f) ? f : (Vector3.back, Vector3.up);

        public static Vector2 FaceExtent(Vector3 s, string face) => face switch
        {
            "front" or "back" => new Vector2(s.x, s.y),
            "left" or "right" => new Vector2(s.z, s.y),
            _ => new Vector2(s.x, s.z),
        };

        public static Vector3 FaceCentre(Vector3 s, string face) => face switch
        {
            "front" => new Vector3(0f, s.y / 2f, -s.z / 2f), "back" => new Vector3(0f, s.y / 2f, s.z / 2f),
            "left" => new Vector3(-s.x / 2f, s.y / 2f, 0f), "right" => new Vector3(s.x / 2f, s.y / 2f, 0f),
            "top" => new Vector3(0f, s.y, 0f), _ => Vector3.zero,
        };

        // The largest standard marker that fits the face with its white border and a margin
        public static float MarkerSizeFor(Kind kind, Vector3 size, string face)
        {
            Vector2 e = FaceExtent(size, face);
            float w = e.x, h = e.y;
            if (kind.Round) w = h = Mathf.Min(w, h) * 0.70710678f;
            float room = Mathf.Min(w, h) - 2f * EdgeMargin;
            foreach (float s in MarkerSizes)
                if (s <= MaxPrint && s * (1f + 2f * Quiet) <= room + 1e-6f) return s;
            return 0f;
        }

        public static ObjectSpec Create(string kindKey, Vector3? size, string name, IEnumerable<ObjectSpec> existing, IEnumerable<string> faceList = null, bool matched = true)
        {
            var kind = Get(kindKey);
            var others = (existing ?? Enumerable.Empty<ObjectSpec>()).ToList();
            var spec = new ObjectSpec { kind = kind.Key, Size = size ?? kind.Size, matched = matched, created = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") };
            int n = 1;
            while (others.Any(o => o.id == $"{kind.Key}_{n}")) n++;
            spec.id = $"{kind.Key}_{n}";
            spec.name = string.IsNullOrWhiteSpace(name) ? $"{kind.Name} {n}" : name.Trim();
            if (matched) LayMarkers(spec, others, faceList);
            ResetGrab(spec);
            return spec;
        }

        public static void LayMarkers(ObjectSpec spec, IEnumerable<ObjectSpec> others, IEnumerable<string> faceList = null)
        {
            var kind = Get(spec.kind);
            var used = new HashSet<int>((others ?? Enumerable.Empty<ObjectSpec>()).Where(o => o != spec && o.id != spec.id)
                .SelectMany(o => o.markers.Concat(o.planned ?? new List<ObjectMarker>())).Select(m => m.id));
            var own = new Queue<int>(spec.markers.Select(m => m.id).Where(i => !used.Contains(i)));
            int next = FirstId;
            int NextId()
            {
                if (own.Count > 0) return own.Dequeue();
                while (used.Contains(next) || spec.markers.Any(m => m.id == next)) next++;
                used.Add(next);
                return next;
            }
            Vector3 s = spec.Size;
            var faceNames = (faceList ?? kind.Faces).ToList();
            spec.markers = new List<ObjectMarker>();
            foreach (string face in faceNames)
            {
                float m = MarkerSizeFor(kind, s, face);
                if (m <= 0f) continue;
                var (normal, up) = Face(face);
                spec.markers.Add(new ObjectMarker { id = NextId(), size = m, face = face, center = ObjectMarker.A(FaceCentre(s, face)), normal = ObjectMarker.A(normal), up = ObjectMarker.A(up) });
            }
            foreach (float share in kind.Flags)
            {
                string side = share < 0f ? "left" : "right";
                var c = new Vector3(share * s.x, s.y + Flag * (1f + 2f * Quiet) / 2f, 0f);
                foreach (var (normal, words) in new[] { (Vector3.back, "front"), (Vector3.forward, "back") })
                    spec.markers.Add(new ObjectMarker { id = NextId(), size = Flag, face = "flag", center = ObjectMarker.A(c), normal = ObjectMarker.A(normal), up = ObjectMarker.A(Vector3.up), label = $"{side} flag, {words}" });
            }
        }

        // The markers of a printed set on the object
        public static void UseMarkers(ObjectSpec spec, IEnumerable<PrintedMarker> printed)
        {
            var kind = Get(spec.kind);
            Vector3 s = spec.Size;
            var list = printed.ToList();
            var free = new Queue<string>(kind.Faces.Concat(FaceNames).Distinct().Where(f => !list.Any(m => m.face == f)));
            spec.markers = new List<ObjectMarker>();
            foreach (var m in list)
            {
                string face = faces.ContainsKey(m.face ?? "") ? m.face : free.Count > 0 ? free.Dequeue() : "top";
                var (normal, up) = Face(face);
                spec.markers.Add(new ObjectMarker { id = m.id, size = m.size, face = face, center = ObjectMarker.A(FaceCentre(s, face)), normal = ObjectMarker.A(normal), up = ObjectMarker.A(up), label = m.label ?? "" });
            }
        }

        public static void ResetGrab(ObjectSpec spec)
        {
            var kind = Get(spec.kind);
            Vector3 s = spec.Size;
            spec.grab = kind.Grab.Select(g => new GrabPoint { name = g.name, Point = Vector3.Scale(g.share, s), Normal = g.normal }).ToList();
        }

        // Height of the object's flag cards above its top, for drawing them
        public static float FlagSide => Flag * (1f + 2f * Quiet);
    }

    // The objects file and the print files, in 05_Data/Objects next to the Unity project
    public static class ObjectStore
    {
        public static string OverrideRoot;
        public static string Root => OverrideRoot ?? Path.Combine(TutorialStore.DataRoot, "Objects");
        public static string FilePath => Path.Combine(Root, "objects.json");
        public static string SheetsFolder => Path.Combine(Root, "Markers");

        public static ObjectFile Load(string path = null)
        {
            path ??= FilePath;
            try
            {
                if (File.Exists(path))
                {
                    var f = JsonUtility.FromJson<ObjectFile>(ReadText(path));
                    if (f != null && f.objects != null) return f;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] Objects file not read: " + e.Message);
            }
            return new ObjectFile();
        }

        // Written whole to a file beside it, then put in its place
        public static void Save(ObjectFile file, string path = null)
        {
            path ??= FilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(file, true));
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    if (File.Exists(path)) File.Replace(tmp, path, null);
                    else File.Move(tmp, path);
                    return;
                }
                catch (Exception e) when ((e is IOException || e is UnauthorizedAccessException) && attempt < Attempts)
                {
                    System.Threading.Thread.Sleep(50);
                }
            }
        }

        const int Attempts = 20;

        static string ReadText(string path)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    return File.ReadAllText(path);
                }
                catch (IOException) when (attempt < Attempts)
                {
                    System.Threading.Thread.Sleep(50);
                }
            }
        }

        // Adds or replaces an object by its id and saves
        public static void Put(ObjectSpec spec, string path = null)
        {
            var f = Load(path);
            int i = f.objects.FindIndex(o => o.id == spec.id);
            if (i >= 0) f.objects[i] = spec;
            else f.objects.Add(spec);
            Save(f, path);
        }

        public static void Remove(string id, string path = null)
        {
            var f = Load(path);
            if (f.objects.RemoveAll(o => o.id == id) > 0) Save(f, path);
        }

        // Removed from the registry
        public static bool MarkRemoved(string id, string when, string path = null)
        {
            var f = Load(path);
            var o = f.objects.FirstOrDefault(x => x.id == id);
            if (o == null) return false;
            o.removed = when;
            Save(f, path);
            return true;
        }

        public static string SetsPath => Path.Combine(SheetsFolder, "sets.json");

        // The printed sets, newest first
        public static List<PrintedSet> LoadSets()
        {
            try
            {
                if (File.Exists(SetsPath))
                {
                    var f = JsonUtility.FromJson<PrintedSets>(File.ReadAllText(SetsPath));
                    if (f?.sets != null) return f.sets.Where(e => e.markers != null && e.markers.Count > 0).OrderByDescending(e => e.made).ToList();
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] Printed sets not read: " + e.Message);
            }
            return new List<PrintedSet>();
        }

        public static string MarkerPicture(int id) => Path.Combine(SheetsFolder, $"marker_{id}.png");
        public static string SheetPicture(string objectId) => Path.Combine(SheetsFolder, $"{objectId}_markers.png");
        public static string SheetFile(string objectId) => Path.Combine(SheetsFolder, $"{objectId}_markers.pdf");
    }
}
