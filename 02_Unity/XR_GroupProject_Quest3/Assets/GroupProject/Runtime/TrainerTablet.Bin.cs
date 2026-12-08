using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The recycle bin's page, from Home's Recycle bin
    public sealed partial class TrainerTablet
    {
        const float BinPitch = 100f, BinRowHeight = 88f, BinRestoreWidth = 184f;

        sealed class BinRow
        {
            public RectTransform Root;
            public UiShapes Glyph;
            public string GlyphKind;
            public TMP_Text Name, Meta;
            public Button Restore;
        }

        readonly List<BinRow> binRows = new List<BinRow>();
        List<RecycleBin.Item> binItems = new List<RecycleBin.Item>();
        RectTransform binContent;
        ScrollRect binScroll;
        TMP_Text binLine, binEmpty;

        public IReadOnlyList<RecycleBin.Item> BinShown => binItems;

        void BuildRecycleBin()
        {
            var rt = NewPage(Page.RecycleBin, "Recycle bin", "Back", () => Show(Page.Home), out _);
            binScroll = ScrollList(rt, "Removed", new Vector2(48f, 124f), new Vector2(904f, 596f), out binContent);
            binLine = UiKit.OneLine(binContent, "Line", BinText.UnderRows, Vector2.zero, new Vector2(904f, 32f), UiKit.SizeCaption, UiKit.Muted);
            binEmpty = UiKit.Paragraph(rt, "Empty", BinText.Empty, new Vector2(48f, 280f), new Vector2(904f, 80f), 28f, UiKit.Muted, TextAlignmentOptions.Center);
            binEmpty.gameObject.SetActive(false);
        }

        BinRow BinRowAt(int i)
        {
            while (binRows.Count <= i)
            {
                int index = binRows.Count;
                var card = UiKit.Card(binContent, "Removed " + index, new Vector2(0f, index * BinPitch), new Vector2(904f, BinRowHeight), UiKit.Surface2, UiKit.RadiusButton);
                var r = new BinRow { Root = card.rectTransform };
                var tile = UiKit.Block(card.transform, "Kind", new Vector2(20f, (BinRowHeight - 48f) / 2f), new Vector2(48f, 48f), UiKit.Inset, 12f);
                r.Glyph = UiKit.Shapes(tile.transform, "Glyph", new Vector2(10f, 10f), new Vector2(RowMenu.GlyphSize, RowMenu.GlyphSize));
                r.Glyph.color = UiKit.Muted;
                float textW = 904f - 16f - BinRestoreWidth - 16f - 88f;
                r.Name = UiKit.OneLine(card.transform, "Name", "", new Vector2(88f, 8f), new Vector2(textW, 40f), 28f, UiKit.Text, true);
                r.Meta = UiKit.OneLine(card.transform, "Meta", "", new Vector2(88f, 48f), new Vector2(textW, 32f), UiKit.SizeCaption, UiKit.Muted);
                r.Restore = UiKit.Button(card.transform, "Restore", "Restore", new Vector2(904f - 16f - BinRestoreWidth, (BinRowHeight - 64f) / 2f),
                    new Vector2(BinRestoreWidth, 64f), UiVariant.Secondary, () => RestoreFromBin(index), 26f);
                RowMenu.WithGlyph(r.Restore, RowGlyphs.Restore, 64f);
                binRows.Add(r);
            }
            return binRows[i];
        }

        void FillBin()
        {
            binItems = RecycleBin.Items();
            var now = DateTime.Now;
            int count = binItems.Count;
            for (int i = 0; i < Mathf.Max(count, binRows.Count); i++)
            {
                if (i >= count)
                {
                    binRows[i].Root.gameObject.SetActive(false);
                    continue;
                }
                var item = binItems[i];
                var r = BinRowAt(i);
                r.Root.gameObject.SetActive(true);
                UiKit.Place(r.Root, new Vector2(0f, i * BinPitch), new Vector2(904f, BinRowHeight));
                r.Name.text = item.name;
                r.Meta.text = BinText.Meta(item, now);
                if (r.GlyphKind != item.kind)
                {
                    r.GlyphKind = item.kind;
                    RowGlyphs.OfKind(r.Glyph, item.kind);
                }
            }
            float rows = count > 0 ? count * BinPitch - (BinPitch - BinRowHeight) : 0f;
            UiKit.Place(binLine.rectTransform, new Vector2(0f, rows + 20f), new Vector2(904f, 32f));
            binLine.gameObject.SetActive(count > 0);
            binContent.sizeDelta = new Vector2(904f, count > 0 ? rows + 20f + 32f : 0f);
            binContent.anchoredPosition = Vector2.zero;
            binEmpty.gameObject.SetActive(count == 0);
        }

        void RestoreFromBin(int index)
        {
            if (index < 0 || index >= binItems.Count) return;
            var item = binItems[index];
            string why = RecycleBin.Restore(item);
            if (why != null) Notice(why);
            else if (item.kind == RecycleBin.Training) flow.RefreshLibrary(null);
            FillBin();
        }
    }

    // The recycle bin's words
    public static class BinText
    {
        public const string UnderRows = "Removed items stay here until you restore them.", Empty = "The recycle bin is empty.";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string Question(string name) => $"Remove {name}?";

        public static string TraineeLine(string name, int sessions) =>
            (sessions > 0 ? $"{name} and {UiCopy.Plural(sessions, "session")} go" : $"{name} goes") + " to the recycle bin on Home. You can restore them there.";

        // "box2 and its 1 step go to the recycle bin on Home
        public static string TrainingLine(string name, int steps) =>
            (steps > 0 ? $"{name} and its {UiCopy.Plural(steps, "step")} go" : $"{name} goes") + " to the recycle bin on Home. You can restore " +
            (steps > 0 ? "them" : "it") + " there.";

        public static string RecordLine(string name) => $"{name} goes to the recycle bin on Home. You can restore it there.";

        // A row's line
        public static string Meta(RecycleBin.Item item, DateTime now)
        {
            if (item == null) return "";
            var parts = new List<string>();
            if (item.kind == RecycleBin.Trainee)
            {
                parts.Add("Trainee");
                if (item.count > 0) parts.Add(UiCopy.Plural(item.count, "session"));
            }
            else if (item.kind == RecycleBin.Training)
            {
                parts.Add("Training");
                parts.Add(UiCopy.Plural(item.count, "step"));
            }
            else
            {
                parts.Add("Record");
                if (!string.IsNullOrWhiteSpace(item.trainee)) parts.Add(item.trainee.Trim());
            }
            parts.Add(Removed(item.RemovedAt, now));
            return string.Join(" · ", parts);
        }

        public static string Removed(DateTime at, DateTime now)
        {
            if (at == DateTime.MinValue) return "removed";
            if (at.Date == now.Date) return "removed today " + at.ToString("HH:mm", Inv);
            return "removed " + at.ToString(at.Year == now.Year ? "d MMM" : "d MMM yyyy", Inv);
        }
    }
}
