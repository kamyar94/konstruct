using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace XRE.GroupProject.Tests
{
    public class RecycleBinTests
    {
        string root;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "xre_bin_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(root);
            TutorialStore.OverrideRoot = root;
            ProfileStore.OverrideRoot = Path.Combine(root, "Profiles");
            RecycleBin.OverrideRoot = Path.Combine(root, "RecycleBin");
            RecycleBin.Forget();
        }

        [TearDown]
        public void TearDown()
        {
            RecycleBin.OverrideRoot = null;
            ProfileStore.OverrideRoot = null;
            TutorialStore.OverrideRoot = null;
            RecycleBin.Forget();
            try { Directory.Delete(root, true); } catch (Exception) { }
        }

        static List<RecordedFrame> Frames(int n)
        {
            var s = new BodySample();
            DemoBodySource.Pose(0f, s);
            var list = new List<RecordedFrame>();
            for (int i = 0; i < n; i++) list.Add(RecordedFrame.From(s, i / 30f));
            return list;
        }

        static ProfileSession Session(TraineeProfile p, DateTime when)
        {
            var s = ProfileStore.NewSession(p.name, TutorialStore.BuiltIn(), when);
            var r = new TryRecord { step = 0, attempt = 1, stepTitle = "Squat and lift", start = ProfileText.StampOf(when) };
            ProfileStore.SaveTry(p, s, r, Frames(30), null);
            s.ended = ProfileText.StampOf(when.AddMinutes(1));
            ProfileStore.SaveSession(s);
            return s;
        }

        static Tutorial Training(string title, int steps)
        {
            var t = new Tutorial { title = title, author = "Riley" };
            var frames = new Dictionary<int, List<RecordedFrame>>();
            for (int i = 0; i < steps; i++)
            {
                t.steps.Add(new TutorialStep { title = "Step " + (i + 1) });
                frames[i] = Frames(40 + i);
            }
            string dir = TutorialStore.Save(t, frames);
            File.WriteAllText(Path.Combine(dir, "objects.json"), "{\"objects\": []}");
            return TutorialStore.All().Single(o => o.id == t.id);
        }

        static string EarlierSession(string id, string learner)
        {
            string dir = Path.Combine(TutorialStore.SessionsRoot, id);
            Directory.CreateDirectory(dir);
            var rec = new SessionRecord { id = id, learner = learner, tutorialId = TutorialStore.BuiltInId, tutorialTitle = "Box lift from the floor", date = "2026-10-19 01:17:51" };
            rec.trials.Add(new SessionTrial { index = 1, seconds = 9f, trackedSeconds = 8f, peakTrunk = 30f, peakKnee = 60f, framesFile = "trial_1.csv" });
            File.WriteAllText(Path.Combine(dir, "session.json"), JsonUtility.ToJson(rec, true));
            File.WriteAllText(Path.Combine(dir, "trial_1.csv"), "t\n");
            return dir;
        }

        static void EarlierNames(params string[] names)
        {
            Directory.CreateDirectory(ProfileStore.Root);
            File.WriteAllText(Path.Combine(ProfileStore.Root, "profiles.json"), JsonUtility.ToJson(new Profiles { names = names.ToList() }));
        }

        // Every file under a folder, by its path in it, with its bytes
        static Dictionary<string, byte[]> Files(string dir) =>
            Directory.GetFiles(dir, "*", SearchOption.AllDirectories).ToDictionary(f => f.Substring(dir.Length), File.ReadAllBytes);

        static void SameFiles(Dictionary<string, byte[]> before, string dir, string what)
        {
            var after = Files(dir);
            CollectionAssert.AreEquivalent(before.Keys, after.Keys, what + ": the same files");
            foreach (var kv in before) CollectionAssert.AreEqual(kv.Value, after[kv.Key], what + ": " + kv.Key + " unchanged");
        }

        [Test]
        public void ATraineeGoesToTheBinWithTheirSessionsAndComesBackExactly()
        {
            var sam = ProfileStore.Create("Sam");
            var session = Session(sam, new DateTime(2026, 11, 30, 22, 6, 0));
            var before = Files(sam.Folder);
            Assert.AreEqual(0, RecycleBin.Count);
            StringAssert.StartsWith(root, RecycleBin.Root, "never in 05_Data");

            var item = RecycleBin.Remove(ProfileStore.Find("Sam"));
            Assert.AreEqual(1, RecycleBin.Count);
            Assert.AreEqual(RecycleBin.Trainee, item.kind);
            Assert.AreEqual("Sam", item.name);
            Assert.AreEqual(1, item.count, "with their session");
            Assert.IsFalse(Directory.Exists(sam.Folder), "moved, not copied");
            StringAssert.StartsWith(RecycleBin.Root, item.Content);
            Assert.IsTrue(File.Exists(Path.Combine(item.Content, ProfileStore.SessionsFolder, session.id, ProfileStore.SessionFile)), "nothing deleted: the session is in the bin");
            Assert.IsNull(ProfileStore.Find("Sam"), "not on the trainees list");
            Assert.IsEmpty(ProfileStore.All());

            ProfileStore.Save(sam);
            Assert.IsFalse(Directory.Exists(sam.Folder));

            Assert.IsNull(RecycleBin.Restore(RecycleBin.Items()[0]));
            Assert.AreEqual(0, RecycleBin.Count);
            SameFiles(before, sam.Folder, "Sam");
            var back = ProfileStore.Find("Sam");
            Assert.IsNotNull(back);
            Assert.AreEqual(1, back.SessionCount, "back with their session");
            Assert.IsEmpty(Directory.GetDirectories(RecycleBin.Root), "the bin's note goes once it is back");
        }

        [Test]
        public void ATrainingGoesToTheBinWithItsStepsAndComesBackExactly()
        {
            var t = Training("box2", 2);
            string dir = Path.Combine(TutorialStore.TutorialsRoot, t.id);
            var before = Files(dir);
            Assert.Throws<InvalidOperationException>(() => RecycleBin.Remove(TutorialStore.BuiltIn()), "the built-in training stays");

            var item = RecycleBin.Remove(t);
            Assert.AreEqual(RecycleBin.Training, item.kind);
            Assert.AreEqual("box2", item.name);
            Assert.AreEqual(2, item.count);
            Assert.IsFalse(Directory.Exists(dir));
            Assert.IsFalse(TutorialStore.All().Any(o => o.id == t.id), "not on the tasks list");
            Assert.AreEqual(1, TutorialStore.All().Count, "the built-in one stays");

            Assert.IsNull(RecycleBin.Restore(item));
            SameFiles(before, dir, "box2");
            var back = TutorialStore.All().Single(o => o.id == t.id);
            Assert.AreEqual(2, back.steps.Count, "with its steps");
            Assert.AreEqual(40, TutorialStore.LoadFrames(back, 0).Count);
        }

        [Test]
        public void ARecordGoesToTheBinAndComesBackExactly()
        {
            var jordan = ProfileStore.Create("Jordan");
            var older = Session(jordan, new DateTime(2026, 11, 28, 10, 0, 0));
            Session(jordan, new DateTime(2026, 11, 30, 22, 6, 0));
            var sessions = ProfileStore.Sessions(jordan);
            Assert.AreEqual(2, sessions.Count);
            var newest = sessions[0];
            var before = Files(newest.Folder);

            var item = RecycleBin.Remove(newest, jordan);
            Assert.AreEqual(RecycleBin.Record, item.kind);
            Assert.AreEqual("30 Nov 22:06", item.name, "its date and time");
            Assert.AreEqual("Jordan", item.trainee);
            var left = ProfileStore.Sessions(jordan);
            Assert.AreEqual(1, left.Count, "History skips it");
            Assert.AreEqual(older.id, left[0].id);
            Assert.AreEqual(1, ProfileStore.Find("Jordan").SessionCount);

            Assert.IsNull(RecycleBin.Restore(item));
            SameFiles(before, newest.Folder, "the record");
            Assert.AreEqual(2, ProfileStore.Sessions(jordan).Count);
            Assert.AreEqual(1, ProfileStore.Sessions(jordan)[0].tries.Count, "with its try");
        }

        [Test]
        public void AnEarlierRecordGoesToTheBinAndBack()
        {
            EarlierNames("Nn");
            string dir = EarlierSession("20261019_011751_nn", "Nn");
            var before = Files(dir);
            var nn = ProfileStore.Find("Nn");
            var earlier = ProfileStore.Sessions(nn).Single();
            Assert.IsTrue(earlier.Earlier);

            var item = RecycleBin.Remove(earlier, nn);
            Assert.IsFalse(Directory.Exists(dir));
            Assert.IsEmpty(ProfileStore.Sessions(ProfileStore.Find("Nn")));
            Assert.IsNull(RecycleBin.Restore(item));
            SameFiles(before, dir, "the earlier record");
            Assert.AreEqual(1, ProfileStore.Sessions(ProfileStore.Find("Nn")).Count);
        }

        [Test]
        public void TheTraineesListSkipsARemovedTraineesEarlierName()
        {
            EarlierNames("Sam", "Nn");
            var sam = ProfileStore.Create("Sam");
            CollectionAssert.AreEquivalent(new[] { "Sam", "Nn" }, ProfileStore.All().Select(p => p.name));
            RecycleBin.Remove(sam);
            CollectionAssert.AreEqual(new[] { "Nn" }, ProfileStore.All().Select(p => p.name), "the earlier names list does not bring Sam back");

            var nn = ProfileStore.Find("Nn");
            Assert.IsFalse(nn.OnDisk);
            var item = RecycleBin.Remove(nn);
            Assert.IsEmpty(ProfileStore.All());
            Assert.IsTrue(File.Exists(Path.Combine(item.Content, ProfileStore.ProfileFile)));
            Assert.IsNull(RecycleBin.Restore(item));
            Assert.AreEqual("Nn", ProfileStore.All().Single().name);
        }

        [Test]
        public void TheBinListsTheNewestFirstAndCountsThem()
        {
            var sam = ProfileStore.Create("Sam");
            Session(sam, new DateTime(2026, 11, 30, 23, 0, 0));
            var jordan = ProfileStore.Create("Jordan");
            Session(jordan, new DateTime(2026, 11, 30, 22, 6, 0));
            var t = Training("box2", 1);

            RecycleBin.Remove(ProfileStore.Sessions(jordan)[0], jordan);
            RecycleBin.Remove(t);
            RecycleBin.Remove(ProfileStore.Find("Sam"));
            Assert.AreEqual(3, RecycleBin.Count);
            CollectionAssert.AreEqual(new[] { RecycleBin.Trainee, RecycleBin.Training, RecycleBin.Record }, RecycleBin.Items().Select(i => i.kind), "newest first");
            CollectionAssert.AreEqual(new[] { "Sam", "box2", "30 Nov 22:06" }, RecycleBin.Items().Select(i => i.name));

            Assert.IsNull(RecycleBin.Restore(RecycleBin.Items()[1]));
            Assert.AreEqual(2, RecycleBin.Count);
            RecycleBin.Forget();
            Assert.AreEqual(2, RecycleBin.Count, "read again from disk");
        }

        [Test]
        public void ARecordWaitsForItsRemovedTrainee()
        {
            var sam = ProfileStore.Create("Sam");
            Session(sam, new DateTime(2026, 11, 29, 9, 0, 0));
            Session(sam, new DateTime(2026, 11, 30, 9, 0, 0));
            var record = RecycleBin.Remove(ProfileStore.Sessions(sam)[0], sam);
            var trainee = RecycleBin.Remove(ProfileStore.Find("Sam"));
            Assert.AreEqual(1, trainee.count, "the one session left goes with them");

            Assert.AreEqual("Sam is in the recycle bin. Restore Sam first.", RecycleBin.Restore(record));
            Assert.IsFalse(Directory.Exists(sam.Folder), "nothing put back without Sam");
            Assert.IsNull(RecycleBin.Restore(trainee));
            Assert.IsNull(RecycleBin.Restore(record));
            Assert.AreEqual(2, ProfileStore.Find("Sam").SessionCount);
        }

        [Test]
        public void ATraineeComesBackWhenTheirNameIsFree()
        {
            var old = ProfileStore.Create("Sam");
            Session(old, new DateTime(2026, 11, 30, 9, 0, 0));
            var item = RecycleBin.Remove(old);
            var fresh = ProfileStore.Create("Sam");
            Assert.AreNotEqual(old.Folder, fresh.Folder, "a new Sam leaves the old one's place free");
            Assert.AreEqual("There is already a trainee named Sam. Rename them first, then restore this one.", RecycleBin.Restore(item));
            Assert.IsNull(ProfileStore.Rename(fresh, "Sam B"));
            Assert.IsNull(RecycleBin.Restore(item));
            CollectionAssert.AreEquivalent(new[] { "Sam", "Sam B" }, ProfileStore.All().Select(p => p.name));
            Assert.AreEqual(1, ProfileStore.Find("Sam").SessionCount);
        }

        [Test]
        public void EditRenamesATraineeAndKeepsTheirEarlierSessions()
        {
            EarlierNames("Nn", "Riley");
            EarlierSession("20261019_011751_nn", "Nn");
            var nn = ProfileStore.Create("Nn");
            Assert.AreEqual("There is already a trainee named Riley.", ProfileStore.Rename(nn, "riley"));
            Assert.IsNull(ProfileStore.Rename(nn, "Nina"));
            var all = ProfileStore.All();
            CollectionAssert.AreEquivalent(new[] { "Nina", "Riley" }, all.Select(p => p.name), "the old name does not come back");
            var nina = all.Single(p => p.name == "Nina");
            Assert.AreEqual(nn.Folder, nina.Folder, "the same trainee");
            CollectionAssert.AreEqual(new[] { "Nn" }, nina.formerNames);
            Assert.AreEqual(1, nina.SessionCount, "their earlier session stays theirs");
            Assert.IsNull(ProfileStore.Find("Nn"));
        }

        [Test]
        public void EditNamesARecordAndEmptyGivesItsDateAndTimeBack()
        {
            var sam = ProfileStore.Create("Sam");
            Session(sam, new DateTime(2026, 11, 30, 22, 6, 0));
            var s = ProfileStore.Sessions(sam)[0];
            Assert.AreEqual("30 Nov 22:06", ProfileText.SessionName(s), "by default its date and time");
            ProfileStore.RenameSession(sam, s, "  Good lift ");
            Assert.AreEqual("Good lift", ProfileText.SessionName(ProfileStore.Sessions(sam)[0]), "kept in its session.json");
            ProfileStore.RenameSession(sam, ProfileStore.Sessions(sam)[0], "");
            Assert.AreEqual("30 Nov 22:06", ProfileText.SessionName(ProfileStore.Sessions(sam)[0]));

            EarlierNames("Nn");
            string dir = EarlierSession("20261019_011751_nn", "Nn");
            var before = Files(dir);
            var nn = ProfileStore.Find("Nn");
            ProfileStore.RenameSession(nn, ProfileStore.Sessions(nn)[0], "First try");
            SameFiles(before, dir, "the earlier record");
            Assert.AreEqual("First try", ProfileText.SessionName(ProfileStore.Sessions(ProfileStore.Find("Nn"))[0]));
        }

        [Test]
        public void EditOpensATrainingInTeachWithItsRecordings()
        {
            var t = Training("box2", 2);
            var go = new GameObject("Editor Test");
            try
            {
                var editor = go.AddComponent<TutorialEditor>();
                editor.New("Sam");
                Assert.IsFalse(editor.Open(TutorialStore.BuiltIn()), "the built-in task is not opened");
                Assert.IsTrue(editor.Open(t));
                Assert.AreNotSame(t, editor.Current, "a copy until it is saved");
                Assert.AreEqual(t.id, editor.Current.id, "saved again in its own folder");
                Assert.AreEqual("box2", editor.Current.title);
                Assert.AreEqual(2, editor.Current.steps.Count);
                Assert.IsTrue(editor.HasFrames(0) && editor.HasFrames(1), "with its recordings");
                Assert.IsFalse(editor.Dirty);
                Assert.IsNull(editor.PendingDraft, "no draft is offered over it");
                Assert.IsTrue(editor.Close(), "nothing changed: Teach closes without asking");
                editor.Open(t);
                editor.SetTitle("box2 again");
                Assert.IsTrue(editor.Save());
                Assert.AreEqual("box2 again", TutorialStore.All().Single(o => o.id == t.id).title);
                Assert.AreEqual(2, TutorialStore.All().Count, "the same training, not a second one");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void LookingAtARowsDotsPicksTheDotsNotTheRow()
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                canvas.transform.position = new Vector3(0f, 1.5f, 1f);
                canvas.transform.localScale = Vector3.one * 0.001f;           // 1 unit = 1 mm
                var row = UiKit.Button(canvas.transform, "Trainee 0", "Sam", Vector2.zero, new Vector2(904f, 88f), UiVariant.Row, null);
                ((RectTransform)row.transform).anchorMin = ((RectTransform)row.transform).anchorMax = ((RectTransform)row.transform).pivot = new Vector2(0.5f, 0.5f);
                ((RectTransform)row.transform).anchoredPosition = Vector2.zero;
                var dots = RowMenu.Dots(row.transform, new Vector2(TrainerTablet.DotsLeft, 12f), null);
                var list = new List<UnityEngine.UI.Selectable> { row, dots };
                Vector3 onDots = ((RectTransform)dots.transform).TransformPoint(((RectTransform)dots.transform).rect.center);
                var origin = new Vector3(onDots.x, onDots.y, 0f);
                Assert.AreSame(dots, LookSelect.Under(list, origin, Vector3.forward, out _), "the dots, not the row under them");
                Assert.AreSame(dots, LookSelect.Under(list, origin, Vector3.forward, out _, row), "also while the row was filling");
                var onRow = new Vector3(canvas.transform.position.x - 0.3f, 1.5f, 0f);
                Assert.AreSame(row, LookSelect.Under(list, onRow, Vector3.forward, out _), "the row elsewhere");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        [Test]
        public void TheListScrollsOnlyWhenItMustAndNeverCutsARowAtItsTop()
        {
            const float Pitch = 100f, Row = 88f, Height = 388f, Room = 508f, Card = 196f;
            var page = new GameObject("Page", typeof(RectTransform));
            try
            {
                ((RectTransform)page.transform).sizeDelta = new Vector2(1000f, 760f);
                var list = UiKit.Rect(page.transform, "Trainees", new Vector2(48f, 124f), new Vector2(904f, Height));
                var content = UiKit.Rect(list, "Rows", Vector2.zero, new Vector2(904f, Height));
                var scroll = list.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
                scroll.viewport = list;
                scroll.content = content;
                scroll.horizontal = false;
                var rows = new List<RectTransform>();
                for (int i = 0; i < 8; i++) rows.Add(UiKit.Rect(content, "Trainee " + i, new Vector2(0f, i * Pitch), new Vector2(904f, Row)));

                void NoRowCut(string what)
                {
                    float scrolled = content.anchoredPosition.y;
                    foreach (var r in rows)
                    {
                        if (!r.gameObject.activeSelf) continue;
                        float top = -r.anchoredPosition.y - scrolled, bottom = top + Row;
                        Assert.IsFalse(top < -0.5f && bottom > 0.5f, $"{what}: {r.name} is cut by the list's top edge");
                    }
                }

                RowMenu.LayRows(rows, 3, Pitch, Row, content, scroll, Height, Room, 2, Card);
                Assert.AreEqual(0f, content.anchoredPosition.y, "it fits: no scrolling");
                Assert.AreEqual(396f, list.sizeDelta.y, 0.01f, "the list takes the room it needs");
                NoRowCut("three trainees");
                RowMenu.LayRows(rows, 3, Pitch, Row, content, scroll, Height, Room);
                Assert.AreEqual(Height, list.sizeDelta.y, 0.01f, "back to its height");
                Assert.AreEqual(0f, content.anchoredPosition.y);

                foreach (int at in Enumerable.Range(0, 8).Concat(Enumerable.Range(0, 8).Reverse()))
                {
                    RowMenu.LayRows(rows, 8, Pitch, Row, content, scroll, Height, Room, at, Card);
                    float y = content.anchoredPosition.y, view = list.sizeDelta.y;
                    Assert.AreEqual(Room, view, 0.01f, "the list takes all the room");
                    Assert.AreEqual(0f, Mathf.Repeat(y, Pitch), 0.01f, $"card at {at}: the top edge on a row's top");
                    Assert.LessOrEqual(at * Pitch - y, view, $"card at {at}: its top shows");
                    Assert.GreaterOrEqual(at * Pitch - y, 0f, $"card at {at}: its top shows");
                    Assert.LessOrEqual(at * Pitch + Card - y, view + 0.01f, $"card at {at}: its bottom shows");
                    Assert.GreaterOrEqual(content.sizeDelta.y, y + view - 0.01f, $"card at {at}: the list can stay there");
                    NoRowCut($"card at {at}");
                }
                RowMenu.LayRows(rows, 8, Pitch, Row, content, scroll, Height, Room, 7, Row);
                Assert.AreEqual(0f, Mathf.Repeat(content.anchoredPosition.y, Pitch), 0.01f);
                Assert.LessOrEqual(7 * Pitch + Row - content.anchoredPosition.y, list.sizeDelta.y + 0.01f);
                NoRowCut("a name typed at the last row");
            }
            finally
            {
                Object.DestroyImmediate(page);
            }
        }

        [Test]
        public void RemoveAndTheBinReadAsTheSpec()
        {
            Assert.AreEqual("Remove Sam?", BinText.Question("Sam"));
            Assert.AreEqual("Sam and 1 session go to the recycle bin on Home. You can restore them there.", BinText.TraineeLine("Sam", 1));
            Assert.AreEqual("Riley goes to the recycle bin on Home. You can restore them there.", BinText.TraineeLine("Riley", 0));
            Assert.AreEqual("box2 and its 1 step go to the recycle bin on Home. You can restore them there.", BinText.TrainingLine("box2", 1));
            Assert.AreEqual("30 Nov 22:06 goes to the recycle bin on Home. You can restore it there.", BinText.RecordLine("30 Nov 22:06"));
            var now = new DateTime(2026, 12, 1, 23, 50, 0);
            Assert.AreEqual("Trainee · 1 session · removed today 23:41",
                BinText.Meta(new RecycleBin.Item { kind = RecycleBin.Trainee, count = 1, removed = "2026-12-01 23:41:07" }, now));
            Assert.AreEqual("Training · 1 step · removed today 23:40",
                BinText.Meta(new RecycleBin.Item { kind = RecycleBin.Training, count = 1, removed = "2026-12-01 23:40:00" }, now));
            Assert.AreEqual("Record · Jordan · removed 30 Nov",
                BinText.Meta(new RecycleBin.Item { kind = RecycleBin.Record, trainee = "Jordan", removed = "2026-11-30 22:10:00" }, now));
            Assert.AreEqual("Trainee · removed 3 Dec 2025",
                BinText.Meta(new RecycleBin.Item { kind = RecycleBin.Trainee, removed = "2025-12-03 10:00:00" }, now));
            Assert.AreEqual("Removed items stay here until you restore them.", BinText.UnderRows);
        }
    }
}
