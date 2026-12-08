using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // A camera's whole name while a pointer is on its tile and the tile shows it cut short
    public sealed class NameTip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public TMP_Text Name;
        public RectTransform Overlay;

        RectTransform tip;
        TMP_Text tipText;

        public bool Showing => tip != null && tip.gameObject.activeSelf;
        public string Shown => tipText != null ? tipText.text : "";

        public static NameTip On(RectTransform tile, TMP_Text name, RectTransform overlay)
        {
            var g = tile.GetComponent<Graphic>();
            if (g != null) g.raycastTarget = true;
            var t = tile.GetComponent<NameTip>() ?? tile.gameObject.AddComponent<NameTip>();
            t.Name = name;
            t.Overlay = overlay;
            return t;
        }

        public void OnPointerEnter(PointerEventData e) => ShowTip();

        public void OnPointerExit(PointerEventData e) => Hide();

        void OnDisable() => Hide();

        // Shows the whole name when the tile's is cut short
        public void ShowTip()
        {
            if (Name == null || Overlay == null || string.IsNullOrEmpty(Name.text)) return;
            Name.ForceMeshUpdate();
            if (!Name.isTextTruncated) return;
            if (tip == null)
            {
                tip = UiKit.Card(Overlay, "Whole Name", Vector2.zero, new Vector2(100f, 30f), UiKit.Surface3, 8f, UiKit.LineStrong).rectTransform;
                tipText = UiKit.OneLine(tip, "Name", "", new Vector2(10f, 0f), new Vector2(80f, 30f), 13f, UiKit.Text, true);
                tipText.overflowMode = TextOverflowModes.Overflow;
                foreach (var g in tip.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            }
            tipText.text = Name.text;
            float w = Mathf.Ceil(UiKit.TextWidth(Name.text, 13f, true)) + 22f;
            tip.sizeDelta = new Vector2(w, 30f);
            tipText.rectTransform.sizeDelta = new Vector2(w - 20f, 30f);
            var rt = (RectTransform)transform;
            Vector3 corner = Overlay.InverseTransformPoint(rt.TransformPoint(new Vector3(rt.rect.xMin, rt.rect.yMax, 0f)));
            float x = Mathf.Clamp(corner.x - Overlay.rect.xMin, 0f, Mathf.Max(0f, Overlay.rect.width - w));
            float y = Mathf.Clamp(Overlay.rect.yMax - corner.y - 36f, 0f, Mathf.Max(0f, Overlay.rect.height - 30f));
            UiKit.Place(tip, new Vector2(x, y), new Vector2(w, 30f));
            tip.gameObject.SetActive(true);
            tip.SetAsLastSibling();
        }

        public void Hide()
        {
            if (tip != null && tip.gameObject.activeSelf) tip.gameObject.SetActive(false);
        }
    }
}
