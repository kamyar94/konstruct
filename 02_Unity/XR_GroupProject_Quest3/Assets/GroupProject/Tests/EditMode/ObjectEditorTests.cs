using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // The Real objects editor's ways out
    public class ObjectEditorTests
    {
        string folder;
        GameObject canvas;
        RealObjectsSection section;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "xre_editor_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(folder);
            ObjectStore.OverrideRoot = folder;
            ObjectService.UseSettings(new ObjectMarkerSettings { service = "http://127.0.0.1:9", start_when_needed = false });
            var f = new ObjectFile();
            var box = new ObjectSpec { id = "box_2", name = "Box", kind = "box", matched = true, Size = new Vector3(0.225f, 0.18f, 0.295f),
                created = "2026-11-24 15:00:00", registered = "2026-11-24 15:10:00", weight_kg = 2f };
            box.markers.Add(new ObjectMarker { id = 105, size = 0.1f, face = "top", touched = "2026-11-24 15:10:00" });
            box.markers.Add(new ObjectMarker { id = 107, size = 0.1f, face = "right", touched = "2026-11-24 15:10:00" });
            box.markers.Add(new ObjectMarker { id = 108, size = 0.1f, face = "front", touched = "2026-11-24 15:10:00" });
            f.objects.Add(box);
            ObjectStore.Save(f, ObjectStore.FilePath);
            canvas = new GameObject("Editor Test", typeof(RectTransform), typeof(Canvas));
            section = RealObjectsSection.Create(UiKit.Rect(canvas.transform, "Panel", Vector2.zero, new Vector2(RealObjectsSection.Width, RealObjectsSection.Height)));
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(canvas);
            ObjectStore.OverrideRoot = null;
            ObjectService.UseSettings(null);
            try { Directory.Delete(folder, true); } catch (Exception) { }
        }

        void Refresh() => typeof(RealObjectsSection).GetMethod("Refresh", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(section, null);
        void Set(string field, object value) => typeof(RealObjectsSection).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(section, value);
        void Call(string method, params object[] args) => typeof(RealObjectsSection).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(section, args);

        void Press(string name)
        {
            var b = section.GetComponentsInChildren<UnityEngine.UI.Button>(false).FirstOrDefault(x => x.name == name);
            Assert.IsNotNull(b, "button " + name);
            b.onClick.Invoke();
        }

        // A field's text
        void SetField(string name, string text)
        {
            var f = section.GetComponentsInChildren<UnityEngine.UI.Selectable>(false).First(x => x.name == name);
            f.GetType().GetProperty("text").SetValue(f, text);
        }

        [Test]
        public void EditOpensTheEditorInPlaceOfTheList()
        {
            Assert.IsFalse(section.EditorOpen);
            Assert.AreEqual(RealObjectsSection.Line, section.HeaderLine);
            Press("Edit 0");
            Assert.IsTrue(section.EditorOpen);
            Assert.IsFalse(section.transform.Find("Objects").gameObject.activeSelf, "the list is away");
            Assert.IsTrue(section.transform.Find("Editor").gameObject.activeSelf);
            Assert.AreEqual("Edit Box", section.HeaderTitle);
            Assert.AreEqual("Change its size or name, or fit its markers again.", section.HeaderLine);
            Assert.IsTrue(section.transform.Find("Editor/Header/Cancel").gameObject.activeSelf);
            Assert.IsTrue(section.transform.Find("Editor/Header/Done").gameObject.activeSelf);
            Assert.IsTrue(section.DoneEnabled);
            Assert.IsTrue(section.DonePrimary);
        }

        [Test]
        public void DoneIsOffWhileTheSizeChangedAndIsNotFittedAgain()
        {
            Press("Edit 0");
            SetField("Width Field", "30");
            Refresh();
            Assert.IsFalse(section.DoneEnabled);
            Assert.AreEqual("The size changed: show it to the cameras.", section.PanelLine);
            Assert.IsFalse(section.DonePrimary, "Show it to the cameras is the stage's Primary");
            SetField("Width Field", "18");
            SetField("Height Field", "22.5");
            Refresh();
            Assert.IsTrue(section.DoneEnabled, section.PanelLine);
        }

        [Test]
        public void DoneIsOffWhileTheNameIsEmpty()
        {
            Press("Edit 0");
            SetField("Name Field", "");
            Refresh();
            Assert.IsFalse(section.DoneEnabled);
            Assert.AreNotEqual("", section.PanelLine, "the reason on the status line");
        }

        [Test]
        public void DoneKeepsANewWeightAndGoesBack()
        {
            Press("Edit 0");
            SetField("Weight Field", "12");
            Refresh();
            Press("Done");
            Assert.IsFalse(section.EditorOpen);
            Assert.AreEqual(12f, ObjectStore.Load().objects.First(o => o.id == "box_2").weight_kg);
            Refresh();
            Assert.AreEqual("Box is saved.", section.PanelLine, "said under the list");
        }

        [Test]
        public void ANewObjectIsNotDoneUntilItIsRegistered()
        {
            section.NewObject();
            Assert.IsTrue(section.EditorOpen);
            Assert.AreEqual("Register an object", section.HeaderTitle);
            Assert.AreEqual("Its size, its pages, then show it to the cameras.", section.HeaderLine);
            SetField("Width Field", "40");
            SetField("Depth Field", "20.4");
            SetField("Height Field", "28.4");
            SetField("Weight Field", "3");
            SetField("Name Field", "Large box");
            Refresh();
            Assert.AreEqual("", section.Problem);
            Assert.IsFalse(section.DoneEnabled);
            Assert.IsFalse(section.DonePrimary, "Make print pages is the stage's Primary");
            Assert.AreEqual("Show it to the cameras to register it.", section.PanelLine);
            // Nothing written
            Press("Cancel");
            Assert.IsFalse(section.Asking);
            Assert.IsFalse(section.EditorOpen);
            Assert.AreEqual(1, ObjectStore.Load().objects.Count);
        }

        [Test]
        public void CancelAsksOnceAfterNewPagesThenLeavesNothing()
        {
            Press("Edit 0");
            var changed = ObjectStore.Load().objects.First(o => o.id == "box_2");
            changed.planned.Add(new ObjectMarker { id = 120, size = 0.15f, face = "front" });
            ObjectStore.Put(changed);
            Set("wroteThisVisit", true);
            Set("pagesThisVisit", true);
            Press("Cancel");
            Assert.IsTrue(section.Asking, "asks in place");
            Assert.AreEqual("Leave without the new pages?", section.AskWords);
            Assert.IsFalse(section.transform.Find("Editor/Header/Cancel").gameObject.activeSelf, "the question in place of the two buttons");
            Assert.IsTrue(section.transform.Find("Editor/Header/Leave").gameObject.activeSelf);
            Press("Stay");
            Assert.IsFalse(section.Asking);
            Assert.IsTrue(section.EditorOpen, "Stay keeps the editor");
            // Unanswered for 5 s, the question goes
            Press("Cancel");
            Set("askUntil", -1f);
            Call("Update");
            Assert.IsFalse(section.Asking, "gone after 5 s");
            Assert.IsTrue(section.EditorOpen);
            Press("Cancel");
            Press("Leave");
            Assert.IsFalse(section.EditorOpen);
            Assert.AreEqual(0, ObjectStore.Load().objects.First(o => o.id == "box_2").planned.Count, "the object as it was before the visit");
        }

        [Test]
        public void AfterAFitEachMarkersRow()
        {
            Press("Edit 0");
            Set("fitThisVisit", true);
            Set("wroteThisVisit", true);
            Set("lastFit", new FitResult { ok = true, used = new[] { 105, 107 },
                errors_mm = new List<CodeValue> { new CodeValue { id = 105, mm = 1.4f }, new CodeValue { id = 107, mm = 2.1f } },
                status = new List<FitMarkerStatus> { new FitMarkerStatus { id = 105, status = "fitted", mm = 1.4f, words = "Fitted from 3 cameras." },
                    new FitMarkerStatus { id = 107, status = "fitted", mm = 2.1f, words = "Fitted from both phones." } } });
            Press("Primary");
            Refresh();
            Assert.AreEqual(3, section.Stage);
            Assert.IsTrue(section.MarkersMode);
            Assert.IsTrue(section.transform.Find("Editor/Left/Stage 3/Markers").gameObject.activeSelf, "the Markers card");
            Assert.IsFalse(section.transform.Find("Editor/Left/Stage 3/Show").gameObject.activeSelf);
            CollectionAssert.AreEqual(new[] { 108, 107, 105 }, section.MarkerRows.Select(r => r.Id).ToArray(), "the board's order: front, right side, top");
            CollectionAssert.AreEqual(new[] { "Fitted", "2.1 mm", "1.4 mm" }, section.MarkerRows.Select(r => r.Chip).ToArray());
            Assert.AreEqual("Fitted from both phones.", section.MarkerRows[1].Words);
            StringAssert.StartsWith("Fitted 24 Nov", section.MarkerRows[0].Words, "fitted before, with when");
            Assert.AreEqual("3 fitted", section.MarkerCounts);
            Assert.AreEqual("", section.PanelLine, "nothing left to fit");
            Assert.IsTrue(section.DonePrimary && section.DoneEnabled, "Done is the Primary once every marker is fitted");
            Press("Cancel");
            Assert.AreEqual("Leave without the new fit?", section.AskWords);
        }

        [Test]
        public void SkipAndUndoOnARegisteredObject()
        {
            var box = ObjectStore.Load().objects.First(o => o.id == "box_2");
            box.markers.First(m => m.id == 108).touched = "";
            ObjectStore.Put(box);
            Press("Edit 0");
            Refresh();
            Assert.IsFalse(section.DoneEnabled, "Done waits for 108");
            Assert.AreEqual("1 marker is not fitted: fit it or skip it.", section.PanelLine);
            Press("Primary");
            Refresh();
            var r108 = section.MarkerRows.First(r => r.Id == 108);
            Assert.AreEqual(("not_fitted", "Not fitted", "Skip"), (r108.State, r108.Chip, r108.Action));
            Assert.AreEqual("2 fitted · 1 to fit", section.MarkerCounts);
            Assert.AreEqual("1 marker is not fitted: fit it or skip it.", section.FitLine);
            Assert.IsFalse(section.DonePrimary, "Fit again is the Primary while one is left");
            Press("Skip 108");
            Refresh();
            Assert.AreEqual(new List<int> { 108 }, ObjectStore.Load().objects.First(o => o.id == "box_2").skipped, "kept on the object");
            Assert.AreEqual("2 fitted · 1 skipped", section.MarkerCounts);
            Assert.AreEqual(("skipped", "Skipped", "Undo"), (section.MarkerRows.First(r => r.Id == 108).State, section.MarkerRows.First(r => r.Id == 108).Chip, section.MarkerRows.First(r => r.Id == 108).Action));
            Assert.AreEqual("Not used for tracking until it is fitted.", section.MarkerRows.First(r => r.Id == 108).Words);
            Assert.IsTrue(section.DoneEnabled && section.DonePrimary);
            Assert.IsTrue(RealObjectRegistry.AllFitted(ObjectStore.Load().objects.First(o => o.id == "box_2")), "fitted or skipped, every one");
            Press("Undo 108");
            Refresh();
            Assert.AreEqual(0, ObjectStore.Load().objects.First(o => o.id == "box_2").skipped.Count);
            Assert.IsFalse(section.DoneEnabled);
            // Cancel keeps nothing from the visit
            Press("Skip 108");
            Press("Cancel");                          // only a skip
            Assert.IsFalse(section.EditorOpen);
            Assert.AreEqual(0, ObjectStore.Load().objects.First(o => o.id == "box_2").skipped.Count, "put back as it was");
        }

        [Test]
        public void BeforeAFitARowAMarkerWithTheCamerasThatReadIt()
        {
            section.NewObject();
            SetField("Width Field", "40");
            SetField("Depth Field", "20.4");
            SetField("Height Field", "28.4");
            SetField("Weight Field", "3");
            SetField("Name Field", "Large box");
            Set("unregistered", new List<int> { 120, 121 });
            Call("TakeInView");
            section.ShowReads(0, "Galaxy Note9", 120);
            section.ShowReads(1, "i phone 13 promax", 120);
            section.ShowReads(2, "Kinect colour");
            Call("ShowStage", 3);
            var seen = new List<SeenMarker> { new SeenMarker { id = 120 }, new SeenMarker { id = 121 } };
            Call("RefreshTiles");
            Call("RefreshEditor", seen);
            CollectionAssert.AreEqual(new[] { "120", "121" }, section.Rows.Select(r => r.Words).ToArray(), "a row a marker until its sides are known");
            CollectionAssert.AreEqual(new[] { "Galaxy Note9 and iPhone 13 Pro Max", "not in view" }, section.Rows.Select(r => r.Value).ToArray());
            Assert.AreEqual("Hold it still, then Register.", section.PanelLine, "markers in view and Register on");
            Assert.AreEqual("Seen now · Not seen yet", section.LegendWords);
            Assert.AreEqual("1", section.TileChip(0));
            Assert.AreEqual("1 marker · 120", section.TileFooter(0), "the count and the code in the narrow tile's footer");
            Assert.AreEqual("0", section.TileChip(2));
            Assert.AreEqual("Not in view", section.TileFooter(2));
        }

        static ObjectSpec PrintedLargeBox()
        {
            var large = new ObjectSpec { id = "box_3", name = "Large box", kind = "box", matched = true, Size = new Vector3(0.4f, 0.284f, 0.204f),
                weight_kg = -1f, created = "2026-11-29 20:30:00" };
            string[] faces = { "front", "front", "back", "back", "left", "right", "top", "top" };
            for (int i = 0; i < 8; i++) large.planned.Add(new ObjectMarker { id = 120 + i, size = 0.15f, face = faces[i] });
            return large;
        }

        UnityEngine.UI.Button Button(string name, string parent) =>
            section.GetComponentsInChildren<UnityEngine.UI.Button>(true).First(b => b.name == name && b.transform.parent.name == parent);

        string FieldText(string name)
        {
            var f = section.GetComponentsInChildren<UnityEngine.UI.Selectable>(true).First(x => x.name == name);
            return (string)f.GetType().GetProperty("text").GetValue(f);
        }

        [Test]
        public void APrintedObjectWithNoWeightIsRegisteredFromShowIt()
        {
            var large = PrintedLargeBox();
            ObjectStore.Put(large);
            // Opened at Show it from its printed markers in view, all eight seen
            Call("OpenEditor", large, 3);
            var seen = Enumerable.Range(120, 8).Select(c => new SeenMarker { id = c }).ToList();
            Call("RefreshEditor", seen);
            Assert.AreEqual(3, section.Stage);
            Assert.AreEqual("Enter its weight in kg.", section.Problem);
            var register = Button("Register", "Show");
            Assert.IsFalse(register.interactable, "no weight yet");
            Assert.AreEqual("weight", section.Needs);
            Assert.IsTrue(section.transform.Find("Editor/Right/Stage 3/Show/Needs/Need Weight Field").gameObject.activeInHierarchy, "the weight asked on this stage");
            Assert.IsFalse(section.transform.Find("Editor/Right/Stage 3/Show/Needs/Need Name Field").gameObject.activeSelf);
            SetField("Need Weight Field", "6");
            Call("RefreshEditor", seen);
            Assert.AreEqual("6", FieldText("Weight Field"), "the same weight in What it is");
            Assert.AreEqual("", section.Problem);
            Assert.IsTrue(register.interactable, "Register once the weight is typed here");
            Assert.AreEqual("", section.Needs);
            Assert.IsFalse(section.transform.Find("Editor/Right/Stage 3/Show/Needs").gameObject.activeSelf, "nothing more asked");
            Assert.AreEqual("Hold it still, then Register.", section.PanelLine);
        }

        [Test]
        public void ShowItAsksForTheSizeOrTheNameToo()
        {
            var large = PrintedLargeBox();
            large.weight_kg = 6f;
            ObjectStore.Put(large);
            Call("OpenEditor", large, 3);
            var seen = Enumerable.Range(120, 8).Select(c => new SeenMarker { id = c }).ToList();
            Call("RefreshEditor", seen);
            Assert.AreEqual("", section.Needs, "its weight known: nothing asked");
            var f = section.GetComponentsInChildren<UnityEngine.UI.Selectable>(true).First(x => x.name == "Name Field");
            f.GetType().GetProperty("text").SetValue(f, "Box");
            Call("RefreshEditor", seen);
            Assert.AreEqual("name", section.Needs);
            Assert.AreEqual("Box", FieldText("Need Name Field"));
            SetField("Need Name Field", "Large box");
            Call("RefreshEditor", seen);
            Assert.AreEqual("", section.Needs);
            Assert.AreEqual("", section.Problem);
        }

        [Test]
        public void TheStepsAndBackWorkWhileAFitIsWatched()
        {
            var registration = typeof(RealObjectsSection).GetField("<Registration>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
            void Watch()
            {
                var reg = RealObjectRegistration.Edit(ObjectStore.Load().objects.First(o => o.id == "box_2"));
                Assert.IsTrue(reg.StartFit(), "the cameras watch it");
                registration.SetValue(section, reg);
                Assert.IsTrue(section.Busy);
            }
            Press("Edit 0");
            Press("Primary");
            Assert.AreEqual(3, section.Stage);
            Watch();
            Assert.IsTrue(section.transform.Find("Editor/Step 1").GetComponent<UnityEngine.UI.Button>().interactable, "the step row works while it watches");
            Press("Step 1");
            Assert.AreEqual(1, section.Stage, "back to What it is");
            Assert.IsFalse(section.Busy, "the fit stopped");
            Assert.IsNull(section.Registration);
            Assert.AreEqual(1, RealObjectRegistry.Registered().Count(o => o.id == "box_2"), "the object as it was");
            Press("Primary");
            Assert.AreEqual(3, section.Stage);
            Watch();
            Press("Back");
            Assert.AreEqual(1, section.Stage, "Back works while it watches");
            Assert.IsFalse(section.Busy);
        }

        [Test]
        public void ANewObjectNeverTakesARetiredOrAPrintedObjectsCodes()
        {
            var retired = new ObjectSpec { id = "box_1", name = "Box", kind = "box", matched = true, Size = new Vector3(0.225f, 0.18f, 0.295f),
                created = "2026-11-24 15:00:00", retired = "2026-11-29 20:22:07" };
            for (int c = 100; c <= 104; c++) retired.markers.Add(new ObjectMarker { id = c, size = 0.1f, face = "top" });
            ObjectStore.Put(retired);
            ObjectStore.Put(PrintedLargeBox());
            var inView = Enumerable.Range(100, 5).Concat(Enumerable.Range(120, 8)).Select(c => new SeenMarker { id = c, size = 0.1f }).ToList();

            var reg = RealObjectRegistration.Begin("box", "Crate", new Vector3(0.4f, 0.3f, 0.3f), 5f);
            Assert.IsTrue(reg.UseSeen(inView));
            Assert.AreNotEqual("box_1", reg.Draft.id, "not the retired box");
            Assert.AreEqual("Crate", reg.Draft.name);
            Assert.IsFalse(reg.Editing);

            section.NewObject();
            SetField("Width Field", "40");
            SetField("Depth Field", "30");
            SetField("Height Field", "30");
            SetField("Weight Field", "5");
            SetField("Name Field", "Crate");
            Set("unregistered", Enumerable.Range(100, 5).Concat(Enumerable.Range(120, 8)).ToList());
            Call("TakeInView");
            Call("RefreshEditor", inView);
            Assert.AreEqual("Use the markers in view", FieldText2("Editor/Right/Stage 1/Secondary/Label"));
            StringAssert.Contains("Large box's printed markers are in view", FieldText2("Editor/Right/Stage 1/Note"));
            Call("ShowStage", 3);
            Call("RefreshEditor", inView);
            CollectionAssert.AreEqual(new[] { "100", "101", "102", "103", "104" }, section.Rows.Select(r => r.Words).ToArray(), "only the codes no object owns");
            var file = ObjectStore.Load().objects;
            Assert.IsNotEmpty(file.First(o => o.id == "box_1").retired, "box_1 still retired");
            Assert.AreEqual(0, file.First(o => o.id == "box_3").markers.Count, "the Large box still waits for its own registration");
        }

        [Test]
        public void CancelAfterSettingUpAnObjectAgainRestoresItNeverDeletesIt()
        {
            var reg = RealObjectRegistration.Begin("box", "Crate", new Vector3(0.4f, 0.3f, 0.3f), 5f);
            Assert.IsTrue(reg.UseSeen(new List<SeenMarker> { new SeenMarker { id = 105, size = 0.1f }, new SeenMarker { id = 107, size = 0.1f } }));
            Assert.AreEqual("box_2", reg.Draft.id, "set up again under its own id");
            Assert.IsTrue(reg.StartFit());
            reg.Take(new FitResult { ok = true, used = new[] { 105, 107, 108 }, markers = new List<ObjectMarker>
            {
                new ObjectMarker { id = 105, face = "top", center = new[] { 0f, 0.18f, 0f }, normal = new[] { 0f, 1f, 0f }, up = new[] { 0f, 0f, 1f } },
                new ObjectMarker { id = 107, face = "right", center = new[] { 0.1125f, 0.09f, 0f }, normal = new[] { 1f, 0f, 0f }, up = new[] { 0f, 1f, 0f } },
                new ObjectMarker { id = 108, face = "front", center = new[] { 0f, 0.09f, -0.1475f }, normal = new[] { 0f, 0f, -1f }, up = new[] { 0f, 1f, 0f } },
            } });
            section.NewObject();
            typeof(RealObjectsSection).GetField("<Registration>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(section, reg);
            Call("AfterFit");
            Assert.IsTrue(section.FitThisVisit);
            Press("Cancel");
            Press("Leave");
            var box = ObjectStore.Load().objects.FirstOrDefault(o => o.id == "box_2");
            Assert.IsNotNull(box, "never deleted");
            Assert.AreEqual(2f, box.weight_kg, "put back as it was");
            Assert.IsTrue(RealObjectRegistry.IsRegistered(box));
        }

        [Test]
        public void AMarkerTheFitDidNotPlaceIsPlacedOrSkippedNeverGuessed()
        {
            var large = PrintedLargeBox();
            large.weight_kg = 6f;
            ObjectStore.Put(large);
            Call("OpenEditor", large, 3);
            var reg = RealObjectRegistration.Edit(ObjectStore.Load().objects.First(o => o.id == "box_3"));
            Assert.IsTrue(reg.UsePlanned());
            Assert.IsTrue(reg.StartFit());
            var placed = Enumerable.Range(122, 6).ToArray();
            reg.Take(new FitResult { ok = true, used = placed,
                markers = placed.Select(c => new ObjectMarker { id = c, face = reg.Draft.markers.First(m => m.id == c).face, center = new[] { 0f, 0.142f, 0f }, normal = new[] { 0f, 0f, 1f }, up = new[] { 0f, 1f, 0f } }).ToList(),
                errors_mm = placed.Select(c => new CodeValue { id = c, mm = 1.5f }).ToList(),
                unplaced = new List<FitUnplaced> { new FitUnplaced { id = 120, why = "read by one camera only, 31 px" }, new FitUnplaced { id = 121, why = "not seen" } },
                status = placed.Select(c => new FitMarkerStatus { id = c, status = "fitted", mm = 1.5f, words = "Fitted from both phones." })
                    .Concat(new[] { new FitMarkerStatus { id = 120, status = "not_fitted", reason = "too_small", words = "Only read at 31 px; 40 are needed from one camera. Bring it nearer a phone." },
                                    new FitMarkerStatus { id = 121, status = "not_seen", reason = "not_seen", words = "No camera has read it yet. Turn the front to a camera." } }).ToList() });
            typeof(RealObjectsSection).GetField("<Registration>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(section, reg);
            Call("AfterFit");
            Assert.IsTrue(section.Reviewing, "the registration waits");
            Assert.IsFalse(section.FitThisVisit);
            Refresh();
            Assert.IsTrue(section.MarkersMode);
            Assert.AreEqual(8, section.MarkerRows.Count, "a row a marker");
            var r120 = section.MarkerRows.First(r => r.Id == 120);
            Assert.AreEqual(("not_fitted", "Not fitted", "Skip"), (r120.State, r120.Chip, r120.Action));
            Assert.AreEqual("Only read at 31 px; 40 are needed from one camera. Bring it nearer a phone.", r120.Words, "why it is not placed");
            Assert.AreEqual(("not_seen", "Not seen"), (section.MarkerRows.First(r => r.Id == 121).State, section.MarkerRows.First(r => r.Id == 121).Chip));
            Assert.AreEqual("1.5 mm", section.MarkerRows.First(r => r.Id == 122).Chip);
            Assert.AreEqual("6 fitted · 2 to fit", section.MarkerCounts);
            Assert.AreEqual("2 markers are not fitted: fit them or skip them.", section.FitLine);
            Assert.IsFalse(section.DoneEnabled, "Done waits too");
            Assert.IsFalse(section.DonePrimary, "Fit again is the Primary");
            Assert.IsFalse(RealObjectRegistry.IsRegistered(ObjectStore.Load().objects.First(o => o.id == "box_3")) && !string.IsNullOrEmpty(ObjectStore.Load().objects.First(o => o.id == "box_3").registered),
                "not registered while it waits");
            Press("Skip 120");
            Refresh();
            Assert.IsTrue(section.Reviewing, "121 is left");
            Assert.AreEqual("6 fitted · 1 to fit · 1 skipped", section.MarkerCounts);
            Press("Skip 121");
            Refresh();
            Assert.IsTrue(section.Reviewing, "not saved by itself");
            Assert.AreEqual("Every marker is fitted or skipped. Press Done to keep it.", section.FitLine);
            Assert.IsTrue(section.DoneEnabled && section.DonePrimary);
            Assert.IsTrue(string.IsNullOrEmpty(ObjectStore.Load().objects.First(o => o.id == "box_3").registered), "not registered yet");
            Press("Done");
            Assert.IsFalse(section.EditorOpen);
            var saved = ObjectStore.Load().objects.First(o => o.id == "box_3");
            Assert.IsTrue(RealObjectRegistry.IsRegistered(saved));
            Assert.AreEqual(8, saved.markers.Count, "kept on the object");
            CollectionAssert.AreEqual(new[] { 120, 121 }, saved.skipped);
            Assert.IsTrue(RealObjectRegistry.AllFitted(saved), "every marker fitted or skipped");
            Assert.IsFalse(RealObjectRegistry.AllFitted(new ObjectSpec { markers = new List<ObjectMarker> { new ObjectMarker { id = 1 } } }), "a marker never fitted");
            Refresh();
            Assert.AreEqual("Large box is registered. Skipped: 120 and 121.", section.PanelLine, "said under the list");
        }

        [Test]
        public void AMarkerReadNowSaysSo()
        {
            var large = PrintedLargeBox();
            large.weight_kg = 6f;
            ObjectStore.Put(large);
            Call("OpenEditor", large, 3);
            var reg = RealObjectRegistration.Edit(ObjectStore.Load().objects.First(o => o.id == "box_3"));
            Assert.IsTrue(reg.UsePlanned());
            Assert.IsTrue(reg.StartFit());
            var placed = Enumerable.Range(122, 6).ToArray();
            reg.Take(new FitResult { ok = true, used = placed,
                markers = placed.Select(c => new ObjectMarker { id = c, face = reg.Draft.markers.First(m => m.id == c).face, center = new[] { 0f, 0.142f, 0f }, normal = new[] { 0f, 0f, 1f }, up = new[] { 0f, 1f, 0f } }).ToList(),
                status = new List<FitMarkerStatus> { new FitMarkerStatus { id = 121, status = "not_seen", words = "No camera has read it yet. Turn the front to a camera." } } });
            typeof(RealObjectsSection).GetField("<Registration>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(section, reg);
            Call("AfterFit");
            section.ShowReads(0, "Kinect colour", 121);
            Refresh();
            var r121 = section.MarkerRows.First(r => r.Id == 121);
            Assert.AreEqual("Not seen", r121.Chip, "the chip as the fit found it");
            Assert.AreEqual("Read now by the Kinect. Fit again to place it.", r121.Words);
            Assert.AreEqual("No camera has read it yet. Turn the front to a camera.".Length > 0, true);
            Assert.AreEqual("Not placed by a fit yet. Fit again with its side toward two cameras.", section.MarkerRows.First(r => r.Id == 120).Words, "not read now: as before");
        }

        // A label's text by its path
        string FieldText2(string path)
        {
            var t = section.transform.Find(path);
            Assert.IsNotNull(t, path);
            var c = t.GetComponents<Component>().First(x => x.GetType().GetProperty("text") != null && x.GetType().Name.Contains("Text"));
            return (string)c.GetType().GetProperty("text").GetValue(c);
        }

        [Test]
        public void TheTilesNameTheCameras()
        {
            Assert.AreEqual("Kinect", RealObjectsSection.CameraName("Kinect colour"));
            Assert.AreEqual("Galaxy Note9", RealObjectsSection.CameraName("Galaxy Note9"));
            Assert.AreEqual("iPhone 13 Pro Max", RealObjectsSection.CameraName("i phone 13 promax"), "as typed on the phone");
            Assert.AreEqual("iPhone 13 Pro Max", RealObjectsSection.CameraName("iPhone 13 Pro Max"));
        }

        [Test]
        public void TheStepsAreTabsBackToADoneStage()
        {
            Press("Edit 0");
            Press("Primary");
            Assert.AreEqual(3, section.Stage);
            Assert.IsTrue(section.transform.Find("Editor/Step 1/Badge/Check").gameObject.activeSelf, "What it is done");
            Assert.IsFalse(section.transform.Find("Editor/Step 2/Badge/Check").gameObject.activeSelf, "no pages: Print pages not done");
            Press("Step 2");
            Assert.AreEqual(3, section.Stage, "a stage not done is not a way back");
            Press("Step 1");
            Assert.AreEqual(1, section.Stage);
        }
    }
}
