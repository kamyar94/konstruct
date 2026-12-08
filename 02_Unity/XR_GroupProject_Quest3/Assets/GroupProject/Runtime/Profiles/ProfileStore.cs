using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace XRE.GroupProject
{
    // The trainees' profiles on disk, one folder per trainee under 05_Data\Profiles
    public static class ProfileStore
    {
        public const string ProfileFile = "profile.json", SessionFile = "session.json", SessionsFolder = "sessions";
        public const string FolderStamp = "yyyyMMdd_HHmmss";

        // Tests point this at a folder of their own
        public static string OverrideRoot;

        public static string Root => !string.IsNullOrEmpty(OverrideRoot) ? OverrideRoot : Path.Combine(TutorialStore.DataRoot, "Profiles");

        public static bool SameName(string a, string b) =>
            string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);

        // A folder name for a trainee's name
        public static string FolderName(string name)
        {
            string s = (name ?? "").Trim();
            var bad = Path.GetInvalidFileNameChars();
            var chars = s.Select(c => bad.Contains(c) || char.IsControl(c) ? '_' : c).ToArray();
            s = new string(chars).Trim().TrimEnd('.', ' ');
            if (s.Length > 48) s = s.Substring(0, 48).TrimEnd('.', ' ');
            return s.Length > 0 && s != "_" ? s : "Trainee";
        }

        // Every trainee
        public static List<TraineeProfile> All()
        {
            var list = new List<TraineeProfile>();
            try
            {
                if (Directory.Exists(Root))
                    foreach (string dir in Directory.GetDirectories(Root).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
                    {
                        var p = Load(dir);
                        if (p != null && !list.Any(o => SameName(o.name, p.name))) list.Add(p);
                    }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] Profiles not read: " + e.Message);
            }
            foreach (string name in EarlierNames())
                if (!list.Any(o => NamesOf(o).Any(n => SameName(n, name))) && !RecycleBin.HoldsTrainee(name))
                    list.Add(new TraineeProfile { name = name.Trim(), Folder = Path.Combine(Root, FolderName(name)), OnDisk = false });
            foreach (var p in list) Count(p);
            return list;
        }

        // Every name a trainee goes by
        public static List<string> NamesOf(TraineeProfile p)
        {
            var names = new List<string>();
            if (p == null) return names;
            void Add(string n)
            {
                if (!string.IsNullOrWhiteSpace(n) && !names.Any(o => SameName(o, n))) names.Add(n.Trim());
            }
            Add(p.name);
            if (p.formerNames != null) foreach (string n in p.formerNames) Add(n);
            return names;
        }

        static bool SameFolder(string a, string b) => RecycleBin.SamePath(a, b);

        static List<string> EarlierNames()
        {
            try
            {
                string path = Path.Combine(Root, "profiles.json");
                if (!File.Exists(path)) return new List<string>();
                var p = JsonUtility.FromJson<Profiles>(File.ReadAllText(path));
                return p?.names?.Where(n => !string.IsNullOrWhiteSpace(n)).ToList() ?? new List<string>();
            }
            catch (Exception)
            {
                return new List<string>();
            }
        }

        static void Count(TraineeProfile p)
        {
            var sessions = Sessions(p);
            p.SessionCount = sessions.Count;
            p.LastSessionAt = sessions.Count > 0 && sessions[0].StartedAt != DateTime.MinValue ? sessions[0].StartedAt : (DateTime?)null;
        }

        static TraineeProfile Load(string dir)
        {
            try
            {
                string path = Path.Combine(dir, ProfileFile);
                if (!File.Exists(path)) return null;
                var p = JsonUtility.FromJson<TraineeProfile>(File.ReadAllText(path));
                if (p == null) return null;
                if (string.IsNullOrWhiteSpace(p.name)) p.name = Path.GetFileName(dir);
                p.cues ??= new CueSettings();
                if (!p.onBodyOffOnce)
                {
                    p.cues.onBody = false;
                    p.onBodyOffOnce = true;
                }
                p.formerNames ??= new List<string>();
                p.recordNames ??= new List<RecordName>();
                p.Folder = dir;
                p.OnDisk = true;
                return p;
            }
            catch (Exception)
            {
                return null;
            }
        }

        // The trainee of that name, or null
        public static TraineeProfile Find(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            return All().FirstOrDefault(p => SameName(p.name, name));
        }

        // The trainee of that name, made on disk when there is none yet
        public static TraineeProfile Create(string name)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0) name = "Trainee";
            var found = Find(name);
            if (found != null && found.OnDisk) return found;
            var p = found ?? new TraineeProfile { name = name };
            p.created = ProfileText.StampOf(DateTime.Now);
            p.Folder = FreeFolder(name);
            Save(p);
            return p;
        }

        static string FreeFolder(string name)
        {
            string baseName = FolderName(name), dir = Path.Combine(Root, baseName);
            for (int i = 2; RecycleBin.HoldsFolder(dir) || (Directory.Exists(dir) && Load(dir) is TraineeProfile other && !SameName(other.name, name)); i++)
                dir = Path.Combine(Root, baseName + " " + i);
            return dir;
        }

        public static void Save(TraineeProfile p)
        {
            if (p == null) return;
            if (string.IsNullOrEmpty(p.Folder)) p.Folder = FreeFolder(p.name);
            if (RecycleBin.HoldsFolder(p.Folder))
            {
                Debug.LogWarning("[XRE] " + p.name + " is in the recycle bin; their profile was not written.");
                return;
            }
            if (string.IsNullOrEmpty(p.created)) p.created = ProfileText.StampOf(DateTime.Now);
            Directory.CreateDirectory(p.Folder);
            p.onBodyOffOnce = true;
            File.WriteAllText(Path.Combine(p.Folder, ProfileFile), JsonUtility.ToJson(p, true));
            p.OnDisk = true;
        }

        public static string Rename(TraineeProfile p, string name)
        {
            name = (name ?? "").Trim();
            if (p == null || name.Length == 0) return "Type a name.";
            if (name == p.name) return null;
            var other = All().FirstOrDefault(o => SameName(o.name, name) && !SameFolder(o.Folder, p.Folder));
            if (other != null) return $"There is already a trainee named {other.name}.";
            p.formerNames ??= new List<string>();
            if (!SameName(p.name, name) && !string.IsNullOrWhiteSpace(p.name) && !p.formerNames.Any(n => SameName(n, p.name))) p.formerNames.Add(p.name.Trim());
            p.formerNames.RemoveAll(n => SameName(n, name));
            if (!p.OnDisk) p.Folder = FreeFolder(name);
            p.name = name;
            Save(p);
            return null;
        }

        public static void MarkTrained(TraineeProfile p, DateTime when)
        {
            if (p == null) return;
            p.lastTrained = ProfileText.StampOf(when);
            Save(p);
        }

        // The trainee chosen by default
        public static TraineeProfile Last(IList<TraineeProfile> all)
        {
            if (all == null || all.Count == 0) return null;
            TraineeProfile best = null;
            foreach (var p in all)
            {
                var at = p.LastActive;
                if (at != null && (best == null || at.Value > best.LastActive.Value)) best = p;
            }
            if (best != null) return best;
            var earlier = EarlierNames();
            for (int i = earlier.Count - 1; i >= 0; i--)
            {
                var p = all.FirstOrDefault(o => SameName(o.name, earlier[i]));
                if (p != null) return p;
            }
            return all[all.Count - 1];
        }

        public static ProfileSession NewSession(string trainee, Tutorial task, DateTime when) => new ProfileSession
        {
            id = when.ToString(FolderStamp, System.Globalization.CultureInfo.InvariantCulture),
            trainee = trainee ?? "",
            started = ProfileText.StampOf(when),
            taskId = task != null ? task.id : "",
            taskTitle = task != null ? task.title : "",
            computer = RecordingInfo.Computer,
        };

        public static string TryFileName(int step, int attempt) => $"step_{step + 1:00}_try_{attempt}.csv";
        public static string TryObjectsFolder(int step, int attempt) => $"step_{step + 1:00}_try_{attempt}_objects";

        public static void SaveTry(TraineeProfile p, ProfileSession s, TryRecord r, List<RecordedFrame> frames, StepObjects objects)
        {
            if (p == null || s == null || r == null) return;
            if (!p.OnDisk) Save(p);
            EnsureFolder(p, s);
            r.framesFile = TryFileName(r.step, r.attempt);
            TutorialStore.WriteFrames(Path.Combine(s.Folder, r.framesFile), frames ?? new List<RecordedFrame>());
            r.objectsFolder = "";
            if (objects != null && !objects.Empty)
            {
                string folder = TryObjectsFolder(r.step, r.attempt);
                TutorialObjectsFile.Save(Path.Combine(s.Folder, folder), new Dictionary<int, StepObjects> { [r.step] = objects });
                r.objectsFolder = folder;
            }
            s.tries.RemoveAll(t => t.step == r.step && t.attempt == r.attempt);
            s.tries.Add(r);
            WriteSession(s);
        }

        public static void SaveSession(ProfileSession s)
        {
            if (s == null || s.Earlier || string.IsNullOrEmpty(s.Folder) || !Directory.Exists(s.Folder)) return;
            WriteSession(s);
        }

        static void WriteSession(ProfileSession s) => File.WriteAllText(Path.Combine(s.Folder, SessionFile), JsonUtility.ToJson(s, true));

        // A record's name
        public static void RenameSession(TraineeProfile p, ProfileSession s, string name)
        {
            if (s == null) return;
            s.name = (name ?? "").Trim();
            if (s.Earlier)
            {
                if (p == null) return;
                p.SetRecordName(s.id, s.name);
                Save(p);
            }
            else if (!string.IsNullOrEmpty(s.Folder) && Directory.Exists(s.Folder)) WriteSession(s);
        }

        static void EnsureFolder(TraineeProfile p, ProfileSession s)
        {
            if (!string.IsNullOrEmpty(s.Folder) && Directory.Exists(s.Folder)) return;
            string root = Path.Combine(p.Folder, SessionsFolder);
            string dir = Path.Combine(root, s.id);
            for (int i = 2; Directory.Exists(dir); i++) dir = Path.Combine(root, s.id + "_" + i);
            Directory.CreateDirectory(dir);
            s.Folder = dir;
            s.id = Path.GetFileName(dir);
            s.trainee = p.name;
        }

        public static List<ProfileSession> Sessions(TraineeProfile p)
        {
            var list = new List<ProfileSession>();
            if (p == null) return list;
            try
            {
                string root = Path.Combine(p.Folder ?? "", SessionsFolder);
                if (!string.IsNullOrEmpty(p.Folder) && Directory.Exists(root))
                    foreach (string dir in Directory.GetDirectories(root))
                    {
                        var s = LoadSession(dir);
                        if (s != null) list.Add(s);
                    }
                foreach (string name in NamesOf(p))
                    foreach (var s in EarlierSessions(name))
                    {
                        s.name = p.RecordNameOf(s.id);
                        list.Add(s);
                    }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] Sessions not read: " + e.Message);
            }
            return list.OrderByDescending(s => s.StartedAt).ThenByDescending(s => s.id, StringComparer.Ordinal).ToList();
        }

        static ProfileSession LoadSession(string dir)
        {
            try
            {
                string path = Path.Combine(dir, SessionFile);
                if (!File.Exists(path)) return null;
                var s = JsonUtility.FromJson<ProfileSession>(File.ReadAllText(path));
                if (s == null) return null;
                s.tries ??= new List<TryRecord>();
                s.Folder = dir;
                return s;
            }
            catch (Exception)
            {
                return null;
            }
        }

        static IEnumerable<ProfileSession> EarlierSessions(string name)
        {
            string root = TutorialStore.SessionsRoot;
            if (string.IsNullOrWhiteSpace(name) || !Directory.Exists(root)) yield break;
            foreach (string dir in Directory.GetDirectories(root))
            {
                SessionRecord rec;
                try
                {
                    string path = Path.Combine(dir, "session.json");
                    rec = File.Exists(path) ? JsonUtility.FromJson<SessionRecord>(File.ReadAllText(path)) : null;
                }
                catch (Exception) { rec = null; }
                if (rec == null || !SameName(rec.learner, name)) continue;
                var s = new ProfileSession
                {
                    id = rec.id ?? Path.GetFileName(dir), trainee = rec.learner, started = rec.date ?? "", taskId = rec.tutorialId ?? "",
                    taskTitle = rec.tutorialTitle ?? "", computer = rec.computer ?? "", sensors = rec.sensors ?? new string[0],
                    Folder = dir, Earlier = true,
                };
                foreach (var t in rec.trials ?? new List<SessionTrial>())
                {
                    var r = new TryRecord
                    {
                        step = 0, attempt = t.index, stepTitle = rec.tutorialTitle ?? "", start = t.recorded ?? "", seconds = t.seconds,
                        trackedSeconds = t.trackedSeconds, framesFile = t.framesFile ?? "",
                    };
                    if (t.trackedSeconds > 0f && !float.IsNaN(t.peakTrunk))
                        r.peaks.Add(new JointPeak { joint = StepCompare.NameOf(CompareJoint.Back), degrees = t.peakTrunk });
                    if (t.trackedSeconds > 0f && !float.IsNaN(t.peakKnee))
                        r.peaks.Add(new JointPeak { joint = StepCompare.NameOf(CompareJoint.Knees), degrees = t.peakKnee });
                    s.tries.Add(r);
                }
                yield return s;
            }
        }

        // a try's recording

        public static List<RecordedFrame> LoadFrames(ProfileSession s, TryRecord r)
        {
            try
            {
                if (s == null || r == null || string.IsNullOrEmpty(r.framesFile)) return new List<RecordedFrame>();
                string path = Path.Combine(s.Folder, r.framesFile);
                return File.Exists(path) ? TutorialStore.ReadFrames(path) : new List<RecordedFrame>();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] A try's frames not read: " + e.Message);
                return new List<RecordedFrame>();
            }
        }

        public static StepObjects LoadObjects(ProfileSession s, TryRecord r)
        {
            if (s == null || r == null || string.IsNullOrEmpty(r.objectsFolder)) return null;
            var steps = TutorialObjectsFile.Load(Path.Combine(s.Folder, r.objectsFolder));
            return steps.TryGetValue(r.step, out var objects) ? objects : null;
        }
    }
}
