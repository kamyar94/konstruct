using System;
using System.Collections.Generic;

namespace XRE.GroupProject.Quest3
{
    // Keeping the link in the Quest-only set, the rules alone so they can be tested
    public sealed class AnchorRules
    {
        public const int BoardMinPoints = 12;
        public const double BoardMaxM = 3.0;
        public const int AnchorMinMarkers = 2;
        public const double AnchorMaxM = 1.8;
        public const double BlendBelowM = 0.03;
        // A view's limit grows with its distance
        public const double BlendPerM = 0.015;
        public const int RefusedViewsToCount = 2;
        public const double BlendSeconds = 1.0;
        public const int RefusalsForCheck = 3;
        public const double RoomHalfM = 2.0, HeadHeightM = 1.8;

        public enum Outcome { NotCounted, Taken, Blended, Refused }
        public enum Kind { Board, Anchor }

        public struct View
        {
            public Kind Kind;
            public string Name;              // "board", or the anchor's letter
            public Rigid InQuest;
            public Rigid InRoom;             // the same board's frame in the room
            public int Points;
            public double DistanceM;         // headset camera to the board
        }

        public struct Decision
        {
            public Outcome Outcome;
            public Rigid Candidate;          // the link the view gives
            public double ShiftM;
            public string Why;
        }

        // The points whose shift decides blend or refuse
        public static IEnumerable<double[]> RoomAround(double[] at)
        {
            foreach (double y in new[] { 0.0, HeadHeightM })
                foreach (double dx in new[] { -RoomHalfM, RoomHalfM })
                    foreach (double dz in new[] { -RoomHalfM, RoomHalfM })
                        yield return new[] { at[0] + dx, y, at[2] + dz };
            yield return (double[])at.Clone();
        }

        public static bool Counts(View v, out string why)
        {
            why = "";
            if (!v.InQuest.Valid || !v.InRoom.Valid) { why = "no pose"; return false; }
            if (v.Kind == Kind.Board && (v.Points < BoardMinPoints || v.DistanceM > BoardMaxM)) { why = "board too far or too little of it"; return false; }
            if (v.Kind == Kind.Anchor && (v.Points < AnchorMinMarkers || v.DistanceM > AnchorMaxM)) { why = "anchor too far"; return false; }
            return true;
        }

        // What a view does to the link
        public static Decision Decide(View v, bool hasLink, Rigid current)
        {
            var d = new Decision { Outcome = Outcome.NotCounted };
            if (!Counts(v, out d.Why)) return d;
            d.Candidate = v.InRoom * v.InQuest.Inverse();
            if (!hasLink)
            {
                d.Outcome = Outcome.Taken;
                d.Why = "new headset room";
                return d;
            }
            d.ShiftM = Rigid.Shift(current, d.Candidate, RoomAround(v.InQuest.T));
            d.Outcome = d.ShiftM < LimitM(v.DistanceM) ? Outcome.Blended : Outcome.Refused;
            d.Why = d.Outcome == Outcome.Blended ? "agrees" : "disagrees";
            return d;
        }

        public static double LimitM(double distanceM) => Math.Max(BlendBelowM, BlendPerM * distanceM);

        // What agreeing views that disagree with the link mean
        public static bool RefusalDoubtsLink(Kind kind) => kind == Kind.Board;

        // Whether the recent disagreeing views count as a refusal
        public static bool RefusalCounts(IReadOnlyList<Rigid> refused, Rigid current, double limitM, double[] around, out double shiftM)
        {
            shiftM = 0.0;
            if (refused == null || refused.Count < RefusedViewsToCount) return false;
            var mean = Rigid.Mean(refused);
            foreach (var r in refused)
                if (Rigid.Shift(mean, r, RoomAround(around)) >= limitM) return false;
            shiftM = Rigid.Shift(current, mean, RoomAround(around));
            return shiftM >= limitM;
        }

        // The board room from the floor board's own frame
        public static Rigid BoardRoom => new Rigid { R = new double[] { 1, 0, 0, 0, 0, -1, 0, 1, 0 }, T = new double[3] };
    }

    // The anchor boards' places on the floor board
    public sealed class AnchorPlaces
    {
        public const int LearnViews = 5, LearnViewsFar = 8;
        public const double LearnSpreadM = 0.015, LearnSpreadDeg = 1.5, MovedM = 0.03;
        public const double LearnMaxM = 2.5, LearnSpreadFarM = 0.03, LearnSpreadFarDeg = 3.0;
        public const double ThroughLinkSeconds = 120.0;

        public sealed class Place
        {
            public Rigid InBoard;
            public int Views;
            public double SpreadM;
            public string At = "";
        }

        readonly Dictionary<string, Place> learned = new Dictionary<string, Place>();
        readonly Dictionary<string, List<(Rigid inBoard, double distanceM)>> recent = new Dictionary<string, List<(Rigid, double)>>();

        public IReadOnlyDictionary<string, Place> Learned => learned;

        public bool TryGet(string name, out Place p) => learned.TryGetValue(name, out p);

        public void Set(string name, Place p) => learned[name] = p;

        // A view near enough, with enough of its markers, to learn from
        public static bool MayLearn(int markers, double distanceM) => markers >= AnchorRules.AnchorMinMarkers && distanceM <= LearnMaxM;

        // An anchor's frame on the floor board from one look
        public static Rigid WithBoard(Rigid boardInQuest, Rigid anchorInQuest) => boardInQuest.Inverse() * anchorInQuest;
        public static Rigid ThroughLink(Rigid link, Rigid anchorInQuest) => AnchorRules.BoardRoom.Inverse() * link * anchorInQuest;

        // Farther than an anchor renews the link from
        public static bool Far(double distanceM) => distanceM > AnchorRules.AnchorMaxM;
        public static int ViewsFor(double distanceM) => Far(distanceM) ? LearnViewsFar : LearnViews;

        public static bool ThroughLink(bool hasLink, double sinceBoardSeconds) =>
            hasLink && sinceBoardSeconds >= 0.0 && sinceBoardSeconds <= ThroughLinkSeconds;

        public bool Forget(string name)
        {
            recent.Remove(name);
            return learned.Remove(name);
        }

        static int Needed(List<(Rigid inBoard, double distanceM)> list)
        {
            for (int i = Math.Max(0, list.Count - LearnViews); i < list.Count; i++)
                if (Far(list[i].distanceM)) return LearnViewsFar;
            return LearnViews;
        }

        // Whether the newest n views agree
        static bool Agree(List<(Rigid inBoard, double distanceM)> list, int n, out Rigid mean, out double spread)
        {
            var views = new List<Rigid>();
            bool far = false;
            for (int i = list.Count - n; i < list.Count; i++) { views.Add(list[i].inBoard); far |= Far(list[i].distanceM); }
            mean = Rigid.Mean(views);
            spread = 0;
            double turn = 0;
            foreach (var r in views)
            {
                spread = Math.Max(spread, Rigid.Distance(r.T, mean.T));
                turn = Math.Max(turn, Rigid.AngleDeg(r, mean));
            }
            return spread <= (far ? LearnSpreadFarM : LearnSpreadM) && turn <= (far ? LearnSpreadFarDeg : LearnSpreadDeg);
        }

        // Learning progress for the card
        public (int agree, int need) Progress(string name)
        {
            if (!recent.TryGetValue(name, out var list) || list.Count == 0) return (0, LearnViews);
            int need = Needed(list), agree = 1;
            for (int k = 2; k <= Math.Min(need, list.Count); k++)
            {
                if (!Agree(list, k, out _, out _)) break;
                agree = k;
            }
            return (agree, need);
        }

        // One view of an anchor's place on the floor board
        public bool Note(string name, Rigid anchorInBoard, string at, double distanceM = 1.0)
        {
            if (!recent.TryGetValue(name, out var list)) recent[name] = list = new List<(Rigid, double)>();
            list.Add((anchorInBoard, distanceM));
            while (list.Count > LearnViewsFar) list.RemoveAt(0);
            int need = Needed(list);
            if (list.Count < need) return false;
            if (!Agree(list, need, out var mean, out double spread)) return false;
            if (learned.TryGetValue(name, out var old) && Rigid.Distance(old.InBoard.T, mean.T) < MovedM
                && Rigid.AngleDeg(old.InBoard, mean) < 2.0)
            {
                old.Views += 1;
                return false;                                    // the same place
            }
            learned[name] = new Place { InBoard = mean, Views = need, SpreadM = spread, At = at };
            list.Clear();
            return true;
        }
    }

    // Tracks which anchor boards the headset sees: distance, markers, learned state, link renewals
    public sealed class AnchorSightings
    {
        public const double InViewSeconds = 3.0;        // seen within this long
        public const int KeepOffsets = 20;
        public static readonly string[] Names = { "A", "B", "C" };

        public sealed class Sight
        {
            public double LastAt = double.NegativeInfinity;
            public double DistanceM;
            public int Markers, Views, Renewals, Learnings;
            public bool Learned, Usable;
            // While not learned
            public bool CanLearn;
            public int Agree, Need = AnchorPlaces.LearnViews;
            public double OffM = double.NaN;
            public readonly List<double> Offsets = new List<double>();
            public double MedianOffM
            {
                get
                {
                    if (Offsets.Count == 0) return double.NaN;
                    var s = new List<double>(Offsets);
                    s.Sort();
                    return s.Count % 2 == 1 ? s[s.Count / 2] : 0.5 * (s[s.Count / 2 - 1] + s[s.Count / 2]);
                }
            }
        }

        readonly Dictionary<string, Sight> sights = new Dictionary<string, Sight>();

        public Sight Get(string name)
        {
            if (!sights.TryGetValue(name, out var s)) sights[name] = s = new Sight();
            return s;
        }

        public bool Has(string name) => sights.ContainsKey(name);

        // One view of an anchor
        public void Seen(string name, double now, double distanceM, int markers, bool learned, bool usable, double offM)
        {
            var s = Get(name);
            s.LastAt = now;
            s.DistanceM = distanceM;
            s.Markers = markers;
            s.Learned = learned;
            s.Usable = usable;
            s.Views++;
            s.OffM = offM;
            if (!double.IsNaN(offM))
            {
                s.Offsets.Add(offM);
                while (s.Offsets.Count > KeepOffsets) s.Offsets.RemoveAt(0);
            }
        }

        public void Renewed(string name) => Get(name).Renewals++;

        public void Learning(string name, bool canLearn, int agree, int need)
        {
            var s = Get(name);
            s.CanLearn = canLearn;
            s.Agree = agree;
            s.Need = need;
        }
        public void LearnedNow(string name) { var s = Get(name); s.Learnings++; s.Learned = true; }

        public bool InView(string name, double now) => sights.TryGetValue(name, out var s) && now - s.LastAt <= InViewSeconds;

        public List<string> InView(double now)
        {
            var out_ = new List<string>();
            foreach (var n in Names) if (InView(n, now)) out_.Add(n);
            return out_;
        }

        // The words beside a seen anchor that is not learned
        public const string LearningNote = " (learning {0} of {1})", TooFarToLearnNote = " (too far to learn)",
                            LookAtBoardNote = " (look at the board first)", TooFarNote = " (too far to use)",
                            HoldStill = " Hold your head still while it learns.";

        public static HeadsetLinkStatus.AnchorWait WaitOf(Sight s) =>
            s.Learned ? HeadsetLinkStatus.AnchorWait.None
            : s.DistanceM > AnchorPlaces.LearnMaxM ? HeadsetLinkStatus.AnchorWait.TooFar
            : s.CanLearn ? HeadsetLinkStatus.AnchorWait.None : HeadsetLinkStatus.AnchorWait.NoFreshReading;

        public bool LearningNow(string name, double now) =>
            InView(name, now) && sights.TryGetValue(name, out var s) && !s.Learned && s.CanLearn && s.DistanceM <= AnchorPlaces.LearnMaxM;

        // The menu's line
        public string MenuLine(double now)
        {
            var parts = new List<string>();
            foreach (var n in InView(now))
            {
                var s = sights[n];
                string note = s.Learned ? (!s.Usable ? TooFarNote : "")
                    : s.DistanceM > AnchorPlaces.LearnMaxM ? TooFarToLearnNote
                    : s.CanLearn ? string.Format(LearningNote, s.Agree, s.Need) : LookAtBoardNote;
                parts.Add("Anchor " + n + note);
            }
            if (parts.Count == 0) return "No anchor board seen now.";
            bool learning = false;
            foreach (var n in InView(now)) learning |= LearningNow(n, now);
            return "Seen now: " + string.Join(", ", parts) + "." + (learning ? HoldStill : "");
        }

        // The log's line
        public string LogLine(double now)
        {
            var parts = new List<string>();
            foreach (var n in InView(now))
            {
                var s = sights[n];
                string off = s.Offsets.Count == 0 ? "" : $", {s.MedianOffM * 100:0.0} cm from the link (median of {s.Offsets.Count})";
                string use = !s.Learned ? (s.CanLearn ? $", learning its place ({s.Agree} of {s.Need} views agree)"
                                                      : ", place not learned yet (seen with the floor board or within 2 min of it, it is learned)")
                    : !s.Usable ? $", too far to use (within {AnchorRules.AnchorMaxM:0.0} m)" : ", used";
                parts.Add($"{n} {s.DistanceM:0.0} m, {s.Markers} markers{use}{off}, renewed the link {s.Renewals} times");
            }
            return parts.Count == 0 ? "none" : string.Join("; ", parts);
        }
    }

    // Blends from the link in use to a new one over BlendSeconds so nothing drawn jumps
    public sealed class LinkBlend
    {
        Rigid from, to;
        double start = double.NegativeInfinity, seconds;

        public bool Running(double now) => now - start < seconds;
        public Rigid Target => to;

        public void Begin(Rigid fromLink, Rigid toLink, double now, double overSeconds = AnchorRules.BlendSeconds)
        {
            from = fromLink;
            to = toLink;
            start = now;
            seconds = Math.Max(1e-3, overSeconds);
        }

        public Rigid At(double now)
        {
            if (!to.Valid) return from;
            double s = Math.Max(0.0, Math.Min(1.0, (now - start) / seconds));
            s = s * s * (3 - 2 * s);
            return Rigid.Lerp(from, to, s);
        }
    }
}
