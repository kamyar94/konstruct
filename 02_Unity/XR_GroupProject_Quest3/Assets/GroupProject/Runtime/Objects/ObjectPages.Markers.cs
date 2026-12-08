using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // Object marker setup without reprinting: printed sets or camera-read codes fitted to the object
    public sealed partial class ObjectPages
    {
        const int SetRows = 3, HaveLines = 6;

        // Which markers
        readonly List<Button> setButtons = new List<Button>();
        readonly List<TMP_Text> setTitles = new List<TMP_Text>(), setMetas = new List<TMP_Text>();
        List<PrintedSet> sets = new List<PrintedSet>();
        Button seenButton;
        TMP_Text seenTitle, seenMeta, markersStatus;
        // The markers on it
        readonly List<TMP_Text> haveLines = new List<TMP_Text>();
        TMP_InputField haveSize;
        TMP_Text haveStatus, haveHint;
        Button fitButton;
        ObjectModelView haveModel, grabModel;
        volatile FitResult pendingFit;
        bool fitting, printing;
        string fitNote = "";

        void BuildMarkers()
        {
            var rt = NewPage(P.Markers, "Which markers are on it", "Back", () => Show(P.Size), out _);
            StepLine(rt, P.Markers);
            UiKit.Paragraph(rt, "Body", "Use markers you printed before, or the codes the cameras read on it. A new print is only needed for markers you do not have.",
                new Vector2(48f, 140f), new Vector2(904f, 70f), UiKit.SizeLabel, UiKit.Text);
            for (int i = 0; i < SetRows; i++)
            {
                int row = i;
                var b = UiParts.Row(rt, "Set " + i, new Vector2(48f, 222f + i * 92f), new Vector2(904f, 80f), () => UseSet(row), out var title, out var meta);
                setButtons.Add(b);
                setTitles.Add(title);
                setMetas.Add(meta);
            }
            seenButton = UiParts.Row(rt, "Seen Codes", new Vector2(48f, 498f), new Vector2(904f, 80f), UseSeen, out seenTitle, out seenMeta);
            markersStatus = UiKit.OneLine(rt, "Status", "", new Vector2(48f, 586f), new Vector2(560f, 34f), UiKit.SizeCaption, UiKit.Muted);
            UiKit.Button(rt, "Print New", "Print new markers", new Vector2(632f, 632f), new Vector2(320f, 88f), UiVariant.Secondary, PrintNew);
        }

        void BuildHave()
        {
            var rt = NewPage(P.Have, "The markers on it", "Back", () => Show(printing ? P.Stick : P.Markers), out _);
            StepLine(rt, P.Have);
            UiKit.Paragraph(rt, "Body", "Put it where the cameras see it, two sides toward them, and Fit. Each marker read shows on it in the room.",
                new Vector2(48f, 140f), new Vector2(472f, 96f), UiKit.SizeCaption, UiKit.Text);
            for (int i = 0; i < HaveLines; i++)
                haveLines.Add(UiKit.OneLine(rt, "Marker " + i, "", new Vector2(48f, 244f + i * 40f), new Vector2(472f, 36f), UiKit.SizeCaption, UiKit.Text));
            UiKit.FieldLabel(rt, "Black square as printed (mm)", new Vector2(48f, 486f), 472f);
            haveSize = UiKit.Input(rt, "Black Square Field", "mm", new Vector2(48f, 522f), new Vector2(200f, 64f), UiKit.SizeBody, false);
            haveSize.contentType = TMP_InputField.ContentType.DecimalNumber;
            haveHint = UiKit.Paragraph(rt, "Measured", "", new Vector2(264f, 522f), new Vector2(256f, 96f), UiKit.SizeCaption, UiKit.Muted);
            haveModel = ObjectModelView.Create(rt, "Model", new Vector2(540f, 140f), new Vector2(412f, 300f));
            haveModel.Clicked += PlaceClicked;
            haveStatus = UiKit.Paragraph(rt, "Status", "", new Vector2(540f, 448f), new Vector2(412f, 104f), UiKit.SizeCaption, UiKit.Muted);
            fitButton = UiKit.Button(rt, "Fit", "Fit to the markers seen", new Vector2(540f, 560f), new Vector2(412f, 64f), UiVariant.Secondary, FitNow);
            Primary(rt, "Next", "Next: where it is held", () => { ApplySize(); SaveDraft(); Show(P.Grab); });
        }

        void StepLine(RectTransform rt, P p)
        {
            stepLines[p] = UiKit.OneLine(rt, "Tutorial Step", "", new Vector2(48f, 100f), new Vector2(400f, 30f), UiKit.SizeCaption, UiKit.Accent, true);
        }

        // The step of the tutorial a page is, on the path taken
        void ShowStep(P p)
        {
            if (!stepLines.TryGetValue(p, out var t)) return;
            int n = printing
                ? p switch { P.Size => 1, P.Markers => 2, P.Print => 3, P.Stick => 4, P.Have => 5, P.Touch => 5, P.Grab => 6, P.Check => 7, _ => 0 }
                : p switch { P.Size => 1, P.Markers => 2, P.Have => 3, P.Touch => 3, P.Grab => 4, P.Check => 5, _ => 0 };
            bool show = n > 0 && !draftInStep && !draftSaved && !(draftVirtual && p == P.Size);
            t.gameObject.SetActive(show);
            if (show) t.text = $"Step {n} of {(printing ? 7 : 5)}";
        }

        IEnumerable<SeenMarker> SeenNow()
        {
            var m = ObjectService.Latest;
            return m?.markers_seen ?? Enumerable.Empty<SeenMarker>();
        }

        void UseSet(int row)
        {
            if (draft == null || row >= sets.Count) return;
            Choose(sets[row].markers);
        }

        void UseSeen()
        {
            if (draft == null) return;
            var seen = SeenNow().Where(s => s.id >= ObjectLibrary.FirstId).GroupBy(s => s.id).Select(g => g.First()).OrderBy(s => s.id).ToList();
            if (seen.Count == 0)
            {
                markersStatus.text = "No code is read yet. Put the object where the cameras see it.";
                return;
            }
            Choose(seen.Select(s => new PrintedMarker { id = s.id, face = s.face ?? "", size = s.size > 0f ? s.size : 0.10f }).ToList());
        }

        void Choose(List<PrintedMarker> chosen)
        {
            chosen = TakeOverOwner(chosen);
            ObjectLibrary.UseMarkers(draft, chosen);
            printing = false;
            AfterChoosing();
        }

        // A code belongs to one real object
        List<PrintedMarker> TakeOverOwner(List<PrintedMarker> chosen)
        {
            var ids = new HashSet<int>(chosen.Select(m => m.id));
            var owner = ObjectStore.Load().objects.Where(o => o.id != draft.id && o.matched && o.markers.Any(m => ids.Contains(m.id)))
                .OrderByDescending(o => o.markers.Count(m => ids.Contains(m.id))).FirstOrDefault();
            fitNote = "";
            if (owner == null) return chosen;
            draft.id = owner.id;
            fitNote = $"These markers are {owner.name}'s: it is set up again.";
            var all = new List<PrintedMarker>(chosen);
            foreach (var m in owner.markers)
                if (!ids.Contains(m.id)) all.Add(new PrintedMarker { id = m.id, face = m.face, size = m.size, label = m.label });
            return all;
        }

        void AfterChoosing()
        {
            SaveDraft();
            pendingFit = null;
            haveSize.text = draft.markers.Count > 0 ? (draft.markers.Max(m => m.size) * 1000f).ToString("0.#", CultureInfo.InvariantCulture) : "";
            haveStatus.text = fitNote;
            Show(P.Have);
        }

        void PrintNew()
        {
            if (draft == null) return;
            ObjectLibrary.LayMarkers(draft, AllKnown());
            if (draft.markers.Count == 0)
            {
                markersStatus.text = "No side of this object is large enough for a marker. Check the sizes.";
                return;
            }
            printing = true;
            touches.Clear();
            touchPicking = 0;
            SaveDraft();
            MakeSheet();
            Show(P.Print);
        }

        // The black square entered
        void ApplySize()
        {
            if (draft == null || draft.markers.Count == 0) return;
            if (!float.TryParse((haveSize.text ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out float mm) || mm < 10f || mm > 300f) return;
            float largest = draft.markers.Max(m => m.size);
            float k = mm / 1000f / largest;
            if (Mathf.Abs(k - 1f) < 0.005f) return;
            foreach (var m in draft.markers) m.size = (float)System.Math.Round(m.size * k, 4);
        }

        void FitNow()
        {
            if (draft == null || fitting) return;
            ApplySize();
            SaveDraft();
            fitting = true;
            haveStatus.text = "Watching the markers for a few seconds. Keep the object still.";
            ObjectService.Fit(draft.id, 2.5f, r => { pendingFit = r; });
        }

        // On the main thread
        void TakeFit()
        {
            var r = pendingFit;
            if (r == null) return;
            pendingFit = null;
            fitting = false;
            if (draft == null) return;
            int moved = 0;
            if (r.markers != null)
                foreach (var f in r.markers)
                {
                    var m = draft.markers.FirstOrDefault(x => x.id == f.id);
                    if (m == null || f.center == null || f.center.Length < 3 || r.used == null || !r.used.Contains(f.id)) continue;
                    m.face = f.face;
                    m.center = f.center;
                    m.normal = f.normal;
                    m.up = f.up;
                    m.touched = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    moved++;
                }
            string sizes = r.sizes_seen_mm != null && r.sizes_seen_mm.Count > 0
                ? $" Measured: {r.sizes_seen_mm.Select(s => s.mm).OrderBy(v => v).ElementAt(r.sizes_seen_mm.Count / 2):0} mm." : "";
            haveStatus.text = (string.IsNullOrEmpty(r.message) ? "" : r.message) + sizes;
            haveStatus.color = r.ok ? UiKit.Safe : UiKit.Caution;
            if (moved > 0)
            {
                SaveDraft();
                PreviewChanged();
            }
        }

        // A click on the model on the tablet
        void PlaceClicked(Vector3 point, Vector3 normal)
        {
            if (draft == null) return;
            string face = ObjectLibrary.FaceNames.OrderByDescending(f => Vector3.Dot(ObjectLibrary.Face(f).normal, normal)).First();
            var m = draft.markers.FirstOrDefault(x => x.face == face);
            if (m == null)
            {
                haveStatus.text = "No marker is on that side.";
                return;
            }
            if (MarkerTouch.Place(m, point))
            {
                haveStatus.text = $"Code {m.id} placed where you clicked.";
                SaveDraft();
                PreviewChanged();
            }
        }

        void RefreshMarkers()
        {
            sets = ObjectStore.LoadSets();
            for (int i = 0; i < SetRows; i++)
            {
                bool has = i < sets.Count;
                setButtons[i].gameObject.SetActive(has);
                if (!has) continue;
                var e = sets[i];
                int read = SeenNow().Count(s => e.markers.Any(m => m.id == s.id));
                setTitles[i].text = string.IsNullOrEmpty(e.name) ? "Printed markers" : e.name;
                setMetas[i].text = $"{e.Codes}, {e.Sizes}" + (read > 0 ? $", {read} read by the cameras now" : "");
            }
            var known = new HashSet<int>(sets.SelectMany(e => e.markers.Select(m => m.id)));
            var other = SeenNow().Select(s => s.id).Where(i => !known.Contains(i)).Distinct().OrderBy(i => i).ToList();
            seenButton.gameObject.SetActive(other.Count > 0);
            seenTitle.text = "The codes the cameras read now";
            seenMeta.text = other.Count > 0 ? "codes " + string.Join(", ", other) : "";
            markersStatus.text = !ObjectService.Answering ? "The marker service is starting." : sets.Count == 0 && other.Count == 0 ? "No printed markers yet, and no code read." : "";
        }

        void RefreshHave()
        {
            if (draft == null) return;
            var ms = draft.markers;
            for (int i = 0; i < HaveLines; i++)
            {
                bool has = i < ms.Count;
                haveLines[i].gameObject.SetActive(has);
                if (!has) continue;
                var m = ms[i];
                var s = ObjectService.Seen(m.id);
                string where = !string.IsNullOrEmpty(m.label) ? m.label : ObjectLibrary.FaceWords(m.face);
                string seen = s == null ? "not read" : s.cameras == 1 ? $"read by 1 camera, {s.pixels:0} px" : $"read by {s.cameras} cameras, {s.pixels:0} px";
                haveLines[i].text = $"Code {m.id}, {where}: {seen}";
                haveLines[i].color = s == null ? UiKit.Muted : s.pixels > 0f && s.pixels < 20f ? UiKit.Caution : UiKit.Text;
            }
            var measured = ms.Select(m => ObjectService.Seen(m.id)).Where(s => s != null && s.size_seen > 0f).Select(s => s.size_seen * 1000f).ToList();
            var small = ms.Select(m => ObjectService.Seen(m.id)).Where(s => s != null && s.pixels > 0f && s.pixels < 20f).ToList();
            haveHint.text = measured.Count > 0 ? $"The cameras measure about {measured.OrderBy(v => v).ElementAt(measured.Count / 2):0} mm."
                : small.Count > 0 ? "Small in the pictures: nearer the Kinect, or larger markers, read better." : "";
            fitButton.interactable = !fitting && ObjectService.Answering;
            UiKit.SetLabel(fitButton, fitting ? "Fitting" : "Fit to the markers seen");
            if (!ObjectService.Answering && string.IsNullOrEmpty(haveStatus.text)) haveStatus.text = "The marker service is starting.";
        }
    }
}
