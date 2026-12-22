# Testing

Results are kept in four kinds, and only what was actually done is marked as passed.

## 1. Compilation: passed (2026-12-21)

- Built against the SPT-patched `Assembly-CSharp.dll` of SPT 4.1.6 / EFT 0.16.9.40743 (`C:\HUH`
  on the work machine), `TreatWarningsAsErrors`: 0 warnings, 0 errors.
- `scripts\pack.ps1 -SPTPath C:\HUH` ran end to end: tests, build, zip with the single entry
  `BepInEx/plugins/QuickSearch.dll`.

## 2. Automated tests: passed (13/13, 2026-12-21)

`dotnet test tests/QuickSearch.Tests` covers the selection rules (`SelectionMath`) without the game:

- first item selected on open, none when nothing is selectable;
- the selection follows its item when rows appear above or below;
- taking an item moves to the next one, the last to the previous one, the final one to none;
- headings and "Searching" lines are skipped;
- stopping at the ends, wrapping, and a single item.

## 3. Static verification against the client: done, not a substitute for play

Read from the decompiled client and the other mods' source (details in TECHNICAL.md):

- every Harmony target exists, is declared on the patched type, and has the patched signature and
  parameter names;
- the search runs without any UI, so a screen-less search is the game's own;
- the tap path runs the very same action delegate vanilla would. The release's `Cancel()` is a
  no-op for containers;
- the looters' pending session and its fields match the reflection adapter.

## 4. In game: not yet run

Nothing below has been tried. Run it with **Diagnostic logging**, **Log state changes** and **Log
item transfers** on (F12 → Debugging), and keep `BepInEx/LogOutput.log` from each session.

### Core
- [ ] `LogOutput.log` shows `Quick Search 0.1.0 loaded.` and one `Compatibility:` line
- [ ] Tap interact on a toolbox: normal loot screen, as before
- [ ] Hold interact on a toolbox: opening animation, then the panel; no loot screen
- [ ] Hold on a door, switch, exit, loose item or body: vanilla behaviour, no panel
- [ ] Hold, then look away before the hold time: nothing happens
- [ ] After the 2-second opening every item shows as a grey block of its size (no name, no count); blocks turn into items one at a time, top to bottom, at normal search speed. "SEARCHING" while it runs, then "SEARCHED"
- [ ] Nothing about an unsearched item shows beyond its grey block (as in the loot screen grid); grey rows cannot be selected or taken
- [ ] Releasing the key after opening takes nothing
- [ ] Wheel moves the selection; new items appearing don't move it
- [ ] Interact takes the selected item: pickup sound, item in inventory, row slides out, selection moves to the next
- [ ] Take several items quickly; spam interact: never a duplicate
- [ ] Take during the search (item already found): allowed
- [ ] Full inventory: bottom-right warning, panel stays, selection stays, nothing else moves
- [ ] Stack merges into an existing stack (ammo, money)
- [ ] Empty container: "Empty" after the search
- [ ] Already searched container: items at once, no new search
- [ ] Half-searched container (Escape mid-search, reopen): search continues (setting on) / stays partial (off)
- [ ] Escape: panel fades, container closes, hands back, weapon usable
- [ ] Step back: closes right at the distance where the container could no longer be opened (log line shows distance and reach). Jump: closes. Switch weapon: closes
- [ ] Card hangs beside the container, not over it; turning the head doesn't move it against the container
- [ ] Turn around: the card goes out of view; F and the wheel do nothing meanwhile; turn back: the card is in the same spot
- [ ] Walk around the container (within reach): the card slides around with you, never jumps
- [ ] Turn away mid-search: search stops (header "SEARCH STOPPED"), weapon comes up and can fire, card stays open
- [ ] Turn back: inventory pose plays again, search carries on by itself; items already found are still there
- [ ] Same with "Resume search when you look back" off: header "F TO SEARCH", one press resumes, the next takes
- [ ] Glancing quickly past the edge of the view doesn't flicker the pose or the search
- [ ] Turn away, then walk out of reach: the card closes as usual
- [ ] Container against a wall on its right: card goes left (or above); never appears in or behind a wall
- [ ] Container in a tight corner with no clear side: card hangs on the container's front, facing you
- [ ] Background opacity 0: card fully clear, text still readable over a bright wall
- [ ] Long weapon or tall item icons never overlap the next row
- [ ] Tab during the 2-second opening: loot screen, same search continuing, **one** search, timer not restarted
- [ ] Tab after searching: loot screen, all found items, container not re-opened
- [ ] Close the loot screen after Tab: container closes normally, hands back
- [ ] Death with the panel open: no stuck pose or panel on the death screen
- [ ] Extract and raid end with the panel open, then a second raid: works again, no errors
- [ ] Rebind interact and inventory: the hints show the new keys and they work
- [ ] 1080p, 1440p, ultrawide; different HUD scale: panel placed beside the crosshair, inside the screen

### Cabinet Looter
- [ ] Hold on a drawer: "FILING CABINET" with DRAWER 1–4 headings top to bottom
- [ ] The opened drawer is searched first, then the others in order, one at a time; drawers slide open (setting on)
- [ ] Cabinet Looter "Search every drawer automatically" off: only the opened drawer is searched
- [ ] Items appear under their own drawer; the wheel moves across drawers
- [ ] Tab: Cabinet Looter's grouped screen, the running drawer search continues, nothing restarts
- [ ] Cluster mode on: "CABINET n · DRAWER n" headings

### Jacket Looter
- [ ] Hold on one jacket of a pair: "JACKETS", JACKET 1–2 left to right, both searched in turn
- [ ] A jacket hanging alone: plain single container
- [ ] Tab: Jacket Looter's grouped screen

### UI Fixes
- [ ] Taking a FIR item onto a non-FIR stack follows the UI Fixes "merge FIR" setting
- [ ] Nothing about UI Fixes changes in the normal inventory
