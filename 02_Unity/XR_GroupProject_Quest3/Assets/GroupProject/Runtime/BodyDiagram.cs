using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.UI;
using XRE.GroupProject.Anatomy;

namespace XRE.GroupProject
{
    // The posture display
    public sealed class BodyDiagram : MonoBehaviour
    {
        public enum View { Muscles, Skeleton, Both }

        [SerializeField] RectTransform area;
        [SerializeField] SkeletonView learner;
        [SerializeField] SkeletonView reference;
        [SerializeField] Sprite circle;                 // set by the scene builder
        [SerializeField] TMP_FontAsset font;

        public const string ModePref = "xre_anatomy_mode";
        public const float DesignWidth = 1600f, DesignHeight = 1000f;
        const float UpdateInterval = 0.1f, ColourEase = 0.25f;

        static readonly Rect TitleRect = new Rect(64, 56, 320, 88), SwitchRect = new Rect(776, 48, 760, 104),
            FrontRect = new Rect(131, 176, 262, 680), BackRect = new Rect(485, 176, 262, 680), LegendRect = new Rect(64, 932, 1472, 48);
        // What the joint cards are, at the right end of the legend's row
        public const string CardsCaption = "Top 5 of 12 joints";
        static readonly Rect CardsCaptionRect = new Rect(1100, 932, 436, 48);
        const float LaneA = 16f, LaneB = 370f, LaneC = 724f, LaneW = 138f, ChipH = 96f;

        // Figure placement of the learner's pose
        const float Scale = 420f, FloorY = 860f, CentreX = 700f, TurnDegrees = 35f;

        sealed class Chip
        {
            public RectTransform Rect;
            public ShapeGraphic Back, Dot, Leader;
            public TMP_Text Text;
            public string Label;
            public Func<PostureInput, float> Get;
            public Func<PostureInput, Band> BandOf;
        }

        readonly MuscleModel model = new MuscleModel();
        readonly PostureInput input = new PostureInput();
        JointCards cards;
        readonly List<Chip> chips = new List<Chip>();
        readonly List<AnatomyFigure> skeletons = new List<AnatomyFigure>(), muscles = new List<AnatomyFigure>(), outlines = new List<AnatomyFigure>();
        readonly List<TMP_Text> texts = new List<TMP_Text>();
        readonly Vector2[] you = new Vector2[KJ.Count];
        readonly (ShapeGraphic fill, TMP_Text label, HoverRelay hover)[] segments = new (ShapeGraphic, TMP_Text, HoverRelay)[3];
        Color[] target, shown, pushed;
        RectTransform root, chipLayer;
        GameObject waiting, demoChip;
        View mode = View.Muscles;
        PostureInput preview;
        XRGrabInteractable box;
        bool boxSearched, built, anglesForced, colourSnap = true, demonstrating;
        int hovers;
        JointId? focus;
        DemoBoxCarry demoCarry;
        SkeletonView demoCarryOf;
        float lastUpdate = float.NegativeInfinity, fontCheckUntil;

        public SkeletonView Reference { get => reference; set => reference = value; }

        public MuscleModel Model => model;

        public PostureInput Input => preview ?? input;

        public PostureInput Preview
        {
            get => preview;
            set
            {
                preview = value;
                cards?.Ranking.Reset();
                Refresh(true);
            }
        }

        public View Mode
        {
            get => mode;
            set
            {
                mode = value;
                try { PlayerPrefs.SetInt(ModePref, (int)value); } catch (Exception) { }
                ApplyMode();
                Refresh(true);
            }
        }

        public bool AnglesShown => anglesForced || hovers > 0;
        public bool Angles { get => anglesForced; set { anglesForced = value; ShowChips(); } }

        public JointId? FocusedJoint
        {
            get => focus;
            set
            {
                focus = value;
                cards?.Focus(value);
                ApplyMode();
                Refresh(false);
            }
        }

        // Whether a joint drives a muscle group on a side
        public bool JointDrives(JointId joint, MuscleGroup g, int side) => Joints.Of(joint).DrivesMuscle(g, side);

        // The current colour of a figure's colour slot
        public Color SlotColour(int slot) => shown != null ? shown[slot] : Color.clear;

        public IReadOnlyList<AnatomyFigure> Figures
        {
            get
            {
                var all = new List<AnatomyFigure>(skeletons);
                all.AddRange(muscles);
                return all;
            }
        }

        public IReadOnlyList<AnatomyFigure> FocusOutlines => outlines;

        public bool WaitingShown => waiting != null && waiting.activeSelf;
        public bool ShowsDemonstration => demonstrating;
        public bool DemonstrationChipShown => demoChip != null && demoChip.activeSelf;

        PaceProgressView pace;
        public bool ProgressShown => pace != null && pace.Root.gameObject.activeSelf;

        // The trainee's progress through the task during practice, beside the title
        public void ShowProgress(PacedPlayback guide)
        {
            if (!built) return;
            bool show = guide != null && !DemonstrationChipShown;
            if (pace == null)
            {
                if (!show) return;
                pace = new PaceProgressView(root, "Task Progress", new Vector2(TitleRect.xMax + 24f, 52f), new Vector2(SwitchRect.x - TitleRect.xMax - 40f, 96f), 1.15f);
                UiKit.GammaVertexColours(pace.Root);
            }
            if (pace.Root.gameObject.activeSelf != show) pace.Root.gameObject.SetActive(show);
            if (!show) return;
            var (step, mode) = PaceProgressView.Lines(guide);
            pace.Set(guide.Progress, step, mode, guide.Finished);
        }
        public bool Built => built;
        // The joint cards
        public JointCards Cards => cards;
        public AngleDial CardGraphic(JointId joint) => cards.For(joint).Graphic;
        public string CardValueText(JointId joint) => cards.For(joint).Value.text;

        // Canvas position of a joint of the learner's pose, projected as a turned front view
        public Vector2 FigurePoint(int joint) => you[joint];

        // Sets the parts for a display built in code
        public void Setup(RectTransform displayArea, SkeletonView learnerView, SkeletonView guideView)
        {
            area = displayArea;
            learner = learnerView;
            reference = guideView;
        }

        void Start() => Build();

        void Build()
        {
            if (built || area == null) return;
            built = true;
            try { mode = (View)Mathf.Clamp(PlayerPrefs.GetInt(ModePref, (int)View.Muscles), 0, 2); } catch (Exception) { mode = View.Muscles; }
            if (font == null) font = UiKit.Font != null ? UiKit.Font : TabletFont();
            fontCheckUntil = Time.unscaledTime + 3f;
            MakeTargetable();
            DarkenBackground();

            root = new GameObject("Anatomy Display", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(area, false);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(DesignWidth, DesignHeight);
            Fit();

            Shape(root, "Panel", new Rect(0, 0, DesignWidth, DesignHeight), AnatomyColors.Surface, 40f).raycastTarget = true;
            var title = Text(root, "Title", "Posture", TitleRect, 72f, AnatomyColors.Text, TextAlignmentOptions.MidlineLeft, true);
            title.characterSpacing = -1f;
            BuildDemoChip(TitleRect.x + Mathf.Ceil(title.GetPreferredValues("Posture").x) + 28f);
            BuildSwitch();
            BuildFigure(FigureView.Front, FrontRect, "Front");
            BuildFigure(FigureView.Back, BackRect, "Back");
            BuildCards();
            BuildLegend();
            BuildWaiting();
            BuildChips();

            int slots = AnatomySlots.Count;
            target = new Color[slots];
            shown = new Color[slots];
            pushed = new Color[slots];
            ApplyMode();
            Pose(null, you);
            Refresh(true);
            var own = area.GetComponentInParent<Canvas>();
            UiKit.GammaVertexColours(own != null ? (Component)own.rootCanvas : area);
        }

        void BuildSwitch()
        {
            var track = Shape(root, "View Switch", SwitchRect, AnatomyColors.Inset, 20f, 3f, AnatomyColors.Line);
            string[] names = { "Muscles", "Skeleton", "Both" };
            const float pad = 6f, gap = 6f;
            float w = (SwitchRect.width - 2f * pad - 2f * gap) / 3f, h = SwitchRect.height - 2f * pad;
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                var seg = Shape(track.rectTransform, names[i], new Rect(pad + i * (w + gap), pad, w, h), Color.clear, 14f);
                seg.raycastTarget = true;
                var label = Text(seg.rectTransform, "Label", names[i], new Rect(0, 0, w, h), 48f, AnatomyColors.Muted, TextAlignmentOptions.Center, true);
                var button = seg.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.targetGraphic = seg;
                button.onClick.AddListener(() => Mode = (View)index);
                var hover = seg.gameObject.AddComponent<HoverRelay>();
                hover.Changed = _ => PaintSwitch();
                segments[i] = (seg, label, hover);
            }
        }

        void PaintSwitch()
        {
            for (int i = 0; i < 3; i++)
            {
                var (fill, label, hover) = segments[i];
                if (fill == null) continue;
                bool chosen = (int)mode == i;
                fill.Set(chosen ? AnatomyColors.AccentSoft : hover.Over ? AnatomyColors.SurfaceHover : Color.clear, 14f,
                    chosen ? 3f : 0f, chosen ? AnatomyColors.Accent : (Color?)null);
                label.color = chosen ? AnatomyColors.Text : hover.Over ? AnatomyColors.Text : AnatomyColors.Muted;
            }
        }

        void BuildFigure(FigureView view, Rect r, string caption)
        {
            var holder = Rect(root, caption + " Figure", r);
            var hit = Shape(holder, "Pointer Area", new Rect(0, 0, r.width, r.height), Color.clear, 0f);
            hit.raycastTarget = true;
            var hover = hit.gameObject.AddComponent<HoverRelay>();
            hover.Changed = on =>
            {
                hovers = Mathf.Max(0, hovers + (on ? 1 : -1));
                ShowChips();
            };
            foreach (var layer in new[] { AnatomyFigure.Layer.Skeleton, AnatomyFigure.Layer.Muscles, AnatomyFigure.Layer.Focus })
            {
                var rt = Rect(holder, layer.ToString(), new Rect(0, 0, r.width, r.height));
                rt.gameObject.AddComponent<Canvas>();
                var g = rt.gameObject.AddComponent<AnatomyFigure>();
                g.Init(view, layer);
                (layer == AnatomyFigure.Layer.Skeleton ? skeletons : layer == AnatomyFigure.Layer.Muscles ? muscles : outlines).Add(g);
            }
            Text(root, caption + " Caption", caption, new Rect(r.x, 864, r.width, 48), 44f, AnatomyColors.Muted, TextAlignmentOptions.Center);
            float c = r.x + r.width / 2f;
            Text(root, caption + " L", "L", new Rect(c - 104f, 790, 48, 48), 44f, AnatomyColors.Faint, TextAlignmentOptions.Center);
            Text(root, caption + " R", "R", new Rect(c + 56f, 790, 48, 48), 44f, AnatomyColors.Faint, TextAlignmentOptions.Center);
        }

        void BuildCards()
        {
            cards = JointCards.Build(root, (parent, name, text, r, size, colour, align, bold) => Text(parent, name, text, r, size, colour, align, bold),
                joint => { if (joint.HasValue || focus.HasValue) FocusedJoint = joint; });
            Text(root, "Cards Caption", CardsCaption, CardsCaptionRect, 44f, AnatomyColors.Muted, TextAlignmentOptions.MidlineRight);
        }

        void BuildLegend()
        {
            float x = LegendRect.x, y = LegendRect.y, h = LegendRect.height;
            foreach (var (label, c) in new[] { ("Resting", AnatomyColors.Resting), ("Safe", AnatomyColors.Safe), ("Caution", AnatomyColors.Caution), ("High", AnatomyColors.High) })
            {
                Shape(root, label + " Key", new Rect(x, y + (h - 36f) / 2f, 36, 36), c, 10f);
                x += 52f;
                x += LegendText(label, x) + 44f;
            }
            Shape(root, "Guide Key", new Rect(x + 13f, y + (h - 40f) / 2f, 10, 40), AnatomyColors.Reference, 5f);
            x += 52f;
            LegendText("Guide", x);
        }

        float LegendText(string label, float x)
        {
            var t = Text(root, label + " Label", label, new Rect(x, LegendRect.y, 300, LegendRect.height), 44f, AnatomyColors.Muted, TextAlignmentOptions.MidlineLeft);
            float w = Mathf.Ceil(t.GetPreferredValues(label).x) + 2f;
            t.rectTransform.sizeDelta = new Vector2(w, LegendRect.height);
            return w;
        }

        void BuildWaiting()
        {
            const string words = "Waiting for your body";
            var chip = Shape(root, "Waiting", new Rect(0, 460, 400, 72), AnatomyColors.CautionChipFill, 36f, 3f, AnatomyColors.CautionChipBorder);
            Shape(chip.rectTransform, "Dot", new Rect(28, 27, 18, 18), AnatomyColors.Caution, 9f);
            var t = Text(chip.rectTransform, "Words", words, new Rect(64, 0, 700, 72), 44f, AnatomyColors.Caution, TextAlignmentOptions.MidlineLeft);
            float tw = Mathf.Ceil(t.GetPreferredValues(words).x) + 4f;
            t.rectTransform.sizeDelta = new Vector2(tw, 72f);
            float w = 64f + tw + 28f;
            chip.rectTransform.sizeDelta = new Vector2(w, 72f);
            chip.rectTransform.anchoredPosition = new Vector2(FrontRect.x + (BackRect.xMax - FrontRect.x - w) / 2f, -476f);
            waiting = chip.gameObject;
        }

        // A quiet chip beside the title while the display shows the demonstrated movement
        void BuildDemoChip(float x)
        {
            const string words = "Demonstration";
            const float h = 56f;
            var chip = Shape(root, "Demonstration", new Rect(x, TitleRect.y + (TitleRect.height - h) / 2f, 300, h), AnatomyColors.RestingChipFill, h / 2f, 3f, AnatomyColors.LineStrong);
            Shape(chip.rectTransform, "Dot", new Rect(20, (h - 16f) / 2f, 16, 16), AnatomyColors.Resting, 8f);
            var t = Text(chip.rectTransform, "Words", words, new Rect(48, 0, 600, h), 44f, AnatomyColors.Muted, TextAlignmentOptions.MidlineLeft);
            float tw = Mathf.Ceil(t.GetPreferredValues(words).x) + 4f;
            t.rectTransform.sizeDelta = new Vector2(tw, h);
            chip.rectTransform.sizeDelta = new Vector2(48f + tw + 22f, h);
            demoChip = chip.gameObject;
            demoChip.SetActive(false);
        }

        void BuildChips()
        {
            chipLayer = Rect(root, "Joint Angles", new Rect(0, 0, DesignWidth, DesignHeight));
            AddChip("Neck", FigureView.Front, new Vector2(100, 76), LaneA, false, 214f, p => p.NeckFlexion, p => Plain(p.NeckFlexion, JointAngles.NeckBand));
            for (int s = 0; s < 2; s++)
            {
                int side = s;
                string tag = side == 0 ? " L" : " R";
                float X(float left) => side == 0 ? left : AnatomyArt.BoxWidth - left;
                float lane = side == 0 ? LaneA : LaneB;
                bool inner = side == 1;   // the lane's edge nearest the figure
                AddChip("Arm" + tag, FigureView.Front, new Vector2(X(60), 107), lane, inner, 318f, p => p.UpperArmFlexion[side], p => Plain(p.UpperArmFlexion[side], JointAngles.UpperArmFlexionBand));
                AddChip("Elbow" + tag, FigureView.Front, new Vector2(X(46), 204), lane, inner, side == 0 ? 443f : 430f, p => p.ElbowFlexion[side], p => Plain(p.ElbowFlexion[side], JointAngles.ElbowBand));
                AddChip("Knee" + tag, FigureView.Front, new Vector2(X(80), 375), lane, inner, 666f, p => p.KneeFlexion[side], p => model.BandOf(MuscleGroup.Quadriceps, side));
                AddChip("Hip" + tag, FigureView.Back, new Vector2(X(84), 262), side == 0 ? LaneB : LaneC, side == 1, side == 0 ? 535f : 560f, p => p.HipFlexion[side], p => model.BandOf(MuscleGroup.Gluteals, side));
            }
            AddChip("Back", FigureView.Back, new Vector2(100, 214), LaneC, true, 456f, p => p.TrunkFlexion, p => model.BandOf(MuscleGroup.ErectorSpinae, 2));
            ShowChips();
        }

        static Band Plain(float v, Func<float, Band> band) => float.IsNaN(v) ? Band.Neutral : band(v);

        // Where a point of the drawing's box lands on the display
        static Vector2 BoxToDisplay(FigureView view, Vector2 box)
        {
            Rect fr = view == FigureView.Front ? FrontRect : BackRect;
            float s = Mathf.Min(fr.width / AnatomyArt.BoxWidth, fr.height / AnatomyArt.BoxHeight);
            return new Vector2(fr.x + fr.width / 2f + (box.x - AnatomyArt.BoxWidth / 2f) * s, fr.y + fr.height / 2f + (box.y - AnatomyArt.BoxHeight / 2f) * s);
        }

        // A chip in a lane, centred at y, joined from the lane's edge nearest the joint to the joint
        void AddChip(string label, FigureView view, Vector2 boxPoint, float laneX, bool leaderFromLeft, float y, Func<PostureInput, float> get, Func<PostureInput, Band> bandOf)
        {
            Vector2 joint = BoxToDisplay(view, boxPoint);
            string name = label.Split(' ')[0];
            Vector2 from = new Vector2(leaderFromLeft ? laneX : laneX + LaneW, y), d = joint - from;
            float length = d.magnitude;
            var leader = Shape(chipLayer, "Leader " + label, new Rect(from.x, from.y - 1.5f, length, 3f), AnatomyColors.Muted, 1.5f);
            leader.rectTransform.pivot = new Vector2(0f, 0.5f);
            leader.rectTransform.anchoredPosition = new Vector2(from.x, -from.y);
            leader.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            leader.color = new Color(AnatomyColors.Muted.r, AnatomyColors.Muted.g, AnatomyColors.Muted.b, 0.8f);
            var dot = Shape(chipLayer, "Joint " + label, new Rect(joint.x - 6f, joint.y - 6f, 12f, 12f), AnatomyColors.Resting, 6f, 2f, AnatomyColors.Surface);
            var back = Shape(chipLayer, "Angle " + label, new Rect(laneX, y - ChipH / 2f, LaneW, ChipH), AnatomyColors.Surface2, 20f, 3f, AnatomyColors.LineStrong);
            var text = Text(back.rectTransform, "Value", "", new Rect(0, 0, LaneW, ChipH), 44f, AnatomyColors.Text, TextAlignmentOptions.Center, false);
            text.overflowMode = TextOverflowModes.Overflow;
            text.lineSpacing = -18f;
            text.margin = Vector4.zero;
            chips.Add(new Chip { Rect = back.rectTransform, Back = back, Dot = dot, Leader = leader, Text = text, Label = name, Get = get, BandOf = bandOf });
        }

        void ShowChips()
        {
            if (chipLayer == null) return;
            chipLayer.gameObject.SetActive(AnglesShown && Input.HasBody);
            UpdateChips();
        }

        void UpdateChips()
        {
            if (chipLayer == null || !chipLayer.gameObject.activeSelf) return;
            var p = Input;
            foreach (var chip in chips)
            {
                float v = chip.Get(p);
                bool valid = !float.IsNaN(v);
                chip.Rect.gameObject.SetActive(valid);
                chip.Dot.gameObject.SetActive(valid);
                chip.Leader.gameObject.SetActive(valid);
                if (!valid) continue;
                Band b = chip.BandOf(p);
                Color tone = AnatomyColors.Tone(b);
                chip.Dot.color = tone;
                chip.Back.BorderColor = b == Band.Neutral ? AnatomyColors.LineStrong : Color.Lerp(AnatomyColors.Surface2, tone, 0.45f);
                chip.Text.text = $"<color=#9AA9BA>{chip.Label}</color>\n<b><mspace=0.6em>{Mathf.RoundToInt(v)}</mspace>°</b>";
            }
        }

        void Update()
        {
            if (!built) return;
            Fit();
            if (Time.unscaledTime < fontCheckUntil) CheckFont();
            if (Time.unscaledTime - lastUpdate >= UpdateInterval) Refresh(false);
            cards.Tick(Input, demonstrating, Time.unscaledDeltaTime, Time.unscaledTimeAsDouble);
        }

        bool Demonstrating()
        {
            if (preview != null || reference == null) return false;
            var flow = HeatScene.Flow;
            return flow != null && flow.State == TrainingState.Demonstration && reference == flow.Demonstrator && HasReference;
        }

        // Reads the posture, works out the muscles and bands, and recolours
        public void Refresh(bool snap)
        {
            if (!built) return;
            lastUpdate = Time.unscaledTime;
            demonstrating = Demonstrating();
            if (preview == null)
            {
                if (demonstrating)
                {
                    // The demonstrator is its own guide, as on its heat map
                    input.Set(reference.Angles, reference.Angles, DemoCarrying());
                }
                else
                {
                    bool tracked = learner != null && learner.HasBody;
                    input.Set(tracked ? learner.Angles : null, HasReference ? reference.Angles : null, Holding());
                    if (!tracked) input.HasBody = false;
                }
            }
            var p = Input;
            model.Evaluate(p);
            Targets();
            float k = snap || colourSnap ? 1f : 1f - Mathf.Exp(-UpdateInterval / ColourEase);
            colourSnap = false;
            float change = 0f;
            for (int i = 0; i < shown.Length; i++)
            {
                Color c = Color.Lerp(shown[i], target[i], k);
                change = Mathf.Max(change, Mathf.Max(Mathf.Abs(c.r - pushed[i].r), Mathf.Abs(c.g - pushed[i].g)),
                    Mathf.Max(Mathf.Abs(c.b - pushed[i].b), Mathf.Abs(c.a - pushed[i].a)));
                shown[i] = c;
            }
            if (snap || change > 0.5f / 255f)
            {
                Array.Copy(shown, pushed, shown.Length);
                foreach (var f in skeletons) if (f.isActiveAndEnabled || snap) f.SetColours(shown);
                foreach (var f in muscles) if (f.isActiveAndEnabled || snap) f.SetColours(shown);
                foreach (var f in outlines) if (f.isActiveAndEnabled || snap) f.SetColours(shown);
            }
            cards.Refresh(p, demonstrating, snap, Time.unscaledTimeAsDouble);
            if (waiting != null) waiting.SetActive(!p.HasBody);
            if (demoChip != null) demoChip.SetActive(demonstrating);
            ShowChips();
        }

        // The target colour of every slot for the posture and the view
        void Targets()
        {
            bool both = mode == View.Both;
            target[AnatomySlots.Body] = WithAlpha(AnatomyColors.BodyBase, both ? 0f : 1f);
            target[AnatomySlots.Tissue] = WithAlpha(AnatomyColors.Tissue, both ? 0f : 1f);
            target[AnatomySlots.Separation] = WithAlpha(AnatomyColors.Separation, both ? 0.5f : 1f);
            target[AnatomySlots.Dark] = AnatomyColors.Separation;
            target[AnatomySlots.Bone] = AnatomyColors.Bone;
            target[AnatomySlots.BoneShade] = AnatomyColors.BoneShade;
            for (int side = 0; side < 3; side++)
            {
                for (int g = 0; g < MuscleModel.GroupCount; g++)
                {
                    float inv = model.Involvement[side, g];
                    Band band = model.Bands[side, g];
                    Color c = AnatomyColors.Muscle(inv, band);
                    bool resting = AnatomyColors.IsResting(inv, band);
                    bool driven = focus.HasValue && JointDrives(focus.Value, (MuscleGroup)g, side);
                    if (focus.HasValue && !driven) c = Color.Lerp(c, AnatomyColors.Surface, 0.6f);
                    target[AnatomySlots.Muscle((MuscleGroup)g, side)] = WithAlpha(c, both ? (resting ? 0.30f : 0.55f) : 1f);
                    target[AnatomySlots.Outline((MuscleGroup)g, side)] = WithAlpha(AnatomyColors.Accent, driven ? 1f : 0f);
                }
                for (int r = 0; r < MuscleModel.RegionCount; r++)
                {
                    Band band = model.RegionBands[side, r];
                    target[AnatomySlots.Region((BoneRegion)r, side)] = AnatomyColors.BoneTint(band);
                    target[AnatomySlots.Glow((BoneRegion)r, side)] = band == Band.Neutral ? WithAlpha(AnatomyColors.Tone(Band.Good), 0f) : WithAlpha(AnatomyColors.Tone(band), 0.35f);
                }
            }
        }

        static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        void ApplyMode()
        {
            foreach (var f in skeletons) f.gameObject.SetActive(mode != View.Muscles);
            foreach (var f in muscles) f.gameObject.SetActive(mode != View.Skeleton);
            foreach (var f in outlines) f.gameObject.SetActive(focus.HasValue && mode != View.Skeleton);
            PaintSwitch();
        }

        bool HasReference => reference != null && reference.isActiveAndEnabled && reference.HasBody;

        bool DemoCarrying()
        {
            if (reference == null) return false;
            if (demoCarryOf != reference)
            {
                demoCarryOf = reference;
                demoCarry = reference.GetComponentInChildren<DemoBoxCarry>(true);
            }
            return (demoCarry != null && demoCarry.isActiveAndEnabled && demoCarry.Carrying) || TrainingObjects.HeldBy(reference);
        }

        // Whether the learner holds the box
        bool Holding()
        {
            if (!boxSearched)
            {
                boxSearched = true;
                var b = FindFirstObjectByType<GrabbableBox>();
                if (b != null) box = b.GetComponent<XRGrabInteractable>();
            }
            return (box != null && box.isSelected) || TrainingObjects.LearnerHoldsBox;
        }

        // The learner's pose follows every frame, for FigurePoint
        void LateUpdate()
        {
            if (!built) return;
            Pose(learner != null && learner.HasBody ? learner : null, you);
        }

        // Canvas points of a figure's joints, or the rest pose when there is no figure
        void Pose(SkeletonView view, Vector2[] into)
        {
            for (int k = 0; k < KJ.Count; k++)
                into[k] = view == null ? Project(RestPosition(k), true) : Project(view.ViewPosition(k), view.Mirror);
        }

        static Vector3 RestPosition(int k)
        {
            float y = k == KJ.Head ? 1.65f : k == KJ.Neck ? 1.5f : k <= KJ.SpineShoulder ? 1.1f : 0.9f;
            return new Vector3(0f, y, 0f);
        }

        // Front view turned by TurnDegrees, so a forward bend leans the pose to the right
        public static Vector2 Project(Vector3 p, bool mirrored)
        {
            float x = mirrored ? p.x : -p.x;
            float t = TurnDegrees * Mathf.Deg2Rad;
            float across = x * Mathf.Cos(t) - p.z * Mathf.Sin(t);
            return new Vector2(CentreX + across * Scale, Mathf.Max(20f, FloorY - p.y * Scale));
        }

        // The layout keeps its proportions and is scaled to fit the canvas
        void Fit()
        {
            if (root == null) return;
            Rect a = area.rect;
            float s = Mathf.Min(a.width / DesignWidth, a.height / DesignHeight);
            if (s > 0f && Mathf.Abs(root.localScale.x - s) > 1e-5f) root.localScale = new Vector3(s, s, 1f);
        }

        // The view switch and the figures take the ray and the mouse
        void MakeTargetable()
        {
            var canvas = area.GetComponentInParent<Canvas>();
            if (canvas == null) return;
            var go = canvas.gameObject;
            if (go.GetComponent<GraphicRaycaster>() == null) go.AddComponent<GraphicRaycaster>();
            if (go.GetComponent<TrackedDeviceGraphicRaycaster>() == null) go.AddComponent<TrackedDeviceGraphicRaycaster>();
            if (canvas.worldCamera == null) canvas.worldCamera = Camera.main;
        }

        // The canvas's own background becomes the display's opaque frame
        void DarkenBackground()
        {
            var bg = area.Find("Background");
            if (bg != null && bg.TryGetComponent<Image>(out var img)) img.color = AnatomyColors.Backdrop;
        }

        TMP_FontAsset TabletFont()
        {
            var tablet = FindFirstObjectByType<TrainerTablet>();
            var t = tablet != null ? tablet.GetComponentInChildren<TMP_Text>(true) : null;
            return t != null ? t.font : null;
        }

        void CheckFont()
        {
            var f = TabletFont();
            if (f == null || f == font || (font != null && font == UiKit.Font)) return;
            font = f;
            foreach (var t in texts) if (t != null) t.font = f;
        }

        static RectTransform Rect(Transform parent, string name, Rect r)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(r.x, -r.y);
            rt.sizeDelta = new Vector2(r.width, r.height);
            return rt;
        }

        static ShapeGraphic Shape(Transform parent, string name, Rect r, Color fill, float radius, float border = 0f, Color? borderColour = null)
        {
            var g = Rect(parent, name, r).gameObject.AddComponent<ShapeGraphic>();
            g.Set(fill, radius, border, borderColour);
            g.raycastTarget = false;
            return g;
        }

        TMP_Text Text(Transform parent, string name, string text, Rect r, float size, Color colour, TextAlignmentOptions align, bool bold = false)
        {
            var t = Rect(parent, name, r).gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = colour;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            UiKit.RoomForLine(t, r.height);
            if (bold) t.fontStyle = FontStyles.Bold;
            texts.Add(t);
            return t;
        }
    }
}
