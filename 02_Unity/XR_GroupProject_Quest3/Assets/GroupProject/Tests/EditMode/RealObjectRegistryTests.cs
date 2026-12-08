using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // Tests real object registration: counts, status line and marker-based registering
    public class RealObjectRegistryTests
    {
        string folder, file;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "xre_registry_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(folder);
            file = Path.Combine(folder, "objects.json");
            ObjectService.UseSettings(new ObjectMarkerSettings { service = "http://127.0.0.1:9", start_when_needed = false });
        }

        [TearDown]
        public void TearDown()
        {
            ObjectService.UseSettings(null);
            try { Directory.Delete(folder, true); } catch (Exception) { }
        }

        static ObjectSpec Real(string id, string name, params int[] codes)
        {
            var o = new ObjectSpec { id = id, name = name, kind = "box", matched = true, Size = new Vector3(0.225f, 0.18f, 0.295f), created = "2026-11-24 15:00:00" };
            foreach (var c in codes) o.markers.Add(new ObjectMarker { id = c, size = 0.06f, face = "top", touched = "2026-11-24 15:10:00" });
            return o;
        }

        [Test]
        public void OnlyRealObjectsWithMarkersAreRegistered()
        {
            var f = new ObjectFile();
            f.objects.Add(Real("box_1", "Box 1", 100, 101));
            f.objects.Add(new ObjectSpec { id = "crate_1", name = "Crate", kind = "crate", matched = false });
            f.objects.Add(Real("box_3", "Box 3"));          // real object without markers
            ObjectStore.Save(f, file);
            var reg = RealObjectRegistry.Registered(file);
            CollectionAssert.AreEqual(new[] { "box_1" }, reg.Select(o => o.id).ToArray());
            Assert.IsTrue(RealObjectRegistry.IsRegistered("box_1", file));
            Assert.IsFalse(RealObjectRegistry.IsRegistered("crate_1", file));
            Assert.IsTrue(RealObjectRegistry.Remove("box_1", file));
            Assert.AreEqual(0, RealObjectRegistry.Registered(file).Count);
            Assert.IsFalse(RealObjectRegistry.Remove("crate_1", file), "only registered objects are removed from the registry");
        }

        [Test]
        public void HowEachIsSeenNow()
        {
            var box = Real("box_1", "Box 1", 100);
            var s = RealObjectRegistry.StateFrom(box, new TrackedObjectState { id = "box_1", state = "tracked", cameras = 2, markers = 3 }, true);
            Assert.IsTrue(s.Tracked);
            Assert.AreEqual(UiTone.Safe, s.Tone);
            Assert.AreEqual("Seen now by 2 cameras, 3 markers", s.Line);
            s = RealObjectRegistry.StateFrom(box, new TrackedObjectState { id = "box_1", state = "carried", by = "hands" }, true);
            Assert.IsTrue(s.Carried);
            Assert.AreEqual("Carried, following the hands", s.Line);
            Assert.AreEqual(UiTone.Safe, s.Tone);
            s = RealObjectRegistry.StateFrom(box, new TrackedObjectState { id = "box_1", state = "lost", age_s = 40f }, true);
            Assert.AreEqual("Last seen 40 s ago", s.Line);
            Assert.AreEqual(UiTone.Caution, s.Tone);
            s = RealObjectRegistry.StateFrom(box, new TrackedObjectState { id = "box_1", state = "lost", age_s = 600f }, true);
            Assert.AreEqual("Last seen 10 min ago", s.Line);
            s = RealObjectRegistry.StateFrom(box, null, true);
            StringAssert.StartsWith("Not seen", s.Line);
            s = RealObjectRegistry.StateFrom(box, null, false);
            Assert.AreEqual("The marker service is starting.", s.Line);

            var list = new List<ObjectSpec> { box, Real("box_2", "Box 2", 110) };
            string line = RealObjectRegistry.Summary(list, o => o.id == "box_1" ? new RealObjectState { Tracked = true } : new RealObjectState(), out var tone);
            Assert.AreEqual("2 registered, 1 seen now", line);
            Assert.AreEqual(UiTone.Safe, tone);
            Assert.AreEqual("No real object registered", RealObjectRegistry.Summary(new List<ObjectSpec>(), o => new RealObjectState(), out tone));
            Assert.AreEqual("2 registered", RealObjectRegistry.Summary(list, out tone));
            Assert.AreEqual(UiTone.Resting, tone);
            Assert.AreEqual("Box 1 registered", RealObjectRegistry.Summary(list.Take(1).ToList(), out tone));
            Assert.AreEqual("No real object registered", RealObjectRegistry.Summary(new List<ObjectSpec>(), out tone));
        }

        [Test]
        public void TheCardsWords()
        {
            var box = Real("box_1", "Box", 21, 22, 23, 24);
            box.Size = new Vector3(0.40f, 0.28f, 0.30f);
            box.weight_kg = 8f;
            string[] faces = { "top", "front", "left", "right" };
            for (int i = 0; i < 4; i++) box.markers[i].face = faces[i];
            Assert.AreEqual("40 × 30 × 28 cm · 8 kg", RealObjectRegistry.SizeLine(box), "width, depth, height as the panel asks them");
            Assert.AreEqual("Markers 21 to 24, one on each side", RealObjectRegistry.MarkersLine(box));
            box.weight_kg = -1f;
            Assert.AreEqual("40 × 30 × 28 cm", RealObjectRegistry.SizeLine(box));
            Assert.AreEqual("Marker 29", RealObjectRegistry.Codes(new[] { 29 }));
            Assert.AreEqual("Markers 29 and 30", RealObjectRegistry.Codes(new[] { 30, 29 }));
            Assert.AreEqual("Markers 21, 23 and 30", RealObjectRegistry.Codes(new[] { 21, 23, 30 }));
            Assert.AreEqual("3 markers", RealObjectRegistry.ShortCodes(new[] { 21, 23, 30 }), "beside other words");
            Assert.AreEqual("Markers 100 to 104", RealObjectRegistry.ShortCodes(new[] { 100, 101, 102, 103, 104 }));
            Assert.AreEqual("Markers 29 and 30", RealObjectRegistry.ShortCodes(new[] { 29, 30 }));
            var two = Real("crate_1", "Crate", 130, 131);
            two.markers[0].face = "top";
            two.markers[1].face = "front";
            Assert.AreEqual("Markers 130 and 131, on the top and front", RealObjectRegistry.MarkersLine(two));
            two.markers[1].face = "top";
            Assert.AreEqual("Markers 130 and 131", RealObjectRegistry.MarkersLine(two), "two on one side: no sides named");

            Assert.AreEqual("A lesson can use Box and Crate. An object that is not registered here never appears in Teach.",
                RealObjectRegistry.InTeachLine(new List<ObjectSpec> { box, two }));
            StringAssert.StartsWith("Nothing is registered yet.", RealObjectRegistry.InTeachLine(new List<ObjectSpec>()));
        }

        [Test]
        public void MarkersInViewThatNoObjectCarries()
        {
            var reg = new List<ObjectSpec> { Real("box_1", "Box", 100, 101) };
            var seen = new List<SeenMarker> { new SeenMarker { id = 100 }, new SeenMarker { id = 129 }, new SeenMarker { id = 130 }, new SeenMarker { id = 7 } };
            CollectionAssert.AreEqual(new[] { 129, 130 }, RealObjectRegistry.Unregistered(seen, reg), "not the box's, nor the floor board's");
            var cams = new List<MarkerCameraState>
            {
                new MarkerCameraState { name = "Kinect colour", markers = new[] { 129, 3 } },
                new MarkerCameraState { name = "Galaxy Note9", markers = new[] { 130 } },
                new MarkerCameraState { name = "Iphone 13 promax", markers = new[] { 100 } },
            };
            Assert.AreEqual("Kinect and Galaxy Note9", RealObjectRegistry.SeenBy(cams, new[] { 129, 130 }));
            Assert.AreEqual("", RealObjectRegistry.SeenBy(cams, new int[0]));
        }

        [Test]
        public void RegisterIsRefusedUntilTheFormHolds()
        {
            var reg = new List<ObjectSpec> { Real("box_1", "Box", 100) };
            string P(string w, string d, string h, string kg, string name, int seen, string editing = null) =>
                RealObjectRegistry.Problem(w, d, h, kg, name, reg, editing, editing == null, seen, out _, out _);
            StringAssert.StartsWith("Show its markers", P("45", "30", "25", "6", "Toolbox", 0));
            StringAssert.StartsWith("Enter its width", P("", "30", "25", "6", "Toolbox", 2));
            StringAssert.StartsWith("Enter its width", P("45", "0", "25", "6", "Toolbox", 2));
            StringAssert.StartsWith("Enter its weight", P("45", "30", "25", "0", "Toolbox", 2));
            StringAssert.StartsWith("Enter the name", P("45", "30", "25", "6", "  ", 2));
            StringAssert.Contains("registered already", P("45", "30", "25", "6", "box", 2), "a name in use, whatever its case");
            Assert.AreEqual("", RealObjectRegistry.Problem("45", "30", "25,5", "6", "Toolbox", reg, null, true, 2, out var size, out var kg));
            Assert.AreEqual(0.45f, size.x, 1e-5f);
            Assert.AreEqual(0.255f, size.y, 1e-5f, "height");
            Assert.AreEqual(0.30f, size.z, 1e-5f, "depth");
            Assert.AreEqual(6f, kg);
            Assert.AreEqual("", P("45", "30", "25", "6", "Box", 0, "box_1"), "its own name, and no marker needed to edit it");

            Assert.AreEqual("crate", RealObjectRegistry.KindFromName("Blue crate"));
            Assert.AreEqual("drum", RealObjectRegistry.KindFromName("Drum 2"));
            Assert.AreEqual("box", RealObjectRegistry.KindFromName("Toolbox"));
            Assert.AreEqual("box", RealObjectRegistry.KindFromName("Product"), "rod only as a word of its own");
        }

        [Test]
        public void AFitThatDidNotTakeInOneLine()
        {
            Assert.AreEqual("Turn it so the cameras see two of its sides.",
                RealObjectRegistry.FitLine(new FitResult { message = "Only one marker is placed well: turn the object so the cameras see two of its sides." }));
            Assert.AreEqual("Its markers are too small in the pictures: bring it closer.",
                RealObjectRegistry.FitLine(new FitResult { message = "The markers are too small in the pictures to place it well (at most 18 pixels across; 24 are needed): bring it closer." }));
            Assert.AreEqual("The marker service does not answer.", RealObjectRegistry.FitLine(new FitResult { message = "The marker service does not answer: refused" }));
            Assert.AreEqual("The marker service does not answer.", RealObjectRegistry.FitLine(null));
            Assert.AreEqual("Not fitted.", RealObjectRegistry.FitLine(new FitResult { message = "Not fitted. Something else." }));
            foreach (var m in new[] { "None of the object's markers is seen.", "No such object with markers.", "", new string('x', 90) })
                Assert.LessOrEqual(RealObjectRegistry.FitLine(new FitResult { message = m }).Length, 66, m);
        }

        [Test]
        public void EditingSavesNameAndWeightAndRefitsANewSize()
        {
            var f = new ObjectFile();
            var box = Real("box_1", "Box 1", 100, 101);
            box.registered = "2026-11-26 10:00:00";
            f.objects.Add(box);
            ObjectStore.Save(f, file);
            var reg = RealObjectRegistration.Edit(RealObjectRegistry.Registered(file).Single(), file);
            Assert.IsTrue(reg.Editing);
            Assert.IsTrue(reg.SaveEdit("Tool box", box.Size, 9f), "same size: saved now");
            var saved = RealObjectRegistry.Registered(file).Single();
            Assert.AreEqual("Tool box", saved.name);
            Assert.AreEqual(9f, saved.weight_kg);
            Assert.AreEqual("box_1", saved.id);

            reg = RealObjectRegistration.Edit(saved, file);
            Assert.IsFalse(reg.SaveEdit("Tool box", new Vector3(0.30f, 0.18f, 0.295f), 9f), "a new size needs a fit");
            reg.StartFit();
            reg.Take(new FitResult
            {
                ok = true, message = "Fitted.", used = new[] { 100 },
                sizes_seen_mm = new List<CodeValue> { new CodeValue { id = 100, mm = 100f } },
                markers = new List<ObjectMarker> { new ObjectMarker { id = 100, face = "top", center = new[] { 0f, 0.18f, 0f }, normal = new[] { 0f, 1f, 0f }, up = new[] { 0f, 0f, -1f } } },
            });
            Assert.IsTrue(reg.UseMeasuredSizes());
            Assert.AreEqual(0.1f, reg.Draft.markers.First(m => m.id == 100).size, 1e-4f);
            Assert.IsFalse(reg.UseMeasuredSizes(), "once");
            Assert.IsTrue(reg.Finish());
            saved = RealObjectRegistry.Registered(file).Single();
            Assert.AreEqual(0.30f, saved.Size.x, 1e-5f);
            Assert.AreEqual("2026-11-26 10:00:00", saved.registered, "keeps the date it was first registered");
        }

        [Test]
        public void CodesOfNoKnownSizeTakeWhatTheCamerasMeasure()
        {
            var reg = RealObjectRegistration.Begin("box", "Toolbox", new Vector3(0.4f, 0.3f, 0.3f), 6f, file);
            Assert.IsTrue(reg.UseSeen(new List<SeenMarker> { new SeenMarker { id = 120 }, new SeenMarker { id = 121 }, new SeenMarker { id = 122, size = 0.08f } }));
            Assert.AreEqual(0.10f, reg.Draft.markers.First(m => m.id == 120).size, 1e-6f, "taken as 10 cm until measured");
            reg.StartFit();
            reg.Take(new FitResult
            {
                ok = true, message = "Fitted.", used = new[] { 120 },
                sizes_seen_mm = new List<CodeValue> { new CodeValue { id = 120, mm = 137f } },
                markers = new List<ObjectMarker> { new ObjectMarker { id = 120, face = "top", center = new[] { 0f, 0.3f, 0f }, normal = new[] { 0f, 1f, 0f }, up = new[] { 0f, 0f, -1f } } },
            });
            Assert.IsTrue(reg.UseMeasuredSizes());
            Assert.AreEqual(0.137f, reg.Draft.markers.First(m => m.id == 120).size, 1e-4f, "measured");
            Assert.AreEqual(0.137f, reg.Draft.markers.First(m => m.id == 121).size, 1e-4f, "guessed, not measured: as the measured one");
            Assert.AreEqual(0.08f, reg.Draft.markers.First(m => m.id == 122).size, 1e-6f, "a size a print file knew stays");
            reg.Cancel();
        }

        [Test]
        public void SavedWhileAnotherProgramHoldsTheFileAMoment()
        {
            var f = new ObjectFile();
            f.objects.Add(Real("box_1", "Box 1", 100));
            ObjectStore.Save(f, file);
            var held = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
            var release = new System.Threading.Thread(() =>
            {
                System.Threading.Thread.Sleep(250);
                held.Dispose();
            });
            release.Start();
            f.objects.Add(Real("box_2", "Box 2", 110));
            Assert.DoesNotThrow(() => ObjectStore.Save(f, file));
            release.Join();
            Assert.AreEqual(2, ObjectStore.Load(file).objects.Count);
            Assert.IsFalse(File.Exists(file + ".tmp"));
        }

        static ObjectMarker Planned(int id, string face, float size, float[] center, float[] normal) =>
            new ObjectMarker { id = id, size = size, face = face, center = center, normal = normal, up = new[] { 0f, 1f, 0f }, label = face };

        [Test]
        public void PrintPagesMarkersReplaceItsStickersOnceFitted()
        {
            var f = new ObjectFile();
            var box = Real("box_1", "Box 1", 100, 101);
            box.registered = "2026-11-26 10:00:00";
            box.planned = new List<ObjectMarker>
            {
                Planned(105, "front", 0.12f, new[] { 0f, 0.09f, -0.1475f }, new[] { 0f, 0f, -1f }),
                Planned(106, "left", 0.065f, new[] { -0.1125f, 0.12f, -0.09f }, new[] { -1f, 0f, 0f }),
            };
            f.objects.Add(box);
            ObjectStore.Save(f, file);
            Assert.IsTrue(RealObjectRegistry.IsRegistered("box_1", file), "its present stickers count until the new ones are fitted");
            var reg = RealObjectRegistration.Edit(RealObjectRegistry.Registered(file).Single(), file);
            Assert.IsTrue(reg.UsePlanned());
            CollectionAssert.AreEqual(new[] { 100, 101 }, reg.Replaced, "the stickers to take off");
            CollectionAssert.AreEquivalent(new[] { 105, 106 }, reg.Draft.markers.Select(m => m.id).ToArray());
            reg.StartFit();
            reg.Take(new FitResult
            {
                ok = true, message = "Fitted.", used = new[] { 105 },
                markers = new List<ObjectMarker> { Planned(105, "front", 0.12f, new[] { 0.01f, 0.085f, -0.1475f }, new[] { 0f, 0f, -1f }) },
                unplaced = new List<FitUnplaced> { new FitUnplaced { id = 106, why = "not seen" } },
            });
            CollectionAssert.AreEqual(new[] { 106 }, reg.Unplaced);
            Assert.AreEqual("not seen", reg.WhyUnplaced(106));
            Assert.IsFalse(reg.Finish(), "not with a marker left unplaced");
            reg.Skip(new[] { 106 });
            Assert.IsTrue(reg.Finish());
            var saved = RealObjectRegistry.Registered(file).Single();
            CollectionAssert.AreEquivalent(new[] { 105, 106 }, saved.markers.Select(m => m.id).ToArray(), "kept on the object");
            CollectionAssert.AreEqual(new[] { 106 }, saved.skipped, "106 skipped: never tracked until fitted");
            Assert.AreEqual(0.01f, saved.markers.First(m => m.id == 105).center[0], 1e-6f, "where the cameras saw it");
            Assert.AreEqual(0, saved.planned.Count, "fitted: no longer planned");
            Assert.AreEqual("2026-11-26 10:00:00", saved.registered);
        }

        [Test]
        public void AnObjectWithOnlyPrintedPagesIsNotRegisteredYet()
        {
            var f = new ObjectFile();
            var toolbox = new ObjectSpec { id = "box_2", name = "Toolbox", kind = "box", matched = true, Size = new Vector3(0.4f, 0.25f, 0.3f) };
            toolbox.planned.Add(Planned(100, "front", 0.12f, new[] { 0f, 0.125f, -0.15f }, new[] { 0f, 0f, -1f }));
            f.objects.Add(toolbox);
            ObjectStore.Save(f, file);
            Assert.IsFalse(RealObjectRegistry.IsRegistered("box_2", file), "teaching does not offer it before it is fitted");
            Assert.AreEqual(0, RealObjectRegistry.Registered(file).Count);
            var other = ObjectLibrary.Create("box", null, "Crate", ObjectStore.Load(file).objects);
            Assert.IsFalse(other.markers.Any(m => m.id == 100), "a printed page's code is never given again");
            var reg = RealObjectRegistration.Edit(ObjectStore.Load(file).objects.Single(), file);
            Assert.IsTrue(reg.UsePlanned());
            CollectionAssert.IsEmpty(reg.Replaced);
            reg.Cancel();
            Assert.AreEqual(1, ObjectStore.Load(file).objects.Single().planned.Count);
        }

        [Test]
        public void ThePrintStagesSideLines()
        {
            var front = new PageSide { face = "front", words = "front", size_mm = 120, count = 1, pages = new[] { 1 }, phones_m = 3.2f, kinect_m = 6.4f };
            Assert.AreEqual("Front · 120 mm · page 1 · phones to 3.2 m", RealObjectsSection.SideText(front, true), "the Kinect only named when it is the only reader");
            var left = new PageSide { face = "left", words = "left side", size_mm = 65, count = 1, pages = new[] { 4 }, phones_m = 1.7f, kinect_m = 3.4f, phones_short = true };
            Assert.AreEqual("Left side · 65 mm · page 4 · Kinect only, to 3.4 m", RealObjectsSection.SideText(left, true));
            var two = new PageSide { face = "front", words = "front", size_mm = 100, count = 2, pages = new[] { 1, 2 }, phones_m = 2.7f };
            Assert.AreEqual("Front · 2 × 100 mm · phones to 2.7 m", RealObjectsSection.SideText(two, false));
            Assert.AreEqual("Front · 2 × 100 mm · pages 1 and 2 · phones to 2.7 m", RealObjectsSection.SideText(two, true));
            var three = new PageSide { face = "front", words = "front", size_mm = 135, count = 3, pages = new[] { 1, 2, 3 }, phones_m = 3.6f };
            Assert.AreEqual("Front · 3 × 135 mm · pages 1 to 3 · phones to 3.6 m", RealObjectsSection.SideText(three, true));
            var none = new PageSide { face = "right", words = "right side", count = 0, zones_flat = new[] { -0.05f, -0.05f, 0.05f, 0.05f } };
            Assert.AreEqual("Right side · no room clear of the grip spots", RealObjectsSection.SideText(none, true));
        }

        [Test]
        public void LeavingBeforeRegisteringPutsTheFileBack()
        {
            var reg = RealObjectRegistration.Begin("box", "Box 4", new Vector3(0.3f, 0.2f, 0.2f), -1f, file);
            reg.UseSet(new PrintedSet { markers = new List<PrintedMarker> { new PrintedMarker { id = 140, face = "top", size = 0.1f } } });
            reg.StartFit();
            Assert.AreEqual(1, RealObjectRegistry.Registered(file).Count, "in the file for the cameras while fitting");
            reg.Cancel();
            Assert.AreEqual(0, RealObjectRegistry.Registered(file).Count);
            var fit = new FitResult
            {
                ok = true, message = "Fitted to 1 marker.", used = new[] { 140 },
                markers = new List<ObjectMarker> { new ObjectMarker { id = 140, face = "top", center = new[] { 0f, 0.2f, 0f }, normal = new[] { 0f, 1f, 0f }, up = new[] { 0f, 0f, -1f } } },
            };
            reg.Take(fit);
            Assert.AreEqual(1, ObjectStore.Load(file).objects.Count);
            reg.Cancel();
            Assert.AreEqual(0, ObjectStore.Load(file).objects.Count);
            Assert.IsTrue(reg.Finish());
            Assert.AreEqual("Box 4", RealObjectRegistry.Registered(file).Single().name);
        }

        [Test]
        public void RegisteringWithAPrintedSet()
        {
            var reg = RealObjectRegistration.Begin("box", "Tool box", new Vector3(0.4f, 0.3f, 0.3f), 7.5f, file);
            Assert.IsTrue(reg.Draft.matched);
            Assert.AreEqual("Tool box", reg.Draft.name);
            Assert.AreEqual(7.5f, reg.Draft.weight_kg);
            var set = new PrintedSet { name = "Box markers", markers = new List<PrintedMarker>
            {
                new PrintedMarker { id = 120, face = "top", size = 0.12f }, new PrintedMarker { id = 121, face = "front", size = 0.14f },
            } };
            reg.UseSet(set);
            CollectionAssert.AreEquivalent(new[] { 120, 121 }, reg.Draft.markers.Select(m => m.id).ToArray());
            Assert.IsTrue(reg.SetPrintedSize(137.2f));
            Assert.AreEqual(0.1372f, reg.Draft.markers.First(m => m.id == 121).size, 1e-4f);
            Assert.AreEqual(0.1176f, reg.Draft.markers.First(m => m.id == 120).size, 1e-4f);
            Assert.IsFalse(reg.Finish());
            Assert.AreEqual(0, RealObjectRegistry.Registered(file).Count);
            reg.Take(new FitResult
            {
                ok = true, message = "Fitted to 2 markers.", used = new[] { 120, 121 },
                sizes_seen_mm = new List<CodeValue> { new CodeValue { id = 121, mm = 137f } },
                markers = new List<ObjectMarker>
                {
                    new ObjectMarker { id = 120, face = "top", center = new[] { 0f, 0.3f, 0f }, normal = new[] { 0f, 1f, 0f }, up = new[] { 0f, 0f, -1f } },
                    new ObjectMarker { id = 121, face = "front", center = new[] { 0.02f, 0.15f, -0.15f }, normal = new[] { 0f, 0f, -1f }, up = new[] { 0f, 1f, 0f } },
                },
            });
            Assert.IsTrue(reg.Fitted);
            Assert.AreEqual(2, reg.Placed);
            StringAssert.Contains("Measured: 137 mm", reg.Status);
            Assert.AreEqual(0.02f, reg.Draft.markers.First(m => m.id == 121).center[0], 1e-6f);
            Assert.IsTrue(reg.Finish());
            var saved = RealObjectRegistry.Registered(file).Single();
            Assert.AreEqual("Tool box", saved.name);
            Assert.IsNotEmpty(saved.registered);
        }

        [Test]
        public void TheCodesOfAnotherObjectSetItUpAgain()
        {
            var f = new ObjectFile();
            f.objects.Add(Real("box_1", "Box 1", 100, 101, 102));
            ObjectStore.Save(f, file);
            var reg = RealObjectRegistration.Begin("box", "Box 2", new Vector3(0.225f, 0.18f, 0.295f), 12f, file);
            Assert.IsFalse(reg.UseSeen(new List<SeenMarker>()), "no code read yet");
            StringAssert.Contains("No code is read yet", reg.Status);
            Assert.IsTrue(reg.UseSeen(new List<SeenMarker>
            {
                new SeenMarker { id = 100, face = "top", size = 0.06f }, new SeenMarker { id = 101, face = "front", size = 0.06f },
                new SeenMarker { id = 7, size = 0.08f },                 // a floor board code
            }));
            Assert.AreEqual("box_1", reg.Draft.id, "set up again under its own id");
            Assert.AreEqual("Box 1", reg.Draft.name);
            CollectionAssert.AreEquivalent(new[] { 100, 101, 102 }, reg.Draft.markers.Select(m => m.id).ToArray(), "its other marker kept");
            StringAssert.Contains("set up again", reg.Status);
            reg.StartFit();
            reg.Cancel();
            var back = RealObjectRegistry.Registered(file).Single();
            Assert.AreEqual("Box 1", back.name);
            Assert.AreEqual(-1f, back.weight_kg, "as it was");
        }

        // how it stands for its print pages

        static readonly Vector3 UsersBox = new Vector3(0.225f, 0.18f, 0.295f);

        static void Near(Vector3 want, Vector3 got, string what)
        {
            Assert.Less((want - got).magnitude, 1e-5f, $"{what}: {want} wanted, {got}");
        }

        [Test]
        public void TheReferenceBoxWithEachSideOnTop()
        {
            // As the page maker stands it
            Near(UsersBox, RealObjectRegistry.Stood(UsersBox, 0, 1), "as it is");
            Near(new Vector3(0.295f, 0.18f, 0.225f), RealObjectRegistry.Stood(UsersBox, 0, 2), "turned to face its right side");
            Near(new Vector3(0.225f, 0.295f, 0.18f), RealObjectRegistry.Stood(UsersBox, 1, 0), "on its end, the front up");
            Near(new Vector3(0.18f, 0.295f, 0.225f), RealObjectRegistry.Stood(UsersBox, 1, 2), "on its end, facing its right side");
            Near(new Vector3(0.18f, 0.225f, 0.295f), RealObjectRegistry.Stood(UsersBox, 2, 1), "on its side, the right side up");
            Near(new Vector3(0.295f, 0.225f, 0.18f), RealObjectRegistry.Stood(UsersBox, 2, 0), "on its side, facing its top");
            for (int up = 0; up < 3; up++)
            {
                var fronts = RealObjectRegistry.FrontPairs(up);
                CollectionAssert.AreEquivalent(Enumerable.Range(0, 3).Where(p => p != up).ToArray(), fronts);
                foreach (int front in fronts)
                {
                    var stood = RealObjectRegistry.Stood(UsersBox, up, front);
                    Assert.AreEqual(new[] { UsersBox.x, UsersBox.y, UsersBox.z }.OrderBy(v => v).ToArray(), new[] { stood.x, stood.y, stood.z }.OrderBy(v => v).ToArray(), "the same box");
                    Assert.AreEqual(up == 0 ? UsersBox.y : up == 1 ? UsersBox.z : UsersBox.x, stood.y, 1e-6f, "as tall as the sides it stands between");
                }
            }
            CollectionAssert.AreEqual(new[] { "top", "front", "right" }, RealObjectRegistry.PairSide, "each pair named by one of its sides");
        }

        [Test]
        public void TheStandWords()
        {
            Assert.AreEqual("22.5 × 29.5 cm", RealObjectRegistry.PairSize(UsersBox, 0));
            Assert.AreEqual("22.5 × 18 cm", RealObjectRegistry.PairSize(UsersBox, 1));
            Assert.AreEqual("29.5 × 18 cm", RealObjectRegistry.PairSize(UsersBox, 2));
            Assert.AreEqual("It stands 18 cm tall. Front 22.5 × 18 cm, top 22.5 × 29.5 cm.", RealObjectRegistry.StandLine(UsersBox));
            Assert.AreEqual("It stands 29.5 cm tall. Front 22.5 × 29.5 cm, top 22.5 × 18 cm.", RealObjectRegistry.StandLine(RealObjectRegistry.Stood(UsersBox, 1, 0)));
            Assert.IsFalse(RealObjectRegistry.GripsClear, "the markers fill each side unless the switch is turned on for the object");
            Assert.IsFalse(new ObjectSpec().grips_clear);
            Assert.IsTrue(JsonUtility.FromJson<ObjectSpec>("{\"id\":\"box_1\",\"grips_clear\":true}").grips_clear, "kept on the object");
            Assert.AreEqual("id=box_1&up=top&front=front&grips=on", ObjectService.PagesQuery("box_1", "top", "front", true));
            Assert.AreEqual("id=box_1&up=right&front=front&grips=off", ObjectService.PagesQuery("box_1", "right", "front", false));
            Assert.AreEqual("id=box%201&up=top&front=front&grips=on", ObjectService.PagesQuery("box 1", "top", "front", true));
        }

        [Test]
        public void TheTurnedPagesStandTheObjectSo()
        {
            const string json = "{\"ok\":true,\"message\":\"8 pages made for Box.\",\"pages\":8,\"turned\":true,\"up\":\"right\",\"front\":\"front\",\"grips\":false," +
                "\"size\":[0.18,0.225,0.295],\"registered\":[{\"id\":104,\"size\":0.06,\"face\":\"top\",\"center\":[0,0.225,0],\"normal\":[0,1,0],\"up\":[-1,0,0]}]," +
                "\"sides\":[{\"face\":\"right\",\"words\":\"right side\",\"size_mm\":105,\"count\":2,\"codes\":[106,107],\"pages\":[2,3],\"tiles\":[2,1]," +
                "\"sheets_flat\":[-0.1475,-0.1125,0,0.1125,0,-0.1125,0.1475,0.1125],\"sheet_pages\":[2,3],\"marker_pages\":[2,3],\"grips\":false}]," +
                "\"markers\":[{\"id\":106,\"size\":0.105,\"face\":\"right\"}],\"replaced\":[100,101,102,103,104]}";
            var r = JsonUtility.FromJson<PagesResult>(json);
            Assert.IsTrue(r.turned);
            Assert.IsFalse(r.grips);
            var side = r.sides.Single();
            CollectionAssert.AreEqual(new[] { 2, 1 }, side.tiles);
            Assert.AreEqual(8, side.sheets_flat.Length, "two sheets, the side cut in halves");
            CollectionAssert.AreEqual(new[] { 2, 3 }, side.marker_pages);
            Assert.IsFalse(side.grips);
            Assert.AreEqual("Right side · 2 × 105 mm · pages 2 and 3", RealObjectsSection.SideText(side, true));
            side.sizes_mm = new[] { 152.4f, 147.6f };
            Assert.AreEqual("Right side · 148 and 152 mm · pages 2 and 3", RealObjectsSection.SideText(side, true));
            side.sizes_mm = new[] { 152.4f };
            side.count = 1;
            Assert.AreEqual("Right side · 152 mm · pages 2 and 3", RealObjectsSection.SideText(side, true));

            var spec = ObjectLibrary.Create("box", UsersBox, "Box", new List<ObjectSpec>(), null, true);
            spec.markers = new List<ObjectMarker> { new ObjectMarker { id = 104, size = 0.06f, face = "right" } };
            RealObjectRegistry.TakeStood(spec, r);
            Near(new Vector3(0.18f, 0.225f, 0.295f), spec.Size, "its size as it now stands");
            Assert.AreEqual("top", spec.markers.Single().face, "its right side's sticker is on top now");
            Assert.AreEqual(2, spec.grab.Count);
            Assert.AreEqual(-0.09f, spec.grab[0].Point.x, 1e-4f, "held at its new left side");
            Assert.AreEqual(0.45f * 0.225f, spec.grab[0].Point.y, 1e-4f, "at 45 % of its new height");

            var same = ObjectLibrary.Create("box", UsersBox, "Box", new List<ObjectSpec>(), null, true);
            RealObjectRegistry.TakeStood(same, new PagesResult { ok = true, turned = false, size = new[] { 1f, 1f, 1f } });
            Near(UsersBox, same.Size, "as it was");
        }

        [Test]
        public void ARetiredObjectIsKeptButNeverOffered()
        {
            var f = new ObjectFile();
            var old = Real("box_1", "Box", 100, 101, 102);
            old.retired = "2026-11-29 20:22:07";
            f.objects.Add(old);
            f.objects.Add(Real("box_2", "Box", 105, 107));
            ObjectStore.Save(f, file);
            CollectionAssert.AreEqual(new[] { "box_2" }, RealObjectRegistry.Registered(file).Select(o => o.id).ToArray(), "Teach never offers it");
            Assert.AreEqual(2, ObjectStore.Load(file).objects.Count, "kept in the file");
            Assert.AreEqual("2026-11-29 20:22:07", ObjectStore.Load(file).objects.First(o => o.id == "box_1").retired);
            Assert.IsFalse(RealObjectRegistry.IsRegistered(old));
            Assert.AreEqual("", new ObjectSpec().retired);
            var box = Real("box_2", "Box", 105, 107);
            box.planned.Add(new ObjectMarker { id = 106, size = 0.065f, face = "right" });
            var seen = new List<SeenMarker> { new SeenMarker { id = 106 }, new SeenMarker { id = 140 } };
            CollectionAssert.AreEqual(new[] { 140 }, RealObjectRegistry.Unregistered(seen, new[] { box }));
        }

        [Test]
        public void WhereItIsAndWhy()
        {
            var s = JsonUtility.FromJson<TrackedObjectState>("{\"id\":\"box_2\",\"state\":\"lost\",\"why\":\"Lost: last seen 3 s ago, kept where it was.\",\"moving\":true}");
            Assert.AreEqual("Lost: last seen 3 s ago, kept where it was.", s.why);
            Assert.IsTrue(s.moving, "gliding to where it is now, never a jump");
            Assert.AreEqual("", new TrackedObjectState().why);
        }

        [Test]
        public void RemoveKeepsItAsRemovedAndRestoreBringsItBack()
        {
            var f = new ObjectFile();
            f.objects.Add(Real("box_1", "Box", 100, 101, 102));
            f.objects.Add(Real("box_2", "Large box", 120, 121));
            ObjectStore.Save(f, file);
            Assert.IsTrue(RealObjectRegistry.Remove("box_1", file));
            CollectionAssert.AreEqual(new[] { "box_2" }, RealObjectRegistry.Registered(file).Select(o => o.id).ToArray(), "no longer registered");
            var kept = ObjectStore.Load(file).objects.Single(o => o.id == "box_1");
            Assert.IsNotEmpty(kept.removed, "kept in the file as removed, with the time");
            Assert.AreEqual("", kept.retired, "not retired: its stickers are still on it");
            CollectionAssert.AreEqual(new[] { 100, 101, 102 }, kept.markers.Select(m => m.id).ToArray(), "with its own stickers");
            Assert.AreEqual("2026-11-24 15:10:00", kept.markers[0].touched, "and its fit");
            CollectionAssert.AreEqual(new[] { "box_1" }, RealObjectRegistry.Removed(file).Select(o => o.id).ToArray());
            Assert.AreEqual("box_1", RealObjectRegistry.RemovedOwner(new[] { 101, 140 }, file)?.id);
            Assert.IsNull(RealObjectRegistry.RemovedOwner(new[] { 120, 140 }, file), "a registered object's codes are not a removed one's");
            Assert.IsNull(RealObjectRegistry.Restore("box_2", file), "only a removed object is restored");
            Assert.AreEqual("Box", RealObjectRegistry.Restore("box_1", file));
            var back = RealObjectRegistry.Registered(file).Single(o => o.id == "box_1");
            Assert.AreEqual(("Box", ""), (back.name, back.removed));
            CollectionAssert.AreEqual(new[] { 100, 101, 102 }, back.markers.Select(m => m.id).ToArray(), "under its own id with its own stickers");
            Assert.AreEqual("2026-11-24 15:10:00", back.markers[0].touched, "with its fit unchanged");
            Assert.AreEqual(0, RealObjectRegistry.Removed(file).Count);
            Assert.IsTrue(RealObjectRegistry.Remove("box_1", file));
            ObjectStore.Put(Real("box_5", "Box", 130), file);
            Assert.AreEqual("Box 2", RealObjectRegistry.Restore("box_1", file));
            Assert.IsTrue(RealObjectRegistry.Remove("box_1", file));
            ObjectStore.Put(Real("box_9", "Other", 102), file);
            Assert.IsNull(RealObjectRegistry.Restore("box_1", file));
            Assert.IsFalse(RealObjectRegistry.IsRegistered("box_1", file));
            var old = Real("box_0", "Old box", 140);
            old.retired = "2026-11-29 20:22:07";
            ObjectStore.Put(old, file);
            Assert.IsFalse(RealObjectRegistry.Removed(file).Any(o => o.id == "box_0"));
            Assert.IsNull(RealObjectRegistry.Restore("box_0", file));
        }

        [Test]
        public void ARemovedObjectsStickersSetItUpAgainAndNeverGoToAnother()
        {
            var f = new ObjectFile();
            var old = Real("box_1", "Box", 100, 101, 102);
            old.removed = "2026-11-30 21:30:00";
            f.objects.Add(old);
            var printed = Real("box_3", "Large box");
            printed.planned.Add(new ObjectMarker { id = 120, size = 0.1f, face = "top" });
            f.objects.Add(printed);
            ObjectStore.Save(f, file);
            var reg = RealObjectRegistration.Begin("box", "Crate", new Vector3(0.4f, 0.3f, 0.3f), 5f, file);
            Assert.IsTrue(reg.UseSeen(new List<SeenMarker> { new SeenMarker { id = 100, size = 0.06f }, new SeenMarker { id = 101, size = 0.06f },
                new SeenMarker { id = 120, size = 0.1f } }));
            Assert.AreEqual(("box_1", "Box"), (reg.Draft.id, reg.Draft.name), "set up again, not a new object");
            CollectionAssert.AreEquivalent(new[] { 100, 101, 102 }, reg.Draft.markers.Select(m => m.id).ToArray(), "its own stickers, never the Large box's");
            StringAssert.Contains("These are Box's stickers (removed 21:30)", reg.Status);
            Assert.IsTrue(reg.StartFit());
            Assert.IsTrue(RealObjectRegistry.IsRegistered("box_1", file), "tracked while fitting");
            reg.Cancel();
            Assert.AreEqual("2026-11-30 21:30:00", ObjectStore.Load(file).objects.Single(o => o.id == "box_1").removed, "put back as removed");
            reg = RealObjectRegistration.Begin("box", "Crate", new Vector3(0.4f, 0.3f, 0.3f), 5f, file);
            Assert.IsTrue(reg.UseSeen(new List<SeenMarker> { new SeenMarker { id = 100, size = 0.06f } }));
            reg.StartFit();
            reg.Take(new FitResult { ok = true, used = new[] { 100, 101, 102 }, markers = new List<ObjectMarker>
            {
                new ObjectMarker { id = 100, face = "top", center = new[] { 0f, 0.3f, 0f }, normal = new[] { 0f, 1f, 0f }, up = new[] { 0f, 0f, -1f } },
                new ObjectMarker { id = 101, face = "front", center = new[] { 0f, 0.15f, -0.15f }, normal = new[] { 0f, 0f, -1f }, up = new[] { 0f, 1f, 0f } },
                new ObjectMarker { id = 102, face = "right", center = new[] { 0.2f, 0.15f, 0f }, normal = new[] { 1f, 0f, 0f }, up = new[] { 0f, 1f, 0f } },
            } });
            Assert.IsTrue(reg.Finish());
            var box = RealObjectRegistry.Registered(file).Single(o => o.id == "box_1");
            Assert.AreEqual(("Box", "", ""), (box.name, box.removed, box.retired));
            Assert.AreEqual(2, ObjectStore.Load(file).objects.Count, "no new object");
            var other = RealObjectRegistration.Begin("box", "Crate", new Vector3(0.4f, 0.3f, 0.3f), 5f, file);
            Assert.IsFalse(other.UseSet(new PrintedSet { markers = new List<PrintedMarker> { new PrintedMarker { id = 120, face = "top", size = 0.1f } } }));
            Assert.IsFalse(other.Draft.markers.Any(m => m.id == 120 || m.id <= 102), "neither the Large box's nor the Box's codes");
            StringAssert.Contains("other objects' markers", other.Status);
        }

        [Test]
        public void RegisterItAsNewRetiresTheRemovedOneForGood()
        {
            var old = Real("box_1", "Box", 100, 101, 102);
            old.removed = "2026-11-30 21:30:00";
            ObjectStore.Save(new ObjectFile { objects = new List<ObjectSpec> { old } }, file);
            var reg = RealObjectRegistration.Begin("box", "Crate", new Vector3(0.4f, 0.3f, 0.3f), 5f, file);
            reg.ReplaceRemoved("box_1");
            Assert.IsTrue(reg.UseSeen(new List<SeenMarker> { new SeenMarker { id = 100, size = 0.06f }, new SeenMarker { id = 101, size = 0.06f } }));
            Assert.AreNotEqual("box_1", reg.Draft.id, "a new object");
            Assert.AreEqual("Crate", reg.Draft.name);
            CollectionAssert.AreEquivalent(new[] { 100, 101 }, reg.Draft.markers.Select(m => m.id).ToArray(), "with the stickers in view");
            StringAssert.Contains("These are Box's stickers. Registering them as a new object retires Box for good.", reg.Status);
            reg.StartFit();
            Assert.IsNotEmpty(ObjectStore.Load(file).objects.Single(o => o.id == "box_1").removed, "not retired before it is registered");
            reg.Take(new FitResult { ok = true, used = new[] { 100, 101 }, markers = new List<ObjectMarker>
            {
                new ObjectMarker { id = 100, face = "top", center = new[] { 0f, 0.3f, 0f }, normal = new[] { 0f, 1f, 0f }, up = new[] { 0f, 0f, -1f } },
                new ObjectMarker { id = 101, face = "front", center = new[] { 0f, 0.15f, -0.15f }, normal = new[] { 0f, 0f, -1f }, up = new[] { 0f, 1f, 0f } },
            } });
            Assert.IsTrue(reg.Finish());
            Assert.AreEqual("Crate", RealObjectRegistry.Registered(file).Single().name);
            Assert.IsNotEmpty(ObjectStore.Load(file).objects.Single(o => o.id == "box_1").retired, "retired for good");
            Assert.AreEqual(0, RealObjectRegistry.Removed(file).Count, "it leaves the Removed card");
        }

        [Test]
        public void ACancelledNewObjectLeavesNothing()
        {
            var reg = RealObjectRegistration.Begin("crate", "", new Vector3(0.6f, 0.4f, 0.4f), -1f, file);
            reg.UseSet(new PrintedSet { markers = new List<PrintedMarker> { new PrintedMarker { id = 130, face = "top", size = 0.1f } } });
            reg.StartFit();
            Assert.AreEqual(1, ObjectStore.Load(file).objects.Count, "saved for the cameras while fitting");
            reg.Cancel();
            Assert.AreEqual(0, ObjectStore.Load(file).objects.Count);
        }
    }
}
