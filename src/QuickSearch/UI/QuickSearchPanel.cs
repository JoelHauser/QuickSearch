using Il2CppInterop.Runtime;
using System;
using SPTushonka.Reflection.Il2Cpp;
using System.Collections.Generic;
using EFT;
using EFT.InventoryLogic;
using JsonType;
using EFT.UI;
using EFT.UI.DragAndDrop;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace QuickSearch.UI
{
    /// <summary>
    /// The compact loot panel beside the crosshair. Built in code from plain uGUI pieces, with the
    /// game's own font and item icons at runtime; no game asset is copied or shipped.
    ///
    /// Look: a dark charcoal plate with a 1-unit olive-grey frame, square corners, off-white text,
    /// muted status colours, one restrained selection bar. Nothing glows, nothing is rounded.
    ///
    /// Cost: no layout groups (every row is placed by hand), rows are pooled and reused, the
    /// list is only re-laid when the session reports a change, and Tick only moves things while
    /// something is still moving or a search is running.
    /// </summary>
    internal sealed class QuickSearchPanel : MonoBehaviour
    {
        public QuickSearchPanel(System.IntPtr pointer) : base(pointer) { }

        // ---- palette ------------------------------------------------------------------
        private static readonly Color Plate = new Color { r = 0.071f, g = 0.075f, b = 0.068f, a = 1f };
        private static readonly Color Rule = new Color { r = 1f, g = 1f, b = 1f, a = 0.07f };
        private static readonly Color TitleColor = new Color { r = 0.87f, g = 0.86f, b = 0.81f, a = 1f };
        private static readonly Color TextColor = new Color { r = 0.80f, g = 0.79f, b = 0.74f, a = 1f };
        private static readonly Color DimText = new Color { r = 0.55f, g = 0.56f, b = 0.51f, a = 1f };
        private static readonly Color HeadingText = new Color { r = 0.66f, g = 0.66f, b = 0.60f, a = 1f };
        private static readonly Color SelectFill = new Color { r = 0.34f, g = 0.35f, b = 0.30f, a = 0.45f };
        private static readonly Color SelectMark = new Color { r = 0.86f, g = 0.84f, b = 0.75f, a = 0.95f };
        /// <summary>No box behind icons: each icon floats on its own row, clear of the next.</summary>
        private static readonly Color IconBack = new Color { r = 1f, g = 1f, b = 1f, a = 0f };
        /// <summary>An item not searched yet: the game's grid shows only a grey block of its size.</summary>
        private static readonly Color UnknownBlock = new Color { r = 0.44f, g = 0.45f, b = 0.42f, a = 0.55f };
        /// <summary>Where a found item's row starts fading up from, so the reveal reads.</summary>
        private const float RevealFrom = 0.2f;
        // Grid style: the loot screen's look, a dark cell field with faint cell lines.
        private static readonly Color CellField = new Color { r = 0.05f, g = 0.055f, b = 0.055f, a = 0.6f };
        private static readonly Color CellLine = new Color { r = 1f, g = 1f, b = 1f, a = 0.09f };
        private static readonly Color FrameColor = new Color { r = 0.86f, g = 0.84f, b = 0.75f, a = 0.95f };
        /// <summary>The game's grid item views tint the item's background colour to this alpha.</summary>
        private const float ItemTintAlpha = 0.3019608f;
        /// <summary>Close to the loot screen's own cells at the default card size.</summary>
        private const float MaxCell = 52f;
        private const float MinCell = 14f;

        /// <summary>One container's cells are at least this big where the screen has room: the card gets wider for it.</summary>
        private const float GoodCell = 48f;
        private const float GridGap = 6f;
        /// <summary>The game's background for an unexamined item (Color32 0, 0, 0, 100).</summary>
        private static readonly Color UnexaminedTint = new Color { r = 0f, g = 0f, b = 0f, a = 100f / 255f };
        private static readonly Color Searching = new Color { r = 0.80f, g = 0.75f, b = 0.56f, a = 1f };
        private static readonly Color Searched = new Color { r = 0.62f, g = 0.67f, b = 0.53f, a = 1f };
        private static readonly Color Partly = new Color { r = 0.76f, g = 0.68f, b = 0.50f, a = 1f };
        private static readonly Color Bar = new Color { r = 0.78f, g = 0.76f, b = 0.66f, a = 0.85f };

        // ---- geometry (UI units before the scale setting) --------------------------------
        private const float Width = 304f;

        /// <summary>The widest the card gets for a cabinet's row of drawers; more than fit in that are drawn smaller.</summary>
        private const float MaxWidth = 560f;
        private const float Pad = 10f;
        private const float HeaderHeight = 34f;
        private const float ItemHeight = 30f;
        private const float HeadingHeight = 22f;
        private const float PendingHeight = 20f;
        private const float EmptyHeight = 26f;
        /// <summary>The hints area: two lines of hints with padding above and below.</summary>
        private const float FooterHeight = 42f;
        private const float HintsPad = 7f;
        private const float IconWidth = 40f;
        private const float IconHeight = 24f;

        // ---- timing -----------------------------------------------------------------------
        private const float FadeSpeed = 12f;
        private const float MoveSpeed = 18f;
        private const float AppearOffset = 6f;

        private sealed class RowView
        {
            public GameObject Root;
            public RectTransform Rect;
            public CanvasGroup Group;
            public Image IconBack;
            public Image Icon;
            public TextMeshProUGUI Left;
            public TextMeshProUGUI Right;
            public Image Underline;

            public PanelRow.RowKind Kind;
            public object Key;
            public Item Item;
            public float Height;
            public float Y;
            public float TargetY;
            public float Alpha;
            public bool Removing;

            public ItemIcon BoundIcon;
            public Action UnbindIcon;

            /// <summary>Grid style: left edge and width inside the card; Width 0 means a full-width line.</summary>
            public float X;
            public float Width;

            /// <summary>Grid rows only: the cells' backing and lines, made on first use.</summary>
            public Image GridBack;

            /// <summary>The game's own unsearched-item look, copied from its grid item template; made on first use.</summary>
            public GameObject Unsearched;

            /// <summary>Picked up by the mouse: drawn dimmed until dropped.</summary>
            public bool Dragged;

            /// <summary>Drawn as its kind already (heading: in this mode, text and state; host: this view): nothing to draw again.</summary>
            public bool Drawn;
            public bool Tiled;
            public string State;
            public RectTransform Host;
            public readonly List<Image> Lines = new List<Image>();
        }

        private RectTransform _rect;
        private CanvasGroup _group;
        private Image _plate;
        private TextMeshProUGUI _title;
        private TextMeshProUGUI _status;
        private RectTransform _barTrack;
        private RectTransform _barSegment;
        private RectTransform _viewport;
        private RectTransform _content;
        private RectTransform _selection;
        private TextMeshProUGUI _hints;
        private Image _footerRule;
        private TMP_FontAsset _font;

        private readonly Dictionary<object, RowView> _active = new Dictionary<object, RowView>();
        private readonly List<RowView> _removing = new List<RowView>();
        private readonly Stack<RowView> _pool = new Stack<RowView>();
        private readonly List<RowView> _order = new List<RowView>();

        private const float FollowSpeed = 16f;
        private const float FloatPeriod = 3.2f;
        private const float FloatHeight = 2f;
        private float _visibility;
        private bool _wasInView;
        private static Material _shadowMaterial;
        private CardAnchor _anchor;
        private bool _placed;

        /// <summary>This card has had its first rows; until then (the game's views are being made) it stays invisible.</summary>
        private bool _filled;
        private Vector2 _position;
        private float _scale = 1f;
        private float _alpha;
        private float _targetAlpha;
        private bool _searching;
        private int _selectedIndex = -1;
        private float _selectionY;
        private float _selectionTargetY;
        private float _selectionX;
        private float _selectionTargetX;
        private bool _selectionVisible;
        private float _scroll;
        private float _targetScroll;
        private float _contentHeight;
        private float _viewportHeight;
        private float _barPhase;
        private bool _moving;
        private float _cell;
        private RectTransform _frame;
        private Image _takeAllBack;
        private TextMeshProUGUI _takeAllText;
        private Image _takeAllFill;
        private float _fillShown = -1f;
        private bool _fillBright;
        private static readonly Color TakeAllCharge = new Color { r = 0.86f, g = 0.84f, b = 0.75f, a = 0.16f };
        private static readonly Color TakeAllProgress = new Color { r = 0.62f, g = 0.67f, b = 0.53f, a = 0.55f };
        private bool _takeAllShown;
        private bool _takeAllHover;
        private RectTransform _pointer;
        private Vector2 _pointerAt;
        private Canvas _rootCanvas;
        private readonly HashSet<object> _keep = new HashSet<object>();
        /// <summary>The TAKE ALL bar and the space around it: a gap under the grid, the bar, a gap above the hints' rule.</summary>
        private const float TakeAllBar = 20f;
        private const float TakeAllAbove = 8f;
        private const float TakeAllBelow = 10f;
        private const float TakeAllHeight = TakeAllAbove + TakeAllBar + TakeAllBelow;
        private static readonly Color TakeAllIdle = new Color { r = 1f, g = 1f, b = 1f, a = 0.07f };
        private static readonly Color TakeAllLit = new Color { r = 0.86f, g = 0.84f, b = 0.75f, a = 0.28f };

        public static QuickSearchPanel Create(Transform parent, TMP_FontAsset font)
        {
            if (parent == null)
            {
                parent = FallbackCanvas();
            }
            var root = Il2CppCompat.NewObject("QuickSearchPanel", Il2CppType.Of<RectTransform>(), Il2CppType.Of<CanvasGroup>());
            root.transform.SetParent(parent, false);
            // Its own canvas: the card moves a little every frame (it hangs in the world and floats),
            // and a nested canvas keeps that from making Unity re-batch the game's whole HUD canvas.
            root.AddComponent<Canvas>();
            // The loot screen style hosts the game's item views: the cursor reaches them through this.
            root.AddComponent<GraphicRaycaster>();
            QuickSearchPanel panel = root.AddComponent<QuickSearchPanel>();
            panel.Build(font != null ? font : TMP_Settings.defaultFontAsset);
            root.SetActive(false);
            return panel;
        }

        private static Transform FallbackCanvas()
        {
            var go = Il2CppCompat.NewObject("QuickSearchCanvas", Il2CppType.Of<RectTransform>(), Il2CppType.Of<Canvas>(), Il2CppType.Of<CanvasScaler>());
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2 { x = 1920f, y = 1080f };
            scaler.matchWidthOrHeight = 1f;
            return go.transform;
        }

        // ------------------------------------------------------------------ building

        private void Build(TMP_FontAsset font)
        {
            _font = font;
            _rect = transform.Cast<RectTransform>();
            _rect.anchorMin = _rect.anchorMax = new Vector2 { x = 0.5f, y = 0.5f };
            _rect.pivot = new Vector2 { x = 0f, y = 0.5f };
            _rect.sizeDelta = new Vector2 { x = Width, y = 120f };
            _group = GetComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _group.alpha = 0f;

            _plate = Fill(transform, "Plate", Plate);
            Stretch(_plate.rectTransform, 0f, 0f, 0f, 0f);

            _title = Text(transform, "Title", 14f, TitleColor, TextAlignmentOptions.MidlineLeft);
            _title.characterSpacing = 2f;
            _title.fontStyle = FontStyles.Bold;
            TopRow(_title.rectTransform, Pad, Pad + 96f, 8f, 18f);

            _status = Text(transform, "Status", 10f, DimText, TextAlignmentOptions.MidlineRight);
            _status.characterSpacing = 1.5f;
            TopRow(_status.rectTransform, Width - Pad - 110f, Pad, 9f, 16f);

            Image track = Fill(transform, "Track", Rule);
            _barTrack = track.rectTransform;
            // The moving segment enters and leaves past the line's ends: clip it to the line so it
            // never shows outside the card.
            track.gameObject.AddComponent<RectMask2D>();
            TopRow(_barTrack, Pad, Pad, HeaderHeight - 5f, 1f);
            Image segment = Fill(_barTrack, "Segment", Bar);
            _barSegment = segment.rectTransform;
            _barSegment.anchorMin = new Vector2 { x = 0f, y = 0f };
            _barSegment.anchorMax = new Vector2 { x = 0f, y = 1f };
            _barSegment.pivot = new Vector2 { x = 0f, y = 0.5f };
            _barSegment.sizeDelta = new Vector2 { x = 56f, y = 0f };
            segment.gameObject.SetActive(false);

            var viewport = Il2CppCompat.NewObject("Viewport", Il2CppType.Of<RectTransform>(), Il2CppType.Of<RectMask2D>());
            viewport.transform.SetParent(transform, false);
            _viewport = viewport.transform.Cast<RectTransform>();
            _viewport.anchorMin = new Vector2 { x = 0f, y = 1f };
            _viewport.anchorMax = new Vector2 { x = 1f, y = 1f };
            _viewport.pivot = new Vector2 { x = 0.5f, y = 1f };
            _viewport.anchoredPosition = new Vector2 { x = 0f, y = -HeaderHeight };
            _viewport.sizeDelta = new Vector2 { x = 0f, y = 0f };

            var content = Il2CppCompat.NewRect("Content");
            content.transform.SetParent(_viewport, false);
            _content = content.transform.Cast<RectTransform>();
            _content.anchorMin = new Vector2 { x = 0f, y = 1f };
            _content.anchorMax = new Vector2 { x = 1f, y = 1f };
            _content.pivot = new Vector2 { x = 0.5f, y = 1f };
            _content.sizeDelta = UMath.Vector2Zero;

            Image selection = Fill(_content, "Selection", SelectFill);
            _selection = selection.rectTransform;
            _selection.anchorMin = new Vector2 { x = 0f, y = 1f };
            _selection.anchorMax = new Vector2 { x = 1f, y = 1f };
            _selection.pivot = new Vector2 { x = 0.5f, y = 1f };
            _selection.sizeDelta = new Vector2 { x = -2f, y = ItemHeight };
            Image mark = Fill(_selection, "Mark", SelectMark);
            mark.rectTransform.anchorMin = new Vector2 { x = 0f, y = 0f };
            mark.rectTransform.anchorMax = new Vector2 { x = 0f, y = 1f };
            mark.rectTransform.pivot = new Vector2 { x = 0f, y = 0.5f };
            mark.rectTransform.sizeDelta = new Vector2 { x = 2f, y = 0f };
            selection.gameObject.SetActive(false);

            // Grid style selection: an outline around the item's cells, drawn over the items.
            var frame = Il2CppCompat.NewRect("Frame");
            frame.transform.SetParent(_content, false);
            _frame = frame.transform.Cast<RectTransform>();
            _frame.anchorMin = _frame.anchorMax = new Vector2 { x = 0f, y = 1f };
            _frame.pivot = new Vector2 { x = 0f, y = 1f };
            Edge(_frame, new Vector2 { x = 0f, y = 1f }, new Vector2 { x = 1f, y = 1f }, new Vector2 { x = 0f, y = 1.5f });
            Edge(_frame, new Vector2 { x = 0f, y = 0f }, new Vector2 { x = 1f, y = 0f }, new Vector2 { x = 0f, y = 1.5f });
            Edge(_frame, new Vector2 { x = 0f, y = 0f }, new Vector2 { x = 0f, y = 1f }, new Vector2 { x = 1.5f, y = 0f });
            Edge(_frame, new Vector2 { x = 1f, y = 0f }, new Vector2 { x = 1f, y = 1f }, new Vector2 { x = 1.5f, y = 0f });
            frame.SetActive(false);

            _footerRule = Fill(transform, "FooterRule", Rule);
            _footerRule.rectTransform.anchorMin = new Vector2 { x = 0f, y = 0f };
            _footerRule.rectTransform.anchorMax = new Vector2 { x = 1f, y = 0f };
            _footerRule.rectTransform.pivot = new Vector2 { x = 0.5f, y = 0f };
            _footerRule.rectTransform.sizeDelta = new Vector2 { x = -2f * Pad, y = 1f };
            _footerRule.rectTransform.anchoredPosition = new Vector2 { x = 0f, y = FooterHeight };

            _hints = Text(transform, "Hints", 9f, DimText, TextAlignmentOptions.MidlineLeft);
            _hints.lineSpacing = 12f;
            _hints.richText = true;
            _hints.rectTransform.anchorMin = new Vector2 { x = 0f, y = 0f };
            _hints.rectTransform.anchorMax = new Vector2 { x = 1f, y = 0f };
            _hints.rectTransform.pivot = new Vector2 { x = 0.5f, y = 0f };
            _hints.rectTransform.sizeDelta = new Vector2 { x = -2f * Pad, y = FooterHeight - 2f * HintsPad };
            _hints.rectTransform.anchoredPosition = new Vector2 { x = 0f, y = HintsPad };
            _hints.enableWordWrapping = true;
            _hints.alignment = TextAlignmentOptions.Center;
            _hints.overflowMode = TextOverflowModes.Truncate;

            // TAKE ALL: a quiet bar above the hints, pressed with the pointer (or by holding interact).
            _takeAllBack = Fill(transform, "TakeAll", TakeAllIdle);
            RectTransform take = _takeAllBack.rectTransform;
            take.anchorMin = new Vector2 { x = 0f, y = 0f };
            take.anchorMax = new Vector2 { x = 1f, y = 0f };
            take.pivot = new Vector2 { x = 0.5f, y = 0f };
            take.sizeDelta = new Vector2 { x = -2f * Pad, y = TakeAllBar };
            // The bar fills: dimly while interact is held towards take all, brightly as items are taken.
            _takeAllFill = Fill(take, "Fill", TakeAllCharge);
            RectTransform fill = _takeAllFill.rectTransform;
            fill.anchorMin = new Vector2 { x = 0f, y = 0f };
            fill.anchorMax = new Vector2 { x = 0f, y = 1f };
            fill.pivot = new Vector2 { x = 0f, y = 0.5f };
            fill.offsetMin = UMath.Vector2Zero;
            fill.offsetMax = UMath.Vector2Zero;
            _takeAllText = Text(take, "Label", 9.5f, TitleColor, TextAlignmentOptions.Center);
            _takeAllText.characterSpacing = 2f;
            _takeAllText.fontStyle = FontStyles.Bold;
            Stretch(_takeAllText.rectTransform, 0f, 0f, 0f, 0f);
            _takeAllBack.gameObject.SetActive(false);

            // The mouse pointer: a small light diamond, drawn over everything on the card.
            Image pointer = Fill(transform, "Pointer", FrameColor);
            _pointer = pointer.rectTransform;
            _pointer.anchorMin = _pointer.anchorMax = new Vector2 { x = 0f, y = 0.5f };
            _pointer.pivot = new Vector2 { x = 0.5f, y = 0.5f };
            _pointer.sizeDelta = new Vector2 { x = 7f, y = 7f };
            _pointer.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Image pointerCore = Fill(_pointer, "Core", new Color { r = 0f, g = 0f, b = 0f, a = 0.8f });
            Stretch(pointerCore.rectTransform, 2f, 2f, 2f, 2f);
            pointer.gameObject.SetActive(false);
        }

        private static void Edge(RectTransform parent, Vector2 min, Vector2 max, Vector2 size)
        {
            Image edge = Fill(parent, "Edge", FrameColor);
            RectTransform rect = edge.rectTransform;
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.pivot = new Vector2 { x = 0.5f, y = 0.5f };
            rect.sizeDelta = size;
            rect.anchoredPosition = UMath.Vector2Zero;
        }

        private static Image Fill(Transform parent, string name, Color color)
        {
            var go = Il2CppCompat.NewObject(name, Il2CppType.Of<RectTransform>(), Il2CppType.Of<Image>());
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private TextMeshProUGUI Text(Transform parent, string name, float size, Color color, TextAlignmentOptions alignment)
        {
            var go = Il2CppCompat.NewObject(name, Il2CppType.Of<RectTransform>(), Il2CppType.Of<TextMeshProUGUI>());
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<TextMeshProUGUI>();
            if (_font != null)
            {
                text.font = _font;
            }
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            Material shadow = ShadowMaterial(_font);
            if (shadow != null)
            {
                text.fontSharedMaterial = shadow;
            }
            text.richText = false;
            return text;
        }

        private static void Stretch(RectTransform rect, float left, float right, float top, float bottom)
        {
            rect.anchorMin = UMath.Vector2Zero;
            rect.anchorMax = UMath.Vector2One;
            rect.offsetMin = new Vector2 { x = left, y = bottom };
            rect.offsetMax = new Vector2 { x = -right, y = -top };
        }

        /// <summary>A strip across the top area: inset from the left and right, at a depth from the top.</summary>
        private static void TopRow(RectTransform rect, float left, float right, float top, float height)
        {
            rect.anchorMin = new Vector2 { x = 0f, y = 1f };
            rect.anchorMax = new Vector2 { x = 1f, y = 1f };
            rect.pivot = new Vector2 { x = 0f, y = 1f };
            rect.offsetMin = new Vector2 { x = left, y = -top - height };
            rect.offsetMax = new Vector2 { x = -right, y = -top };
        }

        private RowView NewRow()
        {
            if (_pool.Count > 0)
            {
                RowView reused = _pool.Pop();
                reused.Root.SetActive(true);
                return reused;
            }

            var row = new RowView();
            row.Root = Il2CppCompat.NewObject("Row", Il2CppType.Of<RectTransform>(), Il2CppType.Of<CanvasGroup>());
            row.Root.transform.SetParent(_content, false);
            row.Rect = row.Root.transform.Cast<RectTransform>();
            row.Rect.anchorMin = new Vector2 { x = 0f, y = 1f };
            row.Rect.anchorMax = new Vector2 { x = 1f, y = 1f };
            row.Rect.pivot = new Vector2 { x = 0.5f, y = 1f };
            row.Group = row.Root.GetComponent<CanvasGroup>();
            row.Group.blocksRaycasts = false;
            row.Group.interactable = false;

            row.IconBack = Fill(row.Root.transform, "IconBack", IconBack);
            RectTransform back = row.IconBack.rectTransform;
            back.anchorMin = back.anchorMax = new Vector2 { x = 0f, y = 0.5f };
            back.pivot = new Vector2 { x = 0f, y = 0.5f };
            back.sizeDelta = new Vector2 { x = IconWidth, y = IconHeight };
            back.anchoredPosition = new Vector2 { x = Pad, y = 0f };

            row.Icon = Fill(row.IconBack.transform, "Icon", UMath.ColorWhite);
            row.Icon.preserveAspect = true;
            Stretch(row.Icon.rectTransform, 2f, 2f, 1f, 1f);

            row.Left = Text(row.Root.transform, "Left", 12f, TextColor, TextAlignmentOptions.MidlineLeft);
            row.Right = Text(row.Root.transform, "Right", 10.5f, DimText, TextAlignmentOptions.MidlineRight);

            row.Underline = Fill(row.Root.transform, "Rule", Rule);
            RectTransform rule = row.Underline.rectTransform;
            rule.anchorMin = new Vector2 { x = 0f, y = 0f };
            rule.anchorMax = new Vector2 { x = 1f, y = 0f };
            rule.pivot = new Vector2 { x = 0.5f, y = 0f };
            rule.sizeDelta = new Vector2 { x = -2f * Pad, y = 1f };
            rule.anchoredPosition = UMath.Vector2Zero;
            return row;
        }

        /// <summary>Rows built ahead of the first card, one per frame, so its opening doesn't build them all at once.</summary>
        private const int PrewarmRows = 24;

        /// <summary>Builds one pooled row. True once the pool is full. Called a frame at a time before any card opens.</summary>
        public bool PrewarmStep()
        {
            if (_pool.Count + _active.Count >= PrewarmRows)
            {
                return true;
            }
            RowView row = NewRow();
            Release(row);
            return false;
        }

        private void Release(RowView row)
        {
            UnbindIcon(row);
            ResetLayout(row);
            row.Dragged = false;
            row.Drawn = false;
            row.Host = null;
            row.State = null;
            row.Kind = PanelRow.RowKind.Empty;
            row.X = 0f;
            row.Width = 0f;
            row.Item = null;
            row.Key = null;
            row.Removing = false;
            row.Root.SetActive(false);
            _pool.Push(row);
        }

        // ------------------------------------------------------------------ session API

        public void Open(string title, string hints, CardAnchor anchor)
        {
            _anchor = anchor;
            _placed = false;
            _filled = false;
            _wasInView = false;
            _visibility = 1f;
            foreach (RowView row in _active.Values)
            {
                Release(row);
            }
            _active.Clear();
            foreach (RowView row in _removing)
            {
                Release(row);
            }
            _removing.Clear();
            _order.Clear();

            _title.text = title;
            _hints.text = hints ?? string.Empty;
            bool showHints = !string.IsNullOrEmpty(hints);
            _hints.gameObject.SetActive(showHints);
            _footerRule.gameObject.SetActive(showHints);
            _scroll = _targetScroll = 0f;
            _selectedIndex = -1;
            _selectionVisible = false;
            _selection.gameObject.SetActive(false);

            ApplyOpacity();
            _rect.SetAsLastSibling();

            gameObject.SetActive(true);
            _targetAlpha = 1f;
            if (!Settings.Transitions.Value)
            {
                _alpha = 1f;
            }
            _group.alpha = 0f;
            _moving = true;
        }

        public void Close(bool instant = false)
        {
            _targetAlpha = 0f;
            if (instant || !Settings.Transitions.Value)
            {
                _alpha = 0f;
                _group.alpha = 0f;
                Hide();
            }
            _moving = true;
        }

        public void SetRows(List<PanelRow> rows, int selectedIndex, string status, bool searching)
        {
            long started = FrameCost.Now();
            try
            {
                LayOut(rows, selectedIndex, status, searching);
            }
            finally
            {
                FrameCost.Rows += FrameCost.Now() - started;
            }
        }

        private void LayOut(List<PanelRow> rows, int selectedIndex, string status, bool searching)
        {
            if (!_filled)
            {
                // The card has its size only now: straight to its place, no slide.
                _filled = true;
                _placed = false;
            }
            _status.text = status;
            _status.color = status == "SEARCHING" ? Searching : status == "SEARCHED" ? Searched : Partly;
            _searching = searching;
            _barSegment.gameObject.SetActive(searching);

            // One cell size for every grid in the card, so a group's grids line up: the widest grid
            // fills the card's width, up to a comfortable cell.
            int widest = 0;
            int headings = 0;
            int hosts = 0;
            int grids = 0;
            int gridRows = 0;
            Vector2 hostMax = UMath.Vector2Zero;
            foreach (PanelRow model in rows)
            {
                if (model.Kind == PanelRow.RowKind.Host)
                {
                    hosts++;
                    hostMax = UMath.Max(hostMax, model.HostSize);
                }
                if (model.Kind == PanelRow.RowKind.Grid)
                {
                    widest = UMath.Max(widest, model.GridWidth);
                    grids++;
                    gridRows += model.GridHeight;
                }
                else if (model.Kind == PanelRow.RowKind.Heading)
                {
                    headings++;
                }
            }
            // A group in grid style (cabinet drawers, a pair of jackets): each container is a small
            // tile, its label above its grid, laid side by side and wrapping, like the furniture.
            _tileMode = headings > 1 && (widest > 0 || hosts > 0);
            // The game's views are drawn at their own size, scaled down to fit the card (never up).
            // In a group, small enough that cells match the Grid style's tiles and drawers sit side by side.
            float room = GridRoom();
            _hostScale = 1f;
            if (hosts > 0 && hostMax.x > 1f)
            {
                _hostScale = UMath.Min(_tileMode ? TileMaxCell / GameCell : 1f, (Width - 2f * Pad) / hostMax.x);
                if (hosts == 1 && hostMax.y > 1f)
                {
                    _hostScale = UMath.Min(_hostScale, UMath.Min(MaxHostHeight, room - 10f - GridGap) / hostMax.y);
                    if (!_tileMode)
                    {
                        // Ten cells across (an airdrop crate) came out half the usual size.
                        _hostScale = FitMath.GrownCell(GameCell * _hostScale, GoodCell, GameCell * (MaxWidth - 2f * Pad) / hostMax.x,
                            GameCell * (room - 10f - GridGap) / hostMax.y) / GameCell;
                    }
                }
            }
            float maxCell = _tileMode ? TileMaxCell : MaxCell;
            _cell = widest > 0 ? UMath.Clamp(UMath.Floor((Width - 2f * Pad) / widest), MinCell, maxCell) : 0f;
            if (_tileMode)
            {
                PlanTiles(rows);
                // Shown whole: a tall group is made smaller until all of it fits.
                for (int tries = 0; tries < 12 && (_tilesEnd + 8f > room || _tilesWidth + 2f * Pad > MaxWidth); tries++)
                {
                    _hostScale *= 0.92f;
                    _cell *= 0.92f;
                    PlanTiles(rows);
                }
            }
            if (!_tileMode && gridRows > 0)
            {
                float byHeight = (room - 10f - grids * GridGap) / gridRows;
                _cell = UMath.Min(_cell, UMath.Max(MinCell, byHeight));
                _cell = UMath.Floor(FitMath.GrownCell(_cell, GoodCell, (MaxWidth - 2f * Pad) / widest, byHeight));
            }
            float contents = _tileMode ? _tilesWidth : UMath.Max(hostMax.x * _hostScale, widest * _cell);
            _width = UMath.Max(Width, contents + 2f * Pad);

            bool transitions = Settings.Transitions.Value;
            HashSet<object> keep = _keep;
            keep.Clear();
            _order.Clear();
            float y = 4f;
            bool inGrid = false;
            float gridLeft = 0f;
            float gridTop = 0f;
            int tile = -1;
            int captions = 0;
            float tileGridY = 0f;
            float tilesBottom = 4f;
            for (int i = 0; i < rows.Count; i++)
            {
                PanelRow model = rows[i];
                keep.Add(model.Key);
                bool fresh = !_active.TryGetValue(model.Key, out RowView row);
                if (fresh)
                {
                    row = NewRow();
                    row.Key = model.Key;
                    _active[model.Key] = row;
                }

                bool placeInGrid = model.InGrid && inGrid;
                bool placed = false;
                if (_tileMode && model.Kind == PanelRow.RowKind.Caption && captions < _lineY.Count)
                {
                    inGrid = false;
                    row.X = tile + 1 < _tileX.Count ? _tileX[tile + 1] : Pad;
                    row.Width = _width - 2f * Pad;
                    row.Height = CaptionHeight;
                    row.TargetY = _lineY[captions++];
                    placed = true;
                }
                else if (_tileMode && model.Kind == PanelRow.RowKind.Heading)
                {
                    tile++;
                    inGrid = false;
                    row.X = _tileX[tile];
                    row.Width = _tileW[tile];
                    row.Height = TileHeading;
                    row.TargetY = _tileY[tile];
                    tileGridY = _tileY[tile] + TileHeading + 3f;
                    tilesBottom = UMath.Max(tilesBottom, _tileY[tile] + _tileH[tile]);
                    placed = true;
                }
                else if (model.Kind == PanelRow.RowKind.Host)
                {
                    inGrid = false;
                    float hw = model.HostSize.x * _hostScale;
                    float hh = model.HostSize.y * _hostScale;
                    if (_tileMode && tile >= 0)
                    {
                        row.X = _tileX[tile] + UMath.Round((_tileW[tile] - hw) * 0.5f);
                        row.TargetY = tileGridY;
                        tileGridY += hh + GridGap;
                    }
                    else
                    {
                        row.X = UMath.Round((_width - hw) * 0.5f);
                        row.TargetY = y + 2f;
                        y = row.TargetY + hh + GridGap;
                    }
                    row.Width = UMath.Max(1f, hw);
                    row.Height = UMath.Max(1f, hh);
                    placed = true;
                }
                else if (model.Kind == PanelRow.RowKind.Grid)
                {
                    inGrid = true;
                    if (_tileMode && tile >= 0)
                    {
                        gridLeft = _tileX[tile] + UMath.Round((_tileW[tile] - model.GridWidth * _cell) * 0.5f);
                        gridTop = tileGridY;
                        tileGridY += model.GridHeight * _cell + GridGap;
                    }
                    else
                    {
                        gridLeft = UMath.Round((_width - model.GridWidth * _cell) * 0.5f);
                        gridTop = y + 2f;
                        y = gridTop + model.GridHeight * _cell + GridGap;
                    }
                    row.X = gridLeft;
                    row.Width = model.GridWidth * _cell;
                    row.Height = model.GridHeight * _cell;
                    row.TargetY = gridTop;
                    placed = true;
                }
                else if (placeInGrid)
                {
                    int w = model.Rotated ? model.Cells.Y : model.Cells.X;
                    int h = model.Rotated ? model.Cells.X : model.Cells.Y;
                    row.X = gridLeft + model.X * _cell;
                    row.Width = UMath.Max(1, w) * _cell;
                    row.Height = UMath.Max(1, h) * _cell;
                    row.TargetY = gridTop + model.Y * _cell;
                    placed = true;
                }
                else
                {
                    if (model.Kind == PanelRow.RowKind.Heading)
                    {
                        inGrid = false;
                    }
                    row.X = 0f;
                    row.Width = 0f;
                }

                Configure(row, model, placeInGrid);

                if (!placed)
                {
                    if (_tileMode)
                    {
                        // A line after the tiles ("Nothing found"): below all of them.
                        y = UMath.Max(y, tilesBottom + 4f);
                    }
                    row.TargetY = y;
                    y += row.Height;
                }
                if (fresh)
                {
                    row.Y = transitions ? row.TargetY + AppearOffset : row.TargetY;
                    row.Alpha = transitions ? 0f : 1f;
                }
                row.Removing = false;
                _order.Add(row);
            }
            if (_tileMode)
            {
                y = UMath.Max(y, tilesBottom);
            }
            _contentHeight = y + 4f;

            // Cells behind items: grid rows go to the back of the list, in order.
            for (int i = _order.Count - 1; i >= 0; i--)
            {
                if (_order[i].Kind == PanelRow.RowKind.Grid)
                {
                    _order[i].Root.transform.SetAsFirstSibling();
                }
            }

            foreach (KeyValuePair<object, RowView> pair in _active)
            {
                if (!keep.Contains(pair.Key))
                {
                    pair.Value.Removing = true;
                    _removing.Add(pair.Value);
                }
            }
            foreach (RowView gone in _removing)
            {
                if (gone.Key != null && _active.TryGetValue(gone.Key, out RowView current) && current == gone)
                {
                    _active.Remove(gone.Key);
                }
                if (!transitions)
                {
                    gone.Alpha = 0f;
                }
            }

            int maxRows = Settings.MaxRows.Value;
            _viewportHeight = FitMath.Viewport(_contentHeight, hosts > 0 || grids > 0, room, maxRows * ItemHeight + 8f);
            float footer = string.IsNullOrEmpty(_hints.text) || !_hints.gameObject.activeSelf ? 0f : FooterHeight;
            _viewport.sizeDelta = new Vector2 { x = 0f, y = _viewportHeight };
            _rect.sizeDelta = new Vector2 { x = _width, y = HeaderHeight + _viewportHeight + TakeAllSpace + footer + 2f };
            LayoutTakeAll(footer);

            SetSelection(selectedIndex);
            if (!transitions)
            {
                Snap();
            }
            if (!_placed)
            {
                // First layout of this opening: straight to the right spot, no slide in from the last one.
                PlaceOnScreen();
            }
            _moving = true;
        }

        // ---- group tiles (grid style, more than one container) ----------------------------
        private const float TileMaxCell = 40f;
        /// <summary>The game's grid cell, in its own units (63 per cell including the border).</summary>
        private const float GameCell = 63f;
        private const float TileHeading = 16f;
        private const float TileGapX = 16f;
        private const float TileGapY = 12f;
        private bool _tileMode;
        private float _hostScale = 1f;

        /// <summary>The card's width now: <see cref="Width"/>, or wider for a cabinet's row of drawers.</summary>
        private float _width = Width;
        private float _tilesWidth;
        private readonly List<int> _tileLine = new List<int>();
        private readonly List<float> _lineY = new List<float>();
        private const float CaptionHeight = 16f;
        /// <summary>A single hosted view is scaled down to stay under this height.</summary>
        private const float MaxHostHeight = 460f;

        /// <summary>Where the session parents a game view before its row takes it.</summary>
        public Transform HostParent => _content;

        /// <summary>The card takes clicks only while the cursor is up (loot screen style).</summary>
        public void SetInteractive(bool interactive)
        {
            // The HUD the card sits on takes no clicks; the card must not inherit that.
            _group.ignoreParentGroups = interactive;
            _group.blocksRaycasts = interactive;
            _group.interactable = interactive;
        }
        private readonly List<float> _tileX = new List<float>();
        private readonly List<float> _tileY = new List<float>();
        private readonly List<float> _tileW = new List<float>();
        private readonly List<float> _tileH = new List<float>();

        /// <summary>
        /// Where each container's tile goes: its width is its widest grid, its height its label and
        /// grids; where they go is <see cref="TileMath"/>'s.
        /// </summary>
        private void PlanTiles(List<PanelRow> rows)
        {
            _tileX.Clear();
            _tileY.Clear();
            _tileW.Clear();
            _tileH.Clear();
            _tileLine.Clear();
            float caption = 0f;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Kind != PanelRow.RowKind.Heading)
                {
                    if (rows[i].Kind == PanelRow.RowKind.Caption)
                    {
                        caption = CaptionHeight + 2f;
                    }
                    continue;
                }
                float w = 0f;
                float h = TileHeading + 3f;
                int grids = 0;
                for (int j = i + 1; j < rows.Count && rows[j].Kind != PanelRow.RowKind.Heading; j++)
                {
                    if (rows[j].Kind == PanelRow.RowKind.Grid)
                    {
                        w = UMath.Max(w, rows[j].GridWidth * _cell);
                        h += rows[j].GridHeight * _cell + (grids > 0 ? GridGap : 0f);
                        grids++;
                    }
                    else if (rows[j].Kind == PanelRow.RowKind.Host)
                    {
                        w = UMath.Max(w, rows[j].HostSize.x * _hostScale);
                        h += rows[j].HostSize.y * _hostScale + (grids > 0 ? GridGap : 0f);
                        grids++;
                    }
                }
                // Never narrower than three cells: a two-cell drawer's heading was cut to "DRAW...".
                _tileW.Add(UMath.Max(w, 3f * (_cell > 0f ? _cell : GameCell * _hostScale)));
                _tileH.Add(h);
                _tileLine.Add(rows[i].Line);
                _tileX.Add(0f);
                _tileY.Add(0f);
            }

            _tilesWidth = TileMath.Place(_tileW, _tileH, _tileLine, Width - 2f * Pad, Pad, 4f, TileGapX, TileGapY, caption,
                _tileX, _tileY, _lineY, out _tilesEnd);
        }

        /// <summary>Where the last line of tiles ends.</summary>
        private float _tilesEnd;

        /// <summary>The most height the grids can have with the whole card (at its largest) on screen.</summary>
        private float GridRoom()
        {
            RectTransform parent = _rect.parent?.TryCast<RectTransform>();
            return FitMath.GridRoom(parent != null ? parent.rect.height : 0f, Settings.CardScale * 1.1f,
                HeaderHeight + TakeAllHeight + FooterHeight + 2f);
        }

        public void SetSelection(int index, bool instant = false)
        {
            _selectedIndex = index;
            _selectionVisible = index >= 0 && index < _order.Count && _order[index].Kind == PanelRow.RowKind.Item;
            if (!_selectionVisible)
            {
                _selection.gameObject.SetActive(false);
                if (!_lootTargetSet)
                {
                    // Else the frame is round one of the game's item views, and SetLootTarget's to hide.
                    _frame.gameObject.SetActive(false);
                }
                return;
            }
            RowView row = _order[index];
            bool framed = row.Width > 0f;
            RectTransform marker = framed ? _frame : _selection;
            bool wasHidden = !marker.gameObject.activeSelf;
            _selectionTargetY = row.TargetY;
            _selectionTargetX = row.X;
            if (wasHidden || instant || !Settings.Transitions.Value)
            {
                _selectionY = _selectionTargetY;
                _selectionX = _selectionTargetX;
            }
            _selection.gameObject.SetActive(!framed);
            _frame.gameObject.SetActive(framed);
            if (framed)
            {
                // In a grid: an outline around the item's cells, on top of the items.
                _frame.sizeDelta = new Vector2 { x = row.Width, y = row.Height };
                _frame.anchoredPosition = new Vector2 { x = _selectionX, y = -_selectionY };
                _frame.SetAsLastSibling();
            }
            else
            {
                _selection.SetAsFirstSibling();
            }

            // Keep the selected row, and the heading just above it, inside the visible window.
            float top = row.TargetY;
            if (!framed && index > 0 && _order[index - 1].Kind == PanelRow.RowKind.Heading)
            {
                top = _order[index - 1].TargetY;
            }
            float bottom = row.TargetY + row.Height;
            if (top < _targetScroll)
            {
                _targetScroll = top - 4f;
            }
            else if (bottom > _targetScroll + _viewportHeight)
            {
                _targetScroll = bottom - _viewportHeight + 4f;
            }
            _targetScroll = UMath.Clamp(_targetScroll, 0f, UMath.Max(0f, _contentHeight - _viewportHeight));
            if (!Settings.Transitions.Value)
            {
                _scroll = _targetScroll;
            }
            _moving = true;
        }

        // ------------------------------------------------------------------ take all, pointer

        private float TakeAllSpace => _takeAllShown ? TakeAllHeight : 0f;

        /// <summary>Shows the TAKE ALL bar while there is anything found to take; "TAKING" while it runs.</summary>
        public void SetTakeAll(bool visible, bool running)
        {
            _takeAllText.text = running ? "TAKING..." : "TAKE ALL";
            if (visible == _takeAllShown)
            {
                return;
            }
            _takeAllShown = visible;
            _takeAllBack.gameObject.SetActive(visible);
            float footer = string.IsNullOrEmpty(_hints.text) || !_hints.gameObject.activeSelf ? 0f : FooterHeight;
            _rect.sizeDelta = new Vector2 { x = _width, y = HeaderHeight + _viewportHeight + TakeAllSpace + footer + 2f };
            LayoutTakeAll(footer);
        }

        /// <summary>
        /// How full the TAKE ALL bar is: <paramref name="progress"/> (items taken out of those there were)
        /// while take all runs, else <paramref name="charge"/> (how far a held interact is towards it). 0-1.
        /// </summary>
        public void SetTakeAllFill(float charge, float progress)
        {
            bool bright = progress > 0f;
            float amount = UMath.Clamp01(bright ? progress : charge);
            if (UMath.Abs(amount - _fillShown) < 0.002f && bright == _fillBright)
            {
                return;
            }
            _fillShown = amount;
            _fillBright = bright;
            _takeAllFill.color = bright ? TakeAllProgress : TakeAllCharge;
            _takeAllFill.rectTransform.anchorMax = new Vector2 { x = amount, y = 1f };
            _takeAllFill.enabled = amount > 0.001f;
        }

        private void LayoutTakeAll(float footer)
        {
            _takeAllBack.rectTransform.anchoredPosition = new Vector2 { x = 0f, y = footer + TakeAllBelow };
        }

        /// <summary>The game's own cursor is up over the card (see GameCursor); nothing is drawn here.</summary>
        public void ShowPointer(bool show)
        {
            _cursorUp = show;
            SetTakeAllHover(false);
        }

        private bool _cursorUp;

        /// <summary>The cursor in card units (x from the left edge, y up from the middle), from the real mouse position.</summary>
        private bool CursorOnCard(out Vector2 local)
        {
            Camera uiCamera = _rootCanvas != null && _rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? _rootCanvas.worldCamera : null;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect, UMath.ToVector2(Input.mousePosition), uiCamera, out local);
        }

        /// <summary>The row index under the pointer (an item, in a grid or the list), or -1; and whether it is on TAKE ALL.</summary>
        public int PointerTarget(out bool onTakeAll)
        {
            onTakeAll = false;
            if (!_cursorUp || !CursorOnCard(out _pointerAt))
            {
                SetTakeAllHover(false);
                return -1;
            }
            float height = _rect.sizeDelta.y;
            float fromTop = height * 0.5f - _pointerAt.y;
            float footer = string.IsNullOrEmpty(_hints.text) || !_hints.gameObject.activeSelf ? 0f : FooterHeight;
            if (_takeAllShown)
            {
                float bottom = height - footer - TakeAllBelow;
                onTakeAll = fromTop <= bottom && fromTop >= bottom - TakeAllBar
                            && _pointerAt.x >= Pad && _pointerAt.x <= _width - Pad;
            }
            SetTakeAllHover(onTakeAll);
            if (onTakeAll || fromTop < HeaderHeight || fromTop > HeaderHeight + _viewportHeight)
            {
                return -1;
            }
            float y = fromTop - HeaderHeight + _scroll;
            float x = _pointerAt.x;
            for (int i = 0; i < _order.Count; i++)
            {
                RowView row = _order[i];
                if (row.Kind != PanelRow.RowKind.Item)
                {
                    continue;
                }
                float left = row.Width > 0f ? row.X : 0f;
                float right = row.Width > 0f ? row.X + row.Width : _width;
                if (x >= left && x < right && y >= row.Y && y < row.Y + row.Height)
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>One of the game's menus or windows covers the card under the cursor: the click is theirs.</summary>
        public bool CursorCovered()
        {
            UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
            if (events == null || _rootCanvas == null)
            {
                return false;
            }
            var data = new UnityEngine.EventSystems.PointerEventData(events) { position = UMath.ToVector2(Input.mousePosition) };
            var hits = new Il2CppSystem.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            events.RaycastAll(data, hits);
            for (int i = 0; i < hits.Count; i++)
            {
                UnityEngine.GameObject hit = hits[i].gameObject;
                Canvas canvas = hit != null ? hit.GetComponentInParent<Canvas>() : null;
                if (canvas != null && canvas.rootCanvas != _rootCanvas && canvas.rootCanvas.sortingOrder > _rootCanvas.sortingOrder)
                {
                    return true;
                }
            }
            return false;
        }

        private bool _tooltipShown;
        private static bool _tooltipChecked;

        /// <summary>The game's own item tooltip (the loot screen's), with its 0.6 s delay, at the card pointer.</summary>
        public void ShowTooltip(string text)
        {
            try
            {
                SimpleTooltip tooltip = ItemUiContext.Instance != null ? ItemUiContext.Instance.Tooltip : null;
                if (tooltip == null || string.IsNullOrEmpty(text))
                {
                    return;
                }
                tooltip.Show(text, null, 0.6f);
                _tooltipShown = true;
                if (!_tooltipChecked && Diagnostics.Enabled)
                {
                    _tooltipChecked = true;
                    Canvas canvas = tooltip.GetComponentInParent<Canvas>();
                    Diagnostics.Debug("Item tooltip: on canvas " + (canvas != null ? canvas.rootCanvas.name + (canvas.rootCanvas.isActiveAndEnabled ? " (active)" : " (INACTIVE)") : "none")
                                      + ", parent " + (tooltip.transform.parent != null && tooltip.transform.parent.gameObject.activeInHierarchy ? "active" : "INACTIVE") + ".");
                }
            }
            catch (Exception e)
            {
                Diagnostics.Debug("No item tooltip: " + e.Message);
            }
        }

        public void HideTooltip()
        {
            if (!_tooltipShown)
            {
                return;
            }
            _tooltipShown = false;
            try
            {
                SimpleTooltip tooltip = ItemUiContext.Instance != null ? ItemUiContext.Instance.Tooltip : null;
                if (tooltip != null && tooltip.Displayed)
                {
                    tooltip.Close();
                }
            }
            catch (Exception)
            {
                // The UI is going away with the raid; nothing to close.
            }
        }


        // ------------------------------------------------------------------ drag and drop

        private RectTransform _ghost;
        private Image _ghostBack;
        private Image _ghostIcon;
        private Vector2 _grab;
        private Image _drop;
        private static readonly Color DropOk = new Color { r = 0.45f, g = 0.75f, b = 0.35f, a = 0.35f };
        private static readonly Color DropBad = new Color { r = 0.80f, g = 0.25f, b = 0.20f, a = 0.35f };

        /// <summary>The grid row and cell under the cursor (cells from the grid's top left), or -1.</summary>
        public int GridUnderCursor(out int cellX, out int cellY)
        {
            cellX = cellY = -1;
            if (!_cursorUp || _cell <= 0f || !CursorOnCard(out Vector2 local))
            {
                return -1;
            }
            float height = _rect.sizeDelta.y;
            float fromTop = height * 0.5f - local.y;
            if (fromTop < HeaderHeight || fromTop > HeaderHeight + _viewportHeight)
            {
                return -1;
            }
            float y = fromTop - HeaderHeight + _scroll;
            for (int i = 0; i < _order.Count; i++)
            {
                RowView row = _order[i];
                if (row.Kind == PanelRow.RowKind.Grid && local.x >= row.X && local.x < row.X + row.Width && y >= row.Y && y < row.Y + row.Height)
                {
                    cellX = UMath.FloorToInt((local.x - row.X) / _cell);
                    cellY = UMath.FloorToInt((y - row.Y) / _cell);
                    return i;
                }
            }
            return -1;
        }

        /// <summary>The cell under the cursor inside an item row: how far into the item the player grabbed it.</summary>
        public void GrabCell(int itemRow, out int cellX, out int cellY)
        {
            cellX = cellY = 0;
            if (itemRow < 0 || itemRow >= _order.Count || _cell <= 0f || !CursorOnCard(out Vector2 local))
            {
                return;
            }
            RowView row = _order[itemRow];
            float y = _rect.sizeDelta.y * 0.5f - local.y - HeaderHeight + _scroll;
            cellX = UMath.Clamp(UMath.FloorToInt((local.x - row.X) / _cell), 0, UMath.Max(0, UMath.RoundToInt(row.Width / _cell) - 1));
            cellY = UMath.Clamp(UMath.FloorToInt((y - row.Y) / _cell), 0, UMath.Max(0, UMath.RoundToInt(row.Height / _cell) - 1));
        }

        /// <summary>Picks the item up: a copy of its cells and icon follows the cursor, the item itself dims.</summary>
        public void BeginDrag(int itemRow)
        {
            if (itemRow < 0 || itemRow >= _order.Count || !CursorOnCard(out Vector2 local))
            {
                return;
            }
            RowView row = _order[itemRow];
            if (_ghost == null)
            {
                var go = Il2CppCompat.NewRect("Dragged");
                go.transform.SetParent(transform, false);
                _ghost = go.transform.Cast<RectTransform>();
                _ghost.anchorMin = _ghost.anchorMax = new Vector2 { x = 0f, y = 0.5f };
                _ghost.pivot = new Vector2 { x = 0f, y = 1f };
                _ghostBack = Fill(_ghost, "Back", IconBack);
                Stretch(_ghostBack.rectTransform, 0f, 0f, 0f, 0f);
                _ghostIcon = Fill(_ghost, "Icon", UMath.ColorWhite);
                _ghostIcon.preserveAspect = true;
            }
            _ghost.sizeDelta = new Vector2 { x = row.Width, y = row.Height };
            _ghostBack.color = row.IconBack.color;
            _ghostIcon.sprite = row.Icon.sprite;
            _ghostIcon.enabled = row.Icon.sprite != null;
            RectTransform from = row.Icon.rectTransform;
            RectTransform to = _ghostIcon.rectTransform;
            to.anchorMin = from.anchorMin;
            to.anchorMax = from.anchorMax;
            to.pivot = from.pivot;
            to.anchoredPosition = from.anchoredPosition;
            to.sizeDelta = from.sizeDelta;
            to.offsetMin = from.offsetMin;
            to.offsetMax = from.offsetMax;
            to.localRotation = from.localRotation;
            Vector2 topLeft = ContentToLocal(new Vector2 { x = row.X, y = row.Y });
            _grab = UMath.Sub(local, topLeft);
            _ghost.anchoredPosition = topLeft;
            _ghost.gameObject.SetActive(true);
            _ghost.SetAsLastSibling();
            row.Dragged = true;
            row.Group.alpha = row.Alpha * 0.35f;
            _dragRow = row;
        }

        private RowView _dragRow;

        public void MoveDrag()
        {
            if (_ghost != null && _ghost.gameObject.activeSelf && CursorOnCard(out Vector2 local))
            {
                _ghost.anchoredPosition = UMath.Sub(local, _grab);
            }
        }

        public void EndDrag()
        {
            if (_ghost != null)
            {
                _ghost.gameObject.SetActive(false);
            }
            if (_dragRow != null)
            {
                _dragRow.Dragged = false;
                _dragRow.Group.alpha = _dragRow.Alpha;
                _dragRow = null;
            }
            HideDropTarget();
        }

        /// <summary>Lights where the drop would land: green if the game would accept it, red if not.</summary>
        public void ShowDropTarget(int rowIndex, int cellX, int cellY, int width, int height, bool ok)
        {
            if (rowIndex < 0 || rowIndex >= _order.Count)
            {
                HideDropTarget();
                return;
            }
            if (_drop == null)
            {
                _drop = Fill(_content, "Drop", DropOk);
                RectTransform r = _drop.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2 { x = 0f, y = 1f };
                r.pivot = new Vector2 { x = 0f, y = 1f };
            }
            RowView row = _order[rowIndex];
            RectTransform rect = _drop.rectTransform;
            if (row.Kind == PanelRow.RowKind.Grid)
            {
                rect.anchoredPosition = new Vector2 { x = row.X + cellX * _cell, y = -(row.Y + cellY * _cell) };
                rect.sizeDelta = new Vector2 { x = width * _cell, y = height * _cell };
            }
            else
            {
                rect.anchoredPosition = new Vector2 { x = row.X, y = -row.Y };
                rect.sizeDelta = new Vector2 { x = row.Width, y = row.Height };
            }
            _drop.color = ok ? DropOk : DropBad;
            _drop.gameObject.SetActive(true);
            _drop.transform.SetAsLastSibling();
        }

        public void HideDropTarget()
        {
            if (_drop != null)
            {
                _drop.gameObject.SetActive(false);
            }
        }

        private void SetTakeAllHover(bool hover)
        {
            if (hover == _takeAllHover)
            {
                return;
            }
            _takeAllHover = hover;
            _takeAllBack.color = hover ? TakeAllLit : TakeAllIdle;
        }

        /// <summary>A point in the list's content (x from the left, y down from its top) in card units.</summary>
        private Vector2 ContentToLocal(Vector2 content)
        {
            float half = _rect.sizeDelta.y * 0.5f;
            return new Vector2 { x = content.x, y = half - HeaderHeight - (content.y - _scroll) };
        }

        // ---- loot screen style: the highlight drawn over the game's item view ----------------
        private RectTransform _lootTarget;
        private bool _lootTargetSet;
        private readonly Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3> _corners = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3>(4); // IL2CPP array: filled in place

        /// <summary>Outline the game's view of the selected item (null: no outline).</summary>
        public void SetLootTarget(RectTransform target)
        {
            _lootTarget = target;
            _lootTargetSet = target != null;
            if (_frame == null)
            {
                // The game is closing and took the card's parts first.
                return;
            }
            if (!_lootTargetSet)
            {
                _frame.gameObject.SetActive(false);
            }
            PlaceLootFrame();
        }

        /// <summary>The selected item's view went away (the game redrew it): the session finds the new one.</summary>
        public bool LootTargetLost => _lootTargetSet && (_lootTarget == null || !_lootTarget.gameObject.activeInHierarchy);

        /// <summary>The camera the card is drawn with; null when it is drawn straight to the screen.</summary>
        public Camera UiCamera => _rootCanvas != null && _rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? _rootCanvas.worldCamera : null;

        private void PlaceLootFrame()
        {
            if (!_lootTargetSet || _lootTarget == null || !_lootTarget.gameObject.activeInHierarchy)
            {
                if (_lootTargetSet)
                {
                    _frame.gameObject.SetActive(false);
                }
                return;
            }
            _lootTarget.GetWorldCorners(_corners);
            Vector3 topLeft = _content.InverseTransformPoint(_corners[1]);
            Vector3 bottomRight = _content.InverseTransformPoint(_corners[3]);
            // The content's pivot is its top middle; the frame is anchored at its top left. Written only when it
            // moved: the card floats, so the last digits differ every frame and each write redraws the card.
            Vector2 at = new Vector2 { x = topLeft.x + UMath.Width(_content.rect) * 0.5f, y = topLeft.y };
            Vector2 size = new Vector2 { x = bottomRight.x - topLeft.x, y = topLeft.y - bottomRight.y };
            Vector2 oldAt = _frame.anchoredPosition;
            Vector2 oldSize = _frame.sizeDelta;
            if (UMath.Abs(at.x - oldAt.x) > 0.05f || UMath.Abs(at.y - oldAt.y) > 0.05f)
            {
                _frame.anchoredPosition = at;
            }
            if (UMath.Abs(size.x - oldSize.x) > 0.05f || UMath.Abs(size.y - oldSize.y) > 0.05f)
            {
                _frame.sizeDelta = size;
            }
            if (!_frame.gameObject.activeSelf)
            {
                _frame.gameObject.SetActive(true);
            }
            if (_frame.GetSiblingIndex() != _content.childCount - 1)
            {
                _frame.SetAsLastSibling();
            }
        }
        /// <summary>Diagnostics: what the card's own click-checker sees at a screen point.</summary>
        public string DescribeClick(Vector2 position)
        {
            var text = new System.Text.StringBuilder();
            Canvas own = GetComponent<Canvas>();
            GraphicRaycaster raycaster = GetComponent<GraphicRaycaster>();
            text.Append("card canvas ").Append(own != null ? own.renderMode.ToString() : "none")
                .Append(", camera ").Append(own != null && own.worldCamera != null ? own.worldCamera.name : "none")
                .Append("; root ").Append(_rootCanvas != null ? _rootCanvas.name + " " + _rootCanvas.renderMode + " camera " + (_rootCanvas.worldCamera != null ? _rootCanvas.worldCamera.name : "none") : "unknown")
                .Append("; group alpha ").Append(_group.alpha.ToString("F2")).Append(" blocks ").Append(_group.blocksRaycasts)
                .Append(" ignoresParents ").Append(_group.ignoreParentGroups)
                .Append("; raycaster ").Append(raycaster != null && raycaster.isActiveAndEnabled ? "on" : "OFF");
            if (raycaster != null && UnityEngine.EventSystems.EventSystem.current != null)
            {
                var data = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { position = position };
                var hits = new Il2CppSystem.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
                raycaster.Raycast(data, hits);
                text.Append(", card hits ").Append(hits.Count);
                for (int i = 0; i < hits.Count && i < 4; i++)
                {
                    text.Append(' ').Append(hits[i].gameObject.name);
                }
            }
            int blocked = 0;
            foreach (CanvasGroup group in GetComponentsInChildren<CanvasGroup>(false))
            {
                if (group != _group && (!group.blocksRaycasts || !group.interactable))
                {
                    if (blocked++ < 4)
                    {
                        text.Append("; group ").Append(group.name).Append(" blocks ").Append(group.blocksRaycasts).Append(" interactable ").Append(group.interactable);
                    }
                }
            }
            return text.ToString();
        }

        /// <summary>The card's rectangle in screen pixels (for keeping the cursor on it).</summary>
        public bool TryGetScreenRect(out Rect screen)
        {
            screen = default;
            if (!gameObject.activeInHierarchy || !IsVisible)
            {
                return false;
            }
            _rect.GetWorldCorners(_corners);
            Camera uiCamera = _rootCanvas != null && _rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? _rootCanvas.worldCamera : null;
            Vector2 a = RectTransformUtility.WorldToScreenPoint(uiCamera, _corners[0]);
            Vector2 b = RectTransformUtility.WorldToScreenPoint(uiCamera, _corners[2]);
            float xMin = UMath.Clamp(UMath.Min(a.x, b.x), 0f, Screen.width);
            float xMax = UMath.Clamp(UMath.Max(a.x, b.x), 0f, Screen.width);
            float yMin = UMath.Clamp(UMath.Min(a.y, b.y), 0f, Screen.height);
            float yMax = UMath.Clamp(UMath.Max(a.y, b.y), 0f, Screen.height);
            screen = UMath.MinMaxRect(xMin, yMin, xMax, yMax);
            return UMath.Width(screen) > 8f && UMath.Height(screen) > 8f;
        }
        /// <summary>Host rows clip the game's view to the part shown; other rows don't clip.</summary>
        private static void Clip(RowView row, bool on)
        {
            RectMask2D mask = row.Root.GetComponent<RectMask2D>();
            if (mask == null)
            {
                if (!on)
                {
                    return;
                }
                mask = row.Root.AddComponent<RectMask2D>();
            }
            mask.enabled = on;
        }

        /// <summary>
        /// A row's own group refuses the mouse for everything inside it. The row holding the game's view must
        /// not, or no click ever reaches the items (whether the card takes clicks at all is
        /// <see cref="SetInteractive"/>'s).
        /// </summary>
        private static void TakesClicks(RowView row, bool on)
        {
            row.Group.blocksRaycasts = on;
            row.Group.interactable = on;
        }

        /// <summary>Puts a pooled row back to the list layout before it is drawn as anything.</summary>
        private static void ResetLayout(RowView row)
        {
            ResetIconBack(row);
            RectTransform icon = row.Icon.rectTransform;
            Stretch(icon, 2f, 2f, 1f, 1f);
            icon.localRotation = UMath.QuaternionIdentity;
            row.Icon.color = UMath.ColorWhite;
            if (row.GridBack != null)
            {
                row.GridBack.gameObject.SetActive(false);
            }
            if (row.Unsearched != null)
            {
                row.Unsearched.SetActive(false);
            }
            TakesClicks(row, false);
            row.Underline.rectTransform.sizeDelta = new Vector2 { x = -2f * Pad, y = 1f };
            Clip(row, false);
            row.Left.gameObject.SetActive(true);
            row.Left.alignment = TextAlignmentOptions.MidlineLeft;
            row.Right.alignment = TextAlignmentOptions.MidlineRight;
            row.Right.fontSize = 10.5f;
        }

        private void PlaceHost(PanelRow model)
        {
            // Only the grids show: the view is shifted so they start at the row's corner,
            // and the row clips everything outside them.
            model.Host.anchoredPosition = UMath.Mul(new Vector2 { x = -model.HostOffset.x, y = model.HostOffset.y }, _hostScale);
            model.Host.localScale = new Vector3 { x = _hostScale, y = _hostScale, z = 1f };
        }

        private void Configure(RowView row, PanelRow model, bool placeInGrid)
        {
            bool revealed = row.Kind == PanelRow.RowKind.Unknown && model.Kind == PanelRow.RowKind.Item;
            if (row.Drawn && row.Kind == model.Kind)
            {
                // Redrawing these is dear: a host's clip mask off and on again re-clips every item in the game's view.
                if (model.Kind == PanelRow.RowKind.Host && model.Host != null && row.Host == model.Host && model.Host.parent == row.Root.transform)
                {
                    PlaceHost(model);
                    return;
                }
                if (model.Kind == PanelRow.RowKind.Heading && row.Tiled == _tileMode && row.State == model.State && row.Left.text == model.Text)
                {
                    return;
                }
            }
            row.Drawn = true;
            row.Tiled = _tileMode;
            row.State = model.State;
            row.Host = model.Host;
            ResetLayout(row);
            row.Kind = model.Kind;
            switch (model.Kind)
            {
                case PanelRow.RowKind.Grid:
                    UnbindIcon(row);
                    row.Item = null;
                    row.IconBack.gameObject.SetActive(false);
                    row.Left.text = string.Empty;
                    row.Right.gameObject.SetActive(false);
                    row.Underline.gameObject.SetActive(false);
                    DrawCells(row, model.GridWidth, model.GridHeight);
                    return;

                case PanelRow.RowKind.Unknown:
                    if (!placeInGrid)
                    {
                        row.Height = ItemHeight;
                    }
                    UnbindIcon(row);
                    row.Item = null;
                    // A grey block of the item's size: in a grid, its own cells; in the list, fitted
                    // into the icon box. No name, no count, no icon: nothing the game's grid wouldn't
                    // show of it either.
                    row.IconBack.gameObject.SetActive(true);
                    // The game's own unsearched look when it can be had, else a plain grey block.
                    row.IconBack.color = ShowUnsearched(row) ? UMath.ColorClear : UnknownBlock;
                    if (placeInGrid)
                    {
                        FillCells(row.IconBack.rectTransform);
                    }
                    else
                    {
                        Vector2 block = BlockSize(model.Cells);
                        row.IconBack.rectTransform.sizeDelta = block;
                        row.IconBack.rectTransform.anchoredPosition = new Vector2 { x = Pad + (IconWidth - block.x) * 0.5f, y = 0f };
                    }
                    row.Left.text = string.Empty;
                    row.Right.text = string.Empty;
                    row.Right.gameObject.SetActive(false);
                    row.Underline.gameObject.SetActive(false);
                    return;

                case PanelRow.RowKind.Item:
                    if (revealed && Settings.Transitions.Value)
                    {
                        // Found: the grey block gives way to the item, which fades up in place.
                        row.Alpha = UMath.Min(row.Alpha, RevealFrom);
                        _moving = true;
                    }
                    if (placeInGrid)
                    {
                        ConfigureGridItem(row, model);
                        return;
                    }
                    row.Height = ItemHeight;
                    bool icons = Settings.ShowIcons.Value;
                    row.IconBack.gameObject.SetActive(icons);
                    float textLeft = icons ? Pad + IconWidth + 8f : Pad + 6f;
                    Place(row.Left, textLeft, Pad + 58f);
                    Place(row.Right, Width - Pad - 56f, Pad);
                    row.Left.fontSize = 12f;
                    row.Left.characterSpacing = 0f;
                    row.Left.fontStyle = FontStyles.Normal;
                    row.Left.color = model.Busy ? DimText : TextColor;
                    row.Right.color = DimText;
                    row.Right.gameObject.SetActive(true);
                    row.Underline.gameObject.SetActive(false);
                    if (row.Item != model.Item)
                    {
                        UnbindIcon(row);
                        row.Item = model.Item;
                    }
                    row.Left.text = model.Examined ? ItemName(model.Item) : "???";
                    if (icons && row.BoundIcon == null)
                    {
                        BindIcon(row, model.Item);
                    }
                    else if (!icons)
                    {
                        UnbindIcon(row);
                    }
                    row.Right.richText = true;
                    row.Right.text = ItemRight(model);
                    ShadeUnexamined(row, model.Examined, IconBack);
                    return;

                case PanelRow.RowKind.Host:
                    // The game's own view: nothing of the row is drawn but the view itself.
                    UnbindIcon(row);
                    row.Item = null;
                    row.IconBack.gameObject.SetActive(false);
                    row.Left.text = string.Empty;
                    row.Right.gameObject.SetActive(false);
                    row.Underline.gameObject.SetActive(false);
                    if (model.Host != null)
                    {
                        if (model.Host.parent != row.Root.transform)
                        {
                            model.Host.SetParent(row.Root.transform, false);
                        }
                        model.Host.anchorMin = model.Host.anchorMax = new Vector2 { x = 0f, y = 1f };
                        model.Host.pivot = new Vector2 { x = 0f, y = 1f };
                        PlaceHost(model);
                    }
                    Clip(row, true);
                    TakesClicks(row, true);
                    return;

                case PanelRow.RowKind.Caption:
                    row.Height = CaptionHeight;
                    UnbindIcon(row);
                    row.Item = null;
                    row.IconBack.gameObject.SetActive(false);
                    Place(row.Left, 0f, 0f);
                    row.Left.fontSize = 10.5f;
                    row.Left.characterSpacing = 1.5f;
                    row.Left.fontStyle = FontStyles.Bold;
                    row.Left.alignment = TextAlignmentOptions.BottomLeft;
                    row.Left.color = TitleColor;
                    row.Left.text = model.Text;
                    row.Right.gameObject.SetActive(false);
                    row.Underline.gameObject.SetActive(false);
                    return;

                case PanelRow.RowKind.Heading when _tileMode:
                    // A tile's label: the container's name, tinted by how far its search has got.
                    UnbindIcon(row);
                    row.Item = null;
                    row.IconBack.gameObject.SetActive(false);
                    Place(row.Left, 0f, 0f);
                    row.Left.fontSize = 9.5f;
                    row.Left.characterSpacing = 1.2f;
                    row.Left.fontStyle = FontStyles.Bold;
                    row.Left.alignment = TextAlignmentOptions.BottomLeft;
                    row.Left.text = model.Text;
                    row.Left.color = model.State == "SEARCHING" ? Searching
                        : model.State == "SEARCHED" ? Searched
                        : model.State == "PARTLY SEARCHED" ? Partly
                        : HeadingText;
                    row.Right.gameObject.SetActive(false);
                    row.Underline.gameObject.SetActive(true);
                    row.Underline.rectTransform.sizeDelta = new Vector2 { x = 0f, y = 1f };
                    return;

                case PanelRow.RowKind.Heading:
                    row.Height = HeadingHeight;
                    UnbindIcon(row);
                    row.Item = null;
                    row.IconBack.gameObject.SetActive(false);
                    Place(row.Left, Pad, Pad + 120f);
                    Place(row.Right, Width - Pad - 120f, Pad);
                    row.Left.fontSize = 10f;
                    row.Left.characterSpacing = 1.5f;
                    row.Left.fontStyle = FontStyles.Bold;
                    row.Left.alignment = TextAlignmentOptions.BottomLeft;
                    row.Left.color = HeadingText;
                    row.Left.text = model.Text;
                    row.Right.gameObject.SetActive(true);
                    row.Right.alignment = TextAlignmentOptions.BottomRight;
                    row.Right.fontSize = 9.5f;
                    row.Right.text = model.State;
                    row.Right.color = model.State == "SEARCHING" ? Searching
                        : model.State == "SEARCHED" ? Searched
                        : model.State == "PARTLY SEARCHED" ? Partly
                        : DimText;
                    row.Underline.gameObject.SetActive(true);
                    return;

                case PanelRow.RowKind.Pending:
                case PanelRow.RowKind.Empty:
                    row.Height = model.Kind == PanelRow.RowKind.Pending ? PendingHeight : EmptyHeight;
                    UnbindIcon(row);
                    row.Item = null;
                    row.IconBack.gameObject.SetActive(false);
                    Place(row.Left, Pad + 6f, Pad);
                    row.Left.fontSize = 11f;
                    row.Left.characterSpacing = 0.5f;
                    row.Left.fontStyle = FontStyles.Normal;
                    row.Left.color = DimText;
                    row.Left.text = model.Text;
                    row.Right.gameObject.SetActive(false);
                    row.Underline.gameObject.SetActive(false);
                    return;
            }
        }

        /// <summary>
        /// An item in a grid, the way the loot screen draws one: its cells tinted with the item's
        /// own background colour at the game's alpha, the icon across them (turned with the item
        /// when it lies rotated), the short name in the top right corner and the stack count in
        /// the bottom right.
        /// </summary>
        private void ConfigureGridItem(RowView row, PanelRow model)
        {
            row.IconBack.gameObject.SetActive(true);
            FillCells(row.IconBack.rectTransform);
            row.IconBack.color = model.Examined ? ItemTint(model.Item) : UnexaminedTint;

            if (row.Item != model.Item)
            {
                UnbindIcon(row);
                row.Item = model.Item;
            }
            if (row.BoundIcon == null)
            {
                BindIcon(row, model.Item);
            }
            RectTransform icon = row.Icon.rectTransform;
            if (model.Rotated)
            {
                icon.anchorMin = icon.anchorMax = new Vector2 { x = 0.5f, y = 0.5f };
                icon.pivot = new Vector2 { x = 0.5f, y = 0.5f };
                icon.anchoredPosition = UMath.Vector2Zero;
                icon.sizeDelta = new Vector2 { x = row.Height - 4f, y = row.Width - 4f };
                icon.localRotation = ItemViewFactory.VerticalRotation;
            }

            Place(row.Left, 2f, 3f);
            row.Left.alignment = TextAlignmentOptions.TopRight;
            row.Left.fontSize = 8.5f;
            row.Left.characterSpacing = 0f;
            row.Left.fontStyle = FontStyles.Normal;
            row.Left.color = model.Busy ? DimText : TextColor;
            row.Left.text = model.Examined ? ShortName(model.Item) : "???";

            // The loot screen's bottom-right value: stack count, ammo, uses, HP, durability.
            string value = model.Value ?? string.Empty;
            Place(row.Right, 2f, 3f);
            row.Right.alignment = TextAlignmentOptions.BottomRight;
            row.Right.fontSize = 9f;
            row.Right.color = TextColor;
            row.Right.richText = true;
            row.Right.text = value;
            row.Right.gameObject.SetActive(value.Length > 0);
            row.Underline.gameObject.SetActive(false);
            ShadeUnexamined(row, model.Examined, null);
        }

        private static GameObject _unsearchedSource;
        private static bool _unsearchedLooked;

        /// <summary>
        /// The loot screen draws an item the search hasn't reached with one object of its grid item
        /// template, GridItemView._unsearchedBackground (everything else of the view is switched off,
        /// GridItemView.UpdateInfo). It is read from the template the game's UI pool loads
        /// (Resources "Prefabs/UGUI/Layouts/grid_layout"); Unity hands back the asset already in
        /// memory, so nothing is loaded and the game's caches are untouched.
        /// </summary>
        private static GameObject UnsearchedSource()
        {
            if (_unsearchedLooked)
            {
                return _unsearchedSource;
            }
            _unsearchedLooked = true;
            try
            {
                GridItemView template = Resources.Load<ItemView>("Prefabs/UGUI/Layouts/grid_layout")?.TryCast<GridItemView>();
                if (template != null && template._unsearchedBackground != null)
                {
                    _unsearchedSource = template._unsearchedBackground.gameObject;
                    if (Diagnostics.Enabled)
                    {
                        Diagnostics.Debug("Unsearched look from the game: " + Describe(_unsearchedSource.transform, 0));
                    }
                }
                else
                {
                    Diagnostics.Debug("The game's unsearched look was not found; using a grey block.");
                }
            }
            catch (Exception e)
            {
                Diagnostics.Debug("Could not read the game's unsearched look: " + e.Message);
            }
            return _unsearchedSource;
        }

        private static string Describe(Transform node, int depth)
        {
            var text = new System.Text.StringBuilder();
            text.Append(node.name).Append(" [");
            foreach (Component component in node.GetComponents<Component>())
            {
                if (component != null)
                {
                    text.Append(component.GetType().Name).Append(' ');
                }
            }
            text.Append(']');
            if (depth < 2)
            {
                for (int i = 0; i < node.childCount; i++)
                {
                    text.Append(" { ").Append(Describe(node.GetChild(i), depth + 1)).Append(" }");
                }
            }
            return text.ToString();
        }

        /// <summary>Shows the game's unsearched look across the row's cells. False when it isn't available.</summary>
        private static bool ShowUnsearched(RowView row)
        {
            if (row.Unsearched == null)
            {
                GameObject source = UnsearchedSource();
                if (source == null)
                {
                    return false;
                }
                row.Unsearched = UnityEngine.Object.Instantiate(source, row.IconBack.transform, false);
                row.Unsearched.name = "Unsearched";
                // Looks only: nothing on the card takes clicks.
                foreach (Graphic graphic in row.Unsearched.GetComponentsInChildren<Graphic>(true))
                {
                    graphic.raycastTarget = false;
                }
                if (row.Unsearched.transform?.TryCast<RectTransform>() is RectTransform rect)
                {
                    Stretch(rect, 0f, 0f, 0f, 0f);
                    rect.localScale = UMath.Vector3One;
                    rect.localRotation = UMath.QuaternionIdentity;
                }
            }
            row.Unsearched.SetActive(true);
            row.Unsearched.transform.SetAsFirstSibling();
            return true;
        }

        /// <summary>The row's own rect, a pixel in from each cell edge so the cell lines show between items.</summary>
        private static void FillCells(RectTransform rect)
        {
            rect.anchorMin = UMath.Vector2Zero;
            rect.anchorMax = UMath.Vector2One;
            rect.pivot = new Vector2 { x = 0.5f, y = 0.5f };
            rect.offsetMin = new Vector2 { x = 1f, y = 1f };
            rect.offsetMax = new Vector2 { x = -1f, y = -1f };
        }

        /// <summary>A grid's cells: a dark field with a faint line at every cell edge.</summary>
        private void DrawCells(RowView row, int width, int height)
        {
            if (row.GridBack == null)
            {
                row.GridBack = Fill(row.Root.transform, "Cells", CellField);
                Stretch(row.GridBack.rectTransform, 0f, 0f, 0f, 0f);
                row.GridBack.transform.SetAsFirstSibling();
            }
            row.GridBack.gameObject.SetActive(true);

            int needed = width + 1 + height + 1;
            while (row.Lines.Count < needed)
            {
                row.Lines.Add(Fill(row.GridBack.transform, "Line", CellLine));
            }
            int n = 0;
            for (int i = 0; i <= width; i++, n++)
            {
                RectTransform line = row.Lines[n].rectTransform;
                line.gameObject.SetActive(true);
                line.anchorMin = new Vector2 { x = 0f, y = 0f };
                line.anchorMax = new Vector2 { x = 0f, y = 1f };
                line.pivot = new Vector2 { x = 0.5f, y = 0.5f };
                line.sizeDelta = new Vector2 { x = 1f, y = 0f };
                line.anchoredPosition = new Vector2 { x = i * _cell, y = 0f };
            }
            for (int j = 0; j <= height; j++, n++)
            {
                RectTransform line = row.Lines[n].rectTransform;
                line.gameObject.SetActive(true);
                line.anchorMin = new Vector2 { x = 0f, y = 1f };
                line.anchorMax = new Vector2 { x = 1f, y = 1f };
                line.pivot = new Vector2 { x = 0.5f, y = 0.5f };
                line.sizeDelta = new Vector2 { x = 0f, y = 1f };
                line.anchoredPosition = new Vector2 { x = 0f, y = -j * _cell };
            }
            for (; n < row.Lines.Count; n++)
            {
                row.Lines[n].gameObject.SetActive(false);
            }
        }

        private static Color ItemTint(Item item)
        {
            try
            {
                Color color = item.BackgroundColor.ToColor();
                color.a = ItemTintAlpha;
                return color;
            }
            catch (Exception)
            {
                return new Color { r = 0.5f, g = 0.5f, b = 0.5f, a = ItemTintAlpha };
            }
        }

        private static string ShortName(Item item)
        {
            try
            {
                string name = item.LocalizedShortName();
                return string.IsNullOrEmpty(name) ? item.LocalizedName() : name;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        /// <summary>The item's cells at a fixed cell size, shrunk to fit the icon box with its shape kept.</summary>
        private static Vector2 BlockSize(IntVec2 cells)
        {
            float w = UMath.Max(1, cells.X);
            float h = UMath.Max(1, cells.Y);
            float cell = UMath.Min(IconHeight, IconWidth / w, IconHeight / h);
            return new Vector2 { x = w * cell, y = h * cell };
        }

        private static void ResetIconBack(RowView row)
        {
            RectTransform back = row.IconBack.rectTransform;
            row.IconBack.color = IconBack;
            back.anchorMin = back.anchorMax = new Vector2 { x = 0f, y = 0.5f };
            back.pivot = new Vector2 { x = 0f, y = 0.5f };
            back.sizeDelta = new Vector2 { x = IconWidth, y = IconHeight };
            back.anchoredPosition = new Vector2 { x = Pad, y = 0f };
        }

        private static void Place(TextMeshProUGUI text, float left, float right)
        {
            RectTransform rect = text.rectTransform;
            rect.anchorMin = new Vector2 { x = 0f, y = 0f };
            rect.anchorMax = new Vector2 { x = 1f, y = 1f };
            rect.offsetMin = new Vector2 { x = left, y = 0f };
            rect.offsetMax = new Vector2 { x = -right, y = 0f };
        }

        private static string ItemName(Item item)
        {
            try
            {
                string name = item.LocalizedName();
                return string.IsNullOrEmpty(name) ? item.LocalizedShortName() : name;
            }
            catch (Exception)
            {
                return item.TemplateId.ToString();
            }
        }

        /// <summary>A darkened icon for an item the player hasn't examined, as the game draws one.</summary>
        private static void ShadeUnexamined(RowView row, bool examined, Color? back)
        {
            row.Icon.color = examined ? UMath.ColorWhite : new Color { r = 0f, g = 0f, b = 0f, a = 0.75f };
            if (back.HasValue)
            {
                row.IconBack.color = examined ? back.Value : UnexaminedTint;
            }
        }

        private static string ItemRight(PanelRow model)
        {
            Item item = model.Item;
            string quantity = Settings.ShowQuantities.Value && !string.IsNullOrEmpty(model.Value) ? model.Value : null;
            string size = null;
            if (Settings.ShowSizes.Value)
            {
                IntVec2 cells = item.CalculateCellSize();
                size = cells.X + "x" + cells.Y;
            }
            if (quantity != null && size != null)
            {
                return size + "  " + quantity;
            }
            return quantity ?? size ?? string.Empty;
        }

        /// <summary>
        /// The game's own icon for the item, from its icon cache (generated once per item by the
        /// game, never by this mod). An icon still being generated arrives through its Changed event.
        /// </summary>
        private static void BindIcon(RowView row, Item item)
        {
            try
            {
                long started = FrameCost.Now();
                ItemIcon icon = ItemViewFactory.LoadItemIcon(item);
                FrameCost.Icons += FrameCost.Now() - started;
                row.BoundIcon = icon;
                ApplyIcon(row);
                if (icon != null && icon.Changed != null)
                {
                    Il2CppSystem.Action unbind = icon.Changed.Subscribe((System.Action)(() => ApplyIcon(row)));
                    row.UnbindIcon = () => unbind?.Invoke();
                }
            }
            catch (Exception e)
            {
                Diagnostics.Debug("No icon for " + item + ": " + e.Message);
                row.Icon.enabled = false;
            }
        }

        private static void ApplyIcon(RowView row)
        {
            Sprite sprite = row.BoundIcon != null ? row.BoundIcon.Sprite : null;
            row.Icon.sprite = sprite;
            row.Icon.enabled = sprite != null;
        }

        private static void UnbindIcon(RowView row)
        {
            row.UnbindIcon?.Invoke();
            row.UnbindIcon = null;
            row.BoundIcon = null;
            if (row.Icon != null)
            {
                row.Icon.sprite = null;
                row.Icon.enabled = false;
            }
        }

        // ------------------------------------------------------------------ animation

        public void Tick()
        {
            if (!gameObject.activeSelf)
            {
                return;
            }

            long placing = FrameCost.Now();
            PlaceOnScreen();
            FrameCost.Place += FrameCost.Now() - placing;
            if (_lootTargetSet)
            {
                PlaceLootFrame();
            }
            float dt = Time.unscaledDeltaTime;

            if (_searching)
            {
                // Indeterminate: the game does not expose how far a search has got, so nothing
                // here pretends to know.
                _barPhase = (_barPhase + dt * 0.55f) % 1f;
                float track = UMath.Width(_barTrack.rect);
                float segment = _barSegment.sizeDelta.x;
                _barSegment.anchoredPosition = new Vector2 { x = UMath.Lerp(-segment, track, _barPhase), y = 0f };
                float pulse = 0.55f + 0.45f * UMath.Sin(Time.unscaledTime * 4f);
                foreach (RowView row in _order)
                {
                    if (row.Kind == PanelRow.RowKind.Pending)
                    {
                        row.Left.alpha = pulse;
                    }
                }
            }

            if (!_moving || (!_filled && _targetAlpha > 0f))
            {
                return;
            }

            bool still = true;
            _alpha = Approach(_alpha, _targetAlpha, FadeSpeed, dt, ref still);
            _group.alpha = _filled ? _alpha * _visibility : 0f;
            if (_targetAlpha <= 0f && _alpha <= 0.001f)
            {
                Hide();
                return;
            }

            _scroll = Approach(_scroll, _targetScroll, MoveSpeed, dt, ref still);
            _content.anchoredPosition = new Vector2 { x = 0f, y = _scroll };

            foreach (RowView row in _order)
            {
                row.Y = Approach(row.Y, row.TargetY, MoveSpeed, dt, ref still);
                row.Alpha = Approach(row.Alpha, 1f, FadeSpeed, dt, ref still);
                Apply(row);
            }
            for (int i = _removing.Count - 1; i >= 0; i--)
            {
                RowView row = _removing[i];
                row.Alpha = Approach(row.Alpha, 0f, FadeSpeed * 1.5f, dt, ref still);
                Apply(row);
                if (row.Alpha <= 0.01f)
                {
                    _removing.RemoveAt(i);
                    Release(row);
                }
            }

            if (_selectionVisible)
            {
                _selectionTargetY = _order[_selectedIndex].TargetY;
                _selectionTargetX = _order[_selectedIndex].X;
                _selectionX = Approach(_selectionX, _selectionTargetX, MoveSpeed * 1.4f, dt, ref still);
                _selectionY = Approach(_selectionY, _selectionTargetY, MoveSpeed * 1.4f, dt, ref still);
                PlaceMarker();
            }

            _moving = !still;
        }

        /// <summary>The selection bar (list) or outline (grid) at its current animated height.</summary>
        private void PlaceMarker()
        {
            _selection.anchoredPosition = new Vector2 { x = 0f, y = -_selectionY };
            if (_selectionVisible && _selectedIndex >= 0 && _selectedIndex < _order.Count && _order[_selectedIndex].Width > 0f)
            {
                RowView row = _order[_selectedIndex];
                _frame.sizeDelta = new Vector2 { x = row.Width, y = row.Height };
                _frame.anchoredPosition = new Vector2 { x = _selectionX, y = -_selectionY };
            }
        }

        private void Apply(RowView row)
        {
            if (row.Width > 0f)
            {
                // In a grid: its own cells, at its place.
                row.Rect.anchorMin = row.Rect.anchorMax = new Vector2 { x = 0f, y = 1f };
                row.Rect.pivot = new Vector2 { x = 0f, y = 1f };
                row.Rect.sizeDelta = new Vector2 { x = row.Width, y = row.Height };
                row.Rect.anchoredPosition = new Vector2 { x = Snapped(row.X), y = -Snapped(row.Y) };
            }
            else
            {
                row.Rect.anchorMin = new Vector2 { x = 0f, y = 1f };
                row.Rect.anchorMax = new Vector2 { x = 1f, y = 1f };
                row.Rect.pivot = new Vector2 { x = 0.5f, y = 1f };
                row.Rect.sizeDelta = new Vector2 { x = 0f, y = row.Height };
                row.Rect.anchoredPosition = new Vector2 { x = 0f, y = -row.Y };
            }
            row.Group.alpha = row.Dragged ? row.Alpha * 0.35f : row.Alpha;
        }

        private void Snap()
        {
            foreach (RowView row in _order)
            {
                row.Y = row.TargetY;
                row.Alpha = 1f;
                Apply(row);
            }
            foreach (RowView row in _removing)
            {
                Release(row);
            }
            _removing.Clear();
            _scroll = _targetScroll;
            _content.anchoredPosition = new Vector2 { x = 0f, y = _scroll };
            _selectionY = _selectionTargetY;
            _selectionX = _selectionTargetX;
            PlaceMarker();
        }

        private static float Approach(float value, float target, float speed, float dt, ref bool still)
        {
            if (UMath.Abs(target - value) < 0.01f)
            {
                return target;
            }
            still = false;
            return UMath.Lerp(value, target, 1f - UMath.Exp(-speed * dt));
        }

        /// <summary>
        /// At its point in the world beside the container (see <see cref="CardAnchor"/>), or,
        /// with fixed placement, beside the centre of the screen. An anchored card is not kept on
        /// screen: it belongs to the container, so turning away takes it out of view (it fades
        /// out) and turning back finds it where it was. A gentle float keeps it from looking
        /// pasted on. The card is a screen overlay, so geometry never cuts it; the anchor keeps
        /// its spot out of walls.
        /// </summary>
        private void PlaceOnScreen()
        {
            if (!(_rect.parent?.TryCast<RectTransform>() is RectTransform parent))
            {
                return;
            }
            ApplyOpacity();
            if (_rootCanvas == null)
            {
                Canvas own = _rect.GetComponent<Canvas>() ?? _rect.GetComponentInParent<Canvas>();
                _rootCanvas = own != null ? own.rootCanvas : null;
                // The card's own canvas must know the HUD's camera, or its click-checker
                // treats it as an overlay and looks in the wrong place.
                if (own != null && _rootCanvas != null && own != _rootCanvas)
                {
                    own.worldCamera = _rootCanvas.worldCamera;
                }
            }

            Vector2 size = _rect.sizeDelta;
            float distanceScale = 1f;
            Vector2 target = new Vector2 { x = Settings.OffsetX.Value, y = Settings.OffsetY.Value };
            CardAnchor.Side side = CardAnchor.Side.None;
            bool anchored = Settings.Placement.Value == CardPlacement.BesideContainer && _anchor != null;
            bool inView = true;

            bool projected = false;
            if (anchored)
            {
                Camera world = Camera.main;
                // Shown while the container itself is in view; the card follows it, not the other way round.
                inView = world != null && ContainerSeen(world);
                if (world != null && _anchor.TryGetAnchor(world, out Vector3 point, out side))
                {
                    Vector3 screen = world.WorldToScreenPoint(point);
                    Camera uiCamera = _rootCanvas != null && _rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                        ? _rootCanvas.worldCamera
                        : null;
                    if (screen.z > 0.05f && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, UMath.ToVector2(screen), uiCamera, out Vector2 local))
                    {
                        target = UMath.Sub(local, UMath.Center(parent.rect));
                        // A touch larger up close, a touch smaller at arm's length, like a thing in the room.
                        distanceScale = UMath.Clamp(0.9f / UMath.Max(screen.z, 0.1f), 0.88f, 1.1f);
                        projected = true;
                    }
                }
                if (!projected)
                {
                    // Container in view but the spot beside it isn't (just behind the camera): stay put.
                    target = _position;
                    side = CardAnchor.Side.None;
                }
            }

            float scale = Settings.CardScale * distanceScale;
            float width = size.x * scale;
            float height = size.y * scale;

            // The pivot stays at the card's left middle; the side moves the point instead, so a
            // change of side slides the card rather than snapping it.
            if (side == CardAnchor.Side.Left)
            {
                target.x -= width;
            }
            else if (side == CardAnchor.Side.Above)
            {
                target.x -= width * 0.5f;
                target.y += height * 0.5f;
            }
            else if (side == CardAnchor.Side.Front)
            {
                target.x -= width * 0.5f;
            }

            Vector2 half = UMath.Mul(UMath.Size(parent.rect), 0.5f);
            if (anchored)
            {
                if (inView && projected)
                {
                    // Big containers put the spot beside them far out to the side: while the
                    // container is in view, the whole card is kept on screen.
                    target.x = UMath.Clamp(target.x, -half.x + 8f, UMath.Max(-half.x + 8f, half.x - width - 8f));
                    target.y = UMath.Clamp(target.y, -half.y + height * 0.5f + 8f, UMath.Max(-half.y + height * 0.5f + 8f, half.y - height * 0.5f - 8f));
                }
                if (Settings.Transitions.Value)
                {
                    target.y += UMath.Sin(Time.unscaledTime * (2f * Mathf.PI / FloatPeriod)) * FloatHeight;
                }
            }
            else
            {
                target.x = UMath.Clamp(target.x, -half.x + 8f, UMath.Max(-half.x + 8f, half.x - width - 8f));
                target.y = UMath.Clamp(target.y, -half.y + height * 0.5f + 8f, UMath.Max(-half.y + height * 0.5f + 8f, half.y - height * 0.5f - 8f));
            }

            bool jump = !_placed || !Settings.Transitions.Value || (!_wasInView && inView);
            if (jump)
            {
                // First placement, or coming back into view: straight to its spot, then fade in.
                _position = target;
                _scale = scale;
                _placed = true;
            }
            else if (inView)
            {
                float t = 1f - UMath.Exp(-FollowSpeed * Time.unscaledDeltaTime);
                _position = UMath.Lerp(_position, target, t);
                _scale = UMath.Lerp(_scale, scale, t);
            }
            _wasInView = inView;
            _rect.anchoredPosition = _position;
            float drawn = PixelScale(_scale);
            _rect.localScale = new Vector3 { x = drawn, y = drawn, z = drawn };
            SnapToPixels();

            float visibility = inView ? 1f : 0f;
            _visibility = Settings.Transitions.Value
                ? UMath.MoveTowards(_visibility, visibility, Time.unscaledDeltaTime * 8f)
                : visibility;
            _group.alpha = _filled ? _alpha * _visibility : 0f;
        }

        // ---- whole pixels --------------------------------------------------------------------
        // The game's grid lines are about one pixel wide at the card's size. Drawn at fractions of a pixel they
        // come and go as the card moves, so cells are whole pixels in size and grids start on whole pixels.

        private float _cellPixels;

        /// <summary>Screen pixels per card unit as drawn; 0 when the card isn't drawn straight to the screen.</summary>
        private float _pixelsPerUnit;

        private float PixelScale(float scale)
        {
            float perUnit = _rect.parent != null && _rootCanvas != null && _rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? _rect.parent.lossyScale.x
                : 0f;
            float cell = 0f;
            foreach (RowView row in _order)
            {
                if (row.Kind == PanelRow.RowKind.Host)
                {
                    cell = GameCell * _hostScale;
                    break;
                }
                if (row.Kind == PanelRow.RowKind.Grid)
                {
                    cell = _cell;
                    break;
                }
            }
            if (perUnit > 0f && cell > 0f)
            {
                _cellPixels = FitMath.SnapCell(cell * scale * perUnit, _cellPixels);
                scale = _cellPixels / (cell * perUnit);
            }
            float pixels = scale * perUnit;
            if (UMath.Abs(pixels - _pixelsPerUnit) > 0.0001f)
            {
                // The rows sit on whole pixels too: put them there again at this size.
                _pixelsPerUnit = pixels;
                _moving = true;
            }
            return scale;
        }

        /// <summary>A row's place inside the card, moved to the nearest whole pixel.</summary>
        private float Snapped(float units)
        {
            return _pixelsPerUnit > 0f ? UMath.Round(units * _pixelsPerUnit) / _pixelsPerUnit : units;
        }

        /// <summary>Shifts the card by less than a pixel, so its first grid (or its corner) starts on one.</summary>
        private void SnapToPixels()
        {
            if (_pixelsPerUnit <= 0f)
            {
                return;
            }
            Transform from = _rect;
            float inset = 0f;
            foreach (RowView row in _order)
            {
                if (row.Kind == PanelRow.RowKind.Host || row.Kind == PanelRow.RowKind.Grid)
                {
                    from = row.Rect;
                    // The hosted view keeps a unit of margin around its grids.
                    inset = row.Kind == PanelRow.RowKind.Host ? _hostScale : 0f;
                    break;
                }
            }
            Vector3 corner = from.TransformPoint(new Vector3 { x = inset, y = -inset, z = 0f });
            Vector3 place = _rect.position;
            place.x += UMath.Round(corner.x) - corner.x;
            place.y += UMath.Round(corner.y) - corner.y;
            _rect.position = place;
        }

        /// <summary>The container's centre is on screen (a little margin either way).</summary>
        private bool ContainerSeen(Camera camera)
        {
            Vector3 view = camera.WorldToViewportPoint(_anchor.Centre());
            return view.z > 0f && view.x > -0.02f && view.x < 1.02f && view.y > -0.02f && view.y < 1.02f;
        }

        /// <summary>The card is on screen enough to read: input acts on it only then.</summary>
        public bool IsVisible => gameObject.activeSelf && _visibility > 0.5f && _targetAlpha > 0f;

        private void ApplyOpacity()
        {
            Color plate = Plate;
            plate.a = Settings.Opacity.Value;
            if (UMath.Neq(_plate.color, plate))
            {
                _plate.color = plate;
                _plate.enabled = plate.a > 0.001f;
            }
        }

        /// <summary>
        /// One copy of the game font's material with TextMeshPro's underlay turned on: a soft dark
        /// shadow under every glyph, so text stays readable over bright walls with a clear card.
        /// Made once and shared by every text in the card.
        /// </summary>
        private static Material ShadowMaterial(TMP_FontAsset font)
        {
            if (_shadowMaterial != null || font == null || font.material == null)
            {
                return _shadowMaterial;
            }
            try
            {
                ShaderUtilities.GetShaderPropertyIDs();
                var material = new Material(font.material) { name = "QuickSearch text shadow" };
                material.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                material.SetColor(ShaderUtilities.ID_UnderlayColor, new Color { r = 0f, g = 0f, b = 0f, a = 0.85f });
                material.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.35f);
                material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.35f);
                material.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.15f);
                material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.45f);
                _shadowMaterial = material;
            }
            catch (Exception e)
            {
                Diagnostics.Debug("No text shadow: " + e.Message);
            }
            return _shadowMaterial;
        }

        private void Hide()
        {
            foreach (RowView row in _active.Values)
            {
                Release(row);
            }
            _active.Clear();
            foreach (RowView row in _removing)
            {
                Release(row);
            }
            _removing.Clear();
            _order.Clear();
            _moving = false;
            _searching = false;
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            foreach (RowView row in _active.Values)
            {
                UnbindIcon(row);
            }
            foreach (RowView row in _removing)
            {
                UnbindIcon(row);
            }
        }
    }
}
