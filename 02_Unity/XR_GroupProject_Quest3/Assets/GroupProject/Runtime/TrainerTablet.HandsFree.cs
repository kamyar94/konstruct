using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The home page's trainee row and hands-free switches
    public sealed partial class TrainerTablet
    {
        TextMeshProUGUI rowInitial, rowName, rowTask, lookSeconds;
        UiSwitchRow voiceControlRow, lookSelectRow;
        string stepStatusOwn = "";

        void BuildTraineeRow(RectTransform home)
        {
            var row = UiKit.Block(home, "Trainee Row", HomeTrainee.position, HomeTrainee.size, UiKit.Surface2, 18f).rectTransform;
            var circle = UiKit.Circle(row, "Initial Circle", new Vector2(16f, (HomeTrainee.height - 48f) / 2f), 48f, UiKit.Surface3);
            rowInitial = UiKit.OneLine(circle.transform, "Initial", "", Vector2.zero, new Vector2(48f, 48f), 24f, UiKit.Text, true, TextAlignmentOptions.Center);
            rowName = UiKit.OneLine(row, "Name", "", new Vector2(80f, 0f), new Vector2(300f, HomeTrainee.height), 28f, UiKit.Text, true);
            rowTask = UiKit.OneLine(row, "Task", "", new Vector2(390f, 0f), new Vector2(330f, HomeTrainee.height), 24f, UiKit.Muted);
            UiKit.Button(row, "Change", "Change", new Vector2(HomeTrainee.width - 156f, 8f), new Vector2(140f, HomeTrainee.height - 16f), UiVariant.Link, () => Show(Page.Trainees), 24f);
            FillTraineeRow();
        }

        void FillTraineeRow()
        {
            if (rowName == null || flow == null) return;
            string name = flow.Trainee != null ? flow.Trainee.name : flow.PersonName;
            if (string.IsNullOrWhiteSpace(name)) name = "Choose who trains";
            rowName.text = name;
            rowInitial.text = flow.Trainee != null && flow.Trainee.name.Length > 0 ? flow.Trainee.name.Substring(0, 1).ToUpperInvariant() : "?";
            rowTask.text = flow.Task != null ? flow.Task.title : "";
            float nw = Mathf.Min(300f, rowName.GetPreferredValues(name).x + 4f);
            UiKit.Place(rowName.rectTransform, new Vector2(80f, 0f), new Vector2(nw, HomeTrainee.height));
            UiKit.Place(rowTask.rectTransform, new Vector2(80f + nw + 14f, 0f), new Vector2(HomeTrainee.width - 156f - 16f - 80f - nw - 14f, HomeTrainee.height));
            if (flow.Trainee != null && string.IsNullOrWhiteSpace(flow.PersonName)) flow.PersonName = flow.Trainee.name;
        }

        void BuildHandsFreeRows(RectTransform page)
        {
            voiceControlRow = new UiSwitchRow(page, "Voice Control", "Voice control", SettingsVoiceControl.position, SettingsVoiceControl.size, () =>
            {
                if (flow != null) flow.SetVoiceControl(!flow.Cues.voiceControl);
                UpdateHandsFreeRows();
            }, false);
            lookSelectRow = new UiSwitchRow(page, "Look Select", "Look to select", SettingsLookSelect.position, SettingsLookSelect.size, () =>
            {
                if (flow != null) flow.SetLookSelect(!flow.Cues.lookSelect);
                UpdateHandsFreeRows();
            }, false);
            lookSeconds = UiKit.OneLine(lookSelectRow.Button.transform, "Seconds", LookSelect.Words(LookSelect.DefaultSeconds),
                new Vector2(SettingsLookSelect.width - 20f - 72f - 12f - 72f, 0f), new Vector2(72f, SettingsLookSelect.height), 22f, UiKit.AccentHover, false, TextAlignmentOptions.MidlineRight);
            UpdateHandsFreeRows();
        }

        void UpdateHandsFreeRows()
        {
            if (voiceControlRow == null) return;
            var cues = flow != null ? flow.Cues : null;
            voiceControlRow.Set(cues == null || cues.voiceControl);
            lookSelectRow.Set(cues == null || cues.lookSelect);
            string s = LookSelect.Words(cues != null ? cues.lookSeconds : LookSelect.DefaultSeconds);
            if (lookSeconds.text != s) lookSeconds.text = s;
        }

        // What the canvas shows, for the laptop's bottom bar
        public string LaptopLine()
        {
            var ed = flow != null ? flow.Editor : null;
            switch (page)
            {
                case Page.TeachStep:
                    string step = ed != null && ed.Current != null ? $"Step {ed.Selected + 1} of {ed.Current.steps.Count}." : "A step.";
                    return step + (ed != null && ed.Recording ? " Recording." : " Not recording.");
                case Page.TeachTutorial: return "The new task.";
                case Page.Demo: return flow != null && flow.Task != null ? $"Step {flow.Step + 1} of {flow.Task.steps.Count}. Not started." : "A step.";
                case Page.Practice: return flow != null ? $"Try {flow.Trial}. Trying." : "Trying.";
                case Page.Feedback: return "The step's result.";
                case Page.Retry: return "Ready to try again.";
                case Page.TaskComplete: return "The task is complete.";
                case Page.Tasks: return "Choosing a task.";
                case Page.Trainees: return "Choosing who trains.";
                case Page.RecycleBin: return "The recycle bin.";
                case Page.Home: return "Home.";
                default: return page + ".";
            }
        }
    }
}
