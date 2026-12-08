using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace XRE.GroupProject
{
    // One instruction per spoken sentence
    public static class SpeechLines
    {
        // The pauses, seconds
        public const float SentencePauseSeconds = 0.6f, TitlePauseSeconds = 0.8f, LinePauseSeconds = 0.8f;

        static readonly HashSet<string> Verbs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "stand", "bend", "keep", "grip", "grab", "rise", "lift", "hold", "look", "put", "place", "turn", "step", "move", "lower",
            "straighten", "bring", "set", "walk", "carry", "face", "squat", "press", "say", "push", "pull", "reach", "tuck", "brace",
            "breathe", "stop", "start", "try", "go", "come", "let", "use", "slide", "rest", "wait", "return", "pick", "stay",
            "check", "take", "spread", "point", "pinch", "raise", "drop", "release", "lean", "squeeze",
        };

        static readonly Regex SentenceEnd = new Regex(@"(?<=[.!?])\s+");
        static readonly Regex Joint = new Regex(@"\s*(?:,\s*and|,|;|\s+and)\s+(?=([A-Za-z]+))");

        // The sentences to say, in order, exactly as written
        public static List<string> Split(string text)
        {
            var pieces = new List<string>();
            string plain = Regex.Replace(text ?? "", @"\s+", " ").Trim();
            foreach (var sentence in SentenceEnd.Split(plain))
            {
                string s = sentence.Trim();
                if (s.Length == 0) continue;
                pieces.Add(s);
            }
            return pieces;
        }

        // A sentence cut where it chains instructions
        static List<string> Chained(string text)
        {
            var pieces = new List<string>();
            string plain = Regex.Replace(text ?? "", @"\s+", " ").Trim();
            if (plain.Length == 0) return pieces;
            foreach (var sentence in SentenceEnd.Split(plain))
            {
                string s = sentence.Trim();
                if (s.Length == 0) continue;
                char end = ".!?".IndexOf(s[s.Length - 1]) >= 0 ? s[s.Length - 1] : '.';
                string body = ".!?".IndexOf(s[s.Length - 1]) >= 0 ? s.Substring(0, s.Length - 1) : s;
                int from = 0;
                var parts = new List<string>();
                foreach (Match m in Joint.Matches(body))
                {
                    if (!Verbs.Contains(m.Groups[1].Value)) continue;
                    string before = body.Substring(from, m.Index - from);
                    if (!StartsWithVerb(before) && parts.Count == 0 && !StartsWithVerb(body.Substring(0, m.Index))) continue;
                    parts.Add(before);
                    from = m.Index + m.Length;
                }
                parts.Add(body.Substring(from));
                for (int i = 0; i < parts.Count; i++)
                {
                    string p = parts[i].Trim();
                    if (p.Length == 0) continue;
                    p = char.ToUpperInvariant(p[0]) + p.Substring(1);
                    pieces.Add(p + (i == parts.Count - 1 ? end : '.'));
                }
            }
            return pieces;
        }

        // How many instructions a sentence chains
        public static int Instructions(string sentence) => Math.Max(1, Chained(sentence).Count);

        static bool StartsWithVerb(string s)
        {
            var m = Regex.Match(s ?? "", @"^\s*([A-Za-z]+)");
            return m.Success && Verbs.Contains(m.Groups[1].Value);
        }
    }
}
