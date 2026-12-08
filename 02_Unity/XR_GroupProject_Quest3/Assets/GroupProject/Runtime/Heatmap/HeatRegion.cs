using UnityEngine;

namespace XRE.GroupProject
{
    // The regions of the avatar heat map
    public enum HeatRegion
    {
        Rest = 0, NeckFront = 1, Abdominals = 2, LowerBack = 3,
        TrapeziusLeft = 4, TrapeziusRight = 5,
        DeltoidLeft = 6, DeltoidRight = 7,
        ChestLeft = 8, ChestRight = 9,
        BicepsLeft = 10, BicepsRight = 11,
        TricepsLeft = 12, TricepsRight = 13,
        ForearmLeft = 14, ForearmRight = 15,
        UpperBackLeft = 16, UpperBackRight = 17,
        GlutealLeft = 18, GlutealRight = 19,
        HamstringLeft = 20, HamstringRight = 21,
        QuadricepsLeft = 22, QuadricepsRight = 23,
        AdductorLeft = 24, AdductorRight = 25,
        CalfLeft = 26, CalfRight = 27,
        ShinLeft = 28, ShinRight = 29,
    }

    public static class HeatRegions
    {
        public const int Count = 30;
        public const int Slots = 32, Vectors = 8;
        public const int FirstPaired = (int)HeatRegion.TrapeziusLeft;

        // The same region on the other side of the body
        public static int Mirror(int region) => region >= FirstPaired && region < Count ? region ^ 1 : region;
        public static HeatRegion Mirror(HeatRegion region) => (HeatRegion)Mirror((int)region);

        // The left region of a pair moved to the given side
        public static HeatRegion Side(HeatRegion left, int side) => (HeatRegion)((int)left + (side == 0 ? 0 : 1));
        public static bool IsRight(HeatRegion region) => (int)region >= FirstPaired && ((int)region & 1) == 1;
    }

    // The risk heat scale shared with the anatomy figures, the angle dials and the status chips
    public static class HeatPalette
    {
        public static readonly Color Resting = Hex(0x3B4A63), Safe = Hex(0x3FCF8E), Caution = Hex(0xF5B942), High = Hex(0xFF6B6B),
            Reference = Hex(0xDFF4FF);

        // Ramp positions of the bands
        public const float SafeStop = 1f / 3f, CautionStop = 2f / 3f, HighStop = 1f, RampHold = 0.06f, SafeFrom = SafeStop - RampHold;

        public static float Stop(Band band) =>
            band == Band.Good ? SafeStop : band == Band.Warn ? CautionStop : band == Band.Bad ? HighStop : 0f;

        public static Color Of(Band band) =>
            band == Band.Good ? Safe : band == Band.Warn ? Caution : band == Band.Bad ? High : Resting;

        // The avatar ramp, as the heat shader draws it
        public static Color Ramp(float heat)
        {
            float h = Mathf.Clamp01(heat), span = SafeStop - 2f * RampHold;
            Color c = Color.Lerp(Resting, Safe, Mathf.Clamp01(h / SafeFrom));
            c = Color.Lerp(c, Caution, Mathf.Clamp01((h - SafeStop - RampHold) / span));
            return Color.Lerp(c, High, Mathf.Clamp01((h - CautionStop - RampHold) / span));
        }

        static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);
    }
}
