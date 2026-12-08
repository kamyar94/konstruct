using TMPro;
using UnityEngine;

namespace XRE.GroupProject
{
    // Controller help in the Quest version
    public sealed class QuestControllerHelp : MonoBehaviour
    {
        public const string BackRight = "Back", BackLeft = "Back", TriggerWords = "Press", GripWords = "Hold: move a panel", ThumbstickWords = "Scroll a list",
            MenuWords = "≡: the menu, in front of you", MetaWords = "Meta button: the headset's own menu";
        public const string MenuSign = "≡";

        static readonly Vector3 FaceAt = new Vector3(-0.008f, 0.024f, 0.026f), TriggerAt = new Vector3(0f, -0.016f, 0.052f), GripAt = new Vector3(-0.018f, -0.026f, 0.008f),
            ThumbAt = new Vector3(-0.016f, 0.026f, 0.040f), SystemAt = new Vector3(-0.004f, 0.022f, 0.004f);

        bool left;
        GameObject guide;
        Transform[] labels = new Transform[0];

        public bool Left => left;
        public string[] Words { get; private set; } = new string[0];

        public static QuestControllerHelp Attach(Transform controller, bool leftHand)
        {
            var go = new GameObject("Controller Help");
            go.transform.SetParent(controller, false);
            var h = go.AddComponent<QuestControllerHelp>();
            h.left = leftHand;
            h.Build();
            return h;
        }

        void Build()
        {
            guide = new GameObject("Button Help");
            guide.transform.SetParent(transform, false);
            float side = left ? -1f : 1f;
            Vector3 M(Vector3 v) => new Vector3(v.x * side, v.y, v.z);
            var line = new Material(Shader.Find("Sprites/Default")) { color = new Color(0.85f, 0.88f, 0.92f, 0.9f) };
            Words = new[] { left ? BackLeft : BackRight, TriggerWords, GripWords, ThumbstickWords, left ? MenuWords : MetaWords };
            labels = new[]
            {
                Callout(Words[0], M(FaceAt), new Vector3(0.11f * side, 0.07f, 0.05f), side, line),
                Callout(Words[1], M(TriggerAt), new Vector3(0.11f * side, -0.02f, 0.06f), side, line),
                Callout(Words[2], M(GripAt), new Vector3(0.12f * side, -0.065f, 0.01f), side, line),
                Callout(Words[3], M(ThumbAt), new Vector3(0.11f * side, 0.115f, 0.06f), side, line),
                Callout(Words[4], M(SystemAt), new Vector3(0.12f * side, 0.025f, 0.03f), side, line),
            };
        }

        // The menu button's sign, ≡
        public static void MenuGlyph(Transform parent, Vector2 topLeft, float size, Color colour)
        {
            float bar = Mathf.Max(2f, Mathf.Round(size * 0.14f));
            for (int i = 0; i < 3; i++)
            {
                var b = new GameObject("Menu Sign " + i, typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<RectTransform>();
                b.SetParent(parent, false);
                b.anchorMin = b.anchorMax = b.pivot = new Vector2(0f, 1f);
                b.anchoredPosition = new Vector2(topLeft.x + size * 0.1f, -(topLeft.y + size * (0.22f + 0.28f * i)));
                b.sizeDelta = new Vector2(size * 0.8f, bar);
                var img = b.GetComponent<UnityEngine.UI.Image>();
                img.color = colour;
                img.raycastTarget = false;
            }
        }

        Transform Callout(string text, Vector3 button, Vector3 at, float side, Material lineMaterial)
        {
            const float height = 58f, scale = 0.00035f, pad = 14f, sign = 30f;
            bool menuSign = text.StartsWith(MenuSign, System.StringComparison.Ordinal);
            string shown = menuSign ? text.Substring(MenuSign.Length) : text;
            var go = new GameObject(text, typeof(RectTransform), typeof(Canvas));
            var rt = (RectTransform)go.transform;
            rt.SetParent(guide.transform, false);
            rt.localPosition = at;
            rt.sizeDelta = new Vector2(340f, height);
            rt.localScale = Vector3.one * scale;
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 1;
            var box = new GameObject("Box", typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<RectTransform>();
            box.SetParent(rt, false);
            box.anchorMin = Vector2.zero;
            box.anchorMax = Vector2.one;
            box.offsetMin = box.offsetMax = Vector2.zero;
            box.GetComponent<UnityEngine.UI.Image>().color = new Color(0.07f, 0.09f, 0.12f, 1f);
            var t = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            t.rectTransform.SetParent(rt, false);
            t.rectTransform.anchorMin = Vector2.zero;
            t.rectTransform.anchorMax = Vector2.one;
            if (UiKit.Font != null) t.font = UiKit.Font;
            t.text = shown;
            t.fontSize = 26;
            t.alignment = TextAlignmentOptions.Center;
            t.color = new Color(0.96f, 0.86f, 0.5f);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            float lead = menuSign ? sign + 4f : 0f;
            float width = Mathf.Ceil(t.GetPreferredValues(shown, 2000f, height).x) + 2f * pad + lead;
            rt.sizeDelta = new Vector2(width, height);
            t.rectTransform.offsetMin = new Vector2(pad + lead, 4);
            t.rectTransform.offsetMax = new Vector2(-pad, -4);
            if (menuSign) MenuGlyph(rt, new Vector2(pad, (height - sign) / 2f), sign, t.color);
            var lr = new GameObject("Callout Line").AddComponent<LineRenderer>();
            lr.transform.SetParent(guide.transform, false);
            lr.useWorldSpace = false;
            lr.positionCount = 2;
            lr.SetPosition(0, button);
            lr.SetPosition(1, at - new Vector3(side * width * scale * 0.5f, 0f, 0f));
            lr.startWidth = lr.endWidth = 0.0015f;
            lr.sharedMaterial = lineMaterial;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.sortingOrder = 0;
            return rt;
        }

        void Update()
        {
            bool help = ViveControllerModel.HelpOn && ViveControllerModel.ShowGuide;
            if (guide != null && guide.activeSelf != help) guide.SetActive(help);
            var cam = Camera.main;
            if (guide != null && guide.activeSelf && cam != null)
                foreach (var l in labels) l.rotation = Quaternion.LookRotation(l.position - cam.transform.position, cam.transform.up);
        }
    }
}
