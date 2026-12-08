using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace XRE.GroupProject
{
    // One object at one instant of a recorded step
    public sealed class ObjectTrackFrame
    {
        public float t;
        public string id = "";
        public int state;
        public Vector3 p;
        public Quaternion q = Quaternion.identity;
        public bool hands;
        public Vector3 handP;
        public Quaternion handQ = Quaternion.identity;
        public Vector3 spine, left, right;
        public int held;
        public int hand;                         // while held
    }

    // A box not in the step, watched while the step is recorded
    public sealed class HandledObject
    {
        public readonly ObjectSpec Spec;
        public readonly List<ObjectTrackFrame> Frames = new List<ObjectTrackFrame>();
        public float HeldSeconds { get; private set; }
        public float Moved { get; private set; }
        float lastT = -1f;
        bool started;
        Vector3 first;

        public HandledObject(ObjectSpec spec) => Spec = spec;

        public void Add(ObjectTrackFrame f)
        {
            if (f == null || f.state == 0) return;
            Frames.Add(f);
            float dt = lastT < 0f ? 0f : Mathf.Clamp(f.t - lastT, 0f, 0.2f);
            lastT = f.t;
            if (f.held != 0 || f.hands) HeldSeconds += dt;
            if (!started)
            {
                started = true;
                first = f.p;
            }
            Moved = Mathf.Max(Moved, (f.p - first).magnitude);
        }

        public bool Joins => Frames.Count > 0 && (HeldSeconds >= TrainingObjects.HandledSeconds || Moved >= TrainingObjects.HandledMove);
    }

    // The objects of one recorded step and their movement
    public sealed class StepObjects
    {
        public readonly List<ObjectSpec> Objects = new List<ObjectSpec>();
        public readonly List<ObjectTrackFrame> Frames = new List<ObjectTrackFrame>();

        public float Duration => Frames.Count > 0 ? Frames[Frames.Count - 1].t : 0f;
        public bool Empty => Objects.Count == 0;

        Dictionary<string, List<ObjectTrackFrame>> byId;
        List<float> times;
        List<ObjectTrackFrame> keys;

        public void Changed()
        {
            byId = null;
            times = null;
            keys = null;
        }

        void Index()
        {
            if (byId != null) return;
            byId = new Dictionary<string, List<ObjectTrackFrame>>();
            foreach (var f in Frames.OrderBy(f => f.t))
            {
                if (!byId.TryGetValue(f.id, out var l)) byId[f.id] = l = new List<ObjectTrackFrame>();
                l.Add(f);
            }
            keys = new List<ObjectTrackFrame>();
            float last = float.NegativeInfinity;
            foreach (var f in Frames.OrderBy(f => f.t))
                if (f.t > last + 1e-4f) { keys.Add(f); last = f.t; }
            times = keys.Select(k => k.t).ToList();
        }

        public bool Sample(string id, float t, out ObjectTrackFrame a, out ObjectTrackFrame b, out float share)
        {
            Index();
            a = b = null;
            share = 0f;
            if (!byId.TryGetValue(id, out var l) || l.Count == 0) return false;
            int lo = 0, hi = l.Count - 1;
            if (t <= l[0].t) { a = b = l[0]; return true; }
            if (t >= l[hi].t) { a = b = l[hi]; return true; }
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (l[mid].t <= t) lo = mid; else hi = mid;
            }
            a = l[lo];
            b = l[hi];
            share = b.t - a.t > 1e-5f ? Mathf.Clamp01((t - a.t) / (b.t - a.t)) : 0f;
            return true;
        }

        public float MatchTime(Vector3 spine, Vector3 left, Vector3 right, ref int last)
        {
            Index();
            if (keys.Count == 0) return -1f;
            float Cost(int i)
            {
                var k = keys[i];
                return (k.spine - spine).sqrMagnitude + 0.5f * ((k.left - left).sqrMagnitude + (k.right - right).sqrMagnitude);
            }
            int best = -1;
            float bestCost = float.MaxValue;
            if (last >= 0 && last < keys.Count)
            {
                for (int i = Math.Max(0, last - 15); i < Math.Min(keys.Count, last + 30); i++)
                {
                    float c = Cost(i);
                    if (c < bestCost) { bestCost = c; best = i; }
                }
            }
            if (best < 0 || bestCost > 0.01f)
            {
                for (int i = 0; i < keys.Count; i++)
                {
                    float c = Cost(i);
                    if (c < bestCost) { bestCost = c; best = i; }
                }
            }
            last = best;
            return keys[best].t;
        }

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        const string Header = "t,id,state,px,py,pz,qx,qy,qz,qw,hands,hx,hy,hz,hqx,hqy,hqz,hqw,sx,sy,sz,lx,ly,lz,rx,ry,rz,held,hand";

        public static void WriteFrames(string path, IEnumerable<ObjectTrackFrame> frames)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using var w = new StreamWriter(path, false, new UTF8Encoding(false));
            w.WriteLine(Header);
            var sb = new StringBuilder(256);
            foreach (var f in frames)
            {
                sb.Clear();
                sb.Append(F(f.t)).Append(',').Append(f.id.Replace(",", "_")).Append(',').Append(f.state.ToString(Inv));
                V(sb, f.p); Q(sb, f.q);
                sb.Append(',').Append(f.hands ? '1' : '0');
                V(sb, f.handP); Q(sb, f.handQ);
                V(sb, f.spine); V(sb, f.left); V(sb, f.right);
                sb.Append(',').Append(f.held.ToString(Inv));
                sb.Append(',').Append(f.hand.ToString(Inv));
                w.WriteLine(sb.ToString());
            }
        }

        public static List<ObjectTrackFrame> ReadFrames(string path)
        {
            var list = new List<ObjectTrackFrame>();
            if (!File.Exists(path)) return list;
            foreach (string line in File.ReadLines(path).Skip(1))
            {
                string[] c = line.Split(',');
                if (c.Length < 27) continue;
                try
                {
                    list.Add(new ObjectTrackFrame
                    {
                        t = P(c[0]), id = c[1], state = (int)P(c[2]),
                        p = new Vector3(P(c[3]), P(c[4]), P(c[5])), q = new Quaternion(P(c[6]), P(c[7]), P(c[8]), P(c[9])),
                        hands = c[10] == "1",
                        handP = new Vector3(P(c[11]), P(c[12]), P(c[13])), handQ = new Quaternion(P(c[14]), P(c[15]), P(c[16]), P(c[17])),
                        spine = new Vector3(P(c[18]), P(c[19]), P(c[20])), left = new Vector3(P(c[21]), P(c[22]), P(c[23])),
                        right = new Vector3(P(c[24]), P(c[25]), P(c[26])), held = c.Length >= 28 ? (int)P(c[27]) : 0,
                        hand = c.Length >= 29 ? (int)P(c[28]) : ObjectHolds.Both,
                    });
                }
                catch (FormatException) { }
            }
            return list;
        }

        static void V(StringBuilder sb, Vector3 v) => sb.Append(',').Append(F(v.x)).Append(',').Append(F(v.y)).Append(',').Append(F(v.z));
        static void Q(StringBuilder sb, Quaternion q) => sb.Append(',').Append(F(q.x)).Append(',').Append(F(q.y)).Append(',').Append(F(q.z)).Append(',').Append(F(q.w));
        static string F(float v) => float.IsNaN(v) || float.IsInfinity(v) ? "0" : v.ToString("0.#####", Inv);
        static float P(string s) => float.Parse(s, Inv);
    }

    [Serializable]
    public sealed class StepObjectsEntry
    {
        public int step;
        public string framesFile = "";
        public float seconds;
        public List<ObjectSpec> objects = new List<ObjectSpec>();
    }

    // objects.json in a tutorial's folder
    [Serializable]
    public sealed class TutorialObjectsFile
    {
        public string format = "ite-step-objects-1";
        public List<StepObjectsEntry> steps = new List<StepObjectsEntry>();

        public static string PathOf(string tutorialDir) => Path.Combine(tutorialDir, "objects.json");

        public static void Save(string tutorialDir, IDictionary<int, StepObjects> steps)
        {
            var file = new TutorialObjectsFile();
            foreach (var kv in steps.OrderBy(k => k.Key))
            {
                if (kv.Value == null || kv.Value.Empty) continue;
                var e = new StepObjectsEntry { step = kv.Key, objects = kv.Value.Objects.Select(o => o.Copy()).ToList(), seconds = kv.Value.Duration };
                if (kv.Value.Frames.Count > 0)
                {
                    e.framesFile = $"steps/step_{kv.Key + 1:00}_objects.csv";
                    StepObjects.WriteFrames(Path.Combine(tutorialDir, e.framesFile), kv.Value.Frames);
                }
                file.steps.Add(e);
            }
            string path = PathOf(tutorialDir);
            if (file.steps.Count == 0)
            {
                if (File.Exists(path)) File.Delete(path);
                return;
            }
            Directory.CreateDirectory(tutorialDir);
            File.WriteAllText(path, JsonUtility.ToJson(file, true));
        }

        public static Dictionary<int, StepObjects> Load(string tutorialDir)
        {
            var result = new Dictionary<int, StepObjects>();
            try
            {
                string path = PathOf(tutorialDir);
                if (!File.Exists(path)) return result;
                var file = JsonUtility.FromJson<TutorialObjectsFile>(File.ReadAllText(path));
                if (file?.steps == null) return result;
                foreach (var e in file.steps)
                {
                    var s = new StepObjects();
                    s.Objects.AddRange(e.objects ?? new List<ObjectSpec>());
                    if (!string.IsNullOrEmpty(e.framesFile)) s.Frames.AddRange(StepObjects.ReadFrames(Path.Combine(tutorialDir, e.framesFile)));
                    result[e.step] = s;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[XRE] Objects of the tutorial not read: " + ex.Message);
            }
            return result;
        }
    }
}
