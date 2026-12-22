using System;
using Diz.LanguageExtensions;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using UnityEngine;
using UnityEngine.EventSystems;

namespace QuickSearch
{
    /// <summary>
    /// Weapon parts dragged with a card open. The game puts a part on a free slot by itself; two drops it only refuses are
    /// added here: onto a slot that already has a part (the two change places, as UI Fixes does it), and off the card (the
    /// part goes to the player's own gear, which the loot screen would show beside it). Every drop's result is logged until
    /// changing parts from the card is confirmed on SPT 5.
    /// </summary>
    internal static class PartDrops
    {
        private static int _reported;

        /// <summary>From the ItemView.ProcessItem prefix. True: done here, the game's own handling is skipped.</summary>
        public static bool TryHandle(ItemView view, DragItemContext dragged, PointerEventData eventData)
        {
            Item item = dragged?.Item;
            if (!QuickSearchController.IsActive || item == null)
            {
                return false;
            }
            GameObject over = eventData?.pointerEnter;
            SlotView slotView = over != null ? over.GetComponentInParent<SlotView>() : null;
            ItemView target = over != null ? over.GetComponentInParent<ItemView>() : null;
            GridView grid = over != null ? over.GetComponentInParent<GridView>() : null;

            if (slotView != null && slotView.Slot != null)
            {
                bool accepted = slotView.CanAccept(dragged, target != null ? target.ItemContext : null, out OperationResult operation);
                if (accepted || !IsPart(item) || slotView.Slot.ContainedItem == null)
                {
                    Report(item, "slot " + slotView.Slot.ID, accepted, operation);
                    return false;
                }
                OperationResult<SwapResult> swap = Swap(slotView, item);
                if (swap == null)
                {
                    Report(item, "occupied slot " + slotView.Slot.ID, false, operation);
                    return false;
                }
                bool can = swap.Succeeded && slotView.ItemController.CanExecute(swap.Value.Cast<IOperationResult>());
                Say(item, "occupied slot " + slotView.Slot.ID, can ? "changing places" : "can't change places: " + Reason(swap.Error));
                dragged.DragCancelled();
                if (can)
                {
                    slotView.ItemController.RunNetworkTransaction(swap.Value.Cast<IOperationResult>(), null);
                }
                else
                {
                    QuickSearchController.Notify(Reason(swap.Error));
                }
                return true;
            }

            if (grid != null)
            {
                bool accepted = grid.CanAccept(dragged, target != null ? target.ItemContext : null, out OperationResult operation);
                Report(item, target != null && target.Item != null ? "item " + target.Item.TemplateId : "a grid", accepted, operation);
                return false;
            }

            if (over == null && IsPart(item) && item.CurrentAddress?.TryCast<SlotItemAddress>() != null)
            {
                Say(item, "nothing", "to the player's gear");
                dragged.DragCancelled();
                QuickSearchController.TakeDropped(item);
                return true;
            }
            if (QuickSearchController.GameWindowOpen())
            {
                Say(item, over != null ? over.name : "nothing", "no slot or grid there");
            }
            return false;
        }

        /// <summary>After the game coloured a slot under a dragged part red: green if the two parts can change places.</summary>
        public static void Colour(SlotView slotView, DragItemContext dragged, bool preview)
        {
            Item item = dragged?.Item;
            if (preview || item == null || slotView.Slot == null || slotView.Slot.ContainedItem == null || !QuickSearchController.IsActive || !IsPart(item))
            {
                return;
            }
            OperationResult<SwapResult> swap = Swap(slotView, item);
            if (swap == null || !swap.Succeeded)
            {
                return;
            }
            Color valid = SlotView._validMoveColor;
            if (slotView._emptyBorder != null)
            {
                slotView._emptyBorder.color = valid;
            }
            if (slotView.FullBorder != null)
            {
                slotView.FullBorder.color = valid;
            }
        }

        private static bool IsPart(Item item) => item.TryCast<Mod>() != null;

        /// <summary>The game's own swap, simulated: the dragged part into the slot, the slot's part to where the dragged one is. Null: not one to swap.</summary>
        private static OperationResult<SwapResult> Swap(SlotView slotView, Item item)
        {
            Slot slot = slotView.Slot;
            Item inside = slot.ContainedItem;
            if (inside == item || item.CurrentAddress == null || !slot.CheckCompatibility(item)
                || (slotView.ParentItemContext != null && !slotView.ParentItemContext.ModificationAvailable))
            {
                return null;
            }
            for (Item parent = inside.CurrentAddress?.Container?.ParentItem; parent != null; parent = parent.CurrentAddress?.Container?.ParentItem)
            {
                if (parent == item)
                {
                    return null;
                }
            }
            return ItemManipulator.Swap(item, slot.CreateItemAddress(), inside, item.CurrentAddress, slotView.ItemController, true);
        }

        private static string Reason(Error error)
        {
            if (error == null)
            {
                return "Can't move item".Localized();
            }
            InventoryError inventoryError = error.TryCast<InventoryError>();
            return inventoryError != null ? inventoryError.GetLocalizedDescription() : error.ToString();
        }

        private static void Report(Item item, string where, bool accepted, OperationResult operation)
        {
            Error error = accepted ? null : operation?.Error;
            Say(item, where, accepted ? "accepted" : "refused" + (error != null ? ", " + error.GetIl2CppType().Name + ": " + error.ToString() : ""));
        }

        private static void Say(Item item, string where, string result)
        {
            if (_reported < 100)
            {
                _reported++;
                QuickSearchPlugin.Logger.LogInfo("Drop: " + item.TemplateId + " on " + where + ": " + result + ".");
            }
        }
    }
}
