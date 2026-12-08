using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // What the desktop scene draws over the picture
    public sealed class DesktopOverlay : MonoBehaviour
    {
        public const float Ref = 1080f, Margin = 32f, BarHeight = 72f, Ring = 56f, RingInner = 38f, Dot = 10f;
        public const float TitleSize = 56f, BodySize = 34f, SmallSize = 28f, HelpWidth = 680f;

        DesktopStage stage;
        RectTransform root, bar, placing, cornersLayer, target;
        Image chipDot;
        TextMeshProUGUI chipText, help, title, instruction, message, stepCount;
        Button placeButton, viewButton, cancelButton, againButton, doneButton;
        readonly List<Button> buttons = new List<Button>();
        readonly Dictionary<ScreenPointer, Cursor> cursors = new Dictionary<ScreenPointer, Cursor>();
        readonly Dictionary<ScreenPointer, Button> hovered = new Dictionary<ScreenPointer, Button>();
        readonly Image[][] brackets = new Image[4][];
        float nextStatus, wandsSeenAt = float.NegativeInfinity;

        sealed class Cursor
        {
            public RectTransform Root;
            public Image Outer, Inner, Centre;
            public TextMeshProUGUI Label;
        }

        public string ChipText => chipText != null ? chipText.text : "";
        public string HelpText => help != null ? help.text : "";
        public string InstructionText => instruction != null ? instruction.text : "";
        public bool PlacingShown => placing != null && placing.gameObject.activeSelf;

        public static DesktopOverlay Create(DesktopStage stage)
        {
            var go = new GameObject("Screen Overlay", typeof(RectTransform));
            go.transform.SetParent(stage.transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(Ref * 16f / 9f, Ref);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            var overlay = go.AddComponent<DesktopOverlay>();
            overlay.stage = stage;
            overlay.Build();
            PcInput.OverlayHit = overlay.Hit;
            return overlay;
        }

        void OnDestroy()
        {
            if (PcInput.OverlayHit == (System.Func<Vector2, bool>)Hit) PcInput.OverlayHit = null;
        }

        void Build()
        {
            root = (RectTransform)transform;
            BuildBar();
            BuildPlacing();
            var cursorsLayer = Corner(root, "Cursors", new Vector2(0f, 0f), Vector2.zero, Vector2.zero);
            UiKit.Fill(cursorsLayer);
            cursorsLayer.SetAsLastSibling();
        }

        // A child anchored at a corner of its parent, at an offset from it
        static RectTransform Corner(Transform parent, string name, Vector2 anchor, Vector2 offset, Vector2 size)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = offset;
            rt.sizeDelta = size;
            return rt;
        }

        void BuildBar()
        {
            const float chipW = 330f, buttonW = 250f, gap = 16f;
            float width = chipW + 2f * (buttonW + gap);
            bar = Corner(root, "Bar", new Vector2(1f, 1f), new Vector2(-Margin, -Margin), new Vector2(width, BarHeight));
            var chip = UiKit.Card(bar, "Wands", Vector2.zero, new Vector2(chipW, BarHeight), UiKit.Surface2, UiKit.RadiusButton, UiKit.Line);
            chipDot = UiKit.Circle(chip.transform, "Dot", new Vector2(24f, (BarHeight - 18f) / 2f), 18f, UiKit.Muted);
            chipText = UiKit.OneLine(chip.transform, "Text", "", new Vector2(56f, 0f), new Vector2(chipW - 72f, BarHeight), SmallSize, UiKit.Text, true);
            placeButton = UiKit.Button(bar, "Place Screen", "Place screen", new Vector2(chipW + gap, 0f), new Vector2(buttonW, BarHeight),
                UiVariant.Secondary, () => stage.BeginPlacing(), SmallSize);
            viewButton = UiKit.Button(bar, "View", "Training view", new Vector2(chipW + gap + buttonW + gap, 0f), new Vector2(buttonW, BarHeight),
                UiVariant.Secondary, () => stage.ToggleView(), SmallSize);
            buttons.Add(placeButton);
            buttons.Add(viewButton);
            help = UiKit.Label(root, "Help", "", Vector2.zero, new Vector2(820f, 120f), SmallSize, TextAlignmentOptions.TopRight);
            var h = help.rectTransform;
            h.anchorMin = h.anchorMax = h.pivot = new Vector2(1f, 1f);
            h.anchoredPosition = new Vector2(-Margin, -(Margin + BarHeight + 12f));
            help.color = UiKit.Muted;
            Backing(help.rectTransform);
        }

        // A dark plate behind a line of text over the picture, so it reads on any part of the room
        static void Backing(RectTransform text)
        {
            var plate = new GameObject("Backing", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            plate.rectTransform.SetParent(text, false);
            plate.rectTransform.SetAsFirstSibling();
            UiKit.InsetIn(plate.rectTransform, -10f);
            plate.color = new Color(UiKit.Backdrop.r, UiKit.Backdrop.g, UiKit.Backdrop.b, 0.92f);
            plate.raycastTarget = false;
            UiSprites.Round(plate, UiKit.RadiusField);
            plate.gameObject.SetActive(false);
        }

        void BuildPlacing()
        {
            placing = new GameObject("Placing", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            placing.SetParent(root, false);
            UiKit.Fill(placing);
            var dim = placing.GetComponent<Image>();
            dim.color = new Color(UiKit.Backdrop.r, UiKit.Backdrop.g, UiKit.Backdrop.b, 0.9f);
            dim.raycastTarget = true;

            var panel = Corner(placing, "Text", new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(1180f, 560f));
            stepCount = UiKit.OneLine(panel, "Step", "", new Vector2(0f, 0f), new Vector2(1180f, 44f), SmallSize, UiKit.Accent, true, TextAlignmentOptions.Center);
            title = UiKit.Title(panel, "Title", "Place the screen", new Vector2(0f, 56f), new Vector2(1180f, 76f), TitleSize);
            title.alignment = TextAlignmentOptions.Center;
            instruction = UiKit.Paragraph(panel, "Instruction", "", new Vector2(0f, 152f), new Vector2(1180f, 220f), BodySize, UiKit.Text);
            instruction.alignment = TextAlignmentOptions.Top;
            message = UiKit.Paragraph(panel, "Message", "", new Vector2(0f, 392f), new Vector2(1180f, 120f), BodySize, UiKit.Caution);
            message.alignment = TextAlignmentOptions.Top;

            var row = Corner(placing, "Buttons", new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(3f * 280f + 2f * 24f, 88f));
            cancelButton = UiKit.Button(row, "Cancel", "Cancel", new Vector2(0f, 0f), new Vector2(280f, 88f), UiVariant.Quiet, () => stage.CancelPlacing(), BodySize);
            againButton = UiKit.Button(row, "Place Again", "Place again", new Vector2(304f, 0f), new Vector2(280f, 88f), UiVariant.Secondary, () => stage.PlaceAgain(), BodySize);
            doneButton = UiKit.Button(row, "Done", "Done", new Vector2(608f, 0f), new Vector2(280f, 88f), UiVariant.Primary, () => stage.FinishPlacing(), BodySize);
            buttons.Add(cancelButton);
            buttons.Add(againButton);
            buttons.Add(doneButton);

            cornersLayer = Corner(placing, "Corners", Vector2.zero, Vector2.zero, Vector2.zero);
            UiKit.Fill(cornersLayer);
            Vector2[] anchors = { new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), new Vector2(0f, 0f) };
            const float len = 150f, thick = 16f, inset = 12f;
            for (int i = 0; i < 4; i++)
            {
                Vector2 a = anchors[i];
                Vector2 dir = new Vector2(a.x < 0.5f ? 1f : -1f, a.y < 0.5f ? 1f : -1f);
                var h = Corner(cornersLayer, "Corner " + i + " Across", a, new Vector2(dir.x * inset, dir.y * inset), new Vector2(len, thick));
                var v = Corner(cornersLayer, "Corner " + i + " Down", a, new Vector2(dir.x * inset, dir.y * inset), new Vector2(thick, len));
                brackets[i] = new[] { Fillet(h), Fillet(v) };
            }

            target = Corner(placing, "Target", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(72f, 72f));
            var ring = target.gameObject.AddComponent<Image>();
            ring.sprite = UiSprites.Circle;
            ring.color = UiKit.Text;
            ring.raycastTarget = false;
            var hole = UiKit.Circle(target, "Hole", new Vector2(8f, 8f), 56f, UiKit.Backdrop);
            hole.raycastTarget = false;
            UiKit.Circle(target, "Centre", new Vector2(30f, 30f), 12f, UiKit.Text);
            placing.gameObject.SetActive(false);
        }

        static Image Fillet(RectTransform rt)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            UiSprites.Round(img, 6f);
            return img;
        }

        Cursor MakeCursor(ScreenPointer p)
        {
            var layer = root.Find("Cursors");
            var rt = Corner(layer, p.Kind + " Cursor", Vector2.zero, Vector2.zero, new Vector2(Ring, Ring));
            rt.pivot = new Vector2(0.5f, 0.5f);
            var c = new Cursor { Root = rt };
            c.Outer = rt.gameObject.AddComponent<Image>();
            c.Outer.sprite = UiSprites.Circle;
            c.Outer.color = UiKit.Accent;
            c.Outer.raycastTarget = false;
            c.Inner = UiKit.Circle(rt, "Inner", new Vector2((Ring - RingInner) / 2f, (Ring - RingInner) / 2f), RingInner, new Color(UiKit.Backdrop.r, UiKit.Backdrop.g, UiKit.Backdrop.b, 0.55f));
            c.Centre = UiKit.Circle(rt, "Centre", new Vector2((Ring - Dot) / 2f, (Ring - Dot) / 2f), Dot, UiKit.Accent);
            string label = p.Kind == PointerKind.LeftWand ? "L" : p.Kind == PointerKind.RightWand ? "R" : "";
            c.Label = UiKit.OneLine(rt, "Hand", label, new Vector2(Ring - 4f, Ring - 8f), new Vector2(40f, 36f), SmallSize, UiKit.Accent, true);
            Backing(c.Label.rectTransform);
            return c;
        }

        void Update()
        {
            if (stage == null) return;
            UpdateBar();
            UpdatePlacing();
            UpdateCursors();
            ClickWithPointers();
        }

        void UpdateBar()
        {
            bool menu = stage.Current == DesktopStage.View.Menu;
            UiKit.SetLabel(viewButton, menu ? "Training view" : "Menu view");
            Vector2 corner = menu ? new Vector2(1f, 1f) : new Vector2(0f, 1f);
            if (bar.anchorMin != corner)
            {
                bar.anchorMin = bar.anchorMax = bar.pivot = corner;
                bar.anchoredPosition = new Vector2(menu ? -Margin : Margin, -Margin);
                var h = help.rectTransform;
                h.anchorMin = h.anchorMax = h.pivot = corner;
                h.anchoredPosition = new Vector2(menu ? -Margin : Margin, -(Margin + BarHeight + 12f));
                help.alignment = menu ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;
            }
            bar.gameObject.SetActive(!stage.Placer.Running);
            if (stage.Placer.Running && help.text.Length > 0) nextStatus = 0f;
            if (Time.unscaledTime < nextStatus) return;
            nextStatus = Time.unscaledTime + 0.25f;
            var input = stage.Input;
            bool xr = DesktopView.XrRunning;
            bool tracked = input != null && input.Wands != null && input.Wands.AnyTracked;
            if (tracked) wandsSeenAt = Time.unscaledTime;
            string chip, line;
            Color tone;
            if (stage.Placer.Running)
            {
                chip = "";
                line = "";
                tone = UiKit.Muted;
            }
            else if (!xr)
            {
                chip = "Wands not seen";
                line = "Start SteamVR with the headset connected, then start the training again. Meanwhile the mouse and a gamepad work.";
                tone = UiKit.Caution;
            }
            else if (Time.unscaledTime - wandsSeenAt > 2f)
            {
                chip = "Wands not seen";
                line = "Switch the wands on. If SteamVR says it is paused, switch off Pause VR when headset is idle in SteamVR's settings.";
                tone = UiKit.Caution;
            }
            else if (stage.Tv == null)
            {
                chip = "Screen not placed";
                line = "Choose Place screen, or hold a wand's menu button for two seconds.";
                tone = UiKit.Caution;
            }
            else
            {
                chip = "Wands ready";
                line = "";
                tone = UiKit.Safe;
            }
            chipText.text = chip;
            chipDot.color = tone;
            if (help.text != line)
            {
                help.text = line;
                Vector2 size = help.GetPreferredValues(line, HelpWidth, 0f);
                help.rectTransform.sizeDelta = new Vector2(Mathf.Min(HelpWidth, size.x + 2f), size.y + 2f);
            }
            help.transform.Find("Backing").gameObject.SetActive(line.Length > 0);
        }

        void UpdatePlacing()
        {
            var placer = stage.Placer;
            bool show = placer.Running;
            if (placing.gameObject.activeSelf != show) placing.gameObject.SetActive(show);
            if (!show) return;
            placing.SetAsLastSibling();
            root.Find("Cursors").SetAsLastSibling();
            bool corner = placer.Current == TvPlacer.Step.Corner;
            int next = placer.CornerIndex;
            if (corner)
            {
                stepCount.text = $"Corner {next + 1} of 4";
                title.text = "Place the screen";
                instruction.text = $"Touch the {TvPlacer.CornerNames[next]} corner of the picture with the front of a wand's ring, and pull the trigger.";
            }
            else
            {
                var tv = placer.Result;
                stepCount.text = "Check";
                title.text = "Point at the ring";
                instruction.text = stage.PlacementSummary(tv) + " Point a wand at the ring in the middle: its cursor should sit on it. Pull the trigger to keep this placement.";
            }
            message.text = placer.Message;
            float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 6f);
            for (int i = 0; i < 4; i++)
            {
                Color c = !corner ? UiKit.Safe : i < next ? UiKit.Safe : i == next ? UiKit.Accent * new Color(1f, 1f, 1f, pulse) : UiKit.Faint;
                foreach (var img in brackets[i]) img.color = c;
            }
            target.gameObject.SetActive(!corner);
            againButton.gameObject.SetActive(!corner);
            doneButton.gameObject.SetActive(!corner);
        }

        void UpdateCursors()
        {
            foreach (var p in PcInput.Pointers)
            {
                if (p.Kind == PointerKind.Mouse) continue;
                if (!cursors.TryGetValue(p, out var c)) cursors[p] = c = MakeCursor(p);
                bool show = p.Visible;
                if (c.Root.gameObject.activeSelf != show) c.Root.gameObject.SetActive(show);
                if (!show) continue;
                Rect r = PcInput.Camera != null ? PcInput.Camera.pixelRect : new Rect(0f, 0f, Screen.width, Screen.height);
                Vector2 n = new Vector2((p.Screen.x - r.x) / Mathf.Max(r.width, 1f), (p.Screen.y - r.y) / Mathf.Max(r.height, 1f));
                c.Root.anchorMin = c.Root.anchorMax = n;
                c.Root.anchoredPosition = Vector2.zero;
                bool over = p.OverUi || hovered.ContainsKey(p);
                c.Root.localScale = Vector3.one * (p.Held ? 0.85f : over ? 1.15f : 1f);
                c.Inner.color = p.Held ? UiKit.AccentPressed : new Color(UiKit.Backdrop.r, UiKit.Backdrop.g, UiKit.Backdrop.b, 0.55f);
            }
        }

        void ClickWithPointers()
        {
            var es = EventSystem.current;
            foreach (var p in PcInput.Pointers)
            {
                if (p.Kind == PointerKind.Mouse) continue;
                Button under = p.Visible ? ButtonAt(p.Screen) : null;
                hovered.TryGetValue(p, out var was);
                if (was != under)
                {
                    var data = es != null ? new PointerEventData(es) { position = p.Screen } : null;
                    if (was != null && data != null) ExecuteEvents.Execute(was.gameObject, data, ExecuteEvents.pointerExitHandler);
                    if (under != null && data != null) ExecuteEvents.Execute(under.gameObject, data, ExecuteEvents.pointerEnterHandler);
                    if (under != null) hovered[p] = under;
                    else hovered.Remove(p);
                }
                if (under != null && p.Pressed)
                {
                    p.Pulse(UiSound.ClickPulse, UiSound.ClickPulseSeconds);
                    if (es != null) ExecuteEvents.Execute(under.gameObject, new PointerEventData(es) { position = p.Screen }, ExecuteEvents.pointerClickHandler);
                    else under.onClick.Invoke();
                }
            }
        }

        Button ButtonAt(Vector2 screen)
        {
            foreach (var b in buttons)
                if (b != null && b.isActiveAndEnabled && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)b.transform, screen, null)) return b;
            return null;
        }

        // Whether a pointer at this screen position is on the overlay
        public bool Hit(Vector2 screen) => stage != null && (stage.Placer.Running || ButtonAt(screen) != null);

        public bool PointerOnButton(ScreenPointer p) => p != null && p.Visible && ButtonAt(p.Screen) != null;
    }
}
