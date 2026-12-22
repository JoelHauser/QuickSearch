# Quick Search -- working notes for Claude

Hold interact on a loot container: a see-through loot card hangs beside the container, the
game's own search fills it, and the player takes items from it; Tab for the full loot screen.
Client only, one BepInEx plugin, GUID `com.mybutthasarash.quicksearch`, DLL `QuickSearch.dll`. Repo
https://github.com/JoelHauser/quicklootr (the repo is "quicklootr", the mod "Quick Search").

How it works and why: `docs/TECHNICAL.md`. Read it before changing a hook. What changed per
version: `CHANGELOG.md`.

## State (2026-12-21)

**0.4.0 on main, installed in H:\SPT4.1.X FIKA, not yet run in game.** Joel raids from the FIKA
install; his config has Card style = LootScreen. 13/13 unit tests pass. GitHub still has only the
**v0.1.0 pre-release** (tag 6bfbd99); no newer release. Promote only after Joel has run it in raid
and says so.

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
- **Mouse:** hold Left Alt (F12) for the game's own cursor (`PlayerOwner.ShouldLockCursor` returns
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

1. Joel's raid on 0.4.0: the hosted view's size/placement, Alt cursor reaching it (drag, drop,
   right-click menu, load ammo, double-click, Ctrl-click), UI Fixes keys, Tab and back, Escape on an
   open menu. Read `LogOutput.log` in the FIKA install (lines "Loot screen container view found",
   "Inventory closed: the card is back").
2. If the hosted view misbehaves, fall back by switching Card style to Grid while fixing it.
3. Wheel + highlight in the Loot screen style (currently F takes the next found item).
4. Grid style still blinks on moves (rebuild on remove/add); only matters if Joel keeps using it.
5. SPT 5.0 port later: every hook target exists in 1.3.5 and none is inlined (checked
   2026-12-21); main work is IL2CPP delegates/collections and the in-code UI. Port only once the
   4.1 design has settled.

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
