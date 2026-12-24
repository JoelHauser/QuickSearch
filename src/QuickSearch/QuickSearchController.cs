using System;
using System.Collections.Generic;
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
        private static Player _lastPlayer;
        private static QuickSearchPanel _panel;
        private static ActionPanel _actionPanel;

        private static bool _bypassNextShow;
        private static SearchableItem[] _handover;
        private static float _handoverUntil;

        public static bool IsActive => _session != null && _session.IsInteractive;

        /// <summary>A part dropped off the card: taken into the player's own gear, as a take from the card is.</summary>
        public static void TakeDropped(Item item) => _session?.TakeDropped(item);

        public static void Notify(string text) => _session?.Notify(text);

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

            return StartSession(owner, container, (SearchableItem)loot, callback, isFakeContainer);
        }

        private static bool StartSession(EftGamePlayerOwner owner, LootableContainer container, SearchableItem loot, Action callback, bool isFakeContainer, bool fromInventory = false)
        {
            Player player = owner.Player;
            if (player == null || !(player.InventoryController is Player.PlayerInventoryController inventory)
                || !(inventory.SearchController is IPlayerSearchController searcher))
            {
                return false;
            }

            _session?.Abort("replaced");
            var session = new QuickSearchSession(owner, player, inventory, searcher, container, loot, callback, isFakeContainer) { FromInventory = fromInventory };
            _session = session;
            session.Start(EnsurePanel());
            return true;
        }

        private static bool ContextMenuUp(ItemUiContext ui) => ui.ContextMenu != null && ui.ContextMenu.gameObject.activeSelf;

        /// <summary>The field, not the SplitDialog property: reading that one makes the dialog.</summary>
        private static SplitDialog Split(ItemUiContext ui) => SplitField?.GetValue(ui) as SplitDialog;

        private static bool SplitUp(ItemUiContext ui)
        {
            SplitDialog split = Split(ui);
            return split != null && split.gameObject.activeSelf;
        }

        private static List<ItemUiContext.WindowData> Windows(ItemUiContext ui) => WindowsField?.GetValue(ui) as List<ItemUiContext.WindowData>;

        // Looked up softly: a client without them only loses "stay free while that window is open".
        private static readonly System.Reflection.FieldInfo SplitField = HarmonyLib.AccessTools.Field(typeof(ItemUiContext), "_splitDialog");
        private static readonly System.Reflection.FieldInfo WindowsField = HarmonyLib.AccessTools.Field(typeof(ItemUiContext), "_windows");

        private static bool Ui(Func<ItemUiContext, bool> test)
        {
            try
            {
                ItemUiContext ui = ItemUiContext.Instance;
                return ui != null && test(ui);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static readonly Func<ItemUiContext, bool> SplitTest = SplitUp;
        private static readonly Func<ItemUiContext, bool> MenuTest = ui => ContextMenuUp(ui) || SplitUp(ui);
        /// <summary>Closes the game's item windows one by one, newest first. One that fails doesn't keep the rest open.</summary>
        public static void CloseItemWindows()
        {
            ItemUiContext ui = ItemUiContext.Instance;
            List<ItemUiContext.WindowData> windows = ui != null ? Windows(ui) : null;
            for (int i = windows != null ? windows.Count - 1 : -1; i >= 0; i--)
            {
                if (i >= windows.Count)
                {
                    continue;
                }
                try
                {
                    if (windows[i].Window != null)
                    {
                        windows[i].Window.Close();
                    }
                }
                catch (Exception e)
                {
                    Diagnostics.Warning("One of the game's item windows did not close cleanly: " + e.Message);
                }
            }
        }

        private static readonly Func<ItemUiContext, bool> WindowTest = ui => MenuTest(ui) || Windows(ui)?.Count > 0;
        private static readonly Func<ItemUiContext, bool> CloseTop = CloseTopWindow;

        /// <summary>The game's context menu or its split (amount) dialog is open.</summary>
        public static bool MenuOpen() => Ui(MenuTest);

        /// <summary>Any of the game's item windows is open: a menu, the split dialog, an inspect or container window.</summary>
        public static bool GameWindowOpen() => Ui(WindowTest);

        /// <summary>Closes the topmost open one of the game's menus and item windows. True if one was open.</summary>
        private static bool CloseGameWindow() => Ui(CloseTop);

        /// <summary>Closes all of the game's menus and item windows. Each one open keeps the cursor on screen.</summary>
        public static void CloseGameWindows()
        {
            for (int i = 0; i < 16 && CloseGameWindow(); i++)
            {
            }
        }

        private static bool CloseTopWindow(ItemUiContext ui)
        {
            if (ContextMenuUp(ui))
            {
                ui.ContextMenu.Close();
                return true;
            }
            if (SplitUp(ui))
            {
                Split(ui).Hide();
                return true;
            }
            List<ItemUiContext.WindowData> windows = Windows(ui);
            if (windows == null || windows.Count == 0)
            {
                return false;
            }
            windows[windows.Count - 1].Window.Close();
            return true;
        }

        /// <summary>The cursor is up because its key is held (F12: hold instead of toggle).</summary>
        public static bool PointerHeld => _session != null && _session.PointerActive && Settings.PointerHold.Value;

        /// <summary>The cursor is up over the card.</summary>
        public static bool PointerUp => _session != null && _session.PointerActive;

        /// <summary>A swing right before or after a card (its hands still in, or coming out of, the looting pose).</summary>
        public static bool BlocksMelee(ECommand command) => MeleeGuard.Blocks(_session != null ? _session.Player : _lastPlayer, command);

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
                    session.InteractDown();
                    result = InputNode.ETranslateResult.Block;
                    return true;
                case ECommand.EndInteracting:
                    // A tap takes on release; holding has already taken everything. The release
                    // still goes on to the game, as in vanilla.
                    session.InteractUp();
                    return false;
                case ECommand.ToggleShooting:
                case ECommand.ToggleAlternativeShooting:
                case ECommand.ReloadWeapon:
                case ECommand.QuickReloadWeapon:
                case ECommand.CheckAmmo:
                case ECommand.CheckChamber:
                case ECommand.CheckFireMode:
                case ECommand.ExamineWeapon:
                case ECommand.FoldStock:
                    if (session.InLootingPose || session.PointerActive)
                    {
                        // Hands are in the inventory pose (as with the loot screen up): no aiming,
                        // firing, reloading or weapon checks until the player looks away or closes.
                        // Left click also belongs to the card pointer while it is up.
                        result = InputNode.ETranslateResult.Block;
                        return true;
                    }
                    return false;
                case ECommand.ToggleDuck:
                    if (session.PointerActive && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)))
                    {
                        // Ctrl belongs to the items (Ctrl+click moves them), also when it is bound to crouch.
                        result = InputNode.ETranslateResult.Block;
                        return true;
                    }
                    return false;
                case ECommand.SelectFirstPrimaryWeapon:
                case ECommand.SelectSecondPrimaryWeapon:
                case ECommand.SelectSecondaryWeapon:
                case ECommand.QuickSelectSecondaryWeapon:
                case ECommand.SelectKnife:
                case ECommand.SelectFastSlot4:
                case ECommand.SelectFastSlot5:
                case ECommand.SelectFastSlot6:
                case ECommand.SelectFastSlot7:
                case ECommand.SelectFastSlot8:
                case ECommand.SelectFastSlot9:
                case ECommand.SelectFastSlot0:
                case ECommand.PressSlot4:
                case ECommand.PressSlot5:
                case ECommand.PressSlot6:
                case ECommand.PressSlot7:
                case ECommand.PressSlot8:
                case ECommand.PressSlot9:
                case ECommand.PressSlot0:
                    if (Ui(SplitTest))
                    {
                        // Typing an amount must not draw a weapon or use an item.
                        result = InputNode.ETranslateResult.Block;
                        return true;
                    }
                    return false;
                case ECommand.EndShooting:
                    if (session.PointerActive)
                    {
                        result = InputNode.ETranslateResult.Block;
                        return true;
                    }
                    return false;
                case ECommand.ScrollNext:
                    session.MoveSelection(Settings.InvertScroll.Value ? 1 : -1);
                    result = InputNode.ETranslateResult.Block;
                    return true;
                case ECommand.ScrollPrevious:
                    session.MoveSelection(Settings.InvertScroll.Value ? -1 : 1);
                    result = InputNode.ETranslateResult.Block;
                    return true;
                case ECommand.ToggleInventory:
                    if (session.FromInventory)
                    {
                        // The inventory has been opened and closed from this card already: Tab now puts the card away.
                        session.Close("Tab after the inventory");
                    }
                    else
                    {
                        session.ExpandToInventory();
                    }
                    result = InputNode.ETranslateResult.BlockAll;
                    return true;
                case ECommand.Escape:
                    if (CloseGameWindow())
                    {
                        // As on the loot screen: Escape closes the open menu or dialog first.
                        result = InputNode.ETranslateResult.BlockAll;
                        return true;
                    }
                    session.Close("Escape");
                    result = InputNode.ETranslateResult.BlockAll;
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>From the TranslateAxes hook: while the card pointer is up, the mouse moves it instead of the view.</summary>
        public static bool TryTakeLook(GamePlayerOwner owner, float[] axes)
        {
            QuickSearchSession session = _session;
            if (session == null || axes == null || axes.Length < 6 || !Owns(owner) || !session.PointerActive)
            {
                return false;
            }
            // The game's axes (MoveInputTranslator.TranslateAxes): 0-1 walking, 2-3 turning with the
            // mouse, 4-5 free look (Alt). While the cursor is up the mouse moves the cursor, not the
            // view; walking is left alone.
            axes[2] = 0f;
            axes[3] = 0f;
            axes[4] = 0f;
            axes[5] = 0f;
            return true;
        }

        /// <summary>From the ShouldLockCursor hook: the card pointer is up for this player.</summary>
        public static bool WantsCursor(PlayerOwner owner)
        {
            QuickSearchSession session = _session;
            return session != null && owner is GamePlayerOwner gamePlayerOwner && Owns(gamePlayerOwner) && session.PointerActive;
        }

        private static EftGamePlayerOwner _returnOwner;
        private static LootableContainer _returnContainer;
        private static SearchableItem _returnItem;
        private static Action _returnCallback;
        private static bool _returnFake;
        private static int _returnFrame;

        /// <summary>The inventory opened with Tab has closed: the card comes back if the container is still in reach, else the container closes as in vanilla.</summary>
        private static void ReturnFromInventory()
        {
            Action callback = _returnCallback;
            EftGamePlayerOwner owner = _returnOwner;
            LootableContainer container = _returnContainer;
            SearchableItem item = _returnItem;
            bool fake = _returnFake;
            _returnCallback = null;
            _returnOwner = null;
            _returnContainer = null;
            _returnItem = null;
            bool back = false;
            try
            {
                back = CanReturn(owner, container, item) && StartSession(owner, container, item, callback, fake, fromInventory: true);
            }
            catch (Exception e)
            {
                Diagnostics.Error("Could not bring the card back after the inventory: " + e);
            }
            if (back)
            {
                Diagnostics.Debug("Inventory closed: the card is back.");
                return;
            }
            try
            {
                callback?.Invoke();
            }
            catch (Exception e)
            {
                Diagnostics.Error("Closing the container after the inventory failed: " + e);
            }
        }

        private static bool CanReturn(EftGamePlayerOwner owner, LootableContainer container, SearchableItem item)
        {
            if (!Settings.Enabled.Value || owner == null || container == null || item == null || _session != null)
            {
                return false;
            }
            Player player = owner.Player;
            if (player == null || player.HealthController == null || !player.HealthController.IsAlive)
            {
                return false;
            }
            if (!container.gameObject.activeInHierarchy || container.ItemOwner == null || container.ItemOwner.RootItem != item)
            {
                return false;
            }
            Camera camera = Camera.main;
            if (camera == null)
            {
                return false;
            }
            float reach = EFTHardSettings.Instance.LOOT_RAYCAST_DISTANCE;
            return new CardAnchor(new[] { container }).DistanceFrom(camera.transform.position) <= reach + 0.05f;
        }

        public static void Tick()
        {
            if (_returnCallback != null && Time.frameCount >= _returnFrame)
            {
                ReturnFromInventory();
            }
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
            if (_prewarmed && _panel == null)
            {
                // The last raid's UI (and the card with it) is gone: warm up again for this one.
                _prewarmed = false;
            }
            if (session == null && !_prewarmed && _actionPanel != null)
            {
                // Build the card and its rows ahead of the first loot of the raid, a piece per frame,
                // starting once the game has shown an interaction prompt (that gives the card its canvas).
                try
                {
                    _prewarmed = _panel == null ? EnsurePanel() == null : _panel.PrewarmStep();
                }
                catch (Exception e)
                {
                    _prewarmed = true;
                    Diagnostics.Debug("Card prewarm skipped: " + e.Message);
                }
            }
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
                    FrameCost.Report();
                    _session = null;
                }
            }
            HandsWatch.Tick(_session?.Player);
            if (_session != null)
            {
                _lastPlayer = _session.Player;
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
        public static void OpenLootScreen(EftGamePlayerOwner owner, SearchableItem item, Action callback, bool isFakeContainer, SearchableItem[] running, LootableContainer container)
        {
            _handover = running;
            _handoverUntil = Time.unscaledTime + HandoverWindow;
            _bypassNextShow = true;
            // Closing the inventory calls the container's close; it is held for a frame so the card
            // can come back instead, while the player is still in reach.
            Action onClose = callback;
            if (container != null)
            {
                onClose = () =>
                {
                    _returnOwner = owner;
                    _returnContainer = container;
                    _returnItem = item;
                    _returnCallback = callback;
                    _returnFake = isFakeContainer;
                    _returnFrame = Time.frameCount + 1;
                };
            }
            try
            {
                owner.ShowInventoryScreenLoot(item, onClose, isFakeContainer);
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
        private static bool _prewarmed;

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
