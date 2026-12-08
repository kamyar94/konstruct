using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    public sealed class MenuScaler : CanvasScaler
    {
        // The scale that fits a reference window into a screen of this size, whole
        public static float FitScale(Vector2 screen, Vector2 reference) => Mathf.Min(screen.x / reference.x, screen.y / reference.y);

        // The size the canvas draws into
        Vector2 DrawSize()
        {
            var c = GetComponent<Canvas>();
            if (c == null) return new Vector2(Screen.width, Screen.height);
            var cam = c.renderMode == RenderMode.ScreenSpaceCamera ? c.worldCamera : null;
            if (cam != null) return cam.targetTexture != null ? new Vector2(cam.targetTexture.width, cam.targetTexture.height) : cam.pixelRect.size;
            return c.renderingDisplaySize;
        }

        protected override void HandleScaleWithScreenSize()
        {
            var size = DrawSize();
            if (size.x < 1f || size.y < 1f) return;
            SetScaleFactor(FitScale(size, referenceResolution));
            SetReferencePixelsPerUnit(referencePixelsPerUnit);
        }

        public void FitNow() => Handle();
    }
}
