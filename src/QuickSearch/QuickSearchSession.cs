using System;
using SPTushonka.Reflection.Il2Cpp;
using BepInEx.Configuration;
using System.Collections.Generic;
using Comfort.Common;
using Diz.LanguageExtensions;
using EFT;
using EFT.Communications;
using EFT.HealthSystem;
using EFT.Interactive;
using EFT.InventoryLogic;
using EFT.InventoryLogic.Operations;
using EFT.UI;
using EFT.UI.Screens;
using QuickSearch.Compat;
using QuickSearch.UI;
using UnityEngine;
using EftGrid = EFT.InventoryLogic.Grid;

namespace QuickSearch
{
    /// <summary>
    /// One open Quick Search panel: the container (or looter group) it shows, the game's searches
    /// running for it, the item list and selection, and every way it can end.
    ///
    /// Everything that changes loot goes through the game:
    /// - searching: <see cref="IPlayerSearchController.SearchContents"/>, exactly as the loot
    ///   panel calls it when it opens an unsearched container. Durations, skills, the 2-second
    ///   opening and the discovery order are the game's;
    /// - what is shown: what the loot screen's grid shows. Items the search controller reports
    ///   as known (<see cref="ISearchController.IsItemKnown"/>) in full; the rest, once the
    ///   opening is over, as grey blocks of their cell size, nothing more (GridItemView.UpdateInfo
    ///   hides everything of an unsearched item but its grey background);
    /// - taking: the Ctrl+click sequence of the game's ItemView (quick find, CanExecute, discard
    ///   limits, RunNetworkTransaction, pickup sound), into the player's own equipment.
    ///
    /// The list is rebuilt only when the game reports a change (an item found, a search starting
    /// or ending, an item added to or removed from a shown container), never polled.
    /// </summary>
    internal sealed class QuickSearchSession
    {
        private enum State
        {
            Searching,
            Complete,
            Expanding,
            Closing,
            Finished
        }

        /// <summary>How long one take may wait for its transaction before input is accepted again.</summary>
        private const float TransferTimeout = 3f;

        /// <summary>Degrees off the container beyond which "close when looking away" closes the panel.</summary>
        private const float LookAwayAngle = 70f;

        private const float NotificationRepeat = 1.5f;

        public readonly EftGamePlayerOwner Owner;
        private readonly Player _player;
        private readonly Player.PlayerInventoryController _inventory;
        private readonly IPlayerSearchController _searcher;
        private readonly LootableContainer _opened;
        private readonly SearchableItem _openedItem;
        private readonly Il2CppSystem.Action _closeCallback;
        private readonly bool _isFakeContainer;
        private readonly CardAnchor _anchor;

        private readonly ContainerGroup _group;
        private readonly List<ContainerSection> _display;
        private readonly List<ContainerSection> _searchOrder;
        private readonly string _title;

        private readonly HashSet<ContainerSection> _started = new HashSet<ContainerSection>();
        private readonly HashSet<ContainerSection> _stopped = new HashSet<ContainerSection>();
        private readonly HashSet<ContainerSection> _wasSearching = new HashSet<ContainerSection>();
        private readonly List<Action> _unsubscribe = new List<Action>();

        private readonly List<PanelRow> _rows = new List<PanelRow>();
        private readonly List<Item> _itemsBuffer = new List<Item>();
        private readonly List<bool> _selectable = new List<bool>();
        private readonly List<object> _keys = new List<object>();

        private QuickSearchPanel _panel;
        private State _state;
        private bool _dirty = true;
        private bool _inventoryFlagSet;
        private Player.AbstractHandsController _hands;

        /// <summary>A med, food or drink is in the hands: the card stays up until it is used or the player turns away.</summary>
        private bool _usingItem;

        /// <summary>When the cursor was last up or an item last in use: hands that change just after that are the card's doing.</summary>
        private float _cardUsedAt = -100f;
        private float _poseCheckAt;
        private const float HandsGrace = 3f;

        private Item _selected;
        private int _selectedIndex = -1;

        private Item _transferring;
        private float _transferStarted;

        private float _emptySince = -1f;

        /// <summary>Turned away from the container: searches stopped, hands out of the looting pose.</summary>
        private bool _away;
        private float _awaySince = -1f;
        private float _backSince = -1f;

        /// <summary>Back from turning away with "resume by itself" off: interact carries on searching.</summary>
        private bool _awaitingResume;

        /// <summary>How long the container must be out of view before the search stops, and back in view before it resumes.</summary>
        private const float AwayDelay = 0.3f;
        private const float BackDelay = 0.2f;
        /// <summary>When the interact key went down on the open card; -1 when it isn't held (or the hold was used up).</summary>
        private float _interactDownAt = -1f;

        /// <summary>Take all is running: one take at a time, the next as soon as the last one lands.</summary>
        private bool _takeAll;

        /// <summary>Take all's bar: items there were when it started, items taken since, when it ended (-1: running or idle).</summary>
        private int _takeAllTotal;
        private int _takeAllDone;
        private float _takeAllEndedAt = -1f;

        /// <summary>A tap doesn't light the bar: it starts charging only after this much of the hold.</summary>
        private const float ChargeDelay = 0.12f;

        /// <summary>How long a finished take all keeps its bar full before it empties.</summary>
        private const float FullHold = 0.6f;

        private bool _pointerShown;

        /// <summary>With the cursor up: whether the wheel or the cursor has the selection now.</summary>
        private readonly WheelTurn _wheel = new WheelTurn();

        /// <summary>Toggle mode: the pointer key was pressed to bring the cursor up (kept while turned away).</summary>
        private bool _pointerToggled;

        private string _lastNotification;
        private float _lastNotificationAt;

        public QuickSearchSession(EftGamePlayerOwner owner, Player player, Player.PlayerInventoryController inventory,
            IPlayerSearchController searcher, LootableContainer opened, SearchableItem openedItem, Il2CppSystem.Action closeCallback, bool isFakeContainer)
        {
            Owner = owner;
            _player = player;
            _inventory = inventory;
            _searcher = searcher;
            _opened = opened;
            _openedItem = openedItem;
            _closeCallback = closeCallback;
            _isFakeContainer = isFakeContainer;

            _group = CompatibilityManager.GroupFor(openedItem);
            if (_group != null)
            {
                _display = _group.Display;
                _searchOrder = _group.SearchOrder;
                _title = _group.Title;
            }
            else
            {
                var only = new ContainerSection { Container = opened, Item = openedItem, IsOpened = true };
                _display = new List<ContainerSection> { only };
                _searchOrder = _display;
                _title = ContainerName(opened, openedItem);
            }

            var containers = new List<LootableContainer>();
            foreach (ContainerSection section in _display)
            {
                containers.Add(section.Container);
            }
            _anchor = new CardAnchor(containers);
        }

        /// <summary>The card came back after the inventory it opened was closed: Tab closes it instead of opening the inventory again.</summary>
        public bool FromInventory { get; set; }

        public Player Player => _player;

        public bool IsInteractive => _state == State.Searching || _state == State.Complete;

        public bool IsFinished => _state == State.Finished;

        /// <summary>The card is in front of the player and the hands are in the inventory pose (not turned away).</summary>
        public bool InLootingPose => IsInteractive && !_away;

        /// <summary>The card is on screen. Away from it, take and select do nothing (Escape and Tab still work).</summary>
        private bool CardInView => _panel == null || _panel.IsVisible;

        // ------------------------------------------------------------------ lifecycle

        public void Start(QuickSearchPanel panel)
        {
            _panel = panel;
            _hands = _player.HandsController;

            // What the loot screen does on opening: the hands go into the inventory pose, which
            // also blocks firing and aiming, exactly as while the loot screen is up.
            MeleeGuard.SetPose(_player, true);
            _inventoryFlagSet = true;
            AllowLoading(true);

            // SPT 5: one delegate instance per handler, so the interop's managed-event remove finds
            // the delegate it was given on add.
            Action<Item> itemFound = ItemFound;
            Action<SearchableItem> containerSearched = ContainerSearched;
            _searcher.OnItemFound += itemFound;
            _unsubscribe.Add(() => _searcher.OnItemFound -= itemFound);
            _searcher.OnItemSearched += containerSearched;
            _unsubscribe.Add(() => _searcher.OnItemSearched -= containerSearched);
            Il2CppSystem.Action unsubscribeOperations = _searcher.SearchOperations.ItemsChanged.Subscribe((System.Action)MarkDirty);
            _unsubscribe.Add(() => unsubscribeOperations?.Invoke());

            var owners = new HashSet<IItemOwner>();
            Action<AddItemEventArgs> itemAdded = ItemAdded;
            Action<RemoveItemEventArgs> itemRemoved = ItemRemoved;
            foreach (ContainerSection section in _display)
            {
                IItemOwner owner = section.Container != null ? section.Container.ItemOwner : null;
                if (owner != null && owners.Add(owner))
                {
                    owner.AddItemEvent += itemAdded;
                    owner.RemoveItemEvent += itemRemoved;
                    _unsubscribe.Add(() =>
                    {
                        owner.AddItemEvent -= itemAdded;
                        owner.RemoveItemEvent -= itemRemoved;
                    });
                }
            }

            IHealthController health = _player.HealthController;
            if (health != null)
            {
                Action<EDamageType> died = Died;
                health.DiedEvent += died;
                _unsubscribe.Add(() => health.DiedEvent -= died);
            }
            EftScreenManager screens = EftScreenManager.Instance;
            Action<EEftScreenType> screenChanged = ScreenChanged;
            screens.OnScreenChanged += screenChanged;
            _unsubscribe.Add(() => screens.OnScreenChanged -= screenChanged);

            // The opened container is searched the way the loot panel does it on opening.
            ContainerSection opened = OpenedSection();
            if (!_searcher.IsSearched(_openedItem))
            {
                StartSearch(opened);
            }
            else if (Settings.ResumeInterrupted.Value && _searcher.ContainsUnknownItems(_openedItem) && !IsSearching(opened)
                     && _searcher.CanStartNewSearchOperation())
            {
                StartSearch(opened);
            }

            SetState(State.Searching, "opened " + DescribeTarget());
            _panel.Open(_title, KeyLabels.Hints(FromInventory), _anchor);
            // Drawn from the next Tick on, the game's views one a frame: together they took up to 20 ms.
            _dirty = true;
        }

        /// <summary>Every frame while open. Checks that are cheap; the list is only rebuilt when dirty.</summary>
        public void Tick()
        {
            if (_state == State.Finished)
            {
                return;
            }
            if (_player == null || Owner == null)
            {
                // Destroyed under us: the raid ended.
                Abort("raid ended");
                return;
            }
            if (_state == State.Expanding || _state == State.Closing)
            {
                return;
            }

            if (_player.HealthController == null || !_player.HealthController.IsAlive)
            {
                Close("player died");
                return;
            }
            if (_opened == null || !_opened.gameObject.activeInHierarchy || _opened.ItemOwner == null || _opened.ItemOwner.RootItem != _openedItem)
            {
                Close("container gone");
                return;
            }
            if (HandsTakenAway())
            {
                Close("hands changed");
                return;
            }
            KeepPose();
            if (_player.CurrentStateName == EPlayerState.Jump)
            {
                Close("jumped");
                return;
            }
            if (OutOfReach(out float distance, out float reach))
            {
                Close("out of reach (" + distance.ToString("F2") + " m, reach " + reach.ToString("F2") + " m)");
                return;
            }
            if (Settings.CloseOnLookAway.Value && LookingAway())
            {
                Close("looked away");
                return;
            }

            if (_transferring != null && Time.unscaledTime - _transferStarted > TransferTimeout)
            {
                // The transaction never answered. Its result still lands through the item events.
                _transferring = null;
                _dirty = true;
            }

            UpdateFacing();
            if (!IsInteractive)
            {
                return;
            }
            UpdateSearchChain();

            if (Settings.Style.Value != _style)
            {
                // Card style changed in F12 with the card open: redraw in the new style.
                _dirty = true;
            }
            if (_dirty)
            {
                Refresh();
            }

            if (_hostsUp && _panel != null && (_panel.LootTargetLost || (_lootMissing && Time.unscaledTime >= _lootRetryAt)))
            {
                UpdateLootTarget();
            }
            if (_hostsUp)
            {
                foreach (VanillaGrid host in _hosts.Values)
                {
                    if (host.GridsChanged())
                    {
                        _dirty = true;
                    }
                }
            }
            UpdateHold();
            UpdateTakeAll();
            UpdateFill();
            UpdatePointer();

            if (Settings.CloseWhenEmpty.Value)
            {
                if (_state == State.Complete && !HasAnyItems() && !_usingItem && !QuickSearchController.GameWindowOpen())
                {
                    if (_emptySince < 0f)
                    {
                        _emptySince = Time.unscaledTime;
                    }
                    else if (Time.unscaledTime - _emptySince > 1.2f)
                    {
                        Close("empty");
                    }
                }
                else
                {
                    _emptySince = -1f;
                }
            }
        }

        /// <summary>
        /// The hands changed for something that isn't the card's business (the player drew a weapon or a
        /// grenade with a key). Using an item, and the weapon coming back after it, or equipping something
        /// with the card's cursor keep the card open, as the loot screen stays open for them.
        /// </summary>
        private bool HandsTakenAway()
        {
            if (_usingItem)
            {
                _cardUsedAt = Time.unscaledTime;
            }
            Player.AbstractHandsController hands = _player.HandsController;
            if (hands == null || hands == _hands)
            {
                // Null: between two items.
                return false;
            }
            _hands = hands;
            bool was = _usingItem;
            _usingItem = hands.TryCast<Player.MedsController>() != null || hands.TryCast<Player.QuickUseItemController>() != null;
            if (was != _usingItem && Diagnostics.States)
            {
                Diagnostics.Debug(_usingItem ? "Using an item: the card stays open." : "Item used: hands back.");
            }
            return !_usingItem && Time.unscaledTime - _cardUsedAt > HandsGrace;
        }

        /// <summary>
        /// With new hands (an item used, a weapon equipped) the game asks whether its inventory screen is up and, as
        /// it isn't, takes them out of the looting pose. The card is still up, so put them back, as the loot screen has it.
        /// Never in the middle of the change: it could cut off the animation the game waits for.
        /// </summary>
        private void KeepPose()
        {
            if (!_inventoryFlagSet || _player.IsInventoryOpened || _player.HandsController == null || Time.unscaledTime < _poseCheckAt
                || _player.ProcessStatus != Player.EProcessStatus.None)
            {
                return;
            }
            _poseCheckAt = Time.unscaledTime + 0.5f;
            MeleeGuard.SetPose(_player, true);
            if (Diagnostics.States)
            {
                Diagnostics.Debug("The hands had left the looting pose: put back.");
            }
        }

        /// <summary>Escape, leaving, dying, and every other ordinary end. Restores everything.</summary>
        public void Close(string reason)
        {
            if (_state == State.Closing || _state == State.Finished)
            {
                return;
            }
            SetState(State.Closing, reason);

            // Closing the loot screen interrupts its searches; so does closing this. Found items
            // stay found.
            foreach (ContainerSection section in _display)
            {
                Try(() =>
                {
                    if (IsSearching(section))
                    {
                        _searcher.StopSearching(section.Item.Id);
                    }
                }, "stop a search");
            }
            Detach();
            _panel?.Close();

            // The loot screen's own exit action: hands out of the inventory pose, then the
            // container's close (its lid or door shuts, the pose from approaching is restored).
            Try(RestoreHands, "restore the hands");
            Try(() => _closeCallback?.Invoke(), "close the container");
            Try(() => _player.UpdateInteractionCast(), "refresh interactions");
            _state = State.Finished;
        }

        /// <summary>The raid is gone or something failed: let go of everything that can still be let go of.</summary>
        public void Abort(string reason)
        {
            if (_state == State.Finished)
            {
                return;
            }
            if (_state != State.Closing && _player != null && _player.HealthController != null && Owner != null)
            {
                Close(reason);
                return;
            }
            SetState(State.Closing, reason);
            Detach();
            _panel?.Close();
            Try(RestoreHands, "restore the hands");
            _state = State.Finished;
        }

        /// <summary>
        /// Tab: the same container in the real loot screen, with its searches still running. The
        /// screen's panel finds the running search and shows it (the button, the timer, the items
        /// found so far); Cabinet and Jacket Looter find their prepared group and show it.
        /// </summary>
        public void ExpandToInventory()
        {
            if (!IsInteractive)
            {
                return;
            }
            SetState(State.Expanding, "Tab");

            var running = new List<SearchableItem>();
            foreach (ContainerSection section in _display)
            {
                if (IsSearching(section))
                {
                    running.Add(section.Item);
                }
            }

            Detach();
            _panel?.Close(instant: true);

            // The screen sets the inventory pose again itself and owns the close callback now.
            // The pose's watcher coroutine started for this panel is stopped first, so the screen's
            // own call starts the only one (two would only repeat the same animator calls).
            _inventoryFlagSet = false;
            Try(() =>
            {
                Coroutine watcher = _player._waitInventoryCoroutine;
                if (watcher != null)
                {
                    _player.StopCoroutine(watcher);
                    _player._waitInventoryCoroutine = null;
                }
            }, "stop the inventory pose watcher");
            try
            {
                QuickSearchController.OpenLootScreen(Owner, _openedItem, _closeCallback, _isFakeContainer, running.ToArray(), _opened);
            }
            catch (Exception e)
            {
                Diagnostics.Error("Could not open the loot screen; closing the container: " + e);
                _inventoryFlagSet = true;
                Try(RestoreHands, "restore the hands");
                Try(() => _closeCallback?.Invoke(), "close the container");
            }
            _state = State.Finished;
        }

        private void Detach()
        {
            _takeAll = false;
            _interactDownAt = -1f;
            CancelDrag();
            CursorClip.Release();
            CloseHosts();
            _panel?.SetLootTarget(null);
            SetEventSystem(false);
            if (_pointerShown)
            {
                _pointerShown = false;
                GameCursor.Show(false);
                _panel?.ShowPointer(false);
            }
            _panel?.HideTooltip();
            foreach (Action unsubscribe in _unsubscribe)
            {
                Try(unsubscribe, "unsubscribe");
            }
            _unsubscribe.Clear();
        }

        private void RestoreHands()
        {
            if (_inventoryFlagSet && _player != null)
            {
                _inventoryFlagSet = false;
                AllowLoading(false);
                MeleeGuard.SetPose(_player, false);
            }
        }

        /// <summary>
        /// Packing and unloading magazines: the game refuses both, without a word, unless a loot or inventory
        /// screen is up (InventoryScreen.Show unlocks them, its Close locks them and stops one still running).
        /// The card does the same while the hands are looting.
        /// </summary>
        private void AllowLoading(bool allowed)
        {
            Try(() =>
            {
                _inventory.SetNextProcessLocked(!allowed);
                if (!allowed)
                {
                    _inventory.StopProcesses();
                }
            }, allowed ? "allow loading magazines" : "stop loading magazines");
        }

        // ------------------------------------------------------------------ game events

        private void ItemFound(Item item) => _dirty = true;

        private void ContainerSearched(SearchableItem item) => _dirty = true;

        private void MarkDirty() => _dirty = true;

        private void ItemAdded(AddItemEventArgs args) => _dirty = true;

        private void ItemRemoved(RemoveItemEventArgs args)
        {
            _dirty = true;
            if (args.Status == CommandStatus.Succeed && args.Item == _openedItem)
            {
                // The loot screen closes when its container item goes; so does this.
                Close("container removed");
            }
        }

        private void Died(EDamageType damageType) => Close("player died");

        private void ScreenChanged(EEftScreenType screen)
        {
            if (screen != EEftScreenType.BattleUI && IsInteractive)
            {
                Close("another screen opened (" + screen + ")");
            }
        }

        // ------------------------------------------------------------------ searching

        /// <summary>
        /// The looter mods' search chain, for the containers of a group: one at a time (two with
        /// the elite Search skill, as the game allows), opened container first, then the group's
        /// own order, honouring the mod's own "search automatically" and "resume" settings. A
        /// search that ends with items still hidden was stopped, and is not restarted.
        /// </summary>
        private void UpdateSearchChain()
        {
            bool anySearching = false;
            foreach (ContainerSection section in _searchOrder)
            {
                bool searching = IsSearching(section);
                if (searching)
                {
                    anySearching = true;
                    _wasSearching.Add(section);
                }
                else if (_wasSearching.Remove(section) && IsUnfinished(section) && !Paused)
                {
                    // Ended with items still hidden while the player was facing it: it failed or
                    // was stopped, and is not restarted. A search ended by turning away (which can
                    // take a frame to leave the list) is not counted.
                    _stopped.Add(section);
                }
            }

            if (_group != null && _group.AutoSearch && !Paused && CanStartSearch())
            {
                foreach (ContainerSection section in _searchOrder)
                {
                    if (!section.IsOpened && !_started.Contains(section) && !_stopped.Contains(section)
                        && !IsSearching(section) && NeedsSearch(section))
                    {
                        StartSearch(section);
                        anySearching = true;
                        break;
                    }
                }
            }

            // Paused with something left to search still counts as searching: the card stays a
            // search in progress (and "close empty containers" waits), it is just not running.
            State next = anySearching || ChainWillContinue() || (Paused && AnyUnfinished()) ? State.Searching : State.Complete;
            if (next != _state)
            {
                SetState(next, next == State.Complete ? "search finished" : "searching");
                _dirty = true;
            }
        }

        private bool ChainWillContinue()
        {
            if (_group == null || !_group.AutoSearch)
            {
                return false;
            }
            foreach (ContainerSection section in _searchOrder)
            {
                if (!section.IsOpened && !_started.Contains(section) && !_stopped.Contains(section) && NeedsSearch(section))
                {
                    return true;
                }
            }
            return false;
        }

        private bool CanStartSearch()
        {
            // A search yields a frame before it runs; one started as the player dies would run
            // against a disposed player.
            return _searcher.CanSearch && _searcher.CanStartNewSearchOperation()
                   && _player.HealthController != null && _player.HealthController.IsAlive;
        }

        private void StartSearch(ContainerSection section)
        {
            _started.Add(section);
            _wasSearching.Add(section);
            Diagnostics.Debug("Searching " + (section.Label ?? section.Item.Id.ToString()) + ".");
            _searcher.SearchContents(section.Item);
            if (_group != null && _group.SlideOpen && !section.IsOpened)
            {
                SlideOpen(section);
            }
        }

        /// <summary>
        /// Cabinet Looter's "slide drawers open as they are searched", with the same three door
        /// calls that mod makes, so a cabinet searched here looks as it would searched there.
        /// </summary>
        private void SlideOpen(ContainerSection section)
        {
            LootableContainer drawer = section.Container;
            if (drawer == null || drawer.DoorState != EDoorState.Shut)
            {
                return;
            }
            Try(() =>
            {
                drawer.SetUser(_player);
                drawer.LockForInteraction();
                drawer.Interact(new InteractionResult(EInteractionType.Open));
            }, "slide a drawer open");
        }

        private bool IsSearching(ContainerSection section)
        {
            foreach (SearchContentOperation operation in _searcher.SearchOperations)
            {
                if (operation.Item == section.Item)
                {
                    return true;
                }
            }
            return false;
        }

        private bool NeedsSearch(ContainerSection section)
        {
            if (!_searcher.IsSearched(section.Item))
            {
                return true;
            }
            bool resume = section.IsOpened ? Settings.ResumeInterrupted.Value : _group == null || _group.ResumePartial;
            return resume && _searcher.ContainsUnknownItems(section.Item);
        }

        private bool IsUnfinished(ContainerSection section)
        {
            return !_searcher.IsSearched(section.Item) || _searcher.ContainsUnknownItems(section.Item);
        }

        // ------------------------------------------------------------------ the list

        private void Refresh()
        {
            _dirty = false;

            bool anyRows = false;
            _style = Settings.Style.Value;
            bool lootScreen = _style == CardStyle.LootScreen && !_hostsFailed && VanillaGrid.Template() != null;
            // The loot screen style falls back to the card's own grid if the game's view can't be had.
            bool gridStyle = _style == CardStyle.Grid || (_style == CardStyle.LootScreen && !lootScreen);
            if (lootScreen)
            {
                if (!BuildHosts())
                {
                    _dirty = true;
                    return;
                }
                lootScreen = _hostsUp;
                gridStyle = gridStyle || !lootScreen;
            }
            else
            {
                CloseHosts();
            }
            _rows.Clear();
            int line = -1;
            foreach (ContainerSection section in _display)
            {
                bool searching = IsSearching(section);
                bool searched = _searcher.IsSearched(section.Item);
                bool unknown = searched && _searcher.ContainsUnknownItems(section.Item);

                int known = CollectItems(section);
                if (section.Label != null)
                {
                    // Drawn as grids, a cabinet is a row of drawers with its name over it; in a list every heading says it all.
                    bool named = (lootScreen || gridStyle) && section.LineLabel != null;
                    if (named && section.Line != line)
                    {
                        _rows.Add(PanelRow.Caption(section.Line, section.LineLabel));
                    }
                    line = section.Line;
                    _rows.Add(PanelRow.Heading(section, named ? section.ShortLabel : section.Label, SectionState(searching, searched, unknown, known)));
                }
                if (lootScreen && _hosts.TryGetValue(section, out VanillaGrid host) && host.Rect != null)
                {
                    anyRows = true;
                    long measuring = FrameCost.Now();
                    Vector2 hostSize = host.Measure();
                    FrameCost.Measure += FrameCost.Now() - measuring;
                    PanelRow hostRow = PanelRow.ForHost(section, host.Rect, hostSize);
                    hostRow.HostOffset = UMath.Position(host.GridArea);
                    _rows.Add(hostRow);
                }
                else if (gridStyle && section.Item?.TryCast<CompoundItem>() is CompoundItem compound && compound.Grids != null && compound.Grids.Length > 0)
                {
                    anyRows |= AddGrids(section, compound, searched);
                }
                else
                {
                    foreach (Item item in _itemsBuffer)
                    {
                        anyRows = true;
                        _rows.Add(ItemRow(section, item));
                    }
                }
                if (searching && !searched && !lootScreen && !(gridStyle && _display.Count > 1))
                {
                    // The 2-second opening: the game covers the grid with its loader until then.
                    _rows.Add(PanelRow.Pending(section));
                }
            }

            bool running = AnyRunning();
            if (!anyRows && !running)
            {
                _rows.Add(PanelRow.Empty(Paused ? "Search stopped" : _display.Count > 1 ? "Nothing found" : "Empty"));
            }

            ResolveSelection();
            if (lootScreen)
            {
                BuildLootOrder();
            }
            _panel?.SetRows(_rows, _selectedIndex, HeaderStatus(), running);
            if (lootScreen)
            {
                UpdateLootTarget();
            }
            _panel?.SetTakeAll(HasAnyItems(), _takeAll);
        }

        private PanelRow ItemRow(ContainerSection section, Item item)
        {
            if (!_searcher.IsItemKnown(item))
            {
                return PanelRow.ForUnknown(section, item);
            }
            PanelRow row = PanelRow.ForItem(section, item, item == _transferring);
            row.Examined = Examined(item);
            long started = FrameCost.Now();
            row.Value = ItemValues.For(item, _inventory, row.Examined);
            FrameCost.Values += FrameCost.Now() - started;
            return row;
        }

        /// <summary>
        /// Grid style: each of the container's grids as the loot screen draws it, its items at their
        /// places, in reading order (top row first, left to right) so the wheel moves across the grid
        /// the way the eye does. Before the opening ends the grids show empty, as the game covers them.
        /// </summary>
        private bool AddGrids(ContainerSection section, CompoundItem compound, bool searched)
        {
            bool any = false;
            for (int g = 0; g < compound.Grids.Length; g++)
            {
                EftGrid grid = compound.Grids[g];
                if (grid == null)
                {
                    continue;
                }
                _rows.Add(PanelRow.ForGrid(section, g, grid.GridWidth, grid.GridHeight));
                if (!searched)
                {
                    continue;
                }
                _placed.Clear();
                foreach (KeyValuePair<Item, LocationInGrid> pair in GridItems(grid))
                {
                    _placed.Add(pair);
                }
                _placed.Sort((a, b) => a.Value.y != b.Value.y ? a.Value.y.CompareTo(b.Value.y) : a.Value.x.CompareTo(b.Value.x));
                foreach (KeyValuePair<Item, LocationInGrid> pair in _placed)
                {
                    any = true;
                    _rows.Add(ItemRow(section, pair.Key).At(pair.Value));
                }
            }
            return any;
        }

        private readonly List<KeyValuePair<Item, LocationInGrid>> _placed = new List<KeyValuePair<Item, LocationInGrid>>();
        private CardStyle _style;

        /// <summary>
        /// Every item in the container, in the game's own order (the order the search finds them),
        /// as the loot screen's grid shows them once the opening is over: found items in full,
        /// the rest as grey blocks of their size. Before the opening ends, nothing (the game covers
        /// the grid then). Returns how many are known.
        /// </summary>
        private int CollectItems(ContainerSection section)
        {
            _itemsBuffer.Clear();
            if (!_searcher.IsSearched(section.Item))
            {
                return 0;
            }
            int known = 0;
            foreach (Item item in section.Item.GetFirstLevelItems())
            {
                _itemsBuffer.Add(item);
                if (_searcher.IsItemKnown(item))
                {
                    known++;
                }
            }
            return known;
        }

        private static string SectionState(bool searching, bool searched, bool unknown, int count)
        {
            if (searching)
            {
                return "SEARCHING";
            }
            if (!searched)
            {
                return "NOT SEARCHED";
            }
            if (unknown)
            {
                return "PARTLY SEARCHED";
            }
            return count == 0 ? "EMPTY" : "SEARCHED";
        }

        private string HeaderStatus()
        {
            if (Paused && AnyUnfinished())
            {
                return _awaitingResume ? KeyLabels.InteractKey() + " TO SEARCH" : "SEARCH STOPPED";
            }
            if (_state == State.Searching)
            {
                return "SEARCHING";
            }
            foreach (ContainerSection section in _display)
            {
                if (IsUnfinished(section))
                {
                    return "PARTLY SEARCHED";
                }
            }
            return "SEARCHED";
        }

        /// <summary>
        /// The selection follows its item, not its row: new items appearing above or below never
        /// move it. When the selected item goes (taken, or moved by someone else), the selection
        /// stays at the same place in the list, which is now the next item.
        /// </summary>
        private void ResolveSelection()
        {
            _selectable.Clear();
            _keys.Clear();
            foreach (PanelRow row in _rows)
            {
                _selectable.Add(row.Kind == PanelRow.RowKind.Item);
                _keys.Add(row.Item);
            }
            _selectedIndex = SelectionMath.Resolve(_selectable, _keys, _selected, _selectedIndex);
            if (_pointerShown && !_wheel.Active && _selected == null)
            {
                // The pointer is up over no item: leave nothing highlighted (it picks what it is over).
                _selectedIndex = -1;
            }
            _selected = _selectedIndex >= 0 ? _rows[_selectedIndex].Item : null;
        }

        public void MoveSelection(int direction)
        {
            if (_hostsUp)
            {
                MoveLootSelection(direction);
                return;
            }
            if (!IsInteractive || !CardInView)
            {
                return;
            }
            if (_pointerShown)
            {
                Vector3 mouse = Input.mousePosition;
                _wheel.Take(mouse.x, mouse.y);
            }
            if (_selectedIndex < 0)
            {
                // The cursor was over no item: the first notch shows the selection again, near where it was.
                int shown = SelectionMath.Resolve(_selectable, _keys, _nothing, _lastIndex);
                if (shown >= 0)
                {
                    SelectRow(shown);
                }
                return;
            }
            int index = SelectionMath.Move(_selectable, _selectedIndex, direction, Settings.WrapSelection.Value);
            if (index == _selectedIndex)
            {
                return;
            }
            SelectRow(index);
            if (Settings.SelectionSound.Value)
            {
                Try(() => Singleton<GUISounds>.Instance.PlayUISound(EUISoundType.MenuDropdownSelect), "play the selection sound");
            }
        }

        private static readonly object _nothing = new object();
        private int _lastIndex;

        private void SelectRow(int index)
        {
            _selectedIndex = _lastIndex = index;
            _selected = _rows[index].Item;
            _panel?.HideTooltip();
            _panel?.SetSelection(index);
        }

        private bool HasAnyItems() => NextKnownItem() != null;

        /// <summary>The first found item, container by container in the card's order: what take all and "take next" take.</summary>
        private Item NextKnownItem()
        {
            foreach (ContainerSection section in _display)
            {
                if (!_searcher.IsSearched(section.Item))
                {
                    continue;
                }
                foreach (Item item in section.Item.GetFirstLevelItems())
                {
                    if (item != _transferring && _searcher.IsItemKnown(item))
                    {
                        return item;
                    }
                }
            }
            return null;
        }

        private int CountKnownItems()
        {
            int count = 0;
            foreach (ContainerSection section in _display)
            {
                if (!_searcher.IsSearched(section.Item))
                {
                    continue;
                }
                foreach (Item item in section.Item.GetFirstLevelItems())
                {
                    if (_searcher.IsItemKnown(item))
                    {
                        count++;
                    }
                }
            }
            return count;
        }

        // ------------------------------------------------------------------ taking

        /// <summary>
        /// The game's own Ctrl+click from a loot container (ItemView, quick move to the player),
        /// with the player's equipment as the only target, as with no loot screen open there is
        /// no other side. UI Fixes and other mods that change quick moves patch the game call
        /// used here, so their rules apply unchanged.
        /// </summary>
        /// <summary>
        /// Interact went down on the open card. A tap (released before the take-all hold time)
        /// takes the highlighted item on release; holding takes everything found so far.
        /// </summary>
        public void InteractDown()
        {
            if (!IsInteractive || !CardInView)
            {
                return;
            }
            if (_awaitingResume)
            {
                // "Resume by itself" is off: this press carries on the search, the next one takes.
                ResumeSearches("interact pressed");
                return;
            }
            if (Settings.TakeAllHold.Value <= 0f)
            {
                // Holding is turned off: take at once, as the first builds did.
                TakeSelected();
                return;
            }
            if (_interactDownAt < 0f)
            {
                _interactDownAt = Time.unscaledTime;
            }
        }

        public void InteractUp()
        {
            if (_interactDownAt < 0f)
            {
                return;
            }
            _interactDownAt = -1f;
            TakeSelected();
        }

        private void UpdateHold()
        {
            if (_interactDownAt >= 0f && Time.unscaledTime - _interactDownAt >= Settings.TakeAllHold.Value)
            {
                _interactDownAt = -1f;
                StartTakeAll("interact held");
            }
        }

        /// <summary>Takes every found item, top to bottom, one transaction at a time through the same game call as a single take.</summary>
        public void StartTakeAll(string why)
        {
            if (!IsInteractive || !CardInView || !HasAnyItems())
            {
                return;
            }
            _takeAll = true;
            _takeAllTotal = CountKnownItems();
            _takeAllDone = 0;
            _takeAllEndedAt = -1f;
            if (Diagnostics.Transfers)
            {
                Diagnostics.Debug("Take all (" + why + ").");
            }
        }

        private void UpdateTakeAll()
        {
            if (!_takeAll || _transferring != null || _dirty)
            {
                return;
            }
            if (!IsInteractive || !CardInView)
            {
                // Turned away: take all waits; it carries on when the card is back in view.
                return;
            }
            Item next = NextKnownItem();
            if (next != null && !TryTake(next))
            {
                // Full, or the game refused: stop here, as a player would.
                EndTakeAll();
            }
            else if (next == null)
            {
                EndTakeAll();
            }
        }

        private void EndTakeAll()
        {
            _takeAll = false;
            _takeAllEndedAt = Time.unscaledTime;
        }

        /// <summary>The TAKE ALL bar: charging while interact is held, then filling as items land.</summary>
        private void UpdateFill()
        {
            if (_panel == null)
            {
                return;
            }
            float charge = 0f;
            float hold = Settings.TakeAllHold.Value;
            if (_interactDownAt >= 0f && hold > ChargeDelay)
            {
                charge = (Time.unscaledTime - _interactDownAt - ChargeDelay) / (hold - ChargeDelay);
            }
            float progress = 0f;
            if (_takeAllTotal > 0)
            {
                if (_takeAllEndedAt >= 0f && Time.unscaledTime - _takeAllEndedAt > FullHold)
                {
                    _takeAllTotal = 0;
                }
                else
                {
                    progress = UMath.Max(0.02f, (float)_takeAllDone / _takeAllTotal);
                }
            }
            _panel.SetTakeAllFill(charge, progress);
        }

        /// <summary>A part dragged off a weapon and dropped off the card.</summary>
        public void TakeDropped(Item item)
        {
            if (_transferring == null && !_takeAll)
            {
                TryTake(item);
            }
        }

        public void TakeSelected()
        {
            if (!IsInteractive)
            {
                return;
            }
            if (_transferring != null)
            {
                // A take is in flight: a second press must not send the item twice.
                return;
            }
            if (!CardInView)
            {
                // Turned away from the container: nothing is taken that the player cannot see.
                return;
            }
            if (_hostsUp && _pointerShown && !_wheel.Active)
            {
                // The cursor has the selection: take what it is on. On nothing, the wheel's item, and show which that is.
                if (!SelectUnderCursor())
                {
                    Vector3 mouse = Input.mousePosition;
                    _wheel.Take(mouse.x, mouse.y);
                    UpdateLootTarget();
                }
            }
            Item item = _hostsUp ? (_lootSelected != null && IsShownAndKnown(_lootSelected) ? _lootSelected : NextKnownItem()) : _selected;
            if (item == null || !IsShownAndKnown(item))
            {
                return;
            }
            TryTake(item);
        }

        // ------------------------------------------------------------------ mouse pointer

        /// <summary>The pointer key is held over a card in view: the mouse drives the card's pointer, not the view.</summary>
        public bool PointerActive => _pointerShown && IsInteractive;

        private void UpdatePointer()
        {
            // Read once a frame here; the input hooks use the cached result. A toggle by default:
            // one press brings the cursor up, the next puts it away (it also goes when the card closes).
            bool cursorWanted;
            if (Settings.PointerHold.Value)
            {
                // Letting go in the middle of a drag, or with a menu or amount dialog up, must not pull the
                // cursor out from under it.
                cursorWanted = PointerKeys.Held()
                               || (_pointerShown && (Input.GetMouseButton(0) || Input.GetMouseButtonUp(0) || QuickSearchController.MenuOpen()));
            }
            else
            {
                if (PointerKeys.Pressed() && IsInteractive && !_away && CardInView)
                {
                    _pointerToggled = !_pointerToggled;
                }
                cursorWanted = _pointerToggled;
            }
            // Turned away it goes by itself, and is back when the player is.
            bool active = IsInteractive && !_away && CardInView && cursorWanted;
            if (active != _pointerShown)
            {
                if (!active && _hostsUp && !_wheel.Active && CardInView && !_away)
                {
                    // Put away by the player: the outline comes up on what the cursor was on.
                    SelectUnderCursor();
                }
                _wheel.Release();
                _pointerShown = active;
                GameCursor.Show(active);
                _panel?.ShowPointer(active);
                if (active)
                {
                    CursorClip.ReportNext();
                }
                // The game's own views take the cursor's clicks, drags and right-clicks directly;
                // its own hover highlight replaces the wheel's outline while the cursor is up.
                _panel?.SetInteractive(active && _hostsUp);
                // The battle HUD switches the game's UI event system off for the raid; the console turns
                // it on temporarily the same way while it is open. The cursor does that for the card.
                SetEventSystem(active && _hostsUp);
                if (_hostsUp)
                {
                    UpdateLootTarget();
                }
                if (!active)
                {
                    CancelDrag();
                    _panel?.HideTooltip();
                    // Back to the wheel: the highlight comes back on an item.
                    ResolveSelection();
                    _panel?.SetSelection(_selectedIndex, instant: true);
                }
            }
            KeepCursorOnCard(active);
            if (!active || _panel == null)
            {
                return;
            }
            _cardUsedAt = Time.unscaledTime;
            Vector3 at = Input.mousePosition;
            if (_wheel.Mouse(at.x, at.y, Input.GetMouseButton(0) || Input.GetMouseButton(1)) && _hostsUp)
            {
                // The mouse moved: the game's own highlight under the cursor takes over from the outline.
                UpdateLootTarget();
            }
            if (_hostsUp)
            {
                // Loot screen style: only TAKE ALL is the card's own; everything else is the game's.
                _panel.PointerTarget(out bool onBar);
                if (Input.GetMouseButtonDown(0) && Diagnostics.Enabled && _clicksReported < 3)
                {
                    _clicksReported++;
                    ReportClick();
                }
                // The game's menus open over the card: a click on their button must not press the bar behind
                // it (Discard took everything). Pressed and let go on the bar itself, with nothing in front.
                if (Input.GetMouseButtonDown(0))
                {
                    _pressTakeAll = onBar && !QuickSearchController.MenuOpen() && !_panel.CursorCovered();
                }
                if (Input.GetMouseButtonUp(0))
                {
                    if (_pressTakeAll && onBar)
                    {
                        StartTakeAll("TAKE ALL clicked");
                    }
                    _pressTakeAll = false;
                }
                return;
            }
            int hit = _panel.PointerTarget(out bool onTakeAll);
            bool onItem = hit >= 0 && hit < _selectable.Count && _selectable[hit];
            int wanted = onItem ? hit : -1;
            if (wanted != _selectedIndex && !_wheel.Active)
            {
                // With the pointer, the highlight is simply what is under it: it jumps there at once
                // and goes when the pointer leaves the items (so a taken item's place doesn't
                // hand the highlight to some other item across the grid).
                _selectedIndex = wanted;
                _lastIndex = wanted >= 0 ? wanted : _lastIndex;
                _selected = onItem ? _rows[hit].Item : null;
                _panel.SetSelection(wanted, instant: true);
                if (onItem && Settings.HoverTooltips.Value)
                {
                    _panel.ShowTooltip(TooltipText(_selected));
                }
                else
                {
                    _panel.HideTooltip();
                }
            }
            UpdateMouseButtons(hit, onItem, onTakeAll);
        }

        // ------------------------------------------------------------------ mouse buttons, drag and drop

        /// <summary>Pixels the mouse must move with the button down before a press becomes a drag.</summary>
        private const float DragThreshold = 6f;

        // ------------------------------------------------------------------ the game's own views

        private readonly Dictionary<ContainerSection, VanillaGrid> _hosts = new Dictionary<ContainerSection, VanillaGrid>();
        private bool _hostsUp;
        private bool _hostsFailed;

        private int _hostsNext;

        /// <summary>Makes the game's view of one container a call (one a frame). True once there is none left to make.</summary>
        private bool BuildHosts()
        {
            if (_hostsUp || _hostsFailed || _panel == null)
            {
                return true;
            }
            if (_hostsNext < _display.Count)
            {
                long started = FrameCost.Now();
                if (_hostsNext == 0)
                {
                    Try(() => VanillaGrid.ConfigureUi(_player, _inventory, _openedItem), "set up the game's item UI");
                }
                ContainerSection section = _display[_hostsNext++];
                var host = new VanillaGrid();
                bool shown = false;
                Try(() => shown = host.Show(_panel.HostParent, section.Item, _inventory), "show the loot screen's container view");
                if (shown)
                {
                    _hosts[section] = host;
                }
                else
                {
                    Try(host.Close, "close a loot view");
                }
                FrameCost.Views += FrameCost.Now() - started;
                return false;
            }
            _hostsNext = 0;
            _hostsUp = _hosts.Count > 0;
            _hostsFailed = !_hostsUp;
            if (_hostsUp)
            {
                // The cursor can have come up while the views were being made.
                _panel.SetInteractive(_pointerShown);
                SetEventSystem(_pointerShown);
            }
            return true;
        }

        private void CloseHosts()
        {
            _hostsNext = 0;
            if (!_hostsUp && _hosts.Count == 0)
            {
                return;
            }
            _hostsUp = false;
            _panel?.SetLootTarget(null);
            // First, as the loot screen does: a window whose item context is gone may fail to close.
            Try(WindowInput.CloseItemWindows, "close the game's item windows");
            foreach (VanillaGrid host in _hosts.Values)
            {
                Try(host.Close, "close a loot view");
            }
            _hosts.Clear();
            try
            {
                ItemUiContext.Instance?.CloseAllWindows();
            }
            catch (Exception)
            {
                // The game's 'close all' throws on a window it never made in raid; the open ones are closed above.
            }
            WindowInput.ReleaseLeftovers("after the card closed");
            _panel?.SetInteractive(false);
        }

        // ---- loot screen style: wheel selection over the game's views -----------------------

        /// <summary>Found items in reading order: container by container, grid by grid, top row first, left to right.</summary>
        private readonly List<Item> _lootOrder = new List<Item>();
        private Item _lootSelected;
        private int _lootIndex;

        private void BuildLootOrder()
        {
            _lootOrder.Clear();
            foreach (ContainerSection section in _display)
            {
                if (!_searcher.IsSearched(section.Item) || !(section.Item?.TryCast<CompoundItem>() is CompoundItem compound) || compound.Grids == null)
                {
                    continue;
                }
                foreach (EftGrid grid in compound.Grids)
                {
                    if (grid == null)
                    {
                        continue;
                    }
                    _placed.Clear();
                    foreach (KeyValuePair<Item, LocationInGrid> pair in GridItems(grid))
                    {
                        if (_searcher.IsItemKnown(pair.Key))
                        {
                            _placed.Add(pair);
                        }
                    }
                    _placed.Sort((a, b) => a.Value.y != b.Value.y ? a.Value.y.CompareTo(b.Value.y) : a.Value.x.CompareTo(b.Value.x));
                    foreach (KeyValuePair<Item, LocationInGrid> pair in _placed)
                    {
                        _lootOrder.Add(pair.Key);
                    }
                }
            }
            // The selection follows its item; when it goes (taken), the next item in its place.
            int index = _lootSelected != null ? _lootOrder.IndexOf(_lootSelected) : -1;
            if (index < 0)
            {
                index = _lootOrder.Count == 0 ? -1 : UMath.Clamp(_lootIndex, 0, _lootOrder.Count - 1);
            }
            _lootIndex = UMath.Max(0, index);
            _lootSelected = index >= 0 ? _lootOrder[index] : null;
        }

        private void MoveLootSelection(int direction)
        {
            if (!IsInteractive || !CardInView || _lootOrder.Count == 0)
            {
                return;
            }
            if (_pointerShown && !_wheel.Active)
            {
                // From the cursor to the wheel: on from the item under the cursor. Over none, the first notch only
                // shows where the wheel is.
                bool onItem = SelectUnderCursor();
                Vector3 mouse = Input.mousePosition;
                _wheel.Take(mouse.x, mouse.y);
                UpdateLootTarget();
                if (!onItem && _lootSelected != null)
                {
                    return;
                }
            }
            int index = _lootSelected != null ? _lootOrder.IndexOf(_lootSelected) : -1;
            int next = index < 0 ? 0 : index + direction;
            if (next < 0 || next >= _lootOrder.Count)
            {
                if (!Settings.WrapSelection.Value)
                {
                    return;
                }
                next = (next + _lootOrder.Count) % _lootOrder.Count;
            }
            _lootIndex = next;
            _lootSelected = _lootOrder[next];
            UpdateLootTarget();
            if (Settings.SelectionSound.Value)
            {
                Try(() => Singleton<GUISounds>.Instance.PlayUISound(EUISoundType.MenuDropdownSelect), "play the selection sound");
            }
        }

        /// <summary>Selects the found item under the cursor. False when there is none.</summary>
        private bool SelectUnderCursor()
        {
            if (_panel == null || QuickSearchController.GameWindowOpen())
            {
                return false;
            }
            foreach (VanillaGrid host in _hosts.Values)
            {
                Item item = host.ItemAt(UMath.ToVector2(Input.mousePosition), _panel.UiCamera, _lootOrder);
                if (item != null)
                {
                    _lootSelected = item;
                    _lootIndex = _lootOrder.IndexOf(item);
                    return true;
                }
            }
            return false;
        }

        /// <summary>The selected item's view wasn't there (the game was redrawing it): looked for again shortly.</summary>
        private bool _lootMissing;
        private float _lootRetryAt;

        /// <summary>Points the card's outline at the game's view of the selected item (hidden while the cursor has the selection).</summary>
        private void UpdateLootTarget()
        {
            if (_panel == null)
            {
                return;
            }
            RectTransform target = null;
            bool wanted = (!_pointerShown || _wheel.Active) && _lootSelected != null;
            if (wanted)
            {
                foreach (VanillaGrid host in _hosts.Values)
                {
                    target = host.FindView(_lootSelected);
                    if (target != null)
                    {
                        break;
                    }
                }
            }
            _lootMissing = wanted && target == null;
            _lootRetryAt = Time.unscaledTime + 0.1f;
            _panel.SetLootTarget(target);
        }

        /// <summary>
        /// While the card's cursor is up it stays on the card, except while one of the game's menus,
        /// dialogs or item windows is open (they open past the card's edge).
        /// </summary>
        private void KeepCursorOnCard(bool active)
        {
            if (active && _panel != null && !QuickSearchController.GameWindowOpen() && _panel.TryGetScreenRect(out Rect screen))
            {
                CursorClip.Confine(screen);
            }
            else
            {
                CursorClip.Release();
            }
        }
        private bool _eventSystemOn;

        private void SetEventSystem(bool on)
        {
            if (on == _eventSystemOn)
            {
                return;
            }
            _eventSystemOn = on;
            // SPT 5: Notes, not Console. Both switch the event system on, but while Console is set the game makes every item
            // window (inspect, containers) deaf to the mouse: UIEventSystem.UpdateActiveness and CanProcessWindowInput.
            Try(() => UIEventSystem.Instance.SetTemporaryStatus(UIEventSystem.EInputEnabler.Notes, on), "switch the game's UI event system");
        }

        private int _clicksReported;

        /// <summary>Diagnostics: what the game's event system sees under the cursor on a click (loot screen style).</summary>
        private void ReportClick()
        {
            try
            {
                UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
                if (events == null)
                {
                    Diagnostics.Debug("Click: no EventSystem.");
                    return;
                }
                var data = new UnityEngine.EventSystems.PointerEventData(events) { position = UMath.ToVector2(Input.mousePosition) };
                var hits = new Il2CppSystem.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
                events.RaycastAll(data, hits);
                var text = new System.Text.StringBuilder();
                text.Append("Click at ").Append(Input.mousePosition.ToString("F0")).Append(": EventSystem ").Append(events.name)
                    .Append(events.isActiveAndEnabled ? " (on)" : " (OFF)").Append(", module ")
                    .Append(events.currentInputModule != null ? events.currentInputModule.GetType().Name : "none")
                    .Append(", cursor ").Append(Cursor.visible ? "visible" : "hidden").Append('/').Append(Cursor.lockState)
                    .Append(", ").Append(hits.Count).Append(" hits:");
                for (int i = 0; i < hits.Count && i < 6; i++)
                {
                    text.Append(' ').Append(hits[i].gameObject != null ? hits[i].gameObject.name : "?")
                        .Append(" [").Append(hits[i].module != null ? hits[i].module.name : "?").Append("];");
                }
                if (_panel != null)
                {
                    text.Append(" | ").Append(_panel.DescribeClick(UMath.ToVector2(Input.mousePosition)));
                }
                Diagnostics.Debug(text.ToString());
            }
            catch (Exception e)
            {
                Diagnostics.Debug("Click report failed: " + e.Message);
            }
        }

        private int _pressRow = -1;
        private bool _pressTakeAll;
        private Vector3 _pressAt;
        private Item _dragItem;
        private bool _dragRotated;
        private int _grabX;
        private int _grabY;
        private DefaultItemContext _dragBase;
        private DragItemContext _dragContext;
        private string _lastDropKey;

        /// <summary>
        /// Left button, as on the loot screen: a click takes the item (or presses TAKE ALL); pressing
        /// on an item and moving picks it up, and letting go drops it where the cursor is.
        /// </summary>
        private void UpdateMouseButtons(int hit, bool onItem, bool onTakeAll)
        {
            if (Input.GetMouseButtonDown(0))
            {
                _pressRow = onItem ? hit : -1;
                _pressTakeAll = onTakeAll;
                _pressAt = Input.mousePosition;
            }
            if (_dragItem == null && _pressRow >= 0 && Input.GetMouseButton(0)
                && UMath.SqrMagnitude((UMath.Sub(Input.mousePosition, _pressAt))) > DragThreshold * DragThreshold)
            {
                StartDrag(_pressRow);
            }
            if (_dragItem != null)
            {
                _panel.MoveDrag();
                ShowDropTarget(hit, onItem);
            }
            if (Input.GetMouseButtonUp(0))
            {
                if (_dragItem != null)
                {
                    Drop(hit, onItem);
                }
                else if (_pressTakeAll && onTakeAll)
                {
                    StartTakeAll("TAKE ALL clicked");
                }
                else if (_pressRow >= 0 && hit == _pressRow)
                {
                    TakeSelected();
                }
                _pressRow = -1;
                _pressTakeAll = false;
            }
        }

        private void StartDrag(int row)
        {
            Item item = _rows[row].Item;
            if (item == null || !IsShownAndKnown(item) || _transferring != null)
            {
                _pressRow = -1;
                return;
            }
            _dragItem = item;
            _dragRotated = _rows[row].Rotated;
            _dragBase = new DefaultItemContext(item, EItemViewType.Inventory);
            _dragContext = new DragItemContext(_dragBase, _dragRotated ? ItemRotation.Vertical : ItemRotation.Horizontal);
            _lastDropKey = null;
            _panel.GrabCell(row, out _grabX, out _grabY);
            _panel.BeginDrag(row);
            _panel.HideTooltip();
            Try(() => Singleton<GUISounds>.Instance.PlayItemSound(item.ItemSound, EInventorySoundType.pickup), "play the pickup sound");
        }

        private void CancelDrag()
        {
            if (_dragItem != null)
            {
                _dragItem = null;
                _panel?.EndDrag();
            }
            Try(() => _dragContext?.Dispose(), "dispose the drag");
            Try(() => _dragBase?.Dispose(), "dispose the drag");
            _dragContext = null;
            _dragBase = null;
            _lastDropKey = null;
            _pressRow = -1;
        }

        /// <summary>What a drop here would do, worked out by the game (simulated), and lit green or red.</summary>
        private void ShowDropTarget(int hit, bool onItem)
        {
            // Asked of the game only when the cursor moves to another item or cell.
            int gx = -1;
            int gy = -1;
            int gridRow = onItem ? -1 : _panel.GridUnderCursor(out gx, out gy);
            string key = onItem ? "i" + hit : gridRow < 0 ? "-" : "g" + gridRow + "," + gx + "," + gy;
            if (key == _lastDropKey)
            {
                return;
            }
            _lastDropKey = key;
            OperationResult operation = DropOperation(hit, onItem, out int targetRow, out int cellX, out int cellY, out IntVec2 size);
            if (targetRow < 0)
            {
                _panel.HideDropTarget();
                return;
            }
            bool ok = operation.Succeeded && _inventory.CanExecute(operation.Value);
            _panel.ShowDropTarget(targetRow, cellX, cellY, size.X, size.Y, ok);
        }

        /// <summary>
        /// The loot screen's drop (GridView.CanAccept / AcceptOnce): onto an item, the controller's
        /// ExecutePossibleAction with that item (install a mod, merge a stack, put it in a container);
        /// onto empty cells, the same call with that grid address. Simulated here; run on release.
        /// </summary>
        private OperationResult DropOperation(int hit, bool onItem, out int targetRow, out int cellX, out int cellY, out IntVec2 size)
        {
            targetRow = -1;
            cellX = cellY = 0;
            size = new IntVec2(1, 1);
            Item item = _dragItem;
            if (item == null)
            {
                return new StringError("Nothing dragged");
            }
            DragItemContext drag = _dragContext;
            if (drag == null)
            {
                return new StringError("Nothing dragged");
            }
            if (onItem && hit >= 0)
            {
                Item target = _rows[hit].Item;
                if (target == null || target == item)
                {
                    return new StringError("Same item");
                }
                targetRow = hit;
                return _inventory.ExecutePossibleAction(drag, target, false, true);
            }
            int gridRow = _panel.GridUnderCursor(out int cx, out int cy);
            if (gridRow < 0 || gridRow >= _rows.Count || _rows[gridRow].Kind != PanelRow.RowKind.Grid)
            {
                return new StringError("No target");
            }
            PanelRow model = _rows[gridRow];
            if (!(model.Section?.Item?.TryCast<CompoundItem>() is CompoundItem compound) || compound.Grids == null || model.GridIndex >= compound.Grids.Length)
            {
                return new StringError("No grid");
            }
            EftGrid grid = compound.Grids[model.GridIndex];
            IntVec2 cells = item.CalculateCellSize();
            int w = _dragRotated ? cells.Y : cells.X;
            int h = _dragRotated ? cells.X : cells.Y;
            cellX = UMath.Clamp(cx - _grabX, 0, UMath.Max(0, grid.GridWidth - w));
            cellY = UMath.Clamp(cy - _grabY, 0, UMath.Max(0, grid.GridHeight - h));
            size = new IntVec2(w, h);
            targetRow = gridRow;
            var location = new LocationInGrid(cellX, cellY, _dragRotated ? ItemRotation.Vertical : ItemRotation.Horizontal);
            if (item.Parent != null && (Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase)item.Parent.Container == grid && grid.GetItemLocation(item) == location)
            {
                return new StringError("Same place");
            }
            return _inventory.ExecutePossibleAction(drag, grid.CreateItemAddress(location), false, true);
        }

        private void Drop(int hit, bool onItem)
        {
            Item item = _dragItem;
            if (item == null || !IsShownAndKnown(item) || _transferring != null)
            {
                CancelDrag();
                return;
            }
            Item target = onItem && hit >= 0 ? _rows[hit].Item : null;

            // Ammo onto a magazine loads it, as the loot screen's grid does (GridView.AcceptItem).
            if (item?.TryCast<Ammo>() is Ammo ammo && target?.TryCast<Magazine>() is Magazine magazine && target != item)
            {
                int room = magazine.MaxCount - magazine.Count;
                int count = UMath.Min(ammo.StackObjectsCount, room);
                if (count > 0)
                {
                    Try(() => _inventory.LoadMagazine(ammo, magazine, count).HandleExceptions(), "load the magazine");
                    _dirty = true;
                }
                CancelDrag();
                return;
            }

            OperationResult operation = DropOperation(hit, onItem, out int targetRow, out _, out _, out _);
            CancelDrag();
            if (targetRow < 0)
            {
                return;
            }
            if (operation.Failed)
            {
                if (operation.Error?.TryCast<InventoryError>() is InventoryError inventoryError)
                {
                    Notify(inventoryError.GetLocalizedDescription());
                }
                return;
            }
            if (!_inventory.CanExecute(operation.Value))
            {
                return;
            }
            if (operation.Value?.TryCast<IPossibleDestroyResult>() is IPossibleDestroyResult destroy && destroy.ItemsDestroyRequired)
            {
                Notify(new DiscardLimitsReachedError(item, destroy.ItemsToDestroy).GetLocalizedDescription());
                return;
            }
            if (Diagnostics.Transfers)
            {
                Diagnostics.Debug("Dropping " + item + (target != null ? " onto " + target : " into a free cell") + ": " + operation.Value.GetType().Name + ".");
            }
            _transferring = item;
            _transferStarted = Time.unscaledTime;
            _inventory.RunNetworkTransaction(operation.Value, outcome =>
            {
                if (_transferring == item)
                {
                    _transferring = null;
                }
                _dirty = true;
                if (outcome.Failed)
                {
                    if (Diagnostics.Transfers)
                    {
                        Diagnostics.Debug("Dropping " + item + " failed: " + outcome.Error);
                    }
                    Notify("Can't move item".Localized());
                }
            });
            Try(() => Singleton<GUISounds>.Instance.PlayItemSound(item.ItemSound, EInventorySoundType.drop), "play the drop sound");
        }
        /// <summary>The loot screen's tooltip text for an item (GridItemView.ShowTooltip / GetItemName).</summary>
        private string TooltipText(Item item)
        {
            if (item == null)
            {
                return string.Empty;
            }
            try
            {
                if (!Examined(item))
                {
                    return "Unknown item".Localized();
                }
                string text = Singleton<ItemFactory>.Instance.BriefItemName(item, item.Name.Localized());
                if (item?.TryCast<SingleUseContainer>() != null)
                {
                    text = text + "\n\n<color=red>" + "UI/Inventory/CantUnpackInRaid".Localized() + "</color>";
                }
                return text;
            }
            catch (Exception)
            {
                return item.ShortName.Localized();
            }
        }

        /// <summary>
        /// One take through the game's Ctrl+click path. False when the game refused (no room,
        /// discard limits): the reason is shown as the game shows it.
        /// </summary>
        private bool TryTake(Item item)
        {
            OperationResult<IItemOperationResult> result = ItemManipulator.QuickFindAppropriatePlace(
                item, _inventory, _inventory.Inventory.Equipment.Cast<CompoundItem>().AsIl2CppEnumerable(),
                ItemManipulator.EMoveItemOrder.MoveToAnotherSide, simulate: true);

            if (result.Failed)
            {
                string text = result.Error?.TryCast<InventoryError>() is InventoryError inventoryError ? inventoryError.GetLocalizedDescription() : result.Error.ToString();
                if (Diagnostics.Transfers)
                {
                    Diagnostics.Debug("Could not take " + item + ": " + text);
                }
                Notify(text.Localized());
                return false;
            }
            if (!_inventory.CanExecute(result.Value))
            {
                if (Diagnostics.Transfers)
                {
                    Diagnostics.Debug("The game refused to move " + item + " now.");
                }
                return false;
            }
            if (result.Value?.TryCast<IPossibleDestroyResult>() is IPossibleDestroyResult destroy && destroy.ItemsDestroyRequired)
            {
                Notify(new DiscardLimitsReachedError(item, destroy.ItemsToDestroy).GetLocalizedDescription());
                return false;
            }

            _transferring = item;
            _transferStarted = Time.unscaledTime;
            _dirty = true;
            string sound = item.ItemSound;
            if (Diagnostics.Transfers)
            {
                Diagnostics.Debug("Taking " + item + ".");
            }
            _inventory.RunNetworkTransaction(result.Value, outcome =>
            {
                if (_transferring == item)
                {
                    _transferring = null;
                }
                _dirty = true;
                if (!outcome.Failed && _takeAllTotal > 0 && _takeAllEndedAt < 0f)
                {
                    _takeAllDone++;
                }
                if (outcome.Failed)
                {
                    if (_takeAll)
                    {
                        EndTakeAll();
                    }
                    if (Diagnostics.Transfers)
                    {
                        Diagnostics.Debug("Taking " + item + " failed: " + outcome.Error);
                    }
                    Notify("Can't move item".Localized());
                }
            });
            Try(() => Singleton<GUISounds>.Instance.PlayItemSound(sound, EInventorySoundType.pickup), "play the pickup sound");
            return true;
        }

        /// <summary>The game's examined check for the player (unexamined items show as "???" with values hidden, as on the loot screen).</summary>
        private bool Examined(Item item)
        {
            try
            {
                return _inventory.Examined(item);
            }
            catch (Exception)
            {
                return true;
            }
        }

        private bool IsShownAndKnown(Item item)
        {
            foreach (ContainerSection section in _display)
            {
                if (item.Parent != null && item.Parent.Container != null && item.Parent.Container.ParentItem == section.Item)
                {
                    return _searcher.IsItemKnown(item);
                }
            }
            return false;
        }

        public void Notify(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            if (text == _lastNotification && Time.unscaledTime - _lastNotificationAt < NotificationRepeat)
            {
                return;
            }
            _lastNotification = text;
            _lastNotificationAt = Time.unscaledTime;
            NotificationManager.DisplayWarningNotification(text);
        }

        // ------------------------------------------------------------------ helpers

        private ContainerSection OpenedSection()
        {
            foreach (ContainerSection section in _display)
            {
                if (section.IsOpened)
                {
                    return section;
                }
            }
            return _display[0];
        }

        /// <summary>
        /// The game's own reach for opening a container: its interaction ray starts BEHIND_CAST
        /// behind the eyes and must hit the container within LOOT_RAYCAST_DISTANCE + BEHIND_CAST,
        /// that is, the container must be within LOOT_RAYCAST_DISTANCE of the eyes. The same
        /// limit is applied here to the nearest point of the container (of any container in a
        /// group), whichever way the player is facing. Both values are read from the game.
        /// </summary>
        private bool OutOfReach(out float distance, out float reach)
        {
            EFTHardSettings settings = EFTHardSettings.Instance;
            reach = settings != null ? settings.LOOT_RAYCAST_DISTANCE : 1f;
            float behind = settings != null ? settings.BEHIND_CAST : 0.3f;
            Ray ray = _player.InteractionRay;
            Vector3 eyes = UMath.Add(ray.origin, UMath.Mul(ray.direction, behind));
            distance = _anchor.DistanceFrom(eyes);
            return distance > reach;
        }

        private bool Paused => _away || _awaitingResume;

        private bool AnyRunning()
        {
            foreach (ContainerSection section in _display)
            {
                if (IsSearching(section))
                {
                    return true;
                }
            }
            return false;
        }

        private bool AnyUnfinished()
        {
            foreach (ContainerSection section in _display)
            {
                if (IsUnfinished(section))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Turning away from the container stops its search and brings the hands up (the card stays
        /// open, out of view); turning back puts the hands back in the looting pose and carries on
        /// searching, by itself or on the next interact press. Short delays keep a glance at the edge
        /// of view from flickering it.
        /// </summary>
        private void UpdateFacing()
        {
            bool facing = ContainerInView();
            float now = Time.unscaledTime;
            if (!_away)
            {
                if (facing)
                {
                    _awaySince = -1f;
                }
                else if (_awaySince < 0f)
                {
                    _awaySince = now;
                }
                else if (now - _awaySince >= AwayDelay)
                {
                    GoAway();
                }
            }
            else
            {
                if (!facing)
                {
                    _backSince = -1f;
                }
                else if (_backSince < 0f)
                {
                    _backSince = now;
                }
                else if (now - _backSince >= BackDelay)
                {
                    ComeBack();
                }
            }
        }

        private void GoAway()
        {
            if (_usingItem)
            {
                Close("turned away while using an item");
                return;
            }
            _away = true;
            _awaySince = -1f;
            _backSince = -1f;
            foreach (ContainerSection section in _display)
            {
                if (IsSearching(section))
                {
                    // Not the player's own stop: keep it out of the chain's "stopped" list.
                    _wasSearching.Remove(section);
                    Try(() => _searcher.StopSearching(section.Item.Id), "pause a search");
                }
            }
            // An open menu or inspect window would keep the cursor on screen.
            Try(QuickSearchController.CloseGameWindows, "close the item windows");
            Try(RestoreHands, "bring the hands up");
            if (Diagnostics.States)
            {
                Diagnostics.Debug("Turned away: search stopped, hands up, card stays open.");
            }
            _dirty = true;
        }

        private void ComeBack()
        {
            _away = false;
            _awaySince = -1f;
            _backSince = -1f;
            Try(() =>
            {
                if (!_inventoryFlagSet && _player != null)
                {
                    MeleeGuard.SetPose(_player, true);
                    _inventoryFlagSet = true;
                    AllowLoading(true);
                }
            }, "put the hands back to looting");
            if (Diagnostics.States)
            {
                Diagnostics.Debug("Turned back: hands to looting" + (AnyUnfinished() ? (Settings.ResumeOnLookBack.Value ? ", search resumes." : ", waiting for interact.") : "."));
            }
            if (!AnyUnfinished())
            {
                _awaitingResume = false;
            }
            else if (Settings.ResumeOnLookBack.Value)
            {
                ResumeSearches("turned back");
            }
            else
            {
                _awaitingResume = true;
            }
            _dirty = true;
        }

        /// <summary>
        /// Carries on where the search stopped, the way the game resumes any interrupted search:
        /// items already found stay found; the item it was in the middle of is started over, so no
        /// time is gained. The opened container first, then the group's chain as before.
        /// </summary>
        private void ResumeSearches(string reason)
        {
            _awaitingResume = false;
            ContainerSection opened = OpenedSection();
            if (IsUnfinished(opened) && !IsSearching(opened) && CanStartSearch())
            {
                StartSearch(opened);
            }
            foreach (ContainerSection section in _display)
            {
                if (!section.IsOpened && IsUnfinished(section) && !_stopped.Contains(section))
                {
                    // Let the chain pick it up again (the mod's own auto-search setting still applies).
                    _started.Remove(section);
                }
            }
            Diagnostics.Debug("Search resumed: " + reason + ".");
            _dirty = true;
        }

        /// <summary>The container (its centre) is in front of the camera and on screen.</summary>
        private bool ContainerInView()
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                return true;
            }
            Vector3 view = camera.WorldToViewportPoint(_anchor.Centre());
            return view.z > 0f && view.x > -0.05f && view.x < 1.05f && view.y > -0.05f && view.y < 1.05f;
        }

        private bool LookingAway()
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                return false;
            }
            Collider collider = _opened.GetComponent<Collider>();
            Vector3 centre = collider != null && collider.enabled ? UMath.Center(collider.bounds) : _opened.transform.position;
            Vector3 toContainer = UMath.Sub(centre, camera.transform.position);
            return UMath.SqrMagnitude(toContainer) > 0.0001f && Vector3.Angle(camera.transform.forward, toContainer) > LookAwayAngle;
        }

        private static string ContainerName(LootableContainer container, SearchableItem item)
        {
            string name = null;
            try
            {
                name = item.LocalizedShortName();
                if (string.IsNullOrEmpty(name))
                {
                    name = item.LocalizedName();
                }
            }
            catch (Exception)
            {
                // Localisation not loaded: fall back to the scene name below.
            }
            if (string.IsNullOrEmpty(name))
            {
                name = container.name;
            }
            return name.ToUpperInvariant();
        }

        private string DescribeTarget()
        {
            return _group != null
                ? _group.Source + " group of " + _display.Count + " (" + _opened.name + ")"
                : _opened.name + " (" + _opened.Id + ")";
        }

        private void SetState(State state, string reason)
        {
            if (Diagnostics.States && state != _state)
            {
                Diagnostics.Debug("Quick Search " + _state + " -> " + state + ": " + reason + ".");
            }
            _state = state;
        }

        /// <summary>The grid's items with their cells, as managed pairs (the game's collection is an IL2CPP dictionary).</summary>
        private static IEnumerable<KeyValuePair<Item, LocationInGrid>> GridItems(EftGrid grid)
        {
            foreach (var pair in grid.ContainedItems.Items)
            {
                yield return new KeyValuePair<Item, LocationInGrid>(pair.Key, pair.Value);
            }
        }

        private static void Try(Action action, string what)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Diagnostics.Error("Could not " + what + ": " + e);
            }
        }
    }
}
