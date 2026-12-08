using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using XRE.GroupProject.Quest3Tracking;

namespace XRE.GroupProject.Quest3
{
    // The link between the headset's room and the room in the Quest-only set
    [DefaultExecutionOrder(-50)]
    public sealed class QuestRoomLink : MonoBehaviour
    {
        public const float PressSeconds = 3f;           // pictures saved at the press
        public const float PressFramesPerSecond = 8f;
        public const float CameraLookSeconds = 0.33f;
        public const float AimSeconds = 10f, AimFreshSeconds = 2f, FreshSeconds = 30f;
        public const int AimPoints = 8;                 // board points a live look needs

        public static QuestRoomLink Instance { get; private set; }

        public LinkReader Reader { get; } = new LinkReader();

        public bool HasApplied { get; private set; }
        public Pose Applied { get; private set; } = Pose.identity;
        public Rigid AppliedRigid { get; private set; } = Rigid.Identity;

        // How the camera's pictures are stored
        public bool? PicturesUpsideDown { get; set; }

        readonly LinkBlend blend = new LinkBlend();
        int seenVersion = -1;
        DateTime linkFileTime;
        string linkKey = "";
        float lastLook = -10f;
        bool looking, pressing, lookDue, aiming;
        float lastPointsAt = -10f;

        public bool Pressing => pressing;
        QuestCameraFeed subscribed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, __) => Ensure();
            Ensure();
        }

        // One per scene that holds the Quest rig
        public static QuestRoomLink Ensure()
        {
            if (Instance != null) return Instance;
            if (QuestRig.Instance == null) return null;
            var go = new GameObject("Quest Room Link");
            var link = go.AddComponent<QuestRoomLink>();
            go.AddComponent<AnchorLinkRenew>();
            go.AddComponent<QuestFrameSender>();
            go.AddComponent<TrainingArea>();
            go.AddComponent<RealRoomView>();
            return link;
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            QuestSetup.Calibrating += StartPress;
        }

        void OnDestroy()
        {
            QuestSetup.Calibrating -= StartPress;
            if (subscribed != null) subscribed.FrameReady -= OnFrame;
            if (Instance != this) return;
            Instance = null;
            Reader.Dispose();
        }

        void OnApplicationQuit() => Reader.Dispose();

        void Update()
        {
            LinkMainThread.Pump();
            var feed = QuestCameraFeed.Instance;
            if (feed != subscribed)
            {
                if (subscribed != null) subscribed.FrameReady -= OnFrame;
                subscribed = feed;
                if (feed != null) feed.FrameReady += OnFrame;
            }
            QuestTrackingSpace.Watch();
            HeadsetLinkStatus.SetSpace(QuestTrackingSpace.Id);
            ReadLinkFile();
            UpdateApplied();
            ReaderReason();
            lookDue = (QuestSetup.CameraWanted || aiming) && !looking && Time.unscaledTime - lastLook >= CameraLookSeconds;
        }

        void ReadLinkFile()
        {
            DateTime t;
            try { t = File.Exists(LinkFiles.LinkFile) ? File.GetLastWriteTimeUtc(LinkFiles.LinkFile) : DateTime.MinValue; }
            catch (Exception) { return; }
            if (t == linkFileTime) return;
            linkFileTime = t;
            if (!LinkFiles.ReadLink(LinkFiles.LinkFile, out var link)) return;
            var cur = HeadsetLinkStatus.Current;
            bool same = cur.Valid && cur.At == link.At && cur.By == link.By && cur.Space == link.Space;
            if (!same && link.Space == HeadsetLinkStatus.Space) HeadsetLinkStatus.SetLink(link, ParseAt(link.At));
        }

        static DateTime? ParseAt(string at) =>
            DateTime.TryParseExact(at ?? "", "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : (DateTime?)null;

        void UpdateApplied()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (HeadsetLinkStatus.Version != seenVersion)
            {
                seenVersion = HeadsetLinkStatus.Version;
                if (!HeadsetLinkStatus.HasLink)
                {
                    HasApplied = false;
                    linkKey = "";
                }
                else
                {
                    var l = HeadsetLinkStatus.Current;
                    string key = l.Space + "|" + l.At + "|" + l.By + "|" + l.T.ToString("F5");
                    if (key != linkKey)
                    {
                        linkKey = key;
                        var target = LinkFiles.ToRigid(l);
                        var centre = AppliedRigid.Inverse().Apply(new double[3]);   // the room's origin in the Quest's room
                        if (HasApplied && Rigid.Shift(AppliedRigid, target, AnchorRules.RoomAround(centre)) < AnchorRules.BlendBelowM)
                            blend.Begin(AppliedRigid, target, now);
                        else
                            blend.Begin(target, target, now, 1e-3);
                    }
                }
            }
            HeadsetLinkStatus.SetBlending(HeadsetLinkStatus.HasLink && blend.Running(now));
            if (!HeadsetLinkStatus.HasLink) return;
            var at = blend.At(now);
            if (!HasApplied || Rigid.Distance(at.T, AppliedRigid.T) > 1e-6 || Rigid.AngleDeg(at, AppliedRigid) > 1e-5)
            {
                AppliedRigid = at;
                Applied = at.ToUnity();
                HasApplied = true;
            }
            var rig = QuestRig.Instance;
            if (rig != null && (rig.Link.position != Applied.position || rig.Link.rotation != Applied.rotation)) rig.SetLink(Applied);
        }

        void ReaderReason()
        {
            var reader = SteamVrReader.Active;
            if (reader == null || !reader.Latest(out var r)) return;
            QuestSetup.SetReaderReason(string.IsNullOrEmpty(r.HeadsetState) || r.HeadsetState == "in use" ? "" : r.HeadsetState);
        }

        // Each picture the feed hands over
        void OnFrame(QuestCameraFrame f)
        {
            if (!lookDue || (pressing && !aiming)) return;
            lookDue = false;
            lastLook = Time.unscaledTime;
            var feed = QuestCameraFeed.Instance;
            byte[] jpg = feed != null ? feed.EncodeJpg(85) : null;
            if (jpg == null) return;
            string file = Path.Combine(Application.temporaryCachePath, "quest_board_look.jpg");
            try { File.WriteAllBytes(file, jpg); }
            catch (Exception) { return; }
            looking = Reader.Ask($"\"cmd\":\"board\",\"file\":{LinkFiles.Str(file)},\"K\":{LinkFiles.Arr(f.Fx, f.Fy, f.Cx, f.Cy)},\"flip\":{Flip()}",
                a =>
                {
                    looking = false;
                    if (a == null || !LinkFiles.B(a, "ok")) return;
                    int points = (int)LinkFiles.D(a, "points", 0);
                    if (points >= AimPoints)
                    {
                        Learn(a);
                        lastPointsAt = Time.unscaledTime;
                    }
                    string state = LinkFiles.S(a, "state");
                    if (state == "sees" || state == "part")
                        HeadsetLinkStatus.SetCamera(state == "sees" ? HeadsetLinkStatus.CameraState.SeesBoard : HeadsetLinkStatus.CameraState.PartOfBoard,
                            (int)LinkFiles.D(a, "points", 0), f.Texture);
                    QuestSetup.SetBoardInPicture(Points(a, "inner"), Points(a, "outline"));
                });
        }

        // A list of pairs from the reader's answer
        static Vector2[] Points(Dictionary<string, object> a, string key)
        {
            if (!(a.TryGetValue(key, out var o) && o is List<object> list)) return new Vector2[0];
            var pts = new List<Vector2>(list.Count);
            foreach (var e in list)
                if (e is List<object> uv && uv.Count >= 2 && uv[0] is double u && uv[1] is double v) pts.Add(new Vector2((float)u, (float)v));
            return pts.ToArray();
        }

        public string Flip() => PicturesUpsideDown.HasValue ? (PicturesUpsideDown.Value ? "true" : "false") : "null";

        public void Learn(Dictionary<string, object> answer)
        {
            if (answer != null && answer.TryGetValue("flipped", out var v) && v is bool b) PicturesUpsideDown = b;
        }

        public void StartPress()
        {
            if (pressing) return;
            StartCoroutine(Press());
        }

        IEnumerator Press()
        {
            pressing = true;
            DateTime started = DateTime.Now;
            string space = QuestTrackingSpace.Id;
            HeadsetLinkStatus.BeginPress();
            var feed = QuestCameraFeed.Instance;
            if (feed == null)
            {
                Finish(false, -1f, "There is no headset camera in this scene.");
                yield break;
            }
            float ready = Time.unscaledTime + 10f;
            while (!QuestSession.Ready && Time.unscaledTime < ready)
            {
                HeadsetLinkStatus.PressNote("Waiting for the headset.");
                yield return null;
            }
            if (!QuestSession.Ready)
            {
                Finish(false, -1f, "The headset is not ready yet: wake it, then press again.");
                yield break;
            }
            feed.Want(PressSeconds + 4f);
            int want = Mathf.CeilToInt(PressSeconds * PressFramesPerSecond);
            string folder = Path.Combine(LinkFiles.PressFolder, started.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture));
            float give = Time.unscaledTime + 4f;
            while (!feed.HasLatest && Time.unscaledTime < give) yield return null;
            if (!feed.HasLatest)
            {
                Finish(false, -1f, "The headset's camera sent no pictures: check that the headset is awake, then press again.");
                yield break;
            }
            if (feed.State == "test pattern")
            {
                Finish(false, -1f, feed.Message);
                yield break;
            }

            bool fresh = HeadsetLinkStatus.FreshLink(FreshSeconds);
            float aimFrom = Time.unscaledTime, aimUntil = aimFrom + (fresh ? AimFreshSeconds : AimSeconds);
            aiming = true;
            while (Time.unscaledTime < aimUntil && lastPointsAt < aimFrom)
            {
                feed.Want(2f);
                if (!fresh) HeadsetLinkStatus.PressNote($"Look at the board and hold still ({Mathf.CeilToInt(aimUntil - Time.unscaledTime)} s).");
                yield return null;
            }
            aiming = false;
            if (lastPointsAt < aimFrom)
            {
                if (FinishFromLiveLink()) yield break;
                Finish(false, -1f, "The headset did not see the board: look at all of it, 1 to 2.5 m away, and press again.");
                yield break;
            }
            HeadsetLinkStatus.PressNote("The headset is reading the board: hold still.");
            feed.Want(PressSeconds + 4f);
            feed.StartSaving(folder, PressFramesPerSecond, want);
            float until = Time.unscaledTime + PressSeconds + 0.5f;
            while (Time.unscaledTime < until && feed.SaveFolder != null && feed.Saved < want) yield return null;
            int saved = feed.Saved;
            feed.StopSaving();
            if (saved == 0)
            {
                Finish(false, -1f, "The headset's camera sent no pictures: check that the headset is awake, then press again.");
                yield break;
            }

            Dictionary<string, object> press = null;
            bool answered = false;
            if (!Reader.Ask($"\"cmd\":\"press\",\"folder\":{LinkFiles.Str(folder)}", a => { press = a; answered = true; }))
                answered = true;
            while (!answered) yield return null;
            Learn(press);
            if (press == null || !LinkFiles.B(press, "ok"))
            {
                if (FinishFromLiveLink()) yield break;
                Finish(false, -1f, press != null ? LinkFiles.S(press, "message") : "The headset's pictures could not be read.");
                yield break;
            }
            string pressFile = Path.Combine(folder, "press.json");
            File.WriteAllText(pressFile, MiniJsonOut(press));

            Dictionary<string, object> result = null;
            answered = false;
            LinkFiles.RunTool(LinkFiles.LinkFit, $"floor --quest \"{pressFile}\" --space \"{space}\" --write --link \"{LinkFiles.LinkFile}\"",
                (r, _) => { result = r; answered = true; });
            while (!answered) yield return null;
            if (result == null || !LinkFiles.B(result, "ok"))
            {
                if (FinishFromLiveLink()) yield break;
                Finish(false, -1f, result != null ? LinkFiles.S(result, "message") : "The link could not be worked out.");
                yield break;
            }
            Finish(LinkFiles.B(result, "ok"), (float)LinkFiles.D(result, "max_m", -1), LinkFiles.S(result, "message"));
            linkFileTime = DateTime.MinValue;
        }

        // The press stands on the live link when it is fresh
        bool FinishFromLiveLink()
        {
            if (!HeadsetLinkStatus.FreshLink(FreshSeconds)) return false;
            var l = HeadsetLinkStatus.Current;
            int ago = Mathf.Max(0, (int)(DateTime.Now - HeadsetLinkStatus.RenewedAt).TotalSeconds);
            Finish(true, l.RmsM, $"The headset is linked {HeadsetLinkStatus.ToWhat(l.By)}, {ago} s ago.");
            return true;
        }

        void Finish(bool read, float differenceM, string message)
        {
            HeadsetLinkStatus.SetPress(read, differenceM, message);
            Debug.Log("[XRE] Headset press: " + (read ? "read. " : "not read. ") + message);
            aiming = false;
            pressing = false;
        }

        // A parsed JSON object written back as JSON
        public static string MiniJsonOut(object o)
        {
            switch (o)
            {
                case null: return "null";
                case bool b: return b ? "true" : "false";
                case double d: return LinkFiles.Num(d);
                case string s: return LinkFiles.Str(s);
                case List<object> l:
                    var sb = new System.Text.StringBuilder("[");
                    for (int i = 0; i < l.Count; i++) sb.Append(i == 0 ? "" : ",").Append(MiniJsonOut(l[i]));
                    return sb.Append(']').ToString();
                case Dictionary<string, object> m:
                    var sm = new System.Text.StringBuilder("{");
                    bool first = true;
                    foreach (var kv in m)
                    {
                        sm.Append(first ? "" : ",").Append(LinkFiles.Str(kv.Key)).Append(':').Append(MiniJsonOut(kv.Value));
                        first = false;
                    }
                    return sm.Append('}').ToString();
                default: return LinkFiles.Str(o.ToString());
            }
        }
    }
}
