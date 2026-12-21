using System;
using System.Collections.Generic;
using EFT;
using EFT.InventoryLogic;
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
        // ---- palette ------------------------------------------------------------------
        private static readonly Color Plate = new Color(0.071f, 0.075f, 0.068f, 1f);
        private static readonly Color Rule = new Color(1f, 1f, 1f, 0.07f);
        private static readonly Color TitleColor = new Color(0.87f, 0.86f, 0.81f, 1f);
        private static readonly Color TextColor = new Color(0.80f, 0.79f, 0.74f, 1f);
        private static readonly Color DimText = new Color(0.55f, 0.56f, 0.51f, 1f);
        private static readonly Color HeadingText = new Color(0.66f, 0.66f, 0.60f, 1f);
        private static readonly Color SelectFill = new Color(0.34f, 0.35f, 0.30f, 0.45f);
        private static readonly Color SelectMark = new Color(0.86f, 0.84f, 0.75f, 0.95f);
        /// <summary>No box behind icons: each icon floats on its own row, clear of the next.</summary>
        private static readonly Color IconBack = new Color(1f, 1f, 1f, 0f);
        private static readonly Color Searching = new Color(0.80f, 0.75f, 0.56f, 1f);
        private static readonly Color Searched = new Color(0.62f, 0.67f, 0.53f, 1f);
        private static readonly Color Partly = new Color(0.76f, 0.68f, 0.50f, 1f);
        private static readonly Color Bar = new Color(0.78f, 0.76f, 0.66f, 0.85f);

        // ---- geometry (UI units before the scale setting) --------------------------------
        private const float Width = 304f;
        private const float Pad = 10f;
        private const float HeaderHeight = 34f;
        private const float ItemHeight = 30f;
        private const float HeadingHeight = 22f;
        private const float PendingHeight = 20f;
        private const float EmptyHeight = 26f;
        private const float FooterHeight = 22f;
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
        private Vector2 _position;
        private float _scale = 1f;
        private float _alpha;
        private float _targetAlpha;
        private bool _searching;
        private int _selectedIndex = -1;
        private float _selectionY;
        private float _selectionTargetY;
        private bool _selectionVisible;
        private float _scroll;
        private float _targetScroll;
        private float _contentHeight;
        private float _viewportHeight;
        private float _barPhase;
        private bool _moving;

        public static QuickSearchPanel Create(Transform parent, TMP_FontAsset font)
        {
            if (parent == null)
            {
                parent = FallbackCanvas();
            }
            var root = new GameObject("QuickSearchPanel", typeof(RectTransform), typeof(CanvasGroup));
            root.transform.SetParent(parent, false);
            QuickSearchPanel panel = root.AddComponent<QuickSearchPanel>();
            panel.Build(font != null ? font : TMP_Settings.defaultFontAsset);
            root.SetActive(false);
            return panel;
        }

        private static Transform FallbackCanvas()
        {
            var go = new GameObject("QuickSearchCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            return go.transform;
        }

        // ------------------------------------------------------------------ building

        private void Build(TMP_FontAsset font)
        {
            _font = font;
            _rect = (RectTransform)transform;
            _rect.anchorMin = _rect.anchorMax = new Vector2(0.5f, 0.5f);
            _rect.pivot = new Vector2(0f, 0.5f);
            _rect.sizeDelta = new Vector2(Width, 120f);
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
            TopRow(_barTrack, Pad, Pad, HeaderHeight - 5f, 1f);
            Image segment = Fill(_barTrack, "Segment", Bar);
            _barSegment = segment.rectTransform;
            _barSegment.anchorMin = new Vector2(0f, 0f);
            _barSegment.anchorMax = new Vector2(0f, 1f);
            _barSegment.pivot = new Vector2(0f, 0.5f);
            _barSegment.sizeDelta = new Vector2(56f, 0f);
            segment.gameObject.SetActive(false);

            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(transform, false);
            _viewport = (RectTransform)viewport.transform;
            _viewport.anchorMin = new Vector2(0f, 1f);
            _viewport.anchorMax = new Vector2(1f, 1f);
            _viewport.pivot = new Vector2(0.5f, 1f);
            _viewport.anchoredPosition = new Vector2(0f, -HeaderHeight);
            _viewport.sizeDelta = new Vector2(0f, 0f);

            var content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(_viewport, false);
            _content = (RectTransform)content.transform;
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.sizeDelta = Vector2.zero;

            Image selection = Fill(_content, "Selection", SelectFill);
            _selection = selection.rectTransform;
            _selection.anchorMin = new Vector2(0f, 1f);
            _selection.anchorMax = new Vector2(1f, 1f);
            _selection.pivot = new Vector2(0.5f, 1f);
            _selection.sizeDelta = new Vector2(-2f, ItemHeight);
            Image mark = Fill(_selection, "Mark", SelectMark);
            mark.rectTransform.anchorMin = new Vector2(0f, 0f);
            mark.rectTransform.anchorMax = new Vector2(0f, 1f);
            mark.rectTransform.pivot = new Vector2(0f, 0.5f);
            mark.rectTransform.sizeDelta = new Vector2(2f, 0f);
            selection.gameObject.SetActive(false);

            _footerRule = Fill(transform, "FooterRule", Rule);
            _footerRule.rectTransform.anchorMin = new Vector2(0f, 0f);
            _footerRule.rectTransform.anchorMax = new Vector2(1f, 0f);
            _footerRule.rectTransform.pivot = new Vector2(0.5f, 0f);
            _footerRule.rectTransform.sizeDelta = new Vector2(-2f * Pad, 1f);
            _footerRule.rectTransform.anchoredPosition = new Vector2(0f, FooterHeight);

            _hints = Text(transform, "Hints", 9.5f, DimText, TextAlignmentOptions.MidlineLeft);
            _hints.richText = true;
            _hints.rectTransform.anchorMin = new Vector2(0f, 0f);
            _hints.rectTransform.anchorMax = new Vector2(1f, 0f);
            _hints.rectTransform.pivot = new Vector2(0.5f, 0f);
            _hints.rectTransform.sizeDelta = new Vector2(-2f * Pad, FooterHeight);
            _hints.rectTransform.anchoredPosition = new Vector2(0f, 0f);
        }

        private static Image Fill(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private TextMeshProUGUI Text(Transform parent, string name, float size, Color color, TextAlignmentOptions alignment)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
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
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>A strip across the top area: inset from the left and right, at a depth from the top.</summary>
        private static void TopRow(RectTransform rect, float left, float right, float top, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.offsetMin = new Vector2(left, -top - height);
            rect.offsetMax = new Vector2(-right, -top);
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
            row.Root = new GameObject("Row", typeof(RectTransform), typeof(CanvasGroup));
            row.Root.transform.SetParent(_content, false);
            row.Rect = (RectTransform)row.Root.transform;
            row.Rect.anchorMin = new Vector2(0f, 1f);
            row.Rect.anchorMax = new Vector2(1f, 1f);
            row.Rect.pivot = new Vector2(0.5f, 1f);
            row.Group = row.Root.GetComponent<CanvasGroup>();
            row.Group.blocksRaycasts = false;
            row.Group.interactable = false;

            row.IconBack = Fill(row.Root.transform, "IconBack", IconBack);
            RectTransform back = row.IconBack.rectTransform;
            back.anchorMin = back.anchorMax = new Vector2(0f, 0.5f);
            back.pivot = new Vector2(0f, 0.5f);
            back.sizeDelta = new Vector2(IconWidth, IconHeight);
            back.anchoredPosition = new Vector2(Pad, 0f);

            row.Icon = Fill(row.IconBack.transform, "Icon", Color.white);
            row.Icon.preserveAspect = true;
            Stretch(row.Icon.rectTransform, 2f, 2f, 1f, 1f);

            row.Left = Text(row.Root.transform, "Left", 12f, TextColor, TextAlignmentOptions.MidlineLeft);
            row.Right = Text(row.Root.transform, "Right", 10.5f, DimText, TextAlignmentOptions.MidlineRight);

            row.Underline = Fill(row.Root.transform, "Rule", Rule);
            RectTransform rule = row.Underline.rectTransform;
            rule.anchorMin = new Vector2(0f, 0f);
            rule.anchorMax = new Vector2(1f, 0f);
            rule.pivot = new Vector2(0.5f, 0f);
            rule.sizeDelta = new Vector2(-2f * Pad, 1f);
            rule.anchoredPosition = Vector2.zero;
            return row;
        }

        private void Release(RowView row)
        {
            UnbindIcon(row);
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
            _group.alpha = _alpha;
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
            _status.text = status;
            _status.color = status == "SEARCHING" ? Searching : status == "SEARCHED" ? Searched : Partly;
            _searching = searching;
            _barSegment.gameObject.SetActive(searching);

            bool transitions = Settings.Transitions.Value;
            var keep = new HashSet<object>();
            _order.Clear();
            float y = 4f;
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
                Configure(row, model);

                row.TargetY = y;
                if (fresh)
                {
                    row.Y = transitions ? y + AppearOffset : y;
                    row.Alpha = transitions ? 0f : 1f;
                }
                row.Removing = false;
                _order.Add(row);
                y += row.Height;
            }
            _contentHeight = y + 4f;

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
            _viewportHeight = Mathf.Min(_contentHeight, maxRows * ItemHeight + 8f);
            float footer = string.IsNullOrEmpty(_hints.text) || !_hints.gameObject.activeSelf ? 0f : FooterHeight;
            _viewport.sizeDelta = new Vector2(0f, _viewportHeight);
            _rect.sizeDelta = new Vector2(Width, HeaderHeight + _viewportHeight + footer + 2f);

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

        public void SetSelection(int index)
        {
            _selectedIndex = index;
            _selectionVisible = index >= 0 && index < _order.Count && _order[index].Kind == PanelRow.RowKind.Item;
            if (!_selectionVisible)
            {
                _selection.gameObject.SetActive(false);
                return;
            }
            RowView row = _order[index];
            bool wasHidden = !_selection.gameObject.activeSelf;
            _selectionTargetY = row.TargetY;
            if (wasHidden || !Settings.Transitions.Value)
            {
                _selectionY = _selectionTargetY;
            }
            _selection.gameObject.SetActive(true);
            _selection.SetAsFirstSibling();

            // Keep the selected row, and the heading just above it, inside the visible window.
            float top = row.TargetY;
            if (index > 0 && _order[index - 1].Kind == PanelRow.RowKind.Heading)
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
            _targetScroll = Mathf.Clamp(_targetScroll, 0f, Mathf.Max(0f, _contentHeight - _viewportHeight));
            if (!Settings.Transitions.Value)
            {
                _scroll = _targetScroll;
            }
            _moving = true;
        }

        private void Configure(RowView row, PanelRow model)
        {
            row.Kind = model.Kind;
            switch (model.Kind)
            {
                case PanelRow.RowKind.Item:
                    row.Height = ItemHeight;
                    bool icons = Settings.ShowIcons.Value;
                    row.IconBack.gameObject.SetActive(icons);
                    float textLeft = icons ? Pad + IconWidth + 8f : Pad + 6f;
                    Place(row.Left, textLeft, Pad + 58f);
                    Place(row.Right, Width - Pad - 56f, Pad);
                    row.Left.fontSize = 12f;
                    row.Left.characterSpacing = 0f;
                    row.Left.fontStyle = FontStyles.Normal;
                    row.Left.alignment = TextAlignmentOptions.MidlineLeft;
                    row.Left.color = model.Busy ? DimText : TextColor;
                    row.Right.color = DimText;
                    row.Right.gameObject.SetActive(true);
                    row.Underline.gameObject.SetActive(false);
                    if (row.Item != model.Item)
                    {
                        UnbindIcon(row);
                        row.Item = model.Item;
                        row.Left.text = ItemName(model.Item);
                        if (icons)
                        {
                            BindIcon(row, model.Item);
                        }
                    }
                    else if (icons && row.BoundIcon == null)
                    {
                        BindIcon(row, model.Item);
                    }
                    row.Right.text = ItemRight(model.Item);
                    break;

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
                    row.Left.alignment = TextAlignmentOptions.MidlineLeft;
                    row.Left.color = DimText;
                    row.Left.text = model.Text;
                    row.Right.gameObject.SetActive(false);
                    row.Underline.gameObject.SetActive(false);
                    return;
            }
            row.Right.alignment = TextAlignmentOptions.MidlineRight;
            row.Right.fontSize = 10.5f;
        }

        private static void Place(TextMeshProUGUI text, float left, float right)
        {
            RectTransform rect = text.rectTransform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.offsetMin = new Vector2(left, 0f);
            rect.offsetMax = new Vector2(-right, 0f);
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

        private static string ItemRight(Item item)
        {
            string quantity = Settings.ShowQuantities.Value && item.StackObjectsCount > 1 ? "x" + item.StackObjectsCount : null;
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
                ItemIcon icon = ItemViewFactory.LoadItemIcon(item);
                row.BoundIcon = icon;
                ApplyIcon(row);
                if (icon != null && icon.Changed != null)
                {
                    row.UnbindIcon = icon.Changed.Subscribe(() => ApplyIcon(row));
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

            PlaceOnScreen();
            float dt = Time.unscaledDeltaTime;

            if (_searching)
            {
                // Indeterminate: the game does not expose how far a search has got, so nothing
                // here pretends to know.
                _barPhase = (_barPhase + dt * 0.55f) % 1f;
                float track = _barTrack.rect.width;
                float segment = _barSegment.sizeDelta.x;
                _barSegment.anchoredPosition = new Vector2(Mathf.Lerp(-segment, track, _barPhase), 0f);
                float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4f);
                foreach (RowView row in _order)
                {
                    if (row.Kind == PanelRow.RowKind.Pending)
                    {
                        row.Left.alpha = pulse;
                    }
                }
            }

            if (!_moving)
            {
                return;
            }

            bool still = true;
            _alpha = Approach(_alpha, _targetAlpha, FadeSpeed, dt, ref still);
            _group.alpha = _alpha * _visibility;
            if (_targetAlpha <= 0f && _alpha <= 0.001f)
            {
                Hide();
                return;
            }

            _scroll = Approach(_scroll, _targetScroll, MoveSpeed, dt, ref still);
            _content.anchoredPosition = new Vector2(0f, _scroll);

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
                _selectionY = Approach(_selectionY, _selectionTargetY, MoveSpeed * 1.4f, dt, ref still);
                _selection.anchoredPosition = new Vector2(0f, -_selectionY);
            }

            _moving = !still;
        }

        private static void Apply(RowView row)
        {
            row.Rect.sizeDelta = new Vector2(0f, row.Height);
            row.Rect.anchoredPosition = new Vector2(0f, -row.Y);
            row.Group.alpha = row.Alpha;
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
            _content.anchoredPosition = new Vector2(0f, _scroll);
            _selectionY = _selectionTargetY;
            _selection.anchoredPosition = new Vector2(0f, -_selectionY);
        }

        private static float Approach(float value, float target, float speed, float dt, ref bool still)
        {
            if (Mathf.Abs(target - value) < 0.01f)
            {
                return target;
            }
            still = false;
            return Mathf.Lerp(value, target, 1f - Mathf.Exp(-speed * dt));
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
            if (!(_rect.parent is RectTransform parent))
            {
                return;
            }
            ApplyOpacity();

            Vector2 size = _rect.sizeDelta;
            float distanceScale = 1f;
            Vector2 target = new Vector2(Settings.OffsetX.Value, Settings.OffsetY.Value);
            CardAnchor.Side side = CardAnchor.Side.None;
            bool anchored = Settings.Placement.Value == CardPlacement.BesideContainer && _anchor != null;
            bool inView = true;

            if (anchored)
            {
                Camera world = Camera.main;
                inView = false;
                if (_anchor.TryGetAnchor(world, out Vector3 point, out side))
                {
                    Vector3 screen = world.WorldToScreenPoint(point);
                    Canvas canvas = _rect.GetComponentInParent<Canvas>();
                    Camera uiCamera = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                        ? canvas.rootCanvas.worldCamera
                        : null;
                    if (screen.z > 0.05f && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, uiCamera, out Vector2 local))
                    {
                        target = local - parent.rect.center;
                        // A touch larger up close, a touch smaller at arm's length, like a thing in the room.
                        distanceScale = Mathf.Clamp(0.9f / Mathf.Max(screen.z, 0.1f), 0.88f, 1.1f);
                        inView = true;
                    }
                }
            }

            float scale = Settings.Scale.Value * distanceScale;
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

            Vector2 half = parent.rect.size * 0.5f;
            if (anchored)
            {
                if (inView)
                {
                    // Seen at all only while some of it is on screen.
                    inView = target.x < half.x && target.x + width > -half.x
                             && target.y - height * 0.5f < half.y && target.y + height * 0.5f > -half.y;
                }
                if (Settings.Transitions.Value)
                {
                    target.y += Mathf.Sin(Time.unscaledTime * (2f * Mathf.PI / FloatPeriod)) * FloatHeight;
                }
            }
            else
            {
                target.x = Mathf.Clamp(target.x, -half.x + 8f, Mathf.Max(-half.x + 8f, half.x - width - 8f));
                target.y = Mathf.Clamp(target.y, -half.y + height * 0.5f + 8f, Mathf.Max(-half.y + height * 0.5f + 8f, half.y - height * 0.5f - 8f));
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
                float t = 1f - Mathf.Exp(-FollowSpeed * Time.unscaledDeltaTime);
                _position = Vector2.Lerp(_position, target, t);
                _scale = Mathf.Lerp(_scale, scale, t);
            }
            _wasInView = inView;
            _rect.anchoredPosition = _position;
            _rect.localScale = Vector3.one * _scale;

            float visibility = inView ? 1f : 0f;
            _visibility = Settings.Transitions.Value
                ? Mathf.MoveTowards(_visibility, visibility, Time.unscaledDeltaTime * 8f)
                : visibility;
            _group.alpha = _alpha * _visibility;
        }

        /// <summary>The card is on screen enough to read: input acts on it only then.</summary>
        public bool IsVisible => gameObject.activeSelf && _visibility > 0.5f && _targetAlpha > 0f;

        private void ApplyOpacity()
        {
            Color plate = Plate;
            plate.a = Settings.Opacity.Value;
            if (_plate.color != plate)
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
                material.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.85f));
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
