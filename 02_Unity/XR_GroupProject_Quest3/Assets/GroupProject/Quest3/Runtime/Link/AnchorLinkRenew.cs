using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using XRE.GroupProject.Quest3Tracking;

namespace XRE.GroupProject.Quest3
{
    // The link made and kept from the boards during a Play, with nobody doing anything
    public static class AnchorSheet
    {
        public const double MarkerM = 0.085, GapM = 0.012, SideM = 2 * MarkerM + GapM;
    }

    public sealed class AnchorLinkRenew : MonoBehaviour
    {
        public const float LookEverySeconds = 0.5f;
        public const float LookEverySecondsUnlinked = 0.25f;
        public const int FramesPerView = 3;
        public const double HeadStillM = 0.02, HeadStillDeg = 2.0;

        readonly List<(QuestCameraFrame frame, string file)> recent = new List<(QuestCameraFrame, string)>();
        readonly AnchorPlaces places = new AnchorPlaces();
        readonly AnchorSightings sightings = new AnchorSightings();
        QuestCameraFeed subscribed;
        bool wantPictures, asking;
        int lastFrame = -1;
        float lastAsk = -10f, lastSeenTick = -10f;

        public AnchorRules.Decision LastDecision { get; private set; }
        public string LastWhy { get; private set; } = "";
        public AnchorPlaces Places => places;
        public AnchorSightings Sightings => sightings;

        // The log line and the seen file
        public const double SeenLogSeconds = 30.0, SeenFileSeconds = 2.0;
        string lastSeenSet = "";
        double lastSeenLog = double.NegativeInfinity, lastSeenFile = double.NegativeInfinity;

        void Start()
        {
            LoadPlaces();
            TellAnchors();
            TellSeen(Time.realtimeSinceStartupAsDouble, true);
        }

        // Which anchor boards are in view
        void TellSeen(double now, bool looked)
        {
            var inView = sightings.InView(now);
            var seen = new bool[3];
            for (int i = 0; i < 3; i++) seen[i] = inView.Contains(AnchorSightings.Names[i]);
            HeadsetLinkStatus.SetAnchorsSeen(seen, sightings.MenuLine(now));
            var agree = new int[3];
            var need = new int[3];
            var learning = new bool[3];
            var waits = new HeadsetLinkStatus.AnchorWait[3];
            for (int i = 0; i < 3; i++)
            {
                string n = AnchorSightings.Names[i];
                var (a, k) = places.Progress(n);
                agree[i] = a;
                need[i] = k;
                learning[i] = sightings.LearningNow(n, now);
                waits[i] = seen[i] ? AnchorSightings.WaitOf(sightings.Get(n)) : HeadsetLinkStatus.AnchorWait.None;
            }
            HeadsetLinkStatus.SetAnchorsLearning(agree, need, learning, waits);
            string set = string.Join(",", inView);
            if (set != lastSeenSet || (looked && inView.Count > 0 && now - lastSeenLog >= SeenLogSeconds))
            {
                Debug.Log("[XRE] Headset link: anchor boards in view: " + sightings.LogLine(now) + ".");
                lastSeenLog = now;
                lastSeenSet = set;
            }
            if (looked && (inView.Count > 0 || set != "") && now - lastSeenFile >= SeenFileSeconds) { lastSeenFile = now; SaveSeen(now); }
        }

        void SaveSeen(double now)
        {
            var sb = new StringBuilder("{\n \"about\": " + LinkFiles.Str("The Quest anchor boards the headset saw in this Play: each one's latest "
                + "distance (m) and markers, whether its place on the floor board is learned, whether that view was near enough to use, "
                + "the link it gives from the link in use (cm; learned ones), and how often it renewed the link.") +
                ",\n \"at\": " + LinkFiles.Str(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)) +
                ",\n \"space\": " + LinkFiles.Str(QuestTrackingSpace.Id ?? "") +
                ",\n \"line\": " + LinkFiles.Str(sightings.MenuLine(now)) + ",\n \"anchors\": {");
            bool first = true;
            foreach (var n in AnchorSightings.Names)
            {
                if (!sightings.Has(n)) continue;
                var s = sightings.Get(n);
                sb.Append(first ? "\n" : ",\n").Append("  ").Append(LinkFiles.Str(n)).Append(": {\"in_view\": ").Append(sightings.InView(n, now) ? "true" : "false")
                  .Append(", \"seconds_ago\": ").Append(LinkFiles.Num(Math.Round(now - s.LastAt, 1)))
                  .Append(", \"distance_m\": ").Append(LinkFiles.Num(Math.Round(s.DistanceM, 3)))
                  .Append(", \"markers\": ").Append(s.Markers).Append(", \"views\": ").Append(s.Views)
                  .Append(", \"learned\": ").Append(s.Learned ? "true" : "false").Append(", \"usable\": ").Append(s.Usable ? "true" : "false")
                  .Append(", \"off_cm_last\": ").Append(LinkFiles.Num(double.IsNaN(s.OffM) ? double.NaN : Math.Round(s.OffM * 100, 2)))
                  .Append(", \"off_cm_median\": ").Append(LinkFiles.Num(double.IsNaN(s.MedianOffM) ? double.NaN : Math.Round(s.MedianOffM * 100, 2)))
                  .Append(", \"renewals\": ").Append(s.Renewals).Append(", \"learnings\": ").Append(s.Learnings).Append('}');
                first = false;
            }
            sb.Append("\n }\n}\n");
            try { LinkFiles.WriteAtomically(LinkFiles.AnchorsSeenFile, sb.ToString()); }
            catch (Exception e) { Debug.LogWarning("[XRE] The anchor boards seen could not be saved: " + e.Message); }
        }

        void TellAnchors()
        {
            var names = new[] { "A", "B", "C" };
            var learned = new bool[3];
            var at = new Vector2[3];
            for (int i = 0; i < 3; i++)
            {
                at[i] = new Vector2(float.NaN, float.NaN);
                if (!places.TryGet(names[i], out var p)) continue;
                learned[i] = true;
                double half = AnchorSheet.SideM / 2;
                var mid = (AnchorRules.BoardRoom * p.InBoard).Apply(new[] { half, half, 0.0 });
                at[i] = new Vector2((float)mid[0], -(float)mid[2]);
            }
            QuestSetup.SetAnchors(learned, at);
        }

        void OnDestroy()
        {
            if (subscribed != null) subscribed.FrameReady -= OnFrame;
        }

        void Update()
        {
            var feed = QuestCameraFeed.Instance;
            if (feed != subscribed)
            {
                if (subscribed != null) subscribed.FrameReady -= OnFrame;
                subscribed = feed;
                if (feed != null) feed.FrameReady += OnFrame;
            }
            var link = QuestRoomLink.Instance;
            wantPictures = false;
            if (Time.unscaledTime - lastSeenTick >= 0.5f) { lastSeenTick = Time.unscaledTime; TellSeen(Time.realtimeSinceStartupAsDouble, false); }
            if (feed == null || link == null || link.Pressing) return;
            if (!QuestSession.Ready) { LastWhy = "waiting for the headset's session"; return; }
            feed.Want(2f);
            float every = HeadsetLinkStatus.HasLink ? LookEverySeconds : LookEverySecondsUnlinked;
            wantPictures = !asking && Time.unscaledTime - lastAsk >= every;
            if (!wantPictures || recent.Count < FramesPerView || !HeadStill()) return;
            lastAsk = Time.unscaledTime;
            var frames = recent.GetRange(recent.Count - FramesPerView, FramesPerView);
            recent.Clear();
            string space = frames[frames.Count - 1].frame.Space ?? "";
            var sb = new StringBuilder("\"cmd\":\"look\",\"frames\":[");
            for (int i = 0; i < frames.Count; i++)
            {
                var f = frames[i].frame;
                var p = f.PoseTracking;
                sb.Append(i == 0 ? "" : ",").Append("{\"file\":").Append(LinkFiles.Str(frames[i].file))
                  .Append(",\"K\":").Append(LinkFiles.Arr(f.Fx, f.Fy, f.Cx, f.Cy))
                  .Append(",\"pos\":").Append(LinkFiles.Arr(p.position.x, p.position.y, p.position.z))
                  .Append(",\"rot\":").Append(LinkFiles.Arr(p.rotation.x, p.rotation.y, p.rotation.z, p.rotation.w))
                  .Append(",\"flip\":").Append(link.Flip()).Append('}');
            }
            sb.Append(']');
            asking = link.Reader.Ask(sb.ToString(), a =>
            {
                asking = false;
                link.Learn(a);
                OnLook(a, space);
            });
        }

        void OnFrame(QuestCameraFrame f)
        {
            if (!wantPictures || f.Number == lastFrame) return;
            lastFrame = f.Number;
            if (recent.Count > 0 && f.Time - recent[recent.Count - 1].frame.Time < 0.1) return;   // about 10 a second at most
            byte[] jpg = subscribed != null ? subscribed.EncodeJpg(90) : null;
            if (jpg == null) return;
            string file = Path.Combine(Application.temporaryCachePath, $"quest_look_{f.Number % 8}.jpg");
            try { File.WriteAllBytes(file, jpg); }
            catch (Exception) { return; }
            recent.RemoveAll(x => x.file == file);
            recent.Add((f, file));
            while (recent.Count > 6) recent.RemoveAt(0);
        }

        bool HeadStill()
        {
            int n = recent.Count;
            var b = recent[n - 1].frame;
            for (int i = n - FramesPerView; i < n - 1; i++)
            {
                var a = recent[i].frame;
                if (Vector3.Distance(a.PoseTracking.position, b.PoseTracking.position) > HeadStillM
                    || Quaternion.Angle(a.PoseTracking.rotation, b.PoseTracking.rotation) > HeadStillDeg || a.Space != b.Space) return false;
            }
            return true;
        }

        static bool Pose(Dictionary<string, object> d, out Rigid r, out int points, out double distance)
        {
            r = default;
            points = 0;
            distance = 99;
            if (d == null) return false;
            var R = LinkFiles.RowsOf(d.TryGetValue("R", out var ro) ? ro : null);
            var t = LinkFiles.Vec(d.TryGetValue("t", out var to) ? to : null);
            if (R == null || t == null) return false;
            r = Rigid.From(R, t);
            points = (int)LinkFiles.D(d, d.ContainsKey("points") ? "points" : "markers", 0);
            distance = LinkFiles.D(d, "distance_m", 99);
            return r.Valid;
        }

        void OnLook(Dictionary<string, object> answer, string space)
        {
            if (answer == null || !LinkFiles.B(answer, "ok")) return;
            if (space != QuestTrackingSpace.Id) { LastWhy = "headset room changed"; return; }
            string at = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            answer.TryGetValue("board", out var bo);
            bool hasBoard = Pose(bo as Dictionary<string, object>, out var boardInQuest, out int boardPoints, out double boardDist);
            var anchors = answer.TryGetValue("anchors", out var ao) ? ao as Dictionary<string, object> : null;
            LearnPlaces(anchors, hasBoard && boardPoints >= AnchorRules.BoardMinPoints && boardDist <= 2.0, boardInQuest, at);
            NoteSightings(anchors);

            AnchorRules.View? view = null;
            if (hasBoard)
                view = new AnchorRules.View
                {
                    Kind = AnchorRules.Kind.Board, Name = "board", InQuest = boardInQuest, InRoom = AnchorRules.BoardRoom,
                    Points = boardPoints, DistanceM = boardDist,
                };
            if ((view == null || !AnchorRules.Counts(view.Value, out _)) && anchors != null)
            {
                double best = double.MaxValue;
                foreach (var kv in anchors)
                {
                    if (!places.TryGet(kv.Key, out var place)) continue;
                    if (!Pose(kv.Value as Dictionary<string, object>, out var anchorInQuest, out int markers, out double dist)) continue;
                    var v = new AnchorRules.View
                    {
                        Kind = AnchorRules.Kind.Anchor, Name = kv.Key, InQuest = anchorInQuest,
                        InRoom = AnchorRules.BoardRoom * place.InBoard, Points = markers, DistanceM = dist,
                    };
                    if (AnchorRules.Counts(v, out _) && dist < best) { best = dist; view = v; }
                }
            }
            if (view == null) { LastWhy = "no board in view"; return; }
            bool has = HeadsetLinkStatus.HasLink;
            var current = has ? LinkFiles.ToRigid(HeadsetLinkStatus.Current) : Rigid.Identity;
            var d = AnchorRules.Decide(view.Value, has, current);
            LastDecision = d;
            LastWhy = d.Why;
            string by = view.Value.Kind == AnchorRules.Kind.Board ? "board" : "anchor " + view.Value.Name;
            if (view.Value.Kind == AnchorRules.Kind.Board && (d.Outcome == AnchorRules.Outcome.Taken || d.Outcome == AnchorRules.Outcome.Blended))
                boardAgreedAt = Time.realtimeSinceStartupAsDouble;
            switch (d.Outcome)
            {
                case AnchorRules.Outcome.Taken:
                    if (view.Value.Kind == AnchorRules.Kind.Anchor) sightings.Renewed(view.Value.Name);
                    renewals.Clear();
                    renewals.Add((Time.realtimeSinceStartupAsDouble, d.Candidate));
                    LinkFiles.SaveLink(d.Candidate, by, double.NaN, space);
                    Debug.Log($"[XRE] Headset link: linked to the room from the {(view.Value.Kind == AnchorRules.Kind.Board ? "floor board" : by)} " +
                              $"({view.Value.DistanceM:0.0} m away, headset room {space}).");
                    break;
                case AnchorRules.Outcome.Blended:
                    if (view.Value.Kind == AnchorRules.Kind.Anchor) sightings.Renewed(view.Value.Name);
                    refused.Clear();
                    Renew(d.Candidate, by, space);
                    break;
                case AnchorRules.Outcome.Refused:
                {
                    double now = Time.realtimeSinceStartupAsDouble;
                    refused.Add((now, d.Candidate));
                    refused.RemoveAll(r => now - r.time > RenewSeconds);
                    while (refused.Count > RenewMean) refused.RemoveAt(0);
                    var links = new List<Rigid>();
                    foreach (var r in refused) links.Add(r.link);
                    double limit = AnchorRules.LimitM(view.Value.DistanceM);
                    string what = view.Value.Kind == AnchorRules.Kind.Board ? "floor board" : by;
                    if (AnchorRules.RefusalCounts(links, current, limit, view.Value.InQuest.T, out double off) && !AnchorRules.RefusalDoubtsLink(view.Value.Kind))
                    {
                        refused.Clear();
                        if (places.Forget(view.Value.Name))
                        {
                            SavePlaces();
                            TellAnchors();
                            sightings.Get(view.Value.Name).Learned = false;
                        }
                        Debug.Log($"[XRE] Headset link: anchor {view.Value.Name}'s views agree with each other but not with the link ({off * 100:0.0} cm off): " +
                                  "it seems moved, so its place is learned again when it is seen with the floor board.");
                    }
                    else if (AnchorRules.RefusalCounts(links, current, limit, view.Value.InQuest.T, out off))
                    {
                        HeadsetLinkStatus.Refused(AnchorRules.RefusalsForCheck);
                        Debug.Log($"[XRE] Headset link: {links.Count} views of the {what} agree with each other but not with the link ({off * 100:0.0} cm off)" +
                                  (HeadsetLinkStatus.State == HeadsetLinkStatus.LinkState.Check ? ": check the link." : "."));
                    }
                    else if (now - lastStrayLogged > 30.0)
                    {
                        lastStrayLogged = now;
                        Debug.Log($"[XRE] Headset link: a view of the {what} {view.Value.DistanceM:0.0} m away was left out ({d.ShiftM * 100:0.0} cm off, " +
                                  $"over the {limit * 100:0.0} cm limit there).");
                    }
                    break;
                }
            }
        }

        // The anchors' places on the floor board, learned from one look's answer
        void LearnPlaces(Dictionary<string, object> anchors, bool withBoard, Rigid boardInQuest, string at)
        {
            if (anchors == null) return;
            double now = Time.realtimeSinceStartupAsDouble;
            bool through = !withBoard && AnchorPlaces.ThroughLink(HeadsetLinkStatus.HasLink, SinceBoard(now));
            var link = through ? LinkFiles.ToRigid(HeadsetLinkStatus.Current) : Rigid.Identity;
            var learnedNow = new List<string>();
            foreach (var kv in anchors)
            {
                if (Array.IndexOf(AnchorSightings.Names, kv.Key) < 0) continue;
                if (!Pose(kv.Value as Dictionary<string, object>, out var anchorInQuest, out int markers, out double dist)) continue;
                bool known = places.TryGet(kv.Key, out _);
                bool can = AnchorPlaces.MayLearn(markers, dist) && (withBoard || (through && !known));
                if (can)
                {
                    var inBoard = withBoard ? AnchorPlaces.WithBoard(boardInQuest, anchorInQuest) : AnchorPlaces.ThroughLink(link, anchorInQuest);
                    if (places.Note(kv.Key, inBoard, at, dist)) learnedNow.Add(kv.Key);
                }
                var (agree, need) = places.Progress(kv.Key);
                sightings.Learning(kv.Key, can, agree, need);
            }
            if (learnedNow.Count == 0) return;
            foreach (var n in learnedNow) sightings.LearnedNow(n);
            SavePlaces();
            TellAnchors();
            Debug.Log($"[XRE] Headset link: anchor {string.Join(", ", learnedNow)}'s place on the floor board was learned " +
                      $"{(withBoard ? "with the floor board in view" : "through the link")} ({places.Learned.Count} of 3).");
        }

        double boardAgreedAt = double.NegativeInfinity;
        double SinceBoard(double now)
        {
            double since = now - boardAgreedAt;
            var l = HeadsetLinkStatus.Current;
            if (HeadsetLinkStatus.HasLink && !(l.By ?? "").StartsWith("anchor", StringComparison.Ordinal)
                && DateTime.TryParseExact(l.At ?? "", "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var made))
                since = Math.Min(since, Math.Max(0.0, (DateTime.Now - made).TotalSeconds));
            return since;
        }

        // Each anchor in a look's answer, for the log, the menu and the seen file
        void NoteSightings(Dictionary<string, object> anchors)
        {
            if (anchors == null) return;
            double now = Time.realtimeSinceStartupAsDouble;
            bool has = HeadsetLinkStatus.HasLink;
            var current = has ? LinkFiles.ToRigid(HeadsetLinkStatus.Current) : Rigid.Identity;
            foreach (var kv in anchors)
            {
                if (Array.IndexOf(AnchorSightings.Names, kv.Key) < 0) continue;
                if (!Pose(kv.Value as Dictionary<string, object>, out var anchorInQuest, out int markers, out double dist)) continue;
                bool learned = places.TryGet(kv.Key, out var place);
                var v = new AnchorRules.View
                {
                    Kind = AnchorRules.Kind.Anchor, Name = kv.Key, InQuest = anchorInQuest,
                    InRoom = learned ? AnchorRules.BoardRoom * place.InBoard : AnchorRules.BoardRoom, Points = markers, DistanceM = dist,
                };
                bool usable = learned && AnchorRules.Counts(v, out _);
                double off = double.NaN;
                if (learned && has && anchorInQuest.Valid)
                    off = Rigid.Shift(current, v.InRoom * anchorInQuest.Inverse(), AnchorRules.RoomAround(anchorInQuest.T));
                sightings.Seen(kv.Key, now, dist, markers, learned, usable, off);
            }
            TellSeen(now, true);
        }

        // Renewals
        public const int RenewMean = 8, RenewMinViews = 3;
        public const double RenewSeconds = 15.0, RenewMoveM = 0.003;
        readonly List<(double time, Rigid link)> renewals = new List<(double, Rigid)>();
        readonly List<(double time, Rigid link)> refused = new List<(double, Rigid)>();
        double lastLogged = double.NegativeInfinity, lastStrayLogged = double.NegativeInfinity;

        void Renew(Rigid candidate, string by, string space)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            renewals.Add((now, candidate));
            renewals.RemoveAll(r => now - r.time > RenewSeconds);
            while (renewals.Count > RenewMean) renewals.RemoveAt(0);
            var list = new List<Rigid>();
            foreach (var r in renewals) list.Add(r.link);
            var mean = Rigid.Mean(list);
            var current = LinkFiles.ToRigid(HeadsetLinkStatus.Current);
            double move = Rigid.Shift(current, mean, AnchorRules.RoomAround(current.Inverse().Apply(new double[3])));
            if (move < RenewMoveM || list.Count < RenewMinViews)
            {
                HeadsetLinkStatus.Renewed();
                return;
            }
            LinkFiles.SaveLink(mean, by, move, space);
            if (now - lastLogged > 30.0)
            {
                lastLogged = now;
                Debug.Log($"[XRE] Headset link: renewed from the {(by == "board" ? "floor board" : by)}, moved {move * 100:0.0} cm (mean of {list.Count} views).");
            }
        }

        // the anchors' places on disk

        void LoadPlaces()
        {
            try
            {
                if (!File.Exists(LinkFiles.AnchorsFile) || !(MiniJson.Parse(File.ReadAllText(LinkFiles.AnchorsFile)) is Dictionary<string, object> d)) return;
                if (!(d.TryGetValue("anchors", out var ao) && ao is Dictionary<string, object> anchors)) return;
                foreach (var kv in anchors)
                {
                    if (!(kv.Value is Dictionary<string, object> a)) continue;
                    var R = LinkFiles.RowsOf(a.TryGetValue("R", out var ro) ? ro : null);
                    var t = LinkFiles.Vec(a.TryGetValue("t", out var to) ? to : null);
                    if (R == null || t == null) continue;
                    places.Set(kv.Key, new AnchorPlaces.Place
                    {
                        InBoard = Rigid.From(R, t), Views = (int)LinkFiles.D(a, "views", 0), SpreadM = LinkFiles.D(a, "spread_m", -1),
                        At = LinkFiles.S(a, "at"),
                    });
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] The anchor boards' places could not be read: " + e.Message);
            }
        }

        void SavePlaces()
        {
            var sb = new StringBuilder("{\n \"about\": " + LinkFiles.Str("The Quest anchor boards' places on the floor board (its own frame: "
                + "corner 1 at the origin, x along corner 1 to 2, y along corner 1 to 4, z into the floor): p_board = R p_anchor + t, "
                + "right-handed, metres; learned while the headset saw each anchor with the floor board.") + ",\n \"anchors\": {");
            bool first = true;
            foreach (var kv in places.Learned)
            {
                var p = kv.Value;
                sb.Append(first ? "\n" : ",\n").Append("  ").Append(LinkFiles.Str(kv.Key)).Append(": {\"R\": ").Append(LinkFiles.Rows(p.InBoard.R))
                  .Append(", \"t\": ").Append(LinkFiles.Arr(p.InBoard.T)).Append(", \"views\": ").Append(p.Views)
                  .Append(", \"spread_m\": ").Append(LinkFiles.Num(p.SpreadM)).Append(", \"at\": ").Append(LinkFiles.Str(p.At)).Append('}');
                first = false;
            }
            sb.Append("\n }\n}\n");
            try { LinkFiles.WriteAtomically(LinkFiles.AnchorsFile, sb.ToString()); }
            catch (Exception e) { Debug.LogWarning("[XRE] The anchor boards' places could not be saved: " + e.Message); }
        }
    }
}
