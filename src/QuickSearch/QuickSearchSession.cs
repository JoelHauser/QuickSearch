using System;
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
    /// - what is shown: only items the search controller reports as known
    ///   (<see cref="ISearchController.IsItemKnown"/>). Nothing about an undiscovered item is
    ///   read, not even how many there are;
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

        /// <summary>Player's inventory-pose watcher. Looked up softly: a client without it just skips the tidy-up.</summary>
        private static readonly System.Reflection.FieldInfo WaitInventoryField =
            HarmonyLib.AccessTools.Field(typeof(Player), "_waitInventoryCoroutine");

        public readonly EftGamePlayerOwner Owner;
        private readonly Player _player;
        private readonly Player.PlayerInventoryController _inventory;
        private readonly IPlayerSearchController _searcher;
        private readonly LootableContainer _opened;
        private readonly SearchableItem _openedItem;
        private readonly Action _closeCallback;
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
        private object _handsAtStart;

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
        private string _lastNotification;
        private float _lastNotificationAt;

        public QuickSearchSession(EftGamePlayerOwner owner, Player player, Player.PlayerInventoryController inventory,
            IPlayerSearchController searcher, LootableContainer opened, SearchableItem openedItem, Action closeCallback, bool isFakeContainer)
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

        public bool IsInteractive => _state == State.Searching || _state == State.Complete;

        public bool IsFinished => _state == State.Finished;

        /// <summary>The card is on screen. Away from it, take and select do nothing (Escape and Tab still work).</summary>
        private bool CardInView => _panel == null || _panel.IsVisible;

        // ------------------------------------------------------------------ lifecycle

        public void Start(QuickSearchPanel panel)
        {
            _panel = panel;
            _handsAtStart = _player.HandsController;

            // What the loot screen does on opening: the hands go into the inventory pose, which
            // also blocks firing and aiming, exactly as while the loot screen is up.
            _player.SetInventoryOpened(true);
            _inventoryFlagSet = true;

            _searcher.OnItemFound += ItemFound;
            _unsubscribe.Add(() => _searcher.OnItemFound -= ItemFound);
            _searcher.OnItemSearched += ContainerSearched;
            _unsubscribe.Add(() => _searcher.OnItemSearched -= ContainerSearched);
            _unsubscribe.Add(_searcher.SearchOperations.ItemsChanged.Subscribe(MarkDirty));

            var owners = new HashSet<IItemOwner>();
            foreach (ContainerSection section in _display)
            {
                IItemOwner owner = section.Container != null ? section.Container.ItemOwner : null;
                if (owner != null && owners.Add(owner))
                {
                    owner.AddItemEvent += ItemAdded;
                    owner.RemoveItemEvent += ItemRemoved;
                    _unsubscribe.Add(() =>
                    {
                        owner.AddItemEvent -= ItemAdded;
                        owner.RemoveItemEvent -= ItemRemoved;
                    });
                }
            }

            IHealthController health = _player.HealthController;
            if (health != null)
            {
                health.DiedEvent += Died;
                _unsubscribe.Add(() => health.DiedEvent -= Died);
            }
            EftScreenManager screens = EftScreenManager.Instance;
            screens.OnScreenChanged += ScreenChanged;
            _unsubscribe.Add(() => screens.OnScreenChanged -= ScreenChanged);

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
            _panel.Open(_title, KeyLabels.Hints(), _anchor);
            Refresh();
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
            if (!ReferenceEquals(_player.HandsController, _handsAtStart))
            {
                Close("hands changed");
                return;
            }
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
            UpdateSearchChain();

            if (_dirty)
            {
                Refresh();
            }

            if (Settings.CloseWhenEmpty.Value)
            {
                if (_state == State.Complete && !HasAnyItems())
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
                if (WaitInventoryField != null && WaitInventoryField.GetValue(_player) is Coroutine watcher)
                {
                    _player.StopCoroutine(watcher);
                    WaitInventoryField.SetValue(_player, null);
                }
            }, "stop the inventory pose watcher");
            try
            {
                QuickSearchController.OpenLootScreen(Owner, _openedItem, _closeCallback, _isFakeContainer, running.ToArray());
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
                _player.SetInventoryOpened(false);
            }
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
            _rows.Clear();

            int firstItemRow = -1;
            foreach (ContainerSection section in _display)
            {
                bool searching = IsSearching(section);
                bool searched = _searcher.IsSearched(section.Item);
                bool unknown = searched && _searcher.ContainsUnknownItems(section.Item);

                CollectKnownItems(section);
                if (section.Label != null)
                {
                    _rows.Add(PanelRow.Heading(section, section.Label, SectionState(searching, searched, unknown, _itemsBuffer.Count)));
                }
                foreach (Item item in _itemsBuffer)
                {
                    if (firstItemRow < 0)
                    {
                        firstItemRow = _rows.Count;
                    }
                    _rows.Add(PanelRow.ForItem(section, item, item == _transferring));
                }
                if (searching)
                {
                    _rows.Add(PanelRow.Pending(section));
                }
            }

            bool running = AnyRunning();
            if (firstItemRow < 0 && !running)
            {
                _rows.Add(PanelRow.Empty(Paused ? "Search stopped" : _display.Count > 1 ? "Nothing found" : "Empty"));
            }

            ResolveSelection();
            _panel?.SetRows(_rows, _selectedIndex, HeaderStatus(), running);
        }

        private void CollectKnownItems(ContainerSection section)
        {
            _itemsBuffer.Clear();
            if (!_searcher.IsSearched(section.Item))
            {
                return;
            }
            foreach (Item item in section.Item.GetFirstLevelItems())
            {
                // Known items only. Nothing about an undiscovered item is read here.
                if (_searcher.IsItemKnown(item))
                {
                    _itemsBuffer.Add(item);
                }
            }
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
            _selected = _selectedIndex >= 0 ? _rows[_selectedIndex].Item : null;
        }

        public void MoveSelection(int direction)
        {
            if (!IsInteractive || _selectedIndex < 0 || !CardInView)
            {
                return;
            }
            int index = SelectionMath.Move(_selectable, _selectedIndex, direction, Settings.WrapSelection.Value);
            if (index == _selectedIndex)
            {
                return;
            }
            _selectedIndex = index;
            _selected = _rows[index].Item;
            _panel?.SetSelection(index);
            if (Settings.SelectionSound.Value)
            {
                Try(() => Singleton<GUISounds>.Instance.PlayUISound(EUISoundType.MenuDropdownSelect), "play the selection sound");
            }
        }

        private bool HasAnyItems()
        {
            foreach (PanelRow row in _rows)
            {
                if (row.Kind == PanelRow.RowKind.Item)
                {
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------ taking

        /// <summary>
        /// The game's own Ctrl+click from a loot container (ItemView, quick move to the player),
        /// with the player's equipment as the only target, as with no loot screen open there is
        /// no other side. UI Fixes and other mods that change quick moves patch the game call
        /// used here, so their rules apply unchanged.
        /// </summary>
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
            if (_awaitingResume)
            {
                // "Resume by itself" is off: this press carries on the search, the next one takes.
                ResumeSearches("interact pressed");
                return;
            }
            Item item = _selected;
            if (item == null || !IsShownAndKnown(item))
            {
                return;
            }

            OperationResult<IItemOperationResult> result = ItemManipulator.QuickFindAppropriatePlace(
                item, _inventory, new CompoundItem[] { _inventory.Inventory.Equipment },
                ItemManipulator.EMoveItemOrder.MoveToAnotherSide, simulate: true);

            if (result.Failed)
            {
                string text = result.Error is InventoryError inventoryError ? inventoryError.GetLocalizedDescription() : result.Error.ToString();
                if (Diagnostics.Transfers)
                {
                    Diagnostics.Debug("Could not take " + item + ": " + text);
                }
                Notify(text.Localized());
                return;
            }
            if (!_inventory.CanExecute(result.Value))
            {
                if (Diagnostics.Transfers)
                {
                    Diagnostics.Debug("The game refused to move " + item + " now.");
                }
                return;
            }
            if (result.Value is IPossibleDestroyResult destroy && destroy.ItemsDestroyRequired)
            {
                Notify(new DiscardLimitsReachedError(item, destroy.ItemsToDestroy).GetLocalizedDescription());
                return;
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
                if (outcome.Failed)
                {
                    if (Diagnostics.Transfers)
                    {
                        Diagnostics.Debug("Taking " + item + " failed: " + outcome.Error);
                    }
                    Notify("Can't move item".Localized());
                }
            });
            Try(() => Singleton<GUISounds>.Instance.PlayItemSound(sound, EInventorySoundType.pickup), "play the pickup sound");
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

        private void Notify(string text)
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
            Vector3 eyes = ray.origin + ray.direction * behind;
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
                    _player.SetInventoryOpened(true);
                    _inventoryFlagSet = true;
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
            Vector3 centre = collider != null && collider.enabled ? collider.bounds.center : _opened.transform.position;
            Vector3 toContainer = centre - camera.transform.position;
            return toContainer.sqrMagnitude > 0.0001f && Vector3.Angle(camera.transform.forward, toContainer) > LookAwayAngle;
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
