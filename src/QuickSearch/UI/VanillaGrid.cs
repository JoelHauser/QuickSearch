using System;
using Comfort.Common;
using EFT;
using EFT.InputSystem;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using UnityEngine;
using UnityEngine.UI;

namespace QuickSearch.UI
{
    /// <summary>
    /// The loot screen's own container view, hosted on the card: a copy of the
    /// <see cref="SearchableItemView"/> the inventory screen shows a loot container with
    /// (InventoryScreen._itemsPanel._simpleStashPanel._simplePanel), shown with the same kind of
    /// item context the inventory screen gives the loot side. Everything inside is the game's: grids,
    /// item views, the unsearched look and search overlay, drag and drop, the context menu, ammo
    /// loading, double-click and Ctrl/Shift-click moves, tooltips, and whatever other mods (UI Fixes)
    /// add to those views.
    /// </summary>
    internal sealed class VanillaGrid
    {
        private static SearchableItemView _template;
        private static bool _reported;

        private GameObject _root;
        private SearchableItemView _view;
        private ItemContext _rootContext;
        private ItemContext _childContext;
        private ItemContext _selectableContext;

        public RectTransform Rect { get; private set; }

        /// <summary>The template from the inventory screen; null when it can't be found (the card falls back to its own grid).</summary>
        public static SearchableItemView Template()
        {
            if (_template != null)
            {
                return _template;
            }
            try
            {
                InventoryScreen screen = MonoBehaviourSingleton<CommonUI>.Instance != null ? MonoBehaviourSingleton<CommonUI>.Instance.InventoryScreen : null;
                SimpleStashPanel stash = screen != null && screen._itemsPanel != null ? screen._itemsPanel._simpleStashPanel : null;
                if (stash == null && screen != null)
                {
                    stash = screen._simpleStashPanel;
                }
                _template = stash != null ? stash._simplePanel : null;
            }
            catch (Exception e)
            {
                Diagnostics.Debug("The loot screen's container view was not found: " + e.Message);
            }
            if (!_reported)
            {
                _reported = true;
                Diagnostics.Debug(_template != null
                    ? "Loot screen container view found: the card hosts the game's own grid."
                    : "Loot screen container view not found: the card draws its own grid.");
            }
            return _template;
        }

        /// <summary>
        /// The game's item UI set up for this player and this container, as the inventory screen does
        /// when it opens on a loot container (InventoryScreenController.ShowAction): the container is
        /// the right-hand side, so quick moves go between it and the player's gear.
        /// </summary>
        public static void ConfigureUi(Player player, InventoryController inventory, CompoundItem container)
        {
            ItemUiContext ui = ItemUiContext.Instance;
            if (ui == null || player == null || inventory == null)
            {
                return;
            }
            IEftSession session = null;
            try
            {
                session = Singleton<ClientApplication<IEftSession>>.Instance?.GetClientBackEndSession();
            }
            catch (Exception)
            {
                // No session object (offline edge case): the UI still works for moves and menus.
            }
            ui.Configure(inventory, player.Profile, session, session?.InsuranceCompany, null, player.HealthController,
                new[] { container }, EItemUiContextType.InventoryScreen, ECursorResult.ShowCursor, null, inventory.Inventory.Equipment);
        }

        public bool Show(Transform parent, SearchableItem item, InventoryController inventory)
        {
            SearchableItemView template = Template();
            if (template == null)
            {
                return false;
            }
            _root = UnityEngine.Object.Instantiate(template.gameObject, parent, false);
            _root.name = "QuickSearch loot view";
            _root.SetActive(true);
            _view = _root.GetComponent<SearchableItemView>();
            Rect = _root.transform.Cast<RectTransform>();
            Rect.anchorMin = Rect.anchorMax = new Vector2 { x = 0f, y = 1f };
            Rect.pivot = new Vector2 { x = 0f, y = 1f };
            Rect.anchoredPosition = UMath.Vector2Zero;
            Rect.localScale = UMath.Vector3One;
            Rect.localRotation = UMath.QuaternionIdentity;

            _rootContext = new DefaultItemContext(inventory.Inventory.Equipment, EItemViewType.Inventory);
            _childContext = _rootContext.CreateChild(item);
            _selectableContext = InventorySelectableItemContext.CreateFromDefaultContext(_childContext);
            _view.Show(item, _selectableContext, inventory, null, ItemUiContext.Instance);
            return true;
        }

        /// <summary>The loot screen's container panel is about this wide; the view lays itself out against it.</summary>
        private const float LayoutWidth = 640f;

        /// <summary>Tall enough that the view's own scroll area holds the whole container, as the loot screen's panel does.</summary>
        private const float LayoutHeight = 1400f;

        /// <summary>Space kept around the grids, as the loot screen leaves it.</summary>
        private const float Margin = 1f;

        private static bool _measureReported;
        private static bool _gridReported;

        /// <summary>
        /// Where the container's grids are inside the view, relative to its top left (x right, y down),
        /// after laying it out at the loot screen's width. Only this part is shown on the card: the
        /// panel chrome around it (header bars) belongs to the loot screen's layout, not the card.
        /// </summary>
        public Rect GridArea { get; private set; }

        /// <summary>The size of the part shown on the card at scale 1.</summary>
        public Vector2 Measure()
        {
            if (Rect == null)
            {
                return UMath.Vector2Zero;
            }
            if (UMath.Abs(Rect.sizeDelta.x - LayoutWidth) > 0.5f || UMath.Abs(Rect.sizeDelta.y - LayoutHeight) > 0.5f)
            {
                Rect.sizeDelta = new Vector2 { x = LayoutWidth, y = LayoutHeight };
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(Rect);

            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            var corners = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3>(4); // IL2CPP array: filled in place
            // Only what is showing: the view keeps a hidden spare grid template, and before the
            // search opens the container it shows its 'unsearched' panel instead of the grids.
            bool anyGrid = false;
            foreach (GridView grid in _root.GetComponentsInChildren<GridView>(false))
            {
                anyGrid = true;
            }
            foreach (RectTransform rect in Shown(anyGrid))
            {
                if (rect == null || UMath.Width(rect.rect) < 1f || UMath.Height(rect.rect) < 1f)
                {
                    continue;
                }
                rect.GetWorldCorners(corners);
                foreach (Vector3 corner in corners)
                {
                    Vector3 local = Rect.InverseTransformPoint(corner);
                    // Rect's pivot is its top left: x grows right, y grows up (so down is negative).
                    minX = UMath.Min(minX, local.x);
                    maxX = UMath.Max(maxX, local.x);
                    minY = UMath.Min(minY, -local.y);
                    maxY = UMath.Max(maxY, -local.y);
                }
            }
            Rect area = minX < maxX && minY < maxY
                ? new Rect(minX - Margin, minY - Margin, maxX - minX + 2f * Margin, maxY - minY + 2f * Margin)
                : new Rect(0f, 0f, UMath.Min(LayoutWidth, UMath.Width(Rect.rect)), UMath.Height(Rect.rect));
            GridArea = area;

            if ((!_measureReported || (anyGrid && !_gridReported)) && Diagnostics.Enabled)
            {
                _measureReported = true;
                _gridReported |= anyGrid;
                Diagnostics.Debug("Loot view laid out at " + UMath.Size(Rect.rect) + "; grids at " + area + ". Parts: " + Dump(Rect, 0));
            }
            return UMath.Size(area);
        }

        private System.Collections.Generic.IEnumerable<RectTransform> Shown(bool grids)
        {
            if (grids)
            {
                foreach (GridView grid in _root.GetComponentsInChildren<GridView>(false))
                {
                    yield return grid.transform?.TryCast<RectTransform>();
                }
                yield break;
            }
            foreach (RectTransform child in _root.GetComponentsInChildren<RectTransform>(false))
            {
                if (child.name == "Unsearched Panel")
                {
                    yield return child;
                }
            }
        }

        private readonly System.Collections.Generic.List<RectTransform> _watched = new System.Collections.Generic.List<RectTransform>();
        private int _watchedCount = -1;
        private readonly Vector3[] _probe = new Vector3[4];
        private Vector2 _lastSpan;

        /// <summary>
        /// Loot grids grow (stretch) as the game lays them out and fills them; true when the grids'
        /// span changed since the last measure, so the card lays itself out again. Cheap: a few
        /// corner reads a frame, no searches unless the number of grids changed.
        /// </summary>
        public bool GridsChanged()
        {
            if (_root == null)
            {
                return false;
            }
            int count = _root.GetComponentsInChildren<GridView>(false).Length;
            if (count != _watchedCount)
            {
                _watchedCount = count;
                _watched.Clear();
                foreach (GridView grid in _root.GetComponentsInChildren<GridView>(false))
                {
                    _watched.Add(grid.transform?.TryCast<RectTransform>());
                }
                return true;
            }
            float width = 0f, height = 0f;
            foreach (RectTransform rect in _watched)
            {
                if (rect != null)
                {
                    width += UMath.Width(rect.rect);
                    height += UMath.Height(rect.rect);
                }
            }
            var span = new Vector2 { x = width, y = height };
            if (UMath.SqrMagnitude((UMath.Sub(span, _lastSpan))) > 1f)
            {
                _lastSpan = span;
                return true;
            }
            return false;
        }
        /// <summary>The game's view of an item in this container, if it is showing.</summary>
        public RectTransform FindView(Item item)
        {
            if (_root == null || item == null)
            {
                return null;
            }
            foreach (GridItemView view in _root.GetComponentsInChildren<GridItemView>(false))
            {
                if (view.Item == item)
                {
                    return view.transform?.TryCast<RectTransform>();
                }
            }
            return null;
        }

        /// <summary>The view's parts for the log: name, shown or not, size, position; four levels deep.</summary>
        private static string Dump(Transform node, int depth)
        {
            var text = new System.Text.StringBuilder();
            text.Append(node.name);
            if (!node.gameObject.activeSelf)
            {
                text.Append(" (off)");
            }
            if (node?.TryCast<RectTransform>() is RectTransform rect)
            {
                text.Append(' ').Append(UMath.Size(rect.rect).ToString("F0")).Append(" at ").Append(rect.anchoredPosition.ToString("F0"));
            }
            if (depth < 4 && node.childCount > 0)
            {
                text.Append(" {");
                for (int i = 0; i < node.childCount && i < 12; i++)
                {
                    text.Append(' ').Append(Dump(node.GetChild(i), depth + 1)).Append(';');
                }
                text.Append(" }");
            }
            return text.ToString();
        }

        public void Close()
        {
            try
            {
                _view?.Close();
            }
            catch (Exception e)
            {
                Diagnostics.Debug("Closing the loot view: " + e.Message);
            }
            if (_root != null)
            {
                UnityEngine.Object.Destroy(_root);
            }
            _root = null;
            _view = null;
            Rect = null;
            foreach (ItemContext context in new[] { _selectableContext, _childContext, _rootContext })
            {
                try
                {
                    context?.Dispose();
                }
                catch (Exception)
                {
                    // Already gone with the view.
                }
            }
            _selectableContext = _childContext = _rootContext = null;
        }
    }
}
