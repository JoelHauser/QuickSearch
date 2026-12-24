<!--
  The mod-page description. Paste everything below this comment into the listing.

  Same shape as ACCESS GRANTED's and CLASSIFIED's pages: what the mod does in the first lines, then the clips, then tabs.
  The Forge strips raw HTML; "{.is-info}" after a blockquote makes a blue box, and "## Title {.tabset}" turns the ###
  headings under it into tabs up to the next ## (no closing marker), so the tabs come last. The Forge shows the word
  "Tarkov" as "T*****", so say "EFT". Check it in the Forge editor's preview before saving.

  Images are served from docs/images on the spt-5.0 branch, so they show once pushed. Made from Joel's GIFs (2026-12-22).
  Still to add: a cabinet clip. The one recorded shows the old drawer layout (3 + 1), changed in 1.0.0.

  Short-description field:
    "Hold interact on a crate or drawer to loot it where you stand: a small card shows the loot beside it, without opening your inventory."
-->

![Quick Search: a supply crate searched and looted on the card beside it](https://raw.githubusercontent.com/JoelHauser/QuickSearch/spt-5.0/docs/images/search-crate.webp)

> **What this mod does:** it lets you search and loot containers without opening your inventory.
>
> - **Hold interact** on a crate, drawer, jacket or other container, and a small see-through card opens beside it.
> - **Items appear on the card** as you find them, and you take the ones you want.
> - **Tap interact** instead, and you get the normal loot screen, same as always.
>
> It changes how you loot, not what you find. Search times, skills and loot are the game's own.

{.is-info}

## What you get

- **You can still see the raid.** The card hangs beside the container like something in the room, with a clear view around it.
- **Turn around and you're ready to fight.** The search pauses and your weapon comes back up. Turn back and the search carries on.
- **Quick hands.** Scroll to an item and tap interact to take it, or hold interact to take everything found so far.
- **The mouse when you want it.** Press Left Alt for the cursor, and the card works like the loot screen: drag, right-click and Ctrl+click.
- **Your full inventory is one key away.** Tab opens it on the same container, with the search still running.

## See it in action

**Work on a gun right in the box.** Right-click to inspect it, then drag parts off and on.

![A rifle in a weapon box, inspected and stripped for parts from the card](https://raw.githubusercontent.com/JoelHauser/QuickSearch/spt-5.0/docs/images/weapon-box.webp)

**Dead Scavs count too**, the ones placed around the map as loot.

![A dead Scav searched and emptied on the card](https://raw.githubusercontent.com/JoelHauser/QuickSearch/spt-5.0/docs/images/dead-scav.webp)

## Details {.tabset}

### Controls

| Key | What it does |
|---|---|
| Hold interact | Opens the card |
| Mouse wheel | Picks an item |
| Tap interact | Takes the picked item |
| Hold interact, card open | Takes everything found so far |
| Left Alt | Mouse cursor on the card; press again to look around |
| Tab | Opens the full inventory on the same container |
| Escape | Closes the card |

Interact and Tab follow your own key bindings. Walking out of reach, jumping or switching weapons closes the card too.

### Install

Extract the zip into your SPT folder, so `QuickSearch.dll` lands in `BepInEx\plugins\QuickSearch`. Client only, no server part.

For SPT 5.0. It does not work on SPT 4.1.x.

### Settings

In the F12 menu, under **Quick Search**:

- **Card style** is the game's own loot grid, a simpler grid, or a plain list.
- **Card placement, Card size** and **Background opacity** set where it sits and how it looks.
- **Hold time** is how long to hold interact before the card opens.
- **Take all: hold interact** is how long to hold for everything, or 0 to turn that off.
- **Mouse pointer key** changes Left Alt, and can work as hold instead of toggle.

### Compatibility

- [Cabinet Looter](https://github.com/JoelHauser/CabinetSearch): a whole filing cabinet on one card, one row of drawers per cabinet.
- [Jacket Looter](https://github.com/JoelHauser/JacketLooter): jackets hanging together on one card.

Both are optional. Fika hasn't been tested.

### Good to know

- **Is it faster or easier than normal looting?** Searching takes exactly as long and gives the same skill experience. You just skip the inventory screen.
- **What does it work on?** Loot containers, airdrop crates included. Players and Scavs killed in the raid, and loose loot, work as they always did.
- **What if there's no room?** You get the game's own warning and the item stays where it is.

### Uninstall

Delete the `BepInEx\plugins\QuickSearch` folder. To remove its settings too, delete `com.mybutthasarash.quicksearch.cfg` in `BepInEx\config`.
