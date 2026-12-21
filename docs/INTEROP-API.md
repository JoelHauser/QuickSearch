# Proposal: a shared group API for Cabinet Looter and Jacket Looter

**Status: proposal only.** Neither mod has been changed. This needs the owner's approval first.

## Why

Quick Search reads each mod's private pending session through reflection
(`Compat/LooterGroupAdapter.cs`): a static `_pending` field, `_display`, `_searchOrder`, and the
fields of a nested private `Entry` class. It works with Cabinet Looter 1.0.4 and Jacket Looter
1.0.0, but any rename in either mod silently turns grouping off in Quick Search. It also means
Quick Search has to repeat the search chain, because the chain lives inside each mod's panel.

The two mods share one design and most of their code, so one small API, the same in both, covers
both.

## Shape

One public static class per mod, same members, no dependency on Quick Search:

```csharp
namespace CabinetLooter.Api          // JacketLooter.Api in the other mod
{
    public static class LooterGroups
    {
        /// Bumped only on a breaking change.
        public const int ApiVersion = 1;

        /// The group prepared for this container by the last OnContainerOpen, or null
        /// (not one of ours, a single container, or the mod is switched off).
        /// The lists are copies; changing them changes nothing.
        public static GroupInfo GetPendingGroup(SearchableItem opened);

        /// Starts the mod's own search chain for that group, with no loot panel shown.
        /// It runs exactly as it does in the panel (order, auto-search and resume
        /// settings, drawer slide) until StopChain or the loot panel takes over the
        /// group. Returns a handle, or null when there is no such group.
        public static IDisposable StartChain(SearchableItem opened);
    }

    public sealed class GroupInfo
    {
        public string Title;                        // "FILING CABINET" / "JACKETS"
        public IReadOnlyList<GroupMember> Display;  // physical order
        public IReadOnlyList<GroupMember> SearchOrder;
    }

    public sealed class GroupMember
    {
        public LootableContainer Container;
        public SearchableItem Item;
        public bool IsOpened;
        public string Label;                        // "DRAWER 2", "CABINET 1 · DRAWER 3", "JACKET 1"
    }
}
```

## What changes in each mod

- The new `Api/LooterGroups.cs` (about 80 lines), built on `_pending` and the existing chain code.
  `StartChain` needs the chain's `Tick` to run without `_panel`. Today it returns early when
  `_panel == null`, so the chain takes an optional "headless" mode. That is the only change to
  existing code.
- No new patches, settings or dependencies. The loot panel behaves exactly as now.

## What changes in Quick Search

`LooterGroupAdapter` looks for `ApiVersion` first and falls back to the current reflection read
for older versions. With `StartChain` available, Quick Search's own copy of the chain
(`QuickSearchSession.UpdateSearchChain` for groups, and `SlideOpen`) is removed, and the looter
runs its own chain.

Quick Search would look the API up by reflection once at startup, or through a soft dependency, so
neither mod ever requires the other.
