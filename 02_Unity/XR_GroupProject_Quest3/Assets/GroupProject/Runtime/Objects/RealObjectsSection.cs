using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The main menu's Real objects section, in the window's body units
    public sealed class RealObjectsSection : MonoBehaviour
    {
        public const float Width = 952f, Height = 666f;
        // The header's line for this section's list
        public const string Line = "Register real objects here. Teach offers only these.";

        // Number of camera tiles in view
        public const int TilesInView = 4;
        public const float TileGap = 12f, TileW = (Width - (TilesInView - 1) * TileGap) / TilesInView, TileH = 230f,
            TilePicW = TileW - 20f, TilePicH = 157f, TilePicTop = 44f;
        public const string HeadsetName = "Headset";
        const float ColW = 468f, ColGap = 16f, RightX = ColW + ColGap, ListY = TileH + 16f;
        const float CardH = 124f, CardGap = 12f, TeachH = 94f, PagerH = 32f;
        const int MaxCards = 3;
        const float EditorTilesY = 42f, StageY = 288f, StageH = Height - StageY, In = 20f, InW = ColW - 2f * In;
        // The menu's header row above the section's own rect
        const float HeaderY = -52f, HeaderH = 38f;
        const float AskSeconds = 5f;

        sealed class Card
        {
            public RectTransform Root, Tile;
            public UiShapes Drawing;
            public string DrawnKind;
            public TMP_Text Name, Size, Markers;
            public MainMenu.MiniChip Chip;
            public Button Edit, Remove;
            public float TextX, TextW;
            public Image Outer;
            public TMP_Text AskTitle, AskLine, AskLessons;
            public Button AskRemove, AskKeep;
            public RectTransform AskParts;
        }

        sealed class Tile
        {
            public RectTransform Root;
            public RawImage Picture;
            public TMP_Text Name, Footer, Note;
            public MainMenu.MiniChip Chip;
            public Texture2D Tex;
            public int Camera = -1;
            public bool Busy;
            // The codes outlined in the picture shown
            public readonly List<int> Read = new List<int>();
            public bool HasRead;
            // The headset's own camera
            public bool Headset;
            public UiShapes Dot;
            public int Count = -1;
        }

        readonly List<Card> cards = new List<Card>();
        readonly List<Tile> tiles = new List<Tile>();
        TileList tileStrip;
        public TileList TileStrip => tileStrip;
        RectTransform listView, editorView, tilesRow, unregCard, teachCard, pager, cardsCol, rightCol;
        TMP_Text unregTitle, unregLine, teachLine, pageText, listLine;
        MainMenu.MiniChip unregChip;
        Button registerIt, prevPage, nextPage;
        UiShapes unregTile;
        List<int> lastDoneCodes = new List<int>();

        List<ObjectSpec> registered = new List<ObjectSpec>();
        List<int> unregistered = new List<int>();
        List<int> freeInView = new List<int>();
        ObjectSpec printedHere;
        ObjectSpec editing;
        int first;
        string removeArmed, askLessons = "", undoId, replaceRemoved, replaceRemovedName = "";
        float nextRead, messageUntil;
        RectTransform removedCard;
        TMP_Text removedTitle;
        MainMenu.MiniChip removedChip;
        readonly List<RemovedRow> removedRows = new List<RemovedRow>();
        Button showAllRemoved, undoLink, asNewLink;
        List<ObjectSpec> removedList = new List<ObjectSpec>();
        bool removedExpanded;
        ObjectSpec removedInView;

        public string RemoveAsking => removeArmed;
        public IReadOnlyList<ObjectSpec> RemovedObjects => removedList;
        public ObjectSpec RemovedInView => removedInView;
        string message = "";
        UiTone messageTone = UiTone.Resting;
        int messageStage = 1;
        bool refitted, built;

        public RealObjectRegistration Registration { get; private set; }
        // For the menu's status chip
        public string StatusLine { get; private set; } = "";
        public UiTone Tone { get; private set; } = UiTone.Resting;
        public IReadOnlyList<ObjectSpec> Registered => registered;
        public int Count => registered.Count;
        // Codes in view that no registered object carries
        public IReadOnlyList<int> Unregistered => unregistered;
        // The object the editor is about
        public ObjectSpec Editing => editing;
        public string Problem { get; private set; } = "";
        public string PanelLine => EditorOpen ? (MarkersMode && stage == 3 ? FitLine : status != null ? status.text : "") : listLine != null ? listLine.text : "";
        public bool Busy => Registration != null && Registration.Fitting;

        public bool EditorOpen { get; private set; }
        public string HeaderTitle => !EditorOpen ? "" : editing == null ? "Register an object"
            : EditingRegistered || fitThisVisit ? "Edit " + editing.name : "Register " + editing.name;
        public string HeaderLine => !EditorOpen ? Line : editing != null && (EditingRegistered || fitThisVisit)
            ? "Change its size or name, or fit its markers again." : "Its size, its pages, then show it to the cameras.";

        public int FeedsShown => tiles.Count(t => t != null && t.Root.gameObject.activeSelf && t.Picture.enabled);
        public bool PictureShown => FeedsShown > 0;
        public string TileChip(int i) => i < tiles.Count && tiles[i].Count >= 0 ? tiles[i].Count.ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
        public string TileFooter(int i) => i < tiles.Count ? tiles[i].Footer.text : "";
        public string TileName(int i) => i < tiles.Count ? tiles[i].Name.text : "";
        public int TilesShown => tiles.Count(t => t.Root.gameObject.activeSelf);

        public static RealObjectsSection Create(RectTransform parent)
        {
            var root = UiKit.Rect(parent, "Real Objects Section", Vector2.zero, new Vector2(Width, Height));
            var s = root.gameObject.AddComponent<RealObjectsSection>();
            s.Build(root);
            s.ReadClosed();
            return s;
        }

        static TMP_Text Text(Transform p, string name, string text, float x, float y, float w, float h, float size, Color c, bool bold = false) =>
            UiKit.OneLine(p, name, text, new Vector2(x, y), new Vector2(w, h), size, c, bold);

        static TMP_Text Para(Transform p, string name, string text, float x, float y, float w, float h, float size, Color c)
        {
            var t = UiKit.Paragraph(p, name, text, new Vector2(x, y), new Vector2(w, h), size, c);
            t.lineSpacing = 0f;
            return t;
        }

        // A button of the window
        static Button Btn(Transform p, string name, string label, float x, float y, float h, UiVariant v, UnityAction a, float font = 13f, float min = 0f)
        {
            var b = UiKit.Button(p, name, label, new Vector2(x, y), new Vector2(Mathf.Max(80f, min), h), v, a, font, 10f);
            var skin = b.GetComponent<UiSkin>();
            if (skin != null && skin.Text != null) skin.Text.margin = new Vector4(18f, 0f, 18f, 0f);
            Fit(b, min);
            return b;
        }

        static float W(Button b) => ((RectTransform)b.transform).sizeDelta.x;

        // The card's two buttons, 104 wide
        const float ButtonW = 104f;
        const string RemoveWords = "It leaves Teach and the cameras stop tracking it. Its stickers stay reserved for it, and Restore brings it back with its fit, without printing.";

        // The Remove look
        static Button DangerBtn(Transform p, string name, string label, float h, float font, UnityAction a, float min = 0f)
        {
            var b = UiKit.Button(p, name, label, Vector2.zero, new Vector2(Mathf.Max(80f, min), h), UiVariant.QuietDanger, a, font, 10f);
            var skin = b.GetComponent<UiSkin>();
            var t = skin != null ? skin.Text : b.GetComponentInChildren<TMP_Text>(true);
            if (t != null)
            {
                t.margin = new Vector4(18f + 15f + 6f, 0f, 18f, 0f);
                t.fontStyle = FontStyles.Bold;
            }
            Fit(b, min);
            AddGlyph(b, "trash", UiKit.High, h);
            return b;
        }

        // A line glyph at the left of a button whose words leave room for it
        static void AddGlyph(Button b, string glyph, Color c, float h)
        {
            var g = UiKit.Shapes(b.transform, "Glyph", new Vector2(18f, (h - 15f) / 2f), new Vector2(15f, 15f));
            g.raycastTarget = false;
            DrawGlyph(g, glyph, c);
        }

        // The section's own glyphs, drawn on a 24-unit outline scaled to the box, stroke 2.1
        static void DrawGlyph(UiShapes g, string glyph, Color c)
        {
            g.Clear();
            g.Feather = 0.5f;
            var box = g.rectTransform.sizeDelta;
            float s = Mathf.Min(box.x, box.y) / 24f, w = Mathf.Max(0.8f, 2.1f * s);
            Vector2 P(float x, float y) => new Vector2(x * s, y * s);
            if (glyph == "trash")
            {
                g.Line(P(4f, 7f), P(20f, 7f), w, c);
                g.Polyline(new[] { P(9f, 7f), P(9f, 4.5f), P(15f, 4.5f), P(15f, 7f) }, w, c);
                g.Polyline(new[] { P(6f, 7f), P(7f, 20f), P(17f, 20f), P(18f, 7f) }, w, c);
                g.Line(P(10f, 11f), P(10f, 16f), w, c);
                g.Line(P(14f, 11f), P(14f, 16f), w, c);
            }
            else if (glyph == "restore")
            {
                var pts = new List<Vector2>();
                for (int a = 60; a <= 330; a += 10)
                {
                    float r = a * Mathf.Deg2Rad;
                    pts.Add(P(12f + 7.5f * Mathf.Cos(r), 12f - 7.5f * Mathf.Sin(r)));
                }
                g.Polyline(pts, w, c);
                float a0 = 60f * Mathf.Deg2Rad;
                var tip = P(12f + 7.5f * Mathf.Cos(a0), 12f - 7.5f * Mathf.Sin(a0));
                var along = new Vector2(Mathf.Sin(a0), Mathf.Cos(a0));
                var outward = new Vector2(Mathf.Cos(a0), -Mathf.Sin(a0));
                g.Triangle(tip - along * (3.5f * s), tip + outward * (3.2f * s), tip - outward * (3.2f * s), c);
            }
            g.Commit();
        }

        // The board's quiet button
        static readonly Color DisabledWords = UiKit.Hex("#5D6B7A");

        static ColorBlock Tints(Color normal) => new ColorBlock
        {
            normalColor = normal, highlightedColor = UiKit.Text, pressedColor = UiKit.Text, selectedColor = normal,
            disabledColor = DisabledWords, colorMultiplier = 1f, fadeDuration = 0.08f,
        };

        // An accent link's words
        static ColorBlock AccentTints => new ColorBlock
        {
            normalColor = UiKit.Accent, highlightedColor = UiKit.AccentHover, pressedColor = UiKit.AccentPressed, selectedColor = UiKit.Accent,
            disabledColor = DisabledWords, colorMultiplier = 1f, fadeDuration = 0.08f,
        };

        // A row of the Removed card
        sealed class RemovedRow
        {
            public RectTransform Root;
            public Image Divider;
            public UiShapes Drawing;
            public string DrawnKind, Id;
            public TMP_Text Name, When, Codes;
            public Button Restore;
        }

        const int MaxRemovedRows = 6;
        const float RemovedTop = 64f, RemovedRowH = 66f;

        RemovedRow BuildRemovedRow(Transform p, int i)
        {
            var r = new RemovedRow();
            float w = ColW - 32f;
            r.Root = UiKit.Rect(p, "Removed " + i, new Vector2(16f, RemovedTop), new Vector2(w, RemovedRowH));
            r.Divider = UiKit.Block(r.Root, "Divider", Vector2.zero, new Vector2(w, 1f), UiKit.Line, 0f);
            var tile = UiKit.Block(r.Root, "Tile", new Vector2(0f, 11f), new Vector2(44f, 44f), UiKit.Inset, 9f);
            r.Drawing = UiKit.Shapes(tile.transform, "Drawing", new Vector2(4f, 4f), new Vector2(76f, 76f));
            r.Drawing.rectTransform.localScale = Vector3.one * (36f / 76f);
            r.Drawing.gameObject.AddComponent<CanvasGroup>().alpha = 0.55f;
            int row = i;
            r.Restore = Btn(r.Root, "Restore " + i, "Restore", 0f, 0f, 34f, UiVariant.MenuSecondary, () => RestoreRow(row));
            var skin = r.Restore.GetComponent<UiSkin>();
            if (skin != null && skin.Text != null) skin.Text.margin = new Vector4(18f + 15f + 6f, 0f, 18f, 0f);
            Fit(r.Restore);
            AddGlyph(r.Restore, "restore", UiKit.Text, 34f);
            PlaceRight(r.Restore, w, (RemovedRowH - 34f) / 2f);
            float tx = 56f, tw = w - tx - W(r.Restore) - 12f;
            r.Name = Text(r.Root, "Name", "", tx, 8f, tw, 20f, 14f, UiKit.Text, true);
            r.When = Text(r.Root, "When", "", tx, 29f, tw, 16f, 12f, UiKit.Muted);
            r.Codes = Text(r.Root, "Codes", "", tx, 45f, tw, 16f, 12f, UiKit.Muted);
            r.Root.gameObject.SetActive(false);
            return r;
        }

        void RestoreRow(int i)
        {
            if (i >= 0 && i < removedRows.Count && !string.IsNullOrEmpty(removedRows[i].Id)) RestoreObject(removedRows[i].Id);
        }

        // The Removed card's rows in the room it has
        float LayRemoved(float room)
        {
            removedChip.Set(removedList.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), UiTone.Resting);
            float titleW = Mathf.Ceil(MainMenu.TextWidth(removedTitle, "Removed")) + 2f;
            removedTitle.rectTransform.sizeDelta = new Vector2(titleW, 22f);
            removedChip.MoveTo(16f + titleW + 8f);
            int fits = Mathf.Max(1, Mathf.FloorToInt((room - RemovedTop - 10f - 28f) / RemovedRowH));
            int want = removedExpanded ? removedList.Count : Mathf.Min(3, removedList.Count);
            int n = Mathf.Min(Mathf.Min(want, fits), MaxRemovedRows);
            for (int i = 0; i < removedRows.Count; i++)
            {
                var r = removedRows[i];
                bool show = i < n;
                if (r.Root.gameObject.activeSelf != show) r.Root.gameObject.SetActive(show);
                if (!show)
                {
                    r.Id = null;
                    continue;
                }
                var o = removedList[i];
                r.Root.anchoredPosition = new Vector2(16f, -(RemovedTop + i * RemovedRowH));
                r.Divider.gameObject.SetActive(i > 0);
                if (r.DrawnKind != o.kind)
                {
                    DrawObject(r.Drawing, o.kind);
                    r.DrawnKind = o.kind;
                }
                r.Name.text = o.name;
                r.When.text = "Removed " + RealObjectRegistry.When(o.removed);
                r.Codes.text = RealObjectRegistry.CodesLine(o);
                r.Id = o.id;
            }
            bool more = n < removedList.Count && !removedExpanded;
            showAllRemoved.gameObject.SetActive(more);
            if (more) SetLabelFitted(showAllRemoved, $"Show all {removedList.Count}", 4f + WidthFor(showAllRemoved, $"Show all {removedList.Count}"), RemovedTop + n * RemovedRowH + 2f);
            float h = RemovedTop + n * RemovedRowH + (more ? 28f : 0f) + 10f;
            removedCard.sizeDelta = new Vector2(ColW, h);
            return h;
        }

        void RegisterAsNew()
        {
            var old = removedInView;
            if (old == null) return;
            NewObject();
            replaceRemoved = old.id;
            replaceRemovedName = old.name;
        }

        static Button TextBtn(Transform p, string name, string label, float x, float y, float h, UnityAction a, float font = 13f)
        {
            var rt = UiKit.Rect(p, name, new Vector2(x, y), new Vector2(80f, h));
            var hit = rt.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var t = UiKit.Label(rt, "Label", label, Vector2.zero, new Vector2(80f, h), font, TextAlignmentOptions.Center);
            UiKit.Fill(t.rectTransform);
            t.fontStyle = FontStyles.Bold;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.margin = new Vector4(12f, 0f, 12f, 0f);
            t.color = Color.white;
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = t;
            b.transition = Selectable.Transition.ColorTint;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.colors = Tints(UiKit.Muted);
            if (a != null) b.onClick.AddListener(a);
            Fit(b);
            return b;
        }

        // A button's width for a label
        static float WidthFor(Button b, string label, float min = 0f)
        {
            var skin = b.GetComponent<UiSkin>();
            var t = skin != null ? skin.Text : b.GetComponentInChildren<TMP_Text>(true);
            if (t == null) return Mathf.Max(min, W(b));
            var m = t.margin;
            t.margin = new Vector4(0f, m.y, 0f, m.w);
            float words = MainMenu.TextWidth(t, label);
            t.margin = m;
            return Mathf.Max(min, Mathf.Ceil(words) + m.x + m.z + 4f);
        }

        static float Fit(Button b, float min = 0f)
        {
            var rt = (RectTransform)b.transform;
            var t = b.GetComponentInChildren<TMP_Text>(true);
            float w = WidthFor(b, t != null ? t.text : "", min);
            rt.sizeDelta = new Vector2(w, rt.sizeDelta.y);
            return w;
        }

        static void PlaceRight(Button b, float right, float y)
        {
            var rt = (RectTransform)b.transform;
            rt.anchoredPosition = new Vector2(right - rt.sizeDelta.x, -y);
        }

        static void PlaceAt(Button b, float x, float y)
        {
            ((RectTransform)b.transform).anchoredPosition = new Vector2(x, -y);
        }

        static void SetLabelFitted(Button b, string label, float right, float y, float min = 0f)
        {
            UiKit.SetLabel(b, label);
            Fit(b, min);
            PlaceRight(b, right, y);
        }

        static void Move(Component c, float x, float y) => ((RectTransform)c.transform).anchoredPosition = new Vector2(x, -y);

        // A field of the window
        TMP_InputField Field(Transform p, string name, string hint, float x, float y, float w, string unit, bool number)
        {
            var f = UiKit.Input(p, name, hint, new Vector2(x, y), new Vector2(w, 40f), 15f, false);
            var rt = (RectTransform)f.transform;
            var area = rt.Find("Text Area") as RectTransform;
            if (area != null)
            {
                area.offsetMin = new Vector2(12f, 6f);
                area.offsetMax = new Vector2(unit != null ? -34f : -12f, -6f);
            }
            if (unit != null)
            {
                var u = Text(rt, "Unit", unit, w - 30f, 0f, 22f, 40f, 13f, UiKit.Muted);
                u.alignment = UiKit.OnLineBox(TextAlignmentOptions.MidlineRight);
            }
            if (number) f.contentType = TMP_InputField.ContentType.DecimalNumber;
            f.characterLimit = number ? 6 : 40;
            f.onValueChanged.AddListener(_ => nextRead = 0f);
            return f;
        }

        void Build(RectTransform root)
        {
            measure = UiKit.Label(root, "Measure", "", Vector2.zero, new Vector2(4f, 4f), 12f);
            measure.color = Color.clear;
            measure.overflowMode = TextOverflowModes.Overflow;

            BuildTiles(root);

            listView = UiKit.Rect(root, "Objects", Vector2.zero, new Vector2(Width, Height));
            var left = cardsCol = UiKit.Rect(listView, "Cards", new Vector2(0f, ListY), new Vector2(ColW, Height - ListY));
            for (int i = 0; i < MaxCards; i++) cards.Add(BuildCard(left, i));

            pager = UiKit.Rect(left, "Pager", Vector2.zero, new Vector2(ColW, PagerH));
            prevPage = TextBtn(pager, "Previous", "Previous", 0f, 0f, PagerH, PreviousPage);
            nextPage = TextBtn(pager, "Next Page", "Next", 0f, 0f, PagerH, NextPage);
            PlaceRight(nextPage, ColW, 0f);
            pageText = Text(pager, "Page", "", W(prevPage) + 8f, 0f, ColW - W(prevPage) - W(nextPage) - 16f, PagerH, 12f, UiKit.Muted);
            pageText.alignment = UiKit.OnLineBox(TextAlignmentOptions.Center);

            var right = rightCol = UiKit.Rect(listView, "Right", new Vector2(RightX, ListY), new Vector2(ColW, Height - ListY));
            unregCard = UiKit.Card(right, "Unregistered", Vector2.zero, new Vector2(ColW, 104f), UiKit.Surface, 16f, UiKit.CautionBorder, 1f).rectTransform;
            unregTile = UiKit.Shapes(unregCard, "Tile", new Vector2(16f, 16f), new Vector2(92f, 72f));
            unregTile.Feather = 0.5f;
            DrawDashed(unregTile, new Rect(0.75f, 0.75f, 90.5f, 70.5f), 14f, UiKit.LineStrong, 1f, 5f, 3f);
            DrawCube(unregTile, new Vector2(31f, 21f), 30f, UiKit.Caution);
            unregTile.Commit();
            registerIt = Btn(unregCard, "Register It", "Register it", 0f, 0f, 36f, UiVariant.Primary, RegisterIt);
            unregTitle = Text(unregCard, "Title", "Not registered", 126f, 18f, 140f, 24f, 16f, UiKit.Text, true);
            unregChip = new MainMenu.MiniChip(unregCard, "Codes", 126f, 18f, false);
            unregLine = Para(unregCard, "Line", "An object with markers is in view. Register it to use it in Teach.", 126f, 48f, 200f, 40f, 13f, UiKit.Muted);

            teachCard = UiKit.Card(right, "In Teach", Vector2.zero, new Vector2(ColW, TeachH), UiKit.Surface, 16f).rectTransform;
            Text(teachCard, "Title", "In Teach", 16f, 14f, ColW - 32f, 22f, 15f, UiKit.Text, true);
            teachLine = Para(teachCard, "Line", "", 16f, 40f, ColW - 32f, TeachH - 52f, 13f, MainMenu.Text2);
            removedCard = UiKit.Card(right, "Removed", Vector2.zero, new Vector2(ColW, 200f), UiKit.Surface, 16f).rectTransform;
            removedTitle = Text(removedCard, "Title", "Removed", 16f, 14f, 90f, 22f, 16f, UiKit.Text, true);
            removedChip = new MainMenu.MiniChip(removedCard, "Count", 16f, 15f, false);
            Para(removedCard, "Line", "Kept with their stickers and fit. Restore brings one back as it was.", 16f, 40f, ColW - 32f, 18f, 12f, UiKit.Muted);
            for (int i = 0; i < MaxRemovedRows; i++) removedRows.Add(BuildRemovedRow(removedCard, i));
            showAllRemoved = TextBtn(removedCard, "Show All", "Show all", 4f, 0f, 24f, () => { removedExpanded = true; nextRead = 0f; }, 12f);
            showAllRemoved.colors = AccentTints;
            listLine = Para(right, "Said", "", 4f, 0f, ColW - 8f, 36f, 13f, UiKit.Safe);
            undoLink = TextBtn(right, "Undo", "Undo", 0f, 0f, 24f, Undo, 13f);
            undoLink.colors = AccentTints;
            asNewLink = TextBtn(unregCard, "Register It As New", "Register it as new", 0f, 0f, 22f, RegisterAsNew, 12f);
            asNewLink.colors = AccentTints;

            BuildEditor(root);
            built = true;
            CloseEditor();
        }

        // The strip of tiles
        void BuildTiles(RectTransform root)
        {
            tileStrip = TileList.Build(root, "Cameras", Vector2.zero, new Vector2(Width, TileH), TileList.Geometry.Strip(new Vector2(TileW, TileH), TileGap, Width));
            tileStrip.EndButtons(TilePicTop + TilePicH / 2f);
            tilesRow = tileStrip.Root;
        }

        Tile TileAt(int i)
        {
            while (tiles.Count <= i) tiles.Add(BuildTile(tiles.Count));
            return tiles[i];
        }

        Tile BuildTile(int i)
        {
            {
                var t = new Tile();
                t.Root = UiKit.Card(tileStrip.Items, "Feed " + i, Vector2.zero, new Vector2(TileW, TileH), UiKit.Surface, 12f, UiKit.Surface, 1.5f).rectTransform;
                var glyph = UiKit.Shapes(t.Root, "Glyph", new Vector2(12f, 10f), new Vector2(18f, 18f));
                MenuIcons.Draw(glyph, "cameras", MainMenu.Text2);
                t.Name = Text(t.Root, "Name", "", 36f, 7f, TileW - 36f - 24f, 34f, 13f, UiKit.Text, true);
                t.Name.textWrappingMode = TextWrappingModes.Normal;
                t.Name.overflowMode = TextOverflowModes.Ellipsis;
                t.Name.lineSpacing = -10f;
                t.Name.verticalAlignment = VerticalAlignmentOptions.Top;
                t.Name.margin = Vector4.zero;
                t.Chip = new MainMenu.MiniChip(t.Root, "Markers", TileW - 10f, 8f, true, 11f);
                t.Dot = UiKit.Shapes(t.Root, "Dot", new Vector2(TileW - 10f - 8f, 12f), new Vector2(8f, 8f));
                t.Dot.Feather = 0.5f;
                var frame = UiKit.Block(t.Root, "Picture Frame", new Vector2(10f, TilePicTop), new Vector2(TilePicW, TilePicH), UiKit.Inset, 8f).rectTransform;
                frame.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                t.Picture = UiKit.Rect(frame, "Picture", Vector2.zero, new Vector2(TilePicW, TilePicH)).gameObject.AddComponent<RawImage>();
                t.Picture.raycastTarget = false;
                t.Picture.enabled = false;
                t.Note = Text(frame, "Note", "No picture", 0f, 0f, TilePicW, TilePicH, 13f, UiKit.Muted);
                t.Note.alignment = UiKit.OnLineBox(TextAlignmentOptions.Center);
                t.Footer = Text(t.Root, "Footer", "", 12f, TilePicTop + TilePicH + 6f, TileW - 24f, 20f, 12f, UiKit.Muted);
                NameTip.On(t.Root, t.Name, (RectTransform)tileStrip.Root.parent);
                return t;
            }
        }

        // The tiles in the strip's order
        List<(MarkerCameraState cam, bool headset)> TileOrder()
        {
            if (readsShown) return tiles.Select(_ => ((MarkerCameraState)null, false)).ToList();
            var rooms = TileCameras();
            var list = new List<(MarkerCameraState, bool)>();
            foreach (var c in rooms) list.Add((c, false));
            if (list.Count == 0) list.Add((null, false));
            list.Insert(1, (HeadsetCamera(), true));
            return list;
        }

        // Every tile in its place in the strip, the headset's outlined
        List<(MarkerCameraState cam, bool headset)> LayTiles()
        {
            var order = TileOrder();
            tileStrip.SetCount(order.Count);
            for (int i = 0; i < order.Count; i++)
            {
                var t = TileAt(i);
                if (!t.Root.gameObject.activeSelf) t.Root.gameObject.SetActive(true);
                var at = tileStrip.At(i);
                t.Root.anchoredPosition = new Vector2(at.x, -at.y);
                bool headset = order[i].headset;
                if (t.Headset != headset)
                {
                    t.Headset = headset;
                    t.Camera = -1;
                }
                var edge = headset ? UiKit.Accent : UiKit.Surface;
                var outer = t.Root.GetComponent<Image>();
                if (outer.color != edge) outer.color = edge;
            }
            for (int i = order.Count; i < tiles.Count; i++) if (tiles[i].Root.gameObject.activeSelf) tiles[i].Root.gameObject.SetActive(false);
            return order;
        }

        Card BuildCard(Transform parent, int i)
        {
            var c = new Card();
            c.Outer = UiKit.Card(parent, "Object " + i, Vector2.zero, new Vector2(ColW, CardH), UiKit.Surface, 16f, UiKit.Surface, 1.5f);
            c.Root = c.Outer.rectTransform;
            var tile = UiKit.Block(c.Root, "Tile", new Vector2(16f, 16f), new Vector2(92f, 92f), UiKit.Inset, 14f);
            c.Tile = tile.rectTransform;
            c.Drawing = UiKit.Shapes(tile.transform, "Drawing", new Vector2(8f, 8f), new Vector2(76f, 76f));
            int row = i;
            c.Edit = Btn(c.Root, "Edit " + i, "Edit", 0f, 0f, 34f, UiVariant.MenuSecondary, () => EditRow(row), 13f, ButtonW);
            c.Remove = DangerBtn(c.Root, "Remove " + i, "Remove", 34f, 13f, () => RemoveRow(row), ButtonW);
            float buttons = Mathf.Max(W(c.Edit), W(c.Remove));
            PlaceRight(c.Edit, ColW - 16f, 28f);
            PlaceRight(c.Remove, ColW - 16f, 70f);
            c.AskParts = UiKit.Rect(c.Root, "Ask", Vector2.zero, new Vector2(ColW, CardH));
            c.AskTitle = Text(c.AskParts, "Question", "", 126f, 20f, ColW - 16f - 126f, 24f, 18f, UiKit.Text, true);
            c.AskLine = Para(c.AskParts, "What Happens", RemoveWords, 126f, 50f, ColW - 16f - 126f, 54f, 13f, MainMenu.Text2);
            c.AskLine.lineSpacing = 0f;
            c.AskLessons = Para(c.AskParts, "Lessons", "", 126f, 104f, ColW - 16f - 126f, 18f, 13f, UiKit.Caution);
            c.AskRemove = DangerBtn(c.AskParts, "Ask Remove " + i, "Remove", 40f, 14f, () => ConfirmRemove(row));
            c.AskKeep = Btn(c.AskParts, "Keep It " + i, "Keep it", 0f, 0f, 40f, UiVariant.MenuSecondary, KeepIt, 14f);
            c.AskParts.gameObject.SetActive(false);
            c.TextX = 126f;
            c.TextW = ColW - 16f - buttons - 12f - c.TextX;
            c.Name = Para(c.Root, "Name", "", c.TextX, 24f, c.TextW, 26f, 18f, UiKit.Text);
            c.Name.fontStyle = FontStyles.Bold;
            c.Name.enableAutoSizing = true;
            c.Name.fontSizeMax = 18f;
            c.Name.fontSizeMin = 15f;
            c.Chip = new MainMenu.MiniChip(c.Root, "Chip", c.TextX, 25f, false);
            c.Size = Text(c.Root, "Size", "", c.TextX, 55f, c.TextW, 20f, 14f, MainMenu.Text2);
            c.Markers = Para(c.Root, "Markers", "", c.TextX, 79f, c.TextW, 32f, 12f, UiKit.Muted);
            return c;
        }

        // A dashed rounded rectangle
        static void DrawDashed(UiShapes g, Rect r, float radius, Color c, float width, float dash = 4f, float gapLen = 3f)
        {
            void Dashes(Vector2 a, Vector2 b)
            {
                float len = Vector2.Distance(a, b);
                for (float t = 0f; t < len; t += dash + gapLen)
                    g.Line(Vector2.Lerp(a, b, t / len), Vector2.Lerp(a, b, Mathf.Min(len, t + dash) / len), width, c, false);
            }
            float l = r.xMin, t0 = r.yMin, rt = r.xMax, b0 = r.yMax;
            Dashes(new Vector2(l + radius, t0), new Vector2(rt - radius, t0));
            Dashes(new Vector2(l + radius, b0), new Vector2(rt - radius, b0));
            Dashes(new Vector2(l, t0 + radius), new Vector2(l, b0 - radius));
            Dashes(new Vector2(rt, t0 + radius), new Vector2(rt, b0 - radius));
            if (radius <= 0f) return;
            g.Arc(new Vector2(l + radius, t0 + radius), radius, 180f, 270f, width, c);
            g.Arc(new Vector2(rt - radius, t0 + radius), radius, 270f, 360f, width, c);
            g.Arc(new Vector2(rt - radius, b0 - radius), radius, 0f, 90f, width, c);
            g.Arc(new Vector2(l + radius, b0 - radius), radius, 90f, 180f, width, c);
        }

        static void DrawBox(UiShapes g, Rect r, Color c, float width)
        {
            g.Line(new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), width, c);
            g.Line(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), width, c);
            g.Line(new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), width, c);
            g.Line(new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMin), width, c);
        }

        static void FillBox(UiShapes g, Rect r, Color c)
        {
            g.Triangle(new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), c);
            g.Triangle(new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), c);
        }

        // The board's line cube at a size
        static void DrawCube(UiShapes g, Vector2 at, float size, Color c)
        {
            float k = size / 24f;
            Vector2 P(float x, float y) => at + new Vector2(x, y) * k;
            float w = 1.8f * k;
            g.Polyline(new[] { P(12f, 3.5f), P(20f, 7.5f), P(20f, 16.5f), P(12f, 20.5f), P(4f, 16.5f), P(4f, 7.5f), P(12f, 3.5f) }, w, c);
            g.Polyline(new[] { P(4f, 7.5f), P(12f, 11.5f), P(20f, 7.5f) }, w, c);
            g.Line(P(12f, 11.5f), P(12f, 20.5f), w, c);
        }

        // The card's isometric drawing of the object with two of its markers
        static void DrawObject(UiShapes g, string kind)
        {
            g.Clear();
            string material = ObjectLibrary.Get(kind).Material;
            bool grey = material == "plastic" || material == "steel";
            Color top = UiKit.Hex(grey ? "#9AA6B2" : "#C9A28A"), left = UiKit.Hex(grey ? "#6F7B87" : "#A07D52"), right = UiKit.Hex(grey ? "#5C6772" : "#8A6A44");
            void Quad(Color c, float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy)
            {
                g.Triangle(new Vector2(ax, ay), new Vector2(bx, by), new Vector2(cx, cy), c);
                g.Triangle(new Vector2(ax, ay), new Vector2(cx, cy), new Vector2(dx, dy), c);
            }
            Quad(top, 38f, 8f, 68f, 22f, 38f, 36f, 8f, 22f);
            Quad(left, 8f, 22f, 38f, 36f, 38f, 68f, 8f, 54f);
            Quad(right, 38f, 36f, 68f, 22f, 68f, 54f, 38f, 68f);
            Quad(Color.white, 16f, 32f, 28f, 38f, 28f, 50f, 16f, 44f);
            Quad(UiKit.Backdrop, 19f, 36f, 25f, 39f, 25f, 46f, 19f, 43f);
            Quad(Color.white, 48f, 38f, 60f, 32f, 60f, 44f, 48f, 50f);
            Quad(UiKit.Backdrop, 51f, 40f, 57f, 37f, 57f, 43f, 51f, 46f);
            g.Commit();
        }

        void ReadClosed()
        {
            registered = Shown(RealObjectRegistry.Registered());
            StatusLine = RealObjectRegistry.Summary(registered, out var tone);
            Tone = tone;
        }

        // The registered objects to show
        List<ObjectSpec> Shown(List<ObjectSpec> all)
        {
            var r = Registration;
            return r != null && !r.Editing ? all.Where(o => o.id != r.Draft.id).ToList() : all;
        }

        void OnEnable()
        {
            nextRead = 0f;
            StartCoroutine(Pictures());
        }

        void OnDisable()
        {
            Registration?.Cancel();
            Registration = null;
            reviewing = false;
            removeArmed = null;
            removedExpanded = false;
            foreach (var t in tiles) if (t != null) t.Busy = false;
            ReadClosed();
        }

        void OnDestroy()
        {
            foreach (var t in tiles)
                if (t?.Tex != null) Destroy(t.Tex);
        }

        void Update()
        {
            RealObjectRegistry.Watch();
            if (Registration != null && Registration.Poll())
            {
                AfterFit();
                nextRead = 0f;
            }
            if (makingPages && pagesAnswer != null)
            {
                TakePages();
                nextRead = 0f;
            }
            if (asking && Time.unscaledTime > askUntil) Stay();
            if (EditorOpen) Keys();
            else if (removeArmed != null && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) KeepIt();
            if (Time.unscaledTime < nextRead) return;
            nextRead = Time.unscaledTime + 0.25f;
            Refresh();
        }

        // Esc is Cancel, Enter the stage's Primary
        void Keys()
        {
            var k = Keyboard.current;
            if (k == null) return;
            if (k.escapeKey.wasPressedThisFrame)
            {
                if (asking) Stay();
                else CancelPressed();
            }
            else if ((k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) && !asking) PressPrimary();
        }

        void Refresh()
        {
            if (!built) return;
            registered = Shown(RealObjectRegistry.Registered());
            StatusLine = RealObjectRegistry.Summary(registered, RealObjectRegistry.StateOf, out var tone);
            Tone = tone;
            var seen = ObjectService.Answering && TrainingObjects.ServiceFresh ? ObjectService.SeenRecently() : new List<SeenMarker>();
            unregistered = RealObjectRegistry.Unregistered(seen, registered);
            TakeInView();
            RefreshTiles();
            if (EditorOpen) RefreshEditor(seen);
            else RefreshList();
        }

        void TakeInView()
        {
            var all = ObjectStore.Load().objects;
            var planned = new HashSet<int>(all.Where(o => string.IsNullOrEmpty(o.retired) && o.planned != null && (editing == null || o.id != editing.id))
                .SelectMany(o => o.planned.Select(m => m.id)));
            freeInView = unregistered.Where(c => !planned.Contains(c)).ToList();
            printedHere = PrintedOwner(unregistered);
        }

        TMP_Text measure;
        readonly List<int> pageStarts = new List<int>();
        int shownCount;

        Vector2 Measure(string text, float size, bool bold, float width = 9999f)
        {
            measure.fontSize = size;
            measure.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            return measure.GetPreferredValues(text ?? "", width, 0f);
        }

        void PreviousPage()
        {
            if (pageStarts.Count > 0)
            {
                first = pageStarts[pageStarts.Count - 1];
                pageStarts.RemoveAt(pageStarts.Count - 1);
            }
            else first = 0;
            nextRead = 0f;
        }

        void NextPage()
        {
            pageStarts.Add(first);
            first += Mathf.Max(1, shownCount);
            nextRead = 0f;
        }

        static List<MarkerCameraState> TileCameras()
        {
            var cams = ObjectService.Answering ? ObjectService.Latest?.cameras : null;
            return cams == null ? new List<MarkerCameraState>()
                : cams.Where(c => c != null && !IsHeadset(c)).OrderBy(c => (c.source ?? "").StartsWith("kinect") ? 0 : 1).ThenBy(c => c.index).ToList();
        }

        static bool IsHeadset(MarkerCameraState c) => (c.source ?? "").StartsWith("quest", System.StringComparison.Ordinal);

        // The headset's own camera as the object service has it, else null
        static MarkerCameraState HeadsetCamera()
        {
            var cams = ObjectService.Answering ? ObjectService.Latest?.cameras : null;
            return cams?.FirstOrDefault(c => c != null && IsHeadset(c));
        }

        static MarkerCameraState CameraByIndex(int index)
        {
            var cams = ObjectService.Answering ? ObjectService.Latest?.cameras : null;
            return cams?.FirstOrDefault(c => c != null && c.index == index);
        }

        // "Kinect", "Galaxy Note9", "iPhone 13 Pro Max"
        public static string CameraName(string name) => (name ?? "").StartsWith("Kinect") ? "Kinect" : name == "Quest camera" ? HeadsetName
            : UiCopy.DeviceName(System.Text.RegularExpressions.Regex.Replace(name ?? "", "(?<![A-Za-z])i\\s+phone(?![A-Za-z])", "iphone", System.Text.RegularExpressions.RegexOptions.IgnoreCase));

        IEnumerator Pictures()
        {
            var wait = new WaitForSecondsRealtime(0.3f);
            while (true)
            {
                yield return wait;
                if (!built) continue;
                var order = LayTiles();
                var near = new HashSet<int>(tileStrip.InView(1));
                var codes = FeedCodes();
                for (int i = 0; i < order.Count; i++)
                {
                    var t = tiles[i];
                    if (order[i].headset)
                    {
                        var hc = HeadsetCamera();
                        t.Camera = hc?.index ?? -1;
                        t.Name.text = HeadsetName;
                        if (hc == null || !hc.placed)
                        {
                            ShowTile(i, null, HeadsetLinkStatus.HasLink ? "No picture yet" : "Look at the board");
                            continue;
                        }
                        if (!t.Busy && near.Contains(i)) StartCoroutine(FetchTile(i, hc.index, codes));
                        continue;
                    }
                    var cam = order[i].cam;
                    t.Camera = cam?.index ?? -1;
                    t.Name.text = cam == null ? "" : CameraName(cam.name);
                    if (cam == null)
                    {
                        ShowTile(i, null, !ObjectService.Answering ? (ObjectService.StartedRecently ? "Starting" : "No answer") : "No camera");
                        continue;
                    }
                    if (!t.Busy && near.Contains(i)) StartCoroutine(FetchTile(i, cam.index, cam.placed ? codes : new List<int>()));
                }
            }
        }

        // A tile's picture from the object service
        IEnumerator FetchTile(int i, int camera, List<int> codes)
        {
            var t = tiles[i];
            t.Busy = true;
            string url = $"{ObjectService.Settings.service}/picture/{camera}.jpg?w={(int)(TilePicW * 2f)}&h={(int)(TilePicH * 2f)}&only=1";
            url += "&codes=" + string.Join(",", codes);
            using (var req = UnityWebRequestTexture.GetTexture(url, true))
            {
                req.timeout = 2;
                yield return req.SendWebRequest();
                t.Busy = false;
                if (t.Camera != camera) yield break;
                bool ok = req.result == UnityWebRequest.Result.Success;
                ShowTile(i, ok ? DownloadHandlerTexture.GetContent(req) : null, "No picture");
                t.Read.Clear();
                t.HasRead = ok;
                if (ok) t.Read.AddRange(ParseCodes(req.GetResponseHeader("X-Markers")));
                RefreshTile(i, CameraByIndex(camera));
            }
        }

        static IEnumerable<int> ParseCodes(string text)
        {
            foreach (var part in (text ?? "").Split(','))
                if (int.TryParse(part.Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int c)) yield return c;
        }

        // For the tests' pictures and checks
        public void ShowReads(int i, string camera, params int[] codes)
        {
            var t = TileAt(i);
            t.Name.text = CameraName(camera);
            t.Read.Clear();
            t.Read.AddRange(codes);
            t.HasRead = true;
            t.Picture.enabled = true;
            readsShown = true;
        }

        bool readsShown;

        List<string> ReadersOf(int code)
        {
            if (readsShown) return tiles.Where(t => t.HasRead && t.Picture.enabled && t.Read.Contains(code)).Select(t => t.Name.text).ToList();
            return PlacedCameras().Where(c => c.markers != null && c.markers.Contains(code)).Select(c => IsHeadset(c) ? HeadsetName : CameraName(c.name)).ToList();
        }

        HashSet<int> ReadNow()
        {
            if (readsShown) return new HashSet<int>(tiles.Where(t => t.HasRead && t.Picture.enabled).SelectMany(t => t.Read));
            var codes = new HashSet<int>(FeedCodes());
            var now = new HashSet<int>(tiles.Where(t => t.Root.gameObject.activeSelf && t.HasRead && t.Picture.enabled).SelectMany(t => t.Read));
            foreach (var c in PlacedCameras()) if (c.markers != null) foreach (int m in c.markers) if (codes.Count == 0 || codes.Contains(m)) now.Add(m);
            return now;
        }

        static List<MarkerCameraState> PlacedCameras()
        {
            var cams = ObjectService.Answering ? ObjectService.Latest?.cameras : null;
            return cams == null ? new List<MarkerCameraState>()
                : cams.Where(c => c != null && c.placed).OrderBy(c => (c.source ?? "").StartsWith("kinect") ? 0 : IsHeadset(c) ? 1 : 2).ThenBy(c => c.index).ToList();
        }

        void ShowTile(int i, Texture2D tex, string note)
        {
            var t = tiles[i];
            if (t.Tex != null && t.Tex != tex) Destroy(t.Tex);
            t.Tex = tex;
            t.Picture.texture = tex;
            t.Picture.enabled = tex != null;
            t.Note.text = note;
            t.Note.gameObject.SetActive(tex == null && note.Length > 0);
        }

        // Each tile's chip and footer
        void RefreshTiles()
        {
            if (tileStrip == null) return;
            var order = LayTiles();
            for (int i = 0; i < order.Count; i++) RefreshTile(i, order[i].cam);
        }

        void RefreshTile(int i, MarkerCameraState cam)
        {
            var codes = new HashSet<int>(FeedCodes());
            if (readsShown) codes.UnionWith(tiles.SelectMany(x => x.Read));
            bool fitted = !EditorOpen ? unregistered.Count == 0 && registered.Count > 0 : EditingRegistered || fitThisVisit;
            {
                var t = TileAt(i);
                t.Chip.Set("", UiTone.Resting);
                bool notPlaced = cam != null && !cam.placed && !t.Headset;
                if ((cam == null && !readsShown) || notPlaced || !t.HasRead || !t.Picture.enabled)
                {
                    t.Count = -1;
                    TileDot(t, -1);
                    t.Footer.text = cam != null && !cam.placed && !t.Headset ? "Not placed yet" : "";
                    return;
                }
                IEnumerable<int> source = readsShown || cam == null ? (IEnumerable<int>)t.Read : cam.markers ?? new int[0];
                var read = source.Where(codes.Contains).Distinct().OrderBy(c => c).ToList();
                t.Count = read.Count;
                TileDot(t, read.Count);
                t.Footer.text = read.Count == 0 ? "Not in view" : fitted ? (t.Headset ? "Fit follows it live, while worn" : "Fit follows it live")
                    : MainMenu.NarrowFooter(read.ToArray());
                string full = t.Headset ? HeadsetName : cam != null ? CameraName(cam.name) : t.Name.text;
                if (t.Name.text != full) t.Name.text = full;
            }
        }

        // A tile's dot
        static void TileDot(Tile t, int n)
        {
            var c = n >= 2 ? UiKit.Safe : n == 1 ? UiKit.Caution : UiKit.Faint;
            t.Dot.Clear();
            t.Dot.Disc(new Vector2(4f, 4f), 4f, c);
            t.Dot.Commit();
        }

        // The codes the tiles are about
        List<int> FeedCodes()
        {
            var o = Registration?.Draft ?? editing;
            if (o != null)
                return o.markers.Select(m => m.id).Concat(o.planned != null ? o.planned.Select(m => m.id) : Enumerable.Empty<int>()).Distinct().ToList();
            if (EditorOpen) return freeInView.ToList();
            if (unregistered.Count > 0) return unregistered.ToList();
            if (lastDoneCodes.Count > 0) return lastDoneCodes;
            return registered.SelectMany(r => r.markers.Select(m => m.id)).Distinct().ToList();
        }

        // A card's layout
        struct CardLay
        {
            public string Word, Markers;
            public UiTone Tone;
            public float NameW, NameH, Top, Height, AskLineH, AskLessonsH;
            public bool ChipUnder;
        }

        CardLay LayOf(Card c, ObjectSpec o)
        {
            var st = RealObjectRegistry.StateOf(o);
            bool toFit = RealObjectRegistry.ToFit(o).Count > 0;
            int skippedN = o.skipped?.Count ?? 0;
            var l = new CardLay
            {
                Word = toFit ? "Fit to finish" : st.Tracked ? "Seen now" : st.Carried ? "Carried, following the hands" : "Not in view",
                Tone = toFit ? UiTone.Caution : st.Tracked || st.Carried ? UiTone.Safe : UiTone.Resting,
                Markers = RealObjectRegistry.MarkersLine(o) + (skippedN > 0 ? $" · {skippedN} skipped" : ""),
            };
            float chipW = Mathf.Ceil(Measure(l.Word, 12f, true).x) + 1f + 2f * MainMenu.MiniChip.Pad + MainMenu.MiniChip.DotSize + MainMenu.MiniChip.DotGap;
            float one = Mathf.Ceil(Measure(o.name, 18f, true).x) + 2f;
            l.ChipUnder = one + 10f + chipW > c.TextW;
            bool two = one > c.TextW;
            l.NameW = Mathf.Min(one, c.TextW);
            l.NameH = two ? 46f : 26f;
            float markersH = Measure(l.Markers, 12f, false).x > c.TextW ? 32f : 18f;
            float block = l.NameH + (l.ChipUnder ? 28f : 0f) + 5f + 20f + 4f + markersH;
            l.Height = Mathf.Max(CardH, block + 32f);
            l.Top = 16f + (Mathf.Max(92f, block) - block) / 2f;
            if (removeArmed == o.id)
            {
                float w = ColW - 16f - c.TextX;
                l.AskLineH = Mathf.Ceil(Measure(RemoveWords, 13f, false, w).y) + 2f;
                l.AskLessonsH = askLessons.Length > 0 ? Mathf.Ceil(Measure(askLessons, 13f, false, w).y) + 2f : 0f;
                float ask = 50f + l.AskLineH + (l.AskLessonsH > 0f ? 2f + l.AskLessonsH : 0f) + 14f + 40f + 18f;
                l.Height = Mathf.Max(Mathf.Max(CardH, 92f + 32f), ask);
            }
            return l;
        }

        void RefreshList()
        {
            float room = Height - ListY;
            if (first >= registered.Count)
            {
                first = 0;
                pageStarts.Clear();
            }
            var lays = new List<CardLay>();
            for (int i = 0; i < MaxCards && first + i < registered.Count; i++) lays.Add(LayOf(cards[i], registered[first + i]));
            int Fits(float space)
            {
                float used = 0f;
                int n = 0;
                foreach (var l in lays)
                {
                    if (n > 0 && used + l.Height > space) break;
                    used += l.Height + CardGap;
                    n++;
                }
                return n;
            }
            int fit = Fits(room);
            bool paged = first > 0 || first + fit < registered.Count;
            if (paged) fit = Fits(room - PagerH - CardGap);
            shownCount = fit;
            float y = 0f;
            for (int i = 0; i < cards.Count; i++)
            {
                bool show = i < fit;
                var c = cards[i];
                if (c.Root.gameObject.activeSelf != show) c.Root.gameObject.SetActive(show);
                if (!show) continue;
                c.Root.anchoredPosition = new Vector2(0f, -y);
                FillCard(c, registered[first + i], lays[i]);
                y += lays[i].Height + CardGap;
            }
            pager.gameObject.SetActive(paged);
            if (paged)
            {
                pager.anchoredPosition = new Vector2(0f, -y);
                prevPage.interactable = first > 0 && removeArmed == null;
                nextPage.interactable = first + fit < registered.Count && removeArmed == null;
                pageText.text = $"{fit} of {registered.Count} shown";
            }
            bool showUnreg = unregistered.Count > 0;
            var column = showUnreg && registered.Count == 0 ? cardsCol : rightCol;
            if (unregCard.parent != column) unregCard.SetParent(column, false);
            float ry = 0f;
            unregCard.gameObject.SetActive(showUnreg);
            if (showUnreg)
            {
                float h = LayUnregistered();
                unregCard.anchoredPosition = new Vector2(0f, 0f);
                if (column == rightCol) ry = h + CardGap;
            }
            removedList = RealObjectRegistry.Removed();
            bool anyRemoved = removedList.Count > 0;
            if (removedList.Count <= 3) removedExpanded = false;
            bool teach = !removedExpanded;
            if (teachCard.gameObject.activeSelf != teach) teachCard.gameObject.SetActive(teach);
            teachCard.anchoredPosition = new Vector2(0f, -ry);
            teachLine.text = RealObjectRegistry.InTeachLine(registered);
            float end = teach ? ry + TeachH : ry - CardGap;
            if (removedCard.gameObject.activeSelf != anyRemoved) removedCard.gameObject.SetActive(anyRemoved);
            bool said = messageStage == 0 && message.Length > 0 && Time.unscaledTime < messageUntil;
            if (anyRemoved)
            {
                float top = end + CardGap;
                float h = LayRemoved(Height - ListY - top - (said ? 40f : 0f));
                removedCard.anchoredPosition = new Vector2(0f, -top);
                end = top + h;
            }
            listLine.text = said ? message : "";
            listLine.color = messageTone == UiTone.Resting ? UiKit.Text : UiKit.ToneText(messageTone);
            listLine.rectTransform.anchoredPosition = new Vector2(4f, -(end + 12f));
            bool undo = said && !string.IsNullOrEmpty(undoId);
            if (undoLink.gameObject.activeSelf != undo) undoLink.gameObject.SetActive(undo);
            if (undo)
            {
                float words = Mathf.Ceil(MainMenu.TextWidth(listLine, message));
                var u = (RectTransform)undoLink.transform;
                u.anchoredPosition = new Vector2(4f + words + 4f, -(end + 12f) + (24f - 18f) / 2f);
                listLine.rectTransform.sizeDelta = new Vector2(Mathf.Min(ColW - 8f, words + 4f), 36f);
            }
            else listLine.rectTransform.sizeDelta = new Vector2(ColW - 8f, 36f);
        }

        void FillCard(Card c, ObjectSpec o, CardLay l)
        {
            if (c.DrawnKind != o.kind)
            {
                DrawObject(c.Drawing, o.kind);
                c.DrawnKind = o.kind;
            }
            c.Root.sizeDelta = new Vector2(ColW, l.Height);
            bool asking = removeArmed == o.id;
            c.Outer.color = asking ? UiKit.HighBorder : UiKit.Surface;
            foreach (var part in new Component[] { c.Name, c.Size, c.Markers, c.Edit, c.Remove }) part.gameObject.SetActive(!asking);
            c.Chip.Rect.gameObject.SetActive(!asking);
            c.AskParts.gameObject.SetActive(asking);
            if (asking)
            {
                c.Tile.anchoredPosition = new Vector2(16f, -16f);
                c.AskParts.sizeDelta = new Vector2(ColW, l.Height);
                c.AskTitle.text = $"Remove {o.name}?";
                c.AskLine.rectTransform.sizeDelta = new Vector2(c.AskLine.rectTransform.sizeDelta.x, l.AskLineH);
                c.AskLessons.text = askLessons;
                c.AskLessons.gameObject.SetActive(askLessons.Length > 0);
                c.AskLessons.rectTransform.anchoredPosition = new Vector2(c.TextX, -(50f + l.AskLineH + 2f));
                c.AskLessons.rectTransform.sizeDelta = new Vector2(c.AskLessons.rectTransform.sizeDelta.x, Mathf.Max(18f, l.AskLessonsH));
                float by0 = l.Height - 18f - 40f;
                PlaceAt(c.AskRemove, c.TextX, by0);
                PlaceAt(c.AskKeep, c.TextX + W(c.AskRemove) + 8f, by0);
                return;
            }
            c.Tile.anchoredPosition = new Vector2(16f, -(l.Height - 92f) / 2f);
            c.Chip.Set(l.Word, l.Tone);
            c.Name.text = o.name;
            c.Name.rectTransform.anchoredPosition = new Vector2(c.TextX, -l.Top);
            c.Name.rectTransform.sizeDelta = new Vector2(Mathf.Max(24f, l.NameW), l.NameH);
            c.Chip.MoveTo(l.ChipUnder ? c.TextX : c.TextX + Mathf.Max(24f, l.NameW) + 10f);
            c.Chip.Rect.anchoredPosition = new Vector2(c.Chip.Rect.anchoredPosition.x, -(l.ChipUnder ? l.Top + l.NameH + 4f : l.Top + 1f));
            float below = l.Top + l.NameH + (l.ChipUnder ? 28f : 0f);
            c.Size.text = RealObjectRegistry.SizeLine(o);
            c.Size.rectTransform.anchoredPosition = new Vector2(c.TextX, -(below + 5f));
            c.Markers.text = l.Markers;
            c.Markers.rectTransform.anchoredPosition = new Vector2(c.TextX, -(below + 29f));
            float by = (l.Height - 76f) / 2f;
            PlaceRight(c.Edit, ColW - 16f, by);
            PlaceRight(c.Remove, ColW - 16f, by + 42f);
        }

        // The object whose print pages carry codes in view, made but not registered yet
        ObjectSpec PrintedOwner(IEnumerable<int> codes)
        {
            var set = new HashSet<int>(codes);
            if (set.Count == 0) return null;
            return ObjectStore.Load().objects.FirstOrDefault(o => !RealObjectRegistry.IsRegistered(o) && string.IsNullOrEmpty(o.retired)
                && string.IsNullOrEmpty(o.removed) && o.planned != null && o.planned.Any(m => set.Contains(m.id)));
        }

        ObjectSpec printedInView;

        void RegisterIt()
        {
            if (removedInView != null) RestoreObject(removedInView.id);
            else if (printedInView != null) OpenPrinted(printedInView);
            else NewObject();
        }

        // The "Not registered" card's layout for its codes
        float LayUnregistered()
        {
            removedInView = RealObjectRegistry.RemovedOwner(unregistered);
            bool gone = removedInView != null;
            printedInView = gone ? null : PrintedOwner(unregistered);
            unregTitle.text = gone ? removedInView.name : "Not registered";
            unregLine.text = gone ? "Its stickers are in view. Restore it to use it in Teach."
                : printedInView != null ? $"{printedInView.name}'s printed markers are in view. Register it to use it in Teach."
                : "An object with markers is in view. Register it to use it in Teach.";
            unregLine.fontSize = gone ? 12f : 13f;
            unregLine.color = gone ? MainMenu.Text2 : UiKit.Muted;
            UiKit.SetLabel(registerIt, gone ? "Restore it" : "Register it");
            Fit(registerIt);
            PlaceRight(registerIt, ColW - 16f, 0f);
            float textX = 126f, textW = ColW - 16f - W(registerIt) - 12f - textX;
            if (gone) unregChip.Set("Removed " + RealObjectRegistry.Clock(removedInView.removed), UiTone.Resting);
            else unregChip.Set(RealObjectRegistry.Codes(unregistered), UiTone.Caution);
            float titleW = Mathf.Ceil(MainMenu.TextWidth(unregTitle, unregTitle.text)) + 2f;
            bool oneRow = titleW + 10f + unregChip.Width <= textW;
            unregTitle.rectTransform.sizeDelta = new Vector2(Mathf.Min(titleW, textW), 24f);
            float lineY = oneRow ? 48f : 76f;
            if (oneRow) unregChip.MoveTo(textX + titleW + 10f);
            else unregChip.MoveTo(textX);
            var chipRt = unregChip.Rect;
            chipRt.anchoredPosition = new Vector2(chipRt.anchoredPosition.x, -(oneRow ? 18f : 46f));
            unregLine.rectTransform.anchoredPosition = new Vector2(textX, -lineY);
            unregLine.rectTransform.sizeDelta = new Vector2(textW, 40f);
            if (asNewLink.gameObject.activeSelf != gone) asNewLink.gameObject.SetActive(gone);
            if (gone) PlaceAt(asNewLink, textX - 12f, lineY + 38f);
            float h = Mathf.Max(104f, lineY + 40f + (gone ? 24f : 0f) + 16f);
            unregCard.sizeDelta = new Vector2(ColW, h);
            var b = (RectTransform)registerIt.transform;
            b.anchoredPosition = new Vector2(b.anchoredPosition.x, -(h - 36f) / 2f);
            return h;
        }

        // 1 What it is, 2 Print pages, 3 Show it
        sealed class StepMark
        {
            public Button Button;
            public Image Outer, Fill;
            public TMP_Text Digit, Label;
            public UiShapes Check;
        }

        // A side of the object in stage 3
        public struct SideRow
        {
            public string Face, Words, Codes, Value;
            public bool Good, Wide;
        }

        readonly StepMark[] marks = new StepMark[3];
        readonly RectTransform[] stageLeft = new RectTransform[3], stageRight = new RectTransform[3];
        int stage = 1;
        RectTransform leftCard, rightCard;
        TMP_Text status, whatNote, replacedNote, printLine, stickLine, standNote, askText;
        TMP_InputField widthField, depthField, heightField, weightField, nameField;
        Button cancelButton, doneButton, leaveButton, stayButton, slotA, slotB, nextStageButton, openPdfButton, openFolderButton, pagesBack;
        Button fitButton, showBack, fitAgainButton, skipButton;
        bool reviewing;
        public bool Reviewing => reviewing;
        UiShapes net, sideNet;
        readonly List<TMP_Text> netLabels = new List<TMP_Text>();
        readonly List<TMP_Text> sideLines = new List<TMP_Text>();
        readonly List<TMP_Text> sideNetLabels = new List<TMP_Text>();
        PagesResult pages;
        volatile PagesResult pagesAnswer;
        bool makingPages, wasRegistered;
        const float SideLineH = 19f;
        const int MaxSideLines = 6, MaxRows = 8;

        RectTransform standView, pagesView, standRight, pagesRight;
        readonly Button[] upButtons = new Button[3];
        readonly Button[] frontButtons = new Button[2];
        UiShapes standDrawing;
        readonly TMP_Text[] standLabels = new TMP_Text[3];
        TMP_Text standLine, gripsNote;
        Button gripsSwitch, makeThePagesButton;
        Image gripsTrack, gripsKnob;
        int upPair, frontPair = 1;
        bool gripsClear = RealObjectRegistry.GripsClear, standAsked;
        const float StandY = 172f, StandH = 104f;

        RectTransform needRow;
        TMP_Text needLabel;
        TMP_InputField needWeight, needName, needWidth, needDepth, needHeight;
        public string Needs { get; private set; } = "";

        TMP_Text showTitle, showLine, leftTitle, leftText, doneNote, cancelNote;
        MainMenu.MiniChip showChip;
        readonly TMP_Text[] rowWords = new TMP_Text[MaxRows], rowCodes = new TMP_Text[MaxRows], rowValues = new TMP_Text[MaxRows];
        readonly Image[] rowRules = new Image[MaxRows];
        readonly List<SideRow> rows = new List<SideRow>();

        ObjectSpec snapshot;
        string newId;
        bool wroteThisVisit, fitThisVisit, pagesThisVisit, asking;
        float askUntil;
        FitResult lastFit;

        bool StandShown => standAsked || pages == null;
        public bool StandOpen => EditorOpen && stage == 2 && StandShown;
        public int UpPair => upPair;
        public int FrontPair => frontPair;
        public bool GripsClearOn => gripsClear;
        public int Stage => stage;
        public PagesResult Pages => pages;
        public bool MakingPages => makingPages;
        public bool Asking => asking;
        public string AskWords => askText != null ? askText.text : "";
        public bool DoneEnabled => doneButton != null && doneButton.interactable;
        public bool DonePrimary { get; private set; }
        public bool FitThisVisit => fitThisVisit;
        public IReadOnlyList<SideRow> Rows => rows;
        public string WhatIsLeft => leftText != null ? leftText.text : "";

        System.Action actionA, actionB;
        string laidA, laidB;
        UiVariant variantA, variantB;

        void BuildEditor(RectTransform root)
        {
            editorView = UiKit.Rect(root, "Editor", Vector2.zero, new Vector2(Width, Height));

            var header = UiKit.Rect(editorView, "Header", new Vector2(0f, HeaderY), new Vector2(Width, HeaderH));
            doneButton = Btn(header, "Done", "Done", 0f, 0f, HeaderH, UiVariant.MenuSecondary, FinishEdit, 14f, 84f);
            cancelButton = Btn(header, "Cancel", "Cancel", 0f, 0f, HeaderH, UiVariant.MenuSecondary, CancelPressed, 14f, 84f);
            PlaceRight(doneButton, Width, 0f);
            PlaceRight(cancelButton, Width - W(doneButton) - 10f, 0f);
            stayButton = Btn(header, "Stay", "Stay", 0f, 0f, HeaderH, UiVariant.MenuSecondary, Stay, 14f, 72f);
            leaveButton = TextBtn(header, "Leave", "Leave", 0f, 0f, HeaderH, Leave, 14f);
            leaveButton.colors = Tints(UiKit.High);
            PlaceRight(stayButton, Width, 0f);
            PlaceRight(leaveButton, Width - W(stayButton) - 6f, 0f);
            askText = Text(header, "Ask", "Leave without the new fit?", 0f, 0f, 260f, HeaderH, 14f, UiKit.Text);
            UiKit.SemiBold(askText);
            askText.alignment = UiKit.OnLineBox(TextAlignmentOptions.MidlineRight);
            Move(askText, Width - W(stayButton) - 6f - W(leaveButton) - 8f - 260f, 0f);
            ShowAsk(false);

            string[] names = { "What it is", "Print pages", "Show it" };
            float sx = 0f;
            for (int i = 0; i < 3; i++)
            {
                int n = i + 1;
                var rt = UiKit.Rect(editorView, "Step " + n, new Vector2(sx, 3f), new Vector2(160f, 26f));
                var hit = rt.gameObject.AddComponent<Image>();
                hit.color = new Color(0f, 0f, 0f, 0f);
                var m = new StepMark();
                m.Button = rt.gameObject.AddComponent<Button>();
                m.Button.transition = Selectable.Transition.None;
                m.Button.navigation = new Navigation { mode = Navigation.Mode.None };
                m.Button.onClick.AddListener(() => StepPressed(n));
                m.Outer = UiKit.Card(rt, "Badge", new Vector2(0f, 1f), new Vector2(24f, 24f), UiKit.Surface2, 12f, UiKit.LineStrong, 1.5f);
                m.Fill = m.Outer.transform.Find("Fill").GetComponent<Image>();
                m.Digit = UiKit.OneLine(m.Outer.transform, "Digit", n.ToString(), Vector2.zero, new Vector2(24f, 24f), 12f, UiKit.Muted, true, TextAlignmentOptions.Center);
                m.Digit.overflowMode = TextOverflowModes.Overflow;
                m.Check = UiKit.Shapes(m.Outer.transform, "Check", Vector2.zero, new Vector2(24f, 24f));
                m.Check.Polyline(new[] { new Vector2(7f, 12.5f), new Vector2(10.5f, 16f), new Vector2(17f, 8.5f) }, 2f, UiKit.Safe);
                m.Check.Commit();
                m.Check.gameObject.SetActive(false);
                m.Label = Text(rt, "Title", names[i], 32f, 0f, 120f, 26f, 14f, UiKit.Muted, true);
                float labelW = Mathf.Ceil(MainMenu.TextWidth(m.Label, names[i])) + 4f;
                m.Label.rectTransform.sizeDelta = new Vector2(labelW, 26f);
                rt.sizeDelta = new Vector2(32f + labelW, 26f);
                marks[i] = m;
                sx += 32f + labelW;
                if (i < 2)
                {
                    UiKit.Block(editorView, "Rule " + n, new Vector2(sx + 16f, 15.5f), new Vector2(60f, 1f), UiKit.Line, 0f);
                    sx += 16f + 60f + 16f;
                }
            }

            leftCard = UiKit.Card(editorView, "Left", new Vector2(0f, StageY), new Vector2(ColW, StageH), UiKit.Surface, 16f).rectTransform;
            rightCard = UiKit.Card(editorView, "Right", new Vector2(RightX, StageY), new Vector2(ColW, StageH), UiKit.Surface, 16f).rectTransform;
            for (int i = 0; i < 3; i++)
            {
                stageLeft[i] = UiKit.Rect(leftCard, "Stage " + (i + 1), Vector2.zero, new Vector2(ColW, StageH));
                stageRight[i] = UiKit.Rect(rightCard, "Stage " + (i + 1), Vector2.zero, new Vector2(ColW, StageH));
            }
            BuildWhat();
            BuildPrint();
            BuildShow();

            status = Text(rightCard, "Status", "", In, 0f, InW, 20f, 13f, UiKit.Muted);
            ShowStage(1);
        }

        float ButtonsY => StageH - In - 44f;

        // 1 What it is
        void BuildWhat()
        {
            var s1 = stageLeft[0];
            Text(s1, "Size Title", "Size and weight", In, In, InW, 22f, 15f, UiKit.Text, true);
            float fw = (InW - 30f) / 4f;
            string[] labels = { "Width", "Depth", "Height", "Weight" };
            var fields = new TMP_InputField[4];
            for (int i = 0; i < 4; i++)
            {
                float fx = In + i * (fw + 10f);
                Text(s1, labels[i] + " Label", labels[i], fx, 52f, fw, 16f, 12f, UiKit.Muted);
                fields[i] = Field(s1, labels[i] + " Field", "", fx, 72f, fw, i == 3 ? "kg" : "cm", true);
            }
            widthField = fields[0];
            depthField = fields[1];
            heightField = fields[2];
            weightField = fields[3];
            Text(s1, "Name Title", "Name", In, 134f, InW, 22f, 15f, UiKit.Text, true);
            Text(s1, "Name Label", "Shown in Teach as", In, 164f, InW, 16f, 12f, UiKit.Muted);
            nameField = Field(s1, "Name Field", "Toolbox", In, 184f, InW, null, false);

            var r1 = stageRight[0];
            whatNote = Para(r1, "Note", "", In, In, InW, 80f, 13f, MainMenu.Text2);
            slotA = Btn(r1, "Primary", "Make print pages", In, ButtonsY, 44f, UiVariant.Primary, () => actionA?.Invoke(), 14f);
            slotB = Btn(r1, "Secondary", "Make new pages", In, ButtonsY, 44f, UiVariant.MenuSecondary, () => actionB?.Invoke(), 14f);
        }

        // 2 Print pages
        void BuildPrint()
        {
            standView = UiKit.Rect(stageLeft[1], "Stand", Vector2.zero, new Vector2(ColW, StageH));
            pagesView = UiKit.Rect(stageLeft[1], "Pages", Vector2.zero, new Vector2(ColW, StageH));
            standRight = UiKit.Rect(stageRight[1], "Stand", Vector2.zero, new Vector2(ColW, StageH));
            pagesRight = UiKit.Rect(stageRight[1], "Pages", Vector2.zero, new Vector2(ColW, StageH));
            BuildStand(standView, standRight);

            net = UiKit.Shapes(pagesView, "Net", new Vector2(In, In), new Vector2(InW, StageH - 2f * In - 20f));
            for (int i = 0; i < 20; i++)
            {
                var t = Text(pagesView, "Net Label " + i, "", In, In, 40f, 16f, 12f, UiKit.Muted, true);
                t.alignment = UiKit.OnLineBox(TextAlignmentOptions.Center);
                t.overflowMode = TextOverflowModes.Overflow;
                t.gameObject.SetActive(false);
                netLabels.Add(t);
            }
            var r2 = pagesRight;
            for (int i = 0; i < MaxSideLines; i++)
                sideLines.Add(Text(r2, "Side " + i, "", In, In + i * SideLineH, InW, 18f, 12f, UiKit.Muted));
            replacedNote = Para(r2, "Old Stickers", "", In, 0f, InW, 32f, 12f, UiKit.Caution);
            printLine = Text(r2, "Print Line", "Print at Actual size; check the 100 mm bar with a ruler.", In, 0f, InW, 20f, 13f, MainMenu.Text2);
            stickLine = Para(r2, "Stick Line", "Cut on the dashed lines. Each sheet goes from its side's top left corner, its arrow edge at the top (the top's toward the back).",
                In, 0f, InW, 36f, 12f, UiKit.Muted);
            nextStageButton = Btn(r2, "Next Stage", "Next: show it to the cameras", In, 0f, 44f, UiVariant.Primary, () => ShowStage(3), 14f);
            openPdfButton = Btn(r2, "Open PDF", "Open PDF", 0f, 0f, 44f, UiVariant.MenuSecondary, () => ObjectService.Open(pages?.pdf), 14f);
            openFolderButton = TextBtn(r2, "Open Folder", "Open folder", 0f, 0f, 36f, () => ObjectService.Open(pages?.folder));
            pagesBack = TextBtn(r2, "Back", "Back", 0f, 0f, 36f, ShowStand);
            float row = W(nextStageButton) + 8f + W(openPdfButton) + 8f + W(openFolderButton) + 4f + W(pagesBack);
            bool oneRow = row <= InW;
            float wordsY = StageH - In - 36f;
            float rowY = oneRow ? ButtonsY : wordsY - 8f - 44f;
            PlaceAt(nextStageButton, In, rowY);
            PlaceAt(openPdfButton, In + W(nextStageButton) + 8f, rowY);
            float wx = oneRow ? In + W(nextStageButton) + 8f + W(openPdfButton) + 8f : In;
            float wy = oneRow ? rowY + 4f : wordsY;
            PlaceAt(openFolderButton, wx, wy);
            PlaceAt(pagesBack, wx + W(openFolderButton) + 4f, wy);
            pagesButtonsY = rowY;
        }

        float pagesButtonsY;

        // 3 Show it
        void BuildShow()
        {
            var l3 = preLeft = UiKit.Rect(stageLeft[2], "Show", Vector2.zero, new Vector2(ColW, StageH));
            showTitle = Text(l3, "Title", "Show it to the cameras", In, In, InW - 140f, 26f, 20f, UiKit.Text, true);
            showChip = new MainMenu.MiniChip(l3, "Chip", ColW - In, In + 1f, true);
            showLine = Para(l3, "Line", "", In, 54f, InW, 36f, 13f, UiKit.Muted);
            for (int i = 0; i < MaxRows; i++)
            {
                float y = 100f + i * 30f;
                rowWords[i] = Text(l3, "Row Side " + i, "", In, y, 150f, 38f, 14f, UiKit.Text);
                UiKit.SemiBold(rowWords[i]);
                rowCodes[i] = Text(l3, "Row Codes " + i, "", In + 150f, y, 130f, 38f, 14f, MainMenu.Text2);
                rowValues[i] = Text(l3, "Row Value " + i, "", In + 280f, y, InW - 280f, 38f, 14f, UiKit.Text);
                rowValues[i].alignment = UiKit.OnLineBox(TextAlignmentOptions.MidlineRight);
                rowRules[i] = UiKit.Block(l3, "Row Rule " + i, new Vector2(In, y + 37.5f), new Vector2(InW, 1f), UiKit.Line, 0f);
            }

            var r3 = preRight = UiKit.Rect(stageRight[2], "Show", Vector2.zero, new Vector2(ColW, StageH));
            leftTitle = Text(r3, "Title", "What is left", In, In, InW, 24f, 16f, UiKit.Text, true);
            leftText = Para(r3, "Line", "", In, 50f, InW, 40f, 13f, UiKit.Text);
            sideNet = UiKit.Shapes(r3, "Sides", new Vector2(In, 100f), new Vector2(InW, 108f));
            for (int i = 0; i < 12; i++)
            {
                var t = Text(r3, "Side Label " + i, "", In, 100f, 60f, 16f, 12f, UiKit.Text, true);
                t.alignment = UiKit.OnLineBox(TextAlignmentOptions.Center);
                t.overflowMode = TextOverflowModes.Overflow;
                t.gameObject.SetActive(false);
                sideNetLabels.Add(t);
            }
            fitButton = Btn(r3, "Register", "Register", In, ButtonsY, 44f, UiVariant.Primary, Register, 15f);
            showBack = TextBtn(r3, "Back", "Back", 0f, ButtonsY, 44f, () =>
            {
                bool stopped = StopFit();
                ShowStage(pages != null ? 2 : 1);
                if (stopped) Say("The fit was stopped.", UiTone.Resting);
            }, 15f);
            PlaceRight(showBack, In + InW, ButtonsY);
            ((RectTransform)fitButton.transform).sizeDelta = new Vector2(InW - W(showBack) - 8f, 44f);
            stageRestore = Btn(r3, "Stage Restore", "Restore", In, ButtonsY, 44f, UiVariant.MenuSecondary, RestoreReading, 14f);
            stageRestore.gameObject.SetActive(false);
            fitAgainButton = Btn(r3, "Fit Again", "Fit again", In, 236f, 40f, UiVariant.MenuSecondary, FitAgain, 14f);
            skipButton = Btn(r3, "Skip", "Skip", In, ButtonsY - 52f, 44f, UiVariant.MenuSecondary, SkipUnplaced, 14f);
            skipButton.gameObject.SetActive(false);
            needRow = UiKit.Rect(r3, "Needs", new Vector2(In, 220f), new Vector2(InW, 40f));
            needLabel = Text(needRow, "Label", "Weight", 0f, 0f, 64f, 40f, 13f, UiKit.Text);
            UiKit.SemiBold(needLabel);
            float sw = (InW - 70f - 16f) / 3f;
            needWeight = Need("Need Weight Field", "", 70f, 120f, "kg", true, () => weightField);
            BuildMarkers();
            needName = Need("Need Name Field", "Toolbox", 70f, InW - 70f, null, false, () => nameField);
            needWidth = Need("Need Width Field", "Width", 70f, sw, "cm", true, () => widthField);
            needDepth = Need("Need Depth Field", "Depth", 70f + sw + 8f, sw, "cm", true, () => depthField);
            needHeight = Need("Need Height Field", "Height", 70f + 2f * (sw + 8f), sw, "cm", true, () => heightField);
            needRow.gameObject.SetActive(false);
            doneNote = Text(r3, "Done Note", "Done keeps the fit and the changes and goes back to the list.", In, StageH - In - 40f, InW, 18f, 13f, UiKit.Muted);
            cancelNote = Text(r3, "Cancel Note", "", In, StageH - In - 20f, InW, 18f, 13f, UiKit.Muted);
        }

        TMP_InputField Need(string name, string hint, float x, float w, string unit, bool number, System.Func<TMP_InputField> into)
        {
            var f = Field(needRow, name, hint, x, 0f, w, unit, number);
            f.onValueChanged.AddListener(v => into().SetTextWithoutNotify(v));
            return f;
        }

        // The first group of What it is's fields that Register needs and that is not right
        string NeedOf()
        {
            bool Ok(TMP_InputField f, float lo, float hi, bool above) =>
                RealObjectRegistry.ReadNumber(f.text, out float v) && (above ? v > lo : v >= lo) && v <= hi;
            if (!Ok(widthField, 3f, 300f, false) || !Ok(depthField, 3f, 300f, false) || !Ok(heightField, 3f, 300f, false)) return "size";
            if (!Ok(weightField, 0f, 200f, true)) return "weight";
            string n = nameField.text.Trim();
            if (n.Length == 0 || registered.Any(o => o.id != editing?.id && string.Equals((o.name ?? "").Trim(), n, System.StringComparison.OrdinalIgnoreCase))) return "name";
            return "";
        }

        void LayNeeds(string need)
        {
            Needs = need;
            needRow.gameObject.SetActive(need.Length > 0);
            if (need.Length == 0) return;
            needLabel.text = need == "size" ? "Size" : need == "weight" ? "Weight" : "Name";
            void Show(TMP_InputField f, TMP_InputField from, bool on)
            {
                f.gameObject.SetActive(on);
                if (on && !f.isFocused && f.text != from.text) f.SetTextWithoutNotify(from.text);
            }
            Show(needWeight, weightField, need == "weight");
            Show(needName, nameField, need == "name");
            Show(needWidth, widthField, need == "size");
            Show(needDepth, depthField, need == "size");
            Show(needHeight, heightField, need == "size");
        }

        // Leaving Show it while the cameras watch a fit stops the fit
        bool StopFit()
        {
            if (reviewing)
            {
                Registration?.Cancel();
                Registration = null;
                reviewing = false;
                return false;
            }
            if (!Busy) return false;
            Registration?.Cancel();
            Registration = null;
            return true;
        }

        // Stage 3 after a fit
        const float MarkW = 584f, FitW = 336f, FitX = 616f, MarkRowH = 40f, MarkListW = MarkW - 2f * In;
        const int MarkRowsMax = 24;
        RectTransform preLeft, preRight, markersLeft, fitRight, markRows;
        TMP_Text markCounts, fitStatus;
        Button fitAgainMain, fitBack;

        sealed class MarkRowView
        {
            public RectTransform Root;
            public TMP_Text Code, Side, Words;
            public MainMenu.MiniChip Chip;
            public Button Act;
            public Image Rule;
        }

        // A marker's row
        public struct MarkerRow
        {
            public int Id;
            public string Side, State, Chip, Words, Action;
        }

        readonly List<MarkRowView> markViews = new List<MarkRowView>();
        readonly List<MarkerRow> markerRows = new List<MarkerRow>();
        public IReadOnlyList<MarkerRow> MarkerRows => markerRows;
        public string MarkerCounts => markCounts != null ? markCounts.text : "";
        public string FitLine => fitStatus != null ? fitStatus.text : "";

        public bool MarkersMode => EditorOpen && (reviewing && Registration != null || fitThisVisit || (EditingRegistered && !HasPlanned));

        void BuildMarkers()
        {
            markersLeft = UiKit.Rect(stageLeft[2], "Markers", Vector2.zero, new Vector2(MarkW, StageH));
            Text(markersLeft, "Title", "Markers", In, In, 160f, 26f, 18f, UiKit.Text, true);
            markCounts = Text(markersLeft, "Counts", "", MarkW - In - 360f, In, 360f, 26f, 13f, UiKit.Muted);
            markCounts.alignment = UiKit.OnLineBox(TextAlignmentOptions.MidlineRight);
            var view = UiKit.Rect(markersLeft, "List", new Vector2(In, 56f), new Vector2(MarkListW, StageH - 56f - 12f));
            view.gameObject.AddComponent<RectMask2D>();
            var hit = view.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            markRows = UiKit.Rect(view, "Rows", Vector2.zero, new Vector2(MarkListW, MarkRowsMax * MarkRowH));
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = markRows;
            scroll.viewport = view;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 24f;
            for (int i = 0; i < MarkRowsMax; i++)
            {
                var v = new MarkRowView();
                v.Root = UiKit.Rect(markRows, "Marker " + i, new Vector2(0f, i * MarkRowH), new Vector2(MarkListW, MarkRowH));
                v.Code = Text(v.Root, "Code", "", 0f, 0f, 40f, MarkRowH, 14f, UiKit.Text, true);
                v.Side = Text(v.Root, "Side", "", 44f, 0f, 88f, MarkRowH, 13f, MainMenu.Text2);
                v.Chip = new MainMenu.MiniChip(v.Root, "State", 136f, (MarkRowH - MainMenu.MiniChip.Height) / 2f, false);
                v.Words = Para(v.Root, "Reason", "", 232f, 3f, 270f, MarkRowH - 4f, 12f, MainMenu.Text2);
                v.Words.alignment = UiKit.OnLineBox(TextAlignmentOptions.MidlineLeft);
                int row = i;
                v.Act = TextBtn(v.Root, "Act " + i, "Skip", 0f, 4f, MarkRowH - 8f, () => MarkerAction(row), 13f);
                v.Act.colors = Tints(UiKit.AccentHover);
                PlaceRight(v.Act, MarkListW, 4f);
                v.Rule = UiKit.Block(v.Root, "Rule", new Vector2(0f, MarkRowH - 1f), new Vector2(MarkListW, 1f), UiKit.Line, 0f);
                v.Root.gameObject.SetActive(false);
                markViews.Add(v);
            }

            fitRight = UiKit.Rect(stageRight[2], "Fit", Vector2.zero, new Vector2(FitW, StageH));
            Text(fitRight, "Title", "Fit its markers", In, In, FitW - 2f * In, 24f, 16f, UiKit.Text, true);
            Para(fitRight, "Line", "Every marker must be fitted or skipped before Done. A skipped marker is not used until it is fitted.",
                In, 52f, FitW - 2f * In, 54f, 13f, MainMenu.Text2);
            fitStatus = Para(fitRight, "Status", "", In, ButtonsY - 14f - 36f, FitW - 2f * In, 36f, 13f, UiKit.Caution);
            fitAgainMain = Btn(fitRight, "Fit Again", "Fit again", In, ButtonsY, 44f, UiVariant.Primary, () => { if (!Busy) Register(); }, 15f);
            fitBack = TextBtn(fitRight, "Back", "Back", In + W(fitAgainMain) + 8f, ButtonsY, 44f, () =>
            {
                bool stopped = StopFit();
                ShowStage(pages != null ? 2 : 1);
                if (stopped) Say("The fit was stopped.", UiTone.Resting);
            }, 15f);
            markersLeft.gameObject.SetActive(false);
            fitRight.gameObject.SetActive(false);
        }

        static string FitDate(string touched) =>
            System.DateTime.TryParseExact(touched, "yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d)
                ? d.ToString("d MMM, HH:mm", System.Globalization.CultureInfo.InvariantCulture) : touched;

        // Each marker's row
        void BuildMarkerRows(ObjectSpec spec, FitResult fit)
        {
            markerRows.Clear();
            if (spec?.markers == null) return;
            var byId = new Dictionary<int, FitMarkerStatus>();
            foreach (var x in fit?.status ?? new List<FitMarkerStatus>()) byId[x.id] = x;
            var errs = new Dictionary<int, float>();
            foreach (var v in fit?.errors_mm ?? new List<CodeValue>()) errs[v.id] = v.mm;
            foreach (var m in spec.markers.OrderBy(m => System.Array.IndexOf(FaceOrder, m.face ?? "") is int k && k >= 0 ? k : 99).ThenBy(m => m.id))
            {
                byId.TryGetValue(m.id, out var st);
                var row = new MarkerRow { Id = m.id, Side = FaceWords(m.face), Action = "" };
                if (RealObjectRegistry.Skipped(spec, m.id))
                {
                    row.State = "skipped";
                    row.Chip = "Skipped";
                    row.Words = "Not used for tracking until it is fitted.";
                    row.Action = "Undo";
                }
                else if (!string.IsNullOrEmpty(m.touched))
                {
                    bool now = st != null && st.status == "fitted";
                    float mm = now && st.mm >= 0f ? st.mm : errs.TryGetValue(m.id, out var e) ? e : -1f;
                    row.State = "fitted";
                    row.Chip = mm >= 0f ? $"{mm:0.0} mm" : "Fitted";
                    row.Words = now && !string.IsNullOrEmpty(st.words) ? st.words : $"Fitted {FitDate(m.touched)}.";
                }
                else
                {
                    row.State = st != null && st.status == "not_seen" ? "not_seen" : "not_fitted";
                    row.Chip = row.State == "not_seen" ? "Not seen" : "Not fitted";
                    var now = ReadersOf(m.id);
                    row.Words = now.Count > 0 ? $"Read now by {RealObjectRegistry.Join(now.Select(n => "the " + n).ToList())}. Fit again to place it."
                        : st != null && !string.IsNullOrEmpty(st.words) ? st.words : "Not placed by a fit yet. Fit again with its side toward two cameras.";
                    row.Action = "Skip";
                }
                markerRows.Add(row);
            }
        }

        string RefreshMarkers()
        {
            bool review = reviewing && Registration != null;
            var spec = review ? Registration.Draft : (FileSpec() ?? editing);
            BuildMarkerRows(spec, review ? Registration.LastFit : lastFit);
            int f = markerRows.Count(r => r.State == "fitted"), k = markerRows.Count(r => r.State == "skipped"), n = markerRows.Count - f - k;
            markCounts.text = $"{f} fitted" + (n > 0 ? $" · {n} to fit" : "") + (k > 0 ? $" · {k} skipped" : "");
            for (int i = 0; i < markViews.Count; i++)
            {
                var v = markViews[i];
                bool on = i < markerRows.Count;
                if (v.Root.gameObject.activeSelf != on) v.Root.gameObject.SetActive(on);
                if (!on) continue;
                var r = markerRows[i];
                v.Code.text = r.Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
                v.Side.text = r.Side;
                v.Chip.Set(r.Chip, r.State == "fitted" ? UiTone.Safe : r.State == "skipped" ? UiTone.Resting : UiTone.Caution);
                v.Words.text = r.Words;
                v.Words.color = r.State == "fitted" ? UiKit.Muted : MainMenu.Text2;
                v.Act.gameObject.SetActive(r.Action.Length > 0);
                if (r.Action.Length > 0)
                {
                    v.Act.name = r.Action + " " + r.Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    SetLabelFitted(v.Act, r.Action, MarkListW, 4f);
                    v.Act.interactable = !Busy;
                }
                v.Rule.gameObject.SetActive(i < markerRows.Count - 1);
            }
            markRows.sizeDelta = new Vector2(MarkListW, Mathf.Max(1, markerRows.Count) * MarkRowH);
            string left = n > 0 ? $"{n} marker{(n == 1 ? " is" : "s are")} not fitted: fit {(n == 1 ? "it" : "them")} or skip {(n == 1 ? "it" : "them")}."
                : review ? "Every marker is fitted or skipped. Press Done to keep it." : "";
            UiKit.SetVariant(fitAgainMain, n > 0 ? UiVariant.Primary : UiVariant.MenuSecondary);
            fitAgainMain.interactable = !Busy && FieldsProblem(false, 0, out _, out _).Length == 0;
            Problem = FieldsProblem(false, 0, out _, out _);
            return left;
        }

        // Skip or Undo on a row
        void MarkerAction(int i)
        {
            if (i >= markerRows.Count || Busy) return;
            var r = markerRows[i];
            if (r.Action.Length == 0) return;
            bool skip = r.Action == "Skip";
            message = "";
            if (reviewing && Registration != null)
            {
                var reg = Registration;
                if (skip) reg.Skip(new[] { r.Id });
                else reg.Undo(r.Id);
            }
            else if (editing != null)
            {
                var o = RealObjectRegistry.SetSkipped(editing.id, r.Id, skip);
                if (o != null)
                {
                    wroteThisVisit = true;
                    editing = o.Copy();
                }
            }
            nextRead = 0f;
        }

        void LayCards()
        {
            bool wide = stage == 3 && MarkersMode;
            leftCard.sizeDelta = new Vector2(wide ? MarkW : ColW, StageH);
            rightCard.anchoredPosition = new Vector2(wide ? FitX : RightX, -StageY);
            rightCard.sizeDelta = new Vector2(wide ? FitW : ColW, StageH);
            if (preLeft.gameObject.activeSelf == wide) preLeft.gameObject.SetActive(!wide);
            if (preRight.gameObject.activeSelf == wide) preRight.gameObject.SetActive(!wide);
            if (markersLeft.gameObject.activeSelf != wide) markersLeft.gameObject.SetActive(wide);
            if (fitRight.gameObject.activeSelf != wide) fitRight.gameObject.SetActive(wide);
            if (status.gameObject.activeSelf == wide) status.gameObject.SetActive(!wide);
        }

        void ShowAsk(bool on)
        {
            askText.gameObject.SetActive(on);
            leaveButton.gameObject.SetActive(on);
            stayButton.gameObject.SetActive(on);
            cancelButton.gameObject.SetActive(!on);
            doneButton.gameObject.SetActive(!on);
        }

        void ShowStage(int s)
        {
            stage = Mathf.Clamp(s, 1, 3);
            if (standView != null)
            {
                standView.gameObject.SetActive(StandShown);
                pagesView.gameObject.SetActive(!StandShown);
                standRight.gameObject.SetActive(StandShown);
                pagesRight.gameObject.SetActive(!StandShown);
            }
            for (int i = 0; i < 3; i++)
            {
                stageLeft[i].gameObject.SetActive(i + 1 == stage);
                stageRight[i].gameObject.SetActive(i + 1 == stage);
            }
            MarkSteps();
            nextRead = 0f;
        }

        bool StepDone(int n) => n < stage && (n != 2 || pages != null || (editing != null && !string.IsNullOrEmpty(editing.prints)));

        void MarkSteps()
        {
            for (int i = 0; i < 3; i++)
            {
                bool on = i + 1 == stage, done = StepDone(i + 1);
                var m = marks[i];
                m.Outer.color = on ? UiKit.Accent : done ? UiKit.Safe : UiKit.LineStrong;
                m.Fill.color = on ? UiKit.AccentSoft : done ? UiKit.Surface : UiKit.Surface2;
                m.Digit.color = on ? UiKit.AccentHover : UiKit.Muted;
                m.Digit.gameObject.SetActive(!done);
                m.Check.gameObject.SetActive(done);
                m.Label.color = on || done ? UiKit.Text : UiKit.Muted;
                m.Button.interactable = done && !makingPages;
            }
        }

        void StepPressed(int n)
        {
            if (!StepDone(n) || makingPages) return;
            bool stopped = StopFit();
            if (n == 2 && pages == null) ShowStand();
            else ShowStage(n);
            if (stopped) Say("The fit was stopped.", UiTone.Resting);
        }

        bool EditingRegistered => editing != null && RealObjectRegistry.IsRegistered(editing);
        bool HasPlanned => editing != null && editing.planned != null && editing.planned.Count > 0;

        ObjectSpec FileSpec() => editing == null ? null : ObjectStore.Load().objects.FirstOrDefault(o => o.id == editing.id);

        string FieldsProblem(bool needMarkers, int seenCount, out Vector3 size, out float kg) =>
            RealObjectRegistry.Problem(widthField.text, depthField.text, heightField.text, weightField.text, nameField.text, registered,
                editing?.id, needMarkers, seenCount, out size, out kg);

        string DoneWhy()
        {
            string why = FieldsProblem(false, 0, out var size, out _);
            if (why.Length > 0) return why;
            var current = reviewing && Registration != null ? Registration.Draft : FileSpec();
            int left = current != null && current.markers.Count > 0 ? RealObjectRegistry.ToFit(current).Count : 0;
            if (left > 0) return $"{left} marker{(left == 1 ? " is" : "s are")} not fitted: fit {(left == 1 ? "it" : "them")} or skip {(left == 1 ? "it" : "them")}.";
            if (reviewing && Registration != null) return "";      // every marker fitted or skipped
            var file = FileSpec();
            if (file == null || !RealObjectRegistry.IsRegistered(file)) return "Show it to the cameras to register it.";
            var before = snapshot ?? file;
            if (!fitThisVisit && Resized(before.Size, size)) return "The size changed: show it to the cameras.";
            return "";
        }

        static bool Resized(Vector3 a, Vector3 b)
        {
            var x = new[] { a.x, a.y, a.z }.OrderBy(v => v).ToArray();
            var y = new[] { b.x, b.y, b.z }.OrderBy(v => v).ToArray();
            return Mathf.Abs(x[0] - y[0]) > 0.001f || Mathf.Abs(x[1] - y[1]) > 0.001f || Mathf.Abs(x[2] - y[2]) > 0.001f;
        }

        void RefreshEditor(List<SeenMarker> seen)
        {
            MarkSteps();
            LayCards();
            Problem = FieldsProblem(false, 0, out var size, out _);
            string line = Problem.Length == 0 || Problem.Contains("registered already") || Problem.Contains("in use") ? Problem : "Enter its size, weight and name.";
            bool stagePrimary = true;
            switch (stage)
            {
                case 1:
                    whatNote.text = editing == null ? (replaceRemoved != null ? $"These are {replaceRemovedName}'s stickers. Registering them as a new object retires {replaceRemovedName} for good. " : "")
                        + "Make print pages fills letter paper: one marker a sheet, as large as the sheet allows." + (freeInView.Count > 0 ? " Or use the markers in view." : "")
                        + (printedHere != null ? $" {printedHere.name}'s printed markers are in view: register it with Register it on its card in the list." : "")
                        : HasPlanned ? "Its pages are made. Show it to the cameras to fit them, or make the pages again."
                        : EditingRegistered && !Resized(editing.Size, size) ? "Done keeps a new name or weight. Fit again, or make new pages for bigger markers."
                        : "Show it to the cameras to fit its markers to the new size, or make new pages.";
                    stagePrimary = LayWhatButtons(size);
                    slotA.interactable = Problem.Length == 0 && !makingPages && !Busy;
                    slotB.interactable = Problem.Length == 0 && !makingPages && !Busy;
                    if (makingPages) line = "Making the pages…";
                    status.rectTransform.anchoredPosition = new Vector2(In, -(ButtonsY - 12f - 20f));
                    break;
                case 2:
                    if (StandShown)
                    {
                        makeThePagesButton.interactable = Problem.Length == 0 && !makingPages && !Busy;
                        if (makingPages) line = "Making the pages…";
                        else if (Problem.Length == 0) line = "Choose how it stands, then make its pages.";
                        status.rectTransform.anchoredPosition = new Vector2(In, -(ButtonsY - 12f - 20f));
                    }
                    else status.rectTransform.anchoredPosition = new Vector2(In, -(pagesButtonsY - 12f - 20f));
                    break;
                case 3:
                    line = RefreshShow(seen, size);
                    if (MarkersMode) stagePrimary = RealObjectRegistry.ToFit(reviewing && Registration != null ? Registration.Draft : (FileSpec() ?? editing)).Count > 0;
                    else
                    {
                        if (line.Length == 0 && removedReading != null)
                        {
                            line = $"These are {removedReading.name}'s stickers (removed {RealObjectRegistry.Clock(removedReading.removed)}).";
                            string retires = line + $" Register retires {removedReading.name}.";
                            if (replaceRemoved == removedReading.id && MainMenu.TextWidth(status, retires) <= InW) line = retires;
                        }
                        if (line.Length == 0) line = "Hold it still, then " + (EditingRegistered ? "Save" : "Register") + ".";
                        stagePrimary = true;
                    }
                    status.rectTransform.anchoredPosition = new Vector2(In, -(fitThisVisit ? 286f : reviewing ? ButtonsY - 52f - 12f - 20f : ButtonsY - 12f - 20f));
                    break;
            }
            string doneWhy = DoneWhy();
            doneButton.interactable = doneWhy.Length == 0 && !Busy && !makingPages;
            DonePrimary = !stagePrimary;
            UiKit.SetVariant(doneButton, DonePrimary ? UiVariant.Primary : UiVariant.MenuSecondary);
            if (line.Length == 0 && doneWhy.Length > 0 && stage != 2) line = doneWhy;
            if (Busy) line = "Watching the markers… keep it still.";
            UiTone tone = UiTone.Resting;
            if (!Busy && !makingPages && message.Length > 0 && messageStage == stage && Time.unscaledTime < messageUntil)
            {
                line = message;
                tone = messageTone;
            }
            status.text = line;
            status.color = tone == UiTone.Resting ? UiKit.Muted : UiKit.ToneText(tone);
            if (stage == 3 && MarkersMode)
            {
                fitStatus.text = Busy ? "Watching the markers… keep it still." : line;
                bool toFitLeft = RealObjectRegistry.ToFit(reviewing && Registration != null ? Registration.Draft : (FileSpec() ?? editing)).Count > 0;
                fitStatus.color = Busy || tone == UiTone.Resting ? (toFitLeft && !Busy ? UiKit.Caution : UiKit.Muted) : UiKit.ToneText(tone);
            }
            if (asking) askText.text = fitThisVisit ? "Leave without the new fit?" : "Leave without the new pages?";
        }

        // Stage 1's buttons by what the object is
        bool LayWhatButtons(Vector3 size)
        {
            string a, b = null;
            UiVariant va = UiVariant.Primary, vb = UiVariant.MenuSecondary;
            bool primary = true;
            if (HasPlanned)
            {
                a = "Use the printed stickers";
                actionA = () => ShowStage(3);
                b = "Make pages again";
                actionB = ShowStand;
            }
            else if (EditingRegistered && Resized(editing.Size, size))
            {
                a = "Show it to the cameras";
                actionA = () => ShowStage(3);
                b = "Make new pages";
                actionB = ShowStand;
            }
            else if (EditingRegistered)
            {
                a = "Fit again";
                va = UiVariant.MenuSecondary;
                actionA = () => ShowStage(3);
                b = "Make new pages";
                actionB = ShowStand;
                primary = false;
            }
            else
            {
                a = "Make print pages";
                actionA = ShowStand;
                if (freeInView.Count > 0)
                {
                    b = "Use the markers in view";
                    actionB = () => ShowStage(3);
                }
                else actionB = null;
            }
            if (a == laidA && b == laidB && va == variantA && vb == variantB) return primary;
            laidA = a;
            laidB = b;
            variantA = va;
            variantB = vb;
            UiKit.SetLabel(slotA, a);
            UiKit.SetVariant(slotA, va);
            float aw = WidthFor(slotA, a);
            ((RectTransform)slotA.transform).sizeDelta = new Vector2(aw, 44f);
            PlaceAt(slotA, In, ButtonsY);
            slotB.gameObject.SetActive(b != null);
            if (b != null)
            {
                UiKit.SetLabel(slotB, b);
                UiKit.SetVariant(slotB, vb);
                float bw = WidthFor(slotB, b);
                ((RectTransform)slotB.transform).sizeDelta = new Vector2(bw, 44f);
                if (aw + 8f + bw <= InW) PlaceAt(slotB, In + aw + 8f, ButtonsY);
                else PlaceAt(slotB, In, ButtonsY - 52f);
            }
            return primary;
        }

        void PressPrimary()
        {
            if (Busy || makingPages) return;
            if (DonePrimary)
            {
                if (doneButton.interactable) FinishEdit();
                return;
            }
            switch (stage)
            {
                case 1:
                    if (slotA.interactable) actionA?.Invoke();
                    break;
                case 2:
                    if (StandShown) { if (makeThePagesButton.interactable) MakePages(); }
                    else ShowStage(3);
                    break;
                case 3:
                    if (stageRestore.gameObject.activeSelf) RestoreReading();
                    else if (fitButton.interactable) Register();
                    break;
            }
        }

        // The codes stage 3 is about
        List<int> FitCodes() => HasPlanned ? editing.planned.Select(m => m.id).ToList()
            : editing != null && editing.markers.Count > 0 ? editing.markers.Select(m => m.id).ToList() : freeInView.ToList();

        static readonly string[] FaceOrder = { "front", "right", "back", "left", "top", "bottom" };

        static string FaceWords(string face)
        {
            switch (face)
            {
                case "front": return "Front";
                case "back": return "Back";
                case "left": return "Left side";
                case "right": return "Right side";
                case "top": return "Top";
                case "bottom": return "Bottom";
                default: return "In view";
            }
        }

        static string NumberWord(int n) => n >= 0 && n <= 10
            ? new[] { "no", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten" }[n] : n.ToString();

        static string JoinCodes(IEnumerable<int> codes) =>
            RealObjectRegistry.Join(codes.OrderBy(c => c).Select(c => c.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToList());

        // The sides of the object for stage 3, in the board's order
        void BuildRows(HashSet<int> seenIds)
        {
            seenIds = ReadNow();                 // as the pictures outline them
            rows.Clear();
            if (reviewing && Registration != null)
            {
                var r = Registration;
                var errR = (r.LastFit?.errors_mm ?? new List<CodeValue>()).ToDictionary(v => v.id, v => v.mm);
                foreach (var m in r.Draft.markers.OrderBy(m => System.Array.IndexOf(FaceOrder, m.face ?? "") is int k && k >= 0 ? k : 99).ThenBy(m => m.id))
                {
                    bool placed = !string.IsNullOrEmpty(m.touched);
                    rows.Add(new SideRow { Face = m.face ?? "", Words = FaceWords(m.face) + " " + m.id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        Codes = m.id.ToString(System.Globalization.CultureInfo.InvariantCulture), Wide = true, Good = placed,
                        Value = placed ? (errR.TryGetValue(m.id, out var mm) ? $"{mm:0.0} mm" : "placed") : r.WhyUnplaced(m.id) });
                }
                return;
            }
            var fitted = fitThisVisit && lastFit != null;
            var spec = fitted ? (FileSpec() ?? editing) : editing;
            var markers = fitted ? spec.markers : HasPlanned ? editing.planned : editing != null ? editing.markers : new List<ObjectMarker>();
            if (markers.Count == 0)
            {
                foreach (int code in FitCodes().OrderBy(c => c))
                {
                    var by = ReadersOf(code);
                    rows.Add(new SideRow { Face = "", Words = code.ToString(System.Globalization.CultureInfo.InvariantCulture), Codes = "",
                        Value = by.Count > 0 ? RealObjectRegistry.Join(by) : "not in view", Good = by.Count > 0 });
                }
                return;
            }
            var used = new HashSet<int>(lastFit?.used ?? new int[0]);
            var errors = (lastFit?.errors_mm ?? new List<CodeValue>()).ToDictionary(v => v.id, v => v.mm);
            foreach (var g in markers.GroupBy(m => m.face ?? "").OrderBy(g => System.Array.IndexOf(FaceOrder, g.Key) is int k && k >= 0 ? k : 99))
            {
                var codes = g.Select(m => m.id).ToList();
                var row = new SideRow { Face = g.Key, Words = FaceWords(g.Key), Codes = JoinCodes(codes) };
                if (fitted)
                {
                    var placed = codes.Where(used.Contains).ToList();
                    row.Good = placed.Count > 0;
                    row.Value = !row.Good ? "not seen yet" : placed.Any(errors.ContainsKey)
                        ? $"{placed.Where(errors.ContainsKey).Max(c => errors[c]):0.0} mm" : "fitted";
                }
                else
                {
                    row.Good = codes.Any(seenIds.Contains);
                    row.Value = row.Good ? "seen now" : "not seen yet";
                }
                rows.Add(row);
            }
        }

        string RefreshShow(List<SeenMarker> seen, Vector3 size)
        {
            if (MarkersMode) return RefreshMarkers();
            bool reg = EditingRegistered;
            var seenIds = new HashSet<int>(seen.Select(s => s.id));
            var codes = FitCodes().Where(seenIds.Contains).Distinct().OrderBy(i => i).ToList();
            var cams = ObjectService.Latest?.cameras;
            BuildRows(seenIds);
            string name = editing?.name ?? (nameField.text.Trim().Length > 0 ? nameField.text.Trim() : "the object");
            if (reviewing && Registration != null)
            {
                int placedN = rows.Count(x => x.Good);
                showTitle.text = "Placed so far";
                showChip.Set($"{placedN} of {rows.Count} placed", UiTone.Caution);
                showLine.text = "Each marker is placed by the cameras or skipped by you: none is left at a guessed place.";
            }
            else if (fitThisVisit)
            {
                showTitle.text = "Fitted";
                showChip.Set("Registered", UiTone.Safe);
                showLine.text = $"Its markers sit where the cameras saw them. Move {name}: the outline follows it in every picture.";
            }
            else
            {
                showTitle.text = "Show it to the cameras";
                int planned = HasPlanned ? editing.planned.Count : 0;
                string word = HasPlanned ? $"{codes.Count} of {planned} new markers" : codes.Count > 0 ? RealObjectRegistry.ShortCodes(codes) : "Not in view";
                showChip.Set(word, codes.Count > 0 ? UiTone.Safe : UiTone.Resting);
                var owners = editing == null && codes.Count == 0 ? registered.Where(o => o.markers.Any(m => seenIds.Contains(m.id))).Select(o => o.name).ToList() : new List<string>();
                var by = (readsShown ? tiles.Where(t => t.HasRead && t.Picture.enabled && t.Read.Any(codes.Contains)).Select(t => t.Name.text).ToList()
                    : PlacedCameras().Where(c => c.markers != null && c.markers.Any(codes.Contains)).Select(c => IsHeadset(c) ? HeadsetName : CameraName(c.name)).ToList())
                    .Select(n => "the " + n).ToList();
                showLine.text = codes.Count > 0 ? (by.Count > 0 ? "Seen by " + RealObjectRegistry.Join(by) + "." : "Seen a moment ago; keep it in view.")
                    : HasPlanned ? "Stick them on, then turn each side to the cameras."
                    : owners.Count > 0 ? $"The markers in view are {RealObjectRegistry.Join(owners)}'s."
                    : ObjectService.Answering ? "Put it where the cameras see it." : "The marker service is starting.";
            }
            showTitle.rectTransform.sizeDelta = new Vector2(Mathf.Max(80f, showChip.Left - 10f - In), 26f);
            for (int i = 0; i < MaxRows; i++)
            {
                bool on = i < rows.Count;
                rowWords[i].gameObject.SetActive(on);
                rowCodes[i].gameObject.SetActive(on);
                rowValues[i].gameObject.SetActive(on);
                rowRules[i].gameObject.SetActive(on && i < rows.Count - 1);
                if (!on) continue;
                rowWords[i].text = rows[i].Words;
                rowCodes[i].text = rows[i].Codes;
                rowValues[i].text = rows[i].Value;
                bool marker = rows[i].Face.Length == 0 && !rows[i].Wide;
                float rowH = rows.Count > 6 ? 30f : 38f, y = 100f + i * rowH, split = marker ? 60f : rows[i].Wide ? 150f : 280f;
                rowWords[i].rectTransform.anchoredPosition = new Vector2(In, -y);
                rowWords[i].rectTransform.sizeDelta = new Vector2(marker ? 60f : 150f, rowH);
                rowCodes[i].rectTransform.anchoredPosition = new Vector2(In + 150f, -y);
                rowCodes[i].rectTransform.sizeDelta = new Vector2(130f, rowH);
                rowCodes[i].gameObject.SetActive(!rows[i].Wide && !marker);
                rowValues[i].rectTransform.anchoredPosition = new Vector2(In + split, -y);
                rowValues[i].rectTransform.sizeDelta = new Vector2(InW - split, rowH);
                rowRules[i].rectTransform.anchoredPosition = new Vector2(In, -(y + rowH - 0.5f));
                rowValues[i].color = rows[i].Good ? (fitThisVisit ? UiKit.Text : UiKit.Safe) : UiKit.Caution;
            }

            var missing = rows.Where(r => !r.Good).ToList();
            int good = rows.Count - missing.Count;
            bool review = reviewing && Registration != null;
            skipButton.gameObject.SetActive(review && missing.Count > 0);
            if (review)
            {
                var codesLeft = Registration.Unplaced;
                string list = JoinCodes(codesLeft);
                leftTitle.text = "Not placed yet";
                leftText.text = $"{list} {(codesLeft.Count == 1 ? "is" : "are")} not placed. Turn {(codesLeft.Count == 1 ? "its side" : "those sides")} toward two cameras and {(reg ? "Save" : "Register")} again, or skip {(codesLeft.Count == 1 ? "it" : "them")}.";
                string skipLabel = "Skip " + list;
                if (skipButton.GetComponentInChildren<TMP_Text>(true).text != skipLabel)
                {
                    UiKit.SetLabel(skipButton, skipLabel);
                    Fit(skipButton);
                    PlaceAt(skipButton, In, ButtonsY - 52f);
                }
            }
            else if (fitThisVisit)
            {
                leftTitle.text = "What is left";
                if (missing.Count == 0) leftText.text = "Every marked side is fitted. Press Done to keep it.";
                else
                {
                    var sides = RealObjectRegistry.Join(missing.Select(r => r.Words.ToLowerInvariant()).ToList());
                    var missingCodes = string.Join(" and ", missing.Select(r => r.Codes));
                    string verb = missing.Sum(r => r.Codes.Split(new[] { " and ", ", " }, System.StringSplitOptions.None).Length) == 1 ? "joins" : "join";
                    leftText.text = $"Turn it so a camera sees its {sides}, and {missingCodes} {verb} the fit. Or press Done: {NumberWord(good)} side{(good == 1 ? " is" : "s are")} enough to follow it.";
                }
                cancelNote.text = reg && snapshot != null && RealObjectRegistry.IsRegistered(snapshot)
                    ? $"Cancel goes back without them: {name} keeps its old fit." : $"Cancel goes back without them: {name} is not registered.";
            }
            else
            {
                leftTitle.text = "Fit its markers";
                leftText.text = HasPlanned ? $"{(reg ? "Save" : "Register")} fits each sticker where it really is."
                    : reg ? "Save fits its markers again where the cameras see them." : "Register takes the markers in view and fits them to its sides.";
            }
            DrawSides();
            fitButton.gameObject.SetActive(!fitThisVisit);
            showBack.gameObject.SetActive(!fitThisVisit);
            fitAgainButton.gameObject.SetActive(fitThisVisit);
            doneNote.gameObject.SetActive(fitThisVisit);
            cancelNote.gameObject.SetActive(fitThisVisit);
            fitAgainButton.interactable = !Busy;
            LayNeeds(fitThisVisit ? "" : NeedOf());

            bool needMarkers = !reg || HasPlanned;
            string problem = FieldsProblem(needMarkers, codes.Count, out _, out _);
            if (problem.Length == 0 && reg && !HasPlanned && codes.Count == 0)
                problem = Resized(editing.Size, size) ? "Show it to the cameras to change its size." : "Show its markers to the cameras.";
            if (fitThisVisit) problem = "";
            Problem = problem;
            fitButton.interactable = problem.Length == 0 && !Busy;
            UiKit.SetLabel(fitButton, reg ? "Save" : "Register");
            removedReading = editing == null && !fitThisVisit && !reviewing && !Busy ? RealObjectRegistry.RemovedOwner(codes) : null;
            LayStageRestore();
            return problem;
        }

        ObjectSpec removedReading;
        Button stageRestore;

        public ObjectSpec RemovedReading => removedReading;

        // While a removed object's stickers are read
        void LayStageRestore()
        {
            bool show = removedReading != null && fitButton.gameObject.activeSelf;
            if (stageRestore.gameObject.activeSelf != show) stageRestore.gameObject.SetActive(show);
            float full = InW - W(showBack) - 8f;
            var fit = (RectTransform)fitButton.transform;
            if (!show)
            {
                UiKit.SetVariant(fitButton, UiVariant.Primary);
                fit.sizeDelta = new Vector2(full, 44f);
                PlaceAt(fitButton, In, ButtonsY);
                return;
            }
            UiKit.SetVariant(stageRestore, UiVariant.Primary);
            UiKit.SetVariant(fitButton, UiVariant.MenuSecondary);
            UiKit.SetLabel(stageRestore, "Restore " + removedReading.name);
            var skin = fitButton.GetComponent<UiSkin>();
            float gw = Mathf.Max(96f, WidthFor(fitButton, skin != null && skin.Text != null ? skin.Text.text : "Register"));
            float rw = full - 8f - gw;
            ((RectTransform)stageRestore.transform).sizeDelta = new Vector2(rw, 44f);
            PlaceAt(stageRestore, In, ButtonsY);
            fit.sizeDelta = new Vector2(gw, 44f);
            PlaceAt(fitButton, In + rw + 8f, ButtonsY);
        }

        void RestoreReading()
        {
            var old = removedReading;
            if (old == null || Busy) return;
            StopFit();
            Registration?.Cancel();
            Registration = null;
            string name = old.name;
            if (RealObjectRegistry.Restore(old.id) == null)
            {
                Say($"{name} is not restored: a registered object carries one of its codes.", UiTone.Caution);
                return;
            }
            CloseEditor(RealObjectRegistry.RestoredLine(name, ObjectStore.Load().objects.FirstOrDefault(x => x.id == old.id)));
        }

        // The sides unfolded, as small tiles
        void DrawSides()
        {
            sideNet.Clear();
            foreach (var t in sideNetLabels) t.gameObject.SetActive(false);
            const float cw = 60f, ch = 48f, gap = 4f;
            var at = new Dictionary<string, Vector2>
            {
                { "left", new Vector2(0f, ch + gap) }, { "front", new Vector2(cw + gap, ch + gap) }, { "right", new Vector2(2f * (cw + gap), ch + gap) },
                { "back", new Vector2(3f * (cw + gap), ch + gap) }, { "top", new Vector2(cw + gap, 0f) }, { "bottom", new Vector2(cw + gap, 2f * (ch + gap)) },
            };
            int label = 0;
            float right = 0f, top = float.MaxValue, bottom = 0f;
            var soft = new Color(UiKit.Safe.r, UiKit.Safe.g, UiKit.Safe.b, 0.16f);
            int loose = rows.Count(r => !at.ContainsKey(r.Face)), looseRows = (loose + 3) / 4;
            float tall = Mathf.Max(rows.Any(r => r.Face == "bottom") ? 3 : rows.Any(r => r.Face == "top") || loose == 0 ? 2 : 1, looseRows) * (ch + gap) - gap;
            float k = Mathf.Min(1f, 108f / tall);
            int li = 0;
            foreach (var r in rows)
            {
                Vector2 p;
                if (!at.TryGetValue(r.Face, out p))
                {
                    p = new Vector2((li % 4) * (cw + gap), (li / 4) * (ch + gap));
                    li++;
                }
                var rect = new Rect(p.x * k, p.y * k, cw * k, ch * k);
                right = Mathf.Max(right, rect.xMax);
                top = Mathf.Min(top, rect.yMin);
                bottom = Mathf.Max(bottom, rect.yMax);
                if (r.Good)
                {
                    FillBox(sideNet, rect, soft);
                    DrawBox(sideNet, rect, UiKit.SafeBorder, 1f);
                }
                else DrawDashed(sideNet, rect, 0f, UiKit.Caution, 1.2f, 4f, 3f);
                if (label < sideNetLabels.Count)
                {
                    var t = sideNetLabels[label++];
                    t.gameObject.SetActive(true);
                    t.text = r.Face.Length == 0 ? r.Words : r.Codes.Replace(" and ", " ");
                    t.fontSize = r.Codes.Length > 3 ? 10f : 12f;
                    t.color = r.Good ? UiKit.Text : UiKit.Caution;
                    t.alignment = UiKit.OnLineBox(TextAlignmentOptions.Center);
                    t.rectTransform.sizeDelta = new Vector2(rect.width, 16f);
                    t.rectTransform.anchoredPosition = new Vector2(In + rect.x, -(100f + rect.center.y - 8f));
                }
            }
            sideNet.Commit();
            var keys = new List<(string, Color)>();
            bool review = reviewing && Registration != null;
            if (rows.Any(r => r.Good)) keys.Add((review ? "Placed" : fitThisVisit ? "Fitted" : "Seen now", UiKit.Safe));
            if (rows.Any(r => !r.Good)) keys.Add((review ? "Not placed" : "Not seen yet", UiKit.Caution));
            float kx = right + 16f, mid = rows.Count > 0 ? (top + bottom) / 2f : 0f;
            legend = string.Join(" · ", keys.Select(x => x.Item1));
            for (int i = 0; i < keys.Count && label < sideNetLabels.Count; i++)
            {
                var t = sideNetLabels[label++];
                t.gameObject.SetActive(true);
                t.text = keys[i].Item1;
                t.fontSize = 12f;
                t.color = keys[i].Item2;
                t.alignment = UiKit.OnLineBox(TextAlignmentOptions.MidlineLeft);
                t.rectTransform.sizeDelta = new Vector2(Mathf.Max(40f, InW - kx), 16f);
                t.rectTransform.anchoredPosition = new Vector2(In + kx, -(100f + mid - keys.Count * 9f + i * 18f));
            }
        }

        string legend = "";
        public string LegendWords => legend;
        public string FittedLine => showLine != null ? showLine.text : "";
        public string CancelWords => cancelNote != null ? cancelNote.text : "";

        // The sides unfolded, each side's stickers with the page they are on, the hand zones dashed
        void ShowPages(PagesResult r)
        {
            net.Clear();
            foreach (var t in netLabels) t.gameObject.SetActive(false);
            foreach (var t in sideLines) t.text = "";
            if (r == null || editing == null) return;
            var size = editing.Size;
            float W = size.x, H = size.y, D = size.z;
            var places = new Dictionary<string, Rect>
            {
                { "left", new Rect(0f, D, D, H) }, { "front", new Rect(D, D, W, H) }, { "right", new Rect(D + W, D, D, H) },
                { "back", new Rect(2f * D + W, D, W, H) }, { "top", new Rect(D, 0f, W, D) },
            };
            float netW = 2f * D + 2f * W, netH = D + H;
            float areaH = StageH - 2f * In - 20f;
            float k = Mathf.Min((InW - 4f) / netW, (areaH - 22f) / netH);
            float ox = (InW - netW * k) / 2f, oy = Mathf.Max(2f, (areaH - 22f - netH * k) / 2f);
            int label = 0;
            TMP_Text NextLabel()
            {
                if (label >= netLabels.Count) return null;
                var t = netLabels[label++];
                t.gameObject.SetActive(true);
                return t;
            }
            foreach (var side in r.sides)
            {
                if (!places.TryGetValue(side.face, out var place)) continue;
                var fr = new Rect(ox + place.x * k, oy + place.y * k, place.width * k, place.height * k);
                DrawBox(net, fr, UiKit.LineStrong, 1f);
                float ew = side.extent.Length >= 2 ? side.extent[0] : place.width, eh = side.extent.Length >= 2 ? side.extent[1] : place.height;
                Vector2 To(float u, float v) => new Vector2(fr.xMin + (u + ew / 2f) * k, fr.yMin + (eh / 2f - v) * k);
                int parts = side.sheets_flat.Length / 4;
                for (int q = 0; parts > 1 && q < parts; q++)
                {
                    var a = To(side.sheets_flat[4 * q], side.sheets_flat[4 * q + 3]);
                    var b = To(side.sheets_flat[4 * q + 2], side.sheets_flat[4 * q + 1]);
                    DrawDashed(net, Rect.MinMaxRect(a.x, a.y, b.x, b.y), 0f, UiKit.Muted, 0.8f, 3f, 2f);
                }
                for (int z = 0; z + 3 < side.zones_flat.Length; z += 4)
                {
                    var a = To(side.zones_flat[z], side.zones_flat[z + 3]);
                    var b = To(side.zones_flat[z + 2], side.zones_flat[z + 1]);
                    DrawDashed(net, Rect.MinMaxRect(a.x, a.y, b.x, b.y), 2f, UiKit.Muted, 0.8f, 3f, 2f);
                }
                int count = side.stickers_flat.Length / 4;
                int perPage = side.pages.Length > 0 ? Mathf.CeilToInt(count / (float)side.pages.Length) : 1;
                for (int i = 0; i < count; i++)
                {
                    var a = To(side.stickers_flat[4 * i], side.stickers_flat[4 * i + 3]);
                    var b = To(side.stickers_flat[4 * i + 2], side.stickers_flat[4 * i + 1]);
                    var sr = Rect.MinMaxRect(a.x, a.y, b.x, b.y);
                    FillBox(net, sr, UiKit.AccentSoft);
                    DrawBox(net, sr, UiKit.Accent, 1f);
                    var t = NextLabel();
                    if (t != null && side.pages.Length > 0)
                    {
                        t.text = (i < side.marker_pages.Length ? side.marker_pages[i] : side.pages[Mathf.Min(side.pages.Length - 1, i / perPage)]).ToString();
                        t.color = UiKit.AccentHover;
                        t.rectTransform.anchoredPosition = new Vector2(In + sr.center.x - 20f, -(In + sr.center.y - 8f));
                        t.rectTransform.sizeDelta = new Vector2(40f, 16f);
                    }
                }
                var n = NextLabel();
                if (n != null)
                {
                    n.text = side.words.Length > 0 ? char.ToUpperInvariant(side.words[0]) + side.words.Substring(1) : side.face;
                    n.color = UiKit.Muted;
                    float w = Mathf.Ceil(Measure(n.text, 12f, true).x) + 4f;
                    n.rectTransform.sizeDelta = new Vector2(w, 16f);
                    var p = side.face == "top" ? new Vector2(fr.xMax + 6f, fr.center.y - 8f) : new Vector2(fr.center.x - w / 2f, fr.yMax + 3f);
                    p.x = Mathf.Clamp(p.x, 0f, InW - w);
                    n.rectTransform.anchoredPosition = new Vector2(In + p.x, -(In + p.y));
                }
            }
            net.Commit();
            int shown = Mathf.Min(sideLines.Count, r.sides.Count);
            for (int i = 0; i < r.sides.Count && i < sideLines.Count; i++)
            {
                var s = r.sides[i];
                string text = SideText(s, true);
                if (Mathf.Ceil(Measure(text, 12f, false).x) > InW) text = SideText(s, false);
                sideLines[i].text = text;
                sideLines[i].color = s.count == 0 || s.phones_short ? UiKit.Caution : UiKit.Muted;
            }
            float y = In + shown * SideLineH + 6f;
            bool old = r.replaced != null && r.replaced.Length > 0;
            replacedNote.text = old ? $"Take off its old stickers ({RealObjectRegistry.Codes(r.replaced).ToLowerInvariant()}) before the sheets go on." : "";
            replacedNote.rectTransform.anchoredPosition = new Vector2(In, -y);
            if (old) y += 36f;
            printLine.rectTransform.anchoredPosition = new Vector2(In, -y);
            stickLine.rectTransform.anchoredPosition = new Vector2(In, -(y + 22f));
        }

        // "Front · 120 mm · page 1 · phones to 3.2 m"
        public static string SideText(PageSide s, bool withPage)
        {
            string words = s.words.Length > 0 ? char.ToUpperInvariant(s.words[0]) + s.words.Substring(1) : s.face;
            if (s.count == 0) return s.zones_flat.Length > 0 ? $"{words} · no room clear of the grip spots" : $"{words} · too small for a marker";
            var mms = s.sizes_mm != null && s.sizes_mm.Length > 0 ? s.sizes_mm.Select(v => Mathf.RoundToInt(v)).Distinct().OrderBy(v => v).ToList() : null;
            string size = mms != null && mms.Count > 1 ? string.Join(" and ", mms) + " mm"
                : s.count > 1 ? $"{s.count} × {(mms != null ? mms[0] : s.size_mm)} mm" : $"{(mms != null ? mms[0] : s.size_mm)} mm";
            string page = !withPage || s.pages.Length == 0 ? "" : s.pages.Length == 1 ? $" · page {s.pages[0]}"
                : s.pages.Length == 2 ? $" · pages {s.pages[0]} and {s.pages[1]}" : $" · pages {s.pages[0]} to {s.pages[s.pages.Length - 1]}";
            string far = s.phones_m > 0f && !s.phones_short ? $" · phones to {s.phones_m:0.0} m"
                : s.kinect_m > 0f ? $" · Kinect only, to {s.kinect_m:0.0} m" : "";
            return $"{words} · {size}{page}{far}";
        }

        // opening and closing the editor

        void OpenEditor(ObjectSpec o, int startStage)
        {
            Registration?.Cancel();
            Registration = null;
            editing = o?.Copy();
            snapshot = o != null ? (ObjectStore.Load().objects.FirstOrDefault(x => x.id == o.id) ?? o).Copy() : null;
            newId = null;
            wroteThisVisit = fitThisVisit = pagesThisVisit = asking = false;
            lastFit = null;
            pages = null;
            standAsked = false;
            makingPages = false;
            message = "";
            laidA = laidB = null;
            if (o != null) Fill(editing);
            else foreach (var f in new[] { widthField, depthField, heightField, weightField, nameField }) f.SetTextWithoutNotify("");
            EditorOpen = true;
            listView.gameObject.SetActive(false);
            editorView.gameObject.SetActive(true);
            tilesRow.anchoredPosition = new Vector2(0f, -EditorTilesY);
            ShowAsk(false);
            ShowStage(startStage);
            Refresh();
        }

        void CloseEditor(string said = "", UiTone tone = UiTone.Safe)
        {
            var shown = Registration?.Draft ?? editing;
            if (shown?.markers != null && shown.markers.Count > 0) lastDoneCodes = shown.markers.Select(m => m.id).ToList();
            Registration = null;
            replaceRemoved = null;
            replaceRemovedName = "";
            removedReading = null;
            reviewing = false;
            editing = null;
            snapshot = null;
            pages = null;
            standAsked = false;
            asking = false;
            EditorOpen = false;
            if (listView != null)
            {
                listView.gameObject.SetActive(true);
                editorView.gameObject.SetActive(false);
                tilesRow.anchoredPosition = Vector2.zero;
                ShowAsk(false);
            }
            foreach (var f in new[] { widthField, depthField, heightField, weightField, nameField }) f?.SetTextWithoutNotify("");
            stage = 1;
            message = said ?? "";
            messageTone = tone;
            messageStage = 0;
            messageUntil = Time.unscaledTime + 8f;
            LastSaid = message;
            nextRead = 0f;
        }

        public string LastSaid { get; private set; } = "";

        void CancelPressed()
        {
            if (!EditorOpen || asking) return;
            if (fitThisVisit || pagesThisVisit)
            {
                asking = true;
                askUntil = Time.unscaledTime + AskSeconds;
                askText.text = fitThisVisit ? "Leave without the new fit?" : "Leave without the new pages?";
                ShowAsk(true);
                return;
            }
            Leave();
        }

        void Stay()
        {
            asking = false;
            ShowAsk(false);
        }

        void Leave()
        {
            asking = false;
            reviewing = false;
            Registration?.Cancel();
            Registration = null;
            makingPages = false;
            if (wroteThisVisit)
            {
                try
                {
                    if (snapshot != null) ObjectStore.Put(snapshot);
                    else if (newId != null) ObjectStore.Remove(newId);
                    ObjectService.Reload();
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("[XRE] The object was not put back: " + e.Message);
                }
            }
            CloseEditor();
        }

        void FinishEdit()
        {
            if (!EditorOpen || Busy || makingPages) return;
            string why = DoneWhy();
            if (why.Length > 0)
            {
                Say(why, UiTone.Caution);
                return;
            }
            if (reviewing && Registration != null)
            {
                var reg = Registration;
                var skipped = reg.Skipped.OrderBy(c => c).ToList();
                if (!reg.Finish())
                {
                    Say(reg.Status, UiTone.Caution);
                    return;
                }
                FinishFit(reg);
                CloseEditor(editing.name + (wasRegistered ? " is saved." : " is registered.") + (skipped.Count > 0 ? " Skipped: " + JoinCodes(skipped) + "." : ""));
                return;
            }
            FieldsProblem(false, 0, out var size, out var kg);
            var file = FileSpec();
            string name = file.name;
            bool changed = nameField.text.Trim() != file.name || Mathf.Abs(Mathf.Max(kg, -1f) - file.weight_kg) > 0.0001f && !(kg <= 0f && file.weight_kg <= 0f);
            if (changed)
            {
                var reg = RealObjectRegistration.Edit(file);
                reg.SaveEdit(nameField.text, file.Size, kg);
                name = reg.Draft.name;
            }
            string said = changed || (fitThisVisit && snapshot != null && RealObjectRegistry.IsRegistered(snapshot)) ? name + " is saved."
                : fitThisVisit ? name + " is registered." : "Done with " + name + ".";
            CloseEditor(said);
        }

        public void NewObject()
        {
            OpenEditor(null, 1);
            if (widthField != null && isActiveAndEnabled)
            {
                widthField.Select();
                widthField.ActivateInputField();
            }
        }

        void Fill(ObjectSpec o)
        {
            var s = o.Size * 100f;
            widthField.SetTextWithoutNotify(Num(s.x));
            depthField.SetTextWithoutNotify(Num(s.z));
            heightField.SetTextWithoutNotify(Num(s.y));
            weightField.SetTextWithoutNotify(o.weight_kg > 0f ? Num(o.weight_kg) : "");
            nameField.SetTextWithoutNotify(o.name);
        }

        void EditRow(int row)
        {
            int index = first + row;
            if (index < 0 || index >= registered.Count) return;
            OpenEditor(registered[index], 1);
        }

        void OpenPrinted(ObjectSpec o) => OpenEditor(o, 3);

        static string Num(float v) => v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        // Remove asks in place, with no timer
        void RemoveRow(int row)
        {
            int index = first + row;
            if (index < 0 || index >= registered.Count) return;
            var o = registered[index];
            removeArmed = o.id;
            askLessons = RealObjectRegistry.LessonsLine(RealObjectRegistry.LessonsUsing(o.id));
            nextRead = 0f;
        }

        void KeepIt()
        {
            removeArmed = null;
            nextRead = 0f;
        }

        // The asking card's Remove
        void ConfirmRemove(int row)
        {
            int index = first + row;
            if (index < 0 || index >= registered.Count) return;
            var o = registered[index];
            if (removeArmed != o.id) return;
            removeArmed = null;
            if (RealObjectRegistry.Remove(o.id))
            {
                Said($"{o.name} is removed.", UiTone.Resting);
                undoId = o.id;
            }
            nextRead = 0f;
        }

        // A line under the cards for 8 s
        void Said(string text, UiTone tone)
        {
            message = text ?? "";
            messageTone = tone;
            messageStage = 0;
            messageUntil = Time.unscaledTime + 8f;
            LastSaid = message;
            undoId = null;
            nextRead = 0f;
        }

        void Undo()
        {
            if (!string.IsNullOrEmpty(undoId)) RestoreObject(undoId);
        }

        void RestoreObject(string id)
        {
            var before = ObjectStore.Load().objects.FirstOrDefault(x => x.id == id);
            string name = before?.name ?? "";
            if (RealObjectRegistry.Restore(id) == null)
                Said($"{name} is not restored: a registered object carries one of its codes.", UiTone.Caution);
            else
                Said(RealObjectRegistry.RestoredLine(name, ObjectStore.Load().objects.FirstOrDefault(x => x.id == id)), UiTone.Safe);
            nextRead = 0f;
        }

        // Its print pages from its size
        void MakePages()
        {
            string why = FieldsProblem(false, 0, out var size, out var kg);
            if (why.Length > 0 || makingPages)
            {
                if (why.Length > 0) Say(why, UiTone.Caution);
                return;
            }
            Registration?.Cancel();
            Registration = null;
            var all = ObjectStore.Load().objects;
            ObjectSpec spec;
            if (editing != null) spec = (all.FirstOrDefault(o => o.id == editing.id) ?? editing).Copy();
            else
            {
                spec = ObjectLibrary.Create(RealObjectRegistry.KindFromName(nameField.text), size, nameField.text, all, null, true);
                spec.markers = new List<ObjectMarker>();
                newId = spec.id;
            }
            bool resized = (spec.Size - size).magnitude > 0.001f;
            spec.name = nameField.text.Trim();
            spec.Size = size;
            spec.weight_kg = kg;
            spec.grips_clear = gripsClear;
            if (resized) ObjectLibrary.ResetGrab(spec);
            try
            {
                ObjectStore.Put(spec);
                wroteThisVisit = true;
            }
            catch (System.Exception e)
            {
                Say("Not saved: " + e.Message, UiTone.Caution);
                return;
            }
            editing = spec.Copy();
            makingPages = true;
            pagesAnswer = null;
            ObjectService.MakePages(spec.id, RealObjectRegistry.PairSide[upPair], RealObjectRegistry.PairSide[frontPair], gripsClear, r => pagesAnswer = r);
            nextRead = 0f;
        }

        // how it stands for its pages

        void BuildStand(RectTransform v, RectTransform right)
        {
            Text(v, "Up Title", "Which side is up?", In, In, InW, 22f, 15f, UiKit.Text, true);
            float bw = (InW - 16f) / 3f;
            for (int i = 0; i < 3; i++)
            {
                int pair = i;
                upButtons[i] = Btn(v, "Up " + i, "Side", In + i * (bw + 8f), 48f, 40f, UiVariant.MenuSecondary, () => PickUp(pair), 13f);
                Choice(upButtons[i], bw);
            }
            Text(v, "Front Title", "Which side is the front?", In, 98f, InW, 22f, 15f, UiKit.Text, true);
            float fw = (InW - 8f) / 2f;
            for (int i = 0; i < 2; i++)
            {
                int k = i;
                frontButtons[i] = Btn(v, "Front " + i, "Side", In + i * (fw + 8f), 126f, 40f, UiVariant.MenuSecondary, () => PickFront(k), 13f);
                Choice(frontButtons[i], fw);
            }
            standDrawing = UiKit.Shapes(v, "Stand Drawing", new Vector2(In, StandY), new Vector2(InW, StandH));
            string[] names = { "Top", "Front", "Right side" };
            for (int i = 0; i < 3; i++)
            {
                var t = Text(v, "Stand Label " + i, names[i], In, StandY, 90f, 16f, 12f, UiKit.Text, true);
                t.alignment = UiKit.OnLineBox(TextAlignmentOptions.Center);
                t.overflowMode = TextOverflowModes.Overflow;
                standLabels[i] = t;
            }
            standLine = Text(v, "Stand Line", "", In, StandY + StandH + 2f, InW, 18f, 12f, UiKit.Muted);
            var row = UiKit.Rect(v, "Grips Switch", new Vector2(In, 302f), new Vector2(InW, 36f));
            var hit = row.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            gripsSwitch = row.gameObject.AddComponent<Button>();
            gripsSwitch.transition = Selectable.Transition.None;
            gripsSwitch.navigation = new Navigation { mode = Navigation.Mode.None };
            gripsSwitch.onClick.AddListener(() =>
            {
                gripsClear = !gripsClear;
                LayGrips();
            });
            var label = UiKit.OneLine(row, "Label", "Keep the grip spots clear", Vector2.zero, new Vector2(InW - 50f, 36f), 14f, UiKit.Text);
            UiKit.SemiBold(label);
            gripsTrack = UiKit.Block(row, "Track", new Vector2(InW - 36f, 8f), new Vector2(36f, 20f), UiKit.LineStrong, 10f);
            gripsKnob = UiKit.Circle(row, "Knob", new Vector2(InW - 34f, 10f), 16f, UiKit.Muted);
            gripsNote = Text(v, "Grips Note", "", In, 338f, InW, 18f, 12f, UiKit.Muted);

            Text(right, "Title", "Its pages", In, In, InW, 22f, 15f, UiKit.Text, true);
            standNote = Para(right, "Note", "The pages are made for it standing as chosen: one marker a sheet, as large as the sheet allows, on letter paper with no headers.",
                In, 52f, InW, 60f, 13f, MainMenu.Text2);
            var back = TextBtn(right, "Back", "Back", 0f, 0f, 44f, () =>
            {
                standAsked = false;
                ShowStage(1);
            }, 15f);
            PlaceRight(back, In + InW, ButtonsY);
            makeThePagesButton = Btn(right, "Make Pages", "Make the pages", In, ButtonsY, 44f, UiVariant.Primary, MakePages, 15f);
            ((RectTransform)makeThePagesButton.transform).sizeDelta = new Vector2(InW - W(back) - 8f, 44f);
            LayGrips();
        }

        // A choice of the stand view
        static void Choice(Button b, float w)
        {
            var skin = b.GetComponent<UiSkin>();
            if (skin != null && skin.Text != null) skin.Text.margin = new Vector4(8f, 0f, 8f, 0f);
            var rt = (RectTransform)b.transform;
            rt.sizeDelta = new Vector2(w, rt.sizeDelta.y);
        }

        static void Pick(Button b, string label, bool picked)
        {
            UiKit.SetLabel(b, label);
            UiKit.SetVariant(b, picked ? UiVariant.Picked : UiVariant.MenuSecondary);
            var skin = b.GetComponent<UiSkin>();
            if (skin != null && skin.Text != null) skin.Text.margin = new Vector4(8f, 0f, 8f, 0f);
        }

        // Stage 2's first view, from stage 1 or back from the pages
        void ShowStand()
        {
            string why = FieldsProblem(false, 0, out _, out _);
            if (why.Length > 0 || makingPages)
            {
                if (why.Length > 0) Say(why, UiTone.Caution);
                return;
            }
            upPair = 0;
            frontPair = 1;
            gripsClear = editing != null ? editing.grips_clear : RealObjectRegistry.GripsClear;   // as last set for it
            LayGrips();
            standAsked = true;
            LayStand();
            ShowStage(2);
        }

        void PickUp(int pair)
        {
            upPair = Mathf.Clamp(pair, 0, 2);
            if (frontPair == upPair) frontPair = RealObjectRegistry.FrontPairs(upPair)[0];
            LayStand();
        }

        void PickFront(int k)
        {
            frontPair = RealObjectRegistry.FrontPairs(upPair)[Mathf.Clamp(k, 0, 1)];
            LayStand();
        }

        public string StandWords => standLine != null ? standLine.text : "";

        void LayStand()
        {
            FieldsProblem(false, 0, out var size, out _);
            for (int i = 0; i < 3; i++) Pick(upButtons[i], RealObjectRegistry.PairSize(size, i), i == upPair);
            var fronts = RealObjectRegistry.FrontPairs(upPair);
            for (int i = 0; i < 2; i++) Pick(frontButtons[i], RealObjectRegistry.PairSize(size, fronts[i]), fronts[i] == frontPair);
            var stood = RealObjectRegistry.Stood(size, upPair, frontPair);
            standLine.text = RealObjectRegistry.StandLine(stood);
            DrawStand(stood);
        }

        // The object standing so, drawn from the front and a little above its right
        void DrawStand(Vector3 stood)
        {
            standDrawing.Clear();
            float w = Mathf.Max(stood.x, 0.01f), h = Mathf.Max(stood.y, 0.01f), d = Mathf.Max(stood.z, 0.01f);
            const float slantX = 0.5f, slantY = 0.32f;
            float k = Mathf.Min((InW - 140f) / (w + d * slantX), (StandH - 8f) / (h + d * slantY));
            float fw = w * k, fh = h * k, dx = d * k * slantX, dy = d * k * slantY;
            float ox = (InW - (fw + dx)) / 2f, oy = (StandH - (fh + dy)) / 2f + dy;
            Vector2 a = new Vector2(ox, oy), b = new Vector2(ox + fw, oy), c = new Vector2(ox + fw, oy + fh), e = new Vector2(ox, oy + fh);
            var off = new Vector2(dx, -dy);
            void Quad(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Color col)
            {
                standDrawing.Triangle(p0, p1, p2, col);
                standDrawing.Triangle(p0, p2, p3, col);
            }
            Quad(a, b, b + off, a + off, UiKit.AccentSoft);
            Quad(b, b + off, c + off, c, UiKit.Inset);
            Quad(a, b, c, e, UiKit.Surface2);
            var edges = new[] { (a, b), (b, c), (c, e), (e, a), (a, a + off), (b, b + off), (c, c + off), (a + off, b + off), (b + off, c + off) };
            foreach (var (p0, p1) in edges) standDrawing.Line(p0, p1, 1.5f, UiKit.LineStrong);
            standDrawing.Commit();
            PlaceStandLabel(0, (a + b) / 2f + off / 2f, fw > 40f && dy > 14f);
            PlaceStandLabel(1, (a + c) / 2f, fw > 44f && fh > 18f);
            PlaceStandLabel(2, (b + c) / 2f + off / 2f, dx > Mathf.Ceil(Measure("Right side", 12f, true).x) + 6f && fh > 18f);
        }

        void PlaceStandLabel(int i, Vector2 centre, bool show)
        {
            var t = standLabels[i];
            t.gameObject.SetActive(show);
            if (!show) return;
            float w = Mathf.Ceil(Measure(t.text, 12f, true).x) + 4f;
            t.rectTransform.sizeDelta = new Vector2(w, 16f);
            t.rectTransform.anchoredPosition = new Vector2(In + centre.x - w / 2f, -(StandY + centre.y - 8f));
        }

        void LayGrips()
        {
            gripsTrack.color = gripsClear ? UiKit.Accent : UiKit.LineStrong;
            gripsKnob.color = gripsClear ? UiKit.AccentInk : UiKit.Muted;
            UiKit.Place(gripsKnob.rectTransform, new Vector2(gripsClear ? InW - 18f : InW - 34f, 10f), new Vector2(16f, 16f));
            gripsNote.text = gripsClear ? "Markers stay off where the hands hold it." : "Markers may go where the hands hold it.";
        }

        // The pages' answer
        void TakePages()
        {
            var r = pagesAnswer;
            if (!makingPages || r == null) return;
            pagesAnswer = null;
            makingPages = false;
            if (!r.ok || editing == null)
            {
                Say(string.IsNullOrEmpty(r.message) ? "The pages could not be made." : r.message.Split('.')[0] + ".", UiTone.Caution);
                return;
            }
            var spec = ObjectStore.Load().objects.FirstOrDefault(o => o.id == editing.id) ?? editing;
            RealObjectRegistry.TakeStood(spec, r);
            spec.planned = r.markers ?? new List<ObjectMarker>();
            spec.prints = r.folder ?? "";
            try
            {
                ObjectStore.Put(spec);
                ObjectService.Reload();
                wroteThisVisit = true;
                pagesThisVisit = true;
            }
            catch (System.Exception e)
            {
                Say("Not saved: " + e.Message, UiTone.Caution);
                return;
            }
            editing = spec.Copy();
            Fill(editing);
            upPair = 0;
            frontPair = 1;
            standAsked = false;
            pages = r;
            ShowPages(r);
            ShowStage(2);
            Say(r.pages == 1 ? "1 page made." : $"{r.pages} pages made.", UiTone.Safe);
        }

        void Register()
        {
            var seenIds = new HashSet<int>(ObjectService.SeenRecently().Select(s => s.id));
            bool reg = EditingRegistered;
            int seenCount = FitCodes().Count(seenIds.Contains);
            string why = FieldsProblem(!reg || HasPlanned, seenCount, out var size, out var kg);
            if (why.Length > 0)
            {
                Say(why, UiTone.Caution);
                return;
            }
            if (seenCount == 0)
            {
                Say("No marker is read yet: show it to the cameras.", UiTone.Caution);
                return;
            }
            refitted = false;
            wasRegistered = reg;
            reviewing = false;
            Registration?.Cancel();
            if (HasPlanned)
            {
                var fresh = FileSpec() ?? editing;
                Registration = RealObjectRegistration.Edit(fresh);
                Registration.Describe(nameField.text, size, kg);
                Registration.UsePlanned();
            }
            else if (reg)
            {
                Registration = RealObjectRegistration.Edit(FileSpec() ?? editing);
                Registration.Describe(nameField.text, size, kg);
            }
            else
            {
                Registration = RealObjectRegistration.Begin(RealObjectRegistry.KindFromName(nameField.text), nameField.text, size, kg);
                if (!string.IsNullOrEmpty(replaceRemoved)) Registration.ReplaceRemoved(replaceRemoved);
                var codes = new HashSet<int>(freeInView);
                if (!Registration.UseSeen(ObjectService.SeenRecently().Where(s => codes.Contains(s.id)).ToList()))
                {
                    Say("No marker is read yet: show it to the cameras.", UiTone.Caution);
                    Registration = null;
                    return;
                }
            }
            Registration.StartFit();
            nextRead = 0f;
        }

        void FitAgain()
        {
            if (Busy || makingPages) return;
            var file = FileSpec();
            if (file == null) return;
            FieldsProblem(false, 0, out var size, out var kg);
            refitted = false;
            wasRegistered = true;
            Registration?.Cancel();
            Registration = RealObjectRegistration.Edit(file);
            Registration.Describe(nameField.text, file.Size, kg);
            Registration.StartFit();
            nextRead = 0f;
        }

        // The fit's answer
        void AfterFit()
        {
            var reg = Registration;
            if (reg == null) return;
            if (!refitted && reg.UseMeasuredSizes())
            {
                refitted = true;
                reg.StartFit();
                return;
            }
            if (reg.Fitted && reg.Unplaced.Count > 0)
            {
                reviewing = true;
                ShowStage(3);
                int n = reg.Unplaced.Count;
                Say($"{n} marker{(n == 1 ? " is" : "s are")} not fitted: fit {(n == 1 ? "it" : "them")} or skip {(n == 1 ? "it" : "them")}.", UiTone.Caution);
                return;
            }
            if (reg.Fitted && reg.Finish()) FinishFit(reg);
            else
            {
                string why = RealObjectRegistry.FitLine(reg.LastFit);
                Debug.Log("[XRE] Not registered: " + reg.Status);
                reg.Cancel();
                Registration = null;
                Say(why, UiTone.Caution);
            }
        }

        void SkipUnplaced()
        {
            var reg = Registration;
            if (reg == null || !reviewing || Busy) return;
            var skipped = reg.Unplaced;
            reg.Skip(skipped);
            reviewing = false;
            if (reg.Finish())
            {
                FinishFit(reg);
                Say(message + " Skipped: " + JoinCodes(skipped) + ".", UiTone.Safe);
            }
            else
            {
                Say(reg.Status, UiTone.Caution);
                reg.Cancel();
                Registration = null;
            }
        }

        void FinishFit(RealObjectRegistration reg)
        {
            reviewing = false;
            {
                if (snapshot == null && newId == null)
                {
                    if (reg.Earlier != null) snapshot = reg.Earlier.Copy();
                    else newId = reg.Draft.id;
                }
                wroteThisVisit = true;
                fitThisVisit = true;
                lastFit = reg.LastFit;
                editing = reg.Draft.Copy();
                pages = null;
                Registration = null;
                Fill(editing);
                string text = editing.name + (wasRegistered ? " is saved." : " is registered.");
                if (reg.Replaced.Count > 0) text += " Take off " + RealObjectRegistry.Codes(reg.Replaced).ToLowerInvariant() + ".";
                ShowStage(3);
                Say(text, UiTone.Safe);
            }
        }

        void Say(string text, UiTone tone)
        {
            message = text ?? "";
            messageTone = tone;
            messageStage = stage;
            messageUntil = Time.unscaledTime + 8f;
            nextRead = 0f;
        }
    }
}
