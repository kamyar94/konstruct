using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

namespace XRE.GroupProject
{
    // Keeps a number on one line with its unit
    public sealed class NoBreakUnits : ITextPreprocessor
    {
        public static readonly NoBreakUnits Instance = new NoBreakUnits();

        static readonly Regex NumberUnit = new Regex(
            @"(\d) (km|m|cm|mm|ms|s|min|h|kg|g|Hz|fps|seconds?|minutes?|hours?|frames?|points?|degrees?|°)(?![\p{L}\d])",
            RegexOptions.CultureInvariant);

        public static string Apply(string text) =>
            string.IsNullOrEmpty(text) || text.IndexOf(' ') < 0 ? text : NumberUnit.Replace(text, "$1 $2");

        public string PreprocessText(string text) => Apply(text);

        // Every label under root keeps its numbers with their units
        public static void Use(Transform root)
        {
            if (root == null) return;
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
                if (t.textPreprocessor == null) t.textPreprocessor = Instance;
        }
    }
}
