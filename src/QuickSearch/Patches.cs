using System;
using System.Reflection;
using EFT;
using EFT.InputSystem;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;

namespace QuickSearch
{
    /// <summary>
    /// Five small prefixes, each on the one place in the client where its job happens. Each one
    /// runs vanilla untouched unless Quick Search is pending, armed or open.
    ///
    /// 1. <see cref="ActionPanel.TranslateCommand"/>: the interaction menu runs the selected action
    ///    on BeginInteracting. A container's "Search" is held back there to tell a tap from a hold
    ///    (<see cref="ActivationInput"/>).
    /// 2. <see cref="EftGamePlayerOwner.TranslateCommand"/>: the in-raid player's own commands.
    ///    While the panel is open it takes the interact key, the scroll wheel, the inventory key
    ///    and Escape; everything else (moving, looking, leaning) goes on as normal.
    /// 3. <see cref="EftGamePlayerOwner.ShowInventoryScreenLoot"/>: where vanilla, after the
    ///    opening animation and its distance check, shows the loot screen. An armed Quick Search
    ///    shows its panel instead, keeping the screen's close callback for later.
    /// 4. <see cref="GamePlayerOwner.InteractionsChangedHandler"/>: keeps the interaction menu
    ///    away while the panel is open, as the loot screen does.
    /// 5. <see cref="PlayerSearchController.SearchContents"/>: during the switch to the loot
    ///    screen only, refuses a second search of a container already being searched (the loot
    ///    panel starts one for a container whose 2-second opening has not finished yet).
    /// </summary>
    internal static class Patches
    {
        private static readonly AccessTools.FieldRef<ActionPanel, GamePlayerOwner> ActionPanelOwnerRef =
            AccessTools.FieldRefAccess<ActionPanel, GamePlayerOwner>("_owner");

        public static void Apply(Harmony harmony)
        {
            harmony.Patch(
                Require(AccessTools.DeclaredMethod(typeof(ActionPanel), nameof(ActionPanel.TranslateCommand), new[] { typeof(ECommand) })),
                prefix: new HarmonyMethod(typeof(Patches), nameof(ActionPanelCommandPrefix)));

            harmony.Patch(
                Require(AccessTools.DeclaredMethod(typeof(EftGamePlayerOwner), nameof(EftGamePlayerOwner.TranslateCommand), new[] { typeof(ECommand) })),
                prefix: new HarmonyMethod(typeof(Patches), nameof(OwnerCommandPrefix)));

            harmony.Patch(
                Require(AccessTools.DeclaredMethod(typeof(EftGamePlayerOwner), nameof(EftGamePlayerOwner.ShowInventoryScreenLoot),
                    new[] { typeof(CompoundItem), typeof(Action), typeof(bool) })),
                prefix: new HarmonyMethod(typeof(Patches), nameof(ShowLootPrefix)));

            harmony.Patch(
                Require(AccessTools.DeclaredMethod(typeof(GamePlayerOwner), nameof(GamePlayerOwner.InteractionsChangedHandler), Type.EmptyTypes)),
                prefix: new HarmonyMethod(typeof(Patches), nameof(InteractionsChangedPrefix)));

            harmony.Patch(
                Require(AccessTools.DeclaredMethod(typeof(PlayerSearchController), nameof(PlayerSearchController.SearchContents), new[] { typeof(SearchableItem) })),
                prefix: new HarmonyMethod(typeof(Patches), nameof(SearchContentsPrefix)));
        }

        private static MethodInfo Require(MethodInfo method)
        {
            if (method == null)
            {
                throw new MissingMethodException("A patch target was not found in this client.");
            }
            return method;
        }

        private static bool ActionPanelCommandPrefix(ActionPanel __instance, ECommand command, ref InputNode.ETranslateResult __result)
        {
            try
            {
                QuickSearchController.NoteActionPanel(__instance);
                if (QuickSearchController.TryHandleCommand(command, out InputNode.ETranslateResult result))
                {
                    __result = result;
                    return false;
                }
                if (command == ECommand.BeginInteracting)
                {
                    GamePlayerOwner owner = ActionPanelOwnerRef(__instance);
                    if (owner != null && ActivationInput.TryBegin(owner, owner.AvailableInteractionState.Value))
                    {
                        __result = InputNode.ETranslateResult.Block;
                        return false;
                    }
                }
                else if (command == ECommand.EndInteracting && ActivationInput.IsPending)
                {
                    // Not blocked: the release still reaches the movement code, as in vanilla.
                    ActivationInput.End();
                }
            }
            catch (Exception e)
            {
                ActivationInput.Reset();
                Diagnostics.Error("Interaction input failed; handing it to the game: " + e);
            }
            return true;
        }

        private static bool OwnerCommandPrefix(EftGamePlayerOwner __instance, ECommand command, ref InputNode.ETranslateResult __result)
        {
            try
            {
                if (command == ECommand.EndInteracting && ActivationInput.IsPending)
                {
                    ActivationInput.End();
                }
                if (QuickSearchController.TryHandleCommand(command, out InputNode.ETranslateResult result))
                {
                    __result = result;
                    return false;
                }
            }
            catch (Exception e)
            {
                Diagnostics.Error("Quick Search input failed; closing it: " + e);
                QuickSearchController.Abort("input error");
            }
            return true;
        }

        private static bool ShowLootPrefix(EftGamePlayerOwner __instance, CompoundItem loot, Action callback, bool isFakeContainer)
        {
            try
            {
                return !QuickSearchController.TryTakeOver(__instance, loot, callback, isFakeContainer);
            }
            catch (Exception e)
            {
                Diagnostics.Error("Could not open Quick Search; showing the loot screen instead: " + e);
                QuickSearchController.Abort("open error");
                return true;
            }
        }

        private static bool InteractionsChangedPrefix(GamePlayerOwner __instance)
        {
            if (QuickSearchController.IsActive && QuickSearchController.Owns(__instance))
            {
                __instance.ClearInteractionState();
                return false;
            }
            return true;
        }

        private static bool SearchContentsPrefix(PlayerSearchController __instance, SearchableItem searchableItem)
        {
            if (!QuickSearchController.IsHandingOver(searchableItem))
            {
                return true;
            }
            foreach (var operation in __instance.SearchOperations)
            {
                if (operation.Item == searchableItem)
                {
                    Diagnostics.Debug("Loot screen asked for a second search of " + searchableItem.Id + "; the running one carries on.");
                    return false;
                }
            }
            return true;
        }
    }
}
