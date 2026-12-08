using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The tablet's pages for the physical objects of a step, laid over the tablet's own page while open
    public sealed partial class ObjectPages : MonoBehaviour
    {
        public const float W = 1000f, H = 760f;
        const int GrabRows = 3, MarkerLines = 6, TouchRows = 5;
        // "Check with the cameras"
        const float CameraLineTop = 324f, CameraLinePitch = 44f, CameraLinesInView = 4f;
        TileList cameraList;

        enum P { List, Library, Size, Markers, Print, Stick, Have, Touch, Grab, Check }

        readonly Dictionary<P, RectTransform> pages = new Dictionary<P, RectTransform>();
        RectTransform root;
        P page = P.List;
        Action back;
        TrainingObjects objects;
        ObjectPointer pointer;

        ObjectSpec draft;
        bool draftInStep, draftVirtual, draftSaved;
        readonly Dictionary<P, TMP_Text> stepLines = new Dictionary<P, TMP_Text>();
        string paper = "a4";
        ObjectView preview;
        int picking = -1;
        volatile SheetResult sheet;
        volatile bool sheetBusy;
        Texture2D sheetPicture;
        string shownSheet = "";

        TMP_InputField nameField, widthField, heightField, depthField, weightField;
        TMP_Text sizeStatus, sizeStep;
        Button shockButton, sizeNext;
        bool draftShock;
        // Touch
        readonly List<Button> touchRows = new List<Button>();
        readonly List<TMP_Text> touchTitles = new List<TMP_Text>(), touchMetas = new List<TMP_Text>();
        readonly Dictionary<int, Vector3> touches = new Dictionary<int, Vector3>();
        TMP_Text touchStatus;
        int touchPicking = -1;
        string touchNote = "";
        RawImage sheetImage;
        TMP_Text printText, printFile, printStatus;
        Button paperButton;
        readonly List<TMP_Text> markerLines = new List<TMP_Text>();
        TMP_InputField measuredField;
        TMP_Text stickStatus;
        // Grab
        readonly List<Button> grabRows = new List<Button>(), grabPointButtons = new List<Button>();
        readonly List<TMP_Text> grabTitles = new List<TMP_Text>(), grabMetas = new List<TMP_Text>();
        TMP_Text grabStatus;
        UiChip checkChip;
        readonly List<TMP_Text> cameraLines = new List<TMP_Text>();
        TMP_Text checkStatus;

        public bool IsOpen => root != null && root.gameObject.activeSelf;

        public static ObjectPages Create(RectTransform area, TrainingObjects objects = null)
        {
            var go = new GameObject("Object Pages", typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(area, false);
            UiKit.Fill(rt);
            var pagesComp = go.AddComponent<ObjectPages>();
            pagesComp.root = rt;
            pagesComp.objects = objects;
            pagesComp.Build();
            go.SetActive(false);
            return pagesComp;
        }

        void Awake() => pointer = new ObjectPointer();

        void OnDestroy()
        {
            pointer?.Dispose();
            if (preview != null) Destroy(preview.gameObject);
        }

        TrainingObjects Objects => objects != null ? objects : objects = TrainingObjects.Instance;

        public void Open(Action onBack)
        {
            back = onBack;
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            ObjectService.Want();
            ObjectService.EnsureRunning();
            if (Objects != null && Objects.SeenMarkers != null) Objects.SeenMarkers.Wanted = true;
            Show(P.List);
        }

        public void Close()
        {
            if (root == null || !root.gameObject.activeSelf) return;
            EndDraft();
            if (Objects != null && Objects.SeenMarkers != null) Objects.SeenMarkers.Wanted = false;
            root.gameObject.SetActive(false);
        }

        void GoBack()
        {
            Close();
            back?.Invoke();
        }

        void Show(P p)
        {
            page = p;
            picking = -1;
            CloseMenu();
            foreach (var kv in pages) kv.Value.gameObject.SetActive(kv.Key == p);
            if (pages.TryGetValue(p, out var rt)) rt.GetComponent<UiFade>()?.Play();
            ShowStep(p);
            if (p == P.Have) haveModel?.Show(draft);
            if (p == P.Grab) grabModel?.Show(draft);
            Refresh();
        }

        void Build()
        {
            var bg = root.gameObject.AddComponent<Image>();
            bg.color = UiKit.Surface;
            bg.raycastTarget = true;
            UiSprites.Round(bg, UiKit.RadiusPanel);
            BuildList();
            BuildLibrary();
            BuildSize();
            BuildPrint();
            BuildStick();
            BuildMarkers();
            BuildHave();
            BuildTouch();
            BuildGrab();
            BuildCheck();
            var typing = SpatialTyping.Instance;
            if (typing != null && typing.Ready) typing.Attach(root);
            else
            {
                var keyboard = FindFirstObjectByType<VirtualKeyboard>(FindObjectsInactive.Include);
                if (keyboard != null) keyboard.Attach(root);
            }
        }

        RectTransform NewPage(P p, string title, string corner, UnityAction cornerAction, out TMP_Text header)
        {
            var rt = UiKit.Rect(root, p + " Objects Page", Vector2.zero, new Vector2(W, H));
            UiKit.Fill(rt);
            rt.gameObject.AddComponent<UiFade>();
            pages[p] = rt;
            float iconRight = 808f - VoiceUi.IconGap;
            header = UiKit.Title(rt, "Header", title, new Vector2(48f, 32f), new Vector2(iconRight - VoiceUi.IconSize - VoiceUi.TitleGap - 48f, 64f));
            UiKit.Button(rt, "Corner", corner, new Vector2(808f, 32f), new Vector2(144f, 64f), UiVariant.Quiet, cornerAction);
            var icon = VoiceUi.Chip(rt, new Vector2(iconRight, 32f));
            icon.Title = header;
            return rt;
        }

        static Button Primary(RectTransform rt, string name, string label, UnityAction onClick) =>
            UiKit.Button(rt, name, label, new Vector2(48f, 632f), new Vector2(904f, UiKit.PrimaryHeight), UiVariant.Primary, onClick);


        void BuildSize()
        {
            var rt = NewPage(P.Size, "Its size and weight", "Back", () => Show(P.Library), out _);
            StepLine(rt, P.Size);
            sizeStep = stepLines[P.Size];
            UiKit.FieldLabel(rt, "Name", new Vector2(48f, 140f), 400f);
            nameField = UiKit.Input(rt, "Name Field", "What the object is called", new Vector2(48f, 176f), new Vector2(904f, 72f), UiKit.SizeBody, false);
            string[] labels = { "Width (cm)", "Height (cm)", "Depth (cm)" };
            var fields = new TMP_InputField[3];
            for (int i = 0; i < 3; i++)
            {
                UiKit.FieldLabel(rt, labels[i], new Vector2(48f + i * 308f, 268f), 288f);
                fields[i] = UiKit.Input(rt, labels[i] + " Field", "cm", new Vector2(48f + i * 308f, 304f), new Vector2(288f, 72f), UiKit.SizeBody, false);
                fields[i].contentType = TMP_InputField.ContentType.DecimalNumber;
            }
            widthField = fields[0];
            heightField = fields[1];
            depthField = fields[2];
            UiKit.FieldLabel(rt, "Weight (kg)", new Vector2(48f, 396f), 288f);
            weightField = UiKit.Input(rt, "Weight Field", "kg", new Vector2(48f, 432f), new Vector2(288f, 72f), UiKit.SizeBody, false);
            weightField.contentType = TMP_InputField.ContentType.DecimalNumber;
            shockButton = UiKit.Button(rt, "Shock", "", new Vector2(356f, 432f), new Vector2(596f, 72f), UiVariant.Secondary,
                () => { draftShock = !draftShock; ShowShock(); });
            sizeStatus = UiKit.Paragraph(rt, "Status", "", new Vector2(48f, 524f), new Vector2(904f, 96f), UiKit.SizeLabel, UiKit.Muted);
            sizeNext = Primary(rt, "Next", "Next: print the markers", SizeDone);
        }

        void ShowShock()
        {
            UiKit.SetLabel(shockButton, draftShock ? "Shock or sudden force: yes" : "Shock or sudden force: no");
            UiKit.SetVariant(shockButton, draftShock ? UiVariant.Chosen : UiVariant.Secondary);
        }

        void BuildPrint()
        {
            var rt = NewPage(P.Print, "Print the markers", "Back", () => Show(P.Markers), out _);
            StepLine(rt, P.Print);
            var frame = UiKit.Block(rt, "Sheet Frame", new Vector2(48f, 140f), new Vector2(328f, 464f), UiKit.Inset, UiKit.RadiusCard);
            sheetImage = UiKit.Rect(frame.transform, "Sheet", new Vector2(14f, 12f), new Vector2(300f, 440f)).gameObject.AddComponent<RawImage>();
            sheetImage.raycastTarget = false;
            printText = UiKit.Paragraph(rt, "Body", "", new Vector2(404f, 140f), new Vector2(548f, 240f), UiKit.SizeLabel, UiKit.Text);
            printFile = UiKit.OneLine(rt, "File", "", new Vector2(404f, 392f), new Vector2(548f, 32f), UiKit.SizeCaption, UiKit.Muted);
            UiKit.Button(rt, "Open Folder", "Open the folder", new Vector2(404f, 440f), new Vector2(300f, 72f), UiVariant.Secondary, OpenFolder);
            paperButton = UiKit.Button(rt, "Paper", "Paper: A4", new Vector2(720f, 440f), new Vector2(232f, 72f), UiVariant.Secondary, TogglePaper);
            printStatus = UiKit.Paragraph(rt, "Status", "", new Vector2(404f, 528f), new Vector2(548f, 80f), UiKit.SizeLabel, UiKit.Muted);
            Primary(rt, "Next", "Next: stick them on", () => Show(P.Stick));
        }

        void BuildStick()
        {
            var rt = NewPage(P.Stick, "Stick the markers on", "Back", () => Show(P.Print), out _);
            StepLine(rt, P.Stick);
            UiKit.Paragraph(rt, "Body", "Stick each marker flat and centred on the side named on its tab, with its arrow as written. The model in front of you shows where.",
                new Vector2(48f, 140f), new Vector2(904f, 100f), UiKit.SizeLabel, UiKit.Text);
            for (int i = 0; i < MarkerLines; i++)
                markerLines.Add(UiKit.OneLine(rt, "Marker " + i, "", new Vector2(48f, 244f + i * 38f), new Vector2(904f, 36f), UiKit.SizeLabel, UiKit.Text));
            UiKit.FieldLabel(rt, "Black square as printed (mm)", new Vector2(48f, 476f), 520f);
            measuredField = UiKit.Input(rt, "Measured Field", "mm", new Vector2(48f, 512f), new Vector2(240f, 72f), UiKit.SizeBody, false);
            measuredField.contentType = TMP_InputField.ContentType.DecimalNumber;
            stickStatus = UiKit.Paragraph(rt, "Hint", "", new Vector2(312f, 512f), new Vector2(640f, 96f), UiKit.SizeCaption, UiKit.Muted);
            Primary(rt, "Next", "Next: the markers seen", StickDone);
        }

        void BuildTouch()
        {
            var rt = NewPage(P.Touch, "Touch each marker", "Back", () => Show(P.Have), out _);
            StepLine(rt, P.Touch);
            UiKit.Paragraph(rt, "Body", "With the object still, hold the tip of a wand's ring on the centre of each marker in turn and pull the trigger. With the mouse, click where the marker sits on the model.",
                new Vector2(48f, 140f), new Vector2(904f, 100f), UiKit.SizeLabel, UiKit.Text);
            for (int i = 0; i < TouchRows; i++)
            {
                int row = i;
                var b = UiParts.Row(rt, "Touch " + i, new Vector2(48f, 240f + i * 64f), new Vector2(904f, 56f), () => { touchPicking = row; RefreshTouch(); },
                    out var title, out var meta, 28f, UiKit.SizeLabel, UiKit.SizeCaption);
                touchRows.Add(b);
                touchTitles.Add(title);
                touchMetas.Add(meta);
            }
            touchStatus = UiKit.OneLine(rt, "Status", "", new Vector2(48f, 572f), new Vector2(660f, 34f), UiKit.SizeCaption, UiKit.Muted);
            UiKit.Button(rt, "Touch Again", "Start again", new Vector2(724f, 562f), new Vector2(228f, 56f), UiVariant.Quiet, () =>
            {
                touches.Clear();
                touchPicking = 0;
                touchNote = "";
                RefreshTouch();
            });
            Primary(rt, "Next", "Next: where it is held", () => { SaveDraft(); Show(P.Grab); });
        }

        void BuildGrab()
        {
            var rt = NewPage(P.Grab, "Where it is held", "Back", () => Show(draftInStep ? P.List : P.Have), out _);
            StepLine(rt, P.Grab);
            UiKit.Paragraph(rt, "Body", "Choose a grab point, then click where the hand holds it on the model (drag to turn it), or press on the object in the room.",
                new Vector2(48f, 140f), new Vector2(472f, 100f), UiKit.SizeCaption, UiKit.Text);
            for (int i = 0; i < GrabRows; i++)
            {
                int row = i;
                var b = UiParts.Row(rt, "Grab " + i, new Vector2(48f, 248f + i * 76f), new Vector2(316f, 68f), () => Pick(row), out var title, out var meta, 24f, UiKit.SizeLabel, UiKit.SizeCaption);
                grabRows.Add(b);
                grabTitles.Add(title);
                grabMetas.Add(meta);
                grabPointButtons.Add(UiKit.Button(rt, "Remove Grab " + i, "Remove", new Vector2(376f, 248f + i * 76f), new Vector2(144f, 68f), UiVariant.QuietDanger, () => RemoveGrab(row)));
            }
            UiKit.Button(rt, "Add Grab", "Add one", new Vector2(48f, 482f), new Vector2(224f, 60f), UiVariant.Quiet, AddGrab);
            UiKit.Button(rt, "Reset Grab", "As before", new Vector2(288f, 482f), new Vector2(232f, 60f), UiVariant.Quiet,
                () => { if (draft != null) { ObjectLibrary.ResetGrab(draft); PreviewChanged(); } });
            grabModel = ObjectModelView.Create(rt, "Model", new Vector2(540f, 140f), new Vector2(412f, 400f));
            grabModel.Clicked += (point, normal) =>
            {
                if (draft == null || picking < 0 || picking >= draft.grab.Count) return;
                draft.grab[picking].Point = point;
                draft.grab[picking].Normal = normal;
                picking = picking + 1 < draft.grab.Count && draft.grab[picking + 1].p.All(v => v == 0f) ? picking + 1 : -1;
                PreviewChanged();
            };
            grabStatus = UiKit.OneLine(rt, "Status", "", new Vector2(48f, 556f), new Vector2(904f, 32f), UiKit.SizeCaption, UiKit.Muted);
            Primary(rt, "Next", "Next: check with the cameras", () => { SaveDraft(); Show(P.Check); });
        }

        void BuildCheck()
        {
            var rt = NewPage(P.Check, "Check with the cameras", "Back", () => Show(draftSaved ? P.Library : P.Grab), out _);
            StepLine(rt, P.Check);
            UiKit.Paragraph(rt, "Body", "Hold the object where the cameras see it. Each camera lists the markers it finds; two or more cameras place it best.",
                new Vector2(48f, 140f), new Vector2(904f, 100f), UiKit.SizeLabel, UiKit.Text);
            checkChip = new UiChip(rt, "Object State", new Vector2(48f, 252f), 48f);
            cameraList = TileList.Build(rt, "Cameras", new Vector2(48f, CameraLineTop), new Vector2(904f, CameraLinesInView * CameraLinePitch - 4f),
                TileList.Geometry.Grid(1, new Vector2(904f, CameraLinePitch - 4f), 4f, CameraLinesInView * CameraLinePitch - 4f), 12f, 40f, 32f);
            checkStatus = UiKit.Paragraph(rt, "Status", "", new Vector2(48f, 504f), new Vector2(904f, 112f), UiKit.SizeCaption, UiKit.Muted);
            Primary(rt, "Done", "Done", CheckDone);
        }

        IReadOnlyList<ObjectSpec> StepList => Objects != null ? Objects.Current : Array.Empty<ObjectSpec>();

        void FillSize()
        {
            nameField.text = draft.name;
            widthField.text = Cm(draft.Size.x);
            heightField.text = Cm(draft.Size.y);
            depthField.text = Cm(draft.Size.z);
            weightField.text = draft.weight_kg >= 0f ? draft.weight_kg.ToString("0.#", CultureInfo.InvariantCulture) : "";
            draftShock = draft.shock;
            ShowShock();
            sizeStatus.text = "The weight counts in the posture score as in REBA: under 5 kg 0, 5 to 10 kg 1, over 10 kg 2, and 1 more for a shock.";
            sizeStatus.color = UiKit.Muted;
            sizeStep.gameObject.SetActive(!draftVirtual);
            UiKit.SetLabel(sizeNext, draftVirtual ? "Add to the step" : "Next: print the markers");
        }

        void StartMatch(string kind)
        {
            draft = ObjectLibrary.Create(kind, null, null, AllKnown(), null, true);
            draft.markers.Clear();
            draftInStep = false;
            draftVirtual = false;
            draftSaved = false;
            printing = false;
            touches.Clear();
            touchPicking = 0;
            touchNote = "";
            FillSize();
            Show(P.Size);
        }

        // Every object the trainer knows
        List<ObjectSpec> AllKnown()
        {
            var all = new List<ObjectSpec>(ObjectStore.Load().objects);
            foreach (var o in StepList) if (!all.Any(a => a.id == o.id)) all.Add(o);
            return all;
        }

        void SizeDone()
        {
            if (draft == null) return;
            sizeStatus.color = UiKit.Caution;
            if (!TryCm(widthField.text, out float w) || !TryCm(heightField.text, out float h) || !TryCm(depthField.text, out float d))
            {
                sizeStatus.text = "Enter each size in centimetres, between 1 and 400.";
                return;
            }
            float kg = -1f;
            string wt = weightField.text.Trim().Replace(',', '.');
            if (wt.Length > 0 && (!float.TryParse(wt, NumberStyles.Float, CultureInfo.InvariantCulture, out kg) || kg < 0f || kg > 200f))
            {
                sizeStatus.text = "Enter the weight in kilograms, up to 200, or leave it empty.";
                return;
            }
            draft.name = string.IsNullOrWhiteSpace(nameField.text) ? draft.name : nameField.text.Trim();
            draft.Size = new Vector3(w, h, d);
            draft.weight_kg = kg;
            draft.shock = draftShock;
            ObjectLibrary.ResetGrab(draft);
            if (draftVirtual)
            {
                Objects?.Add(draft);
                EndDraft();
                Show(P.List);
                return;
            }
            if (draft.markers.Count > 0)
                ObjectLibrary.UseMarkers(draft, draft.markers.Select(m => new PrintedMarker { id = m.id, face = m.face, size = m.size, label = m.label }).ToList());
            Show(P.Markers);
        }

        void MakeSheet()
        {
            if (draft == null) return;
            sheet = null;
            sheetBusy = true;
            ObjectService.MakeSheet(draft.id, paper, r => { sheet = r; sheetBusy = false; });
        }

        void TogglePaper()
        {
            paper = paper == "a4" ? "letter" : "a4";
            UiKit.SetLabel(paperButton, paper == "a4" ? "Paper: A4" : "Paper: Letter");
            MakeSheet();
        }

        void OpenFolder()
        {
            try
            {
                Directory.CreateDirectory(ObjectStore.SheetsFolder);
                string file = draft != null ? ObjectStore.SheetFile(draft.id) : "";
                var psi = File.Exists(file) ? new ProcessStartInfo("explorer.exe", $"/select,\"{file}\"") : new ProcessStartInfo("explorer.exe", $"\"{ObjectStore.SheetsFolder}\"");
                Process.Start(psi);
            }
            catch (Exception e)
            {
                printStatus.text = "The folder could not be opened.";
                UnityEngine.Debug.LogWarning("[XRE] " + e.Message);
            }
        }

        void StickDone()
        {
            if (draft == null) return;
            string text = measuredField.text.Trim();
            if (text.Length > 0)
            {
                float largest = draft.markers.Count > 0 ? draft.markers.Max(m => m.size) : 0f;
                if (!float.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out float mm) || mm < 10f || mm > 300f || largest <= 0f)
                {
                    stickStatus.text = "Enter the black square's edge in millimetres, or leave it empty.";
                    return;
                }
                float k = mm / 1000f / largest;
                if (Mathf.Abs(k - 1f) > 0.005f)
                    foreach (var m in draft.markers) m.size = (float)Math.Round(m.size * k, 4);
                SaveDraft();
                PreviewChanged();
            }
            haveSize.text = draft.markers.Count > 0 ? (draft.markers.Max(m => m.size) * 1000f).ToString("0.#", CultureInfo.InvariantCulture) : "";
            Show(P.Have);
        }

        void Pick(int row)
        {
            if (draft == null || row >= draft.grab.Count) return;
            picking = row;
            RefreshGrab();
        }

        void AddGrab()
        {
            if (draft == null || draft.grab.Count >= GrabRows) return;
            draft.grab.Add(new GrabPoint { name = $"Grab point {draft.grab.Count + 1}", Point = new Vector3(0f, draft.Size.y, 0f), Normal = Vector3.up });
            picking = draft.grab.Count - 1;
            PreviewChanged();
        }

        void RemoveGrab(int row)
        {
            if (draft == null || row >= draft.grab.Count) return;
            draft.grab.RemoveAt(row);
            picking = -1;
            PreviewChanged();
        }

        void SaveDraft()
        {
            if (draft == null || !draft.matched) return;
            try
            {
                ObjectStore.Put(draft);
                ObjectService.Reload();
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning("[XRE] Object not saved: " + e.Message);
            }
        }

        void CheckDone()
        {
            if (draft == null) { Show(P.List); return; }
            SaveDraft();
            if (draftInStep || StepList.Any(o => o.id == draft.id)) Objects?.Replace(draft);
            else Objects?.Add(draft);
            EndDraft();
            Show(P.List);
        }

        void EndDraft()
        {
            draft = null;
            draftVirtual = false;
            draftSaved = false;
            printing = false;
            fitting = false;
            pendingFit = null;
            picking = -1;
            if (preview != null) Destroy(preview.gameObject);
            preview = null;
        }

        void PreviewChanged()
        {
            if (preview != null && draft != null) preview.Build(draft);
            if (page == P.Have) haveModel?.Show(draft);
            if (page == P.Grab) grabModel?.Show(draft);
            RefreshGrab();
        }

        // each frame

        void Update()
        {
            if (!IsOpen) return;
            if (Objects != null && !Objects.Teaching)
            {
                GoBack();
                return;
            }
            bool tutorial = draft != null && page >= P.Size;
            if ((tutorial && draft.matched) || page == P.Markers || page == P.Have)
            {
                ObjectService.Want();
                if (!ObjectService.Answering) ObjectService.EnsureRunning();
            }
            if (Objects != null && Objects.SeenMarkers != null) Objects.SeenMarkers.Wanted = true;
            TakeFit();
            UpdatePreview(tutorial);
            if (page == P.Grab || page == P.Touch) pointer.Update(Objects != null ? Objects.TrackingSpace : null);
            if (page == P.Grab) UpdatePicking();
            if (page == P.Touch) UpdateTouch();
            if (Time.frameCount % 10 == 0 || page == P.Print) Refresh();
        }

        // The draft object in the room
        void UpdatePreview(bool tutorial)
        {
            bool want = tutorial && !draftVirtual && page >= P.Stick;
            if (!want)
            {
                if (preview != null) { Destroy(preview.gameObject); preview = null; }
                return;
            }
            if (preview == null || preview.Spec != draft)
            {
                if (preview != null) Destroy(preview.gameObject);
                preview = ObjectView.Create(null, draft, "Object Being Matched");
                var mark = GameObject.Find("Box Mark");
                Vector3 at = mark != null ? mark.transform.position : new Vector3(0f, 0f, 0.45f);
                preview.transform.SetPositionAndRotation(at, Quaternion.identity);
            }
            var s = ObjectService.Find(draft.id);
            var obj = Objects;
            if (s != null && s.Shown && obj != null)
            {
                obj.PlaceLive(preview, s);
                preview.SetLook(s.Live ? ObjectView.Look.Solid : ObjectView.Look.Held);
            }
            else preview.SetLook(ObjectView.Look.Solid);
        }

        void UpdatePicking()
        {
            if (picking < 0 || draft == null || preview == null) return;
            if (!pointer.HasRay || !pointer.Pressed) return;
            if (!ObjectPointer.Hit(preview, pointer.Ray, out var point, out var normal)) return;
            draft.grab[picking].Point = point;
            draft.grab[picking].Normal = normal;
            picking = picking + 1 < draft.grab.Count && draft.grab[picking + 1].p.All(v => v == 0f) ? picking + 1 : -1;
            PreviewChanged();
        }

        void UpdateTouch()
        {
            if (draft == null || !pointer.Pressed) return;
            var ms = draft.markers;
            if (touchPicking < 0 || touchPicking >= ms.Count) return;
            var m = ms[touchPicking];
            bool done;
            if (pointer.Touching)
            {
                var obj = Objects;
                var cal = obj != null ? obj.Calibration : null;
                var space = obj != null ? obj.TrackingSpace : null;
                if (cal == null || space == null)
                {
                    touchNote = "Line the room up with the Kinect first (Calibrate on the home page).";
                    RefreshTouch();
                    return;
                }
                ObjectFrames.FromTracking(cal, new Pose(space.InverseTransformPoint(pointer.Tip), Quaternion.identity), out var kinect, out _);
                touches[m.id] = kinect;
                int moved = MarkerTouch.Apply(draft, touches, ObjectService.Find(draft.id), out float rms, out string refused);
                done = moved > 0 && string.IsNullOrEmpty(refused);
                if (!string.IsNullOrEmpty(refused))
                {
                    touches.Remove(m.id);
                    touchNote = $"{refused} was touched too far from where it should be. Touch its centre again.";
                }
                else if (moved == 0) { touchNote = "Touch two more markers, or hold the object where the cameras see it."; done = true; }
                else touchNote = rms >= 0f ? $"The touches agree within {rms * 100f:0.0} cm." : "";
            }
            else
            {
                if (preview == null || !pointer.HasRay || !ObjectPointer.Hit(preview, pointer.Ray, out var local, out _)) return;
                done = MarkerTouch.Place(m, local);
                touchNote = done ? "" : "That spot is on another side. Click on the side the marker is on.";
            }
            if (done)
            {
                int next = -1;
                for (int i = 1; i <= ms.Count && next < 0; i++)
                {
                    int k = (touchPicking + i) % ms.Count;
                    if (string.IsNullOrEmpty(ms[k].touched)) next = k;
                }
                touchPicking = next;
            }
            SaveDraft();
            PreviewChanged();
            RefreshTouch();
        }

        void Refresh()
        {
            switch (page)
            {
                case P.List: RefreshList(); break;
                case P.Library: RefreshLibrary(); break;
                case P.Print: RefreshPrint(); break;
                case P.Stick: RefreshStick(); break;
                case P.Markers: RefreshMarkers(); break;
                case P.Have: RefreshHave(); break;
                case P.Touch: RefreshTouch(); break;
                case P.Grab: RefreshGrab(); break;
                case P.Check: RefreshCheck(); break;
            }
        }

        void RefreshPrint()
        {
            if (draft == null) return;
            int n = draft.markers.Count;
            printText.text = $"Print this file at actual size (100%), not fit to page: the bar at the top of each page must measure 100 mm. " +
                             $"It holds {UiCopy.Plural(n, "marker")}, each named for the side it goes on.";
            var r = sheet;
            if (sheetBusy) printStatus.text = "Making the print file.";
            else if (r == null) printStatus.text = "";
            else if (!r.ok) printStatus.text = r.message;
            else
            {
                printStatus.text = r.pages == 1 ? "Saved, one page." : $"Saved, {r.pages} pages.";
                printFile.text = Path.GetFileName(r.pdf);
                if (shownSheet != r.png + r.pages + paper)
                {
                    shownSheet = r.png + r.pages + paper;
                    LoadSheetPicture(r.png);
                    ObjectView.ForgetMarkerPictures();
                }
            }
        }

        void LoadSheetPicture(string path)
        {
            try
            {
                if (!File.Exists(path)) return;
                if (sheetPicture == null) sheetPicture = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "Marker Sheet" };
                sheetPicture.LoadImage(File.ReadAllBytes(path));
                sheetImage.texture = sheetPicture;
                float aspect = sheetPicture.width / (float)Mathf.Max(1, sheetPicture.height);
                float h = 440f, w = h * aspect;
                if (w > 300f) { w = 300f; h = w / aspect; }
                UiKit.Place(sheetImage.rectTransform, new Vector2(14f + (300f - w) / 2f, 12f + (440f - h) / 2f), new Vector2(w, h));
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning("[XRE] Sheet picture not shown: " + e.Message);
            }
        }

        void RefreshStick()
        {
            if (draft == null) return;
            var ms = draft.markers;
            for (int i = 0; i < MarkerLines; i++)
            {
                bool has = i < ms.Count;
                markerLines[i].gameObject.SetActive(has);
                if (!has) continue;
                var m = ms[i];
                string where = !string.IsNullOrEmpty(m.label) ? m.label : ObjectLibrary.FaceWords(m.face);
                string arrow = m.face == "top" || m.face == "bottom" ? "arrow to the back" : "arrow up";
                markerLines[i].text = $"Code {m.id}: {where}, {arrow}, {m.size * 1000f:0} mm";
            }
            if (ms.Count > MarkerLines) markerLines[MarkerLines - 1].text = $"and {UiCopy.Plural(ms.Count - MarkerLines + 1, "more marker")} on the print file";
            if (string.IsNullOrEmpty(stickStatus.text) || stickStatus.text.StartsWith("Only"))
                stickStatus.text = "Only if the printed black square differs from the size on its tab.";
        }

        void RefreshTouch()
        {
            if (draft == null) return;
            var ms = draft.markers;
            int first = Mathf.Clamp(touchPicking - TouchRows + 1, 0, Mathf.Max(0, ms.Count - TouchRows));
            for (int i = 0; i < TouchRows; i++)
            {
                int k = first + i;
                bool has = k < ms.Count;
                touchRows[i].gameObject.SetActive(has);
                if (!has) continue;
                var m = ms[k];
                touchTitles[i].text = $"Code {m.id}: " + (!string.IsNullOrEmpty(m.label) ? m.label : ObjectLibrary.FaceWords(m.face));
                touchMetas[i].text = k == touchPicking ? "Touch its centre now" : !string.IsNullOrEmpty(m.touched) ? "Touched" : "Not touched yet";
                UiKit.SetVariant(touchRows[i], k == touchPicking ? UiVariant.Chosen : UiVariant.Row);
            }
            int done = ms.Count(m => !string.IsNullOrEmpty(m.touched));
            touchStatus.text = (touchNote.Length > 0 ? touchNote + " " : "") + $"{done} of {ms.Count} touched.";
        }

        void RefreshGrab()
        {
            if (draft == null) return;
            for (int i = 0; i < GrabRows; i++)
            {
                bool has = i < draft.grab.Count;
                grabRows[i].gameObject.SetActive(has);
                grabPointButtons[i].gameObject.SetActive(has);
                if (!has) continue;
                var g = draft.grab[i];
                grabTitles[i].text = g.name;
                grabMetas[i].text = i == picking ? "Click on the model" : $"{Cm(g.Point.x)}, {Cm(g.Point.y)}, {Cm(g.Point.z)} cm";
                UiKit.SetVariant(grabRows[i], i == picking ? UiVariant.Chosen : UiVariant.Row);
            }
            grabStatus.text = PcInput.Active ? "The mouse or the gamepad points; press to set." : DesktopView.HeadsetRunning ? "The wand's trigger sets the point." : "Click on the object to set the point.";
        }

        void RefreshCheck()
        {
            if (draft == null) return;
            if (!ObjectService.Answering)
            {
                checkChip.Set("Marker service starting", UiTone.Caution);
                ObjectService.EnsureRunning();
            }
            else
            {
                var s = ObjectService.Find(draft.id);
                if (s != null && s.Tracked) checkChip.Set(s.cameras == 1 ? "Tracked by 1 camera" : $"Tracked by {s.cameras} cameras", UiTone.Safe);
                else if (s != null && s.Carried) checkChip.Set("Carried, following the hands", UiTone.Safe);
                else if (s != null && s.Shown) checkChip.Set("Out of view for a moment", UiTone.Caution);
                else checkChip.Set("Not seen yet", UiTone.Caution);
            }
            var msg = ObjectService.Latest;
            var mine = new HashSet<int>(draft.markers.Select(m => m.id));
            var cams = msg?.cameras ?? new List<MarkerCameraState>();
            cameraList.SetCount(cams.Count);
            while (cameraLines.Count < cams.Count)
                cameraLines.Add(UiKit.OneLine(cameraList.Items, "Camera " + cameraLines.Count, "", Vector2.zero, new Vector2(904f, CameraLinePitch - 4f), UiKit.SizeLabel, UiKit.Text));
            for (int i = 0; i < cameraLines.Count; i++)
            {
                bool has = i < cams.Count;
                cameraLines[i].gameObject.SetActive(has);
                if (!has) continue;
                var at = cameraList.At(i);
                cameraLines[i].rectTransform.anchoredPosition = new Vector2(at.x, -at.y);
                var c = cams[i];
                var seen = (c.markers ?? new int[0]).Where(mine.Contains).ToList();
                string what = !c.placed ? "not placed yet: read the board on the calibration page"
                    : c.state == "standby" ? "resting between tests"
                    : seen.Count == 0 ? "sees none of its markers"
                    : "sees " + string.Join(", ", seen);
                cameraLines[i].text = $"{c.name}: {what}";
                cameraLines[i].color = seen.Count > 0 ? UiKit.Safe : UiKit.Text;
            }
            checkStatus.text = cams.Count == 0 ? UiCopy.ServicesPlace("No camera answers. Start the cameras on the Cameras and tracking page.") :
                "Done adds it to the step. It can be checked again later from the step's objects.";
        }

        static string Cm(float metres) => (metres * 100f).ToString("0.#", CultureInfo.InvariantCulture);

        static bool TryCm(string s, out float metres)
        {
            metres = 0f;
            if (!float.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out float cm)) return false;
            if (cm < 1f || cm > 400f) return false;
            metres = cm / 100f;
            return true;
        }
    }
}
