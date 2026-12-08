using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace XRE.GroupProject
{
    // The recycle bin on Home
    public static class RecycleBin
    {
        public const string ItemFile = "removed.json", ContentFolder = "item";
        public const string Trainee = "trainee", Training = "training", Record = "record";
        // Where an item came from
        public const string FromProfiles = "profiles", FromTutorials = "tutorials", FromSessions = "sessions";
        const double ReadSeconds = 2.0;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // Tests point this at a folder of their own
        public static string OverrideRoot;

        public static string Root => !string.IsNullOrEmpty(OverrideRoot) ? OverrideRoot : Path.Combine(TutorialStore.DataRoot, "RecycleBin");

        // One removed item
        [Serializable]
        public sealed class Item
        {
            public string format = "ite-recycle-1";
            public string kind = "";         // trainee, training or record
            public string name = "";
            public string removed = "";
            public long order;
            public string from = "";
            public string path = "";
            public string trainee = "";      // a record's trainee
            public int count;
            public List<string> names = new List<string>();

            // Its folder in the bin
            [NonSerialized] public string Folder = "";

            public DateTime RemovedAt => ProfileText.ParseStamp(removed) ?? DateTime.MinValue;
            public string Content => Path.Combine(Folder ?? "", ContentFolder);
            // Where Restore puts it back
            public string Original => Path.Combine(StoreRoot(from), path ?? "");
        }

        static List<Item> cache;
        static string cacheRoot;
        static DateTime cacheAt;
        static long lastOrder;

        public static int Count => Cached().Count;

        // Every removed item, the newest first
        public static List<Item> Items() => new List<Item>(Cached());

        public static void Forget() => cache = null;

        static List<Item> Cached()
        {
            string root = Root;
            if (cache == null || cacheRoot != root || (DateTime.UtcNow - cacheAt).TotalSeconds > ReadSeconds)
            {
                cache = Read(root);
                cacheRoot = root;
                cacheAt = DateTime.UtcNow;
            }
            return cache;
        }

        static List<Item> Read(string root)
        {
            var list = new List<Item>();
            try
            {
                if (Directory.Exists(root))
                    foreach (string dir in Directory.GetDirectories(root))
                    {
                        var item = Load(dir);
                        if (item != null) list.Add(item);
                    }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] The recycle bin was not read: " + e.Message);
            }
            return list.OrderByDescending(i => i.order).ThenByDescending(i => i.RemovedAt).ThenByDescending(i => i.Folder, StringComparer.Ordinal).ToList();
        }

        static Item Load(string dir)
        {
            try
            {
                string note = Path.Combine(dir, ItemFile);
                if (!File.Exists(note)) return null;
                var item = JsonUtility.FromJson<Item>(File.ReadAllText(note));
                if (item == null || (item.kind != Trainee && item.kind != Training && item.kind != Record)) return null;
                item.Folder = dir;
                item.names ??= new List<string>();
                return Directory.Exists(item.Content) ? item : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        static string StoreRoot(string from) =>
            from == FromTutorials ? TutorialStore.TutorialsRoot : from == FromSessions ? TutorialStore.SessionsRoot : ProfileStore.Root;

        // Whether a removed trainee went by this name
        public static bool HoldsTrainee(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            foreach (var i in Cached())
            {
                if (i.kind != Trainee) continue;
                if (ProfileStore.SameName(i.name, name) || i.names.Any(n => ProfileStore.SameName(n, name))) return true;
            }
            return false;
        }

        // Whether a removed item came from this folder
        public static bool HoldsFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return false;
            foreach (var i in Cached())
                if (SamePath(i.Original, folder)) return true;
            return false;
        }

        public static bool SamePath(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            try
            {
                return string.Equals(Path.GetFullPath(a).TrimEnd('\\', '/'), Path.GetFullPath(b).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static Item Remove(TraineeProfile p)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            if (!p.OnDisk || string.IsNullOrEmpty(p.Folder) || !Directory.Exists(p.Folder)) p = ProfileStore.Create(p.name);
            var item = new Item { kind = Trainee, name = p.name.Trim(), count = ProfileStore.Sessions(p).Count, from = FromProfiles, path = Under(ProfileStore.Root, p.Folder) };
            item.names.AddRange(ProfileStore.NamesOf(p));
            return Move(item, p.Folder);
        }

        // A training made in Teach, with its steps and objects
        public static Item Remove(Tutorial t)
        {
            if (t == null || t.BuiltIn || string.IsNullOrEmpty(t.id)) throw new InvalidOperationException("The built-in training cannot be removed.");
            string dir = Path.Combine(TutorialStore.TutorialsRoot, t.id);
            string title = string.IsNullOrWhiteSpace(t.title) ? "Untitled task" : t.title.Trim();
            var item = new Item { kind = Training, name = title, count = t.steps != null ? t.steps.Count : 0, from = FromTutorials, path = Under(TutorialStore.TutorialsRoot, dir) };
            return Move(item, dir);
        }

        // A record, with its tries
        public static Item Remove(ProfileSession s, TraineeProfile of)
        {
            if (s == null || string.IsNullOrEmpty(s.Folder)) throw new InvalidOperationException("This record is not on disk.");
            var item = new Item { kind = Record, name = ProfileText.SessionName(s), trainee = of != null ? of.name : s.trainee ?? "", from = s.Earlier ? FromSessions : FromProfiles };
            item.path = Under(StoreRoot(item.from), s.Folder);
            return Move(item, s.Folder);
        }

        // The folder's path under its store's root
        static string Under(string root, string folder)
        {
            string r = Path.GetFullPath(root).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            string f = Path.GetFullPath(folder).TrimEnd('\\', '/');
            if (!f.StartsWith(r, StringComparison.OrdinalIgnoreCase) || f.Length <= r.Length) throw new IOException("It is not in its usual folder.");
            return f.Substring(r.Length);
        }

        static Item Move(Item item, string source)
        {
            if (string.IsNullOrEmpty(source) || !Directory.Exists(source)) throw new DirectoryNotFoundException(item.name + " is not on disk.");
            var now = DateTime.Now;
            item.removed = ProfileText.StampOf(now);
            item.order = Math.Max(now.Ticks, lastOrder + 1);
            lastOrder = item.order;
            string root = Root, stamp = now.ToString("yyyyMMdd_HHmmss_fff", Inv) + "_" + item.kind;
            Directory.CreateDirectory(root);
            string folder = Path.Combine(root, stamp);
            for (int i = 2; Directory.Exists(folder); i++) folder = Path.Combine(root, stamp + "_" + i);
            Directory.CreateDirectory(folder);
            item.Folder = folder;
            string note = Path.Combine(folder, ItemFile);
            try
            {
                File.WriteAllText(note, JsonUtility.ToJson(item, true));
                Directory.Move(source, item.Content);
            }
            catch (Exception)
            {
                try
                {
                    if (!Directory.Exists(item.Content))
                    {
                        if (File.Exists(note)) File.Delete(note);
                        Directory.Delete(folder);
                    }
                }
                catch (Exception) { }
                Forget();
                throw;
            }
            Forget();
            return item;
        }

        public static string Restore(Item item)
        {
            if (item == null || string.IsNullOrEmpty(item.Folder) || !Directory.Exists(item.Content)) return "It is no longer in the recycle bin.";
            string to = item.Original;
            if (item.kind == Trainee)
            {
                var same = ProfileStore.All().FirstOrDefault(p => ProfileStore.SameName(p.name, item.name));
                if (same != null) return $"There is already a trainee named {same.name}. Rename them first, then restore this one.";
            }
            if (item.kind == Record && item.from == FromProfiles)
            {
                string traineeFolder = Path.GetDirectoryName(Path.GetDirectoryName(to));
                var held = Cached().FirstOrDefault(o => o.kind == Trainee && SamePath(o.Original, traineeFolder));
                string who = string.IsNullOrWhiteSpace(item.trainee) ? "Its trainee" : item.trainee;
                if (held != null) return $"{held.name} is in the recycle bin. Restore {held.name} first.";
                if (!File.Exists(Path.Combine(traineeFolder ?? "", ProfileStore.ProfileFile))) return $"{who} is not on the trainees list any more.";
            }
            if (Directory.Exists(to)) return $"{item.name} could not be put back: its place is taken.";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                Directory.Move(item.Content, to);
            }
            catch (Exception e)
            {
                Forget();
                return $"{item.name} could not be put back: {UiCopy.Clean(e.Message)}";
            }
            try
            {
                File.Delete(Path.Combine(item.Folder, ItemFile));
                Directory.Delete(item.Folder);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] The recycle bin's note was not cleared: " + e.Message);
            }
            Forget();
            return null;
        }
    }
}
