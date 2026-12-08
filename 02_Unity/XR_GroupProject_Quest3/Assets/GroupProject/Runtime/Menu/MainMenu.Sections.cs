using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The main menu's Status, Room and Start VR pages, in the body's units
    public sealed partial class MainMenu
    {
        // Status

        sealed class CheckCard
        {
            public Image Border, Fill;
            public UiShapes Icon;
            public TMP_Text Name, Source, Line;
            public MiniChip Chip;
            public Button Action;
            public int Go;
            public bool Problem, Drawn;
        }

        // A card's action
        enum CardGo { Own, Services }

        UiShapes statusRing;
        TMP_Text ringCount, headline, heroSentence, checkedAt, checkedWord, checkedEvery;
        Button goTo;
        MenuStatus.Where goToSection;
        bool goToServices;
        readonly CheckCard[] cards = new CheckCard[6];
        float statusAt, cardW, cardH;

        static readonly string[] CardNames = { "Posture model", "Cameras", "Trainer's voice", "Listening", "Headset and wands", "Calibration" };
        static readonly string[] CardSources = { "Skeleton service, lab computer", "Kinect and phones", "Voice service", "Hands-free recording", "SteamVR", "Board, cameras and room" };
        static readonly string[] CardIcons = { "figure", "cameras", "speaker", "microphone", "wand", "grid" };
        static readonly string[] CardActions = { "Test with a picture", "Open Cameras", "Say a test line", "Test listening", "Open Room", "Calibrate" };
        // The service each card's check rests on
        static readonly string[] CardServices = { "skeletons", "cameras", "", "", "devices", "" };
        const float RingMiddle = 94f;

        void BuildStatus(RectTransform rt)
        {
            var hero = UiKit.Card(rt, "Hero", Vector2.zero, new Vector2(BodyWidth, 188f), UiKit.Surface, 16f).transform;
            statusRing = UiKit.Shapes(hero, "Ring", new Vector2(28f, RingMiddle - 54f), new Vector2(108f, 108f));
            ringCount = UiKit.OneLine(hero, "Count", "", new Vector2(28f, RingMiddle - 24f), new Vector2(108f, 30f), 22f, UiKit.Text, true);
            ringCount.alignment = TextAlignmentOptions.Center;
            var ready = UiKit.OneLine(hero, "Ready Word", "ready", new Vector2(28f, RingMiddle + 4f), new Vector2(108f, 18f), 12f, UiKit.Muted);
            ready.alignment = TextAlignmentOptions.Center;
            float wordsW = BodyWidth - 164f - 230f;
            headline = UiKit.OneLine(hero, "Headline", "", new Vector2(164f, 34f), new Vector2(wordsW, 30f), 22f, UiKit.Text, true);
            heroSentence = UiKit.Paragraph(hero, "Sentence", "", new Vector2(164f, 68f), new Vector2(wordsW, 44f), 15f, Text2);
            heroSentence.lineSpacing = 0f;
            goTo = UiKit.Button(hero, "Go To", "", new Vector2(164f, 124f), new Vector2(220f, 40f), UiVariant.Primary, GoToFix, 14f, 10f);
            goTo.GetComponent<UiSkin>().Text.margin = new Vector4(18f, 0f, 18f, 0f);
            checkedWord = UiKit.OneLine(hero, "Checked Word", "Last checked", new Vector2(BodyWidth - 228f, RingMiddle - 30f), new Vector2(200f, 16f), 12f, UiKit.Muted);
            checkedWord.alignment = TextAlignmentOptions.MidlineRight;
            checkedAt = UiKit.OneLine(hero, "Checked", "", new Vector2(BodyWidth - 228f, RingMiddle - 12f), new Vector2(200f, 24f), 18f, UiKit.Text, true);
            checkedAt.alignment = TextAlignmentOptions.MidlineRight;
            checkedEvery = UiKit.OneLine(hero, "Checked Every", "every second while open", new Vector2(BodyWidth - 228f, RingMiddle + 14f), new Vector2(200f, 16f), 12f, UiKit.Muted);
            checkedEvery.alignment = TextAlignmentOptions.MidlineRight;

            float w = (BodyWidth - 32f) / 3f, h = (BodyHeight - 204f - 16f) / 2f;
            cardW = w;
            cardH = h;
            for (int i = 0; i < 6; i++)
            {
                var at = new Vector2(i % 3 * (w + 16f), 204f + i / 3 * (h + 16f));
                var c = new CheckCard();
                c.Border = UiKit.Block(rt, CardNames[i], at, new Vector2(w, h), UiKit.Surface, 14f);
                c.Fill = UiKit.Block(c.Border.transform, "Fill", new Vector2(1f, 1f), new Vector2(w - 2f, h - 2f), UiKit.Surface, 13f);
                var tile = UiKit.Block(c.Border.transform, "Icon Tile", new Vector2(18f, 18f), new Vector2(40f, 40f), UiKit.Surface3, 12f);
                c.Icon = UiKit.Shapes(tile.transform, "Icon", new Vector2(8f, 8f), new Vector2(24f, 24f));
                c.Name = UiKit.Paragraph(c.Border.transform, "Name", CardNames[i], new Vector2(70f, 18f), new Vector2(w - 88f, 22f), 16f, UiKit.Text);
                c.Name.fontStyle = FontStyles.Bold;
                c.Name.lineSpacing = 0f;
                c.Source = UiKit.Paragraph(c.Border.transform, "Source", CardSources[i], new Vector2(70f, 42f), new Vector2(w - 88f, 16f), 12f, UiKit.Muted);
                c.Source.lineSpacing = 0f;
                c.Chip = new MiniChip(c.Border.transform, "Chip", w - 18f, 18f);
                c.Line = UiKit.Paragraph(c.Border.transform, "Line", "", new Vector2(18f, 76f), new Vector2(w - 36f, h - 76f - 62f), 14f, Text2);
                c.Line.lineSpacing = 0f;
                int index = i;
                c.Action = UiKit.Button(c.Border.transform, "Action", CardActions[i], new Vector2(18f, h - 18f - 34f), new Vector2(w - 36f, 34f), UiVariant.Link, () => CardAction(index), 13f, 10f);
                cards[i] = c;
                StyleAction(c, false);
                LayCard(c);
            }
        }

        // A fine card's action is a link at the bottom left
        void StyleAction(CheckCard c, bool problem)
        {
            var t = c.Action.GetComponent<UiSkin>().Text;
            t.margin = problem ? new Vector4(12f, 0f, 12f, 0f) : Vector4.zero;
            t.alignment = problem ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft;
            UiKit.SetVariant(c.Action, problem ? UiVariant.MenuSecondary : UiVariant.Link);
            FitButton(c.Action, problem ? 0f : 24f);
        }

        // A card's header
        void LayCard(CheckCard c)
        {
            float right = c.Chip.Shown ? c.Chip.Left - 10f : cardW - 18f;
            float colW = Mathf.Max(60f, right - 70f);
            // As tall as its lines, two at most
            float Height(TMP_Text t, float line) => Mathf.Min(2f * line + 6f, Mathf.Max(line, Mathf.Ceil(t.GetPreferredValues(t.text, colW, 0f).y) + 1f));
            float nameH = Height(c.Name, 20f);
            UiKit.Place(c.Name.rectTransform, new Vector2(70f, 18f), new Vector2(colW, nameH));
            float sourceTop = 18f + nameH + 3f;
            if (sourceTop >= 18f + MiniChip.Height + 2f) colW = cardW - 18f - 70f;
            float sourceH = Height(c.Source, 15f);
            UiKit.Place(c.Source.rectTransform, new Vector2(70f, sourceTop), new Vector2(colW, sourceH));
            float top = Mathf.Max(76f, sourceTop + sourceH + 14f);
            UiKit.Place(c.Line.rectTransform, new Vector2(18f, top), new Vector2(cardW - 36f, Mathf.Max(18f, cardH - top - 62f)));
        }

        // The system check's tests run from their cards
        void CardAction(int i)
        {
            if (cards[i].Go == (int)CardGo.Services)
            {
                OpenServices();
                return;
            }
            switch (i)
            {
                case 0: tablet.TestPosture(); break;
                case 1: Open(Section.Cameras); break;
                case 2: tablet.TestVoice(); break;
                case 3: tablet.TestListening(); break;
                case 4:
                    if (Quest) QuestTestCamera();
                    else Open(Section.Room);
                    break;
                default: Open(Section.Calibrate); break;
            }
            statusAt = 0f;
        }

        void GoToFix()
        {
            if (goToServices) OpenServices();
            else Open((Section)(int)goToSection);
        }

        // Whether a service is not running
        bool ServiceDown(string key)
        {
            var p = tablet.Hub != null && key.Length > 0 ? tablet.Hub.PartFor(key) : null;
            return p != null && (p.State == TrackingHub.PartState.Stopped || p.State == TrackingHub.PartState.NotAnswering);
        }

        // The six checks as their cards show them
        MenuStatus.Chip[] CheckVerdicts()
        {
            var verdicts = new MenuStatus.Chip[6];
            var posture = tablet.PostureCheck;
            verdicts[0] = new MenuStatus.Chip(posture.Chip, UiCopy.Clean(posture.Line ?? ""), posture.Chip == "Checking" ? UiTone.Resting : posture.Tone);
            verdicts[1] = chips[(int)Section.Cameras];
            var voice = tablet.VoiceCheckNow;
            verdicts[2] = new MenuStatus.Chip(voice.Chip, UiCopy.Clean(voice.Line ?? ""), voice.Tone);
            var listen = tablet.ListenCheckNow;
            verdicts[3] = new MenuStatus.Chip(listen.Chip, UiCopy.Clean(listen.Line ?? ""), listen.Tone);
            verdicts[4] = HeadsetCard();
            var cal = chips[(int)Section.Calibrate];
            verdicts[5] = new MenuStatus.Chip(cal.Word, CalibrationLine(), cal.Tone);
            QuestVerdicts(verdicts);
            for (int i = 0; i < 6; i++) verdicts[i].Line = UiCopy.MenuText(verdicts[i].Line ?? "");
            return verdicts;
        }

        // The calibration in one sentence
        string CalibrationLine()
        {
            if (wands.Running) return "Calibrating.";
            if (!calibratedEver) return "Not calibrated yet.";
            var vr = ServiceViews != null ? ServiceViews.vr_placement : null;
            if (tablet.RoomLinkNow != RoomLink.Current) return "The room moved since the last calibration.";
            if (vr != null && vr.BaseMoved) return UiCopy.MenuText(UiCopy.Clean(vr.bases_text));
            if (vr != null && vr.stale) return "A camera moved since the last calibration.";
            float cm = LastErrorCm;
            return float.IsNaN(cm) || cm <= 0f ? "Calibrated." : $"Calibrated, within about {cm.ToString("0.0", CultureInfo.InvariantCulture)} cm.";
        }

        MenuStatus.Chip[] drawnVerdicts;

        // The Status chip
        void SetStatusChip(MenuStatus.Chip[] verdicts, bool shown)
        {
            int problems = 0;
            foreach (var v in verdicts) if (v.Tone == UiTone.Caution || v.Tone == UiTone.High) problems++;
            var c = new MenuStatus.Chip(problems == 0 ? "Ready" : problems == 1 ? "1 to fix" : $"{problems} to fix",
                chips[(int)Section.Status].Line, problems == 0 ? UiTone.Safe : UiTone.Caution);
            c = QuestStatusChip(c);
            if (PreviewReady && !Quest) return;
            chips[(int)Section.Status] = c;
            if (shown && (int)Section.Status < nav.Count) nav[(int)Section.Status].Chip.Set(c.Word, c.Tone);
        }

        void TickStatus()
        {
            if (!OwnShowing(Section.Status, "Checks") || Time.unscaledTime < statusAt) return;
            statusAt = Time.unscaledTime + 1f;
            var verdicts = CheckVerdicts();
            drawnVerdicts = verdicts;
            SetStatusChip(verdicts, true);
            int ok = 0;
            for (int i = 0; i < 6; i++)
            {
                var v = verdicts[i];
                bool problem = v.Tone == UiTone.Caution || v.Tone == UiTone.High;
                if (v.Tone == UiTone.Safe) ok++;
                var c = cards[i];
                c.Border.color = problem ? UiKit.CautionBorder : UiKit.Surface;
                if (!c.Drawn || c.Problem != problem)
                {
                    MenuIcons.Draw(c.Icon, CardIcons[i], problem ? UiKit.Caution : UiKit.Accent);
                    c.Drawn = true;
                }
                c.Chip.Set(string.IsNullOrEmpty(v.Word) ? (v.Tone == UiTone.Safe ? "Ready" : "") : v.Word, v.Tone);
                if (c.Line.text != v.Line) c.Line.text = v.Line;
                int go = ServiceDown(CardServices[i]) ? (int)CardGo.Services : (int)CardGo.Own;
                string label = go == (int)CardGo.Services ? "Open Services" : CardActionWord(i);
                if (go != c.Go || problem != c.Problem || c.Action.GetComponent<UiSkin>().Text.text != label)
                {
                    c.Go = go;
                    c.Problem = problem;
                    UiKit.SetLabel(c.Action, label);
                    StyleAction(c, problem && !(Quest && i == 4 && go == (int)CardGo.Own));
                }
                string source = CardSourceWord(i);
                if (c.Source.text != source) c.Source.text = source;
                string name = CardNameWord(i);
                if (c.Name.text != name) c.Name.text = name;
                LayCard(c);
                if (i == 4) DrawQuestDots(c);
            }
            statusRing.Clear();
            statusRing.Ring(new Vector2(54f, 54f), 48f, 8f, UiKit.Line);
            if (ok > 0) statusRing.Arc(new Vector2(54f, 54f), 48f, 90f, 90f - 360f * ok / 6f, 8f, ok == 6 ? UiKit.Safe : UiKit.Caution);
            statusRing.Commit();
            ringCount.text = $"{ok} of 6";
            var first = readiness.Fixes != null && readiness.Fixes.Count > 0 ? readiness.Fixes[0] : default;
            bool required = readiness.Fixes != null && readiness.Fixes.Exists(f => f.Required);
            headline.text = readiness.Fixes == null || readiness.Fixes.Count == 0 ? "Ready" : required ? "Not ready" : "Almost ready";
            var stopped = new List<string>();
            if (tablet.Hub != null)
            {
                var states = new List<(string, TrackingHub.PartState)>();
                foreach (var p in tablet.Hub.Parts) if (ServicePlan.Shown(p.Part.key)) states.Add((p.Part.key, p.State));
                stopped = ServicePlan.RequiredStopped(states);
            }
            goToServices = stopped.Count > 0;
            if (goToServices)
            {
                headline.text = "Not ready";
                string who = ServicePlan.SentenceName(stopped[0]);
                heroSentence.text = char.ToUpperInvariant(who[0]) + who.Substring(1) + " is stopped. Start it, then check again.";
                UiKit.SetLabel(goTo, "Open Services");
                goTo.gameObject.SetActive(true);
            }
            else
            {
                heroSentence.text = first.Text == null ? "Everything the training needs is ready. Choose the trainee and the task, then start."
                    : first.Text + (first.Section == MenuStatus.Where.Calibrate && !first.Text.Contains("Calibrate") ? " Calibrate, then start." : "");
                goTo.gameObject.SetActive(first.Text != null);
                if (first.Text != null)
                {
                    goToSection = first.Section;
                    UiKit.SetLabel(goTo, "Go to " + SectionNames[(int)first.Section]);
                }
            }
            if (goTo.gameObject.activeSelf) FitButton(goTo);
            LayHero();
            checkedAt.text = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        }

        // The headline, the sentence and the button as one column centred on the ring
        void LayHero()
        {
            float wordsW = headline.rectTransform.sizeDelta.x;
            float sentenceH = Mathf.Max(18f, Mathf.Ceil(heroSentence.GetPreferredValues(heroSentence.text, wordsW, 0f).y) + 1f);
            bool button = goTo.gameObject.activeSelf;
            float total = 28f + 8f + sentenceH + (button ? 12f + 40f : 0f);
            float top = Mathf.Max(16f, RingMiddle - total / 2f);
            UiKit.Place(headline.rectTransform, new Vector2(164f, top), new Vector2(wordsW, 28f));
            UiKit.Place(heroSentence.rectTransform, new Vector2(164f, top + 36f), new Vector2(wordsW, sentenceH));
            ((RectTransform)goTo.transform).anchoredPosition = new Vector2(164f, -(top + 36f + sentenceH + 12f));
        }

        // Start all services
        void StartAllServices()
        {
            OpenServices();
            tablet.Hub?.StartAllInOrder();
        }

        MenuStatus.Chip HeadsetCard()
        {
            var reader = SteamVrReader.Active;
            if (reader == null || !reader.Answering) return new MenuStatus.Chip("Not seen", VrCalibration.ReaderMissing, UiTone.High);
            int bases = 0;
            bool hmd = false, left = false, right = false;
            if (reader.Latest(out var r) && r.Devices != null)
                foreach (var k in r.Devices.Keys)
                {
                    if (k.StartsWith("base", StringComparison.Ordinal)) bases++;
                    hmd |= k == "hmd";
                    left |= k == "left";
                    right |= k == "right";
                }
            var missing = new List<string>();
            if (!hmd) missing.Add("the headset");
            if (!left) missing.Add("the left wand");
            if (!right) missing.Add("the right wand");
            string by = bases == 1 ? "1 base station" : $"{bases} base stations";
            if (missing.Count == 0) return new MenuStatus.Chip("Tracked", $"Headset and both wands tracked by {by}.", UiTone.Safe);
            string list = string.Join(" and ", missing);
            return new MenuStatus.Chip("Not seen", char.ToUpperInvariant(list[0]) + list.Substring(1) + (missing.Count == 1 ? " is" : " are") + " not tracked: switch on, and keep in view of the base stations.", UiTone.Caution);
        }

        UiShapes topView;
        readonly List<TMP_Text> topLabels = new List<TMP_Text>();
        Transform topLabelParent;

        TMP_Text TopLabelAt(int i)
        {
            while (topLabels.Count <= i)
            {
                var t = UiKit.OneLine(topLabelParent, "Label " + topLabels.Count, "", Vector2.zero, new Vector2(TopLabelW, 16f), 12f, UiKit.Muted);
                t.gameObject.SetActive(false);
                topLabels.Add(t);
            }
            return topLabels[i];
        }
        TMP_Text boundaryLine, basesLine, spaceLine, floorLine, scaleLabel, roomEmpty;
        Button basesFix, roomServices;
        float roomAt;
        const float RoomCardW = 552f, RoomPad = 12f, TopW = RoomCardW - 2f * RoomPad, TopH = BodyHeight - 2f * RoomPad;
        const float TopLabelW = 220f;

        sealed class Fact
        {
            public RectTransform Card;
            public TMP_Text Line;
            public MiniChip Chip;
        }

        readonly List<Fact> facts = new List<Fact>();
        RectTransform roomAdvice;
        UiShapes adviceBorder;
        TMP_Text adviceLine;
        float factsX, factsW;

        void BuildRoom(RectTransform rt)
        {
            UiKit.Card(rt, "Room Card", Vector2.zero, new Vector2(RoomCardW, BodyHeight), UiKit.Surface, 16f);
            var viewCard = UiKit.Card(rt, "Top View", new Vector2(RoomPad, RoomPad), new Vector2(TopW, TopH), UiKit.Inset, 10f);
            viewCard.gameObject.AddComponent<RectMask2D>();
            var view = viewCard.transform;
            topView = UiKit.Shapes(view, "Drawing", Vector2.zero, new Vector2(TopW, TopH));
            topLabelParent = view;
            for (int i = 0; i < 14; i++) TopLabelAt(i).gameObject.SetActive(false);
            scaleLabel = UiKit.OneLine(view, "Scale", "1 m", Vector2.zero, new Vector2(40f, 16f), 12f, UiKit.Muted);
            roomEmpty = UiKit.OneLine(view, "Empty", "The room is drawn from the board once the cameras and the headset have read it.", new Vector2(0f, TopH / 2f - 30f), new Vector2(TopW, 22f), 15f, UiKit.Muted);
            roomEmptyVive = roomEmpty.text;
            roomEmpty.alignment = TextAlignmentOptions.Center;
            roomServices = UiKit.Button(view, "Open Services", "Open Services", Vector2.zero, new Vector2(140f, 34f), UiVariant.Link,
                OpenServices, 13f, 10f);
            float sw = FitButton(roomServices);
            ((RectTransform)roomServices.transform).anchoredPosition = new Vector2((TopW - sw) / 2f, -(TopH / 2f + 2f));

            factsX = RoomCardW + 18f;
            factsW = BodyWidth - factsX;
            boundaryLine = FactCard(rt, "Boundary");
            var bases = FactCard(rt, "Base stations");
            basesLine = bases;
            basesFix = UiKit.Button(bases.transform.parent, "Calibrate Again", "Calibrate again", new Vector2(18f, 0f), new Vector2(140f, 34f), UiVariant.MenuSecondary,
                () => Open(Section.Calibrate), 13f, 10f);
            FitButton(basesFix);
            basesFix.gameObject.SetActive(false);
            spaceLine = FactCard(rt, "Tracking space");
            floorLine = FactCard(rt, "Floor");
            roomAdvice = UiKit.Rect(rt, "Advice", Vector2.zero, new Vector2(factsW, 88f));
            adviceBorder = UiKit.Shapes(roomAdvice, "Border", Vector2.zero, new Vector2(factsW, 88f));
            UiKit.OneLine(roomAdvice, "Title", "Boundary wrong or moved?", new Vector2(18f, 16f), new Vector2(factsW - 36f, 22f), 16f, UiKit.Text, true);
            adviceLine = UiKit.Paragraph(roomAdvice, "Line", "Calibrate again: the board places everything.", new Vector2(18f, 44f), new Vector2(factsW - 36f, 20f), 14f, Text2);
            adviceLine.lineSpacing = 0f;
            LayFacts();
        }

        // A fact card
        TMP_Text FactCard(RectTransform rt, string name)
        {
            var card = UiKit.Card(rt, name, Vector2.zero, new Vector2(factsW, 92f), UiKit.Surface, 14f).transform;
            var title = UiKit.OneLine(card, "Title", name, new Vector2(18f, 16f), new Vector2(factsW - 36f, 22f), 16f, UiKit.Text, true);
            var chip = new MiniChip(card, "Chip", factsW - 16f, 15f);
            chip.Squeeze(title);
            var line = UiKit.Paragraph(card, "Line", "", new Vector2(18f, 46f), new Vector2(factsW - 36f, 40f), 14f, Text2);
            line.lineSpacing = 0f;
            facts.Add(new Fact { Card = (RectTransform)card, Line = line, Chip = chip });
            return line;
        }

        // The fact cards one under another, each as tall as its line, then the advice
        void LayFacts()
        {
            float y = 0f;
            foreach (var f in facts)
            {
                if (!f.Card.gameObject.activeSelf) continue;
                float lineH = Mathf.Max(18f, Mathf.Ceil(f.Line.GetPreferredValues(f.Line.text, factsW - 36f, 0f).y) + 1f);
                f.Line.rectTransform.sizeDelta = new Vector2(factsW - 36f, lineH);
                float h = 46f + lineH + 16f;
                if (f.Line == basesLine && basesFix.gameObject.activeSelf)
                {
                    ((RectTransform)basesFix.transform).anchoredPosition = new Vector2(18f, -h + 4f);
                    h += 34f + 12f;
                }
                f.Card.anchoredPosition = new Vector2(factsX, -y);
                f.Card.sizeDelta = new Vector2(factsW, h);
                y += h + 12f;
            }
            float adviceH = 44f + Mathf.Max(18f, Mathf.Ceil(adviceLine.GetPreferredValues(adviceLine.text, factsW - 36f, 0f).y) + 1f) + 16f;
            adviceLine.rectTransform.sizeDelta = new Vector2(factsW - 36f, adviceH - 60f);
            roomAdvice.anchoredPosition = new Vector2(factsX, -(y + 4f));
            roomAdvice.sizeDelta = new Vector2(factsW, adviceH);
            adviceBorder.rectTransform.sizeDelta = roomAdvice.sizeDelta;
            DashedBox(adviceBorder, UiKit.LineStrong);
        }

        static void DashedBox(UiShapes g, Color c, float radius = 14f, float dash = 4f, float gap = 3f)
        {
            g.Feather = 0.5f;
            var size = g.rectTransform.sizeDelta;
            var pts = new List<Vector2>();
            float w = size.x, h = size.y, r = Mathf.Min(radius, w / 2f, h / 2f);
            void Corner(float cx, float cy, float from)
            {
                for (int i = 0; i <= 6; i++)
                {
                    float a = (from + 90f * i / 6f) * Mathf.Deg2Rad;
                    pts.Add(new Vector2(cx + r * Mathf.Cos(a), cy + r * Mathf.Sin(a)));
                }
            }
            Corner(r + 0.5f, r + 0.5f, 180f);
            Corner(w - r - 0.5f, r + 0.5f, 270f);
            Corner(w - r - 0.5f, h - r - 0.5f, 0f);
            Corner(r + 0.5f, h - r - 0.5f, 90f);
            pts.Add(pts[0]);
            g.Clear();
            bool on = true;
            float left = dash;
            for (int i = 1; i < pts.Count; i++)
            {
                Vector2 a = pts[i - 1], b = pts[i];
                float len = (b - a).magnitude, at = 0f;
                while (at < len)
                {
                    float step = Mathf.Min(left, len - at);
                    Vector2 p0 = Vector2.Lerp(a, b, at / len), p1 = Vector2.Lerp(a, b, (at + step) / len);
                    if (on) g.Line(p0, p1, 1f, c, false);
                    at += step;
                    left -= step;
                    if (left <= 0f)
                    {
                        on = !on;
                        left = on ? dash : gap;
                    }
                }
            }
            g.Commit();
        }

        // For the tests' pictures
        public sealed class RoomPreview
        {
            public List<Vector3> Bounds;
            public List<(string name, Vector3 p, Vector3 forward)> Bases = new List<(string, Vector3, Vector3)>();
            public string MovedBase = "", BasesText = "";
            public float MovedCm = -1f;
            public List<(string name, Vector3 p)> Cameras = new List<(string, Vector3)>();
            public Vector3[] Board;
            public string BoardWhen = "";
            public List<Vector3> StandOutline;
            public string SpaceLine = "";
            public float FloorCm = float.NaN;
        }

        RoomPreview roomPreview;

        public void PreviewRoom(RoomPreview preview)
        {
            roomPreview = preview;
            roomAt = 0f;
        }

        void TickRoom()
        {
            var reader = SteamVrReader.Active;
            bool open = own.TryGetValue(Section.Room, out var panel) && panel.gameObject.activeInHierarchy;
            reader?.Want(this, Visible ? (open ? 5f : 2f) : 0f);
            if (!open || Time.unscaledTime < roomAt) return;
            roomAt = Time.unscaledTime + 0.5f;
            var pv = roomPreview;
            var vr = ServiceViews != null ? ServiceViews.vr_placement : null;
            bool answering = pv != null || (reader != null && reader.Answering);
            var bounds = pv != null ? pv.Bounds : answering ? reader.Bounds() : null;
            var bases = new List<(string name, Vector3 p, Vector3 forward)>();
            if (pv != null) bases.AddRange(pv.Bases);
            else if (answering && reader.Latest(out var r) && r.Devices != null)
                foreach (var kv in r.Devices)
                    if (kv.Key.StartsWith("base", StringComparison.Ordinal))
                        bases.Add((kv.Key, SteamVrSpace.ToTracking(kv.Value.P), SteamVrSpace.ToTracking(-SteamVrSpace.Rotate(kv.Value.R, Vector3.forward))));
            bool moved = pv != null ? pv.MovedBase.Length > 0 : vr != null && vr.BaseMoved;
            string movedName = pv != null ? pv.MovedBase : moved ? vr.base_moved ?? "" : "";
            float movedCm = pv != null ? pv.MovedCm : vr != null ? vr.base_moved_cm : -1f;
            string basesText = pv != null ? pv.BasesText : vr != null ? vr.bases_text : "";

            bool bounded = bounds != null && bounds.Count >= 3;
            if (!bounded) boundaryLine.text = !answering ? UiCopy.MenuText(VrCalibration.ReaderMissing) : "Set your boundary in the headset.";
            else
            {
                float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
                foreach (var p in bounds) { minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z); }
                boundaryLine.text = $"{bounds.Count} corners, the tape on the floor. Play area {(maxX - minX).ToString("0.0", CultureInfo.InvariantCulture)} by {(maxZ - minZ).ToString("0.0", CultureInfo.InvariantCulture)} m.";
            }
            basesLine.text = moved ? UiCopy.MenuText(UiCopy.Clean(basesText)) : bases.Count == 0 ? "None seen: switch them on and check their lights."
                : bases.Count == 2 ? "Both seen." : bases.Count == 1 ? "1 seen." : $"{bases.Count} seen.";
            if (!moved && pv == null && vr != null && !string.IsNullOrEmpty(vr.bases_text) && vr.bases_state == "same") basesLine.text = UiCopy.MenuText(UiCopy.Clean(vr.bases_text));
            basesFix.gameObject.SetActive(moved);
            var check = TrackingSpaceCheck.Active;
            bool spaceDone = pv != null ? pv.SpaceLine.Length > 0 : check != null && check.Done;
            bool spaceMatches = pv != null || (check != null && check.Matches);
            spaceLine.text = pv != null && spaceDone ? pv.SpaceLine
                : spaceDone && check.Line.Length > 0 ? UiCopy.MenuText(UiCopy.Clean(check.Line)) : "Checked when the headset is first tracked.";
            var fit = wands.Fit;
            float floorCm = pv != null ? pv.FloorCm : fit != null && fit.Ok && !float.IsNaN(fit.FloorY) ? Mathf.Abs(fit.FloorY) * 100f : float.NaN;
            bool floorKnown = !float.IsNaN(floorCm);
            floorLine.text = floorKnown
                ? $"The real floor is within {floorCm.ToString("0.0", CultureInfo.InvariantCulture)} cm of the board's."
                : "Set by the next calibration, from the board.";
            if (!Quest)
                for (int i = 0; i < facts.Count && i < 4; i++)
                {
                    var title = facts[i].Card.Find("Title").GetComponent<TMP_Text>();
                    if (title.text != ViveFactTitles[i]) title.text = ViveFactTitles[i];
                }
            facts[0].Chip.Set(bounded ? "Ready" : "Not seen", bounded ? UiTone.Safe : UiTone.Caution);
            facts[1].Chip.Set(moved ? "Moved" : bases.Count > 0 ? "Ready" : "Not seen", moved || bases.Count == 0 ? UiTone.Caution : UiTone.Safe);
            facts[2].Chip.Set(!spaceDone ? "Not checked" : spaceMatches ? "Ready" : "Off", !spaceDone ? UiTone.Resting : spaceMatches ? UiTone.Safe : UiTone.Caution);
            facts[3].Chip.Set(floorKnown ? "Ready" : "Not checked", floorKnown ? UiTone.Safe : UiTone.Resting);
            if (Quest) QuestRoomFacts();
            LayFacts();
            roomEmpty.gameObject.SetActive(!Quest && !answering);
            roomServices.gameObject.SetActive(!answering && ServiceDown("devices"));

            int cams0 = 0;
            var cams = new List<(string name, Vector3 p, bool placed)>();
            Vector3[] board = null;
            string boardWhen = "";
            List<Vector3> stand = null;
            if (pv != null)
            {
                foreach (var c in pv.Cameras) cams.Add((c.name, c.p, true));
                board = pv.Board;
                boardWhen = pv.BoardWhen;
                stand = pv.StandOutline;
            }
            else
            {
                var roomSpace = BoardRoomSpace();
                var kinect = KinectTwin.Active;
                if (kinect != null && kinect.Shown) cams.Add(("Kinect", RoomPoint(roomSpace, kinect.transform, kinect.Pose.position), kinect.Placed));
                var stands = CameraStands.Active;
                if (stands != null)
                    foreach (var st in stands.Stands)
                        if (st != null && st.Root != null && st.Root.gameObject.activeSelf && st.Place != null)
                            cams.Add((UiCopy.DeviceName(st.Place.Name), StandOnMap(roomSpace, st), !st.Dimmed));
                if (fit != null && fit.Ok && fit.Corners != null && fit.Corners.Length == 4)
                {
                    board = new Vector3[4];
                    for (int i = 0; i < 4; i++) board[i] = SteamVrSpace.ToTracking(fit.Corners[i]);
                    boardWhen = TrainerTablet.LastCalibrated.HasValue ? DayWord(TrainerTablet.LastCalibrated.Value) : "";
                }
                var origin = FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
                if (standMark == null && Time.unscaledTime >= standMarkLookAt)
                {
                    standMarkLookAt = Time.unscaledTime + 5f;
                    var found = GameObject.Find("Stand Mark");
                    if (found != null) standMark = found.transform;
                }
                if (origin != null && standMark != null)
                {
                    var space = origin.CameraFloorOffsetObject != null ? origin.CameraFloorOffsetObject.transform : origin.transform;
                    var mark = standMark;
                    stand = StandOutline(p => space.InverseTransformPoint(mark.TransformPoint(p)));
                }
            }
            if (Quest && pv == null)
            {
                float bw = WandBoardFit.Width, bl = WandBoardFit.Length;
                board = new[] { Vector3.zero, new Vector3(bw, 0f, 0f), new Vector3(bw, 0f, -bl), new Vector3(0f, 0f, -bl) };
                boardWhen = "";
                bounds = new List<Vector3>();
                foreach (var a in QuestSetup.TrainingArea) bounds.Add(new Vector3(a.x, 0f, a.y));
            }
            cams0 = cams.Count;
            DrawTopView(bounds, bases, movedName, movedCm, board, boardWhen, cams, stand);
            roomEmpty.gameObject.SetActive(Quest ? cams0 == 0 && !QuestRoomHasContent : !answering);
        }

        Transform standMark;
        float standMarkLookAt;

        // The STAND mark's tape
        public static List<Vector3> StandOutline(Func<Vector3, Vector3> toTracking)
        {
            Rect m = TrainingRoomLayout.StandMark;
            const float r = 0.05f;
            var pts = new List<Vector3>();
            void Corner(float cx, float cz, float from)
            {
                for (int i = 0; i <= 4; i++)
                {
                    float a = (from + 90f * i / 4f) * Mathf.Deg2Rad;
                    pts.Add(toTracking(new Vector3(cx + r * Mathf.Cos(a), 0f, cz + r * Mathf.Sin(a))));
                }
            }
            Corner(m.xMax - r, m.yMax - r, 0f);
            Corner(m.xMin + r, m.yMax - r, 90f);
            Corner(m.xMin + r, m.yMin + r, 180f);
            Corner(m.xMax - r, m.yMin + r, 270f);
            pts.Add(pts[0]);
            return pts;
        }

        static string DayWord(DateTime t)
        {
            if (t.Date == DateTime.Today) return "today";
            if (t.Date == DateTime.Today.AddDays(-1)) return "yesterday";
            return t.ToString("d MMM", CultureInfo.InvariantCulture);
        }

        public static readonly Color BaseFill = UiKit.Hex("#1A2129");

        // A camera from above
        public static readonly Color CameraFill = UiKit.Hex("#1A1F26");
        // The view wedges
        static readonly Color WedgeFill = UiKit.Hex("#13222B"), WedgeOverlap = UiKit.Hex("#18303B"), TapeWhite = UiKit.Hex("#EEF1F4");

        // A map label's backing
        static readonly Color LabelBacking = UiKit.Hex("#0C1117");

        public static List<Vector2> ClipConvex(List<Vector2> subject, List<Vector2> clip)
        {
            float area = 0f;
            for (int i = 0; i < clip.Count; i++)
            {
                Vector2 p = clip[i], q = clip[(i + 1) % clip.Count];
                area += p.x * q.y - q.x * p.y;
            }
            var output = new List<Vector2>(subject);
            for (int i = 0; i < clip.Count && output.Count > 0; i++)
            {
                Vector2 a = clip[i], b = clip[(i + 1) % clip.Count];
                bool Inside(Vector2 p)
                {
                    float c = (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
                    return area >= 0f ? c >= 0f : c <= 0f;
                }
                var input = output;
                output = new List<Vector2>();
                for (int k = 0; k < input.Count; k++)
                {
                    Vector2 p = input[k], q = input[(k + 1) % input.Count];
                    bool pIn = Inside(p), qIn = Inside(q);
                    if (pIn) output.Add(p);
                    if (pIn != qIn)
                    {
                        Vector2 r = q - p, e = b - a;
                        float d = r.x * e.y - r.y * e.x;
                        output.Add(Mathf.Abs(d) < 1e-6f ? p : p + r * (((a.x - p.x) * e.y - (a.y - p.y) * e.x) / d));
                    }
                }
            }
            return output;
        }

        static List<Vector2> RoundedBox(Vector2 c, float w, float h, float r)
        {
            var pts = new List<Vector2>();
            float hw = w / 2f - r, hh = h / 2f - r;
            void Corner(float cx, float cy, float from)
            {
                for (int i = 0; i <= 4; i++)
                {
                    float a = (from + 90f * i / 4f) * Mathf.Deg2Rad;
                    pts.Add(new Vector2(cx + r * Mathf.Cos(a), cy + r * Mathf.Sin(a)));
                }
            }
            Corner(c.x + hw, c.y + hh, 0f);
            Corner(c.x - hw, c.y + hh, 90f);
            Corner(c.x - hw, c.y - hh, 180f);
            Corner(c.x + hw, c.y - hh, 270f);
            pts.Add(pts[0]);
            return pts;
        }

        static void FillBox(UiShapes g, Vector2 c, float w, float h, float r, Color fill)
        {
            var loop = RoundedBox(c, w, h, r);
            for (int i = 0; i < loop.Count - 1; i++) g.Triangle(c, loop[i], loop[i + 1], fill);
        }

        public static void CameraBox(UiShapes g, Vector2 at, Color outline)
        {
            FillBox(g, at, 24f, 14f, 3f, CameraFill);
            g.Polyline(RoundedBox(at, 22f, 12f, 2f), 2f, outline);
        }

        public static void BaseDiamond(UiShapes g, Vector2 at, Color outline, float half = 9f)
        {
            g.Triangle(at + new Vector2(0f, -half), at + new Vector2(half, 0f), at + new Vector2(0f, half), BaseFill);
            g.Triangle(at + new Vector2(0f, -half), at + new Vector2(0f, half), at + new Vector2(-half, 0f), BaseFill);
            float h = half - 1.25f;
            g.Polyline(new List<Vector2> { at + new Vector2(0f, -h), at + new Vector2(h, 0f), at + new Vector2(0f, h), at + new Vector2(-h, 0f), at + new Vector2(0f, -h) }, 2.5f, outline);
        }

        void DrawTopView(List<Vector3> bounds, List<(string name, Vector3 p, Vector3 forward)> bases, string movedBase, float movedCm,
            Vector3[] board, string boardWhen, List<(string name, Vector3 p, bool placed)> cams, List<Vector3> stand)
        {
            var g = topView;
            g.Clear();
            var pts = new List<Vector2>();
            if (bounds != null) foreach (var p in bounds) pts.Add(new Vector2(p.x, p.z));
            foreach (var b in bases) pts.Add(new Vector2(b.p.x, b.p.z));
            foreach (var c in cams) pts.Add(new Vector2(c.p.x, c.p.z));
            if (Quest) AddQuestRoomPoints(pts);
            float s;
            Vector2 mid;
            if (pts.Count == 0)
            {
                s = 92f;
                mid = Vector2.zero;
            }
            else
            {
                Vector2 min = pts[0], max = pts[0];
                foreach (var p in pts) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
                s = Mathf.Min((TopW - 80f) / Mathf.Max(0.5f, max.x - min.x), (TopH - 32f - 80f) / Mathf.Max(0.5f, max.y - min.y));
                mid = (min + max) / 2f;
            }
            Vector2 centre = new Vector2(TopW / 2f, (TopH - 32f) / 2f);
            Vector2 At(float x, float z) => centre + new Vector2((x - mid.x) * s, -(z - mid.y) * s);
            int label = 0;
            var taken = new List<Rect>();
            var keyed = new List<string>();
            Rect Label(string text, Vector2 at, float gap, Color c, bool centred = false, bool bold = false)
            {
                var t = TopLabelAt(label++);
                t.gameObject.SetActive(true);
                t.text = text;
                t.color = c;
                t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
                UiKit.SemiBold(t);
                t.alignment = TextAlignmentOptions.MidlineLeft;
                var lines = text.Split('\n');
                float tw = 0f;
                foreach (var ln in lines) tw = Mathf.Max(tw, Mathf.Ceil(TextWidth(t, ln)) + 2f);
                tw = Mathf.Min(TopW - 16f, tw);
                float th = 16f * lines.Length;
                Vector2 place = centred ? new Vector2(at.x - tw / 2f, at.y) : new Vector2(at.x + gap, at.y - th / 2f);
                if (!centred)
                {
                    var clear = LabelPlacer.Place(taken, at, new Vector2(Mathf.Max(0f, gap - 4f), 4f), new Vector2(tw, th), 4f, new Rect(8f, 8f, TopW - 16f, TopH - 16f - 22f));
                    if (clear.HasValue) place = clear.Value.position;
                    else
                    {
                        keyed.Add(text.Replace("\n", ", "));
                        string number = keyed.Count.ToString(CultureInfo.InvariantCulture);
                        t.text = number;
                        tw = Mathf.Ceil(TextWidth(t, number)) + 4f;
                        th = 16f;
                        var spot = LabelPlacer.Place(taken, at, new Vector2(4f, 4f), new Vector2(tw, th), 2f, new Rect(8f, 8f, TopW - 16f, TopH - 16f - 22f));
                        place = spot.HasValue ? spot.Value.position : new Vector2(at.x + 6f, at.y - 8f);
                    }
                }
                place.x = Mathf.Clamp(place.x, 8f, TopW - 8f - tw);
                place.y = Mathf.Clamp(place.y, 8f, TopH - 8f - th);
                UiKit.Place(t.rectTransform, place, new Vector2(tw, th));
                var r = new Rect(place, new Vector2(tw, th));
                taken.Add(r);
                FillBox(g, r.center, r.width + 6f, r.height + 2f, 4f, LabelBacking);
                return r;
            }
            var fans = new List<List<Vector2>>();
            foreach (var b in bases)
            {
                Vector2 f = new Vector2(b.forward.x, -b.forward.z);
                if (f.sqrMagnitude <= 1e-4f) continue;
                float facing = Mathf.Atan2(f.y, f.x), reach = 3f * s;
                Vector2 at = At(b.p.x, b.p.z);
                var fan = new List<Vector2> { at };
                for (int k = 0; k <= 16; k++)
                {
                    float a = facing + (k / 16f * 2f - 1f) * 60f * Mathf.Deg2Rad;
                    fan.Add(at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * reach);
                    if (k > 0) g.Triangle(at, fan[fan.Count - 2], fan[fan.Count - 1], WedgeFill);
                }
                fans.Add(fan);
            }
            for (int i = 0; i < fans.Count; i++)
                for (int j = i + 1; j < fans.Count; j++)
                {
                    var both = ClipConvex(fans[i], fans[j]);
                    for (int k = 1; k + 1 < both.Count; k++) g.Triangle(both[0], both[k], both[k + 1], WedgeOverlap);
                }
            float x0 = mid.x - centre.x / s, x1 = mid.x + (TopW - centre.x) / s;
            float z0 = mid.y - (TopH - centre.y) / s, z1 = mid.y + centre.y / s;
            for (float gx = Mathf.Ceil(x0); gx <= x1; gx += 1f) g.Line(At(gx, z0), At(gx, z1), 1f, Grid, false);
            for (float gz = Mathf.Ceil(z0); gz <= z1; gz += 1f) g.Line(At(x0, gz), At(x1, gz), 1f, Grid, false);
            if (bounds != null && bounds.Count >= 3)
            {
                var loop = new List<Vector2>();
                foreach (var p in bounds) loop.Add(At(p.x, p.z));
                loop.Add(loop[0]);
                g.Polyline(loop, 3f, HiVis);
                foreach (var p in bounds) g.Disc(At(p.x, p.z), 4f, HiVis);
            }
            if (board != null && board.Length == 4)
            {
                Vector2 top = new Vector2(float.MaxValue, float.MaxValue), sum = Vector2.zero;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 a = board[i], b = board[(i + 1) % 4];
                    for (float t = 0f; t < 1f; t += 0.2f) g.Line(At(Mathf.Lerp(a.x, b.x, t), Mathf.Lerp(a.z, b.z, t)), At(Mathf.Lerp(a.x, b.x, t + 0.1f), Mathf.Lerp(a.z, b.z, t + 0.1f)), 2f, UiKit.Muted, false);
                    Vector2 q = At(a.x, a.z);
                    sum += q;
                    if (q.y < top.y) top = q;
                }
                Vector2 middle = sum / 4f;
                Label(boardWhen.Length > 0 ? "Board, " + boardWhen : "Board", new Vector2(middle.x, top.y - 20f), 0f, UiKit.Muted, true);
            }
            if (stand != null && stand.Count >= 3)
            {
                var tape = new List<Vector2>();
                float lowest = float.MinValue, sumX = 0f;
                foreach (var p in stand)
                {
                    var q = At(p.x, p.z);
                    tape.Add(q);
                    lowest = Mathf.Max(lowest, q.y);
                    sumX += q.x;
                }
                g.Polyline(tape, 2f, TapeWhite);
                Label("STAND", new Vector2(sumX / tape.Count, lowest + 6f), 0f, TapeWhite, true, true);
            }
            var named = new List<RoomName>();
            foreach (var c in cams)
            {
                Vector2 at = At(c.p.x, c.p.z);
                CameraBox(g, at, c.placed ? HiVis : UiKit.Faint);
                named.Add(new RoomName(c.name, at, 16f, false));
            }
            foreach (var b in bases)
            {
                bool moved = movedBase.Length > 0 && b.name == movedBase;
                Vector2 at = At(b.p.x, b.p.z);
                BaseDiamond(g, at, moved ? UiKit.Caution : UiKit.Safe);
                string far = moved && movedCm > 0f ? " · moved " + Mathf.Max(1, Mathf.RoundToInt(movedCm)).ToString(CultureInfo.InvariantCulture) + " cm" : moved ? " · moved" : "";
                named.Add(new RoomName(UiCopy.DeviceName(b.name.Replace("base", "Base station ")) + far, at, 14f, moved));
            }
            foreach (var grp in RoomName.Group(named, ShareUnits))
            {
                bool one = grp.Count == 1;
                var lines = grp.ConvertAll(n => n.Moved && !one ? "<b>" + UiKit.Tinted(n.Text, UiKit.Caution) + "</b>" : n.Text);
                Label(string.Join("\n", lines), grp[0].At, grp[0].Gap, one && grp[0].Moved ? UiKit.Caution : UiKit.Muted, false, one && grp[0].Moved);
            }
            if (keyed.Count > 0)
            {
                var k = TopLabelAt(label++);
                k.gameObject.SetActive(true);
                var parts = new List<string>();
                for (int i = 0; i < keyed.Count; i++) parts.Add((i + 1).ToString(CultureInfo.InvariantCulture) + " " + keyed[i]);
                k.text = string.Join(" · ", parts);
                k.color = UiKit.Muted;
                k.alignment = TextAlignmentOptions.MidlineRight;
                UiKit.Place(k.rectTransform, new Vector2(TopW * 0.4f, TopH - 30f), new Vector2(TopW * 0.6f - 8f, 16f));
            }
            for (int i = label; i < topLabels.Count; i++) topLabels[i].gameObject.SetActive(false);
            float bar = Mathf.Min(s, TopW - 80f);
            Vector2 b0 = new Vector2(20f, TopH - 22f);
            g.Line(b0, b0 + new Vector2(bar, 0f), 1.5f, UiKit.Muted);
            g.Line(b0 + new Vector2(0f, -4f), b0 + new Vector2(0f, 4f), 1.5f, UiKit.Muted);
            g.Line(b0 + new Vector2(bar, -4f), b0 + new Vector2(bar, 4f), 1.5f, UiKit.Muted);
            scaleLabel.alignment = TextAlignmentOptions.Center;
            UiKit.Place(scaleLabel.rectTransform, b0 + new Vector2(bar / 2f - 20f, -22f), new Vector2(40f, 16f));
            if (Quest) DrawQuestRoom(g, (x, z) => At(x, z), (t, p) => Label(t, p, 0f, UiKit.Safe, true), (t, p) => Label(t, p, 0f, UiKit.Muted, true));
            g.Commit();
        }

        TMP_Text startNotReady;
        readonly List<Pill> startPills = new List<Pill>();
        Button startGo;
        float startAt;

        // A summary pill of the Start VR board: dot, name and value
        sealed class Pill
        {
            public const float Height = 34f;
            public RectTransform Root;
            public UiShapes Dot;
            public TMP_Text Name, Value;

            public Pill(Transform parent, string name)
            {
                var card = UiKit.Card(parent, name, Vector2.zero, new Vector2(120f, Height), UiKit.Surface2, Height / 2f, UiKit.Line, 1f);
                Root = card.rectTransform;
                Dot = UiKit.Shapes(Root, "Dot", new Vector2(14f, (Height - 8f) / 2f), new Vector2(8f, 8f));
                Dot.Feather = 0.5f;
                Name = UiKit.OneLine(Root, "Name", "", new Vector2(30f, 0f), new Vector2(60f, Height), 13f, Text2);
                UiKit.SemiBold(Name);
                Value = UiKit.OneLine(Root, "Value", "", new Vector2(90f, 0f), new Vector2(40f, Height), 13f, UiKit.Text, true);
                Name.overflowMode = Value.overflowMode = TextOverflowModes.Overflow;
            }

            public void Set(string name, string value, Color dot)
            {
                Name.text = name;
                Value.text = value;
                MainMenu.Dot(Dot, dot);
                float nw = Mathf.Ceil(TextWidth(Name, name)) + 1f, vw = value.Length > 0 ? Mathf.Ceil(TextWidth(Value, value)) + 1f : 0f;
                Name.rectTransform.sizeDelta = new Vector2(nw, Height);
                Value.rectTransform.anchoredPosition = new Vector2(30f + nw + 8f, 0f);
                Value.rectTransform.sizeDelta = new Vector2(vw, Height);
                Root.sizeDelta = new Vector2(30f + nw + (vw > 0f ? 8f + vw : 0f) + 14f, Height);
            }
        }

        // Pills laid in centred rows inside width, from y
        static float LayPills(List<Pill> pills, float x, float y, float width, float gap = 8f)
        {
            var rows = new List<List<Pill>>();
            float cx = 0f;
            foreach (var p in pills)
            {
                if (!p.Root.gameObject.activeSelf) continue;
                float w = Mathf.Min(p.Root.sizeDelta.x, width);
                if (rows.Count == 0 || (cx > 0f && cx + w > width))
                {
                    rows.Add(new List<Pill>());
                    cx = 0f;
                }
                rows[rows.Count - 1].Add(p);
                cx += w + gap;
            }
            float cy = y;
            foreach (var row in rows)
            {
                float rowW = -gap;
                foreach (var p in row) rowW += Mathf.Min(p.Root.sizeDelta.x, width) + gap;
                float px = x + (width - rowW) / 2f;
                foreach (var p in row)
                {
                    float w = Mathf.Min(p.Root.sizeDelta.x, width);
                    p.Root.anchoredPosition = new Vector2(px, -cy);
                    p.Root.sizeDelta = new Vector2(w, Pill.Height);
                    px += w + gap;
                }
                cy += Pill.Height + gap;
            }
            return rows.Count == 0 ? 0f : cy - gap - y;
        }

        // A row of what is left before the headset: caution dot, line and link to its section
        sealed class FixRow
        {
            public RectTransform Root;
            public TMP_Text Line;
            public Button Link;
            public MenuStatus.Where Where;
        }

        readonly List<FixRow> fixRows = new List<FixRow>();
        RectTransform startHero, startHeadset;
        TMP_Text startTitle, startLine;
        const int FixRowsShown = 5;
        const float FixRowW = 600f, FixRowH = 30f, StepCardH = 82f;

        // Room
        public const float ShareUnits = 24f;

        // A name on the Room drawing, and the groups of names whose things are closer than a distance
        public struct RoomName
        {
            public string Text;
            public Vector2 At;
            public float Gap;
            public bool Moved;
            public RoomName(string text, Vector2 at, float gap, bool moved) { Text = text; At = at; Gap = gap; Moved = moved; }

            public static List<List<RoomName>> Group(IList<RoomName> names, float within)
            {
                var groups = new List<List<RoomName>>();
                foreach (var n in names)
                {
                    var g = groups.Find(x => x.Exists(m => (m.At - n.At).magnitude < within));
                    if (g != null) g.Add(n);
                    else groups.Add(new List<RoomName> { n });
                }
                return groups;
            }
        }

        void BuildStart(RectTransform rt)
        {
            startHero = (RectTransform)UiKit.Card(rt, "Hero", Vector2.zero, new Vector2(BodyWidth, BodyHeight - StepCardH - 16f), UiKit.Surface, 16f).transform;
            var hero = startHero;
            float heroW = BodyWidth;
            startHeadset = (RectTransform)UiKit.Shapes(hero, "Headset", new Vector2((heroW - 256f) / 2f, 0f), new Vector2(256f, 148f)).transform;
            DrawHeadset(startHeadset.GetComponent<UiShapes>());
            startTitle = UiKit.OneLine(hero, "Title", "Put on the headset", Vector2.zero, new Vector2(heroW - 80f, 40f), 32f, UiKit.Text, true);
            startTitle.alignment = TextAlignmentOptions.Center;
            startLine = UiKit.Paragraph(hero, "Line", "The trainer opens in the headset at the STAND mark. Back to setup on the tablet, or on this window, returns here.",
                Vector2.zero, new Vector2(540f, 44f), 15f, Text2, TextAlignmentOptions.Top);
            startLine.alignment = TextAlignmentOptions.Center;
            startLine.lineSpacing = 0f;
            for (int i = 0; i < 6; i++) startPills.Add(new Pill(hero, "Summary " + i));
            for (int i = 0; i < FixRowsShown; i++)
            {
                var row = new FixRow { Root = UiKit.Rect(hero, "Left " + i, Vector2.zero, new Vector2(FixRowW, FixRowH)) };
                var dot = UiKit.Shapes(row.Root, "Dot", new Vector2(0f, (FixRowH - 8f) / 2f), new Vector2(8f, 8f));
                dot.Feather = 0.5f;
                Dot(dot, UiKit.Caution);
                row.Line = UiKit.OneLine(row.Root, "Line", "", new Vector2(18f, 0f), new Vector2(FixRowW - 18f - 130f, FixRowH), 13f, Text2);
                var r = row;
                row.Link = UiKit.Button(row.Root, "Open", "Open", new Vector2(FixRowW - 120f, (FixRowH - 28f) / 2f), new Vector2(120f, 28f), UiVariant.Link,
                    () => Open((Section)(int)r.Where), 13f, 8f);
                var lt = row.Link.GetComponent<UiSkin>().Text;
                lt.margin = Vector4.zero;
                lt.alignment = TextAlignmentOptions.MidlineRight;
                row.Root.gameObject.SetActive(false);
                fixRows.Add(row);
            }
            startGo = UiKit.Button(hero, "Start", "Start VR", Vector2.zero, new Vector2(300f, 58f), UiVariant.Primary, StartGoPressed, 17f, 14f);
            // Start page for the Quest
            BuildQuestStart(hero);
            startNotReady = UiKit.OneLine(hero, "Not Ready", "", Vector2.zero, new Vector2(heroW - 80f, 20f), 13f, UiKit.Muted);
            startNotReady.alignment = TextAlignmentOptions.Center;

            string[] steps =
            {
                "This window shows “In the headset” and stays open.", "Put on the headset. Point and press, or pinch; or look at a button for 3 s, or say its word.",
                "Back here any time: Back to setup on the tablet or on this window.",
            };
            float w = (BodyWidth - 32f) / 3f;
            for (int i = 0; i < 3; i++)
            {
                var card = UiKit.Card(rt, "Step " + (i + 1), new Vector2(i * (w + 16f), BodyHeight - StepCardH), new Vector2(w, StepCardH), UiKit.Surface, 16f).transform;
                UiKit.Block(card, "Number", new Vector2(14f, (StepCardH - 28f) / 2f), new Vector2(28f, 28f), UiKit.Surface3, 14f);
                var n = UiKit.OneLine(card, "Digit", (i + 1).ToString(CultureInfo.InvariantCulture), new Vector2(14f, (StepCardH - 28f) / 2f), new Vector2(28f, 28f), 13f, UiKit.Text, true);
                n.alignment = TextAlignmentOptions.Center;
                var line = UiKit.Paragraph(card, "Line", steps[i], new Vector2(54f, 10f), new Vector2(w - 54f - 14f, StepCardH - 20f), 13f, Text2, TextAlignmentOptions.MidlineLeft);
                line.lineSpacing = 0f;
                stepCards.Add((RectTransform)card);
            }
            BuildQuestStart(rt, hero);
        }

        void TickStart()
        {
            if (!own.TryGetValue(Section.Start, out var panel) || !panel.gameObject.activeInHierarchy || Time.unscaledTime < startAt) return;
            startAt = Time.unscaledTime + 0.5f;
            TickQuestStart();
            void Item(int i, string name, MenuStatus.Chip c)
            {
                var col = c.Tone == UiTone.Resting ? UiKit.Muted : c.Tone == UiTone.High ? UiKit.Caution : UiKit.ToneColor(c.Tone);
                startPills[i].Set(name, string.IsNullOrEmpty(c.Word) ? "–" : c.Word, col);
            }
            Item(0, "Status", chips[(int)Section.Status]);
            Item(1, "Room", chips[(int)Section.Room]);
            Item(2, "Cameras", chips[(int)Section.Cameras]);
            Item(3, "Calibrated", QuestStartCalibrated(chips[(int)Section.Calibrate]));
            var place = chips[(int)Section.Place];
            if (string.IsNullOrEmpty(place.Word)) Item(4, "Real objects", chips[(int)Section.Objects]);
            else startPills[4].Set(placeName, place.Word == "Kept" ? "kept" : "to place", place.Word == "Kept" ? UiKit.Safe : UiKit.Caution);
            var flow = tablet.Flow;
            string who = flow != null && flow.Trainee != null ? flow.Trainee.name : "";
            string rest = who.Length == 0 ? "No trainee chosen" : (chosenTask.Length > 0 ? chosenTask : "No task yet") + " · " + (teachMode ? "Teach" : "Learn");
            startPills[5].Set(who.Length > 0 ? who : "Trainee", rest, UiKit.AccentHover);

            var fixes = readiness.Fixes ?? new List<MenuStatus.Fix>();
            for (int i = 0; i < fixRows.Count; i++)
            {
                var row = fixRows[i];
                bool show = i < fixes.Count;
                if (row.Root.gameObject.activeSelf != show) row.Root.gameObject.SetActive(show);
                if (!show) continue;
                bool more = i == fixRows.Count - 1 && fixes.Count > fixRows.Count;
                row.Where = fixes[i].Section;
                string text = more ? $"And {fixes.Count - i} more." : UiCopy.MenuText(fixes[i].Text);
                if (row.Line.text != text) row.Line.text = text;
                row.Link.gameObject.SetActive(!more);
                UiKit.SetLabel(row.Link, "Open " + SectionNames[(int)fixes[i].Section]);
            }
            float linkW = 0f;
            foreach (var row in fixRows) if (row.Root.gameObject.activeSelf && row.Link.gameObject.activeSelf) linkW = Mathf.Max(linkW, FitButton(row.Link));
            foreach (var row in fixRows)
            {
                var lr = (RectTransform)row.Link.transform;
                lr.sizeDelta = new Vector2(linkW, lr.sizeDelta.y);
                lr.anchoredPosition = new Vector2(FixRowW - linkW, lr.anchoredPosition.y);
                row.Line.rectTransform.sizeDelta = new Vector2(FixRowW - 18f - linkW - 12f, FixRowH);
            }
            UiKit.SetLabel(startGo, readiness.Ready ? "Start VR" : "Start anyway");
            UiKit.SetVariant(startGo, readiness.Ready ? UiVariant.Primary : UiVariant.MenuSecondary);
            FillQuestStart();
            startNotReady.text = readiness.Ready ? (Quest ? QuestStartNote : "") : StartNotReadyLine();
            LayStart(Mathf.Min(fixes.Count, fixRows.Count));
        }

        // The hero's column, centred top to bottom
        void LayStart(int rows)
        {
            float heroW = startHero.sizeDelta.x, heroH = startHero.sizeDelta.y;
            float lineH = Mathf.Max(20f, Mathf.Ceil(startLine.GetPreferredValues(startLine.text, 540f, 0f).y) + 1f);
            float pillsH = LayPills(startPills, 40f, 0f, heroW - 80f);
            float fixesH = rows > 0 ? rows * (FixRowH + 4f) - 4f : 0f;
            bool note = startNotReady.text.Length > 0;
            float rest = 14f + 40f + 8f + lineH + 16f + pillsH + (rows > 0 ? 18f + fixesH : 0f) + 20f + 58f + (note ? 10f + 20f : 0f) + (Quest ? StartModeExtraH : 0f);
            float headH = Mathf.Clamp(heroH - 24f - rest, 72f, 148f);
            if (Mathf.Abs(startHeadset.sizeDelta.y - headH) > 0.5f)
            {
                startHeadset.sizeDelta = new Vector2(256f * headH / 148f, headH);
                DrawHeadset(startHeadset.GetComponent<UiShapes>());
            }
            float headTop = headH * 27f / 150f;
            float total = headH - headTop + rest;
            float y = Mathf.Max(Mathf.Max(12f, headTop), (heroH - total) / 2f) - headTop;
            startHeadset.anchoredPosition = new Vector2((heroW - startHeadset.sizeDelta.x) / 2f, -y);
            y += headH + 14f;
            UiKit.Place(startTitle.rectTransform, new Vector2(40f, y), new Vector2(heroW - 80f, 40f));
            y += 40f + 8f;
            UiKit.Place(startLine.rectTransform, new Vector2((heroW - 540f) / 2f, y), new Vector2(540f, lineH));
            y += lineH + 16f;
            LayPills(startPills, 40f, y, heroW - 80f);
            y += pillsH;
            if (rows > 0)
            {
                y += 18f;
                for (int i = 0; i < rows; i++)
                {
                    fixRows[i].Root.anchoredPosition = new Vector2((heroW - FixRowW) / 2f, -y);
                    y += FixRowH + 4f;
                }
                y -= 4f;
            }
            y += 20f;
            ((RectTransform)startGo.transform).anchoredPosition = new Vector2((heroW - 300f) / 2f, -y);
            float questLines = LayQuestStart(heroW, y);
            y += 58f + 10f + questLines;
            UiKit.Place(startNotReady.rectTransform, new Vector2(40f, y), new Vector2(heroW - 80f, 20f));
        }
    }
}
