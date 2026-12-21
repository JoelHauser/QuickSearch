# Quick Search -- working notes for Claude

Hold interact on a loot container: a see-through loot card hangs beside the container, the
game's own search fills it, and the player takes items one by one; Tab for the full loot screen.
Client only, one BepInEx plugin, GUID `com.mybutthasarash.quicksearch`, DLL `QuickSearch.dll`. Repo
https://github.com/JoelHauser/quicklootr (the repo is "quicklootr", the mod "Quick Search").

How it works and why: `docs/TECHNICAL.md`. Read it before changing a hook.

## State (2026-12-21)

**GitHub pre-release v0.1.0**, tag on 6bfbd99 (re-created that day to include look-away pausing;
the first v0.1.0 had 0 downloads). Zip `QuickSearch-0.1.0.zip` attached, DLL only. **Never run in
game.** Built on the work machine against `C:\HUH` (SPT 4.1.6, EFT 0.16.9.40743, patched
Assembly-CSharp present). 13/13 unit tests pass. Not installed anywhere by Claude. Promote to a
full release only after Joel has run it in raid.

## Design decisions (Joel's, 2026-12-21; keep them)

- **The card belongs to the container, not the view.** It hangs at a world point beside the
  container (`UI/CardAnchor.cs`) and is never clamped to the screen: turn away and it is out of
  sight, turn back and it is in the same spot. It floats gently and shifts as the player moves;
  sides are measured from the player's position, not the look direction.
- **Never in or through walls.** Right, else left, else above, each used only with clear rays;
  with none clear, the container's front facing the player. Never the screen centre (that is only
  the optional "Fixed on screen" placement).
- **See-through.** No frame, faint 30% tint, F12 opacity slider down to fully clear, shadowed text.
  Item icons have no boxes and never overlap.
- **Reach is the game's own**: closes when the container's nearest point is farther than
  `LOOT_RAYCAST_DISTANCE` (1.0 m) from the eyes, the same reach needed to open it.
- **The inventory animation plays** while the card is open (`SetInventoryOpened(true)`, as the loot
  screen does).
- **Turning away pauses**: search stops, hands come up (weapon usable), card stays open. Turning
  back replays the inventory pose and resumes the search by itself; F12 toggle "Resume search when
  you look back" (off: interact resumes). Take/select do nothing while the card is out of view.
  Walking out of reach closes it as usual.

## Next

An in-game run on the home machine with the three debug logging options on, following
`docs/TESTING.md` section 4 top to bottom. The riskiest unknowns, in order:

1. Whether the hold reaches `ShowInventoryScreenLoot` armed (log: `Hold reached` then
   `opened ...`).
2. How the inventory pose looks in first person with no screen over it, and whether walking
   works with it (Joel wants it kept; if it looks wrong, ask before changing anything).
3. Card placement: the right side picked, wall checks, no hopping, front fallback in corners;
   the card fading out and back as the player turns.
4. Turn away / turn back: search pauses and resumes, the weapon comes up and goes down without
   glitches, no flicker at the edge of view.
5. Whether `ActionPanel` or the owner gets interact/scroll first while the card is open (both are
   hooked through one handler, so either should work).
6. The Tab handover during the 2-second opening (hook 5's duplicate-search guard).
7. Text size and the stand-in font at real resolutions. Mockup of the look (from the code, not a
   screenshot): https://claude.ai/artifact/RJ6CMHwo4yjbjvCJmA66pa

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
