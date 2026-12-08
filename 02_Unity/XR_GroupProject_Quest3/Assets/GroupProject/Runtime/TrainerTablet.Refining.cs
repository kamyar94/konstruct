using UnityEngine;

namespace XRE.GroupProject
{
    // The Refining screen's stage marks, drawn alike on the main menu's screen and its Refine tab
    public sealed partial class TrainerTablet
    {
        // A stage's mark
        public static void DrawStageMark(UiShapes g, float size, RefineService.StageMark m)
        {
            g.Clear();
            g.Feather = 0.6f;
            var c = new Vector2(size / 2f, size / 2f);
            float r = size / 2f - 1f;
            switch (m)
            {
                case RefineService.StageMark.Done:
                    g.Disc(c, r, UiKit.SafeFill);
                    g.Line(c + new Vector2(-r * 0.42f, 0.02f * size), c + new Vector2(-r * 0.1f, r * 0.32f), size * 0.1f, UiKit.Safe);
                    g.Line(c + new Vector2(-r * 0.1f, r * 0.32f), c + new Vector2(r * 0.45f, -r * 0.3f), size * 0.1f, UiKit.Safe);
                    break;
                case RefineService.StageMark.Now:
                    g.Ring(c, r - size * 0.05f, size * 0.09f, UiKit.Accent);
                    g.Disc(c, r * 0.4f, UiKit.Accent);
                    break;
                default:
                    g.Ring(c, r - size * 0.05f, size * 0.08f, UiKit.LineStrong);
                    break;
            }
            g.Commit();
        }
    }
}
