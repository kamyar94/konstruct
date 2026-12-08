using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The main menu's Status, Services view
    public sealed partial class MainMenu
    {
        sealed class ServiceRow
        {
            public TrackingHub.PartStatus Status;
            public UiShapes Icon;
            public TMP_Text Name, Carries, Detail;
            public string DetailFrom = "";
            public MiniChip Chip;
            public Button Toggle;
            public bool ToggleStops;
            public Color IconColour = new Color(0f, 0f, 0f, 0f);
        }

        readonly List<ServiceRow> serviceRows = new List<ServiceRow>();
        readonly List<Image> serviceBars = new List<Image>();
        RectTransform servicesPanel, summaryCard, listCard;
        TMP_Text runningCount, servicesSentence, confirmLine;
        Button startAllButton, stopAllButton, confirmStop, confirmCancel;
        float servicesAt, confirmUntil = -1f;
        const float SummaryH = 96f, ListTop = 112f, ServiceRowH = 68f, ListPadX = 20f, ListPadY = 2f;
        const float NameX = 56f, NameW = 268f, ChipW = 128f, ToggleW = 84f;

        public IReadOnlyList<(string key, string word, bool start, bool stop)> ServiceRows
        {
            get
            {
                var list = new List<(string, string, bool, bool)>();
                foreach (var r in serviceRows)
                {
                    bool on = r.Toggle.interactable;
                    list.Add((r.Status.Part.key, r.Chip.Word, on && !r.ToggleStops, on && r.ToggleStops));
                }
                return list;
            }
        }

        public string ServicesSentence => servicesSentence != null ? servicesSentence.text : "";
        public string RunningCount => runningCount != null ? runningCount.text : "";

        void BuildServices(RectTransform rt)
        {
            servicesPanel = rt;
            summaryCard = (RectTransform)UiKit.Card(rt, "Summary", Vector2.zero, new Vector2(BodyWidth, SummaryH), UiKit.Surface, 16f).transform;
            runningCount = UiKit.OneLine(summaryCard, "Running", "", new Vector2(22f, 18f), new Vector2(190f, 30f), 22f, UiKit.Text, true);
            startAllButton = UiKit.Button(summaryCard, "Start All", "Start all", new Vector2(BodyWidth - 22f - 120f, (SummaryH - 40f) / 2f), new Vector2(120f, 40f),
                UiVariant.Primary, StartAllServices, 14f, 10f);
            stopAllButton = UiKit.Button(summaryCard, "Stop All", "Stop all", Vector2.zero, new Vector2(100f, 40f), UiVariant.LinkDanger, AskStopAll, 14f, 10f);
            float stopW = FitButton(stopAllButton, 96f);
            float buttonsLeft = BodyWidth - 22f - 120f - 10f - stopW;
            ((RectTransform)stopAllButton.transform).anchoredPosition = new Vector2(buttonsLeft, -(SummaryH - 40f) / 2f);
            confirmCancel = UiKit.Button(summaryCard, "Cancel", "Cancel", Vector2.zero, new Vector2(96f, 40f), UiVariant.Link, () => confirmUntil = -1f, 14f, 10f);
            float cancelW = FitButton(confirmCancel, 90f);
            ((RectTransform)confirmCancel.transform).anchoredPosition = new Vector2(BodyWidth - 22f - cancelW, -(SummaryH - 40f) / 2f);
            confirmStop = UiKit.Button(summaryCard, "Stop", "Stop", Vector2.zero, new Vector2(84f, 40f), UiVariant.LinkDanger, StopAllServices, 14f, 10f);
            float confirmW = FitButton(confirmStop, 84f);
            float confirmX = BodyWidth - 22f - cancelW - 10f - confirmW;
            ((RectTransform)confirmStop.transform).anchoredPosition = new Vector2(confirmX, -(SummaryH - 40f) / 2f);
            confirmLine = UiKit.OneLine(summaryCard, "Confirm", "", new Vector2(confirmX - 12f - 180f, (SummaryH - 24f) / 2f), new Vector2(180f, 24f), 14f, UiKit.Text, true);
            confirmLine.alignment = TextAlignmentOptions.MidlineRight;
            float sentenceX = 22f + 190f + 24f;
            servicesSentence = UiKit.Paragraph(summaryCard, "Sentence", "", new Vector2(sentenceX, 22f), new Vector2(buttonsLeft - 24f - sentenceX, SummaryH - 44f), 15f, Text2);
            servicesSentence.lineSpacing = 0f;
            ShowConfirm(false);
            BuildServiceRows();
        }

        void BuildServiceRows()
        {
            var hub = tablet.Hub;
            if (hub == null || serviceRows.Count > 0) return;
            var parts = hub.Parts.Where(q => ServicePlan.Shown(q.Part.key)).ToList();
            int rows = Mathf.Min(parts.Count, Mathf.FloorToInt((BodyHeight - ListTop - 2f * ListPadY) / ServiceRowH));
            listCard = (RectTransform)UiKit.Card(servicesPanel, "Services", new Vector2(0f, ListTop), new Vector2(BodyWidth, rows * ServiceRowH + 2f * ListPadY), UiKit.Surface, 16f).transform;
            float w = BodyWidth - 2f * ListPadX;
            float toggleX = w - ToggleW, chipX = toggleX - 16f - ChipW, detailX = NameX + NameW + 16f;
            for (int i = 0; i < rows; i++)
            {
                var p = parts[i];
                var row = new ServiceRow { Status = p };
                var rt = UiKit.Rect(listCard, "Service " + p.Part.key, new Vector2(ListPadX, ListPadY + i * ServiceRowH), new Vector2(w, ServiceRowH));
                if (i > 0) UiKit.Block(rt, "Line", Vector2.zero, new Vector2(w, 1f), UiKit.Line, 0f);
                var tile = UiKit.Block(rt, "Icon Tile", new Vector2(0f, (ServiceRowH - 40f) / 2f), new Vector2(40f, 40f), UiKit.Surface3, 10f);
                row.Icon = UiKit.Shapes(tile.transform, "Icon", new Vector2(9f, 9f), new Vector2(22f, 22f));
                row.Name = UiKit.OneLine(rt, "Name", ServiceName(p.Part), new Vector2(NameX, 14f), new Vector2(NameW, 22f), 15f, UiKit.Text, true);
                row.Carries = UiKit.OneLine(rt, "Carries", ServiceCarries(p.Part.key), new Vector2(NameX, 38f), new Vector2(NameW, 16f), 12f, UiKit.Muted);
                row.Detail = UiKit.Paragraph(rt, "Detail", "", new Vector2(detailX, 15f), new Vector2(chipX - 16f - detailX, 38f), 13f, Text2);
                row.Detail.lineSpacing = 0f;
                row.Chip = new MiniChip(rt, "Chip", chipX, (ServiceRowH - MiniChip.Height) / 2f, false);
                var status = p;
                var r = row;
                row.Toggle = UiKit.Button(rt, "Toggle", "Start", new Vector2(toggleX, (ServiceRowH - 36f) / 2f), new Vector2(ToggleW, 36f), UiVariant.MenuSecondary,
                    () => { if (r.ToggleStops) tablet.Hub?.StopPart(status); else tablet.Hub?.StartPart(status); }, 13f, 10f);
                serviceRows.Add(row);
            }
            int n = serviceRows.Count;
            float bw = n == 0 ? 26f : Mathf.Min(26f, Mathf.Floor((190f - 4f * (n - 1)) / n));
            for (int i = 0; i < n; i++)
                serviceBars.Add(UiKit.Block(summaryCard, "Bar " + i, new Vector2(22f + i * (bw + 4f), 58f), new Vector2(bw, 8f), UiKit.LineStrong, 4f));
            Dress(listCard);
        }

        // The menu's names for the services
        public static string ServiceName(TrackingPart part)
        {
            switch (part.key)
            {
                case "skeletons": return "Skeleton service";
                default: return string.IsNullOrEmpty(part.name) ? part.key : part.name;
            }
        }

        // What each service carries, and where it runs
        public static string ServiceCarries(string key)
        {
            switch (key)
            {
                case "bridge": return "The Kinect's body and pictures · this laptop";
                case "cameras": return "The phones' pictures · this laptop";
                case "skeletons": return "Bodies from the cameras · PEQCUFA";
                case "devices": return "SteamVR's poses · this laptop";
                case "objects": return "Real objects' markers · this laptop";
                case "speech": return "The trainer's voice · PEQCUFA";
                case "steamvr": return "Headset, wands, base stations · this laptop";
                case "kinesync": return "The tracking in a browser · this laptop";
                default: return "";
            }
        }

        // The services' icons in a 22-unit box
        static void DrawServiceIcon(UiShapes g, string key, Color c)
        {
            g.Clear();
            switch (key)
            {
                case "bridge":      // the Kinect
                    g.Polyline(new[] { new Vector2(2f, 8f), new Vector2(20f, 8f), new Vector2(20f, 14f), new Vector2(2f, 14f), new Vector2(2f, 8f) }, 2f, c);
                    g.Disc(new Vector2(8f, 11f), 1.6f, c);
                    g.Line(new Vector2(11f, 14f), new Vector2(11f, 19f), 2f, c);
                    g.Line(new Vector2(7f, 19f), new Vector2(15f, 19f), 2f, c);
                    break;
                case "cameras":     // a phone
                    g.Polyline(new[] { new Vector2(6f, 2f), new Vector2(16f, 2f), new Vector2(16f, 20f), new Vector2(6f, 20f), new Vector2(6f, 2f) }, 2f, c);
                    g.Disc(new Vector2(11f, 17f), 1.4f, c);
                    break;
                case "skeletons":   // a figure
                    g.Ring(new Vector2(11f, 5f), 2.8f, 2f, c);
                    g.Line(new Vector2(11f, 8f), new Vector2(11f, 14f), 2f, c);
                    g.Line(new Vector2(11f, 14f), new Vector2(7f, 20f), 2f, c);
                    g.Line(new Vector2(11f, 14f), new Vector2(15f, 20f), 2f, c);
                    g.Line(new Vector2(6f, 10f), new Vector2(16f, 10f), 2f, c);
                    break;
                case "devices":     // the headset
                case "steamvr":
                    g.Line(new Vector2(3f, 11f), new Vector2(19f, 11f), 9f, c);
                    g.Disc(new Vector2(7.5f, 11f), 2.3f, UiKit.Surface3);
                    g.Disc(new Vector2(14.5f, 11f), 2.3f, UiKit.Surface3);
                    if (key == "steamvr") g.Line(new Vector2(11f, 2f), new Vector2(11f, 5f), 2f, c);
                    break;
                case "objects":     // a box
                    g.Polyline(new[] { new Vector2(4f, 8f), new Vector2(11f, 4f), new Vector2(18f, 8f), new Vector2(18f, 16f), new Vector2(11f, 20f), new Vector2(4f, 16f), new Vector2(4f, 8f) }, 2f, c);
                    g.Line(new Vector2(4f, 8f), new Vector2(11f, 12f), 2f, c);
                    g.Line(new Vector2(18f, 8f), new Vector2(11f, 12f), 2f, c);
                    g.Line(new Vector2(11f, 12f), new Vector2(11f, 20f), 2f, c);
                    break;
                case "speech":      // a speaker
                    g.Triangle(new Vector2(3f, 8f), new Vector2(3f, 14f), new Vector2(8f, 11f), c);
                    g.Triangle(new Vector2(6f, 11f), new Vector2(12f, 5f), new Vector2(12f, 17f), c);
                    g.Arc(new Vector2(12f, 11f), 5f, -50f, 50f, 2f, c);
                    g.Arc(new Vector2(12f, 11f), 8.5f, -45f, 45f, 2f, c);
                    break;
                default:            // a window
                    g.Polyline(new[] { new Vector2(2f, 4f), new Vector2(20f, 4f), new Vector2(20f, 18f), new Vector2(2f, 18f), new Vector2(2f, 4f) }, 2f, c);
                    g.Line(new Vector2(2f, 8f), new Vector2(20f, 8f), 2f, c);
                    break;
            }
            g.Commit();
        }

        static Color StateColour(TrackingHub.PartState s) =>
            s == TrackingHub.PartState.Running ? UiKit.Accent
            : s == TrackingHub.PartState.Starting || s == TrackingHub.PartState.Stopping ? UiKit.Caution
            : s == TrackingHub.PartState.NotAnswering ? UiKit.High
            : UiKit.Muted;

        void AskStopAll()
        {
            confirmUntil = Time.unscaledTime + 5f;
            servicesAt = 0f;
        }

        void StopAllServices()
        {
            confirmUntil = -1f;
            tablet.Hub?.StopAll();
            servicesAt = 0f;
        }

        void ShowConfirm(bool on)
        {
            confirmLine.gameObject.SetActive(on);
            confirmStop.gameObject.SetActive(on);
            confirmCancel.gameObject.SetActive(on);
            stopAllButton.gameObject.SetActive(!on);
            startAllButton.gameObject.SetActive(!on);
            servicesSentence.gameObject.SetActive(!on);
        }

        void TickServices()
        {
            if (servicesPanel == null || !servicesPanel.gameObject.activeInHierarchy) return;
            bool confirming = confirmUntil > Time.unscaledTime;
            if (confirmLine.gameObject.activeSelf != confirming) ShowConfirm(confirming);
            if (Time.unscaledTime < servicesAt) return;
            servicesAt = Time.unscaledTime + 0.5f;
            var hub = tablet.Hub;
            BuildServiceRows();
            if (hub == null)
            {
                runningCount.text = "";
                servicesSentence.text = "The services are not linked in this scene.";
                return;
            }
            var views = hub.ViewsAnswering ? hub.Views : null;
            var cams = hub.CameraState;
            var states = new List<(string key, TrackingHub.PartState state)>();
            int on = 0;
            for (int i = 0; i < serviceRows.Count; i++)
            {
                var row = serviceRows[i];
                var p = row.Status;
                var state = p.State;
                states.Add((p.Part.key, state));
                if (state == TrackingHub.PartState.Running || state == TrackingHub.PartState.NotAnswering || state == TrackingHub.PartState.Starting) on++;
                string detail = state == TrackingHub.PartState.Running ? TrainerTablet.PartDetail(p.Part.key, views, cams) : "";
                var d = ServicePlan.Describe(p.Part.key, state, p.Part.check, p.Note, detail);
                row.Chip.Set(d.Word, d.Tone);
                var colour = StateColour(state);
                if (colour != row.IconColour)
                {
                    row.IconColour = colour;
                    DrawServiceIcon(row.Icon, p.Part.key, colour);
                }
                string reason = UiCopy.MenuText(d.Reason);
                if (row.Detail.text != reason && row.DetailFrom != reason)
                {
                    row.DetailFrom = reason;
                    var dr = row.Detail.rectTransform;
                    reason = ShortEnough(row.Detail, reason, dr.sizeDelta.x, 38f);
                    row.Detail.text = reason;
                    float dh = reason.Length == 0 ? 18f : Mathf.Min(38f, Mathf.Ceil(row.Detail.GetPreferredValues(reason, dr.sizeDelta.x, 0f).y) + 1f);
                    dr.sizeDelta = new Vector2(dr.sizeDelta.x, dh);
                    dr.anchoredPosition = new Vector2(dr.anchoredPosition.x, -(ServiceRowH - dh) / 2f);
                }
                row.ToggleStops = d.CanStop || state == TrackingHub.PartState.Starting || state == TrackingHub.PartState.Stopping;
                UiKit.SetLabel(row.Toggle, row.ToggleStops ? "Stop" : "Start");
                row.Toggle.interactable = (d.CanStart || d.CanStop) && !(d.CanStart && hub.StartingAll);
                if (i < serviceBars.Count) serviceBars[i].color = state == TrackingHub.PartState.Stopped ? UiKit.LineStrong : UiKit.ToneColor(d.Tone);
            }
            runningCount.text = ServicePlan.CountLine(states);
            servicesSentence.text = hub.StartingAll ? StartingLine(hub.StartingStage) : ServicePlan.Sentence(states);
            var sr = servicesSentence.rectTransform;
            float sh = Mathf.Min(SummaryH - 20f, Mathf.Ceil(servicesSentence.GetPreferredValues(servicesSentence.text, sr.sizeDelta.x, 0f).y) + 1f);
            sr.sizeDelta = new Vector2(sr.sizeDelta.x, sh);
            sr.anchoredPosition = new Vector2(sr.anchoredPosition.x, -(SummaryH - sh) / 2f);
            bool anyStopped = states.Exists(s => s.state == TrackingHub.PartState.Stopped);
            bool startable = anyStopped && !hub.StartingAll;
            startAllButton.interactable = startable;
            UiKit.SetVariant(startAllButton, anyStopped ? UiVariant.Primary : UiVariant.Secondary);
            UiKit.SetLabel(startAllButton, hub.StartingAll ? "Starting" : "Start all");
            stopAllButton.interactable = on > 0;
            confirmLine.text = on == 1 ? "Stop 1 service?" : $"Stop {on} services?";
        }

        // A line that fits in the height at this width
        public static string ShortEnough(TMP_Text t, string s, float width, float height) =>
            ShortEnough(s, x => Mathf.Ceil(t.GetPreferredValues(x, width, 0f).y) + 1f <= height);

        // The same with a fit of its own
        public static string ShortEnough(string s, System.Func<string, bool> Fits)
        {
            if (string.IsNullOrEmpty(s) || Fits(s)) return s;
            foreach (string cut in new[] { ". ", "; ", ", " })
            {
                string x = s.TrimEnd('.');
                while (true)
                {
                    int at = x.LastIndexOf(cut, System.StringComparison.Ordinal);
                    if (at <= 0) break;
                    x = x.Substring(0, at);
                    if (Fits(x + ".")) return x + ".";
                }
            }
            return s;
        }

        static string StartingLine(int stage) =>
            stage < 0 ? "Looking at what runs…" : "Starting " + ServicePlan.StageName(stage) + "…";
    }
}
