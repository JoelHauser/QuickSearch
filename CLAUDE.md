# Quick Search -- working notes for Claude

Hold interact on a loot container: a see-through loot card hangs beside the container, the
game's own search fills it, and the player takes items from it; Tab for the full loot screen.
Client only, one BepInEx plugin, GUID `com.mybutthasarash.quicksearch`, DLL `QuickSearch.dll`. Repo
https://github.com/JoelHauser/QuickSearch (renamed from "quicklootr" 2026-12-23; the local folders keep the old name).

How it works and why: `docs/TECHNICAL.md`. Read it before changing a hook. What changed per
version: `CHANGELOG.md`.

## State (2026-12-24)

**SPT 5.0 is out as 1.0.0** (GitHub v1.0.0, branch `spt-5.0`, worktree H:\SPTMods\_spt5\QuickLootr; its CLAUDE.md has where we left off). This branch
is 4.1: **0.4.23 released on GitHub 2026-12-24 (v0.4.23)**, level with 5.0 in features. Release the 4.1 and 5.0 versions separately, each with its own number.

**0.4.23 (2026-12-24): 46 tests, RELEASED, CONFIRMED in FIKA by Joel (34f13520); 4.1.X still has 0.4.22.** A swapped-out part too big for the dragged one's place goes anywhere it fits
in the same grid (`PartDrops.TrySwapElsewhere`, `UI/FreeCells.cs`); no room = "No room here for X" instead of the game's raw error text.
0.4.22 CONFIRMED in FIKA by Joel ("everything works good": moving items, parts, no freeze); it is in 4.1.X and FIKA.

**0.4.22 (2026-12-24): fixes 0.4.21 freezing the game** when a part was dragged onto a filled slot (seen in 4.1.X). Built, 43 tests, unrun (00de2592);
4.1.X held 0.4.21 when this was written: check the hash. Cause: `ItemController.ParentItem => RootItem`, so a container's top item is its own parent and a
hand-written parent loop never ends. Always use `GetAllParentItems()` (stops at `OwnerItself`). The 5.0 `PartDrops.Swap`, v1.0.0 included, has the same
loop, not fixed there; swapping was never confirmed in 5.0. OPEN: Joel also said items in the card couldn't be moved; may have been the freeze itself.

**0.4.21 (2026-12-24): the last 5.0-only features.** Built, 43 tests, INSTALLED in `H:\SPT4.1.X` (7ff02ca6), unrun; FIKA still 0.4.17.
- `PartDrops.cs`: a part on an occupied slot swaps, a part off the card goes to own gear. If the game (or UI Fixes) accepts the drop, it stays out.
- `HandsWatch.WatchOperation`: any weapon action over 25 s is ended. `CloseItemWindows`: the game's item windows close one by one, before the views.
- Not ported: `WindowInput`'s leftover release (SPT 5's window input only).
Check in raid: swap a part, drop a part off the card, inspect a weapon and turn away, reload/check with the card used before.

**0.4.20 (2026-12-23), as in 5.0's 1.0.0.** Built, 43 tests, NOT installed, unrun here; the same code is confirmed in game on 5.0.
- "Spawn an airdrop now" (F12, Debugging; `AirdropTest.cs`): GameWorld.InitAirdrop at the drop point nearest the player.
- One container's cells grow to `GoodCell` (48 units) through `FitMath.GrownCell`: an airdrop crate was drawn at half size.

**0.4.19 (2026-12-23, Joel's raid feedback).** Built, 38 tests, NOT installed, unrun here; the same code is confirmed in game on 5.0.
- Tiny loot with 3 cabinets: the game's "Unsearched Panel" is always 400x125, so 12 of them hit `MaxWidth` and all was shrunk.
  `VanillaGrid.SizeUnsearched` makes it its grid's size (63n+1), label scaled to fit. Tiles are at least 3 cells wide (heading).
- Cursor to wheel: `WheelTurn` (unit tested) says who has the selection while the cursor is up. `SelectUnderCursor` looks up the item
  under the mouse only on a notch, a take or when the cursor goes, never per frame. A missing outline target is retried every 0.1 s.
- Cursor stayed on when turned away: `ConfigureUi` passed `ECursorResult.ShowCursor`, and ItemUiContext is always in the input tree, so
  the game showed the cursor as long as the card was open. Now `Ignore`. `GoAway` closes item windows (each also shows the cursor).
Check in raid: 3 cabinets; mouse then wheel then mouse; turn away and back with the cursor up; the cursor with Tab and with a menu open.

**0.4.18 (2026-12-23, Joel's request): one row per cabinet.** Built, 30 tests, NOT installed, unrun here; confirmed on 5.0. `ContainerSection.Line` =
cabinet index (jackets -1: they still wrap); `UI/TileMath.cs` places the tiles (unit tested), rows share a left edge; the card widens
(`_width`, up to `MaxWidth` 560, then tiles shrink). More than one cabinet: a `Caption` row "CABINET n" over each, drawers just "DRAWER n".

**0.4.17 (performance audit, 2026-12-23): built, 26 tests pass, installed in FIKA 2026-12-23 (95b164e6), the card not used there yet.** Before it (0.4.12 raid log): 90-140 us a
frame, 2.0-3.2 ms per redraw with four drawers, 5-20 ms on opening. What changed:
- `VanillaGrid.GridsChanged` searched the whole hosted view (every item view in it) every frame, per container. It now reads the
  known grids' sizes and searches only every 0.25 s, or while it has no grid / one went away.
- A redraw (each item found) switched each host row's `RectMask2D` off and on (re-clips every graphic in the view), forced a layout of
  every container and re-set unchanged headings. `Configure` now skips hosts and headings already drawn; `Measure` forces a layout only
  after a change. The first redraw no longer always causes a second one.
- Opening: the game's views are made one a frame (`BuildHosts`), rows drawn the frame after, card invisible until then (`_filled`).
  Before, all in one frame: 5-10 ms for one container, 20 ms for four drawers. It was only logged when coming back from the
  inventory; a normal opening ran in the input hook, outside `FrameCost`. Now it all runs in Tick. One view is still the game's own cost.
- The wheel's outline is written only when it moved. "Slow frame" lines now also split out making and measuring the game's view.
Check in the next raid: grids whole and not shifted when the 2-second opening ends, after moving items, and when coming back with Tab;
then compare the "Frame cost" / "Slow frame" lines.


**LEAVING OFF: 0.4.16 installed in `H:\SPT4.1.X FIKA` 2026-12-22 (`BepInEx\plugins\QuickSearch.dll`), not yet run in raid.** 0.4.13 to 0.4.16 are all
unrun on 4.1; the last version run there is 0.4.12. No release yet. The 5.0 version is branch `spt-5.0` (worktree `H:\SPTMods\_spt5\QuickLootr`).

**0.4.16:** `MeleeGuard.cs` + `HandsWatch.WatchSwing`. The hands lock of 0.4.14/0.4.15 was found in 5PT: a right-click on the card swung the melee
weapon through a command only SPT 5 has (`PressAlternativeShooting`), and a swing (`KnifeController.Kick`) in the looting pose never ends; the next weapon
change waits for it for ever. 4.1 has the same Kick code but not that command, and the lock was never seen in FIKA: here it is a precaution.

**0.4.15 and 0.4.14:** safety nets written while looking for that lock, kept: `HandsWatch` ends a part/magazine change over 8 s, a hands lock over 8 s
and a hands item event over 15 s, and logs a warning only when it does; `KeepPose` puts the looting pose back after the hands change (the game drops it, as no
inventory screen is up), never while `ProcessStatus` isn't None.

**0.4.13:** a card that returned from the inventory closes on Tab (`QuickSearchSession.FromInventory`, set in
`ReturnFromInventory`), Joel's request; a card opened from the container still opens the inventory on Tab.

**0.4.12 (installed in FIKA, run in raid 2026-12-22: clean log, Joel: "looks great"):** Joel confirmed 0.4.11 in raid (packing, unloading, attachments, crate shown whole).
Fixed after it: a menu button over TAKE ALL pressed both (`CursorCovered`, press must start on the bar); the 1 px grid lines
flickered at sub-pixel positions, so cells are whole pixels and grids start on them (`PixelScale`, `Snapped`, `SnapToPixels`).

**0.4.11 (confirmed in raid):** the card's window was capped at "Visible rows" x 30 units for every style, so a
5-row crate lost its last row, out of the cursor's reach. Grids are now shown whole (`UI/FitMath.cs`); a card too tall for
the screen is scaled down. Only the list styles still use "Visible rows".

**0.4.10, confirmed in raid.** Joel's 0.4.9 raid: moving items works, packing and unloading did
nothing. Cause: `PlayerInventoryController._nextProcessLocked` starts true and only `InventoryScreen.Show` clears it, so
`LoadMagazine`/`UnloadMagazine` both failed silently. `QuickSearchSession.AllowLoading` clears it with the looting pose and
sets it again (plus `StopProcesses`) in `RestoreHands`, as the screen's Close does.

**0.4.9, confirmed in raid.** Joel's 0.4.8 raid: clicks and the context menu work, dragging
did not. Cause: UI Fixes' force swap key is Alt (`SwapPatches.IsForceSwapPressed`), and he holds Alt for the cursor
(hold mode), so drops on empty cells and ammo onto magazines were refused. Fixed by a postfix on that method (only our Alt held = not pressed; the other Alt key still force-swaps).
- `PointerKeys` reads the key raw (KeyboardShortcut.IsPressed is false while any other key is down).
- `Patches.ApplyItemInput`: ItemView.OnClick (Alt held only for the cursor = plain click), DraggedItemView.OnDrag (icon takes
  the scale of the grid under it), ItemView.ProcessItem (diagnostics: "Dropped ... on ...").
- `HandsTakenAway`: meds/food in hands and the weapon coming back keep the card; drawing a weapon with a key still closes it,
  except within 3 s of the cursor being up. Turning away while using closes it (`GoAway`).
- `AnchorMath.SingleCap` 0.40 m: one container's card hangs at most that far from its middle (a body's search collider is
  ~1.7 m long). A crate wider than 0.8 m is therefore overlapped a little at its end. Groups are not capped.

**0.4.8 (run in raid since).** Clicks never reached the hosted grid (0 raycast hits, 0.4.5 and the
5.0 port) because every pooled row has its own `CanvasGroup` with `blocksRaycasts = false`; the Host row now turns it on
(`TakesClicks`). The card's near edge now sits at the container's visible edge (`CardAnchor.BesideEdge`, `UI/AnchorMath.cs`):
collider corners instead of the world-aligned box, corrected for a raised card being nearer the eyes; Gap 0.02 m, MinLift
0.5 m (0.6 looked far, none sat in the floor). In the Loot screen style a plain left click does nothing, as in the game:
Ctrl+click moves, drag moves, right click is the menu; with the pointer key set to hold, Alt+click = the game's Equip.

## Earlier state (2026-12-21)

**0.4.5 (run in raid since, replaced by later versions).** Joel raids from the FIKA
install; his config has Card style = LootScreen. 13/13 unit tests pass. GitHub still has only the
**v0.1.0 pre-release** (tag 6bfbd99); no newer release. Promote only after Joel has run it in raid
and says so.

**What 0.4.1-0.4.5 fixed in the Loot screen style (from Joel's raids and screenshots):**
- 0.4.0 broke on every container: the hosted view sizes itself from its parent and measured 0
  wide. Now it is laid out at 640x1400 (the loot screen's panel; its own scroll area must hold the
  whole container) and only the *showing* GridViews are measured (it keeps a hidden spare grid
  template; before the search opens the container, the "Unsearched Panel" shows instead). The row
  shifts the view so the grids start at its corner and clips the rest (`RectMask2D`).
- Loot grids stretch as they fill or empty: `VanillaGrid.GridsChanged()` checks every frame and
  re-lays the card, or items get cut off / the grid drifts left.
- Clicks did nothing because **there is no EventSystem in raid**: `BattleUIScreen.Show` calls
  `UIEventSystem.Instance.Disable()`. While the Alt cursor is up the card calls
  `UIEventSystem.Instance.SetTemporaryStatus(true)` (the developer console does the same), and the
  card's CanvasGroup ignores the HUD's parent group. Not yet confirmed in game.
- Wheel + F work as in the Grid style: an outline drawn over the game's `GridItemView` of the
  selected item (found once per selection/redraw), reading order; hidden while the cursor is up.
- Alt is a toggle (F12 option to hold). The cursor is confined to the card (`CursorClip`, Win32
  `ClipCursor`), released while the game's context menu is open, on focus loss, and on close.
- With diagnostic logging on: the view's layout is dumped once ("Loot view laid out at ..."), and
  the first three clicks log the EventSystem state and raycast hits ("Click at ...").

**0.4.0 = the Loot screen style (default):** the card hosts a copy of the loot screen's own
container view, `InventoryScreen._itemsPanel._simpleStashPanel._simplePanel` (a
`SearchableItemView`), one per section, shown with `DefaultItemContext(equipment, Inventory)
.CreateChild(container)` wrapped by `InventorySelectableItemContext.CreateFromDefaultContext`, as the
inventory screen does. `ItemUiContext.Instance.Configure(...)` is called like
`InventoryScreenController.ShowAction` (container as the right panel) because in raid the item UI
is otherwise still set up for the main menu. The card has a `GraphicRaycaster`; its CanvasGroup
takes clicks only while Alt is held. Code: `UI/VanillaGrid.cs`, host rows in the panel, hosts in
the session. Joel asked for it after 0.3.1 (moves blinked, no context menu, no ammo loading, no UI
Fixes keys): "I should have full control of this menu and my actions within it."
Also 0.4.0: Tab then closing the inventory brings the card back if still in reach (the loot
screen's close callback is wrapped and held a frame); Escape closes the game's context menu first.

Run in raid by Joel so far (all logged clean, no errors): 0.1.0, 0.1.1, 0.1.2, 0.2.0, 0.2.2, 0.2.4,
0.3.1. Confirmed: hold to open, tap still opens the loot screen, searching and reveal, takes, take
all, turn away/back, Tab, Jacket Looter groups, the game's unsearched look, the Alt cursor, drag to
empty cells (MoveResult). The game's tooltip lives on the "Preloader UI" canvas, which is drawn in
raid, so ItemUiContext's menus and dialogs should show too.

Not yet seen in game: everything in 0.4.0 (the hosted view's size and placement on the card,
mouse input reaching it, context menu, ammo loading, UI Fixes keys, the return after the
inventory), plus 0.3.x's no-ADS while looting and Cabinet tiles.

Performance: 30-120 us per frame while a card is open. Frames over 2 ms are logged with a
breakdown; in 0.3.1 they were the game generating item icons (3-4.7 ms, the same cost the loot
screen pays) and a few unexplained 2-3.5 ms frames outside the measured parts.

## Design decisions (Joel's, 2026-12-21; keep them)

- **It must look and feel like part of the game.** Use the game's own pieces wherever they exist
  (unsearched look, cursor, tooltip, item values, drop logic) rather than imitations.
- **Loot screen is the default card style**: the game's own container view on the card, so every
  vanilla interaction (and UI Fixes) works. Grid (Quick Search's own drawing) and List stay as
  options and as the fallback when the game's view can't be found. Groups (Cabinet Looter drawers,
  Jacket Looter pairs) are side-by-side tiles, each with its name above its grid or view.
- **Full control inside the card**: whatever the loot screen lets the player do with items, the card
  must too. Prefer hosting the game's own pieces over re-creating behaviour.
- **Tab and back**: closing the inventory opened with Tab brings the card back while in reach.
- **Searching is vanilla:** once the 2-second opening ends, every item shows with the game's
  unsearched look and turns into the item in place as the search finds it, top to bottom. Never
  drop this loop ("essential to looting").
- **Item values as on the loot screen** (`ItemValues.cs`, from `GridItemView.UpdateInfo`): ammo
  through the game's magazine-check rules, HP, uses, durability; "???" for unexamined items.
- **Controls:** tap interact takes the highlighted item (on release); hold interact (0.5 s) takes
  all; wheel selects; Tab opens the loot screen; Esc closes. Hold time to open defaults to 150 ms.
- **Mouse:** press Left Alt (a toggle; F12 option to hold) for the game's own cursor, kept inside the card, (`PlayerOwner.ShouldLockCursor` returns
  ShowCursor; look axes 2-5 zeroed, walking 0-1 untouched). Hover highlights and shows the game's
  tooltip, click takes, drag and drop goes through the game's drop (`ExecutePossibleAction`; ammo
  onto a magazine = `LoadMagazine`). No invert/speed settings: Joel removed them.
- **TAKE ALL bar fills** like a loading bar: dim while interact is held, green as items land.
- **No aiming, firing, reloading or weapon checks** while the card is in view (hands in the
  inventory pose). Turning away gives them back.
- **The card belongs to the container.** It hangs at a world point beside it (`UI/CardAnchor.cs`),
  floats gently, shifts as the player moves. While the container is in view the whole card is kept
  on screen (big containers pushed it off); out of view it fades and keeps its place. Lifted at
  least 0.6 m above a low container's base (it sat in the floor beside weapon boxes and bodies).
- **Never in or through walls.** Right, else left, else above, each only with clear rays; else the
  container's front facing the player.
- **See-through**, no frame, F12 opacity slider, shadowed text; F12 card sizes Small to Extra large
  (Medium default).
- **Reach is the game's own** (`LOOT_RAYCAST_DISTANCE`), measured to the container's nearest point.
- **Turning away pauses** the search and brings the weapon up; turning back resumes by itself
  (F12 toggle). Take/select do nothing while the card is out of view.

## Next

1. Install 0.4.20 in FIKA on Joel's word (it holds 0.4.17), then his first 4.1 raid with it: the checks above; Tab closing a returned card, looting
   pose after using an item, changing parts of the held weapon, melee out.
2. Then a 4.1 release, only on Joel's word, marked Latest.
3. Grid style still blinks on moves (rebuild on remove/add); only matters if Joel keeps using it.

## Build

```
scripts\pack.ps1 -SPTPath "H:\SPT4.1.X FIKA"            # tests + build + zip into dist\
scripts\pack.ps1 -SPTPath "H:\SPT4.1.X FIKA" -Install   # also copy into BepInEx\plugins
scripts\pack.ps1 -SPTPath C:\HUH                        # on the work machine (patched 4.1.6 client)
```
Run through PowerShell, not Bash. Install only with the game and the SPT server closed. Tests
alone: `dotnet test tests/QuickSearch.Tests`. Version lives in the csproj `<Version>` and
`QuickSearchPlugin.PluginVersion`, and pack refuses a mismatch. Zips hold only install files (no
README). Decompiled 4.1 client for reference: run `ilspycmd` on the install's Assembly-CSharp.dll.

## Rules for this mod

- Never simulate the game: open, search, discovery, transfer and drops go through the game's own calls.
- Show nothing of an unknown item beyond what the game's grid shows (its unsearched look at its
  cell size).
- Every exit path goes through `QuickSearchSession.Close` / `Abort`, which undo everything.
- Don't read game resources through `ResourcesCache.Pop`: it caches by the first type asked and
  can break the game's UI pool. `Resources.Load` returns the already-loaded asset safely.
- Cabinet Looter and Jacket Looter are read-only here. Don't change those repos without asking
  (a proposed API is in `docs/INTEROP-API.md`).
- Don't mark tests passed in `docs/TESTING.md` unless they were actually run, and say which kind.
