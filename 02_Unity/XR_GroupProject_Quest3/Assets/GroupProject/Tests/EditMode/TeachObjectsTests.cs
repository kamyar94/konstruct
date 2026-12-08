using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject.Tests
{
    // Tests Teach screen items: Objects button, object cards, Moving means and letting-go card
    public class TeachObjectsTests
    {
        [Test]
        public void TheObjectsButtonCountsTheStepsObjects()
        {
            Assert.AreEqual("0", TrainerTablet.ObjectCountWords(0));
            Assert.AreEqual("1", TrainerTablet.ObjectCountWords(1));
            Assert.AreEqual("12", TrainerTablet.ObjectCountWords(12));
            Assert.AreEqual("0", TrainerTablet.ObjectCountWords(-1), "never below nothing");
            Assert.AreEqual(TrainerTablet.CountPillHeight, TrainerTablet.CountPillWidth("1"), "a round pill for one digit");
            Assert.Greater(TrainerTablet.CountPillWidth("12"), TrainerTablet.CountPillWidth("1"), "wider for two");
            Assert.AreEqual(TrainerTablet.StepRowWidth * 2f + 16f, 904f, "Play and Objects share the row, 444 each");
        }

        [Test]
        public void TheLineUnderReadySaysWhenARealObjectIsNotInTheStep()
        {
            const string own = "Not recording yet. Set the box, then Start.";
            Assert.AreEqual("Box is set up but not in this step. Add it under Objects.", TrainerTablet.ReadyLine(0, own, "Box"));
            Assert.AreEqual("Box is set up but not in this step. Add it under Objects.", TrainerTablet.ReadyLine(2, "4.2 s recorded. Start records it again.", "Box"));
            Assert.AreEqual(own, TrainerTablet.ReadyLine(0, own, null), "nothing offered: the step's own line");
            Assert.AreEqual("0:07", TrainerTablet.ReadyLine(1, "0:07", "Box"), "not while recording");
            Assert.AreEqual("Hold the start pose", TrainerTablet.ReadyLine(3, "Hold the start pose", "Box"), "not while counting");
        }

        static ObjectSpec Real(string id, string name, string registered, string created = "2026-11-20 09:00:00") =>
            new ObjectSpec { id = id, name = name, kind = "box", matched = true, registered = registered, created = created };

        [Test]
        public void AddAnObjectListsTheLibraryAndTheRegisteredObjectsNotInTheStep()
        {
            CollectionAssert.AreEqual(ObjectLibrary.Kinds.Select(k => k.Key), ObjectPages.VirtualChoices.Select(k => k.Key), "every kind of the library");
            Assert.AreEqual("60 × 32 × 40 cm", ObjectPages.SizeWords(ObjectLibrary.Get("crate").Size));

            var older = Real("box_1", "Box", "2026-11-30 10:00:00");
            var newer = Real("box_2", "Large box", "2026-11-30 12:00:00");
            var unregisteredTime = Real("box_3", "Small box", "", "2026-11-30 11:00:00");
            var registered = new List<ObjectSpec> { older, newer, unregisteredTime };
            CollectionAssert.AreEqual(new[] { "box_2", "box_3", "box_1" }, ObjectPages.RealChoices(registered, new ObjectSpec[0]).Select(o => o.id), "newest first");
            CollectionAssert.AreEqual(new[] { "box_3", "box_1" }, ObjectPages.RealChoices(registered, new[] { newer.Copy() }).Select(o => o.id), "not the one in the step");
            CollectionAssert.AreEqual(new[] { "box_2" }, ObjectPages.RealChoices(registered, null, 1).Select(o => o.id), "at most the rows there are");
            CollectionAssert.IsEmpty(ObjectPages.RealChoices(null, null));
        }

        [Test]
        public void ARealRowSaysWhetherTheCamerasSeeIt()
        {
            var box = Real("box_1", "Box", "2026-11-30 10:00:00");
            var seen = RealObjectRegistry.StateFrom(box, new TrackedObjectState { id = "box_1", state = "tracked", cameras = 2, markers = 4 }, true);
            Assert.AreEqual(("In view · 4 markers", UiTone.Safe), ObjectPages.InViewWords(seen));
            var one = RealObjectRegistry.StateFrom(box, new TrackedObjectState { id = "box_1", state = "tracked", cameras = 1, markers = 1 }, true);
            Assert.AreEqual(("In view · 1 marker", UiTone.Safe), ObjectPages.InViewWords(one));
            Assert.AreEqual((ObjectPages.NotInView, UiTone.Resting), ObjectPages.InViewWords(RealObjectRegistry.StateFrom(box, null, true)));
            Assert.AreEqual((ObjectPages.NotInView, UiTone.Resting), ObjectPages.InViewWords(RealObjectRegistry.StateFrom(box, null, false)), "no service: not in view");
            var held = RealObjectRegistry.StateFrom(box, new TrackedObjectState { id = "box_1", state = "held" }, true);
            Assert.AreEqual(ObjectPages.NotInView, ObjectPages.InViewWords(held).words, "held at its last place is not seen now");
        }

        [Test]
        public void EachObjectHasACardAndOnlyAVirtualOneCarriesItsLettingGoCard()
        {
            var virtualBox = ObjectLibrary.Create("box", null, "Large box", null, null, false);
            var realBox = Real("box_1", "Box", "2026-11-30 10:00:00");
            Assert.AreEqual(ObjectPages.VirtualLine, ObjectPages.KindLine(virtualBox));
            Assert.AreEqual(ObjectPages.RealLine, ObjectPages.KindLine(realBox));
            realBox.weight_kg = 12f;
            Assert.AreEqual(ObjectPages.RealLine, ObjectPages.KindLine(realBox), "a real object's weight comes from the main menu, not shown here");
            Assert.IsTrue(ObjectPages.ShowsLettingGo(virtualBox));
            Assert.IsFalse(ObjectPages.ShowsLettingGo(realBox), "a real object never shows the letting-go card");
            Assert.AreEqual(ObjectPages.CardHeader + LettingGoCard.Height + 16f, ObjectPages.CardHeight(virtualBox));
            Assert.AreEqual(ObjectPages.CardHeader, ObjectPages.CardHeight(realBox));

            CollectionAssert.AreEqual(new[] { 0 }, ObjectPages.CardPages(new ObjectSpec[0]));
            CollectionAssert.AreEqual(new[] { 0 }, ObjectPages.CardPages(new[] { virtualBox, realBox, Real("box_2", "Large box", "") }), "a virtual box and two real ones");
            CollectionAssert.AreEqual(new[] { 0, 1 }, ObjectPages.CardPages(new[] { virtualBox, virtualBox.Copy() }), "two virtual boxes take two pages");
            var five = Enumerable.Range(0, 5).Select(i => Real("r" + i, "Box " + i, "")).ToList();
            CollectionAssert.AreEqual(new[] { 0, ObjectPages.CardSlots }, ObjectPages.CardPages(five), "at most four cards a page");
        }

        [Test]
        public void TheMovingMeansRingFollowsTheValue()
        {
            Assert.AreEqual(33.6f, MovingMeansCard.RingRadius(9), 1e-4f, "9 cm, to scale");
            Assert.AreEqual(MovingMeansCard.RingAtMax, MovingMeansCard.RingRadius(RealMove.MaxCm), 1e-4f);
            Assert.AreEqual(56f * 5f / 15f, MovingMeansCard.RingRadius(RealMove.MinCm), 1e-4f);
            for (int cm = RealMove.MinCm; cm < RealMove.MaxCm; cm++)
                Assert.Less(MovingMeansCard.RingRadius(cm), MovingMeansCard.RingRadius(cm + 1), "it grows with the value");
            Assert.AreEqual(MovingMeansCard.RingRadius(RealMove.MaxCm), MovingMeansCard.RingRadius(40), "kept within 5 to 15 cm");
            Assert.AreEqual(MovingMeansCard.RingRadius(RealMove.DefaultCm), MovingMeansCard.RingRadius(0), "not set: the default");
            Assert.LessOrEqual(MovingMeansCard.RingRadius(RealMove.MaxCm) + 3f, MovingMeansCard.Picture / 2f, "inside its picture");
            Assert.AreEqual("9 cm", MovingMeansCard.ValueWords(9));
        }

        [Test]
        public void TheMovingMeansStepperSetsTheSameValue()
        {
            string file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "xre_main_menu_" + System.Guid.NewGuid().ToString("N") + ".json");
            MenuSettings.OverridePath = file;
            MenuSettings.Reload();
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var card = MovingMeansCard.Build(canvas.transform, "Moving Means Card", Vector2.zero);
                Assert.AreEqual("9 cm", card.ValueShown);
                Assert.AreEqual(new Vector2(392f, 220f), ((RectTransform)card.transform).sizeDelta, "392 by 220");
                foreach (var b in card.GetComponentsInChildren<Button>(true))
                    Assert.GreaterOrEqual(((RectTransform)b.transform).sizeDelta.y, UiKit.MinTarget, b.name);
                Assert.AreEqual(new Vector2(MovingMeansCard.TextLeft, MovingMeansCard.StepperTop), ((RectTransform)card.Minus.transform).anchoredPosition * new Vector2(1f, -1f), "the stepper at (150, 48)");
                card.Plus.onClick.Invoke();
                card.Refresh();
                Assert.AreEqual(10, MenuSettings.RealMoveCm, "the step page's plus sets the menu's value");
                Assert.AreEqual("10 cm", card.ValueShown);
                for (int i = 0; i < 20; i++) card.Minus.onClick.Invoke();
                card.Refresh();
                Assert.AreEqual(RealMove.MinCm, MenuSettings.RealMoveCm);
                Assert.IsFalse(card.Minus.interactable, "at 5 cm the minus rests");
                Assert.IsTrue(card.Plus.interactable);
            }
            finally
            {
                Object.DestroyImmediate(canvas);
                MenuSettings.OverridePath = null;
                MenuSettings.Reload();
                if (System.IO.File.Exists(file)) System.IO.File.Delete(file);
            }
        }

        [Test]
        public void MovingMeansSitsUnderTheDescriptionAndReadysLineIs290Wide()
        {
            Assert.AreEqual(560f, TrainerTablet.MovingMeansLeft);
            Assert.AreEqual(288f, TrainerTablet.MovingMeansTop);
            Assert.AreEqual(952f, TrainerTablet.MovingMeansLeft + MovingMeansCard.Width, "on the content's right edge");
            Assert.LessOrEqual(TrainerTablet.MovingMeansTop + MovingMeansCard.Height + 16f, TrainerTablet.StepRowTop, "clear of Play and Objects");
            Assert.LessOrEqual(TrainerTablet.TeachDescTop + TrainerTablet.TeachDescHeight + 12f, TrainerTablet.MovingMeansTop, "clear of the description");
            Assert.AreEqual(290f, TrainerTablet.StateWidth);
            Assert.LessOrEqual(240f + TrainerTablet.StateWidth, TrainerTablet.MovingMeansLeft - 16f);
        }

        [Test]
        public void AVirtualObjectsWeightIsKilogramsToOneDecimalUpTo50()
        {
            Assert.IsTrue(ObjectPages.TryKg("5", out float kg));
            Assert.AreEqual(5f, kg, 1e-5f);
            Assert.IsTrue(ObjectPages.TryKg("12.5", out kg));
            Assert.AreEqual(12.5f, kg, 1e-5f);
            Assert.IsTrue(ObjectPages.TryKg("7,5", out kg), "a comma as the decimal point");
            Assert.AreEqual(7.5f, kg, 1e-5f);
            Assert.IsTrue(ObjectPages.TryKg("7.04", out kg));
            Assert.AreEqual(7f, kg, 1e-5f, "one decimal");
            Assert.IsTrue(ObjectPages.TryKg("0", out kg));
            Assert.AreEqual(0f, kg);
            Assert.IsTrue(ObjectPages.TryKg("50", out kg));
            Assert.IsFalse(ObjectPages.TryKg("50.5", out _), "50 at most");
            Assert.IsFalse(ObjectPages.TryKg("-1", out _));
            Assert.IsFalse(ObjectPages.TryKg("", out _));
            Assert.IsFalse(ObjectPages.TryKg("kg", out _));
            Assert.AreEqual("5", ObjectPages.KgWords(5f));
            Assert.AreEqual("12.5", ObjectPages.KgWords(12.5f));

            var crate = ObjectLibrary.Create("crate", null, "Crate", null, null, false);
            Assert.AreEqual(ObjectPages.VirtualLine, ObjectPages.KindLine(crate), "no weight set yet");
            crate.weight_kg = 5f;
            Assert.AreEqual("Virtual · by the BOX mark · 5 kg", ObjectPages.KindLine(crate));
            crate.weight_kg = 12.5f;
            Assert.AreEqual("Virtual · by the BOX mark · 12.5 kg", ObjectPages.KindLine(crate));
            var step = new StepObjects();
            step.Objects.Add(crate);
            Assert.AreEqual(12.5f, TrainingObjects.LoadOfStep(step).Kg, 1e-5f);

            Assert.AreEqual(72f, ObjectPages.MenuHeightFor(1), "Remove only, for a real object");
            Assert.AreEqual(140f, ObjectPages.MenuHeightFor(2), "Weight and Remove, for a virtual one");
        }

        [Test]
        public void TheLettingGoCardShowsTheObjectsValuesAndSetsNothing()
        {
            Assert.AreEqual("20%", LettingGoCard.ShareWords(0.20f));
            Assert.AreEqual("0.4 s", LettingGoCard.SecondsWords(0.4f));
            var box = ObjectLibrary.Create("box", new Vector3(0.225f, 0.30f, 0.35f), "Box", null, null, false);
            Assert.AreEqual(0.045f, HandHeldObjects.SlipMetres(box), 1e-5f);
            Assert.AreEqual("of the box (4.5 cm)", LettingGoCard.OfWords(box));
            var crate = ObjectLibrary.Create("crate", null, null, null, null, false);
            Assert.AreEqual("of the crate (12 cm)", LettingGoCard.OfWords(crate), "20% of the 60 cm between its handles");
            var one = new ObjectSpec { kind = "box", Size = new Vector3(0.5f, 0.2f, 0.3f) };
            one.grab.Add(new GrabPoint { name = "Handle", Point = new Vector3(0f, 0.2f, 0f), Normal = Vector3.up });
            Assert.AreEqual(0.04f, HandHeldObjects.SlipMetres(one), 1e-5f, "20% of its 20 cm height");

            Assert.AreEqual(0f, LettingGoCard.RingFill(0f, 0.4f), 1e-5f);
            Assert.AreEqual(0.5f, LettingGoCard.RingFill(0.2f, 0.4f), 1e-4f, "it fills over the time");
            Assert.AreEqual(1f, LettingGoCard.RingFill(0.9f, 0.4f), 1e-5f, "then stays full for a moment");
            Assert.AreEqual(0.5f, LettingGoCard.RingFill(0.4f + LettingGoCard.HoldFullSeconds + 0.2f, 0.4f), 1e-3f, "and fills again");

            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var card = LettingGoCard.Build(canvas.transform, "Letting Go", Vector2.zero);
                card.Show(box);
                Assert.AreEqual("20%", card.ShareShown, "from ReleaseShare");
                Assert.AreEqual("of the box (4.5 cm)", card.OfShown);
                Assert.AreEqual("0.4 s", card.SecondsShown, "from ReleaseSeconds");
                CollectionAssert.IsEmpty(card.GetComponentsInChildren<Button>(true), "shown, not set: no plus or minus");
                Assert.AreEqual(new Vector2(LettingGoCard.Width, LettingGoCard.Height), ((RectTransform)card.transform).sizeDelta, "856 by 214");
                var kept = box.Copy();
                kept.release_share = 0.10f;
                kept.release_seconds = 0.3f;
                card.Show(kept);
                Assert.AreEqual("10%", card.ShareShown, "an object's own values, as kept in the tutorial");
                Assert.AreEqual("0.3 s", card.SecondsShown);
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        static readonly List<HandHoldRule.Point> BoxGrabs = new List<HandHoldRule.Point>
        {
            new HandHoldRule.Point(new Vector3(-0.1125f, 0.15f, 0f), Vector3.left),
            new HandHoldRule.Point(new Vector3(0.1125f, 0.15f, 0f), Vector3.right),
        };
        static readonly Vector3 BoxSize = new Vector3(0.225f, 0.30f, 0.35f);

        static HandHoldRule.Hand H(Vector3 p) => new HandHoldRule.Hand(p);

        // Picks the box up, then both hands slip by slip for some time
        static List<HandHoldRule.Phase> SlipRun(HandHoldRule rule, Vector3 slip, double seconds)
        {
            var box = new Pose(new Vector3(0f, 0.8f, 0.5f), Quaternion.identity);
            Vector3 l = box.position + BoxGrabs[0].P, r = box.position + BoxGrabs[1].P;
            var phases = new List<HandHoldRule.Phase>();
            double t = 0;
            for (; t < 0.4; t += 1.0 / 30.0) phases.Add(rule.Step(t, H(l), H(r), box, BoxGrabs, BoxSize, out _));
            Assert.AreEqual(HandHoldRule.Phase.Held, rule.Now, "picked up");
            double end = t + seconds;
            for (; t < end - 1e-9; t += 1.0 / 30.0) phases.Add(rule.Step(t, H(l + slip), H(r + slip), box, BoxGrabs, BoxSize, out _));
            return phases;
        }

        [Test]
        public void TheHoldRuleTakesEachVirtualObjectsOwnValuesAndTheDefaultsChangeNothing()
        {
            var rule = new HandHoldRule();
            Assert.AreEqual(0.20f, rule.Share, 1e-6f);
            Assert.AreEqual(0.4f, rule.OutsideSeconds, 1e-6f);
            Assert.AreEqual(new ObjectSpec().ReleaseShare, rule.Share);
            Assert.AreEqual(new ObjectSpec().ReleaseSeconds, rule.OutsideSeconds);
            Assert.AreEqual(0.045f, rule.Share * HandHoldRule.SizeOf(BoxGrabs, BoxSize), 1e-5f);

            var spec = new ObjectSpec();
            foreach (var slip in new[] { new Vector3(0f, 0f, 0.03f), new Vector3(0f, 0f, 0.06f) })
                CollectionAssert.AreEqual(SlipRun(new HandHoldRule(), slip, 1.0), SlipRun(new HandHoldRule { Share = spec.ReleaseShare, OutsideSeconds = spec.ReleaseSeconds }, slip, 1.0));
            var wide = new HandHoldRule();
            SlipRun(wide, new Vector3(0f, 0f, 0.06f), 0.35);
            Assert.AreEqual(HandHoldRule.Phase.Held, wide.Now, "not before 0.4 s");
            SlipRun(wide = new HandHoldRule(), new Vector3(0f, 0f, 0.06f), 0.6);
            Assert.AreNotEqual(HandHoldRule.Phase.Held, wide.Now, "let go");

            var at20 = new HandHoldRule();
            SlipRun(at20, new Vector3(0f, 0f, 0.03f), 1.0);
            Assert.AreEqual(HandHoldRule.Phase.Held, at20.Now, "20%: a 3 cm slip stays held");
            var at10 = new HandHoldRule { Share = 0.10f };
            SlipRun(at10, new Vector3(0f, 0f, 0.03f), 1.0);
            Assert.AreNotEqual(HandHoldRule.Phase.Held, at10.Now, "10%: a 3 cm slip drops it");

            var quick = new HandHoldRule { Share = 0.10f, OutsideSeconds = 0.3f };
            SlipRun(quick, new Vector3(0f, 0f, 0.03f), 0.45);
            Assert.AreNotEqual(HandHoldRule.Phase.Held, quick.Now, "0.3 s");
            var slow = new HandHoldRule { Share = 0.10f, OutsideSeconds = 0.5f };
            SlipRun(slow, new Vector3(0f, 0f, 0.03f), 0.45);
            Assert.AreEqual(HandHoldRule.Phase.Held, slow.Now, "0.5 s");
        }

        [Test]
        public void HandHeldObjectsTakeTheValuesOfAVirtualObjectsSpecOnly()
        {
            var spec = ObjectLibrary.Create("box", null, "Box", null, null, false);
            spec.release_share = 0.10f;
            spec.release_seconds = 0.3f;
            var view = ObjectView.Create(null, spec);
            var plain = new GameObject("Plain");
            try
            {
                var body = view.gameObject.AddComponent<Rigidbody>();
                HandHeldObjects.ReleaseOf(body, out float share, out float seconds);
                Assert.AreEqual(0.10f, share, 1e-6f, "a virtual object's own");
                Assert.AreEqual(0.3f, seconds, 1e-6f);
                spec.matched = true;
                HandHeldObjects.ReleaseOf(body, out share, out seconds);
                Assert.AreEqual(HandHoldRule.DefaultShare, share, "a real object's values are never used");
                Assert.AreEqual(HandHoldRule.DefaultOutsideSeconds, seconds);
                HandHeldObjects.ReleaseOf(plain.AddComponent<Rigidbody>(), out share, out seconds);
                Assert.AreEqual(HandHoldRule.DefaultShare, share, "no spec: the defaults");
                Assert.AreEqual(HandHoldRule.DefaultOutsideSeconds, seconds);
            }
            finally
            {
                Object.DestroyImmediate(view.gameObject);
                Object.DestroyImmediate(plain);
            }
        }
    }
}
