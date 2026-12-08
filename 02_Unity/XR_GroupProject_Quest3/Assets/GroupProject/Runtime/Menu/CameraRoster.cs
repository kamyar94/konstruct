using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // The cameras in the one order every camera list uses
    public sealed class CameraRoster
    {
        public const float NewSeconds = 10f, ReconnectSeconds = 10f;

        public sealed class Entry
        {
            // The camera service's number for it
            public int Index;
            public bool Kinect;
            // As the camera service lists it
            public CameraEntry Cam;
            // The name shown
            public string Name;
            public bool Live;
            // Stopped less than ReconnectSeconds ago
            public bool Reconnecting;
            // Joined less than NewSeconds ago
            public bool New;
            // When it last sent pictures
            public System.DateTime? LastSeen;
            public string Key;
        }

        readonly Dictionary<string, float> offSince = new Dictionary<string, float>();
        readonly Dictionary<string, float> joinedAt = new Dictionary<string, float>();
        readonly Dictionary<string, System.DateTime> lastLive = new Dictionary<string, System.DateTime>();
        readonly HashSet<string> knownSources = new HashSet<string>(), knownNames = new HashSet<string>();
        bool started;
        string shape = "";

        // The Kinect, then the phones in their places
        public List<Entry> Live { get; } = new List<Entry>();
        // The phones not connected, in the camera service's order
        public List<Entry> NotConnected { get; } = new List<Entry>();
        public Entry LastJoined { get; private set; }
        public float LastJoinedAt { get; private set; } = float.NegativeInfinity;
        public int Version { get; private set; }

        public static readonly CameraRoster Shared = new CameraRoster();
        static int sharedFrame = -1;

        public static CameraRoster Now(CameraServiceState state)
        {
            if (Time.frameCount != sharedFrame)
            {
                sharedFrame = Time.frameCount;
                Shared.Update(state, Time.unscaledTime, System.DateTime.Now);
            }
            return Shared;
        }

        public void Update(CameraServiceState state, float now, System.DateTime clock)
        {
            Live.Clear();
            NotConnected.Clear();
            var kinect = new Entry { Kinect = true, Name = "Kinect", Key = "#kinect" };
            Live.Add(kinect);
            var sig = new System.Text.StringBuilder();
            if (state != null && state.cams != null)
            {
                bool kinectFound = false;
                foreach (int i in MainMenu.CamerasView.Shown(state))
                {
                    var c = state.cams[i];
                    if (c.IsKinect)
                    {
                        if (kinectFound) continue;
                        kinectFound = true;
                        kinect.Index = i + 1;
                        kinect.Cam = c;
                        kinect.Live = !Off(c);
                        continue;
                    }
                    string key = string.IsNullOrEmpty(c.source) ? "name:" + c.name : c.source;
                    string plain = PlainName(c);
                    bool off = Off(c);
                    var e = new Entry { Index = i + 1, Cam = c, Name = UiCopy.DeviceName(c.Label), Key = key, Live = !off };
                    if (off)
                    {
                        if (!offSince.ContainsKey(key)) offSince[key] = lastLive.ContainsKey(key) ? now : now - ReconnectSeconds;
                        e.Reconnecting = now - offSince[key] < ReconnectSeconds;
                    }
                    else
                    {
                        offSince.Remove(key);
                        lastLive[key] = clock;
                        bool known = knownSources.Contains(key) || (plain.Length > 0 && knownNames.Contains(plain));
                        if (started && !known)
                        {
                            joinedAt[key] = now;
                            LastJoined = e;
                            LastJoinedAt = now;
                        }
                    }
                    knownSources.Add(key);
                    if (plain.Length > 0) knownNames.Add(plain);
                    e.New = joinedAt.TryGetValue(key, out float at) && now - at < NewSeconds;
                    if (c.gone_s >= 0f && off) e.LastSeen = clock.AddSeconds(-c.gone_s);
                    else if (lastLive.TryGetValue(key, out var seen)) e.LastSeen = seen;
                    if (off && !e.Reconnecting) NotConnected.Add(e);
                    else Live.Add(e);
                }
                started = true;
            }
            foreach (var e in Live) sig.Append(e.Index).Append(e.Name).Append(e.Live).Append(e.Reconnecting).Append(e.New).Append('|');
            sig.Append('#');
            foreach (var e in NotConnected) sig.Append(e.Index).Append(e.Name).Append('|');
            string s = sig.ToString();
            if (s != shape)
            {
                shape = s;
                Version++;
            }
            if (LastJoined != null)
            {
                foreach (var e in Live) if (e.Key == LastJoined.Key) LastJoined = e;
            }
        }

        static bool Off(CameraEntry c) => (c.state ?? "").ToLowerInvariant() == "disconnected";

        // Forgets every camera seen
        public void Reset()
        {
            offSince.Clear();
            joinedAt.Clear();
            lastLive.Clear();
            knownSources.Clear();
            knownNames.Clear();
            started = false;
            LastJoined = null;
            LastJoinedAt = float.NegativeInfinity;
            shape = "";
        }

        static string PlainName(CameraEntry c)
        {
            var b = new System.Text.StringBuilder();
            foreach (char ch in c.Label ?? "") if (char.IsLetterOrDigit(ch)) b.Append(char.ToLowerInvariant(ch));
            return b.ToString();
        }

        public bool JoinNoteShowing(float now) => LastJoined != null && now - LastJoinedAt < NewSeconds;
    }
}
