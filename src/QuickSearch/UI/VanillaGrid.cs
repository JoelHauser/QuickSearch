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
            Rect = (RectTransform)_root.transform;
            Rect.anchorMin = Rect.anchorMax = new Vector2(0f, 1f);
            Rect.pivot = new Vector2(0f, 1f);
            Rect.anchoredPosition = Vector2.zero;
            Rect.localScale = Vector3.one;
            Rect.localRotation = Quaternion.identity;

            _rootContext = new DefaultItemContext(inventory.Inventory.Equipment, EItemViewType.Inventory);
            _childContext = _rootContext.CreateChild(item);
            _selectableContext = InventorySelectableItemContext.CreateFromDefaultContext(_childContext);
            _view.Show(item, _selectableContext, inventory, null, ItemUiContext.Instance);
            return true;
        }

        /// <summary>The view's size at scale 1, after its layout has settled.</summary>
        public Vector2 Measure()
        {
            if (Rect == null)
            {
                return Vector2.zero;
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(Rect);
            Vector2 size = Rect.rect.size;
            float width = Mathf.Max(size.x, LayoutUtility.GetPreferredWidth(Rect));
            float height = Mathf.Max(size.y, LayoutUtility.GetPreferredHeight(Rect));
            if (width > 1f && height > 1f && (Mathf.Abs(Rect.sizeDelta.x - width) > 0.5f || Mathf.Abs(Rect.sizeDelta.y - height) > 0.5f))
            {
                Rect.sizeDelta = new Vector2(width, height);
            }
            return new Vector2(width, height);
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
