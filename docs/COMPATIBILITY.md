# Compatibility

The table shows what was checked and how. **Nothing here has been tested in game yet.** "Designed"
means the source of both mods was read and the integration is built on it.

| Mod | Detected by | Status | How |
|---|---|---|---|
| Cabinet Looter (`com.mybutthasarash.cabinetlooter`) | BepInEx plugin GUID | Designed for 1.0.4, untested | Reads that mod's prepared cabinet group. Shows drawers in its order, searches them in sequence with its settings, and Tab opens its grouped screen. |
| Jacket Looter (`com.mybutthasarash.jacketlooter`) | BepInEx plugin GUID | Designed for 1.0.0, untested | The same for neighbouring jackets, left to right. |
| UI Fixes (`com.tyfon.uifixes`) | BepInEx plugin GUID | Designed for 6.0.5, untested | No adapter needed: takes go through the game call UI Fixes already patches. |
| Fika (`com.fika.core`) | BepInEx plugin GUID | Not supported, untested | Detected and reported only. |
| Quick Loot (Forge 2656) | n/a | Unknown | Its page and source couldn't be reached. |
| Quick Move to Containers, WTT Pack 'n' Strap, Dynamic Backpacks, Search Open Containers, Leave Containers Open, Auto Corpse Search | n/a | Not examined | Secondary targets for a later version. Mods that change quick moves through `ItemManipulator.QuickFindAppropriatePlace` should apply to Quick Search's takes, but this hasn't been verified for any of them. |

## Notes

- **All three main mods are optional.** Quick Search has no hard dependency, and each integration
  falls back to the standard single-container behaviour.
- **Each looter's own switch still applies.** If you turn off "Show the whole cabinet" in Cabinet
  Looter, Quick Search shows single drawers too. Quick Search's own *Use Cabinet/Jacket Looter
  groups* switches turn the grouping off in Quick Search only.
- **Unrecognised versions.** If a looter version doesn't match the shape Quick Search was built
  against, F12 says so under *Compatibility* and its containers show one at a time. Nothing breaks.

## Test matrix (to be run in game)

| Setup | Result |
|---|---|
| Quick Search alone | not run |
| + Cabinet Looter | not run |
| + Jacket Looter | not run |
| + UI Fixes | not run |
| + Cabinet Looter + Jacket Looter | not run |
| + Cabinet Looter + UI Fixes | not run |
| + Jacket Looter + UI Fixes | not run |
| + all three | not run |
