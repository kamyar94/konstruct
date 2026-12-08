using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The slate plate behind a figure's caption
    [RequireComponent(typeof(Image))]
    public sealed class CaptionPlate : MonoBehaviour
    {
        [SerializeField] TMP_Text text;
        [Tooltip("Space round the text on each side, in canvas units (millimetres on a figure's caption).")]
        [SerializeField] Vector2 padding = new Vector2(40f, 16f);

        Image image;
        string fittedText;
        float fittedSize;

        public TMP_Text Text => text;

        void Awake() => image = GetComponent<Image>();

        void LateUpdate()
        {
            if (text == null) return;
            if (image == null) image = GetComponent<Image>();
            bool show = text.enabled && text.gameObject.activeInHierarchy && !string.IsNullOrEmpty(text.text);
            if (image.enabled != show) image.enabled = show;
            if (!show || (ReferenceEquals(text.text, fittedText) && text.fontSize == fittedSize)) return;
            fittedText = text.text;
            fittedSize = text.fontSize;
            Fit();
        }

        public void Fit()
        {
            if (text == null) return;
            var rt = (RectTransform)transform;
            RectTransform trt = text.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = PlateSize(text.GetPreferredValues(text.text), padding);
            Vector3 centre = trt.TransformPoint(trt.rect.center);
            Vector3 local = rt.parent != null ? rt.parent.InverseTransformPoint(centre) : centre;
            rt.localPosition = new Vector3(local.x, local.y, rt.localPosition.z);
        }

        public static Vector2 PlateSize(Vector2 textSize, Vector2 padding) =>
            new Vector2(Mathf.Max(0f, textSize.x) + 2f * padding.x, Mathf.Max(0f, textSize.y) + 2f * padding.y);
    }
}
