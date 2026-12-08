using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // A part that fades itself when the work cell turns see-through
    public interface ISeeThrough
    {
        void SetOpacity(float opacity);
    }

    // Fades a work-cell piece see-through while the head is near it along the floor
    public sealed class SeeThroughNear : MonoBehaviour
    {
        public const float NearMetres = 0.6f, FarMetres = 0.8f, Faded = 0.3f, FadeSeconds = 0.2f;

        readonly List<Renderer> renderers = new List<Renderer>();
        readonly List<Renderer> plain = new List<Renderer>();
        readonly List<CanvasGroup> canvases = new List<CanvasGroup>();
        readonly List<ISeeThrough> fading = new List<ISeeThrough>();
        float nextScan, opacity = 1f;
        bool near, hidden;

        public bool Near => near;
        public float Opacity => opacity;

        public static SeeThroughNear Attach(GameObject piece)
        {
            if (piece == null) return null;
            return piece.GetComponent<SeeThroughNear>() ?? piece.AddComponent<SeeThroughNear>();
        }

        // Whether the head counts as near
        public static bool IsNear(bool wasNear, float floorDistance) => floorDistance < (wasNear ? FarMetres : NearMetres);

        // The opacity one step on
        public static float Step(float opacity, bool near, float dt) =>
            Mathf.MoveTowards(opacity, near ? Faded : 1f, (1f - Faded) * dt / FadeSeconds);

        // The floor distance from a point to a box on the floor
        public static float FloorDistance(Vector3 head, Bounds b)
        {
            float dx = Mathf.Max(0f, Mathf.Abs(head.x - b.center.x) - b.extents.x);
            float dz = Mathf.Max(0f, Mathf.Abs(head.z - b.center.z) - b.extents.z);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        void Scan()
        {
            renderers.Clear();
            plain.Clear();
            canvases.Clear();
            fading.Clear();
            GetComponentsInChildren(true, renderers);
            foreach (var f in GetComponentsInChildren<ISeeThrough>(true)) fading.Add(f);
            var fadedBy = new HashSet<Transform>();
            foreach (var f in fading) if (f is Component c) fadedBy.Add(c.transform);
            foreach (var r in renderers)
            {
                bool own = false;
                for (var t = r.transform; t != null && t != transform.parent; t = t.parent)
                    if (fadedBy.Contains(t)) { own = true; break; }
                if (!own) plain.Add(r);
            }
            foreach (var c in GetComponentsInChildren<Canvas>(true))
                canvases.Add(c.GetComponent<CanvasGroup>() ?? c.gameObject.AddComponent<CanvasGroup>());
            nextScan = Time.unscaledTime + 2f;
        }

        void LateUpdate()
        {
            if (Time.unscaledTime >= nextScan) Scan();
            Camera cam = Camera.main;
            if (cam == null) return;
            bool any = false;
            var b = new Bounds();
            foreach (var r in renderers)
            {
                if (r == null || !r.gameObject.activeInHierarchy) continue;
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            var corners = new Vector3[4];
            foreach (var g in canvases)
            {
                if (g == null || !(g.transform is RectTransform rt)) continue;
                rt.GetWorldCorners(corners);
                foreach (var c in corners)
                {
                    if (!any) { b = new Bounds(c, Vector3.zero); any = true; }
                    else b.Encapsulate(c);
                }
            }
            near = any && IsNear(near, FloorDistance(cam.transform.position, b));
            float next = Step(opacity, near, Time.unscaledDeltaTime);
            if (Mathf.Approximately(next, opacity)) return;
            opacity = next;
            Apply();
        }

        void Apply()
        {
            foreach (var g in canvases) if (g != null) g.alpha = opacity;
            foreach (var f in fading) f?.SetOpacity(opacity);
            bool hide = opacity < (1f + Faded) / 2f;
            if (hide == hidden) return;
            hidden = hide;
            foreach (var r in plain) if (r != null) r.forceRenderingOff = hide;
        }

        void OnDisable()
        {
            opacity = 1f;
            near = false;
            hidden = true;
            Apply();
        }
    }
}
