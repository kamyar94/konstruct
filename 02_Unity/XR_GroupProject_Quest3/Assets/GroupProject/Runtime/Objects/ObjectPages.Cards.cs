using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The step's objects and the picker
    public sealed partial class ObjectPages
    {
        public const float CardsTop = 112f, CardsBottom = 636f, CardGap = 12f, CardHeader = 88f, CardRadius = 18f;
        public const float PagerTop = 568f, AddTop = 648f, MenuWidth = 336f, MoreSize = 64f;
        public const float TileTop = 200f, TileHeight = 92f, RealRowHeight = 88f;
        public const int CardSlots = 4, RealRows = 4;
        public const string VirtualLine = "Virtual · by the BOX mark", RealLine = "Real · the cameras follow it";
        public const string CarriedNote = "Carried with the wands or both hands.", RegisteredNote = "Registered in the main menu before training.";
        public const string RemoveWords = "Remove from this step", WeightWords = "Weight", NotInView = "Not in view";
        public const float MenuRow = 64f, MaxKg = 50f, WeightFieldWidth = 200f;
        public const string WeightHint = "0 to 50 kg";

        sealed class Card
        {
            public RectTransform Root;
            public TMP_Text Name, Line;
            public Button More;
            public LettingGoCard LettingGo;
            public string Id;
        }

        // Objects in this step
        readonly List<Card> cards = new List<Card>();
        TMP_Text listStatus, pageText;
        Button addButton, previousCards, nextCards;
        RectTransform menu, menuBlocker;
        Button weightRow, removeRow;
        string menuFor;
        int cardPage;
        TMP_InputField kgField;
        string weightFor;
        float weightOpenedAt;
        UiSegments kindSwitch;
        bool pickReal;
        readonly List<Button> virtualTiles = new List<Button>(), realRows = new List<Button>();
        readonly List<TMP_Text> realTitles = new List<TMP_Text>(), realMetas = new List<TMP_Text>();
        TMP_Text virtualNote, realNote;
        List<ObjectSpec> realShown = new List<ObjectSpec>();

        public static bool ShowsLettingGo(ObjectSpec o) => o != null && !o.matched;
        public static string KindLine(ObjectSpec o) =>
            o != null && o.matched ? RealLine : o != null && o.weight_kg >= 0f ? $"{VirtualLine} · {KgWords(o.weight_kg)} kg" : VirtualLine;

        // A weight as typed
        public static bool TryKg(string text, out float kg)
        {
            kg = -1f;
            string t = (text ?? "").Trim().Replace(',', '.');
            if (t.Length == 0 || !float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out float v)) return false;
            if (float.IsNaN(v) || v < 0f || v > MaxKg) return false;
            kg = Mathf.Round(v * 10f) / 10f;
            return true;
        }

        // "5", "12.5"
        public static string KgWords(float kg) => kg.ToString("0.#", CultureInfo.InvariantCulture);

        // The three dots' menu with its rows
        public static float MenuHeightFor(int rows) => 8f + rows * MenuRow + (rows - 1) * 4f;
        public static float CardHeight(ObjectSpec o) => ShowsLettingGo(o) ? CardHeader + LettingGoCard.Height + 16f : CardHeader;

        // The cards on each page
        public static List<int> CardPages(IReadOnlyList<ObjectSpec> list)
        {
            var starts = new List<int> { 0 };
            if (list == null || list.Count == 0) return starts;
            float all = list.Sum(CardHeight) + CardGap * (list.Count - 1);
            if (all <= CardsBottom - CardsTop && list.Count <= CardSlots) return starts;
            float room = PagerTop - CardGap - CardsTop, used = 0f;
            int onPage = 0;
            for (int i = 0; i < list.Count; i++)
            {
                float h = CardHeight(list[i]) + (onPage > 0 ? CardGap : 0f);
                if (onPage > 0 && (used + h > room || onPage >= CardSlots))
                {
                    starts.Add(i);
                    used = CardHeight(list[i]);
                    onPage = 1;
                    continue;
                }
                used += h;
                onPage++;
            }
            return starts;
        }

        // The library's objects to add as virtual ones
        public static IReadOnlyList<ObjectLibrary.Kind> VirtualChoices => ObjectLibrary.Kinds;

        // The registered real objects not in the step yet, the most recently registered first
        public static List<ObjectSpec> RealChoices(IEnumerable<ObjectSpec> registered, IEnumerable<ObjectSpec> inStep, int max = RealRows)
        {
            var taken = new HashSet<string>((inStep ?? Enumerable.Empty<ObjectSpec>()).Where(o => o != null).Select(o => o.id));
            return (registered ?? Enumerable.Empty<ObjectSpec>()).Where(o => o != null && !taken.Contains(o.id))
                .OrderByDescending(o => string.IsNullOrEmpty(o.registered) ? o.created : o.registered, System.StringComparer.Ordinal).Take(max).ToList();
        }

        public static (string words, UiTone tone) InViewWords(RealObjectState s)
        {
            if (!s.Tracked) return (NotInView, UiTone.Resting);
            if (s.MarkersSeen <= 0) return ("In view", UiTone.Safe);
            return ("In view · " + UiCopy.Plural(s.MarkersSeen, "marker"), UiTone.Safe);
        }

        // "40 × 30 × 30 cm"
        public static string SizeWords(Vector3 size) =>
            $"{Cm(size.x)} × {Cm(size.y)} × {Cm(size.z)} cm";

        void BuildList()
        {
            var rt = NewPage(P.List, "Objects in this step", "Back", GoBack, out _);
            for (int i = 0; i < CardSlots; i++)
            {
                int slot = i;
                var c = new Card();
                c.Root = UiKit.Block(rt, "Card " + i, new Vector2(48f, CardsTop), new Vector2(904f, CardHeader), UiKit.Surface2, CardRadius).rectTransform;
                var pic = UiKit.Shapes(c.Root, "Picture", new Vector2(16f, 16f), new Vector2(56f, 56f));
                DrawObjectPicture(pic);
                c.Name = UiKit.OneLine(c.Root, "Name", "", new Vector2(88f, 10f), new Vector2(720f, 38f), 28f, UiKit.Text, true);
                c.Line = UiKit.OneLine(c.Root, "Line", "", new Vector2(88f, 48f), new Vector2(720f, 30f), UiKit.SizeCaption, UiKit.Muted);
                c.More = UiKit.Button(c.Root, "More", "", new Vector2(904f - 16f - MoreSize, 12f), new Vector2(MoreSize, MoreSize), UiVariant.Quiet, () => OpenMenu(slot));
                var skin = c.More.GetComponent<UiSkin>();
                skin.Backing = UiKit.Surface2;
                var dots = UiKit.Shapes(c.More.transform, "Dots", new Vector2(16f, 16f), new Vector2(32f, 32f));
                dots.Design = new Vector2(32f, 32f);
                foreach (float x in new[] { 7f, 16f, 25f }) dots.Disc(new Vector2(x, 16f), 3.2f, Color.white);
                dots.Commit();
                skin.Tinted.Add(dots);
                skin.Refresh(true);
                c.LettingGo = LettingGoCard.Build(c.Root, "Letting Go", new Vector2(24f, CardHeader));
                cards.Add(c);
            }
            listStatus = UiKit.Paragraph(rt, "Status", "", new Vector2(48f, CardsTop), new Vector2(904f, 96f), UiKit.SizeLabel, UiKit.Muted);
            previousCards = UiKit.Button(rt, "Previous Page", "Previous", new Vector2(48f, PagerTop), new Vector2(200f, 64f), UiVariant.Secondary, () => { cardPage--; RefreshList(); });
            pageText = UiKit.OneLine(rt, "Page", "", new Vector2(264f, PagerTop), new Vector2(472f, 64f), UiKit.SizeLabel, UiKit.Muted, false, TextAlignmentOptions.Center);
            nextCards = UiKit.Button(rt, "Next Page", "Next", new Vector2(752f, PagerTop), new Vector2(200f, 64f), UiVariant.Secondary, () => { cardPage++; RefreshList(); });
            addButton = UiKit.Button(rt, "Add", "Add an object", new Vector2(48f, AddTop), new Vector2(904f, 72f), UiVariant.Primary, () => Show(P.Library));
            kgField = UiKit.Input(rt, "Weight Field", WeightHint, Vector2.zero, new Vector2(WeightFieldWidth, 64f), UiKit.SizeBody, false);
            kgField.contentType = TMP_InputField.ContentType.DecimalNumber;
            kgField.characterLimit = 4;
            kgField.onValueChanged.AddListener(WeightTyped);
            kgField.onEndEdit.AddListener(_ => CloseWeight());
            kgField.onSubmit.AddListener(_ => CloseWeight());
            kgField.gameObject.SetActive(false);
            BuildMenu(rt);
        }

        // The three dots' menu
        void BuildMenu(RectTransform page)
        {
            menuBlocker = UiKit.Rect(page, "Menu Blocker", Vector2.zero, new Vector2(W, H));
            UiKit.Fill(menuBlocker);
            var catcher = menuBlocker.gameObject.AddComponent<Image>();
            catcher.color = new Color(0f, 0f, 0f, 0f);
            catcher.raycastTarget = true;
            var close = menuBlocker.gameObject.AddComponent<Button>();
            close.transition = Selectable.Transition.None;
            close.navigation = new Navigation { mode = Navigation.Mode.None };
            close.onClick.AddListener(CloseMenu);
            menu = UiKit.Card(page, "Menu", Vector2.zero, new Vector2(MenuWidth, MenuHeightFor(1)), UiKit.Surface3, 16f, UiKit.LineStrong).rectTransform;
            weightRow = MenuButton("Weight", WeightWords, UiVariant.Secondary, RowGlyphs.Pencil, WeightChosen);
            removeRow = MenuButton("Remove", RemoveWords, UiVariant.LinkDanger, RowGlyphs.Bin, RemoveChosen);
            menuBlocker.gameObject.SetActive(false);
            menu.gameObject.SetActive(false);
        }

        // A menu row
        Button MenuButton(string name, string word, UiVariant variant, System.Action<UiShapes> glyph, UnityEngine.Events.UnityAction onClick)
        {
            var b = UiKit.Button(menu, name, word, new Vector2(4f, 4f), new Vector2(MenuWidth - 8f, MenuRow), variant, onClick, UiKit.SizeCaption, 12f);
            var skin = b.GetComponent<UiSkin>();
            skin.Backing = UiKit.Surface3;
            skin.Text.alignment = TextAlignmentOptions.MidlineLeft;
            skin.Text.margin = new Vector4(56f, 0f, 8f, 0f);
            var g = UiKit.Shapes(b.transform, "Glyph", new Vector2(16f, 18f), new Vector2(28f, 28f));
            glyph(g);
            skin.Tinted.Add(g);
            skin.Refresh(true);
            return b;
        }

        void BuildLibrary()
        {
            var rt = NewPage(P.Library, "Add an object", "Back", () => Show(P.List), out _);
            kindSwitch = new UiSegments(rt, "Kind Switch", new Vector2(48f, 112f), new Vector2(904f, 72f), new[] { "Virtual", "Real" }, new[] { "Virtual", "Real" },
                i => { pickReal = i == 1; RefreshLibrary(); });
            var kinds = VirtualChoices;
            for (int i = 0; i < kinds.Count; i++)
            {
                var k = kinds[i];
                var b = UiParts.Row(rt, "Kind " + k.Key, new Vector2(48f + (i % 2) * 460f, TileTop + (i / 2) * (TileHeight + 12f)), new Vector2(444f, TileHeight),
                    () => AddVirtualNow(k.Key), out var title, out var meta, 88f, 26f, UiKit.SizeCaption);
                title.text = k.Name;
                meta.text = SizeWords(k.Size);
                DrawObjectPicture(UiKit.Shapes(b.transform, "Picture", new Vector2(16f, (TileHeight - 56f) / 2f), new Vector2(56f, 56f)));
                virtualTiles.Add(b);
            }
            int rows = (kinds.Count + 1) / 2;
            virtualNote = UiKit.OneLine(rt, "Virtual Note", CarriedNote, new Vector2(48f, TileTop + rows * (TileHeight + 12f) + 4f), new Vector2(904f, 30f), UiKit.SizeCaption, UiKit.Muted);
            for (int i = 0; i < RealRows; i++)
            {
                int row = i;
                var b = UiParts.Row(rt, "Real " + i, new Vector2(48f, TileTop + i * (RealRowHeight + 12f)), new Vector2(904f, RealRowHeight),
                    () => AddRealNow(row), out var title, out var meta, 88f, 26f, UiKit.SizeCaption);
                DrawObjectPicture(UiKit.Shapes(b.transform, "Picture", new Vector2(16f, (RealRowHeight - 56f) / 2f), new Vector2(56f, 56f)));
                realRows.Add(b);
                realTitles.Add(title);
                realMetas.Add(meta);
            }
            realNote = UiKit.OneLine(rt, "Real Note", RegisteredNote, new Vector2(48f, TileTop), new Vector2(904f, 30f), UiKit.SizeCaption, UiKit.Muted);
        }

        void AddVirtualNow(string kind)
        {
            if (Objects == null || !Objects.CanEdit) return;
            Objects.Add(ObjectLibrary.Create(kind, null, null, AllKnown(), null, false));
            Show(P.List);
        }

        void AddRealNow(int row)
        {
            if (Objects == null || !Objects.CanEdit || row >= realShown.Count) return;
            Objects.Add(realShown[row]);
            Show(P.List);
        }

        // The picker shows Virtual or Real
        public void ShowPicker(bool real)
        {
            pickReal = real;
            Show(P.Library);
        }

        public bool PickingReal => pickReal;

        void OpenMenu(int slot)
        {
            var c = cards[slot];
            if (string.IsNullOrEmpty(c.Id) || Objects == null || !Objects.CanEdit) return;
            CloseMenu();
            menuFor = c.Id;
            var o = StepList.FirstOrDefault(x => x.id == c.Id);
            bool weighs = o != null && !o.matched;
            weightRow.gameObject.SetActive(weighs);
            UiKit.Place((RectTransform)removeRow.transform, new Vector2(4f, weighs ? 4f + MenuRow + 4f : 4f), new Vector2(MenuWidth - 8f, MenuRow));
            float h = MenuHeightFor(weighs ? 2 : 1);
            var more = (RectTransform)c.More.transform;
            float right = 48f + more.anchoredPosition.x + MoreSize, below = -c.Root.anchoredPosition.y - more.anchoredPosition.y + MoreSize + 8f;
            if (below + h > H - 16f) below = -c.Root.anchoredPosition.y - more.anchoredPosition.y - 8f - h;
            UiKit.Place(menu, new Vector2(right - MenuWidth, below), new Vector2(MenuWidth, h));
            menuBlocker.gameObject.SetActive(true);
            menu.gameObject.SetActive(true);
            menuBlocker.SetAsLastSibling();
            menu.SetAsLastSibling();
        }

        void CloseMenu()
        {
            menuFor = null;
            if (menu != null) menu.gameObject.SetActive(false);
            if (menuBlocker != null) menuBlocker.gameObject.SetActive(false);
            CloseWeight();
        }

        public bool MenuOpen => menu != null && menu.gameObject.activeSelf;
        // For the tests
        public IEnumerable<string> MenuRowsShown => MenuOpen ? new[] { weightRow, removeRow }.Where(b => b.gameObject.activeSelf).Select(b => b.name) : Enumerable.Empty<string>();
        public TMP_InputField WeightField => kgField;
        public bool WeightOpen => kgField != null && kgField.gameObject.activeSelf;

        void WeightChosen()
        {
            string id = menuFor;
            CloseMenu();
            OpenWeight(id);
        }

        // The weight's field by the dots of the object's card, and the number keyboard for it
        void OpenWeight(string id)
        {
            var o = StepList.FirstOrDefault(x => x.id == id);
            var c = cards.FirstOrDefault(x => x.Id == id && x.Root.gameObject.activeInHierarchy);
            if (o == null || o.matched || c == null || Objects == null || !Objects.CanEdit) return;
            weightFor = id;
            float top = -c.Root.anchoredPosition.y + 12f;
            UiKit.Place((RectTransform)kgField.transform, new Vector2(48f + 904f - 16f - MoreSize - 16f - WeightFieldWidth, top), new Vector2(WeightFieldWidth, 64f));
            kgField.SetTextWithoutNotify(o.weight_kg >= 0f ? KgWords(o.weight_kg) : "");
            kgField.textComponent.color = UiKit.Text;
            kgField.gameObject.SetActive(true);
            kgField.transform.SetAsLastSibling();
            weightOpenedAt = Time.unscaledTime;
            var typing = SpatialTyping.Instance;
            if (typing != null && typing.Ready) typing.Open(kgField);
            else
            {
                kgField.Select();
                kgField.ActivateInputField();
            }
        }

        void WeightTyped(string text)
        {
            if (weightFor == null) return;
            bool ok = TryKg(text, out float kg);
            kgField.textComponent.color = ok || string.IsNullOrWhiteSpace(text) ? UiKit.Text : UiKit.Caution;
            if (ok && Objects != null && Objects.SetWeight(weightFor, kg)) RefreshList();
        }

        void CloseWeight()
        {
            if (kgField == null || (weightFor == null && !kgField.gameObject.activeSelf)) return;
            weightFor = null;
            kgField.gameObject.SetActive(false);
            var typing = SpatialTyping.Instance;
            if (typing != null && typing.Current == kgField) typing.Close();
        }

        void RemoveChosen()
        {
            string id = menuFor;
            CloseMenu();
            if (!string.IsNullOrEmpty(id)) Objects?.Remove(id);
            RefreshList();
        }

        void RefreshList()
        {
            var list = StepList;
            bool edit = Objects != null && Objects.CanEdit;
            var starts = CardPages(list);
            cardPage = Mathf.Clamp(cardPage, 0, starts.Count - 1);
            int first = starts[cardPage], end = cardPage + 1 < starts.Count ? starts[cardPage + 1] : list.Count;
            float y = CardsTop;
            for (int i = 0; i < CardSlots; i++)
            {
                var c = cards[i];
                int k = first + i;
                bool has = k < end;
                if (c.Root.gameObject.activeSelf != has) c.Root.gameObject.SetActive(has);
                if (!has)
                {
                    c.Id = null;
                    continue;
                }
                var o = list[k];
                c.Id = o.id;
                float h = CardHeight(o);
                Move(c.Root, new Vector2(48f, y), new Vector2(904f, h));
                y += h + CardGap;
                if (c.Name.text != o.name) c.Name.text = o.name;
                string line = KindLine(o);
                if (c.Line.text != line) c.Line.text = line;
                c.More.interactable = edit;
                bool letting = ShowsLettingGo(o);
                if (c.LettingGo.gameObject.activeSelf != letting) c.LettingGo.gameObject.SetActive(letting);
                if (letting) c.LettingGo.Show(o);
            }
            if (menuFor != null && (!edit || !list.Any(o => o.id == menuFor))) CloseMenu();
            if (weightFor != null && (!edit || !list.Any(o => o.id == weightFor)
                || (Time.unscaledTime - weightOpenedAt > 0.5f && !SpatialTyping.Busy && !kgField.isFocused))) CloseWeight();
            bool paged = starts.Count > 1;
            previousCards.gameObject.SetActive(paged);
            nextCards.gameObject.SetActive(paged);
            previousCards.interactable = cardPage > 0;
            nextCards.interactable = cardPage < starts.Count - 1;
            pageText.text = paged ? $"{cardPage + 1} of {starts.Count}" : "";
            addButton.interactable = edit;
            string status = !edit ? "Stop recording to change the objects."
                : list.Count == 0 ? "No objects in this step. Add one to put it in front of the person." : "";
            listStatus.text = status;
            listStatus.gameObject.SetActive(status.Length > 0);
            if (!edit && list.Count > 0) Move(listStatus.rectTransform, new Vector2(48f, Mathf.Min(y, PagerTop - 96f)), new Vector2(904f, 96f));
            else Move(listStatus.rectTransform, new Vector2(48f, CardsTop), new Vector2(904f, 96f));
        }

        void RefreshLibrary()
        {
            kindSwitch.Select(pickReal ? 1 : 0);
            bool edit = Objects != null && Objects.CanEdit;
            foreach (var b in virtualTiles)
            {
                if (b.gameObject.activeSelf == pickReal) b.gameObject.SetActive(!pickReal);
                b.interactable = edit;
            }
            virtualNote.gameObject.SetActive(!pickReal);
            if (pickReal) realShown = RealChoices(RealObjectRegistry.Registered(), StepList);
            for (int i = 0; i < RealRows; i++)
            {
                bool has = pickReal && i < realShown.Count;
                if (realRows[i].gameObject.activeSelf != has) realRows[i].gameObject.SetActive(has);
                if (!has) continue;
                var o = realShown[i];
                realTitles[i].text = o.name;
                var (words, tone) = InViewWords(RealObjectRegistry.StateOf(o));
                realMetas[i].text = words;
                realMetas[i].color = UiKit.ToneText(tone);
                realRows[i].interactable = edit;
            }
            realNote.gameObject.SetActive(pickReal);
            if (pickReal)
                Move(realNote.rectTransform, new Vector2(48f, TileTop + Mathf.Min(realShown.Count, RealRows) * (RealRowHeight + 12f) + 4f), new Vector2(904f, 30f));
        }

        static void Move(RectTransform rt, Vector2 topLeft, Vector2 size)
        {
            if (rt.anchoredPosition != new Vector2(topLeft.x, -topLeft.y) || rt.sizeDelta != size) UiKit.Place(rt, topLeft, size);
        }

        // An object's picture
        public static void DrawObjectPicture(UiShapes g)
        {
            g.Design = new Vector2(56f, 56f);
            g.Clear();
            Vector2 top = new Vector2(28f, 8f), ul = new Vector2(8f, 18f), ur = new Vector2(48f, 18f), mid = new Vector2(28f, 28f),
                ll = new Vector2(8f, 40f), lr = new Vector2(48f, 40f), bottom = new Vector2(28f, 50f);
            g.Triangle(top, ur, mid, LettingGoCard.CardboardTop);
            g.Triangle(top, mid, ul, LettingGoCard.CardboardTop);
            g.Triangle(ul, mid, bottom, LettingGoCard.Cardboard);
            g.Triangle(ul, bottom, ll, LettingGoCard.Cardboard);
            g.Triangle(mid, ur, lr, LettingGoCard.CardboardSide);
            g.Triangle(mid, lr, bottom, LettingGoCard.CardboardSide);
            g.Line(new Vector2(18f, 13f), new Vector2(38f, 23f), 4f, UiKit.Hex("#E3C792"), false);
            g.Commit();
        }

        // For the tests
        public IEnumerable<string> CardsShown => cards.Where(c => c.Root.gameObject.activeInHierarchy && c.Id != null).Select(c => c.Id);
        public LettingGoCard LettingGoOf(string id)
        {
            var c = cards.FirstOrDefault(x => x.Id == id && x.Root.gameObject.activeInHierarchy);
            return c != null && c.LettingGo.gameObject.activeSelf ? c.LettingGo : null;
        }

        public IEnumerable<string> RealRowsShown => realShown.Take(RealRows).Select(o => o.id);
    }
}
