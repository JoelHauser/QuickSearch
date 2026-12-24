# Quick Search -- working notes for Claude

Hold interact on a loot container: a see-through loot card hangs beside the container, the
game's own search fills it, and the player takes items from it; Tab for the full loot screen.
Client only, one BepInEx plugin, GUID `com.mybutthasarash.quicksearch`, DLL `QuickSearch.dll`. Repo
https://github.com/JoelHauser/QuickSearch (renamed from "quicklootr" 2026-12-23; the local folders keep the old name).

How it works and why: `docs/TECHNICAL.md`. Read it before changing a hook. What changed per
version: `CHANGELOG.md`.

## SPT 5.0 port (branch spt-5.0, this worktree) -- 2026-12-22

### Leaving off here (2026-12-23)

- **1.0.0 is RELEASED for SPT 5.0** (GitHub v1.0.0; Joel chose 1.0). Published 2026-12-23, updated in place the same evening on his word: tag moved
  from 443aca1, zip replaced (1 download before; the first zip is in H:\SPTMods\_backups\quicksearch-1.0.0-first-release). All of it confirmed in
  game by Joel, airdrop crates included. 5PT holds the same code (b50fc0c1, logs 1.0.1). The next version is 1.0.1.
- GitHub marks it Latest only because it is the repo's one full release. If 4.1 gets one, mark that Latest (as in Joel's other repos).
- **Airdrop option:** "Spawn an airdrop now" (F12, Debugging; `AirdropTest.cs`) calls GameWorld.InitAirdrop at the drop point nearest the player.
  Not marked advanced: Joel couldn't find it then. It is a click, so `Settings.Bind` always resets it.
- **Big containers:** one container's cells grow to `GoodCell` (48 units) through `FitMath.GrownCell`, limited by `MaxWidth` and the screen's height.
  With the old fixed width an airdrop crate (10 x 12) was drawn at half size.
- **Forge page:** `MOD-PAGE.md`, laid out like ACCESS GRANTED and CLASSIFIED; clips in `docs/images`, served from this branch. Not known to be
  posted yet. Joel may send: a full-size screenshot for a square thumbnail, a 3-cabinet clip (the old one shows the 3 + 1 drawer layout, so it is
  left out), an airdrop or turning-away clip, a sharper crate clip (these are 426x240). Same file name = the page updates by itself.
- **4.1** is level in features: 0.4.20 on `main`, not run in game, not released. FIKA holds 0.4.17.
- No frame timings since the performance work: Diagnostic logging was off in every run. "Before" numbers are below.
- `main`'s README, the repo's front page, still says "0.1.0, untested in game". Offered to Joel, not answered.

**2.0.0, from 4.1's 0.4.7 (main 8e8b17e + the uncommitted 0.4.6/0.4.7 files). Builds against H:\5PT** (Joel: all 5.0
builds go there; H:\SPT5.X is gone). Built 0 errors against the old SPT5.X interop, SPT IL2CPP analyzer clean, jitcheck
0 invalid.

**As 4.1's 0.4.19 (2026-12-23, Joel's raid feedback).** Built, 38 tests, installed in H:\5PT (fb3a584c), CONFIRMED in game by Joel 2026-12-23 (3 cabinets, wheel, turning away, Tab).
- Tiny loot with 3 cabinets: the game's "Unsearched Panel" is always 400x125, so 12 of them hit `MaxWidth` and all was shrunk.
  `VanillaGrid.SizeUnsearched` makes it its grid's size (63n+1), label scaled to fit. Tiles are at least 3 cells wide (heading).
- Cursor to wheel: `WheelTurn` (unit tested) says who has the selection while the cursor is up. `SelectUnderCursor` looks up the item
  under the mouse only on a notch, a take or when the cursor goes, never per frame. A missing outline target is retried every 0.1 s.
- Cursor stayed on when turned away: `ConfigureUi` passed `ECursorResult.ShowCursor`, and ItemUiContext is always in the input tree, so
  the game showed the cursor as long as the card was open. Now `Ignore`. `GoAway` closes item windows (each also shows the cursor).

**As 4.1's 0.4.18 (2026-12-23, Joel's request): one row per cabinet.** Built, 30 tests, confirmed in game by Joel. `ContainerSection.Line` =
cabinet index (jackets -1: they still wrap); `UI/TileMath.cs` places the tiles (unit tested), rows share a left edge; the card widens
(`_width`, up to `MaxWidth` 560, then tiles shrink). More than one cabinet: a `Caption` row "CABINET n" over each, drawers just "DRAWER n".

**2026-12-23, performance audit: level with 4.1's 0.4.17. Built, tests + jitcheck clean, run in game without problems; not timed.**
- `VanillaGrid.GridsChanged` searched the whole hosted view (every item view in it) every frame, per container. It now reads the
  known grids' sizes and searches only every 0.25 s, or while it has no grid / one went away.
- A redraw (each item found) switched each host row's `RectMask2D` off and on (re-clips every graphic in the view), forced a layout of
  every container and re-set unchanged headings. `Configure` now skips hosts and headings already drawn; `Measure` forces a layout only
  after a change. The first redraw no longer always causes a second one.
- Opening: the game's views are made one a frame (`BuildHosts`), rows drawn the frame after, card invisible until then (`_filled`).
  Before, all in one frame: 5-10 ms for one container, 20 ms for four drawers. It was only logged when coming back from the
  inventory; a normal opening ran in the input hook, outside `FrameCost`. Now it all runs in Tick. One view is still the game's own cost.
- The wheel's outline is written only when it moved. "Slow frame" lines now also split out making and measuring the game's view.
- 5.0 only: the `PlayerOwner.ShouldLockCursor` hook is gone. It returns a constant, so IL2CPP shares its native body with 322 other
  methods (bot AI among them) and our detour ran for all of them, all raid (Il2CppInterop warns about it at startup). `GameCursor.cs`
  sets the game's own `InputManager._forceShowCursor` instead; checked in GameAssembly: `InputManager.Update` ors it in every frame.
  Check in raid: the cursor comes up with Alt and goes away with it, with the card, and at raid end; that startup warning is gone.

**Before that, 2026-12-22: level with 4.1's 0.4.16** (only the UI Fixes hook is 4.1 only; `PartDrops`, `WindowInput` are 5.0 only). Everything Joel
tried works in raid (inspect, parts off and on, magazine loading, weapon changes). Installed in H:\5PT: 05a6f35 (f22d1667), which only removes logging from the
build he ran. Pushed.

2026-12-22: first run: no clicks on items, card too far from the container. Both fixed as in 4.1's 0.4.8 (host row's
CanvasGroup takes clicks; `BesideEdge` / `AnchorMath`), jitcheck 456/0 invalid; run in raid since.

What changed for IL2CPP (4.1 source untouched; 5.0 fixes stay here):
- `BasePlugin` + injected `QuickSearchRunner` (Start/Update/OnApplicationFocus/OnDestroy); `Unload()` takes patches off.
- Hooks are `ModulePatch` subclasses (`QuickSearchPatch.cs`, SPT0014), targets found by name + parameter count; signatures
  checked against 1.3.5 (`TranslateAxes(ref Il2CppStructArray<float>)`, close callback is `Il2CppSystem.Action`).
- `ActionPanel._owner` and `Player._waitInventoryCoroutine` read directly (were reflection).
- Game events (`OnItemFound`, `AddItemEvent`, `DiedEvent`, `OnScreenChanged`...) go through the interop's managed events;
  each handler is one stored delegate so `-=` finds it. `Subscribe(...)` returns `Il2CppSystem.Action`, wrapped.
- `Grid.ContainedItems.Items` iterated into managed pairs; key bindings looked up by hand (`GetKeyGroup` wants an IL2CPP list).
- Raycast hits / GetWorldCorners buffers are IL2CPP arrays; `UIEventSystem.SetTemporaryStatus(EInputEnabler.Notes, on)` (never Console, see SOLVED below).
- Plugin lookup: `IL2CPPChainloader.Instance.Plugins`; looter adapters read Cabinet/Jacket Looter 2.x sessions (same names).
- Unity struct ctors / math rewritten to managed (`UMath.cs`, SPTStudy managedmath).
- Install path `BepInEx\plugins\QuickSearch\QuickSearch.dll`, zip `QuickSearch-1.0.0-SPT5.0.zip`.

Unverified on 1.3.5, check in the first log: `Resources.Load<ItemView>("Prefabs/UGUI/Layouts/grid_layout")` (unsearched
look), the "Unsearched Panel" child name, the loot-screen view host, legacy `Input` mouse calls, KeyboardShortcut (old type, obsolete).

### Updates mirrored from 4.1, 2026-12-22 (0.4.9 to 0.4.16; the notes below were written before the lock was solved, see SOLVED)

**0.4.15 change:** second stuck raid in 5PT (2026-12-22 16:43): no weapon keys, no melee, no item moves, and
0.4.14's HandsWatch logged nothing. Cause found later: see SOLVED. What fits: `Player.ProcessStatus` never back to None (`InventoryController.Locked`;
every `CheckAction` fails), or a hanging `InOutHandsProcessEventArgs` (raised while a part of the held weapon changes; not an
`IUninterruptibleEventArgs`, so 0.4.14 couldn't see it). `PlayerInputTranslator.SetSlotItem` refuses both silently. HandsWatch now watches both
for the rest of the raid after the first card: `FastForwardCurrentOperations`, then 2 s later drops the events and the lock. Log lines: "The
hands have been held for ...", "Still held by ...", "The hands are free again.". KeepPose never acts while ProcessStatus isn't None.
5.0 only: `PartDrops.cs` (ItemView.ProcessItem prefix, SlotView.HighlightItemViewPosition postfix): part onto an occupied slot = `ItemManipulator.Swap`
(on 4.1 FIKA that was UI Fixes, which 5PT hasn't), part dropped on nothing = taken into the player's gear. Always logs "Drop: ..." with the
game's answer when item transfer logging is on.

**0.4.14 change:** Joel got stuck ("busy") hands in 5PT after editing a weapon from the card. Cause found later (see SOLVED): no error logged and diagnostics were off. The M4A1's weapon animator (only one checked, 4.1 bundle) can finish part/magazine changes from the idle or the
looting pose alike, so the pose alone shouldn't hang one. Added: `HandsWatch` (a part/magazine change begun with a card open and running
over 8 s is ended with `FastForwardCurrentState`; then logs "The hands were stuck ..." with the animation state; a hanging item event is
only logged) and `KeepPose` (the game drops the looting pose whenever the hands controller changes, as no inventory screen is up).
Next report of stuck hands: look for those log lines first.

**0.4.13 change:** a card that returned from the inventory closes on Tab (`QuickSearchSession.FromInventory`, set in
`ReturnFromInventory`), Joel's request; a card opened from the container still opens the inventory on Tab.

**0.4.12 change:** Joel confirmed 0.4.11 in raid (packing, unloading, attachments, crate shown whole).
Fixed after it: a menu button over TAKE ALL pressed both (`CursorCovered`, press must start on the bar); the 1 px grid lines
flickered at sub-pixel positions, so cells are whole pixels and grids start on them (`PixelScale`, `Snapped`, `SnapToPixels`).

**0.4.11 change:** the card's window was capped at "Visible rows" x 30 units for every style, so a
5-row crate lost its last row, out of the cursor's reach. Grids are now shown whole (`UI/FitMath.cs`); a card too tall for
the screen is scaled down. Only the list styles still use "Visible rows".

**0.4.10 change:** Joel's 0.4.9 raid: moving items works, packing and unloading did
nothing. Cause: `PlayerInventoryController._nextProcessLocked` starts true and only `InventoryScreen.Show` clears it, so
`LoadMagazine`/`UnloadMagazine` both failed silently. `QuickSearchSession.AllowLoading` clears it with the looting pose and
sets it again (plus `StopProcesses`) in `RestoreHands`, as the screen's Close does.

**0.4.9 changes:** Joel's 0.4.8 raid: clicks and the context menu work, dragging
did not. Cause: UI Fixes' force swap key is Alt (`SwapPatches.IsForceSwapPressed`), and he holds Alt for the cursor
(hold mode), so drops on empty cells and ammo onto magazines were refused. UI Fixes is not in 5PT, so that hook is 4.1 only.
- `PointerKeys` reads the key raw (KeyboardShortcut.IsPressed is false while any other key is down).
- `Patches.ApplyItemInput`: ItemView.OnClick (Alt held only for the cursor = plain click), DraggedItemView.OnDrag (icon takes
  the scale of the grid under it), ItemView.ProcessItem (diagnostics: "Dropped ... on ...").
- `HandsTakenAway`: meds/food in hands and the weapon coming back keep the card; drawing a weapon with a key still closes it,
  except within 3 s of the cursor being up. Turning away while using closes it (`GoAway`).
- `AnchorMath.SingleCap` 0.40 m: one container's card hangs at most that far from its middle (a body's search collider is
  ~1.7 m long). A crate wider than 0.8 m is therefore overlapped a little at its end. Groups are not capped.

### SOLVED 2026-12-22: locked after inspecting, and inspect window deaf (both 5.0 only)

- Lock: 5.0 has a new ECommand.PressAlternativeShooting (149, right mouse) that KnifeInputTranslator turns into MakeAlternativeKick. The card did not block it, so right-click > Inspect swung the knife in the looting pose; Kick never ends there. The 17:26 log shows "melee Kick" in the pose. Not in 4.1 (its 0.4.16 guard is a precaution).
- Deaf inspect window: EInputEnabler.Console (what the card's cursor used) makes UpdateActiveness set interactable/blocksRaycasts false on every item window. The card uses Notes now.
- CONFIRMED in game 2026-12-22 (3da3574, 17:30 raid + Joel): no lock, parts come off and go back on. The input-state trace, key watch and always-on drop/hands lines were removed after it (git show 3da3574 to get them back).
- When porting: diff the ECommand enum; new commands slip past command filters.

### History: everything locked after inspecting a weapon from the card

- Third broken raid 2026-12-22 17:01 with 7adcae33: HandsWatch logged nothing, so it is NOT ProcessStatus and NOT a hands item event.
- Ruled out by disassembly: UIEventSystem window scopes (InfoWindow.IsModal is false; Window.TranslateInput only blocks when modal), an operation queue (SinglePlayerInventoryController.ExecuteAsync runs synchronously in 5.0), an orphaned (un)load event (only blocks related items).
- Not ruled out: a weapon operation that never returns to Idling (FirearmController.CanExecute, InCanNotBeInterruptedOperation). HandsWatch.WatchOperation now ends one after 25 s.
- Fourth raid 17:15 (e4afc2c6) CAUGHT IT: KnifeController in hands, key 1 -> ProcessStatus Scheduled + RemoveFromHandsEventArgs of the knife for 10 s; FastForward did nothing, "letting go" freed it. By elimination the knife was in Kick (Kick has no FastForward and no SetInventoryOpened, HideWeapon only plans; checked in the 5.0 binary). The trace had no operation name, so Kick is inferred, not seen. MeleeGuard + HandsWatch.WatchSwing are the fix; the trace now prints "melee <operation>".

## State (2026-12-21)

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

1. Not confirmed yet: right-click menu on a part in the inspect window, a part dropped onto its empty slot there, two parts changing places.
2. The Forge listing (see Leaving off here). Any new release only on Joel's word.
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
