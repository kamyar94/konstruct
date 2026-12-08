using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The trainee's profile on the tablet
    public sealed partial class TrainerTablet
    {
        public const string NewTraineeLabel = "New trainee", NamePlaceholder = "Type the trainee's name", RecordPlaceholder = "Type a name for this record";
        const float RowPitch = 100f, SessionPitch = 90f, RowHeight = 88f, SessionHeight = 80f;
        public const float DotsLeft = 904f - 12f - RowMenu.DotsSize;
        static readonly Vector2 NameFieldAt = new Vector2(48f, 536f);
        // The trainees list
        const float TraineeListTop = 124f, TraineeListHeight = 4f * RowPitch - 12f, NewTraineeTop = 648f,
            TraineeListRoom = NewTraineeTop - 16f - TraineeListTop, HistoryListHeight = 390f;
        const int TrendSessions = 12;

        sealed class TraineeRow
        {
            public Button Row, Dots;
            public TMP_Text Name, Meta, Letter;
        }

        sealed class SessionRow
        {
            public RectTransform Root;
            public TMP_Text When, Meta, Peak;
            public Button Watch, Dots;
        }

        readonly List<TraineeRow> traineeRows = new List<TraineeRow>();
        List<TraineeProfile> trainees = new List<TraineeProfile>();
        TraineeProfile chosenTrainee, renaming;
        RectTransform traineeContent;
        ScrollRect traineeScroll;
        TMP_Text traineesEmpty;
        TMP_InputField traineeName;
        Button newTrainee;
        RowMenu traineeMenu;
        // History
        readonly List<SessionRow> sessionRows = new List<SessionRow>();
        List<ProfileSession> historySessions = new List<ProfileSession>();
        TraineeProfile historyOf;
        ProfileSession renamingRecord;
        TMP_Text historyHeader, trendLabel, trendLimit, historyEmpty;
        TMP_InputField recordName;
        UiShapes trendGraph;
        RectTransform historyContent;
        ScrollRect historyScroll;
        RowMenu historyMenu;

        public TraineeProfile ChosenTrainee => chosenTrainee;
        public IReadOnlyList<TraineeProfile> TraineesShown => trainees;
        public IReadOnlyList<ProfileSession> HistoryShown => historySessions;
        public RowMenu TraineeMenu => traineeMenu;
        public RowMenu HistoryMenu => historyMenu;
        public RowMenu TaskMenu => taskMenu;

        void BuildTrainees()
        {
            var rt = NewPage(Page.Trainees, "Who is training?", "Back", () => Show(Page.Home), out _);
            traineeScroll = ScrollList(rt, "Trainees", new Vector2(48f, TraineeListTop), new Vector2(904f, TraineeListHeight), out traineeContent);
            traineesEmpty = UiKit.Paragraph(rt, "Empty", "No trainees yet. Add one with New trainee.", new Vector2(48f, 280f), new Vector2(904f, 80f), 28f,
                UiKit.Muted, TextAlignmentOptions.Center);
            traineesEmpty.gameObject.SetActive(false);
            traineeName = UiKit.Input(rt, "Trainee Name", NamePlaceholder, NameFieldAt, new Vector2(904f, 72f), UiKit.SizeBody, false);
            traineeName.onEndEdit.AddListener(NameEntered);
            traineeName.gameObject.SetActive(false);
            newTrainee = UiKit.Button(rt, "New Trainee", NewTraineeLabel, new Vector2(48f, NewTraineeTop), new Vector2(904f, 72f), UiVariant.Secondary, AskTraineeName);
            traineeMenu = new RowMenu(rt);
        }

        // A list that scrolls under the ray's drag when its rows do not all fit
        static ScrollRect ScrollList(RectTransform page, string name, Vector2 at, Vector2 size, out RectTransform content)
        {
            var view = UiKit.Rect(page, name, at, size);
            var hit = view.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = true;
            view.gameObject.AddComponent<RectMask2D>();
            content = UiKit.Rect(view, "Rows", Vector2.zero, size);
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = view;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = true;
            scroll.decelerationRate = 0.12f;
            scroll.scrollSensitivity = 40f;
            return scroll;
        }

        TraineeRow TraineeRowAt(int i)
        {
            while (traineeRows.Count <= i)
            {
                int index = traineeRows.Count;
                var r = new TraineeRow();
                r.Row = UiParts.Row(traineeContent, "Trainee " + index, new Vector2(0f, index * RowPitch), new Vector2(904f, RowHeight),
                    () => ChooseTraineeRow(index), out r.Name, out r.Meta, 100f);
                float textW = DotsLeft - 16f - 140f - 16f - 100f;
                UiKit.Place(r.Name.rectTransform, new Vector2(100f, 6f), new Vector2(textW, 46f));
                UiKit.Place(r.Meta.rectTransform, new Vector2(100f, 50f), new Vector2(textW, 34f));
                var circle = UiKit.Circle(r.Row.transform, "Initial", new Vector2(28f, 18f), 52f, UiKit.SurfaceHover);
                r.Letter = UiKit.OneLine(circle.transform, "Letter", "", Vector2.zero, new Vector2(52f, 52f), 26f, UiKit.Text, true, TextAlignmentOptions.Center);
                var link = UiKit.Rect(r.Row.transform, "History", new Vector2(DotsLeft - 16f - 140f, 16f), new Vector2(140f, 56f));
                var area = link.gameObject.AddComponent<Image>();
                area.color = new Color(0f, 0f, 0f, 0f);
                area.raycastTarget = true;
                var label = UiKit.OneLine(link, "Label", "History", Vector2.zero, new Vector2(140f, 56f), 24f, UiKit.AccentHover, true, TextAlignmentOptions.MidlineRight);
                var b = link.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.navigation = new Navigation { mode = Navigation.Mode.None };
                b.onClick.AddListener(() => OpenHistory(index));
                UiLink.Attach(link.gameObject, label, UiKit.AccentHover, UiKit.Text);
                r.Dots = RowMenu.Dots(r.Row.transform, new Vector2(DotsLeft, (RowHeight - RowMenu.DotsSize) / 2f), () => OpenTraineeMenu(index));
                traineeRows.Add(r);
            }
            return traineeRows[i];
        }

        void FillTrainees()
        {
            traineeMenu.Close();
            try { trainees = ProfileStore.All(); }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] Trainees not read: " + e.Message);
                trainees = new List<TraineeProfile>();
            }
            var keep = chosenTrainee ?? flow.Trainee;
            chosenTrainee = keep != null ? trainees.FirstOrDefault(p => ProfileStore.SameName(p.name, keep.name)) : null;
            if (chosenTrainee == null) chosenTrainee = ProfileStore.Last(trainees);
            var now = DateTime.Now;
            for (int i = 0; i < trainees.Count; i++)
            {
                var p = trainees[i];
                var r = TraineeRowAt(i);
                r.Name.text = p.name;
                r.Meta.text = ProfileText.TraineeMeta(p.LastActive, p.SessionCount, now);
                r.Letter.text = p.Initial;
            }
            LayTrainees(-1, 0f);
            traineeContent.anchoredPosition = Vector2.zero;
            traineesEmpty.gameObject.SetActive(trainees.Count == 0);
            renaming = null;
            traineeName.SetTextWithoutNotify("");
            traineeName.gameObject.SetActive(false);
            UiKit.Place((RectTransform)traineeName.transform, NameFieldAt, new Vector2(904f, 72f));
        }

        // The rows in their places, with room at one row for the Remove card or the name being typed
        void LayTrainees(int at, float height) =>
            RowMenu.LayRows(traineeRows.Select(r => (RectTransform)r.Row.transform).ToList(), trainees.Count, RowPitch, RowHeight, traineeContent, traineeScroll,
                TraineeListHeight, TraineeListRoom, at, height);

        // A trainee's row
        void ChooseTraineeRow(int index)
        {
            if (index < 0 || index >= trainees.Count) return;
            chosenTrainee = trainees[index];
            flow.ChooseTrainee(chosenTrainee);
            flow.RefreshLibrary(null);
            taskPage = 0;
            Show(Page.Tasks);
        }

        // The keyboard for a field
        void OpenKeyboard(TMP_InputField field)
        {
            field.Select();
            field.ActivateInputField();
            if (typing != null && typing.Ready && !SpatialTyping.KeyboardOpen) typing.Open(field);
            else if ((typing == null || !typing.Ready) && keyboard != null && !VirtualKeyboard.Typing) keyboard.Open(field);
        }

        void CloseKeyboard()
        {
            if (typing != null) typing.Close();
            if (keyboard != null && keyboard.gameObject.activeSelf) keyboard.Close();
        }

        void AskTraineeName()
        {
            traineeMenu.Close();
            renaming = null;
            LayTrainees(-1, 0f);
            UiKit.Place((RectTransform)traineeName.transform, NameFieldAt, new Vector2(904f, 72f));
            traineeName.gameObject.SetActive(true);
            traineeName.SetTextWithoutNotify("");
            OpenKeyboard(traineeName);
        }

        void NameEntered(string text)
        {
            string name = (text ?? "").Trim();
            var r = renaming;
            if (r != null)
            {
                renaming = null;
                string why = name.Length > 0 && name != r.name ? RenameTrainee(r, name) : null;
                FillTrainees();
                CloseKeyboard();
                if (why != null) Notice(why);
                return;
            }
            if (name.Length == 0) return;
            try
            {
                chosenTrainee = ProfileStore.Create(name);
            }
            catch (Exception e)
            {
                Notice("The trainee could not be added: " + UiCopy.Clean(e.Message));
                return;
            }
            string keep = chosenTrainee.name;
            FillTrainees();
            chosenTrainee = trainees.FirstOrDefault(p => ProfileStore.SameName(p.name, keep)) ?? chosenTrainee;
            CloseKeyboard();
        }

        // The trainee's profile as the training uses it
        TraineeProfile Live(TraineeProfile p) =>
            p != null && flow != null && flow.Trainee != null && ProfileStore.SameName(flow.Trainee.name, p.name) ? flow.Trainee : p;

        // the three dots

        void OpenTraineeMenu(int index)
        {
            if (index < 0 || index >= trainees.Count) return;
            var p = trainees[index];
            traineeMenu.Open(traineeRows[index].Dots, () => EditTrainee(p), () => AskRemoveTrainee(p));
        }

        void EditTrainee(TraineeProfile p)
        {
            int i = trainees.IndexOf(p);
            if (i < 0) return;
            renaming = p;
            LayTrainees(i, RowHeight);
            var row = (RectTransform)traineeRows[i].Row.transform;
            UiKit.Place((RectTransform)traineeName.transform, RowMenu.TopLeftOn(pages[Page.Trainees], row), new Vector2(904f, RowHeight));
            traineeName.gameObject.SetActive(true);
            traineeName.SetTextWithoutNotify(p.name);
            OpenKeyboard(traineeName);
        }

        string RenameTrainee(TraineeProfile p, string name)
        {
            var live = Live(p);
            string before = live.name, why;
            try { why = ProfileStore.Rename(live, name); }
            catch (Exception e) { return "The name could not be changed: " + UiCopy.Clean(e.Message); }
            if (why == null && ProfileStore.SameName(flow.PersonName, before)) flow.PersonName = live.name;
            return why;
        }

        void AskRemoveTrainee(TraineeProfile p)
        {
            int i = trainees.IndexOf(p);
            if (i < 0) return;
            traineeMenu.Confirm((RectTransform)traineeRows[i].Row.transform, BinText.Question(p.name), BinText.TraineeLine(p.name, p.SessionCount),
                () => RemoveTrainee(p), h => LayTrainees(i, h));
        }

        void RemoveTrainee(TraineeProfile p)
        {
            try { RecycleBin.Remove(p); }
            catch (Exception e)
            {
                Notice($"{p.name} could not be removed: {UiCopy.Clean(e.Message)}");
                FillTrainees();
                return;
            }
            flow.ForgetTrainee(p.name);
            if (chosenTrainee == p) chosenTrainee = null;
            if (historyOf != null && ProfileStore.SameName(historyOf.name, p.name)) historyOf = null;
            FillTrainees();
        }

        void OpenHistory(int index)
        {
            if (index < 0 || index >= trainees.Count) return;
            chosenTrainee = trainees[index];
            OpenHistory(chosenTrainee);
        }

        public void OpenHistory(TraineeProfile p)
        {
            historyOf = Live(p);
            Show(Page.History);
        }

        void BuildHistory()
        {
            var rt = NewPage(Page.History, "", "Back", () => Show(Page.Trainees), out historyHeader);
            var card = UiKit.Card(rt, "Trend", new Vector2(48f, 120f), new Vector2(904f, 210f), UiKit.Surface2, 18f);
            trendLabel = UiKit.OneLine(card.transform, "Label", "", new Vector2(24f, 14f), new Vector2(856f, 32f), 24f, UiKit.Muted);
            trendGraph = UiKit.Shapes(card.transform, "Graph", new Vector2(24f, 56f), new Vector2(856f, 136f));
            trendGraph.Design = new Vector2(856f, 136f);
            trendLimit = UiKit.OneLine(trendGraph.transform, "Limit", "20°", new Vector2(780f, 0f), new Vector2(76f, 28f), UiKit.SizeCaption, UiKit.Caution, false, TextAlignmentOptions.MidlineRight);
            historyScroll = ScrollList(rt, "Sessions", new Vector2(48f, 350f), new Vector2(904f, HistoryListHeight), out historyContent);
            historyEmpty = UiKit.Paragraph(rt, "Empty", "No sessions yet.", new Vector2(48f, 470f), new Vector2(904f, 60f), 28f, UiKit.Muted, TextAlignmentOptions.Center);
            historyEmpty.gameObject.SetActive(false);
            recordName = UiKit.Input(rt, "Record Name", RecordPlaceholder, new Vector2(48f, 350f), new Vector2(904f, SessionHeight), UiKit.SizeBody, false);
            recordName.onEndEdit.AddListener(RecordNamed);
            recordName.gameObject.SetActive(false);
            historyMenu = new RowMenu(rt);
            PageShown += p => { if (p != Page.History && flow != null) flow.StopWatching(); };
        }

        SessionRow SessionRowAt(int i)
        {
            while (sessionRows.Count <= i)
            {
                int index = sessionRows.Count;
                var card = UiKit.Card(historyContent, "Session " + index, new Vector2(0f, index * SessionPitch), new Vector2(904f, SessionHeight), UiKit.Surface2, UiKit.RadiusButton);
                var r = new SessionRow { Root = card.rectTransform };
                float watchLeft = DotsLeft - 16f - 144f;
                r.When = UiKit.OneLine(card.transform, "When", "", new Vector2(28f, 6f), new Vector2(watchLeft - 16f - 196f - 12f - 28f, 38f), 28f, UiKit.Text, true);
                r.Meta = UiKit.OneLine(card.transform, "Meta", "", new Vector2(28f, 44f), new Vector2(watchLeft - 16f - 196f - 12f - 28f, 30f), UiKit.SizeCaption, UiKit.Muted);
                r.Peak = UiKit.OneLine(card.transform, "Peak", "", new Vector2(watchLeft - 16f - 196f, 0f), new Vector2(196f, SessionHeight), UiKit.SizeBody, UiKit.Text, true, TextAlignmentOptions.MidlineRight);
                r.Watch = UiKit.Button(card.transform, "Watch", "Watch", new Vector2(watchLeft, 12f), new Vector2(144f, 56f), UiVariant.Secondary, () => WatchSession(index));
                r.Dots = RowMenu.Dots(card.transform, new Vector2(DotsLeft, (SessionHeight - RowMenu.DotsSize) / 2f), () => OpenSessionMenu(index));
                sessionRows.Add(r);
            }
            return sessionRows[i];
        }

        void FillHistory()
        {
            historyMenu.Close();
            var p = historyOf ?? flow.Trainee;
            historyHeader.text = p != null ? p.name : "";
            try { historySessions = p != null ? ProfileStore.Sessions(p) : new List<ProfileSession>(); }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] Sessions not read: " + e.Message);
                historySessions = new List<ProfileSession>();
            }
            for (int i = 0; i < historySessions.Count; i++)
            {
                var s = historySessions[i];
                var r = SessionRowAt(i);
                r.When.text = ProfileText.SessionName(s);
                r.Meta.text = ProfileText.SessionMeta(s.taskTitle, s.tries.Count);
                float peak = s.PeakBack;
                r.Peak.text = float.IsNaN(peak) ? "–" : UiCopy.Degrees(peak);
                r.Peak.color = float.IsNaN(peak) ? UiKit.Faint : UiKit.ToneColor(UiKit.ToneOf(JointAngles.TrunkFlexionBand(peak)));
                r.Watch.interactable = s.tries.Count > 0;
            }
            LaySessions(-1, 0f);
            historyContent.anchoredPosition = Vector2.zero;
            historyEmpty.gameObject.SetActive(historySessions.Count == 0);
            renamingRecord = null;
            recordName.SetTextWithoutNotify("");
            recordName.gameObject.SetActive(false);
            DrawTrend();
            UpdateHistory();
        }

        // The rows in their places, with room at one row for the Remove card or the name being typed
        void LaySessions(int at, float height) =>
            RowMenu.LayRows(sessionRows.Select(r => r.Root).ToList(), historySessions.Count, SessionPitch, SessionHeight, historyContent, historyScroll,
                HistoryListHeight, HistoryListHeight, at, height);

        void OpenSessionMenu(int index)
        {
            if (index < 0 || index >= historySessions.Count) return;
            var s = historySessions[index];
            historyMenu.Open(sessionRows[index].Dots, () => EditRecord(s), () => AskRemoveRecord(s));
        }

        void EditRecord(ProfileSession s)
        {
            int i = historySessions.IndexOf(s);
            if (i < 0) return;
            renamingRecord = s;
            LaySessions(i, SessionHeight);
            UiKit.Place((RectTransform)recordName.transform, RowMenu.TopLeftOn(pages[Page.History], sessionRows[i].Root), new Vector2(904f, SessionHeight));
            recordName.gameObject.SetActive(true);
            recordName.SetTextWithoutNotify(ProfileText.SessionName(s));
            OpenKeyboard(recordName);
        }

        void RecordNamed(string text)
        {
            var s = renamingRecord;
            if (s == null) return;
            renamingRecord = null;
            string name = (text ?? "").Trim();
            if (name != ProfileText.SessionName(s))
            {
                try { ProfileStore.RenameSession(historyOf ?? flow.Trainee, s, name); }
                catch (Exception e) { Notice("The record's name was not kept: " + UiCopy.Clean(e.Message)); }
            }
            FillHistory();
            CloseKeyboard();
        }

        void AskRemoveRecord(ProfileSession s)
        {
            int i = historySessions.IndexOf(s);
            if (i < 0) return;
            string name = ProfileText.SessionName(s);
            historyMenu.Confirm(sessionRows[i].Root, BinText.Question(name), BinText.RecordLine(name), () => RemoveRecord(s), h => LaySessions(i, h));
        }

        void RemoveRecord(ProfileSession s)
        {
            if (flow.Watching == s) flow.StopWatching();
            try { RecycleBin.Remove(s, historyOf ?? flow.Trainee); }
            catch (Exception e) { Notice($"{ProfileText.SessionName(s)} could not be removed: {UiCopy.Clean(e.Message)}"); }
            FillHistory();
        }

        void DrawTrend()
        {
            string taskId = historySessions.Count > 0 ? historySessions[0].taskId : "";
            string task = historySessions.Count > 0 ? historySessions[0].taskTitle : "";
            var values = historySessions.Where(s => s.taskId == taskId && !float.IsNaN(s.PeakBack)).Take(TrendSessions).Reverse().Select(s => s.PeakBack).ToList();
            trendLabel.text = "Peak back bend per session" + (string.IsNullOrWhiteSpace(task) ? "" : ", " + task.Trim());
            var layout = TrendChart.Layout(values, trendGraph.Design.x, trendGraph.Design.y);
            trendGraph.Clear();
            for (float x = 0f; x < layout.Width; x += 18f) trendGraph.Line(new Vector2(x, layout.LimitY), new Vector2(Mathf.Min(layout.Width, x + 10f), layout.LimitY), 2f, UiKit.Caution, false);
            if (layout.Points.Count > 1) trendGraph.Polyline(layout.Points, 3f, UiKit.Accent);
            for (int i = 0; i < layout.Points.Count; i++)
                trendGraph.Disc(layout.Points[i], 7f, UiKit.ToneColor(UiKit.ToneOf(JointAngles.TrunkFlexionBand(values[i]))));
            trendGraph.Commit();
            UiKit.Place(trendLimit.rectTransform, new Vector2(layout.Width - 76f, Mathf.Clamp(layout.LimitY - 30f, 0f, layout.Height - 28f)), new Vector2(76f, 28f));
        }

        void WatchSession(int index)
        {
            if (index < 0 || index >= historySessions.Count) return;
            var s = historySessions[index];
            if (flow.Watching == s) flow.StopWatching();
            else if (!flow.WatchSession(s)) Notice("This session's recordings could not be read.");
            UpdateHistory();
        }

        void UpdateHistory()
        {
            for (int i = 0; i < historySessions.Count && i < sessionRows.Count; i++)
                UiKit.SetLabel(sessionRows[i].Watch, flow.Watching == historySessions[i] ? "Stop" : "Watch");
        }
    }

    // Where the trend's line and points go in its box
    public static class TrendChart
    {
        public const float Limit = 20f, Pad = 12f;

        public sealed class Result
        {
            public float Width, Height, Top, LimitY;
            public readonly List<Vector2> Points = new List<Vector2>();
        }

        public static Result Layout(IList<float> values, float width, float height)
        {
            var r = new Result { Width = width, Height = height };
            float max = 60f;
            if (values != null)
                foreach (float v in values)
                    if (!float.IsNaN(v)) max = Mathf.Max(max, v);
            r.Top = Mathf.Ceil((max + 5f) / 10f) * 10f;
            float Y(float deg) => Pad + (height - 2f * Pad) * (1f - Mathf.Clamp(deg, 0f, r.Top) / r.Top);
            r.LimitY = Y(Limit);
            int n = values?.Count ?? 0;
            for (int i = 0; i < n; i++)
            {
                float x = n == 1 ? width / 2f : Pad + (width - 2f * Pad) * i / (n - 1);
                r.Points.Add(new Vector2(x, Y(values[i])));
            }
            return r;
        }
    }
}
