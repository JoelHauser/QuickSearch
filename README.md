# Quick Search

**Loot the world, not the inventory screen.**

Hold the interact key on a loot container and search it right where you stand. Items appear on a see-through loot card that hangs beside the container, as your search finds them. Scroll to the one you want and press interact to take it, or press Alt and use the mouse. Press Tab whenever you want the full inventory, and you land in the same container with your search still running.

Quick Search changes how you loot. It doesn't change what you find or how fast you find it.

> **This branch is the SPT 4.1.x version.** For SPT 5.0, see the [spt-5.0 branch](https://github.com/JoelHauser/QuickSearch/tree/spt-5.0). Both are on the [releases page](https://github.com/JoelHauser/QuickSearch/releases).

## The loot card

The card belongs to the container, not to your view. It hangs beside the container like an object in the room, floating gently, and shifts a little as you move around. Turn away and it stays behind, out of sight. Turn back and it's still there. Turning away from the container also stops the search and brings your weapon back up, ready to fight. The card stays open. Turn back and your hands go back to looting, the inventory animation plays again, and the search carries on by itself. You can switch that off in F12, and then one press of interact carries it on. A resumed search works like any interrupted search in the game: items already found stay found, and the item it was in the middle of starts over, so no time is saved. While the card is out of view, interact and the wheel do nothing, so you never take something you can't see. Escape and Tab still work, and walking out of reach closes the card.

It hangs on the container's right if there's room, else its left, else above it. "Right" is measured from where you stand, not where you look. Before taking a side, it checks that no wall stands between the container and the card, or between you and the card, so it never looks like it's in or behind a wall. If no side is clear, it hangs on the front of the container, facing you.

The card has no frame and only a faint tint, and the F12 slider takes that all the way to clear. Text has a soft shadow so it stays readable on any background. Each found item is one line with its icon, and icons never overlap.

## Controls

| Input | What it does |
|---|---|
| **Tap** interact on a container | Opens the normal loot screen, as before. |
| **Hold** interact on a container (150 ms) | Opens Quick Search. |
| **Mouse wheel** | Selects the previous or next item that has been found. |
| **Interact**, while Quick Search is open | Takes the selected item into your inventory. Hold it to take everything found so far. |
| **Left Alt** | Brings up the mouse cursor on the card; press again to look around. Drag, right-click and Ctrl+click work as on the loot screen. |
| **Inventory key** (Tab) | Switches to the full loot screen for the same container. Items already found and the running search carry over. |
| **Escape** | Closes Quick Search. |
| Step out of reach, jump, switch weapons, die, open another screen | Closes Quick Search cleanly. Reach is the game's own: the same distance you need to open a container (1 m from your eyes to the container). |

Quick Search uses your own key bindings, so a rebound interact or inventory key works. Letting go of the key after opening never takes anything. Taking an item always needs a fresh press.

Doors, switches, exits, quest objects, loose loot and bodies aren't affected. Holding interact on them does what it always did.

## What it keeps exactly as the game does it

- **Searching.** The container is opened by the game's own Search action: the same animation, the same distance check, the same sounds. It is searched by the game's own search, with normal durations, Search and Attention skills and their XP, normal discovery order, and the 2-second opening delay.
- **What you see.** Only items your search has found are shown: no names, icons, counts or sizes of anything still hidden. While a search runs, the panel shows that it is searching but not how much is left, because the game doesn't tell you either.
- **Taking.** Items move through the same game call as Ctrl+click in the loot screen, into your equipment. Space, grids, filters, stack limits, found-in-raid status, durability, attachments and the contents of containers are all handled by the game. If the item doesn't fit, you get the game's own warning in the bottom-right corner, and nothing in your inventory is moved or thrown away to make room.
- **Restrictions.** While Quick Search is open your hands are in the same looting pose as with the loot screen, so you can't shoot or aim.

## Install

Unzip over your SPT 4.1.x folder. That puts `QuickSearch.dll` in `BepInEx/plugins`. The mod is client-only and changes nothing on the server.

## Settings (F12)

- **General:** turn Quick Search on or off, set the hold time, and choose whether to continue interrupted searches.
- **Interface:** card style (the game's own loot grid, a simple grid, or a list), card placement (beside the container, or fixed beside the centre of the screen), background opacity (down to fully clear), scale, number of visible rows, icons, stack sizes, item sizes, control hints, and smooth transitions.
- **Interaction:** the take-all hold time, the mouse pointer key, item tooltips, close empty containers automatically, close when looking away, wrap the selection, invert the scroll direction, and an optional selection tick.
- **Compatibility:** what Quick Search detected at startup, plus switches for the Cabinet Looter and Jacket Looter groups.
- **Debugging** (advanced): diagnostic logging.

## Works with

- **[Cabinet Looter](https://github.com/JoelHauser/CabinetSearch):** holding interact on a drawer shows the whole cabinet, drawer by drawer, the way Cabinet Looter groups it, and searches the drawers one after another under that mod's own settings. Tab opens Cabinet Looter's grouped loot screen.
- **[Jacket Looter](https://github.com/JoelHauser/JacketLooter):** the same for jackets hanging together, left to right.
- **[UI Fixes](https://github.com/tyfon7/UIFixes):** Quick Search takes items through the game call that UI Fixes already adjusts, so its stacking and quick-move rules apply.

These three are optional. Quick Search runs normally without them. See [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md) for the details and for what hasn't been tested yet.

## Known limitations

- Only static loot containers for now: no bodies and no car trunks.
- Fika is detected but not supported or tested.
- The **Wheel** hint always says "Wheel", even if the game's Next/Previous commands are bound to something else.

## For developers

- [docs/TECHNICAL.md](docs/TECHNICAL.md): how it works, every game integration point, and why.
- [docs/INTEROP-API.md](docs/INTEROP-API.md): a proposed public API for Cabinet Looter and Jacket Looter.
- Build: `scripts\pack.ps1 -SPTPath <SPT root>`, run from PowerShell. It runs the tests, builds against the SPT-patched game assembly and packs `dist\QuickSearch-<version>.zip`.

## License

MIT. See [LICENSE](LICENSE). Quick Search contains no game code or assets: it uses the game's font, icons and text at runtime only.
