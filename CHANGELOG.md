# Changelog

## 0.4.23 (2026-12-24, for SPT 4.1.x)

First full 4.1 release: everything below since 0.1.0.

- Swapping a weapon part for a bigger one: the part coming off goes anywhere in the container it fits, turned if needed. With no room, a short message says so.

## 0.4.22 (unreleased)

- The game no longer freezes when a weapon part is dragged onto a slot that already has one (0.4.21 only).

## 0.4.21 (unreleased)

- Weapon parts: dropping a part on a slot that already has one swaps the two, and dropping a part off the card puts it in your own gear.
- Any weapon action that hangs (not only part changes) is finished after 25 seconds and logged.
- The game's inspect and container windows opened from the card are closed one by one with it, so one that fails to close can't leave the rest open.

## 0.4.20 (unreleased)

- Big containers, such as airdrop crates, get a bigger card: their items were drawn at about half the usual size.
- F12, Debugging: "Spawn an airdrop now", for testing. It calls the game's own airdrop to the drop point nearest you.

## 0.4.19 (unreleased)

- Unsearched drawers are as big as their grid, so nothing on the card shrinks with a stack of cabinets, or changes size when a drawer is searched.
- Mouse and scroll wheel work together: with the cursor up, the wheel carries on from the item under it with its outline showing, and moving the mouse hands back to the cursor. Taking with interact takes what the cursor is on.
- The cursor goes away when you turn from the container and comes back when you turn to it. Menus and item windows opened from the card close when you turn away.

## 0.4.18 (unreleased)

- Filing cabinets: all of a cabinet's drawers are shown in one row (they wrapped 3 + 1), and with several cabinets each has its own row with its name over it. The card gets wider to fit.

## 0.4.17 (unreleased)

- Smoother: opening the card no longer builds everything in one frame (most noticeable on cabinets with several drawers), and an open card does less work each frame and each time an item is found.

## 0.4.16 (unreleased)

- With a melee weapon in the hands, a swing around the moment the card took or released the hands could hang, and the next weapon change then locked everything. No swing starts in that moment any more, and one that still hangs is ended after 4 seconds.

## 0.4.15 (unreleased)

- Weapons, melee, items and the inventory can no longer stay locked for the rest of a raid after using the card: a hands change that hangs is finished after a few seconds (8, or 15 for an item event) and logged.

## 0.4.14 (unreleased)

- Changing a part or magazine of the weapon in your hands from the card can no longer leave your hands stuck: a change that hangs is finished after 8 seconds and logged.
- Your hands stay in the looting pose after using an item or equipping a weapon with the card open.

## 0.4.13 (unreleased)

- Tab closes the card once it has come back from the inventory: Tab opens the inventory, Tab closes it, Tab closes the card. The hints on the card say so.

## 0.4.12 (unreleased)

- Clicking a button in the game's right-click menu (Discard) no longer also presses TAKE ALL behind it. Dropping a dragged item on the bar doesn't either.
- The grid lines and boxes no longer flicker as the card moves.

## 0.4.11 (unreleased)

- The whole container is always shown: tall ones (a technical supply crate) were cut off at the bottom. A container too tall for the screen is drawn smaller instead.

## 0.4.10 (unreleased)

- Loading and unloading magazines works on the card, by dragging or from the right-click menu. Closing the card or turning away stops it, as closing the loot screen does.

## 0.4.9 (unreleased)

- Loot screen style: items can be dragged while Alt is held for the cursor (onto other cells, ammo onto magazines) with UI Fixes installed, and an Alt-held click no longer equips.
- Walking, Ctrl+click and R no longer take the cursor away; letting go of Alt in the middle of a drag or with a menu open doesn't either.
- The cursor can leave the card while any of the game's item windows is open; Escape closes those first.
- A dragged item is drawn at the size of the grid it is over, so it lands where it is shown.
- The card stays open while you eat, drink or heal; turning away while doing so closes it.
- The card hangs closer to bodies and other wide containers.

## 0.4.8 (unreleased)

- Loot screen style: the mouse works on the items (the card row holding the game's grid refused every click).
- The card hangs right at the container's visible edge: containers standing at an angle and low ones on the floor pushed it well away.
- Fixed on screen placement: the mouse lines up with the card there too.

## 0.4.7 (unreleased)

- The cursor really stays on the card: Unity's own window confinement replaced it; the card's is now re-applied whenever it is replaced. Logs what it asked for and what held, once per card.

## 0.4.6 (unreleased)

- Loot screen style: the card's canvas gets the HUD's camera so clicks land on the game's items; Cabinet Looter / Jacket Looter groups are scaled to Grid-style tile size and sit side by side again; the view's edge no longer shows at the left. Wider click diagnostics.

## 0.4.5 (unreleased, untested)

- The mouse cursor stays inside the loot card while it is up (released while the game's right-click menu is open, when the game loses focus, and when the cursor goes away or the card closes).
- Loot screen style: clicks reach the game's grid (the battle HUD switches the game's UI event system off; the cursor switches it on temporarily, as the developer console does).
- Loot screen style: the card re-lays itself when a loot grid grows or shrinks, so items are no longer cut off or shifted.

## 0.4.4 (unreleased)

- Loot screen style works like the Grid style: the wheel moves an outline over the game's items in reading order and interact takes the outlined item (hold for take all). While the Alt cursor is up, the game's own hover takes over.

## 0.4.3 (unreleased)

- Loot screen style: the card takes clicks (it inherited the HUD's no-clicks setting); the game's view gets a loot-screen-sized height so tall containers aren't cut off, and only its showing grids are measured (no empty gap under the grid). Logs what is under the cursor for the first clicks with diagnostic logging on.

## 0.4.2 (unreleased)

- Loot screen style: the game's view is laid out at the loot screen's width and only its grids are shown, clipped, so it no longer collapses or spills over the card (and groups' labels no longer overlap). Logs the view's layout once with diagnostic logging on.

## 0.4.1 (unreleased)

- The mouse pointer key is a toggle: press Alt once for the cursor, again to look around. F12 option to hold it instead.

## 0.4.0 (unreleased, untested in game)

- New default card style **Loot screen**: the card hosts the loot screen's own container view. Holding Alt gives full mouse control exactly as on the loot screen: drag and drop without blinking, the right-click menu, loading ammo, double-click and Ctrl/Shift-click moves, tooltips, and UI Fixes' keybinds. Interact takes the next item, hold interact takes all. Falls back to the Grid style if the game's view can't be found.
- Opening the inventory with Tab and closing it brings the card back while the container is still in reach.
- Escape closes an open right-click menu before the card.

## 0.3.1 (unreleased, untested in game)

- **Drag and drop** with the mouse (hold Alt): pick an item up and drop it onto another to attach it (a grip onto a handguard, a sight onto a rail), merge stacks or put it in a container; drop ammo on a magazine to load it; drop on empty cells to move it. The target lights green or red as the game would allow it, and the move goes through the game's own drop. A click without dragging still takes the item.

## 0.3.0 (unreleased)

- Mouse: holding Alt now brings up the game's own cursor, moving as smoothly as in the inventory; the drawn pointer and its speed/invert settings are gone. Item tooltips follow the cursor as on the loot screen.
- Hold time defaults to 150 ms.
- Cabinet Looter and Jacket Looter groups: each drawer or jacket is a small tile with its label above its grid, laid side by side and wrapping, instead of narrow grids stacked down a tall card.

## 0.2.8 (unreleased)

- **Item tooltips on hover** (F12, Interaction, on by default): with the mouse pointer, hovering an item shows the game's own item tooltip, as on the loot screen.

## 0.2.7 (unreleased)

- Diagnostics: with diagnostic logging on, a frame slower than 2 ms logs where its time went.

## 0.2.6 (unreleased)

- No aiming, firing, reloading or weapon checks while the card is in front of you (hands in the inventory pose), as with the loot screen. Turn away and they work again.
- Mouse: the highlight is what the pointer is over and jumps there at once; taking an item no longer makes it snap to another item.

## 0.2.5 (unreleased)

- The moving search bar under the title stays on its line instead of running off the card.

## 0.2.4 (unreleased, untested in game)

- Unsearched items use the loot screen's own unsearched look (taken from the game's grid item at runtime) instead of a plain grey block.

## 0.2.3 (unreleased)

- Mouse pointer moved upside down; fixed.
- The card and its rows are built ahead of time, a piece per frame, so the first loot of a raid no longer costs a 6 ms frame.

## 0.2.2 (unreleased, untested in game)

- More room at the bottom of the card: a gap under the grid, the TAKE ALL bar clear of the hints, the hints padded and spaced.

## 0.2.1 (unreleased, untested in game)

- Mouse pointer fixed: holding Alt took over walking instead of the mouse. It now reads mouse look and free look; walking works while it is held.
- The TAKE ALL bar fills like a loading bar as items are taken, and charges up while interact is held.
- Bigger grid cells (close to the loot screen's), a slimmer TAKE ALL bar, hints centred and never split inside a key/action pair.

## 0.2.0 (unreleased, untested in game)

- **Card size** setting: Small, Medium (default, a third larger than before), Large, Extra large.
- Item values as on the loot screen: ammo in guns and magazines (with the game's magazine-check and Mag Drills rules), meds and food HP, key uses, armour durability, repair kits, stack counts. Unexamined items show as `???` with values hidden.
- **Take all**: hold interact (0.5 s, adjustable) or press the TAKE ALL bar. Items go one at a time through the game's own move; it stops if your gear is full.
- **Mouse pointer**: hold Left Alt (rebindable) to move a pointer on the card with the mouse instead of turning; hover selects, left click takes or presses TAKE ALL. Shooting is blocked while it's held.
- Big containers no longer push the card off the edge of the screen: while the container is in view, the whole card stays on screen.
- Performance: the card has its own canvas, so its gentle movement no longer re-batches the game's HUD each frame; no per-frame component lookups. With diagnostic logging on, each card logs its frame cost when it closes.
- Grid is the default card style.

## 0.1.2 (unreleased, untested in game)

- New **Card style** setting (F12, Interface), default **Grid**: the card shows the container's own grid like the loot screen, with items at their places and sizes, tinted in their own colours, short names and stack counts, and unsearched items as grey blocks. The wheel moves an outline across the grid in reading order. **List** is the one-line-per-item card from 0.1.1. Switching applies at once, even with a card open.
- The card no longer sits in the floor beside low containers (weapon boxes, bodies lying on the ground): it hangs at least 0.6 m above the container's base.

## 0.1.1 (unreleased, untested in game)

- Searching looks like the loot screen: once the container opens, every item shows as a grey block of its size, and each turns into the item as the search finds it, top to bottom.

## 0.1.0 (unreleased, untested in game)

First build.

- Hold interact on a loot container to search it on a loot card hanging beside the container. A tap still opens the normal loot screen.
- Uses the game's own opening, search, discovery order, skills and quick-move transaction. Shows only items that have been found.
- Scroll to select, press interact to take, Tab for the full loot screen with the search still running, Escape to close.
- Closes cleanly on leaving reach, jumping, switching weapons, dying, opening another screen, or raid end.
- Cabinet Looter and Jacket Looter groups shown drawer by drawer and jacket by jacket. UI Fixes' quick-move rules apply to takes.
- The loot card hangs beside the container on a side free of walls, frameless and see-through (background opacity slider down to fully clear, shadowed text).
- Closes at the game's own reach for opening a container.
- Turning away stops the search and brings the weapon up, with the card left open; turning back plays the inventory pose again and resumes the search (by itself, or on interact if you turn that off).
- F12 settings for hold time, placement, scale, opacity, rows, icons, stack sizes, item sizes, hints, transitions and closing behaviour.
