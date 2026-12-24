using System;
using System.Reflection;
using EFT;
using EFT.InputSystem;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using QuickSearch.Compat;
using UnityEngine.EventSystems;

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

        /// <summary>6. GamePlayerOwner.TranslateAxes: the card's mouse pointer. Optional: without it the card works, the pointer doesn't.</summary>
        public static void ApplyOptional(Harmony harmony)
        {
            MethodInfo axes = AccessTools.DeclaredMethod(typeof(GamePlayerOwner), nameof(GamePlayerOwner.TranslateAxes), new[] { typeof(float[]).MakeByRefType() });
            if (axes == null)
            {
                Diagnostics.Error("GamePlayerOwner.TranslateAxes not found: the card's mouse pointer is off.");
                return;
            }
            try
            {
                harmony.Patch(axes, prefix: new HarmonyMethod(typeof(Patches), nameof(AxesPrefix)));
                MethodInfo cursor = AccessTools.DeclaredMethod(typeof(PlayerOwner), nameof(PlayerOwner.ShouldLockCursor), Type.EmptyTypes);
                if (cursor != null)
                {
                    harmony.Patch(cursor, postfix: new HarmonyMethod(typeof(Patches), nameof(CursorPostfix)));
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

        private static readonly FieldInfo ItemControllerField = AccessTools.Field(typeof(ItemView), "ItemController");

        /// <summary>7. ItemView.OnClick: with Alt held only to keep the cursor up, a plain click is a plain click, not the game's Alt+click (equip).</summary>
        private static bool ItemClickPrefix(ItemView __instance, PointerEventData.InputButton button, bool doubleClick)
        {
            try
            {
                if (button != PointerEventData.InputButton.Left || doubleClick || !QuickSearchController.PointerHeld
                    || !PointerKeys.IsAlt() || !PointerKeys.OnlyModifierHeld())
                {
                    return true;
                }
                // What a plain click does in the game: stops this magazine being loaded or unloaded.
                if (__instance.IsSearched && (__instance.IsBeingLoadedMagazine.Value || __instance.IsBeingUnloadedMagazine.Value))
                {
                    (ItemControllerField?.GetValue(__instance) as ItemController)?.StopProcesses();
                }
                return false;
            }
            catch (Exception e)
            {
                Diagnostics.Error("Card click failed; handing it to the game: " + e);
                return true;
            }
        }

        /// <summary>
        /// 8. DraggedItemView.OnDrag: the dragged icon is drawn at the loot screen's size, but the card's grid is
        /// smaller, and the game works out the cell from the icon's corner. The icon takes the size of the
        /// grid it is over, so an item lands where it is shown.
        /// </summary>
        private static void ItemDragPrefix(DraggedItemView __instance, PointerEventData eventData)
        {
            try
            {
                if (!QuickSearchController.PointerUp || eventData == null || eventData.pointerEnter == null)
                {
                    return;
                }
                GridView grid = eventData.pointerEnter.GetComponentInParent<GridView>();
                UnityEngine.Transform dragged = __instance.transform;
                if (grid == null || dragged.parent == null)
                {
                    return;
                }
                float layer = dragged.parent.lossyScale.x;
                float scale = layer > 0f ? grid.transform.lossyScale.x / layer : 0f;
                if (scale > 0.2f && scale < 5f && Math.Abs(dragged.localScale.x - scale) > 0.001f)
                {
                    dragged.localScale = new UnityEngine.Vector3 { x = scale, y = scale, z = 1f };
                }
            }
            catch (Exception e)
            {
                Diagnostics.Error("Sizing the dragged item failed: " + e);
            }
        }

        private static int _dropsReported;

        /// <summary>What the game says to this drop (a dry run, the one it does itself next).</summary>
        private static string DropAnswer(UnityEngine.GameObject over, DragItemContext dragged, ItemView target)
        {
            IContainerView container = over != null ? over.GetComponentInParent<IContainerView>() : null;
            if (container == null || dragged == null)
            {
                return "";
            }
            bool accepted = container.CanAccept(dragged, target != null ? target.ItemContext : null, out var operation);
            return accepted ? ", accepted" : ", refused (" + (operation.Error != null ? operation.Error.ToString() : "no reason given") + ")";
        }

        /// <summary>9. ItemView.ProcessItem: what a drag was dropped on (<see cref="PartDrops"/>).</summary>
        private static bool ItemDropPrefix(DragItemContext dragItemContext, PointerEventData eventData)
        {
            ReportDrop(dragItemContext, eventData);
            try
            {
                return !PartDrops.TryHandle(dragItemContext, eventData);
            }
            catch (Exception e)
            {
                Diagnostics.Error("Card drop failed; handing it to the game: " + e);
                return true;
            }
        }

        /// <summary>11. SlotView.HighlightItemViewPosition: the colour of a slot a dragged part can change places with.</summary>
        private static void SlotColourPostfix(SlotView __instance, DragItemContext itemContext, bool preview)
        {
            try
            {
                PartDrops.Colour(__instance, itemContext, preview);
            }
            catch (Exception e)
            {
                Diagnostics.Debug("Colouring a slot failed: " + e.Message);
            }
        }

        private static void ReportDrop(DragItemContext dragItemContext, PointerEventData eventData)
        {
            try
            {
                if (!Diagnostics.Enabled || !QuickSearchController.PointerUp || _dropsReported >= 20)
                {
                    return;
                }
                _dropsReported++;
                UnityEngine.GameObject over = eventData?.pointerEnter;
                ItemView target = over != null ? over.GetComponentInParent<ItemView>() : null;
                GridView grid = over != null ? over.GetComponentInParent<GridView>() : null;
                Diagnostics.Debug("Dropped " + dragItemContext?.Item?.TemplateId + " on " + (over != null ? over.name : "nothing")
                    + (target != null && target.Item != null ? ", item " + target.Item.TemplateId : "")
                    + (grid != null && dragItemContext != null ? ", cell " + grid.CalculateItemLocation(dragItemContext) : ", no grid")
                    + ", only the cursor key held: " + PointerKeys.OnlyModifierHeld() + DropAnswer(over, dragItemContext, target) + ".");
            }
            catch (Exception e)
            {
                Diagnostics.Debug("Drop report failed: " + e.Message);
            }
        }

        /// <summary>
        /// 7-10: the game's own item handling under the card's cursor. Each optional: one that can't be hooked
        /// leaves the rest working.
        /// </summary>
        public static void ApplyItemInput(Harmony harmony)
        {
            Optional(harmony, AccessTools.DeclaredMethod(typeof(ItemView), nameof(ItemView.OnClick)), nameof(ItemClickPrefix), null, "ItemView.OnClick");
            Optional(harmony, AccessTools.DeclaredMethod(typeof(DraggedItemView), nameof(DraggedItemView.OnDrag)), nameof(ItemDragPrefix), null, "DraggedItemView.OnDrag");
            Optional(harmony, AccessTools.DeclaredMethod(typeof(ItemView), nameof(ItemView.ProcessItem)), nameof(ItemDropPrefix), null, "ItemView.ProcessItem");
            Optional(harmony, AccessTools.DeclaredMethod(typeof(SlotView), nameof(SlotView.HighlightItemViewPosition)), null, nameof(SlotColourPostfix), "SlotView.HighlightItemViewPosition");
            if (BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(CompatibilityManager.UIFixesGuid, out BepInEx.PluginInfo uiFixes) && uiFixes.Instance != null)
            {
                Type swap = uiFixes.Instance.GetType().Assembly.GetType("UIFixes.SwapPatches");
                MethodInfo forced = swap != null ? AccessTools.DeclaredMethod(swap, "IsForceSwapPressed", Type.EmptyTypes) : null;
                Optional(harmony, forced != null && forced.ReturnType == typeof(bool) ? forced : null, null, nameof(ForceSwapPostfix), "UI Fixes' force swap key");
            }
        }

        private static void Optional(Harmony harmony, MethodInfo target, string prefix, string postfix, string name)
        {
            try
            {
                if (target == null)
                {
                    Diagnostics.Error(name + " not found: part of the card's mouse handling is off.");
                    return;
                }
                harmony.Patch(target,
                    prefix: prefix != null ? new HarmonyMethod(typeof(Patches), prefix) : null,
                    postfix: postfix != null ? new HarmonyMethod(typeof(Patches), postfix) : null);
            }
            catch (Exception e)
            {
                Diagnostics.Error("Could not hook " + name + "; the card works without it: " + e);
            }
        }

        /// <summary>
        /// 10. UI Fixes' force swap modifier (Alt by default) makes a drag swap items and refuse empty cells and
        /// magazines. Alt held only for the card's cursor doesn't mean that; the other Alt key still does.
        /// </summary>
        private static void ForceSwapPostfix(ref bool __result)
        {
            if (__result && QuickSearchController.PointerHeld && PointerKeys.OnlyModifierHeld())
            {
                __result = false;
            }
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

        private static void AxesPrefix(GamePlayerOwner __instance, ref float[] axes)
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
                if (QuickSearchController.BlocksMelee(command))
                {
                    __result = InputNode.ETranslateResult.Block;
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
