using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // Virtual objects picked up with the hands, in hands only
    public sealed class HandHeldObjects : MonoBehaviour
    {
        public delegate bool HandProvider(bool left, out Vector3 world);

        // The Quest's bare hands
        public static HandProvider HandSource;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void NewPlay() => HandSource = null;

        public static bool HandsNow(HandProvider quest, HandProvider body, bool handsOnly, out HandHoldRule.Hand left, out HandHoldRule.Hand right)
        {
            left = right = HandHoldRule.Hand.Lost;
            var from = quest ?? (handsOnly ? body : null);
            if (from == null) return false;
            if (from(true, out Vector3 l)) left = new HandHoldRule.Hand(l);
            if (from(false, out Vector3 r)) right = new HandHoldRule.Hand(r);
            return true;
        }

        sealed class Entry
        {
            public Rigidbody Body;
            public readonly HandHoldRule Rule = new HandHoldRule();
            public List<HandHoldRule.Point> Grabs;
            public Vector3 Size;
            public bool WasKinematic;
        }

        public static HandHeldObjects Instance { get; private set; }

        readonly Dictionary<Rigidbody, Entry> entries = new Dictionary<Rigidbody, Entry>();
        float scannedAt = float.NegativeInfinity;

        public int HeldCount
        {
            get
            {
                int n = 0;
                foreach (var e in entries.Values) if (e.Rule.Now == HandHoldRule.Phase.Held) n++;
                return n;
            }
        }

        public bool Holds(Rigidbody body) => body != null && entries.TryGetValue(body, out var e) && e.Rule.Now == HandHoldRule.Phase.Held;

        public static HandHeldObjects Ensure()
        {
            if (Instance != null) return Instance;
            return new GameObject("Hand Held Objects").AddComponent<HandHeldObjects>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // An object's grab points and size in its own frame, or false when it is not one to carry
        public static bool GrabsOf(Rigidbody body, out List<HandHoldRule.Point> grabs, out Vector3 size)
        {
            grabs = null;
            size = Vector3.zero;
            if (body == null) return false;
            var view = body.GetComponent<ObjectView>();
            if (view != null && view.Spec != null && view.Spec.grab != null && view.Spec.grab.Count > 0)
            {
                grabs = new List<HandHoldRule.Point>();
                foreach (var g in view.Spec.grab) grabs.Add(new HandHoldRule.Point(g.Point, g.Normal));
                var s = view.Spec.size;
                size = s != null && s.Length >= 3 ? new Vector3(s[0], s[1], s[2]) : Vector3.one * 0.3f;
                return true;
            }
            if (body.GetComponent<GrabbableBox>() != null && body.GetComponent<BoxCollider>() is BoxCollider box)
            {
                size = box.size;
                grabs = new List<HandHoldRule.Point>
                {
                    new HandHoldRule.Point(box.center - new Vector3(box.size.x / 2f, 0f, 0f), Vector3.left),
                    new HandHoldRule.Point(box.center + new Vector3(box.size.x / 2f, 0f, 0f), Vector3.right),
                };
                return true;
            }
            return false;
        }

        public static List<HandHoldRule.Point> GrabsOf(ObjectSpec spec)
        {
            var grabs = new List<HandHoldRule.Point>();
            if (spec?.grab != null) foreach (var g in spec.grab) grabs.Add(new HandHoldRule.Point(g.Point, g.Normal));
            return grabs;
        }

        public static float SlipMetres(ObjectSpec spec) => spec == null ? 0f : spec.ReleaseShare * HandHoldRule.SizeOf(GrabsOf(spec), spec.Size);

        // The let-go share and time for a carried object
        public static void ReleaseOf(Rigidbody body, out float share, out float seconds)
        {
            share = HandHoldRule.DefaultShare;
            seconds = HandHoldRule.DefaultOutsideSeconds;
            if (body == null) return;
            var view = body.GetComponent<ObjectView>();
            ObjectSpec spec = view != null ? view.Spec : body.GetComponent<GrabbableBox>() != null ? SceneBoxInStep() : null;
            if (spec == null || spec.matched) return;
            share = spec.ReleaseShare;
            seconds = spec.ReleaseSeconds;
        }

        static ObjectSpec SceneBoxInStep()
        {
            var objects = TrainingObjects.Instance;
            if (objects == null) return null;
            var list = objects.Current;
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && list[i].id == TrainingObjects.SceneBoxId) return list[i];
            return null;
        }

        void Scan()
        {
            scannedAt = Time.unscaledTime;
            foreach (var body in FindObjectsByType<Rigidbody>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (entries.ContainsKey(body) || !GrabsOf(body, out var grabs, out var size)) continue;
                entries[body] = new Entry { Body = body, Grabs = grabs, Size = size };
            }
            var gone = new List<Rigidbody>();
            foreach (var kv in entries) if (kv.Key == null) gone.Add(kv.Key);
            foreach (var g in gone) entries.Remove(g);
        }

        void LetGoAll()
        {
            foreach (var e in entries.Values)
                if (e.Rule.Now == HandHoldRule.Phase.Held)
                {
                    e.Rule.Release("hands only ended");
                    if (e.Body != null) e.Body.isKinematic = e.WasKinematic;
                }
        }

        void Update()
        {
            var body = BodyOverlay.Active;
            if (!HandsNow(HandSource, body != null ? new HandProvider(body.Hand) : null, HandsOnlyMode.Active, out var left, out var right))
            {
                LetGoAll();
                return;
            }
            if (Time.unscaledTime - scannedAt > 1f) Scan();
            double t = Time.unscaledTimeAsDouble;
            foreach (var e in entries.Values)
            {
                var rb = e.Body;
                if (rb == null) continue;
                ReleaseOf(rb, out float share, out float seconds);
                e.Rule.Share = share;
                e.Rule.OutsideSeconds = seconds;
                var was = e.Rule.Now;
                var now = e.Rule.Step(t, left, right, new Pose(rb.position, rb.rotation), e.Grabs, e.Size, out Pose target);
                if (now == HandHoldRule.Phase.Held && was != HandHoldRule.Phase.Held)
                {
                    e.WasKinematic = rb.isKinematic;
                    if (!rb.isKinematic)
                    {
                        rb.linearVelocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                    }
                    rb.isKinematic = true;
                    Debug.Log($"[XRE] Picked up with {(e.Rule.Hands == 2 ? "both hands" : "one hand")}: {rb.name}.");
                }
                if (now == HandHoldRule.Phase.Held) MoveFreely(rb, target);
                else if (was == HandHoldRule.Phase.Held)
                {
                    rb.isKinematic = e.WasKinematic;
                    Debug.Log($"[XRE] Let go of {rb.name} ({e.Rule.LetGoBecause}).");
                }
            }
        }

        // To the pose, as far as nothing stands in the way
        public static void MoveFreely(Rigidbody rb, Pose target)
        {
            Vector3 move = target.position - rb.position;
            float distance = move.magnitude;
            if (distance > 1e-5f && rb.SweepTest(move / distance, out RaycastHit hit, distance, QueryTriggerInteraction.Ignore))
                move = move / distance * Mathf.Max(0f, hit.distance - 0.002f);
            rb.transform.SetPositionAndRotation(rb.position + move, target.rotation);
            rb.position = rb.transform.position;
            rb.rotation = target.rotation;
        }
    }
}
