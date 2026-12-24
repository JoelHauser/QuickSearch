using System;
using System.Collections.Generic;
using EFT;
using EFT.InventoryLogic;
using UnityEngine;

namespace QuickSearch
{
    /// <summary>
    /// Changing a part or magazine of the weapon in the hands ends on an event of the weapon's animation. If that
    /// event never comes the hands stay busy for the rest of the raid. This watches such changes made while a card
    /// is open (and on after it closes), and one that takes far too long is ended with the game's own fast-forward,
    /// which finishes the change itself. From the first card on it also watches, for the rest of the raid, the two other
    /// things that make the game refuse every weapon key and item move without a word: its hands lock
    /// (Player.ProcessStatus) and an item event of the hands that never ends. Always logged, so the next log says what hung.
    /// </summary>
    internal static class HandsWatch
    {
        /// <summary>The slowest change (a belt magazine) takes about half of this.</summary>
        private const float TooLong = 8f;
        /// <summary>A reload keeps its item events open while it runs, and a belt takes a while.</summary>
        private const float TooLongEvent = 15f;
        /// <summary>A swing takes about a second.</summary>
        private const float TooLongSwing = 4f;
        /// <summary>Longer than any reload, burst or look at a weapon.</summary>
        private const float TooLongOperation = 25f;
        private const float ForceAfter = 2f;
        private const float Interval = 0.25f;

        private static readonly string[] StateNames =
        {
            "IDLE", "OPEN INVENTORY", "IN INVENTORY", "CLOSE INVENTORY", "MOD SETUP", "HANDS OUT", "HANDS IN", "INV TO RELOAD",
            "RELOAD START", "RELOAD START EMPTY", "RELOAD OUT", "RELOAD IN", "RELOAD INVENTORY END", "RELOAD END", "LOAD ONE",
            "DISCHARGE", "L ACTIONS START", "L ACTIONS", "PATROL IN", "PATROL", "IDLE TO OUT", "OUT TO IDLE"
        };

        private static Player _player;
        private static string _change;
        private static float _since;
        private static bool _ended;
        private static string _block;
        private static float _blockSince;
        private static int _blockStep;
        private static float _next;
        private static float _swingSince = -1f;
        private static Player.FirearmController.FirearmOperation _operation;
        private static float _operationSince;

        /// <param name="cardPlayer">The player while a card is open, else null.</param>
        public static void Tick(Player cardPlayer)
        {
            if (cardPlayer == null && _player is null)
            {
                return;
            }
            float now = Time.unscaledTime;
            if (now < _next)
            {
                return;
            }
            _next = now + Interval;
            if (cardPlayer != null)
            {
                _player = cardPlayer;
            }
            if (_player == null || _player.HealthController == null || !_player.HealthController.IsAlive)
            {
                Reset();
                return;
            }
            try
            {
                Player.FirearmController weapon = _player.HandsController as Player.FirearmController;
                bool changing = WatchChange(weapon, cardPlayer != null, now);
                WatchOperation(changing ? null : weapon, now);
                WatchSwing(now);
                WatchBlock(changing, now);
            }
            catch (Exception e)
            {
                Diagnostics.Error("Watching the hands failed: " + e);
                Reset();
            }
        }

        public static void Reset()
        {
            _player = null;
            _change = null;
            _ended = false;
            _block = null;
            _blockStep = 0;
            _swingSince = -1f;
            _operation = null;
        }

        /// <summary>
        /// Any other thing the weapon is doing (a look, a check, a reload) that never ends: until it is idle again the game
        /// refuses weapon changes, melee and the item moves that need the hands (FirearmController.CanExecute).
        /// </summary>
        private static void WatchOperation(Player.FirearmController weapon, float now)
        {
            Player.FirearmController.FirearmOperation operation = weapon != null ? weapon.CurrentOperation : null;
            if (operation == null || IsIdle(operation) || operation is Player.FirearmController.FireOperationBase)
            {
                _operation = null;
                return;
            }
            if (!ReferenceEquals(operation, _operation))
            {
                _operation = operation;
                _operationSince = now;
                return;
            }
            if (now - _operationSince > TooLongOperation)
            {
                _operationSince = now;
                Diagnostics.Warning("The weapon has been in " + operation.GetType().Name + " for " + TooLongOperation + " s (" + DescribeHands() + "). Finishing it.");
                weapon.FastForwardCurrentState();
            }
        }

        private static bool IsIdle(Player.FirearmController.FirearmOperation operation)
        {
            return (operation is Player.FirearmController.Idling || operation is Player.FirearmController.LauncherIdling)
                && !(operation is Player.FirearmController.UtilityOperation)
                && !(operation is Player.FirearmController.LauncherUtilityOperation);
        }

        /// <summary>A melee swing whose end never comes: the next weapon change waits for it and locks everything.</summary>
        private static void WatchSwing(float now)
        {
            Player.KnifeController knife = MeleeGuard.Swinging(_player);
            if (knife == null)
            {
                _swingSince = -1f;
            }
            else if (_swingSince < 0f)
            {
                _swingSince = now;
            }
            else if (now - _swingSince > TooLongSwing)
            {
                _swingSince = now;
                Diagnostics.Warning("A melee swing has hung for " + TooLongSwing + " s (" + DescribeHands() + "). Ending it.");
                MeleeGuard.End(_player, knife);
            }
        }

        private static bool WatchChange(Player.FirearmController weapon, bool cardOpen, float now)
        {
            // Only changes begun with a card open; those are followed to their end.
            string change = weapon == null || (!cardOpen && _change == null) ? null : Change(weapon.CurrentOperation);
            if (change != _change)
            {
                _change = change;
                _since = now;
                _ended = false;
            }
            if (change == null)
            {
                return false;
            }
            if (!_ended && now - _since > TooLong)
            {
                _ended = true;
                Diagnostics.Warning("The hands were stuck " + change + " (" + Describe(weapon) + "). Finishing it.");
                weapon.FastForwardCurrentState();
                string after = Change(weapon.CurrentOperation);
                Diagnostics.Warning(after == null ? "The hands are free again." : "The hands are still " + after + ".");
            }
            return true;
        }

        /// <summary>
        /// The hands lock, or an item event of the hands, that stays: first the game's own fast-forward (it finishes the
        /// weapon change and runs what waits for it), then, if that didn't do it, the lock and the events are let go.
        /// </summary>
        private static void WatchBlock(bool changing, float now)
        {
            string block = changing ? null : Block(out _);
            if (block != _block)
            {
                if (_blockStep > 0)
                {
                    Diagnostics.Warning(block == null ? "The hands are free again." : "The hands are now held by " + block + ".");
                }
                _block = block;
                _blockSince = now;
                _blockStep = 0;
            }
            if (block == null)
            {
                return;
            }
            bool locked = _player.ProcessStatus != Player.EProcessStatus.None;
            float limit = locked ? TooLong : TooLongEvent;
            if (_blockStep == 0 && now - _blockSince > limit)
            {
                _blockStep = 1;
                Diagnostics.Warning("The hands have been held for " + limit + " s by " + block + " (" + DescribeHands() + "). Finishing it.");
                _player.FastForwardCurrentOperations();
            }
            else if (_blockStep == 1 && now - _blockSince > limit + ForceAfter)
            {
                _blockStep = 2;
                Diagnostics.Warning("Still held by " + block + " (" + DescribeHands() + "). Letting go.");
                Release();
            }
        }

        private static void Release()
        {
            Block(out var stuck);
            foreach (ItemEventArgs item in stuck)
            {
                _player.InventoryController.RemoveActiveEvent(item);
            }
            if (_player.ProcessStatus != Player.EProcessStatus.None && _player.InventoryController as Player.PlayerInventoryController is Player.PlayerInventoryController inventory)
            {
                _player.ScheduledProcess = null;
                inventory.Locked = false;
            }
            if (_player.HandsController == null)
            {
                _player.TrySetLastEquippedWeapon();
            }
        }

        /// <summary>What holds the hands, or null. The same text means the same thing is still holding them.</summary>
        private static string Block(out List<ItemEventArgs> stuck)
        {
            stuck = new List<ItemEventArgs>();
            string text = null;
            if (_player.ProcessStatus != Player.EProcessStatus.None && !HeldByMovement())
            {
                text = "the hands lock (" + _player.ProcessStatus + ")";
            }
            var events = _player.InventoryController.ActiveEvents;
            for (int i = 0; i < events.Count; i++)
            {
                ItemEventArgs item = events[i];
                if (item is InOutHandsProcessEventArgs || item is SetInHandsEventArgs || item is RemoveFromHandsEventArgs
                    || item is RemoveItemEventArgs || item is AddItemEventArgs)
                {
                    stuck.Add(item);
                    text = (text != null ? text + ", " : "") + item.GetType().Name + " of " + item.Item?.TemplateId + " " + item.Item?.Id;
                }
            }
            return text;
        }

        /// <summary>Doors and mounted weapons lock the hands for as long as they need.</summary>
        private static bool HeldByMovement()
        {
            if (_player.MovementContext.StationaryWeapon != null)
            {
                return true;
            }
            EPlayerState state = _player.CurrentStateName;
            return state == EPlayerState.Stationary || state == EPlayerState.Approach || state == EPlayerState.DoorInteraction || state == EPlayerState.BreachDoor;
        }

        private static string DescribeHands()
        {
            Player.AbstractHandsController hands = _player.HandsController;
            string text = "state " + _player.CurrentStateName + ", next change " + (_player.ScheduledProcess != null ? "waiting" : "none") + ", hands ";
            if (hands == null)
            {
                return text + "empty of any controller, card " + (QuickSearchController.IsActive ? "open" : "closed");
            }
            text += hands.GetType().Name + " with " + hands.Item?.TemplateId + (hands.Item?.CurrentAddress == null ? " (nowhere)" : "");
            Player.FirearmController weapon = hands as Player.FirearmController;
            if (weapon != null)
            {
                return text + ", " + weapon.CurrentOperation?.GetType().Name + ", " + Describe(weapon);
            }
            return text + ", looting pose " + (_player.IsInventoryOpened ? "on" : "off") + ", card " + (QuickSearchController.IsActive ? "open" : "closed");
        }

        private static string Describe(Player.FirearmController weapon)
        {
            string state = "another state";
            foreach (string name in StateNames)
            {
                if (weapon.FirearmsAnimator.CurrentStateNameIs(1, name))
                {
                    state = name;
                    break;
                }
            }
            return "animation: " + state + ", looting pose " + (_player.IsInventoryOpened ? "on" : "off") + ", card " + (QuickSearchController.IsActive ? "open" : "closed");
        }

        private static string Change(Player.FirearmController.FirearmOperation operation)
        {
            if (operation == null)
            {
                return null;
            }
            if (operation is Player.FirearmController.AddModOperation)
            {
                return "attaching a part";
            }
            if (operation is Player.FirearmController.RemoveModOperation)
            {
                return "removing a part";
            }
            if (operation is Player.FirearmController.InsertMagOperation)
            {
                return "inserting a magazine";
            }
            if (operation is Player.FirearmController.PullOutMagOperation)
            {
                return "removing a magazine";
            }
            if (operation is Player.FirearmController.LoadCartridgeToChamber)
            {
                return "loading the chamber";
            }
            if (operation is Player.FirearmController.DischargeOperation)
            {
                return "unloading the chamber";
            }
            if (operation is Player.FirearmController.LoadCartridgeToCamora)
            {
                return "loading a cylinder";
            }
            if (operation is Player.FirearmController.DischargeAmmoFromCamoraOperation)
            {
                return "unloading a cylinder";
            }
            if (operation is Player.FirearmController.LoadAmmoToUnderbarrelWeapon)
            {
                return "loading the launcher";
            }
            if (operation is Player.FirearmController.DischargeAmmoFromUnderbarrelWeapon)
            {
                return "unloading the launcher";
            }
            if (operation is Player.FirearmController.FoldStockOperation)
            {
                return "folding the stock";
            }
            return null;
        }
    }
}
