using System.Collections.Generic;
using UnityEngine;
using XRE.GroupProject.Anatomy;

namespace XRE.GroupProject
{
    // The heads-up display's line at the top as a rule, so it can be tested without a scene
    public static class HudCaptions
    {
        public const float Size = 14f, Width = 272f, MinSize = 11f;
        // Where a caption of two halves is split
        public const string Joiner = " and ";

        const float FontUnits = 2816f;
        static readonly short[] Advances =
        {
            653, 914, 1105, 1829, 1844, 2420, 1898, 588, 1152, 1152, 1590, 1914, 853, 1320, 838, 1098,
            1938, 1378, 1774, 1857, 1909, 1815, 1859, 1675, 1861, 1859, 838, 848, 1914, 1914, 1914, 1584,
            2902, 2106, 1861, 2118, 2048, 1725, 1647, 2142, 2101, 790, 1605, 1942, 1598, 2576, 2070, 2202,
            1824, 2204, 1848, 1844, 1882, 2054, 2106, 2917, 2012, 2040, 1878, 1152, 1200, 1152, 1373, 1342,
            1400, 1634, 1789, 1654, 1789, 1683, 1086, 1783, 1758, 766, 766, 1638, 766, 2568, 1751, 1728,
            1781, 1781, 1151, 1582, 1094, 1751, 1650, 2394, 1616, 1650, 1610, 1152, 1052, 1152, 1914,
        };
        // The degree sign, the middle dot and the en dash
        const short Degree = 1294, MiddleDot = 838, Dash = 1408, Widest = 2917;

        // The width of a line of plain text in Inter Bold at a size, in the same units as the size
        public static float BoldWidth(string text, float size)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            float units = 0f;
            foreach (char c in text)
            {
                if (c >= ' ' && c <= '~') units += Advances[c - ' '];
                else if (c == '°') units += Degree;
                else if (c == '·') units += MiddleDot;
                else if (c == '–') units += Dash;
                else units += Widest;
            }
            return units / FontUnits * size;
        }

        // The first half of a caption of two halves
        public static string FirstHalf(string caption)
        {
            if (string.IsNullOrEmpty(caption)) return "";
            int i = caption.IndexOf(Joiner, System.StringComparison.Ordinal);
            return i > 0 ? caption.Substring(0, i) : caption;
        }

        // Whether a caption has two halves, joined by " and "
        public static bool TwoHalves(string caption) =>
            !string.IsNullOrEmpty(caption) && caption.IndexOf(Joiner, System.StringComparison.Ordinal) > 0;

        // A caption of two halves on two lines, broken after its "and"
        public static string TwoLines(string caption)
        {
            if (!TwoHalves(caption)) return caption ?? "";
            int i = caption.IndexOf(Joiner, System.StringComparison.Ordinal);
            int cut = i + Joiner.Length - 1;
            return caption.Substring(0, cut) + "\n" + caption.Substring(cut + 1);
        }

        // How many lines a caption as drawn takes
        public static int LineCount(string shown) => string.IsNullOrEmpty(shown) ? 0 : shown.IndexOf('\n') >= 0 ? 2 : 1;

        // The width of the widest line of a caption as drawn, in Inter Bold at a size
        public static float WidestLine(string shown, float size)
        {
            if (string.IsNullOrEmpty(shown)) return 0f;
            float widest = 0f;
            foreach (var line in shown.Split('\n')) widest = Mathf.Max(widest, BoldWidth(line, size));
            return widest;
        }

        // The caption as drawn in room units of width and its size
        public static string Fit(string caption, float room, out float size)
        {
            size = Size;
            if (string.IsNullOrEmpty(caption)) return "";
            room = Mathf.Min(room, Width);
            if (BoldWidth(caption, Size) <= room) return caption;
            if (TwoHalves(caption))
            {
                if (room <= 0f) return "";
                string lines = TwoLines(caption);
                for (float s = Size; s >= MinSize - 1e-3f; s -= 1f)
                    if (WidestLine(lines, s) <= room)
                    {
                        size = s;
                        return lines;
                    }
                size = room / WidestLine(lines, 1f);
                return lines;
            }
            for (float s = Size - 1f; s >= MinSize - 1e-3f; s -= 1f)
                if (BoldWidth(caption, s) <= room)
                {
                    size = s;
                    return caption;
                }
            return "";
        }
    }

    // The heads-up display's joint rows in its "Posture" view as rules, so they can be tested without a scene
    public static class HudRows
    {
        public const int Corner = 3, Docked = 5;
        public const float SlideSeconds = 0.2f, SortSeconds = 0.5f, Fill = 0.9f;
        // The words of a row in the corner
        public const float NameSize = 14f, GuideSize = 12f, ValueSize = 24f;

        // How many rows show
        public static int Count(float docked) => docked >= 1f ? Docked : Corner;

        // The words' scale for a number of rows
        public static float TextScale(int rows) => rows > 0 ? (float)Corner / rows : 1f;

        // What the list is, over it
        public static string Caption(int rows) => $"Top {rows} of {Joints.Count} joints";

        public static bool MaySort(double sortedAt, double now) => now - sortedAt >= SortSeconds - 1e-6;

        public static float Progress(double from, double now)
        {
            float t = Mathf.Clamp01((float)((now - from) / SlideSeconds));
            return t * t * (3f - 2f * t);
        }

        // Each joint's place in the list
        public static void Slots(IReadOnlyList<JointId> order, int rows, int[] slots)
        {
            for (int i = 0; i < slots.Length; i++) slots[i] = -1;
            if (order == null) return;
            int next = 0;
            for (int k = 0; k < order.Count && next < rows; k++)
            {
                int j = (int)order[k];
                if (j < 0 || j >= slots.Length || slots[j] >= 0) continue;
                slots[j] = next++;
            }
        }

        public static float Clearance(float distance, float fill = Fill)
        {
            if (fill >= 1f) return Mathf.Abs(distance) >= 1f ? 1f : 0f;
            return Mathf.Clamp01((Mathf.Abs(distance) - fill) / (1f - fill));
        }

        // How much each row shows
        public static void Visible(float[] y, int[] rank, float[] fade, float[] alpha, float fill = Fill)
        {
            for (int j = 0; j < y.Length; j++)
            {
                if (rank[j] < 0)
                {
                    alpha[j] = 0f;
                    continue;
                }
                float a = Mathf.Clamp01(fade[j]);
                for (int q = 0; q < y.Length && a > 0f; q++)
                    if (q != j && rank[q] >= 0 && rank[q] < rank[j]) a = Mathf.Min(a, Clearance(y[j] - y[q], fill));
                alpha[j] = a;
            }
        }
    }

    // The joint rows' movement, in plain numbers so it runs without a scene
    public sealed class HudRowMotion
    {
        readonly int[] slot, want, rank, leftFrom;
        readonly float[] from, to, y, fadeFrom, fadeTo, fade, alpha;
        readonly float fill, below;
        double sortedAt = double.NegativeInfinity;
        int rows;
        bool started;

        public HudRowMotion(int joints, float fill = HudRows.Fill, float below = -1f)
        {
            this.fill = Mathf.Clamp(fill, 0.01f, 1f);
            this.below = below;
            slot = new int[joints];
            want = new int[joints];
            rank = new int[joints];
            leftFrom = new int[joints];
            from = new float[joints];
            to = new float[joints];
            y = new float[joints];
            fadeFrom = new float[joints];
            fadeTo = new float[joints];
            fade = new float[joints];
            alpha = new float[joints];
            Reset();
        }

        public int JointCount => slot.Length;
        public int Rows => rows;
        public float Fill => fill;
        public int Sorts { get; private set; }
        public double SortedAt => sortedAt;
        public int Slot(int joint) => slot[joint];
        public float Y(int joint) => y[joint];
        public float Alpha(int joint) => alpha[joint];

        public void Reset()
        {
            started = false;
            rows = 0;
            Sorts = 0;
            sortedAt = double.NegativeInfinity;
            for (int j = 0; j < slot.Length; j++)
            {
                slot[j] = want[j] = rank[j] = leftFrom[j] = -1;
                from[j] = to[j] = y[j] = 0f;
                fadeFrom[j] = fadeTo[j] = fade[j] = alpha[j] = 0f;
            }
        }

        public void Step(IReadOnlyList<JointId> order, int count, double now)
        {
            HudRows.Slots(order, count, want);
            if (!started || count != rows)
            {
                started = true;
                rows = count;
                sortedAt = now;
                for (int j = 0; j < slot.Length; j++)
                {
                    slot[j] = want[j];
                    leftFrom[j] = -1;
                    from[j] = to[j] = y[j] = want[j] >= 0 ? want[j] : Waiting(want[j]);
                    fadeFrom[j] = fadeTo[j] = fade[j] = want[j] >= 0 ? 1f : 0f;
                }
            }
            else if (!SameAsShown() && HudRows.MaySort(sortedAt, now))
            {
                Sorts++;
                sortedAt = now;
                for (int j = 0; j < slot.Length; j++)
                {
                    bool was = slot[j] >= 0, will = want[j] >= 0;
                    if (will)
                    {
                        from[j] = was || fade[j] > 0f ? y[j] : Waiting(want[j]);
                        to[j] = want[j];
                    }
                    else
                    {
                        from[j] = y[j];
                        to[j] = was && below >= 0f ? Waiting(-1) : y[j];
                    }
                    if (was && !will) leftFrom[j] = slot[j];
                    else if (will) leftFrom[j] = -1;
                    fadeFrom[j] = fade[j];
                    fadeTo[j] = will ? 1f : 0f;
                    slot[j] = want[j];
                }
            }
            float k = HudRows.Progress(sortedAt, now);
            for (int j = 0; j < slot.Length; j++)
            {
                y[j] = Mathf.LerpUnclamped(from[j], to[j], k);
                fade[j] = Mathf.Lerp(fadeFrom[j], fadeTo[j], k);
                rank[j] = slot[j] >= 0 ? slot[j] : fade[j] > 0f && leftFrom[j] >= 0 ? rows + leftFrom[j] : -1;
            }
            HudRows.Visible(y, rank, fade, alpha, fill);
        }

        // Where a row not in its place waits
        float Waiting(int place) => below >= 0f ? rows + below : Mathf.Max(0, place);

        bool SameAsShown()
        {
            for (int j = 0; j < slot.Length; j++) if (slot[j] != want[j]) return false;
            return true;
        }
    }
}
