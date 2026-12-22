# Quick Search: technical notes

Everything below was read from an `ilspycmd` decompile of the **SPT-patched** `Assembly-CSharp.dll`
of SPT 4.1.6 (EFT 0.16.9.40743), from the source of Cabinet Looter 1.0.4, Jacket Looter 1.0.0 and
UI Fixes (main, 695430c, version 6.0.5), on 2026-12-21. None of it has been checked in game yet.

## Target and environment

- Built and verified against **SPT 4.1.6** (`SPTarkov.Server.Core` 4.1.6-RELEASE+731d7a2, `spt-core`
  4.1.6), **EFT 0.16.9.40743**. The brief named 4.1.7, but it could not be checked: the
  `sp-tarkov/build` releases page is archived at 4.1.2, and `forge.sp-tarkov.com` did not resolve from
  the build machine. All the 4.1.x releases seen run on client 40743. If 4.1.7 keeps that client, the
  patch targets below hold. If not, the patches fail at startup with a logged error and the game
  stays vanilla (see *Failure handling*).
- C#, net472, BepInEx 5 + HarmonyX, uGUI and TextMeshPro. Client only: nothing needs the server.

## How vanilla opens and searches a container

1. **Interaction menu.** `GamePlayerOwner.InteractionsChangedHandler` builds an
   `AvailableInteractionState` from `InteractionContextHelper.GetAvailableActions`. For a shut
   `LootableContainer` it adds an action named `"Search"`, disabled when `!container.Operatable`.
2. **Key press.** The interact key is a `ToggleInputKeyCombination(EGameKey.Interact,
   BeginInteracting, EndInteracting)`. `ActionPanel.TranslateCommand` runs
   `SelectedAction.Action()` on **BeginInteracting**. EndInteracting only reaches
   `MoveInputTranslator` → `CurrentManagedState.Cancel()`, which is empty in every state but
   `PlantPlayerState`.
3. **Search action.** It runs `SaveInteractionRayInfo`, `ExecuteInteraction(container, Open)` (the
   opening animation), `SetCallbackForInteraction(cb => OnContainerOpen(...))` and
   `StartBehaviourTimer(DelayToOpenContainer = 0.5 s, TryInteractionCallback)`.
4. **`InteractionContextHelper.OnContainerOpen`** gives up if the player jumped or moved more than
   0.25 m. Otherwise it calls `Player.Interact(itemOwner)` (single player: succeeds at once), then
   `owner.ShowInventoryScreenLoot(rootItem, closeCallback)` and the loot statistics.
   `closeCallback` closes the container's door/lid and restores the approach pose.
   **Cabinet Looter and Jacket Looter prefix this method** to work out their group.
5. **`EftGamePlayerOwner.ShowInventoryScreenLoot`** calls `Player.SetInventoryOpened(true)` (hands
   into the inventory pose, firing blocked, rummage animation) and shows the inventory screen with
   an exit action that runs `SetInventoryOpened(false)` then `closeCallback`.
6. **`SimpleStashPanel.Show`** starts the search, `SearchContents(item)`, if the container
   `!IsSearched`. A partly searched one waits for the player's Search button. On close,
   `SearchableView.Close` calls `StopSearching`.
7. **The search itself** is `SinglePlayerSearchContentOperation : ActiveSearchContentOperation`, run
   on the player's inventory controller. It waits 2 s ("opening", skipped by the elite Attention
   lucky-search roll), marks the container searched, then for each unknown first-level item waits
   `Random(1,3) / (1 + AttentionLootSpeed [+ SearchBuffSpeed])` seconds and calls
   `SetItemAsKnown(item, raiseEvents: true)` → `OnItemFound`. **No part of it touches the UI**: it
   runs headless. One search at a time, two with the elite Search skill
   (`CanStartNewSearchOperation`).
8. **Taking an item** (Ctrl+click, `ItemView`): `ItemUiContext.QuickFindAppropriatePlace` →
   `ItemManipulator.QuickFindAppropriatePlace(item, controller, targets, MoveToAnotherSide,
   simulate: true)`, then `CanExecute`, the `IPossibleDestroyResult` discard-limit check,
   `RunNetworkTransaction`, and `GUISounds.PlayItemSound(itemSound, pickup)`. Failures show as
   `NotificationManager.DisplayWarningNotification(error.GetLocalizedDescription().Localized())`.

## The approach

Quick Search lets steps 1–4 run untouched and replaces only step 5, the screen. The search
(step 7) runs whether a screen is open or not, so Quick Search starts it the way step 6 does and
watches it through the game's own events.

| Hook (`Patches.cs`) | Type | What it does | When it acts |
|---|---|---|---|
| `ActionPanel.TranslateCommand(ECommand)` | prefix | Holds back BeginInteracting on a `"Search"` action of a supported container. On release before the hold time, runs the same action (a tap). At the hold time, arms Quick Search and runs it. | Only for that action |
| `EftGamePlayerOwner.TranslateCommand(ECommand)` | prefix | While the panel is open, takes interact (take), Next/Previous (select), ToggleInventory (Tab) and Escape. Movement, look and lean pass through. | Panel open |
| `EftGamePlayerOwner.ShowInventoryScreenLoot(CompoundItem, Action, bool)` | prefix | An armed Quick Search for this exact loot item (within 5 s) opens its panel instead of the screen and keeps `closeCallback`. | Armed |
| `GamePlayerOwner.InteractionsChangedHandler()` | prefix | Keeps the interaction menu cleared while the panel is open, as the loot screen does. | Panel open |
| `PlayerSearchController.SearchContents(SearchableItem)` | prefix | For 3 s after Tab, refuses a **second** search of a container that already has one running. | Tab handover |

### Why these choices

- **Tap-vs-hold on the game's own commands**, not raw keys. BeginInteracting and EndInteracting come
  from whatever the player bound, so there are no hard-coded keys, and rebinding works.
- **Replacing the screen, not the open.** The opening animation, the 0.25 m distance and jump
  checks, `Player.Interact`, loot statistics, and both looters' `OnContainerOpen` prefixes all run
  exactly as before.
- **`SetInventoryOpened(true)` while open.** It gives the same restrictions and animation as the
  loot screen, with no new rules invented.
- **Takes go to the player's equipment only.** With no screen there is no other side. The game call
  is `ItemManipulator.QuickFindAppropriatePlace`, not `ItemUiContext`'s wrapper. The wrapper reads
  `_leftPanelItem`/`_rightPanelItem` left over from the **last** screen, which could be a body's
  equipment.
- **Event-driven list.** The list rebuilds only on `OnItemFound`, `OnItemSearched`,
  `SearchOperations.ItemsChanged`, and the shown containers' `AddItemEvent`/`RemoveItemEvent`, from
  `GetFirstLevelItems()`: known items in full, unknown ones (after the opening, once `IsSearched`) as grey blocks of their cell size, as `GridItemView.UpdateInfo` draws an unsearched item. The row is keyed by the item, so found turns the grey row into the item in place. `OnItemSearched` fires when the opening ends (`SetItemAsSearched`), which is when the grey rows appear. `OnItemFound` alone isn't enough: it fires only
  on an item's first ever discovery.

### The Tab handover

`ExpandToInventory` lets go of the panel and events, leaves every search running, stops its own
inventory-pose coroutine, and calls `ShowInventoryScreenLoot(item, closeCallback)` itself, with a
bypass flag so its own prefix stays out of the way. The screen:

- sets the inventory pose again and now owns `closeCallback`;
- finds the running search through `SearchOperations` (button and timer show it, with the original
  start time) and shows the items found so far;
- would start a duplicate search only if the container is still inside its 2-second opening
  (`!IsSearched`). Hook 5 refuses that duplicate, so the one running search carries on and no
  progress is lost or gained.

The container doesn't re-open (its door is already open, and nothing calls the Search action
again).

## Cabinet Looter and Jacket Looter

Both mods (same author, same design) prefix `OnContainerOpen`, work out the group, and keep it
in a private static `_pending` session (`CabinetLooter.CabinetSession`,
`JacketLooter.JacketSession`) until their `SimpleStashPanel.Show` postfix takes it. Each session
has `_display` (physical order) and `_searchOrder` (opened first) lists of a nested `Entry` with
`Container`, `Item`, `IsOpened`, and `DrawerIndex`/`CabinetIndex` or `Index`.

`Compat/LooterGroupAdapter.cs` reads that pending session **without changing it**. The shape is
checked once at startup, and an unrecognised version falls back to one container at a time and
says so in F12. So:

- the grouping is the mod's own (cluster mode, radius, wall rays, maximum sizes), and no scan of
  the map is repeated;
- when Tab opens the loot screen, the mod finds its pending session still there and builds its own
  grouped panel; its search chain takes over the running searches;
- the mod's own settings are read from its config: *Search every drawer/jacket automatically*,
  *Resume half-searched*, *Slide drawers open as they are searched*.

While the panel is open, Quick Search runs the same chain those mods run: opened container first,
then their search order, one at a time (two with the elite skill), never restarting one the player
stopped. With Cabinet Looter's slide setting on, it makes the same three door calls that mod makes.
This is the one piece of logic repeated from those mods. Their chain lives in their panel, which
isn't open.

**Proposed improvement:** a small public API in both mods, so reflection isn't needed. See
[INTEROP-API.md](INTEROP-API.md). Not built: changing those repositories needs the owner's
approval.

## UI Fixes

Its patches were read for every system Quick Search touches:

- `ItemManipulator.QuickFindAppropriatePlace` (multi-select order flags, only while its multi-select
  is active) and `ItemManipulator.TryFindMergeableItem` / `Item.IsSameItem` (FIR stacking). Quick
  Search calls `ItemManipulator.QuickFindAppropriatePlace` directly, so these apply to its takes.
- `ItemManipulator.CanTransferTo` (allow putting into unsearched containers). Not relevant to taking
  out.
- `InteractionContextHelper.GetAvailableActions` (removes "Bang & clear"-type door actions). Doors
  only.
- `SimpleStashPanel.Show/Update`, `InventoryScreen.ShowWithTab/Close` (scroll sync, ads, windows).
  These act on the real screen after Tab, as they would anyway.

No UI Fixes setting is read or written, and nothing of it is disabled. Quick Search doesn't patch
anything UI Fixes patches.

## Quick Loot (Forge mod 2656)

It couldn't be examined: `forge.sp-tarkov.com` didn't resolve from the build machine (DNS failure),
and no source repository for it was found. Any overlap or conflict is unknown. If both are
installed and both hook the interaction key, the first to block BeginInteracting wins.

## Fika

Detected and reported as untested. Under Fika, `ClientPlayer.Interact` and the search controller
are networked versions. Quick Search calls the same game methods, but nothing about Fika has been
verified.

## The loot card and reach

- **Placement** (`UI/CardAnchor.cs`): the card is anchored to a world point beside the container's bounds; for a looter group, the whole group. It is **not** kept on screen: turning away takes it out of view (it fades, and take/select are ignored until it is back) and turning back finds it at the same spot. Left and right are measured across the player-to-container line (`Cross(up, toContainer)`), so they depend on position, not look direction. Head turns never move it; walking around the container slides it gently. The tries are right, then left, then above, and with none clear, the front face nearest the eyes, pulled 8 cm toward them. That spot is always in sight, as the player opened the container from there. While transitions are on, a 2-unit float with a 3.2 s period runs on top. A side (right, left or above) is used only if
  rays against `LayersMaskController.HighPolyWithTerrainMask` (the mask the looters use for walls) show nothing between the container and the card's near edge, along the card's width, or between the eyes and the card. Hits on the container's own model don't count. The chosen side is kept while it stays clear, and re-tested 5 times a second.   The card is a screen overlay: the world point is projected with `WorldToScreenPoint` and converted into the canvas, so no geometry ever cuts it. It slides to new positions, and its scale follows distance within 0.88–1.1.
- **Reach**: the game's interaction ray starts `BEHIND_CAST` (0.3 m) behind the eyes and must hit a loot container within `LOOT_RAYCAST_DISTANCE + BEHIND_CAST` (1.3 m), so the container must be within `LOOT_RAYCAST_DISTANCE` (1.0 m) of the eyes. Quick Search closes once the nearest point of the container's interaction collider is farther than `LOOT_RAYCAST_DISTANCE` from the eyes. Both values are read from `EFTHardSettings` at runtime. Facing direction doesn't matter, because turning is covered by "close when looking away". For a group, the nearest container counts.

## Turning away

`QuickSearchSession.UpdateFacing`: when the container's centre has been outside the camera's view for 0.3 s, every running search of the shown containers is stopped (`StopSearching`) and `SetInventoryOpened(false)` brings the hands up. The card stays open. Once the container has been back in view for 0.2 s, `SetInventoryOpened(true)` plays the inventory pose again. With *Resume search when you look back* on, the searches restart (`SearchContents`): the opened container first, then the group chain. With it off, the header reads "F TO SEARCH" and the next interact press restarts them.
A restarted search is the game's own: known items stay known, and the per-item delay of the item in progress starts over (as does the 2-second opening, if it hadn't finished), so no time is gained. Searches ended by turning away are never counted as stopped by the player.

## State machine

`Idle` → (BeginInteracting on Search) **ActivationPending** → (release) vanilla tap / (hold time)
**Armed** → (vanilla opening reaches `ShowInventoryScreenLoot`) **Searching** ⇄ **Complete** →
**Expanding** (Tab) | **Closing** (Escape, out of reach, jump, hands changed, death, another
screen, container removed, empty with auto-close) → **Finished**.

A take is a flag, not a state: while one is in flight a second press is ignored, released by the
transaction's callback or after 3 s.

`ActivationPending` is cancelled without effect if the target changes. `Armed` expires after 5 s:
the opening failed and vanilla already shut the container.

Every way out runs `Close` or `Abort`. Each step there is wrapped separately, so one failure doesn't
skip the rest: stop the searches, unsubscribe every event, fade the panel,
`SetInventoryOpened(false)`, `closeCallback`, `UpdateInteractionCast`. If the raid ends under the
panel (player or owner destroyed), `Abort` lets go of the events and panel and calls no game
callbacks on dead objects.

## Failure handling

- A patch target missing in a different client unpatches all of Quick Search and logs one error,
  leaving the game vanilla.
- An exception in a hook hands the input back to the game, or shows the loot screen instead, and
  closes Quick Search cleanly.
- An unrecognised looter version means its containers show alone.

## Performance

When idle, each frame does two static checks, and each command does one switch. When open:

- per frame, a few distance and validity checks, one screen projection for the card, and the search chain over at most a handful of sections;
- 5 times a second, at most 12 short raycasts for the card's side;
- the list is rebuilt only on game events;
- rows are pooled with no layout groups (hand-placed), and animation code runs only while
  something moves;
- icons come from the game's own icon cache (`ItemViewFactory.LoadItemIcon`), with their `Changed`
  subscription released when a row is reused;
- reflection: one `FieldInfo` set per looter mod, resolved at startup; `GetValue` runs only when a
  panel opens.

No scene searches, no per-frame reflection, no polling.

## Files

| File | Role |
|---|---|
| `QuickSearchPlugin.cs` | Entry point, patch application, per-frame tick |
| `Settings.cs` | F12 menu |
| `ActivationInput.cs` | Tap vs hold |
| `Patches.cs` | The five hooks |
| `QuickSearchController.cs` | Arming, the one live session, the Tab handover, panel ownership |
| `QuickSearchSession.cs` | One open panel: searches, list, selection, takes, every exit |
| `SelectionMath.cs` | Selection rules (pure, unit-tested) |
| `KeyLabels.cs` | Control hints from the player's bindings |
| `UI/QuickSearchPanel.cs`, `UI/PanelRow.cs` | The loot card |
| `UI/CardAnchor.cs` | Where the card hangs (wall checks) and the reach measurement |
| `Compat/*` | Plugin detection, looter group adapter |
| `Diagnostics.cs` | Gated logging |
