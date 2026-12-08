using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using XRE.GroupProject.Quest3Tracking;

namespace XRE.GroupProject.Quest3
{
    // The real room's surfaces for the AR mode, into RealSurfaces for the figure platforms
    public sealed class RoomScanSurfaces : MonoBehaviour
    {
        public const float RefreshSeconds = 0.5f, RetrySeconds = 15f;
        public const float StillMetres = 0.01f, StillDegrees = 1.0f;
        public const float AlignBlend = 0.2f;

        sealed class Scanned
        {
            public OVRLocatable Locatable;
            public Rect Box;
            public string Label;
            public bool Floor;
        }

        readonly List<Scanned> scanned = new List<Scanned>();
        readonly HandPlatformPointers hands = new HandPlatformPointers();
        bool loading, loaded, toldFloor, toldAlign;
        float nextLoad, nextRefresh;
        int loads;
        string space = "";
        Pose metaToUnity = Pose.identity;               // Meta's tracking space into Unity's
        bool aligned;
        Vector3 lastHeadPos;
        Quaternion lastHeadRot = Quaternion.identity;
        ARPlaneManager planes;
        bool planesTried;

        public int Loads => loads;
        public bool Aligned => aligned;
        public Pose MetaToUnity => metaToUnity;

        void OnEnable()
        {
            hands.Register();
            if (GetComponent<RealSurfacesView>() == null) gameObject.AddComponent<RealSurfacesView>();
        }

        void OnDisable()
        {
            hands.Unregister();
            RealSurfaces.Enabled = false;
            RealSurfaces.Placing = false;
            RealSurfaces.Frozen = false;
        }

        void Update()
        {
            bool real = QuestSetup.RealRoom, linked = HeadsetLinkStatus.HasLink;
            RealSurfaces.Enabled = real && linked;
            var panelHands = QuestPanelHands.Instance;
            RealSurfaces.Frozen = panelHands != null && !panelHands.HandsAllowed;
            hands.Enabled = RealSurfaces.Enabled;
            hands.Tick();
            if (QuestRig.Instance != null) RealSurfaces.FloorY = QuestRig.Instance.TrackingSpace.position.y;
            if (!real) return;
            if (QuestTrackingSpace.Id != space) { space = QuestTrackingSpace.Id ?? ""; aligned = false; toldFloor = false; }
            MetaEventPump.Pump();                          // the headset's answers
            if (loading) PollLoad();
            else if (!loaded && Time.unscaledTime >= nextLoad) Load();
            Align();
            if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + RefreshSeconds;
                Refresh();
            }
        }

        // Reading the room scan without ever hanging
        public const float LoadTimeoutSeconds = 10f, LoadRetrySeconds = 5f, EnableSeconds = 5f, SameLineSeconds = 60f;
        OVRTask<OVRResult<List<OVRAnchor>, OVRAnchor.FetchResult>> fetch;
        List<OVRAnchor> fetched = new List<OVRAnchor>();
        readonly List<OVRAnchor> toEnable = new List<OVRAnchor>();
        bool fetching, enabling;
        float tryStarted, enableUntil;
        string lastSaid = "";
        float lastSaidAt = -100f;

        void Say(string line)
        {
            if (line == lastSaid && Time.unscaledTime - lastSaidAt < SameLineSeconds) return;
            lastSaid = line;
            lastSaidAt = Time.unscaledTime;
            Debug.Log("[XRE] Real surfaces: " + line);
        }

        void Load()
        {
            if (!OVRPlugin.initialized)
            {
                nextLoad = Time.unscaledTime + RetrySeconds;
                Say("the headset is not on Link here: its room scan is read once it is.");
                return;
            }
            if (RealSurfaces.State == RealSurfaces.ScanState.Unknown) RealSurfaces.SetState(RealSurfaces.ScanState.Loading);
            if (!QuestSession.FocusedNow) return;
            loads++;
            loading = true;
            fetching = true;
            enabling = false;
            tryStarted = Time.unscaledTime;
            RealSurfaces.Tries = loads;
            if (RealSurfaces.State == RealSurfaces.ScanState.Unknown) RealSurfaces.SetState(RealSurfaces.ScanState.Loading);
            if (loads <= 5 || RealSurfaces.NotAnswering || loads % 10 == 0) Say($"reading the headset's room scan (try {loads}).");
            fetched = new List<OVRAnchor>();                  // a list of its own
            try { fetch = OVRAnchor.FetchAnchorsAsync(fetched, new OVRAnchor.FetchOptions { SingleComponentType = typeof(OVRBounded2D) }); }
            catch (Exception e) { EndTry("the room scan could not be asked for (" + e.Message + ").", false); }
        }

        void PollLoad()
        {
            float now = Time.unscaledTime;
            if (fetching)
            {
                if (!fetch.IsCompleted)
                {
                    if (GivenUp(tryStarted, now))
                        EndTry($"the room scan did not answer in {LoadTimeoutSeconds:0} s (try {loads}); trying again in {LoadRetrySeconds:0} s.", true);
                    return;
                }
                fetching = false;
                OVRResult<List<OVRAnchor>, OVRAnchor.FetchResult> result;
                try { result = fetch.GetResult(); }
                catch (Exception e) { EndTry("the room scan's answer could not be read (" + e.Message + ").", false); return; }
                if (!result.Success)
                {
                    RealSurfaces.Refused = true;
                    EndTry("the room scan could not be read (" + result.Status + "); spatial data may not be allowed.", false);
                    return;
                }
                RealSurfaces.Refused = false;
                RealSurfaces.NotAnswering = false;
                toEnable.Clear();
                foreach (var a in fetched)
                {
                    if (!a.TryGetComponent(out OVRLocatable loc) || loc.IsEnabled) continue;
                    try { loc.SetEnabledAsync(true); } catch (Exception) { }
                    toEnable.Add(a);
                }
                enabling = true;
                enableUntil = now + EnableSeconds;
            }
            if (enabling)
            {
                int waiting = 0;
                foreach (var a in toEnable) if (a.TryGetComponent(out OVRLocatable loc) && !loc.IsEnabled) waiting++;
                if (waiting > 0 && now < enableUntil) return;
                enabling = false;
                loading = false;
                if (waiting > 0) Say($"{waiting} of the scan's planes gave no pose in {EnableSeconds:0} s; the others are used.");
                Take(fetched);
            }
        }

        void EndTry(string why, bool notAnswering)
        {
            loading = fetching = enabling = false;
            nextLoad = Time.unscaledTime + LoadRetrySeconds;
            RealSurfaces.NotAnswering = notAnswering;
            Say(why);
            RealSurfaces.SetState(AfterTry(RealSurfaces.State, notAnswering));
            if (!notAnswering) TryPlanes();
        }

        // A try not answered in LoadTimeoutSeconds is given up
        public static bool GivenUp(float started, float now) => now - started > LoadTimeoutSeconds;

        // The scan's state after a try that brought no scan
        public static RealSurfaces.ScanState AfterTry(RealSurfaces.ScanState was, bool notAnswering)
        {
            if (notAnswering) return was == RealSurfaces.ScanState.Unknown ? RealSurfaces.ScanState.Loading : was;
            return was == RealSurfaces.ScanState.Loading || was == RealSurfaces.ScanState.Unknown ? RealSurfaces.ScanState.Unavailable : was;
        }

        void Take(List<OVRAnchor> anchors)
        {
            var found = new List<Scanned>();
            var labels = new List<OVRSemanticLabels.Classification>();
            var named = new SortedDictionary<string, int>();
            foreach (var a in anchors)
            {
                if (!a.TryGetComponent(out OVRLocatable loc) || !loc.IsEnabled) continue;
                if (!a.TryGetComponent(out OVRBounded2D bounded) || !bounded.IsEnabled) continue;
                string label = "surface";
                bool floor = false, skip = false;
                if (a.TryGetComponent(out OVRSemanticLabels semantic) && semantic.IsEnabled)
                {
                    try { semantic.GetClassifications(labels); }
                    catch (Exception) { labels.Clear(); }
                    foreach (var c in labels) Classify(c.ToString(), ref label, ref floor, ref skip);
                    string key = labels.Count == 0 ? "no label" : string.Join("+", labels);
                    named[key] = named.TryGetValue(key, out int k) ? k + 1 : 1;
                }
                else named["no label"] = named.TryGetValue("no label", out int k0) ? k0 + 1 : 1;
                if (skip) continue;
                found.Add(new Scanned { Locatable = loc, Box = bounded.BoundingBox, Label = label, Floor = floor });
            }
            scanned.Clear();
            scanned.AddRange(found);
            loaded = anchors.Count > 0;
            if (!loaded) nextLoad = Time.unscaledTime + RetrySeconds;
            int tables = 0, floors = 0;
            foreach (var sc in found) { if (sc.Label == "table") tables++; if (sc.Floor) floors++; }
            var kinds = new List<string>();
            foreach (var kv in named) kinds.Add($"{kv.Key} {kv.Value}");
            Say($"the headset's room scan has {anchors.Count} planes ({string.Join(", ", kinds)}); {found.Count - floors} could carry a figure " +
                $"({tables} labelled table{(tables == 1 ? "" : "s")}){(floors == 0 ? "; no floor" : "")}.");
            if (anchors.Count == 0)
            {
                RealSurfaces.Set(new List<RealSurfaces.Surface>(), RealSurfaces.ScanState.NoScan, "room scan");
                Say("no room scan in the headset (Settings, Physical space, Space setup).");
                TryPlanes();
            }
            nextRefresh = 0f;
        }

        // A plane's label as product words
        public static void Classify(string classification, ref string label, ref bool floor, ref bool skip)
        {
            switch (classification)
            {
                case "Floor": floor = true; break;
                case "Table": label = "table"; break;
                case "Couch": label = "couch"; break;
                case "Storage": label = "shelf"; break;
                case "Bed": label = "bed"; break;
                case "Ceiling":
                case "WallFace":
                case "InvisibleWallFace":
                case "InnerWallFace":
                case "DoorFrame":
                case "WindowFrame":
                case "WallArt":
                case "Screen":
                    skip = true; break;
            }
        }

        void Unavailable(string why)
        {
            Say(why + ".");
            if (RealSurfaces.State == RealSurfaces.ScanState.Loading || RealSurfaces.State == RealSurfaces.ScanState.Unknown)
                RealSurfaces.SetState(RealSurfaces.ScanState.Unavailable);
            TryPlanes();
        }

        // Meta's tracking space against Unity's

        void Align()
        {
            var rig = QuestRig.Instance;
            if (rig == null || rig.Origin == null || rig.Origin.Camera == null || !OVRPlugin.initialized) return;
            if (!QuestSession.FocusedNow || !OVRPlugin.GetNodePositionTracked(OVRPlugin.Node.Head)) return;
            var cam = rig.Origin.Camera.transform;
            var room = rig.QuestRoom;
            Vector3 uPos = room.InverseTransformPoint(cam.position);
            Quaternion uRot = Quaternion.Inverse(room.rotation) * cam.rotation;
            bool still = Vector3.Distance(uPos, lastHeadPos) < StillMetres && Quaternion.Angle(uRot, lastHeadRot) < StillDegrees;
            lastHeadPos = uPos;
            lastHeadRot = uRot;
            if (!still) return;
            var state = OVRPlugin.GetNodePoseStateImmediate(OVRPlugin.Node.Head);
            var meta = state.Pose.ToOVRPose();
            if (meta.orientation.x == 0f && meta.orientation.y == 0f && meta.orientation.z == 0f && meta.orientation.w == 0f) return;
            var next = Between(new Pose(meta.position, meta.orientation), new Pose(uPos, uRot));
            if (!aligned)
            {
                metaToUnity = next;
                aligned = true;
                if (!toldAlign)
                {
                    toldAlign = true;
                    Debug.Log($"[XRE] Real surfaces: the headset's room data and Unity's tracking space differ by {next.position.magnitude * 100f:0.0} cm and " +
                              $"{Quaternion.Angle(Quaternion.identity, next.rotation):0.0} degrees (lined up from the head).");
                }
            }
            else
            {
                metaToUnity = new Pose(Vector3.Lerp(metaToUnity.position, next.position, AlignBlend),
                                       Quaternion.Slerp(metaToUnity.rotation, next.rotation, AlignBlend));
            }
        }

        // The level transform taking a pose in one space to the same pose in another
        public static Pose Between(Pose a, Pose b)
        {
            float yaw = Mathf.DeltaAngle(Heading(a.rotation), Heading(b.rotation));
            var turn = Quaternion.Euler(0f, yaw, 0f);
            return new Pose(b.position - turn * a.position, turn);
        }

        static float Heading(Quaternion q)
        {
            Vector3 f = q * Vector3.forward;
            if (new Vector2(f.x, f.z).sqrMagnitude < 1e-6f) f = q * Vector3.up;      // looking straight down or up
            return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        }

        // A point of Meta's tracking space in the scene
        public static Vector3 ToScene(Pose metaToUnity, Transform questRoom, Vector3 metaPoint) =>
            questRoom.TransformPoint(metaToUnity.position + metaToUnity.rotation * metaPoint);

        void Refresh()
        {
            var rig = QuestRig.Instance;
            if (rig == null) return;
            if (scanned.Count == 0)
            {
                if (planes != null) RefreshPlanes(rig);
                return;
            }
            if (!OVRPlugin.initialized || !QuestSession.FocusedNow || !OVRPlugin.GetNodePositionTracked(OVRPlugin.Node.Head)) return;
            int posed = 0;
            float floorY = rig.TrackingSpace.position.y;            // the board's floor
            var list = new List<RealSurfaces.Surface>();
            var corners = new Vector3[4];
            foreach (var s in scanned)
            {
                if (!s.Locatable.TryGetSceneAnchorPose(out var pose) || !pose.Position.HasValue || !pose.Rotation.HasValue) continue;
                posed++;
                var r = s.Box;
                Vector3 p = pose.Position.Value;
                Quaternion q = pose.Rotation.Value;
                corners[0] = ToScene(metaToUnity, rig.QuestRoom, p + q * new Vector3(r.xMin, r.yMin, 0f));
                corners[1] = ToScene(metaToUnity, rig.QuestRoom, p + q * new Vector3(r.xMax, r.yMin, 0f));
                corners[2] = ToScene(metaToUnity, rig.QuestRoom, p + q * new Vector3(r.xMax, r.yMax, 0f));
                corners[3] = ToScene(metaToUnity, rig.QuestRoom, p + q * new Vector3(r.xMin, r.yMax, 0f));
                if (s.Floor)
                {
                    if (!toldFloor && aligned && HeadsetLinkStatus.HasLink)
                    {
                        toldFloor = true;
                        float y = (corners[0].y + corners[1].y + corners[2].y + corners[3].y) / 4f;
                        Debug.Log($"[XRE] Real surfaces: the room scan's floor is {(y - floorY) * 100f:+0.0;-0.0} cm from the board's floor.");
                    }
                    continue;
                }
                var surface = RealSurfaces.FromCorners((Vector3[])corners.Clone(), s.Label, floorY);
                if (surface != null) list.Add(surface);
            }
            if (posed == 0) return;                          // no plane gave a pose
            Publish(list, list.Count > 0 ? RealSurfaces.ScanState.Ready : RealSurfaces.ScanState.NoSurfaces, "room scan");
        }

        static void Publish(List<RealSurfaces.Surface> list, RealSurfaces.ScanState state, string source)
        {
            var old = RealSurfaces.All;
            bool same = old.Count == list.Count && RealSurfaces.State == state && RealSurfaces.Source == source;
            for (int i = 0; same && i < list.Count; i++)
                same = old[i].Label == list[i].Label && Vector3.Distance(old[i].Centre, list[i].Centre) < 0.01f
                       && Vector3.Distance(old[i].Outline[0], list[i].Outline[0]) < 0.01f;
            if (!same)
            {
                RealSurfaces.Set(list, state, source);
                if (old.Count != list.Count)
                {
                    int tables = 0;
                    foreach (var s in list) if (s.Label == "table") tables++;
                    Debug.Log($"[XRE] Real surfaces: {list.Count} surface{(list.Count == 1 ? "" : "s")} to stand a figure on ({source}; " +
                              $"{tables} table{(tables == 1 ? "" : "s")}, unlabelled ones at a table's height counted).");
                }
            }
        }

        // AR Foundation's planes, when there is no scan

        void TryPlanes()
        {
            if (planesTried) return;
            planesTried = true;
            var descriptors = new List<XRPlaneSubsystemDescriptor>();
            SubsystemManager.GetSubsystemDescriptors(descriptors);
            var rig = QuestRig.Instance;
            if (descriptors.Count == 0 || rig == null || rig.Origin == null)
            {
                Debug.Log("[XRE] Real surfaces: plane detection is not in this build (the Meta Quest planes feature is off), so only the room scan can give surfaces.");
                return;
            }
            planes = rig.Origin.GetComponent<ARPlaneManager>();
            if (planes == null) planes = rig.Origin.gameObject.AddComponent<ARPlaneManager>();
            planes.requestedDetectionMode = PlaneDetectionMode.Horizontal;
            Debug.Log("[XRE] Real surfaces: looking for the room's horizontal planes (AR Foundation).");
        }

        void RefreshPlanes(QuestRig rig)
        {
            var parent = rig.Origin != null && rig.Origin.TrackablesParent != null ? rig.Origin.TrackablesParent : rig.TrackingSpace;
            float floorY = rig.TrackingSpace.position.y;
            var list = new List<RealSurfaces.Surface>();
            foreach (var plane in planes.trackables)
            {
                if (plane == null || plane.alignment != PlaneAlignment.HorizontalUp) continue;
                var cls = plane.classifications;
                if ((cls & (PlaneClassifications.Floor | PlaneClassifications.Ceiling | PlaneClassifications.WallFace)) != 0) continue;
                string label = (cls & PlaneClassifications.Table) != 0 ? "table" : (cls & PlaneClassifications.Seat) != 0 ? "couch" : "surface";
                Vector2 c = plane.centerInPlaneSpace, e = plane.extents;
                var corners = new Vector3[4];
                var local = new[] { new Vector3(c.x - e.x, 0f, c.y - e.y), new Vector3(c.x + e.x, 0f, c.y - e.y), new Vector3(c.x + e.x, 0f, c.y + e.y), new Vector3(c.x - e.x, 0f, c.y + e.y) };
                for (int i = 0; i < 4; i++) corners[i] = rig.QuestRoom.TransformPoint(parent.InverseTransformPoint(plane.transform.TransformPoint(local[i])));
                var surface = RealSurfaces.FromCorners(corners, label, floorY);
                if (surface != null) list.Add(surface);
            }
            Publish(list, list.Count > 0 ? RealSurfaces.ScanState.Ready : RealSurfaces.ScanState.NoSurfaces, "planes");
        }
    }
}
