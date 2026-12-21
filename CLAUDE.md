# Quick Search -- working notes for Claude

Hold interact on a loot container: a compact in-world panel searches it with the game's own search
and lets the player take items one by one, Tab for the full loot screen. Client only, one BepInEx
plugin, GUID `com.mybutthasarash.quicksearch`, DLL `QuickSearch.dll`. Repo
https://github.com/JoelHauser/quicklootr (the repo is "quicklootr", the mod "Quick Search").

How it works and why: `docs/TECHNICAL.md`. Read it before changing a hook.

## State (2026-12-21)

**0.1.0 written, compiles, never run in game.** Built on the work machine against `C:\HUH` (SPT
4.1.6, EFT 0.16.9.40743, patched Assembly-CSharp present). 13/13 unit tests pass. Zip packed
(`dist\QuickSearch-0.1.0.zip`, DLL only). **GitHub pre-release v0.1.0** (tag moved to 6bfbd99 on 2026-12-21 to include look-away pausing, zip
attached), never run in game; promote to a full release only after an in-game run. Not installed
anywhere by Claude. The loot card is world-anchored beside the container (UI/CardAnchor.cs): it does
not follow the view, avoids walls, and closes at the game's own loot reach.

Next: an in-game run on the home machine with the debug logging on, following
`docs/TESTING.md` section 4 top to bottom. The riskiest unknowns, in order:

1. Whether the hold reaches `ShowInventoryScreenLoot` armed (log: `Hold reached` then
   `Idle -> Searching` / `opened ...`).
2. Whether the player can walk with `SetInventoryOpened(true)` and no screen, and whether the pose
   looks right.
3. Whether `ActionPanel` or the owner gets interact/scroll first while the panel is open (both are
   hooked through one handler, so either should work).
4. The Tab handover during the 2-second opening (hook 5's duplicate-search guard).
5. Panel look at real resolutions: font, placement beside the interaction menu's spot.

## Build

```
scripts\pack.ps1 -SPTPath H:\SPT4.1.X            # tests + build + zip into dist\
scripts\pack.ps1 -SPTPath H:\SPT4.1.X -Install   # also copy into BepInEx\plugins
scripts\pack.ps1 -SPTPath C:\HUH                 # on the work machine (patched 4.1.6 client)
```
Run through PowerShell, not Bash. Tests alone: `dotnet test tests/QuickSearch.Tests`. Version
lives in the csproj `<Version>` and `QuickSearchPlugin.PluginVersion`, and pack refuses a mismatch.
Zips hold only install files (no README).

## Rules for this mod

- Never simulate the game: open, search, discovery and transfer go through the game's own calls.
- Never read anything about an item the search controller doesn't report as known.
- Every exit path goes through `QuickSearchSession.Close` / `Abort`, which undo everything.
- Cabinet Looter and Jacket Looter are read-only here. Don't change those repos without asking
  (a proposed API is in `docs/INTEROP-API.md`).
- Don't mark tests passed in `docs/TESTING.md` unless they were actually run, and say which kind.
