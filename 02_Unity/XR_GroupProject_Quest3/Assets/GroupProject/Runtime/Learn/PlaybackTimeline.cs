using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    public sealed class PlaybackTimeline
    {
        public const float Width = 904f, Height = 128f, ButtonSize = 64f, GlyphSize = 28f;
        public const float TrackX = 112f, TrackWidth = 760f, TrackY = 60f, TrackHeight = 8f;
        public const float HeadSize = 26f, HeadDragged = 30f, RingSize = 46f, TargetHeight = 56f, TargetMargin = 16f;
        public const float LabelSize = UiKit.MinTextSize;

        readonly Func<StepReplay> replay;
        readonly Func<StepComparison> comparison;
        readonly TimelineScrub scrub = new TimelineScrub();
        readonly List<Image> ticks = new List<Image>();
        readonly List<float> marks = new List<float>();
        Button play;
        UiShapes playGlyph;
        Image played, head, ring;
        TMP_Text now, end;
        StepComparison marked;
        float markedDuration = -1f;
        int tenths = -3;
        bool? shownPlaying;

        public RectTransform Root { get; private set; }
        public Button PlayButton => play;
        public bool Dragging => scrub.Dragging;
        public IReadOnlyList<float> MarkTimes => marks;

        PlaybackTimeline(Func<StepReplay> replay, Func<StepComparison> comparison)
        {
            this.replay = replay;
            this.comparison = comparison;
        }

        public static PlaybackTimeline Build(RectTransform page, string name, Vector2 at, string label, Func<StepReplay> replay, Func<StepComparison> comparison)
        {
            var t = new PlaybackTimeline(replay, comparison);
            var card = UiKit.Card(page, name, at, new Vector2(Width, Height), UiKit.Surface2);
            t.Root = card.rectTransform;
            t.play = UiKit.Button(card.transform, "Play Pause", "", new Vector2(24f, (Height - ButtonSize) / 2f), new Vector2(ButtonSize, ButtonSize),
                UiVariant.Primary, t.PlayPressed, 0f, ButtonSize / 2f);
            t.playGlyph = LearnGlyphs.Centred(t.play, LearnGlyphs.Kind.Play, GlyphSize);
            UiKit.OneLine(card.transform, "Caption", label, new Vector2(TrackX, 14f), new Vector2(TrackWidth, 30f), LabelSize, UiKit.Muted);
            UiKit.Block(card.transform, "Track", new Vector2(TrackX, TrackY), new Vector2(TrackWidth, TrackHeight), UiKit.Inset, TrackHeight / 2f);
            t.played = UiKit.Block(card.transform, "Played", new Vector2(TrackX, TrackY), new Vector2(0f, TrackHeight), UiKit.Accent, TrackHeight / 2f);
            for (int i = 0; i < StepCompare.MaxMarks; i++)
            {
                var tick = UiKit.Block(card.transform, "Mark " + i, new Vector2(TrackX, TrackY - 8f), new Vector2(6f, TrackHeight + 16f), UiKit.Caution, 3f);
                tick.gameObject.SetActive(false);
                t.ticks.Add(tick);
            }
            t.ring = UiKit.Circle(card.transform, "Playhead Ring", Vector2.zero, RingSize, new Color(UiKit.Accent.r, UiKit.Accent.g, UiKit.Accent.b, 0.28f));
            t.ring.gameObject.SetActive(false);
            t.head = UiKit.Circle(card.transform, "Playhead", Vector2.zero, HeadSize, UiKit.Text);
            t.now = UiKit.OneLine(card.transform, "Now", "", new Vector2(TrackX, 84f), new Vector2(240f, 30f), UiKit.SizeCaption, UiKit.Muted);
            t.end = UiKit.OneLine(card.transform, "End", "", new Vector2(TrackX + TrackWidth - 240f, 84f), new Vector2(240f, 30f), UiKit.SizeCaption, UiKit.Muted,
                false, TextAlignmentOptions.MidlineRight);
            var target = UiKit.Rect(card.transform, "Scrub", new Vector2(TrackX - TargetMargin, TrackY + TrackHeight / 2f - TargetHeight / 2f),
                new Vector2(TrackWidth + 2f * TargetMargin, TargetHeight));
            var area = target.gameObject.AddComponent<Image>();
            area.color = new Color(0f, 0f, 0f, 0f);
            area.raycastTarget = true;
            target.gameObject.AddComponent<TimelineTrack>().Owner = t;
            t.Tick();
            return t;
        }

        // When the page opens
        public void Fill()
        {
            scrub.Cancel();
            markedDuration = -1f;
            tenths = -3;
            shownPlaying = null;
            Tick();
        }

        void PlayPressed()
        {
            var r = replay?.Invoke();
            if (r == null || !r.Active) return;
            if (r.Playing) r.Pause();
            else r.Play();
        }

        // The playhead pressed, dragged and let go at a point along the track
        public void Press(float x)
        {
            var r = replay?.Invoke();
            if (r == null || !r.Active || float.IsNaN(x)) return;
            r.Seek(scrub.Begin(x, TrackWidth, r.Duration), false);
        }

        public void Drag(float x)
        {
            var r = replay?.Invoke();
            if (r == null || !r.Active || !scrub.Dragging || float.IsNaN(x)) return;
            r.Seek(scrub.Move(x, TrackWidth, r.Duration), false);
        }

        public void Release()
        {
            var r = replay?.Invoke();
            if (!scrub.Dragging) return;
            float at = scrub.End(marks, TrackWidth, r != null ? r.Duration : 0f);
            if (r != null && r.Active) r.Seek(at, false);
        }

        // Every frame
        public void Tick()
        {
            var r = replay?.Invoke();
            bool on = r != null && r.Active && r.Duration > 0f;
            var c = comparison?.Invoke();
            float duration = on ? r.Duration : c != null ? c.Duration : 0f;
            if (!ReferenceEquals(c, marked) || !Mathf.Approximately(duration, markedDuration)) PlaceMarks(c, duration);
            if (!on && scrub.Dragging) scrub.Cancel();
            float share = on ? r.Progress : 0f;
            played.rectTransform.sizeDelta = new Vector2(share * TrackWidth, TrackHeight);
            bool dragging = scrub.Dragging;
            float size = dragging ? HeadDragged : HeadSize, x = TrackX + share * TrackWidth, y = TrackY + TrackHeight / 2f;
            UiKit.Place(head.rectTransform, new Vector2(x - size / 2f, y - size / 2f), new Vector2(size, size));
            if (ring.gameObject.activeSelf != dragging) ring.gameObject.SetActive(dragging);
            if (dragging) UiKit.Place(ring.rectTransform, new Vector2(x - RingSize / 2f, y - RingSize / 2f), new Vector2(RingSize, RingSize));
            bool playing = on && !dragging && r.Playing;
            if (shownPlaying != playing)
            {
                shownPlaying = playing;
                LearnGlyphs.Draw(playGlyph, playing ? LearnGlyphs.Kind.Pause : LearnGlyphs.Kind.Play);
            }
            if (play.interactable != on) play.interactable = on;
            int t = on ? Mathf.RoundToInt(r.Seconds * 10f) : -2;
            if (t == tenths) return;
            tenths = t;
            now.text = on ? UiCopy.Live($"{t / 10f:0.0}") + " s" : "";
            end.text = on ? $"{r.Duration:0.0} s" : "";
        }

        // The marks at their moments on the track, in their tones
        void PlaceMarks(StepComparison c, float duration)
        {
            marked = c;
            markedDuration = duration;
            marks.Clear();
            for (int i = 0; i < ticks.Count; i++)
            {
                bool show = c != null && i < c.Marks.Count && duration > 0f;
                if (ticks[i].gameObject.activeSelf != show) ticks[i].gameObject.SetActive(show);
                if (!show) continue;
                var m = c.Marks[i];
                marks.Add(Mathf.Clamp(m.At, 0f, duration));
                float x = TrackX + Mathf.Clamp01(m.At / duration) * TrackWidth;
                UiKit.Place(ticks[i].rectTransform, new Vector2(x - 3f, TrackY - 8f), new Vector2(6f, TrackHeight + 16f));
                ticks[i].color = UiKit.ToneColor(m.Tone);
            }
        }
    }

    // Playhead arithmetic for the timeline: point to seconds, press, drag and snap to marks
    public sealed class TimelineScrub
    {
        public const float SnapUnits = 24f;

        public bool Dragging { get; private set; }
        public float Seconds { get; private set; }

        public static float SecondsAt(float x, float trackWidth, float duration) =>
            trackWidth <= 0f || duration <= 0f || float.IsNaN(x) ? 0f : Mathf.Clamp01(x / trackWidth) * duration;

        // How near a mark, in seconds, a release snaps to it on a track of this width and length
        public static float SnapSeconds(float trackWidth, float duration) => trackWidth > 0f && duration > 0f ? SnapUnits / trackWidth * duration : 0f;

        // The nearest mark within 'within' seconds, else the time as it is
        public static float Snap(float seconds, IReadOnlyList<float> marks, float within)
        {
            float best = seconds, nearest = float.PositiveInfinity;
            if (marks != null)
                foreach (float m in marks)
                {
                    float d = Mathf.Abs(m - seconds);
                    if (d <= within && d < nearest)
                    {
                        nearest = d;
                        best = m;
                    }
                }
            return best;
        }

        public float Begin(float x, float trackWidth, float duration)
        {
            Dragging = true;
            return Seconds = SecondsAt(x, trackWidth, duration);
        }

        public float Move(float x, float trackWidth, float duration)
        {
            if (Dragging) Seconds = SecondsAt(x, trackWidth, duration);
            return Seconds;
        }

        public float End(IReadOnlyList<float> marks, float trackWidth, float duration)
        {
            if (Dragging) Seconds = Mathf.Clamp(Snap(Seconds, marks, SnapSeconds(trackWidth, duration)), 0f, Mathf.Max(0f, duration));
            Dragging = false;
            return Seconds;
        }

        public void Cancel() => Dragging = false;
    }

    // The timeline track's target
    [DisallowMultipleComponent]
    public sealed class TimelineTrack : MonoBehaviour, IPointerEnterHandler, IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerUpHandler
    {
        public PlaybackTimeline Owner { get; internal set; }

        public void OnPointerEnter(PointerEventData e) => UiSound.Hover(e);

        public void OnPointerDown(PointerEventData e)
        {
            UiSound.Click(e);
            Owner?.Press(AlongTrack(e));
        }

        public void OnBeginDrag(PointerEventData e) => Owner?.Drag(AlongTrack(e));

        public void OnDrag(PointerEventData e) => Owner?.Drag(AlongTrack(e));

        public void OnEndDrag(PointerEventData e) => Owner?.Release();

        public void OnPointerUp(PointerEventData e) => Owner?.Release();

        void OnDisable() => Owner?.Release();

        // Units from the track's left end where the pointer is
        float AlongTrack(PointerEventData e)
        {
            var rt = (RectTransform)transform;
            Vector2 local;
            var hit = e.pointerCurrentRaycast;
            if (hit.isValid && hit.worldPosition != Vector3.zero) local = rt.InverseTransformPoint(hit.worldPosition);
            else
            {
                var cam = e.pressEventCamera != null ? e.pressEventCamera : e.enterEventCamera;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, cam, out local)) return float.NaN;
            }
            return local.x - rt.rect.xMin - PlaybackTimeline.TargetMargin;
        }
    }

    // The small line glyphs of Learn's buttons, drawn in white in a 24-unit box and tinted with the button's word
    public static class LearnGlyphs
    {
        public enum Kind { Play, Pause, Stop, Restart, List, Home }

        public const float Size = 28f, Gap = 12f;
        const float Stroke = 2.2f;

        public static void Draw(UiShapes g, Kind kind)
        {
            if (g == null) return;
            g.Design = new Vector2(24f, 24f);
            g.Clear();
            var c = Color.white;
            switch (kind)
            {
                case Kind.Play:
                    g.Triangle(new Vector2(7.5f, 4.5f), new Vector2(19.5f, 12f), new Vector2(7.5f, 19.5f), c);
                    break;
                case Kind.Pause:
                    g.Line(new Vector2(8.5f, 6f), new Vector2(8.5f, 18f), 3.6f, c);
                    g.Line(new Vector2(15.5f, 6f), new Vector2(15.5f, 18f), 3.6f, c);
                    break;
                case Kind.Stop:
                    g.Triangle(new Vector2(6.5f, 6.5f), new Vector2(17.5f, 6.5f), new Vector2(17.5f, 17.5f), c);
                    g.Triangle(new Vector2(6.5f, 6.5f), new Vector2(17.5f, 17.5f), new Vector2(6.5f, 17.5f), c);
                    break;
                case Kind.Restart:
                {
                    var centre = new Vector2(12f, 12.5f);
                    const float r = 7.5f, endDeg = 240f;
                    g.Arc(centre, r, endDeg - 300f, endDeg, Stroke, c);
                    float a = endDeg * Mathf.Deg2Rad;
                    var radial = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    var along = new Vector2(-radial.y, radial.x);
                    var p = centre + radial * r;
                    g.Triangle(p + along * 3.4f, p - along * 1.4f + radial * 3.4f, p - along * 1.4f - radial * 3.4f, c);
                    break;
                }
                case Kind.List:
                    for (int i = 0; i < 3; i++)
                    {
                        float y = 7f + 5f * i;
                        g.Disc(new Vector2(5f, y), 1.5f, c);
                        g.Line(new Vector2(9.5f, y), new Vector2(19.5f, y), Stroke, c);
                    }
                    break;
                case Kind.Home:
                    g.Polyline(new[] { new Vector2(3.5f, 11.5f), new Vector2(12f, 4f), new Vector2(20.5f, 11.5f) }, Stroke, c);
                    g.Polyline(new[] { new Vector2(6f, 9.5f), new Vector2(6f, 20f), new Vector2(18f, 20f), new Vector2(18f, 9.5f) }, Stroke, c);
                    g.Polyline(new[] { new Vector2(10f, 20f), new Vector2(10f, 14.5f), new Vector2(14f, 14.5f), new Vector2(14f, 20f) }, 2f, c);
                    break;
            }
            g.Commit();
        }

        public static Button Button(Transform parent, string name, string label, Vector2 at, Vector2 size, UiVariant variant, UnityAction onClick, Kind kind,
            float fontSize = 0f)
        {
            var b = UiKit.Button(parent, name, label, at, size, variant, onClick, fontSize);
            var skin = b.GetComponent<UiSkin>();
            var g = UiKit.Shapes(b.transform, "Glyph", Vector2.zero, new Vector2(Size, Size));
            skin.Tinted.Add(g);
            Draw(g, kind);
            Lay(b, label);
            skin.Refresh(true);
            return b;
        }

        // A glyph alone in the middle of a button
        public static UiShapes Centred(Button b, Kind kind, float size)
        {
            var box = ((RectTransform)b.transform).sizeDelta;
            var g = UiKit.Shapes(b.transform, "Glyph", new Vector2((box.x - size) / 2f, (box.y - size) / 2f), new Vector2(size, size));
            var skin = b.GetComponent<UiSkin>();
            skin.Tinted.Add(g);
            Draw(g, kind);
            skin.Refresh(true);
            return g;
        }

        public static void Set(Button b, string label, Kind kind)
        {
            var skin = b != null ? b.GetComponent<UiSkin>() : null;
            if (skin == null || skin.Text == null || skin.Text.text == label) return;
            skin.Text.text = label;
            var glyph = b.transform.Find("Glyph");
            if (glyph != null) Draw(glyph.GetComponent<UiShapes>(), kind);
            Lay(b, label);
        }

        // The word moves right by half the glyph and its gap
        static void Lay(Button b, string label)
        {
            var skin = b.GetComponent<UiSkin>();
            var t = skin.Text;
            var box = ((RectTransform)b.transform).sizeDelta;
            float w = Mathf.Ceil(UiKit.TextWidth(label, t.fontSize, true));
            t.margin = new Vector4(16f + Size + Gap, 0f, 16f, 0f);
            var glyph = b.transform.Find("Glyph") as RectTransform;
            if (glyph != null) UiKit.Place(glyph, new Vector2(Mathf.Max(8f, (box.x - w - Gap - Size) / 2f), (box.y - Size) / 2f), new Vector2(Size, Size));
        }
    }
}
