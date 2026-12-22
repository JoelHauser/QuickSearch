using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SPTushonka.Reflection.Patching;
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
        /// <summary>SPT 5: every hook is a ModulePatch (SPT0014), one instance per target, found by name and checked against
        /// the 1.3.5 signatures: ActionPanel/EftGamePlayerOwner.TranslateCommand(ECommand), ShowInventoryScreenLoot(CompoundItem,
        /// Il2CppSystem.Action, bool), InteractionsChangedHandler(), SearchContents(SearchableItem).</summary>
        public static void Apply(Harmony harmony)
        {
            Enable(new ActionPanelCommandPatch(Require(Declared(typeof(ActionPanel), nameof(ActionPanel.TranslateCommand), 1))));
            Enable(new OwnerCommandPatch(Require(Declared(typeof(EftGamePlayerOwner), nameof(EftGamePlayerOwner.TranslateCommand), 1))));
            Enable(new ShowLootPatch(Require(Declared(typeof(EftGamePlayerOwner), nameof(EftGamePlayerOwner.ShowInventoryScreenLoot), 3))));
            Enable(new InteractionsChangedPatch(Require(Declared(typeof(GamePlayerOwner), nameof(GamePlayerOwner.InteractionsChangedHandler), 0))));
            Enable(new SearchContentsPatch(Require(Declared(typeof(PlayerSearchController), nameof(PlayerSearchController.SearchContents), 1))));
        }

        /// <summary>6. GamePlayerOwner.TranslateAxes + PlayerOwner.ShouldLockCursor: the card's mouse. Optional: without them
        /// the card works, the cursor doesn't.</summary>
        public static void ApplyOptional(Harmony harmony)
        {
            MethodInfo axes = Declared(typeof(GamePlayerOwner), nameof(GamePlayerOwner.TranslateAxes), 1);
            if (axes == null)
            {
                Diagnostics.Error("GamePlayerOwner.TranslateAxes not found: the card's mouse pointer is off.");
                return;
            }
            try
            {
                Enable(new AxesPatch(axes));
                MethodInfo cursor = Declared(typeof(PlayerOwner), nameof(PlayerOwner.ShouldLockCursor), 0);
                if (cursor != null)
                {
                    Enable(new CursorPatch(cursor));
                }
                else
                {
                    Diagnostics.Error("PlayerOwner.ShouldLockCursor not found: no cursor on the card.");
                }
            }
            catch (Exception e)
            {
                Diagnostics.Error("Could not hook the mouse for the card pointer; the card works without it: " + e);
            }
        }

        private static readonly List<QuickSearchPatch> Enabled = new List<QuickSearchPatch>();

        private static void Enable(QuickSearchPatch patch)
        {
            if (!patch.TryEnable())
            {
                throw new InvalidOperationException("Patch " + patch.GetType().Name + " could not be applied.");
            }
            Enabled.Add(patch);
        }

        /// <summary>Takes every Quick Search patch off (startup failure, unload).</summary>
        public static void DisableAll()
        {
            QuickSearchPatch.DisableAll();
            Enabled.Clear();
        }

        /// <summary>The one declared method of that name with that many parameters.</summary>
        private static MethodInfo Declared(Type type, string name, int parameters)
        {
            return AccessTools.GetDeclaredMethods(type).FirstOrDefault(m => m.Name == name && m.GetParameters().Length == parameters);
        }

        /// <summary>While the card pointer is up, the player's input node asks for the cursor instead of a lock: the game shows its own cursor, as with the inventory open.</summary>
        private static void CursorPostfix(PlayerOwner __instance, ref ECursorResult __result)
        {
            try
            {
                if (__result != ECursorResult.ShowCursor && QuickSearchController.WantsCursor(__instance))
                {
                    __result = ECursorResult.ShowCursor;
                }
            }
            catch (Exception e)
            {
                Diagnostics.Error("Card cursor failed: " + e);
            }
        }

        private static void AxesPrefix(GamePlayerOwner __instance, ref Il2CppStructArray<float> axes)
        {
            try
            {
                QuickSearchController.TryTakeLook(__instance, axes);
            }
            catch (Exception e)
            {
                Diagnostics.Error("Card pointer input failed: " + e);
            }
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
                    GamePlayerOwner owner = __instance._owner;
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

        private static bool ShowLootPrefix(EftGamePlayerOwner __instance, CompoundItem loot, Il2CppSystem.Action callback, bool isFakeContainer)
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

        private sealed class ActionPanelCommandPatch : QuickSearchTargetPatch
        {
            internal ActionPanelCommandPatch(MethodBase target) : base(target) { }

            [PatchPrefix]
            private static bool Prefix(ActionPanel __instance, ECommand command, ref InputNode.ETranslateResult __result) => ActionPanelCommandPrefix(__instance, command, ref __result);
        }

        private sealed class OwnerCommandPatch : QuickSearchTargetPatch
        {
            internal OwnerCommandPatch(MethodBase target) : base(target) { }

            [PatchPrefix]
            private static bool Prefix(EftGamePlayerOwner __instance, ECommand command, ref InputNode.ETranslateResult __result) => OwnerCommandPrefix(__instance, command, ref __result);
        }

        private sealed class ShowLootPatch : QuickSearchTargetPatch
        {
            internal ShowLootPatch(MethodBase target) : base(target) { }

            [PatchPrefix]
            private static bool Prefix(EftGamePlayerOwner __instance, CompoundItem loot, Il2CppSystem.Action callback, bool isFakeContainer) => ShowLootPrefix(__instance, loot, callback, isFakeContainer);
        }

        private sealed class InteractionsChangedPatch : QuickSearchTargetPatch
        {
            internal InteractionsChangedPatch(MethodBase target) : base(target) { }

            [PatchPrefix]
            private static bool Prefix(GamePlayerOwner __instance) => InteractionsChangedPrefix(__instance);
        }

        private sealed class SearchContentsPatch : QuickSearchTargetPatch
        {
            internal SearchContentsPatch(MethodBase target) : base(target) { }

            [PatchPrefix]
            private static bool Prefix(PlayerSearchController __instance, SearchableItem searchableItem) => SearchContentsPrefix(__instance, searchableItem);
        }

        private sealed class AxesPatch : QuickSearchTargetPatch
        {
            internal AxesPatch(MethodBase target) : base(target) { }

            [PatchPrefix]
            private static void Prefix(GamePlayerOwner __instance, ref Il2CppStructArray<float> axes) => AxesPrefix(__instance, ref axes);
        }

        private sealed class CursorPatch : QuickSearchTargetPatch
        {
            internal CursorPatch(MethodBase target) : base(target) { }

            [PatchPostfix]
            private static void Postfix(PlayerOwner __instance, ref ECursorResult __result) => CursorPostfix(__instance, ref __result);
        }
    }
}
