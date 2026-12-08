using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // Tests Inter Medium, SemiBold and Bold for the design's 500, 600 and 700 text
    public class FontWeightTests
    {
        static UiFontWeights Weights()
        {
            var weights = Resources.Load<UiFontWeights>("UI/Inter Weights");
            Assert.IsNotNull(weights, "Resources/UI/Inter Weights");
            Assert.IsNotNull(weights.Medium, "Inter Medium SDF");
            Assert.IsNotNull(weights.SemiBold, "Inter SemiBold SDF");
            Assert.IsNotNull(weights.Bold, "Inter Bold SDF");
            return weights;
        }

        [Test]
        public void EachWeightDrawsFromIntersOwnFont()
        {
            var weights = Weights();
            var font = UiKit.Font;
            Assert.IsNotNull(font);
            Assert.IsTrue(UiKit.HasInterWeights);
            Assert.AreSame(weights.Medium, font.fontWeightTable[(int)FontWeight.Medium / 100].regularTypeface);
            Assert.AreSame(weights.SemiBold, font.fontWeightTable[(int)FontWeight.SemiBold / 100].regularTypeface);
            Assert.AreSame(weights.Bold, font.fontWeightTable[(int)FontWeight.Bold / 100].regularTypeface);

            var go = new GameObject("Canvas", typeof(Canvas));
            try
            {
                TMP_Text Draw(string name, FontStyles style, FontWeight weight)
                {
                    var t = UiKit.Label(go.transform, name, "Lift Trainer", Vector2.zero, new Vector2(400f, 40f), 15f);
                    t.fontStyle = style;
                    t.fontWeight = weight;
                    t.ForceMeshUpdate();
                    return t;
                }
                var regular = Draw("Regular", FontStyles.Normal, FontWeight.Regular);
                var medium = Draw("Medium", FontStyles.Normal, FontWeight.Medium);
                var semi = Draw("SemiBold", FontStyles.Normal, FontWeight.SemiBold);
                var bold = Draw("Bold", FontStyles.Bold, FontWeight.Regular);
                var boldOverSemi = Draw("Bold Over SemiBold", FontStyles.Bold, FontWeight.SemiBold);
                Assert.AreSame(font, regular.textInfo.characterInfo[0].fontAsset);
                Assert.IsFalse(regular.textInfo.characterInfo[0].isUsingAlternateTypeface);
                Assert.AreSame(weights.Medium, medium.textInfo.characterInfo[0].fontAsset, "Medium is Inter Medium");
                Assert.AreSame(weights.SemiBold, semi.textInfo.characterInfo[0].fontAsset, "SemiBold is Inter SemiBold");
                Assert.AreSame(weights.Bold, bold.textInfo.characterInfo[0].fontAsset, "bold is Inter Bold, not the bold style");
                Assert.IsTrue(bold.textInfo.characterInfo[0].isUsingAlternateTypeface);
                Assert.AreSame(weights.Bold, boldOverSemi.textInfo.characterInfo[0].fontAsset, "a bold style on SemiBold text draws Bold");
                // Each weight sets the same words a little wider than the one under it
                float Width(TMP_Text t) => t.GetPreferredValues("Lift Trainer").x;
                Assert.Less(Width(regular), Width(medium));
                Assert.Less(Width(medium), Width(semi));
                Assert.Less(Width(semi), Width(bold));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TextNotSetToAWeightTakesTheBoardsWeight()
        {
            var weights = Weights();
            var go = new GameObject("Root", typeof(Canvas));
            try
            {
                var caption = UiKit.OneLine(go.transform, "Caption", "Last checked", Vector2.zero, new Vector2(200f, 16f), 12f, UiKit.Muted);
                var body = UiKit.OneLine(go.transform, "Body", "Kinect streaming.", Vector2.zero, new Vector2(200f, 18f), 13f, UiKit.Text);
                var chip = UiKit.OneLine(go.transform, "Chip", "Ready", Vector2.zero, new Vector2(60f, 16f), 11f, UiKit.Text, true);
                var name = UiKit.OneLine(go.transform, "Name", "Handle ends apart", Vector2.zero, new Vector2(200f, 18f), 14f, UiKit.Text);
                UiKit.SemiBold(name);
                var keep = UiKit.Rect(go.transform, "Kept", Vector2.zero, new Vector2(10f, 10f));
                var kept = UiKit.OneLine(keep, "Small", "page", Vector2.zero, new Vector2(60f, 16f), 12f, UiKit.Muted);
                var sentence = UiKit.OneLine(go.transform, "Sentence", "Flat, trackpad up", Vector2.zero, new Vector2(200f, 16f), 12f, UiKit.Muted);
                UiKit.Medium(sentence);
                UiKit.DesignWeights(go.transform, keep);
                Assert.AreEqual(FontWeight.SemiBold, caption.fontWeight, "a 12 caption is SemiBold");
                Assert.AreEqual(FontWeight.Medium, body.fontWeight, "a larger text is Medium, as the boards' sentences");
                Assert.AreEqual(FontWeight.Regular, chip.fontWeight, "bold text is left to its bold style");
                Assert.AreEqual(FontStyles.Bold, chip.fontStyle & FontStyles.Bold);
                Assert.AreEqual(FontWeight.SemiBold, name.fontWeight, "a text set to a weight keeps it");
                Assert.AreEqual(FontWeight.Regular, kept.fontWeight, "text under the skipped part keeps its weight");
                Assert.AreEqual(FontWeight.Medium, sentence.fontWeight, "a 12 sentence marked 500 stays Medium");
                body.ForceMeshUpdate();
                Assert.AreSame(weights.Medium, body.textInfo.characterInfo[0].fontAsset, "and is drawn in Inter Medium");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
