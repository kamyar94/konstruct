using System;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // "Read aloud" as a speaker
    public sealed class SpeakerButton : MonoBehaviour
    {
        public const float Size = 64f, Radius = 16f, GlyphSize = 34f;
        public const string Word = "Read aloud";

        static SpeakerButton reading;

        public Button Button { get; private set; }
        Func<string> text;
        UiShapes glyph;
        bool shownReading;
        bool drawn;

        public bool Reading => reading == this && Narrator.Speaking;

        public static SpeakerButton Build(Transform parent, string name, Vector2 topLeft, Func<string> text)
        {
            var b = UiKit.Button(parent, name, "", topLeft, new Vector2(Size, Size), UiVariant.Secondary, null, 0f, Radius);
            var s = b.gameObject.AddComponent<SpeakerButton>();
            s.Button = b;
            s.text = text;
            s.glyph = UiKit.Shapes(b.transform, "Speaker", new Vector2((Size - GlyphSize) / 2f, (Size - GlyphSize) / 2f), new Vector2(GlyphSize, GlyphSize));
            b.onClick.AddListener(s.Pressed);
            VoiceWords.Add(b, () => Word);
            s.Draw(false);
            return s;
        }

        void Pressed()
        {
            reading = this;
            Narrator.Toggle(text != null ? text() ?? "" : "");
        }

        void Update()
        {
            bool now = Reading;
            if (drawn && now == shownReading) return;
            Draw(now);
        }

        void Draw(bool isReading)
        {
            drawn = true;
            shownReading = isReading;
            UiKit.SetVariant(Button, isReading ? UiVariant.Chosen : UiVariant.Secondary);
            DrawSpeaker(glyph, GlyphSize, isReading ? UiKit.AccentHover : UiKit.Text);
        }

        // A speaker in a size-by-size box
        public static void DrawSpeaker(UiShapes g, float size, Color colour)
        {
            float m = size;
            g.Clear();
            g.Line(new Vector2(m * 0.08f, m * 0.5f), new Vector2(m * 0.24f, m * 0.5f), m * 0.30f, colour, false);
            g.Line(new Vector2(m * 0.22f, m * 0.36f), new Vector2(m * 0.48f, m * 0.14f), m * 0.08f, colour, true);
            g.Line(new Vector2(m * 0.22f, m * 0.64f), new Vector2(m * 0.48f, m * 0.86f), m * 0.08f, colour, true);
            g.Line(new Vector2(m * 0.48f, m * 0.14f), new Vector2(m * 0.48f, m * 0.86f), m * 0.08f, colour, true);
            g.Line(new Vector2(m * 0.22f, m * 0.36f), new Vector2(m * 0.22f, m * 0.64f), m * 0.08f, colour, true);
            g.Arc(new Vector2(m * 0.52f, m * 0.5f), m * 0.18f, -50f, 50f, m * 0.07f, colour);
            g.Arc(new Vector2(m * 0.52f, m * 0.5f), m * 0.34f, -50f, 50f, m * 0.07f, colour);
            g.Commit();
        }

        void OnDestroy()
        {
            if (reading == this) reading = null;
        }
    }
}
