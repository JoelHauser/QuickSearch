# Quick Search -- working notes for Claude

Hold interact on a loot container: a see-through loot card hangs beside the container, the
game's own search fills it, and the player takes items from it; Tab for the full loot screen.
Client only, one BepInEx plugin, GUID `com.mybutthasarash.quicksearch`, DLL `QuickSearch.dll`. Repo
https://github.com/JoelHauser/quicklootr (the repo is "quicklootr", the mod "Quick Search").

How it works and why: `docs/TECHNICAL.md`. Read it before changing a hook. What changed per
version: `CHANGELOG.md`.

## State (2026-12-21)

**0.3.1 on main, installed in H:\SPT4.1.X FIKA, not yet run in game.** Joel raids from the FIKA
install. 13/13 unit tests pass. GitHub still has only the **v0.1.0 pre-release** (tag 6bfbd99);
no newer release. Promote to a full release only after Joel has run it in raid and says so.

Run in raid by Joel so far (all logged clean, no errors): 0.1.0, 0.1.1, 0.1.2, 0.2.0, 0.2.2, 0.2.4.
Confirmed working: hold to open, tap still opens the loot screen, searching and reveal, takes,
take all (hold F and the TAKE ALL bar), turn away/back, Tab, Jacket Looter groups, the game's
unsearched look (a single Image, `UnsearchedBackground`), Alt mouse clicks (0.2.x drawn pointer).

Not yet seen in game (0.3.x): the game's own cursor on Alt, drag and drop, Cabinet/Jacket tiles,
hover tooltips (log line `Item tooltip: on canvas ...` says if the tooltip's canvas is drawn in
raid), no-ADS while looting, 150 ms hold.

Performance (0.2.x logs): 30-120 us per frame while a card is open; rebuild frames 0.3-2 ms; the
first card of a raid costs ~6-7 ms once. The per-frame prewarm (0.2.3) did not remove it. 0.2.7+
logs every frame over 2 ms with a breakdown (item values / row layout / item icons / placement):
read that before guessing at the cause.

## Design decisions (Joel's, 2026-12-21; keep them)

- **It must look and feel like part of the game.** Use the game's own pieces wherever they exist
  (unsearched look, cursor, tooltip, item values, drop logic) rather than imitations.
- **Grid is the default card style** (the container's own grids, laid out like the loot screen);
  List stays as an option. Groups (Cabinet Looter drawers, Jacket Looter pairs) in Grid are drawn
  as side-by-side tiles, each with its name above its grid.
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

1. Joel's raid on 0.3.1: cursor on Alt, drag and drop (mods onto weapons/rails in a crate,
   ammo into mags, moving within the grid, green/red highlight lining up), Cabinet tiles,
   tooltips, no ADS while looting. Read `LogOutput.log` in the FIKA install afterwards.
2. The first-card frame spike: fix whatever the slow-frame breakdown points at.
3. Not built yet: rotating while dragging, dragging from the card into the player's own gear.
4. SPT 5.0 port later: every hook target exists in 1.3.5 and none is inlined (checked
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
