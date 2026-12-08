using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // World-space keyboard pressed with controller rays, used when the spatial keyboard cannot load
    public sealed class VirtualKeyboard : MonoBehaviour
    {
        [SerializeField] RectTransform keyArea;
        [SerializeField] TMP_Text preview;

        static readonly string[] Rows = { "1234567890", "QWERTYUIOP", "ASDFGHJKL'", "ZXCVBNM,.-" };
        readonly List<TMP_Text> letterLabels = new List<TMP_Text>();
        TMP_InputField target;
        bool upper = true, built;

        public static VirtualKeyboard Instance { get; private set; }
        public static bool Typing => Instance != null && Instance.gameObject.activeInHierarchy;

        void Awake() => Instance = this;

        // Connects every text field under root, so selecting one opens the keyboard for it
        public void Attach(Transform root)
        {
            foreach (var field in root.GetComponentsInChildren<TMP_InputField>(true))
            {
                var f = field;
                f.onSelect.AddListener(_ => Open(f));
            }
        }

        public void Open(TMP_InputField field)
        {
            target = field;
            if (!built) Build();
            gameObject.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            if (target != null) target.DeactivateInputField();
            target = null;
            gameObject.SetActive(false);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        void Type(string s)
        {
            if (target == null) return;
            if (target.characterLimit > 0 && target.text.Length >= target.characterLimit) return;
            target.text += s;
            target.caretPosition = target.text.Length;
            if (upper && s.Length == 1 && char.IsLetter(s[0])) { upper = false; RefreshCase(); }
            Refresh();
        }

        void Backspace()
        {
            if (target == null || target.text.Length == 0) return;
            target.text = target.text.Substring(0, target.text.Length - 1);
            Refresh();
        }

        void Refresh()
        {
            if (preview != null) preview.text = target == null ? "" : $"<color={UiKit.HexOf(UiKit.Muted)}>{Label(target)}</color>  {target.text}<color={UiKit.HexOf(UiKit.Accent)}>|</color>";
        }

        static string Label(TMP_InputField f) => f.placeholder is TMP_Text p ? p.text : f.name;

        void RefreshCase()
        {
            foreach (var l in letterLabels) l.text = upper ? l.text.ToUpperInvariant() : l.text.ToLowerInvariant();
        }

        void Build()
        {
            built = true;
            if (preview != null)
            {
                var f = UiKit.Font;
                if (f != null) preview.font = f;
                preview.color = UiKit.Text;
            }
            var back = keyArea != null && keyArea.parent != null ? keyArea.parent.GetComponentInChildren<Image>() : null;
            if (back != null && back.transform.parent == keyArea.parent)
            {
                back.color = UiKit.Surface;
                UiSprites.Round(back, UiKit.RadiusPanel);
            }
            const float key = 80f, gap = 8f;
            for (int r = 0; r < Rows.Length; r++)
            {
                float rowWidth = Rows[r].Length * (key + gap);
                for (int c = 0; c < Rows[r].Length; c++)
                {
                    string ch = Rows[r][c].ToString();
                    var label = Key(ch, new Vector2(-rowWidth / 2f + c * (key + gap) + key / 2f, -r * (key + gap)), new Vector2(key, key), () => Type(upper ? ch : ch.ToLowerInvariant()));
                    if (char.IsLetter(ch[0])) letterLabels.Add(label);
                }
            }
            float y = -Rows.Length * (key + gap);
            Key("Shift", new Vector2(-380f, y), new Vector2(150f, key), () => { upper = !upper; RefreshCase(); });
            Key("Space", new Vector2(-60f, y), new Vector2(460f, key), () => Type(" "));
            Key("Delete", new Vector2(270f, y), new Vector2(170f, key), Backspace);
            Key("Done", new Vector2(440f, y), new Vector2(150f, key), Close, true);
        }

        TMP_Text Key(string text, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick, bool primary = false)
        {
            var b = UiKit.Button(keyArea, "Key " + text, text, Vector2.zero, size, primary ? UiVariant.Primary : UiVariant.Secondary, onClick,
                text.Length > 1 ? UiKit.SizeButton : 36f);
            var rt = (RectTransform)b.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = pos;
            var label = b.GetComponent<UiSkin>().Text;
            label.margin = Vector4.zero;
            return label;
        }
    }
}
