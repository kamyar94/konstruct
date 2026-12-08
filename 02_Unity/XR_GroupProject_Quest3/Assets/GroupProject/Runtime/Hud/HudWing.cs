using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The heads-up display docked beside the floating tablet
    [DisallowMultipleComponent]
    public sealed class HudWing : MonoBehaviour
    {
        public const float Gap = 16f, FrameWidth = 12f, Height = 412f, AvatarWidth = 356f, PostureWidth = 612f;
        public const float ContentX = 24f, ContentY = 24f, ContentHeight = 340f, PlateDepth = 0.012f, PlateRadius = 0.032f;
        public const float SideSeconds = 0.3f, WidthSeconds = 0.2f;
        public const float TabletWidth = 1000f;

        public static HudWing Instance { get; private set; }

        RectTransform tablet, root, face, content;
        CanvasGroup group;
        Transform plate;
        MeshFilter plateMesh;
        float plateWidth = -1f;
        float width = AvatarWidth, widthTarget = AvatarWidth, x, xTarget;
        bool placed;

        public bool Shown { get; private set; }
        public int Side { get; private set; } = 1;
        public float Alpha => group != null ? group.alpha : 0f;
        public float WidthMetres => width * Scale;
        float Scale => tablet != null ? tablet.lossyScale.x : 0.001f;

        public static float WidthOf(HudView view) => view == HudView.Posture ? PostureWidth : AvatarWidth;
        public static Vector2 ContentSize(HudView view) => new Vector2(WidthOf(view) - 2f * FrameWidth - 2f * ContentX, ContentHeight);

        // The wing's face's left edge for a side and width
        public static float FaceX(int side, float width) =>
            side > 0 ? TabletWidth + FrameWidth + Gap + FrameWidth : -FrameWidth - Gap - FrameWidth - (width - 2f * FrameWidth);

        public static HudWing Build(RectTransform tabletArea)
        {
            var go = new GameObject("HUD Wing", typeof(RectTransform));
            var w = go.AddComponent<HudWing>();
            w.tablet = tabletArea;
            w.root = (RectTransform)go.transform;
            w.root.SetParent(tabletArea, false);
            w.root.anchorMin = w.root.anchorMax = w.root.pivot = new Vector2(0f, 1f);
            w.group = go.AddComponent<CanvasGroup>();
            w.group.alpha = 0f;
            w.group.interactable = false;
            w.group.blocksRaycasts = false;
            w.face = UiKit.Rect(w.root, "Wing Face", Vector2.zero, new Vector2(AvatarWidth - 2f * FrameWidth, Height - 2f * FrameWidth));
            UiKit.Frame(w.face, FrameWidth, UiKit.RadiusPanel - FrameWidth, UiKit.Surface);
            w.content = UiKit.Block(w.face, "Content", new Vector2(ContentX, ContentY), ContentSize(HudView.Avatar), UiKit.Inset, 16f).rectTransform;
            w.MakePlate();
            w.Lay(true);
            go.SetActive(false);
            Instance = w;
            return w;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // The side nearer the middle of the view, from where the head looks
        public void ChooseSide()
        {
            var cam = Camera.main;
            if (cam == null || tablet == null) return;
            Vector3 centre = tablet.TransformPoint(tablet.rect.center);
            int side = CanvasPlacement.WingSide(cam.transform.position, CanvasPlacement.Yaw(cam.transform.forward), centre);
            if (side == Side) return;
            Side = side;
            xTarget = FaceX(Side, widthTarget);
        }

        // Each frame from the heads-up display
        public void Show(bool on, HudView view, float alpha)
        {
            if (on && !Shown) ChooseSide();
            Shown = on;
            if (gameObject.activeSelf != (on || alpha > 0f)) gameObject.SetActive(on || alpha > 0f);
            group.alpha = Mathf.Clamp01(alpha);
            if (plate != null && plate.gameObject.activeSelf != alpha > 0.5f) plate.gameObject.SetActive(alpha > 0.5f);
            widthTarget = WidthOf(view);
            xTarget = FaceX(Side, widthTarget);
            Lay(false);
        }

        void Lay(bool now)
        {
            float dt = Time.unscaledDeltaTime;
            if (!placed || now)
            {
                width = widthTarget;
                x = xTarget = FaceX(Side, width);
                placed = true;
            }
            else
            {
                width = Mathf.MoveTowards(width, widthTarget, Mathf.Abs(PostureWidth - AvatarWidth) * dt / WidthSeconds);
                x = Mathf.MoveTowards(x, xTarget, (TabletWidth + 2f * (FrameWidth + Gap) + PostureWidth) * dt / SideSeconds);
            }
            Vector2 faceSize = new Vector2(width - 2f * FrameWidth, Height - 2f * FrameWidth);
            UiKit.Place(root, new Vector2(x, 0f), faceSize);
            UiKit.Place(face, Vector2.zero, faceSize);
            UiKit.Place(content, new Vector2(ContentX, ContentY), new Vector2(faceSize.x - 2f * ContentX, ContentHeight));
            LayPlate(faceSize);
        }

        // The back plate
        void MakePlate()
        {
            var go = new GameObject("Wing Back Plate");
            plate = go.transform;
            plate.SetParent(root, false);
            plateMesh = go.AddComponent<MeshFilter>();
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var source = tablet.parent != null ? tablet.parent.Find("Back Plate") : null;
            Material like = source != null && source.TryGetComponent<Renderer>(out var sr) ? sr.sharedMaterial : null;
            if (like == null)
            {
                var bar = tablet.parent != null ? tablet.parent.Find("Handle Bar") : null;
                if (bar != null && bar.TryGetComponent<Renderer>(out var br)) like = new Material(br.sharedMaterial) { name = "Wing Back", color = UiKit.Backdrop };
            }
            if (like != null) r.sharedMaterial = like;
        }

        void LayPlate(Vector2 faceSize)
        {
            if (plate == null) return;
            float unit = Mathf.Max(1e-6f, tablet.lossyScale.x);
            Vector2 outer = faceSize + 2f * FrameWidth * Vector2.one;
            if (Mathf.Abs(outer.x - plateWidth) > 0.5f)
            {
                plateWidth = outer.x;
                plateMesh.sharedMesh = RoomMeshes.RoundedSlab(outer.x * unit, outer.y * unit, PlateDepth, PlateRadius);
            }
            plate.localScale = Vector3.one / unit;
            plate.localRotation = Quaternion.identity;
            plate.localPosition = new Vector3(faceSize.x / 2f, -faceSize.y / 2f, (PlateDepth / 2f + 0.0025f) / unit);
        }

        // Where the heads-up display goes when docked
        public Pose ContentPose(out Vector2 sizeMetres)
        {
            Vector3 centre = content.TransformPoint(content.rect.center) - tablet.forward * 0.002f;
            sizeMetres = content.rect.size * Scale;
            return new Pose(centre, tablet.rotation);
        }
    }
}
