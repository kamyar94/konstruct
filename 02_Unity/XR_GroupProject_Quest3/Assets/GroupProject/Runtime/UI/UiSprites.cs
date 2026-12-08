using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The two sprites every panel is drawn with, made in code so they are crisp at any size
    public static class UiSprites
    {
        // Corner radius of the rounded sprite in pixels
        public const int RadiusPx = 48;
        const int RoundedSize = RadiusPx * 2 + 4, CircleSize = 128;

        static Sprite rounded, circle;

        public static Sprite Rounded
        {
            get
            {
                if (rounded == null) rounded = Make("Rounded", RoundedSize, RadiusPx, new Vector4(RadiusPx, RadiusPx, RadiusPx, RadiusPx));
                return rounded;
            }
        }

        public static Sprite Circle
        {
            get
            {
                if (circle == null) circle = Make("Circle", CircleSize, CircleSize / 2f, Vector4.zero);
                return circle;
            }
        }

        public static float Coverage(float x, float y, float size, float radius)
        {
            float half = size / 2f;
            float qx = Mathf.Abs(x - half) - (half - radius), qy = Mathf.Abs(y - half) - (half - radius);
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
            return Mathf.Clamp01(0.5f - outside);
        }

        // The multiplier that draws the rounded sprite's corners at the given radius in canvas units
        public static float MultiplierFor(float radius) => RadiusPx / Mathf.Max(0.5f, radius);

        // Gives an image the rounded sprite at a corner radius in canvas units
        public static void Round(Image img, float radius)
        {
            img.sprite = Rounded;
            img.type = Image.Type.Sliced;
            img.fillCenter = true;
            img.pixelsPerUnitMultiplier = MultiplierFor(radius);
        }

        static Sprite Make(string name, int size, float radius, Vector4 border)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "UI " + name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave,
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float a = Coverage(x + 0.5f, y + 0.5f, size, radius);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            sprite.name = "UI " + name;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }
    }
}
