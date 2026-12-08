using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // Real objects' Remove and Restore
    public class RemoveRestoreTests
    {
        string folder;
        GameObject canvas;
        RealObjectsSection section;

        static ObjectSpec Real(string id, string name, params int[] codes)
        {
            var o = new ObjectSpec { id = id, name = name, kind = "box", matched = true, Size = new Vector3(0.225f, 0.18f, 0.295f),
                created = "2026-11-24 15:00:00", registered = "2026-11-24 15:10:00", weight_kg = 2f };
            foreach (var c in codes) o.markers.Add(new ObjectMarker { id = c, size = 0.1f, face = "top", touched = "2026-11-24 15:10:00" });
            return o;
        }

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "xre_remove_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(folder);
            ObjectStore.OverrideRoot = folder;
            TutorialStore.OverrideRoot = folder;
            ObjectService.UseSettings(new ObjectMarkerSettings { service = "http://127.0.0.1:9", start_when_needed = false });
            var f = new ObjectFile();
            f.objects.Add(Real("box_2", "Box", 105, 107, 108));
            f.objects.Add(Real("box_3", "Large box", 120, 121, 122));
            ObjectStore.Save(f, ObjectStore.FilePath);
            canvas = new GameObject("Remove Test", typeof(RectTransform), typeof(Canvas));
            section = RealObjectsSection.Create(UiKit.Rect(canvas.transform, "Panel", Vector2.zero, new Vector2(RealObjectsSection.Width, RealObjectsSection.Height)));
            Refresh();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(canvas);
            ObjectStore.OverrideRoot = null;
            TutorialStore.OverrideRoot = null;
            ObjectService.UseSettings(null);
            try { Directory.Delete(folder, true); } catch (Exception) { }
        }

        void Refresh() => typeof(RealObjectsSection).GetMethod("Refresh", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(section, null);
        void Set(string field, object value) => typeof(RealObjectsSection).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(section, value);
        object Get(string field) => typeof(RealObjectsSection).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(section);

        void Press(string name)
        {
            var b = section.GetComponentsInChildren<UnityEngine.UI.Button>(false).FirstOrDefault(x => x.name == name);
            Assert.IsNotNull(b, "button " + name);
            b.onClick.Invoke();
            Refresh();
        }

        bool Shown(string path)
        {
            var t = section.transform.Find(path);
            return t != null && t.gameObject.activeInHierarchy;
        }

        string Words(string path)
        {
            var t = section.transform.Find(path);
            Assert.IsNotNull(t, path);
            var c = t.GetComponentsInChildren<Component>(true).First(x => x.GetType().Name.Contains("Text") && x.GetType().GetProperty("text") != null);
            return (string)c.GetType().GetProperty("text").GetValue(c);
        }

        // The kit's text under a component
        static string TextOf(Component root)
        {
            var c = root.GetComponentsInChildren<Component>(true).First(x => x.GetType().Name.Contains("Text") && x.GetType().GetProperty("text") != null);
            return (string)c.GetType().GetProperty("text").GetValue(c);
        }

        int Row(string id) => section.Registered.Select((o, i) => (o, i)).First(x => x.o.id == id).i;

        [Test]
        public void RemoveAsksInPlaceWithNoTimerOneCardAtATime()
        {
            int box = Row("box_2"), large = Row("box_3");
            Assert.IsTrue(Shown($"Objects/Cards/Object {box}/Remove {box}"), "Remove is a button on the card");
            Assert.IsFalse(Shown($"Objects/Cards/Object {box}/Ask"));
            Press($"Remove {box}");
            Assert.AreEqual("box_2", section.RemoveAsking);
            Assert.IsTrue(Shown($"Objects/Cards/Object {box}/Ask"), "the card asks in place");
            Assert.AreEqual("Remove Box?", Words($"Objects/Cards/Object {box}/Ask/Question"));
            StringAssert.StartsWith("It leaves Teach and the cameras stop tracking it.", Words($"Objects/Cards/Object {box}/Ask/What Happens"));
            Assert.IsFalse(Shown($"Objects/Cards/Object {box}/Edit {box}"), "its own buttons give way to Remove and Keep it");
            Assert.IsTrue(Shown($"Objects/Cards/Object {box}/Ask/Ask Remove {box}") && Shown($"Objects/Cards/Object {box}/Ask/Keep It {box}"));
            Assert.Greater(((RectTransform)section.transform.Find($"Objects/Cards/Object {box}")).sizeDelta.y, 124f, "the card grows to fit");
            Assert.IsFalse(Shown($"Objects/Cards/Object {box}/Ask/Lessons"), "no saved lesson uses it");
            Assert.AreEqual(2, RealObjectRegistry.Registered().Count, "nothing removed before it is confirmed");
            // No timer
            typeof(RealObjectsSection).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(section, null);
            Assert.AreEqual("box_2", section.RemoveAsking);
            // Remove on another card
            Press($"Remove {large}");
            Assert.AreEqual("box_3", section.RemoveAsking);
            Assert.IsFalse(Shown($"Objects/Cards/Object {box}/Ask"));
            Assert.IsTrue(Shown($"Objects/Cards/Object {box}/Edit {box}"));
            Press($"Keep It {large}");
            Assert.IsNull(section.RemoveAsking);
            Assert.AreEqual(2, RealObjectRegistry.Registered().Count);
        }

        [Test]
        public void RemoveKeepsTheRecordAndUndoBringsItBack()
        {
            int box = Row("box_2");
            Press($"Remove {box}");
            Press($"Ask Remove {box}");
            Assert.IsFalse(RealObjectRegistry.IsRegistered("box_2"));
            var kept = ObjectStore.Load().objects.Single(o => o.id == "box_2");
            Assert.IsNotEmpty(kept.removed, "kept in the file, removed");
            Assert.AreEqual(3, kept.markers.Count(m => m.touched == "2026-11-24 15:10:00"), "with its stickers and fit");
            Assert.AreEqual(new[] { "box_3" }, section.Registered.Select(o => o.id).ToArray(), "its card leaves the list");
            Assert.AreEqual("Box is removed.", section.PanelLine);
            Assert.IsTrue(Shown("Objects/Right/Undo"), "Undo beside it");
            Assert.IsTrue(Shown("Objects/Right/Removed"), "the Removed card");
            Assert.AreEqual("Box", Words("Objects/Right/Removed/Removed 0/Name"));
            StringAssert.StartsWith("Removed ", Words("Objects/Right/Removed/Removed 0/When"));
            Assert.AreEqual("Markers 105, 107 and 108", Words("Objects/Right/Removed/Removed 0/Codes"));
            Assert.AreEqual("1", Words("Objects/Right/Removed/Count/Word"));
            Press("Undo");
            Assert.IsTrue(RealObjectRegistry.IsRegistered("box_2"), "Undo is Restore");
            Assert.AreEqual("Box is back, with its fit from 24 Nov, 15:10. Show it to the cameras to check the fit.", section.PanelLine);
            Assert.IsFalse(Shown("Objects/Right/Removed"), "hidden when nothing is removed");
            Assert.IsFalse(Shown("Objects/Right/Undo"));
        }

        [Test]
        public void RestoreFromTheRemovedCardAndANameInUse()
        {
            RealObjectRegistry.Remove("box_2");
            ObjectStore.Put(Real("box_9", "Box", 130));
            Refresh();
            Assert.IsTrue(Shown("Objects/Right/Removed/Removed 0/Restore 0"));
            Press("Restore 0");
            Assert.AreEqual("Box 2", RealObjectRegistry.Registered().Single(o => o.id == "box_2").name);
            Assert.AreEqual("Box is back as Box 2: the name was in use.", section.PanelLine);
        }

        [Test]
        public void MoreThanThreeRemovedShowTheNewestThreeThenAll()
        {
            for (int i = 0; i < 4; i++)
            {
                var o = Real("crate_" + i, "Crate " + i, 140 + i);
                o.removed = $"2026-11-30 21:3{i}:00";
                ObjectStore.Put(o);
            }
            Refresh();
            Assert.AreEqual(4, section.RemovedObjects.Count);
            Assert.AreEqual("Crate 3", Words("Objects/Right/Removed/Removed 0/Name"), "the newest first");
            Assert.IsTrue(Shown("Objects/Right/Removed/Removed 2") && !Shown("Objects/Right/Removed/Removed 3"), "three show");
            Assert.AreEqual("Show all 4", Words("Objects/Right/Removed/Show All/Label"));
            Press("Show All");
            Assert.IsTrue(Shown("Objects/Right/Removed/Removed 3"), "the rest in place");
            Assert.IsFalse(Shown("Objects/Right/Removed/Show All"));
            Assert.IsFalse(Shown("Objects/Right/In Teach"), "in In Teach's room");
            var card = (RectTransform)section.transform.Find("Objects/Right/Removed");
            Assert.LessOrEqual(-card.anchoredPosition.y + card.sizeDelta.y, RealObjectsSection.Height - 246f + 0.5f, "inside the column");
            RealObjectRegistry.Restore("crate_0");
            Refresh();
            Assert.IsTrue(Shown("Objects/Right/In Teach"));
        }

        [Test]
        public void TheQuestionSaysWhichLessonsUseIt()
        {
            string dir = Path.Combine(TutorialStore.TutorialsRoot, "carry");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "tutorial.json"), JsonUtility.ToJson(new Tutorial { id = "carry", title = "Carry to the shelf" }));
            var objects = new TutorialObjectsFile();
            objects.steps.Add(new StepObjectsEntry { step = 0, objects = new List<ObjectSpec> { Real("box_2", "Box", 105) } });
            File.WriteAllText(TutorialObjectsFile.PathOf(dir), JsonUtility.ToJson(objects));
            Assert.AreEqual(new[] { "Carry to the shelf" }, RealObjectRegistry.LessonsUsing("box_2").ToArray());
            Assert.AreEqual("2 lessons use it: A and B.", RealObjectRegistry.LessonsLine(new[] { "A", "B" }));
            int box = Row("box_2");
            Press($"Remove {box}");
            Assert.IsTrue(Shown($"Objects/Cards/Object {box}/Ask/Lessons"));
            Assert.AreEqual("Carry to the shelf uses it.", Words($"Objects/Cards/Object {box}/Ask/Lessons"));
            int large = Row("box_3");
            Press($"Remove {large}");
            Assert.IsFalse(Shown($"Objects/Cards/Object {large}/Ask/Lessons"), "no lesson uses the Large box");
        }

        [Test]
        public void RegisteringItsStickersOffersRestoreBesideRegister()
        {
            RealObjectRegistry.Remove("box_2");
            var removedAt = ObjectStore.Load().objects.Single(o => o.id == "box_2").removed;
            Refresh();
            section.NewObject();
            foreach (var (field, text) in new[] { ("Width Field", "22.5"), ("Depth Field", "29.5"), ("Height Field", "18"), ("Weight Field", "2"), ("Name Field", "Crate") })
            {
                var f = section.GetComponentsInChildren<UnityEngine.UI.Selectable>(true).First(x => x.name == field);
                f.GetType().GetProperty("text").SetValue(f, text);
            }
            var inView = new List<SeenMarker> { new SeenMarker { id = 105, size = 0.1f }, new SeenMarker { id = 107, size = 0.1f } };
            Set("unregistered", new List<int> { 105, 107 });
            typeof(RealObjectsSection).GetMethod("TakeInView", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(section, null);
            typeof(RealObjectsSection).GetMethod("ShowStage", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(section, new object[] { 3 });
            var refresh = typeof(RealObjectsSection).GetMethod("RefreshEditor", BindingFlags.Instance | BindingFlags.NonPublic);
            refresh.Invoke(section, new object[] { inView });
            refresh.Invoke(section, new object[] { inView });
            Assert.AreEqual("box_2", section.RemovedReading?.id);
            var restore = section.GetComponentsInChildren<UnityEngine.UI.Button>(false).FirstOrDefault(b => b.name == "Stage Restore");
            Assert.IsNotNull(restore, "Restore Box beside the stage's buttons");
            var register = section.GetComponentsInChildren<UnityEngine.UI.Button>(false).First(b => b.name == "Register");
            var back = section.GetComponentsInChildren<UnityEngine.UI.Button>(false).First(b => b.name == "Back");
            float rx = ((RectTransform)restore.transform).anchoredPosition.x, gx = ((RectTransform)register.transform).anchoredPosition.x;
            Assert.Greater(gx, rx + ((RectTransform)restore.transform).sizeDelta.x, "Restore Box first, then Register");
            Assert.Less(gx + ((RectTransform)register.transform).sizeDelta.x, ((RectTransform)back.transform).anchoredPosition.x + 0.5f, "then Back");
            Assert.AreEqual(UiVariant.Primary, restore.GetComponent<UiSkin>().Variant, "Restore Box is the Primary (Register cannot be undone)");
            Assert.AreEqual(UiVariant.MenuSecondary, register.GetComponent<UiSkin>().Variant, "Register a Secondary");
            Assert.AreEqual("Restore Box", TextOf(restore));
            Assert.AreEqual($"These are Box's stickers (removed {removedAt.Substring(11, 5)}).", section.PanelLine, "Register here sets Box up again: nothing retired");
            // Enter presses the Primary
            typeof(RealObjectsSection).GetMethod("PressPrimary", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(section, null);
            Refresh();
            Assert.IsFalse(section.EditorOpen, "back to the list");
            Assert.IsTrue(RealObjectRegistry.IsRegistered("box_2"), "restored with its fit, no new object");
            Assert.AreEqual(2, ObjectStore.Load().objects.Count);
            Assert.AreEqual("Box is back, with its fit from 24 Nov, 15:10. Show it to the cameras to check the fit.", section.PanelLine);
        }

        [Test]
        public void ItsStickersInViewOfferRestoreItAndRegisterItAsNew()
        {
            RealObjectRegistry.Remove("box_2");
            Refresh();
            Set("unregistered", new List<int> { 105, 107 });
            typeof(RealObjectsSection).GetMethod("RefreshList", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(section, null);
            Assert.AreEqual("box_2", section.RemovedInView?.id);
            Assert.AreEqual("Box", Words("Objects/Right/Unregistered/Title"));
            StringAssert.StartsWith("Removed ", Words("Objects/Right/Unregistered/Codes/Word"));
            Assert.AreEqual("Its stickers are in view. Restore it to use it in Teach.", Words("Objects/Right/Unregistered/Line"));
            Assert.AreEqual("Restore it", Words("Objects/Right/Unregistered/Register It/Label"));
            Assert.IsTrue(Shown("Objects/Right/Unregistered/Register It As New"));
            section.GetComponentsInChildren<UnityEngine.UI.Button>(false).First(b => b.name == "Register It").onClick.Invoke();
            Refresh();
            Assert.IsTrue(RealObjectRegistry.IsRegistered("box_2"), "Restore it");
            StringAssert.StartsWith("Box is back", section.PanelLine);

            RealObjectRegistry.Remove("box_2");
            Refresh();
            Set("unregistered", new List<int> { 105, 107 });
            typeof(RealObjectsSection).GetMethod("RefreshList", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(section, null);
            section.GetComponentsInChildren<UnityEngine.UI.Button>(false).First(b => b.name == "Register It As New").onClick.Invoke();
            Assert.IsTrue(section.EditorOpen);
            Assert.AreEqual("Register an object", section.HeaderTitle);
            Assert.AreEqual("box_2", Get("replaceRemoved"));
            Refresh();
            StringAssert.StartsWith("These are Box's stickers. Registering them as a new object retires Box for good.", Words("Editor/Right/Stage 1/Note"));
            foreach (var (field, text) in new[] { ("Width Field", "22.5"), ("Depth Field", "29.5"), ("Height Field", "18"), ("Weight Field", "2"), ("Name Field", "Crate") })
            {
                var f = section.GetComponentsInChildren<UnityEngine.UI.Selectable>(true).First(x => x.name == field);
                f.GetType().GetProperty("text").SetValue(f, text);
            }
            var inView = new List<SeenMarker> { new SeenMarker { id = 105, size = 0.1f }, new SeenMarker { id = 107, size = 0.1f } };
            Set("unregistered", new List<int> { 105, 107 });
            typeof(RealObjectsSection).GetMethod("TakeInView", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(section, null);
            typeof(RealObjectsSection).GetMethod("ShowStage", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(section, new object[] { 3 });
            var refresh = typeof(RealObjectsSection).GetMethod("RefreshEditor", BindingFlags.Instance | BindingFlags.NonPublic);
            refresh.Invoke(section, new object[] { inView });
            refresh.Invoke(section, new object[] { inView });
            string at = ObjectStore.Load().objects.Single(o => o.id == "box_2").removed.Substring(11, 5);
            Assert.AreEqual($"These are Box's stickers (removed {at}). Register retires Box.", section.PanelLine);
            Assert.AreEqual(UiVariant.Primary, section.GetComponentsInChildren<UnityEngine.UI.Button>(false).First(b => b.name == "Stage Restore").GetComponent<UiSkin>().Variant);
        }
    }
}
