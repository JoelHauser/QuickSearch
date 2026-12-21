using System;
using EFT;
using EFT.InputSystem;
using EFT.Interactive;
using EFT.InventoryLogic;
using EFT.UI;
using QuickSearch.UI;
using TMPro;
using UnityEngine;

namespace QuickSearch
{
    /// <summary>
    /// The one Quick Search that can exist at a time, from being armed by a held key until its
    /// panel has closed. Static entry points for the patches; the work is in
    /// <see cref="QuickSearchSession"/>.
    ///
    /// States, in order: Idle, activation pending (<see cref="ActivationInput"/>), Armed (vanilla
    /// is playing the container's opening, which ends in ShowInventoryScreenLoot), then the
    /// session's own states (Searching, Complete, Transferring, Expanding, Closing).
    /// </summary>
    internal static class QuickSearchController
    {
        /// <summary>How long an armed hold waits for the container's opening to reach the loot screen.</summary>
        private const float ArmTimeout = 5f;

        /// <summary>How long after Tab the second-search guard stays up (the loot screen builds in a few frames).</summary>
        private const float HandoverWindow = 3f;

        private static GamePlayerOwner _armedOwner;
        private static LootableContainer _armedContainer;
        private static Item _armedItem;
        private static float _armedUntil;

        private static QuickSearchSession _session;
        private static QuickSearchPanel _panel;
        private static ActionPanel _actionPanel;

        private static bool _bypassNextShow;
        private static SearchableItem[] _handover;
        private static float _handoverUntil;

        public static bool IsActive => _session != null && _session.IsInteractive;

        public static void Arm(GamePlayerOwner owner, LootableContainer container)
        {
            _armedOwner = owner;
            _armedContainer = container;
            _armedItem = container.ItemOwner != null ? container.ItemOwner.RootItem : null;
            _armedUntil = Time.unscaledTime + ArmTimeout;
        }

        public static void Disarm()
        {
            _armedOwner = null;
            _armedContainer = null;
            _armedItem = null;
        }

        public static bool Owns(GamePlayerOwner owner) => _session != null && _session.Owner == owner;

        public static void NoteActionPanel(ActionPanel panel)
        {
            if (_actionPanel == null && panel != null)
            {
                _actionPanel = panel;
            }
        }

        /// <summary>
        /// From the ShowInventoryScreenLoot prefix. True: Quick Search opens in place of the loot
        /// screen, and vanilla's method is skipped.
        /// </summary>
        public static bool TryTakeOver(EftGamePlayerOwner owner, CompoundItem loot, Action callback, bool isFakeContainer)
        {
            if (_bypassNextShow)
            {
                // Our own call, from Tab: the real loot screen.
                _bypassNextShow = false;
                return false;
            }
            if (_armedItem == null)
            {
                return false;
            }
            bool matches = _armedOwner == owner && _armedItem == loot && Time.unscaledTime <= _armedUntil
                           && _armedContainer != null && loot is SearchableItem;
            LootableContainer container = _armedContainer;
            Disarm();
            if (!matches)
            {
                return false;
            }

            Player player = owner.Player;
            if (player == null || !(player.InventoryController is Player.PlayerInventoryController inventory)
                || !(inventory.SearchController is IPlayerSearchController searcher))
            {
                return false;
            }

            _session?.Abort("replaced");
            var session = new QuickSearchSession(owner, player, inventory, searcher, container, (SearchableItem)loot, callback, isFakeContainer);
            _session = session;
            session.Start(EnsurePanel());
            return true;
        }

        /// <summary>From both input hooks. True: the command was Quick Search's.</summary>
        public static bool TryHandleCommand(ECommand command, out InputNode.ETranslateResult result)
        {
            result = InputNode.ETranslateResult.Ignore;
            QuickSearchSession session = _session;
            if (session == null || !session.IsInteractive)
            {
                return false;
            }
            switch (command)
            {
                case ECommand.BeginInteracting:
                    session.TakeSelected();
                    result = InputNode.ETranslateResult.Block;
                    return true;
                case ECommand.ScrollNext:
                    session.MoveSelection(Settings.InvertScroll.Value ? 1 : -1);
                    result = InputNode.ETranslateResult.Block;
                    return true;
                case ECommand.ScrollPrevious:
                    session.MoveSelection(Settings.InvertScroll.Value ? -1 : 1);
                    result = InputNode.ETranslateResult.Block;
                    return true;
                case ECommand.ToggleInventory:
                    session.ExpandToInventory();
                    result = InputNode.ETranslateResult.BlockAll;
                    return true;
                case ECommand.Escape:
                    session.Close("Escape");
                    result = InputNode.ETranslateResult.BlockAll;
                    return true;
                default:
                    return false;
            }
        }

        public static void Tick()
        {
            if (_armedItem != null && Time.unscaledTime > _armedUntil)
            {
                // The opening never reached the loot screen (stepped away, jumped, the container
                // refused): vanilla has already closed it again.
                Disarm();
            }
            if (_handover != null && Time.unscaledTime > _handoverUntil)
            {
                _handover = null;
            }

            QuickSearchSession session = _session;
            if (session != null)
            {
                try
                {
                    session.Tick();
                }
                catch (Exception e)
                {
                    Diagnostics.Error("Quick Search failed and is closing: " + e);
                    session.Abort("error");
                }
                if (session.IsFinished)
                {
                    _session = null;
                }
            }

            if (_panel != null)
            {
                _panel.Tick();
            }
        }

        /// <summary>
        /// Tab: hand the container to the real loot screen. The session has already let go of its
        /// panel and events but left the searches running; the screen picks them up.
        /// </summary>
        public static void OpenLootScreen(EftGamePlayerOwner owner, SearchableItem item, Action callback, bool isFakeContainer, SearchableItem[] running)
        {
            _handover = running;
            _handoverUntil = Time.unscaledTime + HandoverWindow;
            _bypassNextShow = true;
            try
            {
                owner.ShowInventoryScreenLoot(item, callback, isFakeContainer);
            }
            finally
            {
                _bypassNextShow = false;
            }
        }

        public static bool IsHandingOver(SearchableItem item)
        {
            SearchableItem[] handover = _handover;
            if (handover == null || item == null)
            {
                return false;
            }
            foreach (SearchableItem running in handover)
            {
                if (running == item)
                {
                    return true;
                }
            }
            return false;
        }

        public static void Abort(string reason)
        {
            Disarm();
            ActivationInput.Reset();
            _session?.Abort(reason);
            _session = null;
        }

        public static void Shutdown()
        {
            Abort("shutdown");
            if (_panel != null)
            {
                UnityEngine.Object.Destroy(_panel.gameObject);
                _panel = null;
            }
        }

        /// <summary>
        /// The panel lives on the canvas of the game's interaction menu, so it scales with the
        /// game's UI. It is made once per raid's UI and goes when that UI is destroyed.
        /// </summary>
        private static QuickSearchPanel EnsurePanel()
        {
            if (_panel != null)
            {
                return _panel;
            }
            Transform parent = null;
            TMP_FontAsset font = null;
            if (_actionPanel != null)
            {
                Canvas canvas = _actionPanel.GetComponentInParent<Canvas>();
                parent = canvas != null ? canvas.rootCanvas.transform : _actionPanel.transform.parent;
                if (_actionPanel._itemName != null)
                {
                    font = _actionPanel._itemName.font;
                }
            }
            _panel = QuickSearchPanel.Create(parent, font);
            return _panel;
        }
    }
}
