using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace XRE.GroupProject
{
    public sealed class LookSelect : MonoBehaviour
    {
        public const float DotDegrees = 0.4f, RingDegrees = 2.0f, StrokeDegrees = 0.2f, RestMetres = 2f, SurfaceGap = 0.002f;
        public const float GraceMetres = 0.012f, FullSeconds = 0.2f, PressedSeconds = 0.15f, FadeSeconds = 0.2f, WandDim = 0.35f;
        public const float RefreshSeconds = 0.5f, MinSeconds = 1f, MaxSeconds = 5f, StepSeconds = 0.5f, DefaultSeconds = 3f;
        static readonly Color Track = new Color(1f, 1f, 1f, 0.28f), Edge = new Color(11f / 255f, 16f / 255f, 22f / 255f, 0.8f);

        public static LookSelect Instance { get; private set; }

        Transform head;
        Canvas cursorCanvas;
        CanvasGroup cursorGroup;
        UiShapes ring;
        readonly List<Selectable> targets = new List<Selectable>();
        readonly List<XRRayInteractor> rays = new List<XRRayInteractor>();
        readonly OneEuroPoint smoothDir = new OneEuroPoint(1f, 0.5f, 1f), smoothPos = new OneEuroPoint(1f, 0.5f, 1f);
        float refreshAt, heldFor, fullFor = -1f, alpha = 1f;
        Selectable target, pressed, fullTarget;
        UiShapes hoverEdge;
        TrainingFlowManager flow;

        public Selectable Target => target;
        Selectable previewTarget;
        float previewProgress;

        // For the tests' pictures
        public void PreviewFill(Selectable s, float progress, Transform viewFrom = null)
        {
            previewTarget = s;
            previewProgress = Mathf.Clamp01(progress);
            if (viewFrom != null) head = viewFrom;
        }

        public bool CursorShown => cursorCanvas != null && cursorCanvas.gameObject.activeSelf && alpha > 0.01f;
        public float Progress => fullFor >= 0f ? 1f : target != null ? Mathf.Clamp01(heldFor / Seconds) : 0f;
        public bool WandOnInterface { get; private set; }

        // The trainee's time, in half seconds from 1 to 5 s
        public static float Seconds => ClampSeconds(CurrentCues()?.lookSeconds ?? DefaultSeconds);
        public static bool On => CurrentCues()?.lookSelect ?? true;
        public static float ClampSeconds(float s) => Mathf.Clamp(Mathf.Round(s / StepSeconds) * StepSeconds, MinSeconds, MaxSeconds);
        public static string Words(float s) => ClampSeconds(s).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " s";

        static CueSettings CurrentCues()
        {
            var f = Instance != null ? Instance.flow : null;
            if (f == null) f = FindFirstObjectByType<TrainingFlowManager>();
            return f != null ? f.Cues : null;
        }

        public static LookSelect Ensure(Transform head)
        {
            if (Instance != null || head == null) return Instance;
            var l = new GameObject("Look Select").AddComponent<LookSelect>();
            l.head = head;
            return l;
        }

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (cursorCanvas != null) Destroy(cursorCanvas.gameObject);
            ClearHover();
        }

        public static bool WandsLetLook => HandsOnlyMode.Instance == null || HandsOnlyMode.WandsDown;

        // Outside teaching and trials
        public static bool Allowed(TrainingFlowManager flow, bool recording, HandsFreeRecording.Phase handsFree)
        {
            if (recording || handsFree != HandsFreeRecording.Phase.Idle) return false;
            return flow == null || !(flow.Mode == TrainingMode.Learn && flow.State == TrainingState.Practice);
        }

        public static bool IsTarget(Selectable s) =>
            s != null && !(s is TMP_InputField) && !(s is InputField) && !(s is Slider) && !(s is Scrollbar) && !(s is Dropdown) && !(s is TMP_Dropdown);

        public static bool Hits(RectTransform rt, Vector3 origin, Vector3 direction, out float t, float grow = 0f)
        {
            t = 0f;
            Vector3 n = rt.forward;
            float d = Vector3.Dot(direction, n);
            if (Mathf.Abs(d) < 1e-5f) return false;
            t = Vector3.Dot(rt.position - origin, n) / d;
            if (t <= 0f) return false;
            Vector3 local = rt.InverseTransformPoint(origin + direction * t);
            var r = rt.rect;
            float g = grow / Mathf.Max(1e-6f, rt.lossyScale.x);
            return local.x >= r.xMin - g && local.x <= r.xMax + g && local.y >= r.yMin - g && local.y <= r.yMax + g;
        }

        // The nearest pressable target under the ray
        public static Selectable Under(IList<Selectable> candidates, Vector3 origin, Vector3 direction, out float distance, Selectable filling = null)
        {
            const float Tie = 1e-4f;
            Selectable best = null;
            distance = float.PositiveInfinity;
            foreach (var s in candidates)
            {
                if (!Pressable(s)) continue;
                if (Hits((RectTransform)s.transform, origin, direction, out float t) &&
                    (t < distance - Tie || (best != null && t <= distance + Tie && s.transform.IsChildOf(best.transform))))
                {
                    distance = t;
                    best = s;
                }
            }
            bool inside = best != null && filling != null && best != filling && best.transform.IsChildOf(filling.transform);
            if (!inside && filling != null && Pressable(filling) && Hits((RectTransform)filling.transform, origin, direction, out float keep, GraceMetres))
            {
                distance = keep;
                return filling;
            }
            return best;
        }

        public static bool Pressable(Selectable s)
        {
            if (s == null || !IsTarget(s) || !s.isActiveAndEnabled || !s.IsInteractable()) return false;
            foreach (var g in s.GetComponentsInParent<CanvasGroup>())
            {
                if (!g.interactable || g.alpha <= 0.01f) return false;
                if (g.ignoreParentGroups) break;
            }
            return true;
        }

        // One step of the dwell
        public static bool Dwell(ref Selectable target, ref float heldFor, ref Selectable pressed, Selectable now, float dt, float seconds)
        {
            if (now != pressed) pressed = null;
            if (now == null || now == pressed)
            {
                target = null;
                heldFor = 0f;
                return false;
            }
            if (now != target)
            {
                target = now;
                heldFor = 0f;
            }
            heldFor += dt;
            if (heldFor < seconds - 1e-4f) return false;
            pressed = now;
            target = null;
            heldFor = 0f;
            return true;
        }

        public static bool FillingOn(Transform root)
        {
            if (Instance == null || root == null) return false;
            var t = Instance.fullFor >= 0f ? Instance.fullTarget : Instance.target;
            return t != null && t.transform.IsChildOf(root);
        }

        void Refresh()
        {
            targets.Clear();
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (c.renderMode != RenderMode.WorldSpace || !c.isRootCanvas || c == cursorCanvas) continue;
                foreach (var s in c.GetComponentsInChildren<Selectable>()) if (IsTarget(s)) targets.Add(s);
            }
            rays.Clear();
            rays.AddRange(FindObjectsByType<XRRayInteractor>(FindObjectsSortMode.None));
            if (flow == null) flow = FindFirstObjectByType<TrainingFlowManager>();
        }

        bool AnyRayOnInterface()
        {
            foreach (var r in rays)
                if (r != null && r.isActiveAndEnabled && r.TryGetCurrentUIRaycastResult(out var hit) && hit.gameObject != null) return true;
            return false;
        }

        void LateUpdate()
        {
            if (head == null)
            {
                var cam = Camera.main;
                if (cam == null) return;
                head = cam.transform;
            }
            if (Time.unscaledTime >= refreshAt)
            {
                refreshAt = Time.unscaledTime + RefreshSeconds;
                Refresh();
            }
            float dt = Time.unscaledDeltaTime;
            double now = Time.unscaledTimeAsDouble;
            Vector3 dir = smoothDir.Next(head.forward, now), pos = smoothPos.Next(head.position, now);
            dir = dir.sqrMagnitude > 1e-8f ? dir.normalized : head.forward;
            var hf = HandsFreeRecording.Instance;
            bool recording = flow != null && flow.Editor != null && flow.Editor.Recording;
            bool allowed = Allowed(flow, recording, hf != null ? hf.Now : HandsFreeRecording.Phase.Idle);
            bool on = On && allowed && WandsLetLook && (MainMenu.Active == null || MainMenu.Active.InHeadset);
            WandOnInterface = on && AnyRayOnInterface();
            alpha = Mathf.MoveTowards(alpha, on ? 1f : 0f, dt / FadeSeconds);

            float distance = RestMetres;
            if (previewTarget != null)
            {
                target = previewTarget;
                heldFor = previewProgress * Seconds;
                distance = Hits((RectTransform)target.transform, head.position, head.forward, out float t, GraceMetres) ? t : RestMetres;
                alpha = 1f;
                Hover(target);
                DrawCursor(distance);
                return;
            }
            Selectable under = on && !WandOnInterface && fullFor < 0f ? Under(targets, pos, dir, out distance, target) : null;
            if (under == null) distance = RestMetres;
            if (fullFor >= 0f)
            {
                fullFor += dt;
                if (fullFor >= FullSeconds)
                {
                    var t = fullTarget;
                    fullFor = -1f;
                    fullTarget = null;
                    if (on && t != null && Pressable(t)) Press(t);
                }
            }
            else if (Dwell(ref target, ref heldFor, ref pressed, under, dt, Seconds))
            {
                fullFor = 0f;
                fullTarget = pressed;
            }
            Hover(fullFor >= 0f ? fullTarget : target);
            DrawCursor(distance);
        }

        void Press(Selectable s)
        {
            Debug.Log($"[XRE] Look to select: {s.name}.");
            if (AskInPlace.Wants(s))
            {
                AskInPlace.Open(s);
                return;
            }
            Click(s);
        }

        public static void Click(Selectable s)
        {
            if (s == null) return;
            var es = EventSystem.current;
            UiSound.Click(null);
            if (es == null)
            {
                if (s is Button b) b.onClick.Invoke();
                else if (s is Toggle tg) tg.isOn = !tg.isOn;
                return;
            }
            var data = new PointerEventData(es);
            ExecuteEvents.Execute(s.gameObject, data, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(s.gameObject, data, ExecuteEvents.pointerClickHandler);
            if (Instance != null && Instance.isActiveAndEnabled) Instance.StartCoroutine(Release(s, data));
            else ExecuteEvents.Execute(s.gameObject, data, ExecuteEvents.pointerUpHandler);
        }

        static System.Collections.IEnumerator Release(Selectable s, PointerEventData data)
        {
            yield return new WaitForSecondsRealtime(PressedSeconds);
            if (s != null) ExecuteEvents.Execute(s.gameObject, data, ExecuteEvents.pointerUpHandler);
        }

        void Hover(Selectable s)
        {
            if (s == null) { ClearHover(); return; }
            if (hoverEdge != null && hoverEdge.transform.parent == s.transform) return;
            ClearHover();
            var go = new GameObject("Look Edge", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(s.transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            hoverEdge = go.AddComponent<UiShapes>();
            hoverEdge.raycastTarget = false;
            var r = ((RectTransform)s.transform).rect;
            float w = r.width, h = r.height;
            float rad = Mathf.Min(EdgeRadius(s), w / 2f, h / 2f), i = 1f, ri = Mathf.Max(0f, rad - i);
            // Straight sides between the corners, and a quarter arc at each corner
            hoverEdge.Line(new Vector2(rad, i), new Vector2(w - rad, i), 2f, UiKit.Accent, false);
            hoverEdge.Line(new Vector2(rad, h - i), new Vector2(w - rad, h - i), 2f, UiKit.Accent, false);
            hoverEdge.Line(new Vector2(i, rad), new Vector2(i, h - rad), 2f, UiKit.Accent, false);
            hoverEdge.Line(new Vector2(w - i, rad), new Vector2(w - i, h - rad), 2f, UiKit.Accent, false);
            if (ri > 0f)
            {
                hoverEdge.Arc(new Vector2(rad, rad), ri, 180f, 270f, 2f, UiKit.Accent);
                hoverEdge.Arc(new Vector2(w - rad, rad), ri, 270f, 360f, 2f, UiKit.Accent);
                hoverEdge.Arc(new Vector2(w - rad, h - rad), ri, 0f, 90f, 2f, UiKit.Accent);
                hoverEdge.Arc(new Vector2(rad, h - rad), ri, 90f, 180f, 2f, UiKit.Accent);
            }
            hoverEdge.Commit();
        }

        // A target's corner radius
        public static float EdgeRadius(Selectable s) => s is Button b && UiKit.VariantOf(b) == UiVariant.Tile ? 20f : 16f;

        void ClearHover()
        {
            if (hoverEdge != null) Destroy(hoverEdge.gameObject);
            hoverEdge = null;
        }

        void DrawCursor(float distance)
        {
            if (cursorCanvas == null) MakeCursor();
            bool show = alpha > 0.001f;
            if (cursorCanvas.gameObject.activeSelf != show) cursorCanvas.gameObject.SetActive(show);
            if (!show) return;
            cursorGroup.alpha = alpha;
            float d = Mathf.Max(0.3f, distance - SurfaceGap);
            var t = cursorCanvas.transform;
            t.SetPositionAndRotation(head.position + head.forward * d, Quaternion.LookRotation(head.forward, head.up));
            float metres = 2f * d * Mathf.Tan(RingDegrees * Mathf.Deg2Rad / 2f);
            t.localScale = Vector3.one * (metres / 100f);
            ring.Clear();
            var c = new Vector2(50f, 50f);
            float dot = 100f * DotDegrees / RingDegrees, stroke = 100f * StrokeDegrees / RingDegrees, r = 50f - stroke / 2f;
            float dim = WandOnInterface ? WandDim : 1f;
            ring.Disc(c, dot / 2f + 1f, new Color(Edge.r, Edge.g, Edge.b, Edge.a * dim));
            ring.Disc(c, dot / 2f, new Color(1f, 1f, 1f, dim));
            float p = Progress;
            if (!WandOnInterface && (target != null || fullFor >= 0f))
            {
                ring.Ring(c, r, stroke, Track);
                if (p > 0f) ring.Arc(c, r, -90f, -90f + 360f * p, stroke, UiKit.Accent);
            }
            ring.Commit();
        }

        void MakeCursor()
        {
            var go = new GameObject("Look Cursor", typeof(RectTransform));
            cursorCanvas = go.AddComponent<Canvas>();
            cursorCanvas.renderMode = RenderMode.WorldSpace;
            cursorCanvas.sortingOrder = 500;
            cursorGroup = go.AddComponent<CanvasGroup>();
            cursorGroup.blocksRaycasts = false;
            cursorGroup.interactable = false;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(100f, 100f);
            ring = UiKit.Shapes(rt, "Ring", Vector2.zero, new Vector2(100f, 100f));
            ring.raycastTarget = false;
        }
    }

    // Asks once, in place, before an irreversible press by look, with two answer buttons
    public sealed class AskInPlace : MonoBehaviour
    {
        public static readonly (string button, string question, string yes, string no)[] Questions =
        {
            ("Delete", "Delete this step?", "Delete", "Keep"),
            ("Back To Setup", "Leave the headset?", "Leave", "Stay"),
        };

        Selectable source;

        public static bool Wants(Selectable s)
        {
            if (s == null) return false;
            foreach (var q in Questions) if (q.button == s.name) return true;
            return false;
        }

        public static AskInPlace Open(Selectable s)
        {
            (string button, string question, string yes, string no) q = Questions[0];
            foreach (var x in Questions) if (x.button == s.name) q = x;
            var src = (RectTransform)s.transform;
            var parent = (RectTransform)src.parent;
            var old = parent.Find("Ask " + s.name);
            if (old != null) Destroy(old.gameObject);
            var r = src.rect;
            var go = new GameObject("Ask " + s.name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = src.anchorMin;
            rt.anchorMax = src.anchorMax;
            rt.pivot = src.pivot;
            rt.anchoredPosition = src.anchoredPosition;
            rt.sizeDelta = src.sizeDelta;
            rt.SetAsLastSibling();
            var ask = go.AddComponent<AskInPlace>();
            ask.source = s;
            float w = r.width, h = r.height, font = Mathf.Clamp(h * 0.34f, UiKit.MinTextSize, 28f);
            var back = UiKit.Block(rt, "Back", Vector2.zero, new Vector2(w, h), UiKit.Surface2, 16f);
            back.raycastTarget = true;
            float bw = Mathf.Min(160f, (w - 24f) * 0.27f), qw = w - 2f * bw - 32f;
            UiKit.OneLine(rt, "Question", q.question, new Vector2(12f, 0f), new Vector2(qw, h), font, UiKit.Text, true);
            UiKit.Button(rt, "Yes", q.yes, new Vector2(w - 2f * bw - 16f, 6f), new Vector2(bw, h - 12f), UiVariant.QuietDanger,
                () => { ask.Close(); (s as Button)?.onClick.Invoke(); }, font);
            UiKit.Button(rt, "No", q.no, new Vector2(w - bw - 8f, 6f), new Vector2(bw, h - 12f), UiVariant.Secondary, ask.Close, font);
            return ask;
        }

        public void Close()
        {
            if (this != null) Destroy(gameObject);
        }

        void Update()
        {
            if (source == null || !source.isActiveAndEnabled) Close();
        }
    }
}
