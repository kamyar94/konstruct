using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace XRE.GroupProject
{
    [DisallowMultipleComponent]
    public sealed class WatchPanel : MonoBehaviour
    {
        public enum Hand { None, Left, Right }

        // About 0.30 by 0.26 m
        public const float WidthMetres = 0.30f, CanvasWidth = 960f, CanvasHeight = 832f;
        public const float HeightMetres = WidthMetres * CanvasHeight / CanvasWidth;
        const float Unit = WidthMetres / CanvasWidth;
        const float RingAhead = 0.09f, RingGap = 0.02f;
        const float RowX = 32f, RowWidth = 896f, RowHeight = 80f, Indent = 48f, KnobDial = 88f, ResetWidth = 112f;

        TrainingFlowManager flow;
        readonly WatchRule rule = new WatchRule();
        RectTransform panel;
        CanvasGroup group;
        readonly List<(Cue cue, UiSwitchRow row)> rows = new List<(Cue, UiSwitchRow)>();
        readonly List<(FigurePlatform.Role role, Button button)> resets = new List<(FigurePlatform.Role, Button)>();
        UiKnob knob;
        Transform wand, leftWand, rightWand;
        ViveControllerModel leftModel, rightModel;
        XRBaseInteractor[] interactors = new XRBaseInteractor[0];
        readonly Dictionary<XRBaseInteractor, bool> pressing = new Dictionary<XRBaseInteractor, bool>();
        Hand on = Hand.None, lastPressed = Hand.None;
        float lookedAt = float.NegativeInfinity, lastRefresh = float.NegativeInfinity;

        public WatchRule Rule => rule;
        public bool Open => rule.Open;
        public Hand PanelOn => on;

        public static Hand Pointing(bool leftOnPanel, bool rightOnPanel, Hand lastPressed)
        {
            if (leftOnPanel != rightOnPanel) return leftOnPanel ? Hand.Left : Hand.Right;
            return lastPressed != Hand.None ? lastPressed : Hand.Right;
        }

        public static Hand PanelHand(bool leftTracked, bool rightTracked, bool leftOnPanel, bool rightOnPanel, Hand lastPressed,
            Hand openOn = Hand.None, Hand pressedNow = Hand.None)
        {
            if (openOn != Hand.None && pressedNow != openOn && Of(openOn, leftTracked, rightTracked)) return openOn;
            var other = Pointing(leftOnPanel, rightOnPanel, lastPressed) == Hand.Left ? Hand.Right : Hand.Left;
            return Of(other, leftTracked, rightTracked) && !Of(other, leftOnPanel, rightOnPanel) ? other : Hand.None;
        }

        static bool Of(Hand h, bool left, bool right) => h == Hand.Left ? left : h == Hand.Right && right;

        void Awake() => flow = GetComponent<TrainingFlowManager>();

        void OnDisable()
        {
            rule.Reset();
            if (panel != null) panel.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (panel != null) Destroy(panel.gameObject);
        }

        void LateUpdate()
        {
            if (flow == null) flow = GetComponent<TrainingFlowManager>();
            var cam = Camera.main;
            bool may = flow != null && flow.Mode != TrainingMode.None && DesktopView.HeadsetRunning && cam != null;
            if (!may)
            {
                if (rule.Open || rule.Openness > 0f) rule.Reset();
                if (panel != null && panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
                return;
            }
            if (Time.unscaledTime - lookedAt > 2f) LookUp();
            var pressedNow = Rays(out bool leftOnPanel, out bool rightOnPanel);
            if (pressedNow != Hand.None) lastPressed = pressedNow;
            var hand = PanelHand(Tracked(Hand.Left), Tracked(Hand.Right), leftOnPanel, rightOnPanel, lastPressed,
                rule.Openness > 0f ? on : Hand.None, pressedNow);
            if (hand != on)
            {
                on = hand;
                rule.Reset();
            }
            wand = on == Hand.Left ? leftWand : on == Hand.Right ? rightWand : null;
            float upToEye = 180f, distance = float.PositiveInfinity;
            bool holding = false;
            Vector3 eye = cam.transform.position;
            if (wand != null && wand.gameObject.activeInHierarchy)
            {
                Vector3 toEye = eye - wand.position;
                distance = toEye.magnitude;
                upToEye = Vector3.Angle(wand.up, toEye);
                holding = Holds(on);
            }
            rule.Step(upToEye, distance, holding, Time.unscaledDeltaTime);
            if (rule.Openness <= 0f)
            {
                if (panel != null && panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
                return;
            }
            if (panel == null) Build();
            if (!panel.gameObject.activeSelf) panel.gameObject.SetActive(true);
            Place(cam.transform);
            float open = rule.Openness;
            group.alpha = open;
            panel.localScale = Vector3.one * Unit * Mathf.Lerp(0.85f, 1f, open);
            group.interactable = group.blocksRaycasts = rule.Open;
            if (Time.unscaledTime - lastRefresh >= 0.1f) Refresh();
        }

        void Place(Transform head)
        {
            if (wand == null) return;
            Vector3 eye = head.position;
            Vector3 ring = wand.position + wand.forward * RingAhead;
            Vector3 view = ring - eye;
            if (view.sqrMagnitude < 1e-6f) return;
            Vector3 up = Vector3.ProjectOnPlane(head.up, view.normalized);
            if (up.sqrMagnitude < 1e-6f) up = Vector3.up;
            up.Normalize();
            Vector3 centre = ring + up * (HeightMetres * 0.5f + RingGap);
            panel.SetPositionAndRotation(centre, Quaternion.LookRotation(centre - eye, up));
        }

        void LookUp()
        {
            lookedAt = Time.unscaledTime;
            interactors = FindObjectsByType<XRBaseInteractor>(FindObjectsSortMode.None);
            leftModel = rightModel = null;
            foreach (var c in FindObjectsByType<ViveControllerModel>(FindObjectsSortMode.None))
                if (c.LeftHand) leftModel = c;
                else rightModel = c;
            leftWand = leftModel != null ? leftModel.transform : InteractorOf(InteractorHandedness.Left);
            rightWand = rightModel != null ? rightModel.transform : InteractorOf(InteractorHandedness.Right);
        }

        Transform InteractorOf(InteractorHandedness side)
        {
            foreach (var i in interactors)
                if (i != null && i.handedness == side) return i.transform;
            return null;
        }

        static Hand HandOf(InteractorHandedness side) => side == InteractorHandedness.Left ? Hand.Left : side == InteractorHandedness.Right ? Hand.Right : Hand.None;

        static InteractorHandedness SideOf(Hand h) => h == Hand.Left ? InteractorHandedness.Left : h == Hand.Right ? InteractorHandedness.Right : InteractorHandedness.None;

        bool Tracked(Hand h)
        {
            var model = h == Hand.Left ? leftModel : h == Hand.Right ? rightModel : null;
            if (model != null) return model.IsTracked;
            var t = h == Hand.Left ? leftWand : h == Hand.Right ? rightWand : null;
            return t != null && t.gameObject.activeInHierarchy;
        }

        Hand Rays(out bool leftOnPanel, out bool rightOnPanel)
        {
            leftOnPanel = rightOnPanel = false;
            var pressed = Hand.None;
            foreach (var i in interactors)
            {
                if (i == null || !(i is IUIInteractor ui)) continue;
                var hand = HandOf(i.handedness);
                bool over = false, down = false;
                if (hand != Hand.None && i.isActiveAndEnabled && ui.TryGetUIModel(out var model))
                {
                    over = model.currentRaycast.gameObject != null;
                    down = model.select;
                }
                pressing.TryGetValue(i, out bool before);
                pressing[i] = down;
                if (!over) continue;
                if (hand == Hand.Left) leftOnPanel = true;
                else rightOnPanel = true;
                if (down && !before) pressed = hand;
            }
            return pressed;
        }

        // Whether the panel's hand holds something
        bool Holds(Hand h)
        {
            var side = SideOf(h);
            bool trigger = false;
            foreach (var i in interactors)
            {
                if (i == null || i.handedness != side) continue;
                if (i.hasSelection) return true;
                if (i is XRBaseInputInteractor input && input.activateInput != null && input.activateInput.ReadIsPerformed()) trigger = true;
            }
            if (TrainingObjects.LearnerHoldsBox) return true;
            var platforms = FigurePlatforms.Instance;
            if (trigger && platforms != null)
                foreach (var p in platforms.Platforms)
                    if (p != null && (p.Dragging || p.Stretching)) return true;
            return false;
        }

        void Build()
        {
            var go = new GameObject("Watch Panel", typeof(RectTransform));
            panel = (RectTransform)go.transform;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera.main;
            canvas.vertexColorAlwaysGammaSpace = true;
            go.AddComponent<GraphicRaycaster>();
            go.AddComponent<TrackedDeviceGraphicRaycaster>();
            group = go.AddComponent<CanvasGroup>();
            panel.pivot = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(CanvasWidth, CanvasHeight);
            panel.localScale = Vector3.one * Unit;
            if (UiKit.Rounded == null) UiKit.Rounded = UiSprites.Rounded;
            UiKit.Frame(panel, 8f, UiKit.RadiusPanel, UiKit.Surface);

            float y = 36f;
            Row(Cue.HeadsUp, new Vector2(RowX, y));
            y += RowHeight + 20f;
            Row(Cue.VoiceGuide, new Vector2(RowX, y));
            y += RowHeight + 20f;
            const float correctionsHeight = 104f;
            Row(Cue.Corrections, new Vector2(RowX + Indent, y), RowWidth - Indent, correctionsHeight);
            float knobX = RowX + RowWidth - 20f - 72f - 16f - 80f - 16f - UiKnob.WidthFor(KnobDial);
            knob = UiKnob.Build(panel, "Threshold Knob", new Vector2(knobX, y + (correctionsHeight - KnobDial) / 2f), KnobDial, null,
                JointCorrectionRule.MinThreshold, JointCorrectionRule.MaxThreshold, () => flow.CorrectionThreshold, s => flow.StepCorrectionThreshold(s));
            y += correctionsHeight + 20f;
            foreach (var (cue, role) in new[] { (Cue.Guide, FigurePlatform.Role.Guide), (Cue.You, FigurePlatform.Role.You), (Cue.Demonstrator, FigurePlatform.Role.Demonstrator) })
            {
                Row(cue, new Vector2(RowX, y));
                var who = role;
                var reset = UiKit.Button(panel, "Reset " + role, "Reset", new Vector2(RowX + RowWidth - 20f - 72f - 16f - 80f - 16f - ResetWidth, y + (RowHeight - 56f) / 2f),
                    new Vector2(ResetWidth, 56f), UiVariant.Secondary, () => flow.ResetFigure(who), UiKit.SizeLabel);
                reset.gameObject.AddComponent<SnapTick>();
                resets.Add((role, reset));
                y += RowHeight + 20f;
            }
            var all = UiKit.Button(panel, "Reset All", "Reset all figures", new Vector2(RowX, y + 4f), new Vector2(RowWidth, 88f), UiVariant.Secondary, () => flow.ResetFigures());
            all.gameObject.AddComponent<SnapTick>();
            UiKit.BackPlate(panel, null, 0.008f);
            UiKit.GammaVertexColours(panel);
            Refresh();
        }

        UiSwitchRow Row(Cue cue, Vector2 at, float width = RowWidth, float height = RowHeight)
        {
            var c = cue;
            var row = new UiSwitchRow(panel, CueSwitches.Label(cue), CueSwitches.Label(cue), at, new Vector2(width, height), () =>
            {
                flow.ToggleCue(c);
                Refresh();
            });
            rows.Add((cue, row));
            return row;
        }

        // The switches, the knob and the Reset buttons as things stand
        void Refresh()
        {
            lastRefresh = Time.unscaledTime;
            if (flow == null) return;
            var cues = flow.Cues;
            foreach (var (cue, row) in rows)
            {
                row.Set(CueSwitches.Get(cues, cue));
                bool usable = CueSwitches.Usable(cues, cue);
                if (row.Button.interactable != usable) row.Button.interactable = usable;
            }
            if (knob != null)
            {
                knob.Interactable = CueSwitches.CorrectionsSpeak(cues);
                knob.Refresh();
            }
            foreach (var (role, button) in resets)
            {
                bool away = FigurePlatforms.IsAway(role);
                if (button.interactable != away) button.interactable = away;
            }
        }
    }
}
