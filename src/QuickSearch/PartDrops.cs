using System;
using System.Collections.Generic;
using Diz.LanguageExtensions;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using QuickSearch.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using EftGrid = EFT.InventoryLogic.Grid;

namespace QuickSearch
{
    /// <summary>
    /// Weapon parts dragged with a card open. The game puts a part on a free slot by itself; two drops it only refuses are
    /// added here: onto a slot that already has a part (the two change places; where UI Fixes already does it, the game
    /// accepts the drop and this stays out of it), and off the card (the part goes to the player's own gear, which the
    /// loot screen would show beside it).
    /// </summary>
    internal static class PartDrops
    {
        // Looked up softly: a client without them only loses the green colour of a slot to swap with.
        private static readonly System.Reflection.FieldInfo ValidColour = AccessTools.Field(typeof(SlotView), "_validMoveColor");
        private static readonly System.Reflection.FieldInfo Controller = AccessTools.Field(typeof(SlotView), "ItemController");

        /// <summary>From the ItemView.ProcessItem prefix. True: done here, the game's own handling is skipped.</summary>
        public static bool TryHandle(DragItemContext dragged, PointerEventData eventData)
        {
            Item item = dragged?.Item;
            if (!QuickSearchController.IsActive || !(item is Mod))
            {
                return false;
            }
            GameObject over = eventData?.pointerEnter;
            SlotView slotView = over != null ? over.GetComponentInParent<SlotView>() : null;
            ItemView target = over != null ? over.GetComponentInParent<ItemView>() : null;

            if (slotView != null && slotView.Slot != null)
            {
                if (slotView.Slot.ContainedItem == null
                    || slotView.CanAccept(dragged, target != null ? target.ItemContext : null, out _)
                    || !TrySwap(slotView, item, out OperationResult<SwapResult> swap, out ItemController controller))
                {
                    return false;
                }
                bool can = swap.Succeeded && controller.CanExecute(swap.Value);
                Say(item, "occupied slot " + slotView.Slot.ID, can ? "changing places" : "can't change places: " + Reason(swap.Error));
                dragged.DragCancelled();
                if (can)
                {
                    controller.RunNetworkTransaction(swap.Value, null);
                }
                else
                {
                    QuickSearchController.Notify(IsNoRoom(swap.Error) ? "No room here for " + slotView.Slot.ContainedItem.ShortName.Localized() : Reason(swap.Error));
                }
                return true;
            }

            if (over == null && item.CurrentAddress is SlotItemAddress)
            {
                Say(item, "nothing", "to the player's gear");
                dragged.DragCancelled();
                QuickSearchController.TakeDropped(item);
                return true;
            }
            return false;
        }

        /// <summary>After the game coloured a slot under a dragged part red: green if the two parts can change places.</summary>
        public static void Colour(SlotView slotView, DragItemContext dragged, bool preview)
        {
            Item item = dragged?.Item;
            if (preview || !(item is Mod) || slotView.Slot == null || slotView.Slot.ContainedItem == null || !QuickSearchController.IsActive
                || !(ValidColour?.GetValue(null) is Color valid)
                // Green already: the game, or UI Fixes, takes this drop itself.
                || (slotView.FullBorder != null && slotView.FullBorder.color == valid)
                || !TrySwap(slotView, item, out OperationResult<SwapResult> swap, out _) || !swap.Succeeded)
            {
                return;
            }
            Paint(slotView._emptyBorder, valid);
            Paint(slotView.FullBorder, valid);
        }

        private static void Paint(Graphic graphic, Color colour)
        {
            if (graphic != null)
            {
                graphic.color = colour;
            }
        }

        /// <summary>The game's own swap, simulated: the dragged part into the slot, the slot's part to where the dragged one is. False: not one to swap.</summary>
        private static bool TrySwap(SlotView slotView, Item item, out OperationResult<SwapResult> swap, out ItemController controller)
        {
            swap = default;
            controller = Controller?.GetValue(slotView) as ItemController;
            Slot slot = slotView.Slot;
            Item inside = slot.ContainedItem;
            if (controller == null || inside == item || item.CurrentAddress == null || !slot.CheckCompatibility(item)
                || (slotView.ParentItemContext != null && !slotView.ParentItemContext.ModificationAvailable))
            {
                return false;
            }
            // The game's own walk up: it stops at the owner. A container's top item is its own parent there, so a plain loop never ends.
            foreach (Item parent in inside.GetAllParentItems())
            {
                if (parent == item)
                {
                    return false;
                }
            }
            swap = ItemManipulator.Swap(item, slot.CreateItemAddress(), inside, item.CurrentAddress, controller, true);
            if (swap.Failed && IsNoRoom(swap.Error) && item.CurrentAddress is GridItemAddress from
                && TrySwapElsewhere(slot, item, inside, from, controller, out OperationResult<SwapResult> elsewhere))
            {
                swap = elsewhere;
            }
            return true;
        }

        private static bool IsNoRoom(Error error) => error is EftGrid.WontFitToGridError || error is EftGrid.PlaceTakenByAnotherItemError;

        /// <summary>The slot's part is bigger than the dragged one's place: anywhere else in the same grid, as it lay or turned.</summary>
        private static bool TrySwapElsewhere(Slot slot, Item item, Item inside, GridItemAddress from, ItemController controller, out OperationResult<SwapResult> swap)
        {
            swap = default;
            EftGrid grid = from.Grid;
            var taken = new bool[grid.GridWidth, grid.GridHeight];
            foreach (KeyValuePair<Item, LocationInGrid> pair in grid.ContainedItems)
            {
                if (pair.Key != item)
                {
                    var size = pair.Key.CalculateRotatedSize(pair.Value.r);
                    FreeCells.Take(taken, pair.Value.x, pair.Value.y, size.X, size.Y);
                }
            }
            foreach (ItemRotation rotation in new[] { ItemRotation.Horizontal, ItemRotation.Vertical })
            {
                var size = inside.CalculateRotatedSize(rotation);
                foreach (KeyValuePair<int, int> spot in FreeCells.Spots(taken, size.X, size.Y))
                {
                    swap = ItemManipulator.Swap(item, slot.CreateItemAddress(), inside,
                        grid.CreateItemAddress(new LocationInGrid(spot.Key, spot.Value, rotation)), controller, true);
                    if (swap.Succeeded)
                    {
                        return true;
                    }
                    if (!IsNoRoom(swap.Error))
                    {
                        // Refused for another reason: the same everywhere in this grid.
                        return false;
                    }
                }
            }
            return false;
        }

        private static string Reason(Error error)
        {
            if (error == null)
            {
                return "Can't move item".Localized();
            }
            return error is InventoryError inventoryError ? inventoryError.GetLocalizedDescription() : error.ToString();
        }

        private static void Say(Item item, string where, string result)
        {
            Diagnostics.Debug("Drop: " + item.TemplateId + " on " + where + ": " + result + ".");
        }
    }
}
