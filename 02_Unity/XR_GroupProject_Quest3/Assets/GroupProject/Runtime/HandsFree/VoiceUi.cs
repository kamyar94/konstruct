using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The listening icon's states
    public enum ListenLook { Hidden, Ready, Listening, Offline }

    // What voice control shows on the canvas
    public static class VoiceUi
    {
        public const float PillHeight = 56f, PillAbove = 90f, PillFont = 24f, HeardSeconds = 1.5f, FadeSeconds = 0.2f;
        public const float IconSize = 64f, IconGap = 12f, RingWidth = 3f, GlyphSize = 30f, TitleGap = 24f, TitleSmall = 40f;
        public const float WordsFont = 22f, WordsPad = 24f, SayGap = 10f, WordsToIcon = 12f, LeftMost = 48f;
        public const float PulseSeconds = 1.4f, PulseDelay = 0.7f, PulseScale = 1.55f, PulseAlpha = 0.6f;
        public const float TipHeight = 48f, TipPad = 16f, TipFont = 22f, TipBelow = 8f;
        public const string Say = "Say", Separator = " · ";

        static RectTransform canvasArea;
        static HeardPill pill;
        static readonly List<ListeningChip> chips = new List<ListeningChip>();

        // The canvas's page area, above whose top edge the pill shows
        public static void Attach(RectTransform area) => canvasArea = area;

        public static string HeardWords(string word) => "Heard: " + word;

        public static void ShowHeard(string word)
        {
            if (canvasArea == null) return;
            if (pill == null) pill = HeardPill.Build(canvasArea);
            pill.Show(HeardWords(word));
        }

        // The icon's state
        public static ListenLook LookOf(bool on, bool ready, bool paused, bool silent)
        {
            if (!on) return ListenLook.Hidden;
            if (!ready || silent) return ListenLook.Offline;
            return paused ? ListenLook.Ready : ListenLook.Listening;
        }

        // The tooltip of each state
        public static string TipOf(ListenLook look) =>
            look == ListenLook.Ready ? "Ready: press to listen"
            : look == ListenLook.Listening ? "Listening: press to stop"
            : look == ListenLook.Offline ? "Offline: press to try again" : "";

        // The pill's line
        public static string WordsLine(IList<string> words) => words == null || words.Count == 0 ? "" : Say + " " + string.Join(Separator, words);

        // The pill's width for "Say" and its words
        public static float PillWidth(float sayWidth, float wordsWidth) => WordsPad + sayWidth + SayGap + wordsWidth + WordsToIcon + IconSize;

        public static float TitleSizeFor(float size, float widthAtSize, float room) => widthAtSize <= room ? size : Mathf.Min(size, TitleSmall);

        public static float TitleRoom(float builtWidth, float left, float titleX) => Mathf.Max(0f, Mathf.Min(builtWidth, left - TitleGap - titleX));

        public static Color ColourOf(ListenLook look) => look == ListenLook.Listening ? UiKit.Safe : look == ListenLook.Offline ? UiKit.High : UiKit.Accent;

        public static Color FillOf(ListenLook look) => Color.Lerp(UiKit.Surface, ColourOf(look), look == ListenLook.Listening ? 0.16f : 0.14f);
        public static Color WordsFill => Color.Lerp(UiKit.Surface, UiKit.Safe, 0.10f);

        public static ListeningChip Chip(RectTransform header, Vector2 topRight)
        {
            var c = ListeningChip.Build(header, topRight);
            chips.Add(c);
            return c;
        }

        // The icon's microphone in a size-by-size box
        public static void DrawMicrophone(UiShapes g, float size, Color colour, bool slashed)
        {
            float m = size, w = m * 0.09f, x = m * 0.5f, r = m * 0.15f, top = m * 0.2f, bottom = m * 0.52f;
            g.Clear();
            g.Arc(new Vector2(x, top), r, 180f, 360f, w, colour);
            g.Line(new Vector2(x - r, top), new Vector2(x - r, bottom), w, colour, false);
            g.Line(new Vector2(x + r, top), new Vector2(x + r, bottom), w, colour, false);
            g.Arc(new Vector2(x, bottom), r, 0f, 180f, w, colour);
            g.Arc(new Vector2(x, m * 0.48f), m * 0.28f, 0f, 180f, w, colour);
            g.Line(new Vector2(x, m * 0.76f), new Vector2(x, m * 0.88f), w, colour, false);
            g.Line(new Vector2(m * 0.34f, m * 0.9f), new Vector2(m * 0.66f, m * 0.9f), w, colour, true);
            if (slashed) g.Line(new Vector2(m * 0.16f, m * 0.1f), new Vector2(m * 0.84f, m * 0.9f), w, colour, true);
            g.Commit();
        }

        // The level from the microphone, 0 to 1
        public static float Level => MicLevel.Value;
    }

    public sealed class HeardPill : MonoBehaviour
    {
        CanvasGroup group;
        TextMeshProUGUI text;
        UiShapes mark;
        RectTransform rt;
        float shownAt = float.NegativeInfinity;

        public static HeardPill Build(RectTransform area)
        {
            var card = UiKit.Card(area, "Heard Pill", Vector2.zero, new Vector2(300f, VoiceUi.PillHeight), UiKit.Surface2, VoiceUi.PillHeight / 2f, UiKit.Accent, 2f);
            var p = card.gameObject.AddComponent<HeardPill>();
            p.rt = card.rectTransform;
            p.group = card.gameObject.AddComponent<CanvasGroup>();
            p.group.alpha = 0f;
            p.group.blocksRaycasts = false;
            p.mark = UiKit.Shapes(p.rt, "Mark", new Vector2(20f, (VoiceUi.PillHeight - 24f) / 2f), new Vector2(24f, 24f));
            p.text = UiKit.OneLine(p.rt, "Words", "", new Vector2(54f, 0f), new Vector2(240f, VoiceUi.PillHeight), VoiceUi.PillFont, UiKit.Text, true);
            VoiceWords.Draw(p.mark, 24f, UiKit.Text);
            card.gameObject.SetActive(false);
            return p;
        }

        public void Show(string words)
        {
            gameObject.SetActive(true);
            text.text = words;
            float w = 54f + text.GetPreferredValues(words).x + 24f;
            var area = (RectTransform)rt.parent;
            UiKit.Place(rt, new Vector2((area.rect.width - w) / 2f, -VoiceUi.PillAbove - VoiceUi.PillHeight), new Vector2(w, VoiceUi.PillHeight));
            UiKit.Place(text.rectTransform, new Vector2(54f, 0f), new Vector2(w - 54f - 16f, VoiceUi.PillHeight));
            shownAt = Time.unscaledTime;
            group.alpha = 1f;
        }

        void Update()
        {
            float t = Time.unscaledTime - shownAt;
            group.alpha = t < VoiceUi.HeardSeconds ? 1f : Mathf.Clamp01(1f - (t - VoiceUi.HeardSeconds) / VoiceUi.FadeSeconds);
            if (group.alpha <= 0f) gameObject.SetActive(false);
        }
    }

    // The listening icon in a page's header, with its pill of the page's words while it listens
    public sealed class ListeningChip : MonoBehaviour
    {
        public const float DownSeconds = 1f;

        public static readonly float PulseBox = Mathf.Ceil(VoiceUi.IconSize * VoiceUi.PulseScale) + 2f;

        // For the tests' pictures
        public static ListenLook? Preview;

        RectTransform rt, body, pill, pulse, tip;
        Image fill;
        UiShapes ring, glyph;
        readonly UiShapes[] pulses = new UiShapes[2];
        TextMeshProUGUI say, wordsText, tipText;
        TMP_Text title;
        Button icon;
        Vector2 topRight;
        ListenLook shown = ListenLook.Hidden;
        string shownLine = "";
        float pillWidth, checkAt, downSince, titleMax = -1f, titleSize, fittedWidth = -1f;
        string fittedText;
        bool laid, hovered;

        // The page's main word alone in the pill
        public bool MainWordOnly;

        public RectTransform Rect => rt;
        public Button Icon => icon;
        public ListenLook Look => shown;
        public string WordsShown => pillWidth > 0f ? shownLine : "";
        // The left edge of what shows
        public float Left => topRight.x - (pillWidth > 0f ? pillWidth : VoiceUi.IconSize);
        public bool TipShown => tip != null && tip.gameObject.activeSelf;
        public TMP_Text Title
        {
            get => title;
            set
            {
                title = value;
                titleMax = -1f;
                fittedWidth = -1f;
            }
        }

        public Vector2 TopRight
        {
            get => topRight;
            set
            {
                if ((value - topRight).sqrMagnitude < 0.25f) return;
                topRight = value;
                laid = false;
                checkAt = 0f;
            }
        }

        public static ListeningChip Build(RectTransform parent, Vector2 topRight)
        {
            float s = VoiceUi.IconSize;
            var root = UiKit.Rect(parent, "Listening Chip", new Vector2(topRight.x - s, topRight.y), new Vector2(s, s));
            var c = root.gameObject.AddComponent<ListeningChip>();
            c.rt = root;
            c.topRight = topRight;
            c.body = UiKit.Rect(root, "Body", Vector2.zero, new Vector2(s, s));
            c.pill = UiKit.Card(c.body, "Words Pill", Vector2.zero, new Vector2(s, s), VoiceUi.WordsFill, s / 2f, UiKit.SafeBorder, 2f).rectTransform;
            c.say = UiKit.OneLine(c.pill, "Say", VoiceUi.Say, new Vector2(VoiceUi.WordsPad, 0f), new Vector2(60f, s), VoiceUi.WordsFont, UiKit.Safe, true);
            c.wordsText = UiKit.OneLine(c.pill, "Words", "", new Vector2(VoiceUi.WordsPad + 60f, 0f), new Vector2(100f, s), VoiceUi.WordsFont, UiKit.Text);
            UiKit.SemiBold(c.wordsText);
            c.pill.gameObject.SetActive(false);
            c.pulse = UiKit.Rect(c.body, "Pulse", Vector2.zero, new Vector2(PulseBox, PulseBox));
            c.pulse.gameObject.AddComponent<Canvas>().vertexColorAlwaysGammaSpace = true;
            for (int i = 0; i < c.pulses.Length; i++) c.pulses[i] = UiKit.Shapes(c.pulse, "Ring " + (i + 1), Vector2.zero, new Vector2(PulseBox, PulseBox));
            c.pulse.gameObject.SetActive(false);
            c.fill = UiKit.Circle(c.body, "Listening Icon", Vector2.zero, s, VoiceUi.FillOf(ListenLook.Ready));
            c.fill.raycastTarget = true;
            c.icon = c.fill.gameObject.AddComponent<Button>();
            c.icon.targetGraphic = c.fill;
            c.icon.transition = Selectable.Transition.None;
            c.icon.navigation = new Navigation { mode = Navigation.Mode.None };
            c.icon.onClick.AddListener(c.Pressed);
            c.fill.gameObject.AddComponent<ListeningIconPointer>().Chip = c;
            c.ring = UiKit.Shapes(c.fill.transform, "Ring", Vector2.zero, new Vector2(s, s));
            c.glyph = UiKit.Shapes(c.fill.transform, "Microphone", new Vector2((s - VoiceUi.GlyphSize) / 2f, (s - VoiceUi.GlyphSize) / 2f), new Vector2(VoiceUi.GlyphSize, VoiceUi.GlyphSize));
            c.Lay(ListenLook.Ready, null);
            VoiceWords.MarkTablet(parent);
            return c;
        }

        // Each time its page shows
        void OnEnable()
        {
            if (rt != null) VoiceWords.MarkTablet(rt.parent);
            checkAt = 0f;
        }

        void Update()
        {
            float now = Time.unscaledTime;
            if (now >= checkAt)
            {
                checkAt = now + VoiceCommands.CheckSeconds;
                Refresh(Preview ?? LookNow(now));
            }
            if (shown == ListenLook.Listening && UiFade.Motion) Pulse(now);
        }

        ListenLook LookNow(float now)
        {
            if (!VoiceCommands.On()) return ListenLook.Hidden;
            var vc = VoiceCommands.Instance;
            _ = MicLevel.Value;
            bool wanted = vc != null && VoiceCommands.WantedOf(true, vc.Paused, SpatialTyping.Busy);
            if (!wanted || vc.Ready) downSince = now;
            bool ready = vc != null && Microphone.devices.Length > 0 && VoiceCommands.SpeechThere && now - downSince < DownSeconds;
            return VoiceUi.LookOf(true, ready, !wanted, MicLevel.Silent);
        }

        // Ready becomes Listening and Listening Ready
        void Pressed()
        {
            var look = Preview ?? shown;
            var vc = VoiceCommands.Ensure();
            if (look == ListenLook.Offline) vc.Retry();
            else vc.Paused = look == ListenLook.Listening;
            downSince = Time.unscaledTime;
            checkAt = Time.unscaledTime + VoiceCommands.CheckSeconds;
            if (Preview == null) Refresh(look == ListenLook.Listening ? ListenLook.Ready : ListenLook.Listening);
        }

        void Refresh(ListenLook look)
        {
            List<string> words = null;
            if (look == ListenLook.Listening)
            {
                var vc = VoiceCommands.Instance;
                words = VoiceWords.PageWords((RectTransform)rt.parent, vc != null && vc.RecordingOrTry ? VoiceWords.Listening(true) : null);
                if (MainWordOnly && words.Count > 1)
                {
                    string main = VoiceWords.MainWord((RectTransform)rt.parent);
                    if (main.Length > 0 && words.Exists(w => string.Equals(w, main, System.StringComparison.OrdinalIgnoreCase))) words = new List<string> { main };
                }
            }
            string line = VoiceUi.WordsLine(words);
            if (!laid || look != shown || line != shownLine) Lay(look, words);
            FitTitle();
        }

        void Lay(ListenLook look, List<string> words)
        {
            shown = look;
            shownLine = VoiceUi.WordsLine(words);
            laid = true;
            bool on = look != ListenLook.Hidden;
            if (body.gameObject.activeSelf != on) body.gameObject.SetActive(on);
            pillWidth = 0f;
            float s = VoiceUi.IconSize;
            if (on)
            {
                var colour = VoiceUi.ColourOf(look);
                fill.color = VoiceUi.FillOf(look);
                ring.Clear();
                ring.Ring(new Vector2(s / 2f, s / 2f), (s - VoiceUi.RingWidth) / 2f, VoiceUi.RingWidth, colour);
                ring.Commit();
                VoiceUi.DrawMicrophone(glyph, VoiceUi.GlyphSize, colour, look == ListenLook.Offline);
                bool hasPill = look == ListenLook.Listening && words != null && words.Count > 0;
                if (hasPill)
                {
                    wordsText.text = string.Join(VoiceUi.Separator, words);
                    float sayW = Mathf.Ceil(say.GetPreferredValues(VoiceUi.Say).x) + 2f;
                    float wordsW = Mathf.Ceil(wordsText.GetPreferredValues(wordsText.text).x) + 2f;
                    wordsW = Mathf.Min(wordsW, Mathf.Max(0f, topRight.x - VoiceUi.LeftMost - VoiceUi.PillWidth(sayW, 0f)));
                    pillWidth = VoiceUi.PillWidth(sayW, wordsW);
                    UiKit.Place(say.rectTransform, new Vector2(VoiceUi.WordsPad, 0f), new Vector2(sayW, s));
                    UiKit.Place(wordsText.rectTransform, new Vector2(VoiceUi.WordsPad + sayW + VoiceUi.SayGap, 0f), new Vector2(wordsW, s));
                }
                if (pill.gameObject.activeSelf != hasPill) pill.gameObject.SetActive(hasPill);
                if (pulse.gameObject.activeSelf != (look == ListenLook.Listening)) pulse.gameObject.SetActive(look == ListenLook.Listening);
            }
            float width = pillWidth > 0f ? pillWidth : s;
            UiKit.Place(rt, new Vector2(topRight.x - width, topRight.y), new Vector2(width, s));
            UiKit.Place(body, Vector2.zero, new Vector2(width, s));
            UiKit.Place(pill, Vector2.zero, new Vector2(width, s));
            UiKit.Place(fill.rectTransform, new Vector2(width - s, 0f), new Vector2(s, s));
            UiKit.Place(pulse, new Vector2(width - s - (PulseBox - s) / 2f, -(PulseBox - s) / 2f), new Vector2(PulseBox, PulseBox));
            if (on && look == ListenLook.Listening) Pulse(Time.unscaledTime);
            if (tip != null) ShowTip(hovered && on);
        }

        void Pulse(float now)
        {
            float s = VoiceUi.IconSize, c = PulseBox / 2f;
            for (int i = 0; i < pulses.Length; i++)
            {
                float t = UiFade.Motion ? Mathf.Repeat(now - i * VoiceUi.PulseDelay, VoiceUi.PulseSeconds) / VoiceUi.PulseSeconds : 0.3f + 0.4f * i;
                float r = (s - VoiceUi.RingWidth) / 2f * Mathf.Lerp(1f, VoiceUi.PulseScale, t);
                var colour = UiKit.Safe;
                colour.a = VoiceUi.PulseAlpha * (1f - t);
                pulses[i].Clear();
                pulses[i].Ring(new Vector2(c, c), r, VoiceUi.RingWidth, colour);
                pulses[i].Commit();
            }
        }

        // The title keeps TitleGap clear of the icon and its pill
        void FitTitle()
        {
            if (title == null) return;
            var trt = title.rectTransform;
            if (titleMax < 0f)
            {
                titleMax = trt.sizeDelta.x;
                titleSize = title.fontSize;
            }
            float w = VoiceUi.TitleRoom(titleMax, Left, trt.anchoredPosition.x);
            string text = title.text ?? "";
            if (Mathf.Abs(w - fittedWidth) < 0.5f && text == fittedText) return;
            fittedWidth = w;
            fittedText = text;
            trt.sizeDelta = new Vector2(w, trt.sizeDelta.y);
            title.fontSize = titleSize;
            if (text.Length > 0) title.fontSize = VoiceUi.TitleSizeFor(titleSize, title.GetPreferredValues(text).x, w);
        }

        internal void Hover(bool on)
        {
            hovered = on;
            ShowTip(on && shown != ListenLook.Hidden);
        }

        // The tooltip under the icon, its right edge on the icon's, over the page
        void ShowTip(bool show)
        {
            if (show && tip == null)
            {
                tip = UiKit.Card(rt.parent, "Listening Tip", Vector2.zero, new Vector2(200f, VoiceUi.TipHeight), UiKit.Surface3, 12f, UiKit.LineStrong, 2f).rectTransform;
                tipText = UiKit.OneLine(tip, "Words", "", new Vector2(VoiceUi.TipPad, 0f), new Vector2(200f, VoiceUi.TipHeight), VoiceUi.TipFont, UiKit.Text);
            }
            if (tip == null) return;
            if (show)
            {
                string words = VoiceUi.TipOf(shown);
                tipText.text = words;
                float w = Mathf.Ceil(tipText.GetPreferredValues(words).x) + 2f + 2f * VoiceUi.TipPad;
                UiKit.Place(tip, new Vector2(topRight.x - w, topRight.y + VoiceUi.IconSize + VoiceUi.TipBelow), new Vector2(w, VoiceUi.TipHeight));
                UiKit.Place(tipText.rectTransform, new Vector2(VoiceUi.TipPad, 0f), new Vector2(w - 2f * VoiceUi.TipPad, VoiceUi.TipHeight));
                tip.SetAsLastSibling();
            }
            if (tip.gameObject.activeSelf != show) tip.gameObject.SetActive(show);
        }

        void OnDisable()
        {
            hovered = false;
            if (tip != null) tip.gameObject.SetActive(false);
        }
    }

    // The listening icon pointed at
    public sealed class ListeningIconPointer : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public ListeningChip Chip;

        public void OnPointerEnter(PointerEventData e)
        {
            if (Chip != null) Chip.Hover(true);
            UiSound.Hover(e);
        }

        public void OnPointerExit(PointerEventData e)
        {
            if (Chip != null) Chip.Hover(false);
        }

        public void OnPointerClick(PointerEventData e) => UiSound.Click(e);

        void OnDisable()
        {
            if (Chip != null) Chip.Hover(false);
        }
    }

    // The microphone's level for the listening icon
    public static class MicLevel
    {
        public const float SilentSeconds = 2f;

        static AudioClip clip;
        static string device;
        static bool failed;
        static float lastRead = -1f, value, movedAt;
        static int lastPosition = -1;
        static readonly float[] samples = new float[512];

        // Name of the microphone being read
        public static string Device => clip == null ? "" : device ?? "the default microphone";
        public static bool Silent => clip != null && Time.unscaledTime - movedAt > SilentSeconds;

        // Unity's name for the microphone speech listens to
        public static string SpeechMicrophone()
        {
            string windows = SoundDevices.DefaultName(true);
            return SoundDevices.UnityMicrophone(Microphone.devices, windows);
        }

        public static float Value
        {
            get
            {
                if (Time.unscaledTime - lastRead < 0.05f) return value;
                lastRead = Time.unscaledTime;
                value = Read();
                return value;
            }
        }

        public static void Retry()
        {
            try
            {
                if (clip != null) Microphone.End(device);
            }
            catch (System.Exception) { }
            clip = null;
            device = null;
            failed = false;
            lastRead = -1f;
            lastPosition = -1;
            value = 0f;
        }

        static float Read()
        {
            if (failed || Application.isBatchMode) return 0f;
            try
            {
                if (clip == null)
                {
                    if (Microphone.devices.Length == 0) { failed = true; return 0f; }
                    device = SpeechMicrophone();
                    clip = Microphone.Start(device, true, 1, 16000);
                    if (clip == null) { failed = true; return 0f; }
                    movedAt = Time.unscaledTime;
                    Debug.Log($"[XRE] Voice control: the level shows {Device}, the microphone Windows' speech recognition listens to.");
                }
                int position = Microphone.GetPosition(device);
                bool moving = position != lastPosition;
                lastPosition = position;
                int pos = position - samples.Length;
                if (pos < 0) return 0f;
                clip.GetData(samples, pos);
                float sum = 0f;
                foreach (var s in samples) sum += s * s;
                float rms = Mathf.Sqrt(sum / samples.Length);
                if (moving && rms > 1e-6f) movedAt = Time.unscaledTime;
                return Mathf.Clamp01(rms * 12f);
            }
            catch (System.Exception)
            {
                failed = true;
                return 0f;
            }
        }
    }
}
