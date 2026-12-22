using System;
using EFT;
using EFT.InventoryLogic;
using UnityEngine;

namespace QuickSearch
{
    /// <summary>
    /// Changing a part or magazine of the weapon in the hands ends on an event of the weapon's animation. If that
    /// event never comes the hands stay busy for the rest of the raid. This watches such changes made while a card
    /// is open (and on after it closes), and one that takes far too long is ended with the game's own fast-forward,
    /// which finishes the change itself. Always logged, so the next log says what hung.
    /// </summary>
    internal static class HandsWatch
    {
        /// <summary>The slowest change (a belt magazine) takes about half of this.</summary>
        private const float TooLong = 8f;
        private const float Interval = 0.1f;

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
        private static float _eventSince = -1f;
        private static bool _eventLogged;
        private static float _next;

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
                Player.FirearmController weapon = _player.HandsController.TryCast<Player.FirearmController>();
                bool changing = WatchChange(weapon, now);
                bool pending = WatchEvents(changing, now);
                if (cardPlayer == null && !changing && !pending)
                {
                    Reset();
                }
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
            _eventSince = -1f;
            _eventLogged = false;
        }

        private static bool WatchChange(Player.FirearmController weapon, float now)
        {
            string change = weapon == null ? null : Change(weapon.CurrentOperation);
            if (change != _change)
            {
                // Always logged on SPT 5 until part changes from the card are confirmed there.
                if (_change != null)
                {
                    QuickSearchPlugin.Logger.LogInfo("Hands: " + _change + " ended after " + (now - _since).ToString("F1") + " s.");
                }
                if (change != null)
                {
                    QuickSearchPlugin.Logger.LogInfo("Hands: " + change + " (" + Describe(weapon) + ").");
                }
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

        /// <summary>An item event the game waits for (its menus refuse to work meanwhile) with nothing left in the hands to end it: logged only.</summary>
        private static bool WatchEvents(bool changing, float now)
        {
            if (changing || !_player.InventoryController.HasUninterruptibleAction())
            {
                _eventSince = -1f;
                _eventLogged = false;
                return false;
            }
            if (_eventSince < 0f)
            {
                _eventSince = now;
            }
            else if (!_eventLogged && now - _eventSince > TooLong)
            {
                _eventLogged = true;
                string names = "";
                var events = _player.InventoryController.ActiveEvents;
                for (int i = 0; i < events.Count; i++)
                {
                    var item = events[i];
                    if (item.TryCast<IUninterruptibleEventArgs>() != null)
                    {
                        names += (names.Length > 0 ? ", " : "") + item.GetIl2CppType().Name;
                    }
                }
                Diagnostics.Warning("The game has been waiting for an item event for " + TooLong + " s: " + names + ".");
            }
            return true;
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
            if (operation.TryCast<Player.FirearmController.AddModOperation>() != null)
            {
                return "attaching a part";
            }
            if (operation.TryCast<Player.FirearmController.RemoveModOperation>() != null)
            {
                return "removing a part";
            }
            if (operation.TryCast<Player.FirearmController.InsertMagOperation>() != null)
            {
                return "inserting a magazine";
            }
            if (operation.TryCast<Player.FirearmController.PullOutMagOperation>() != null)
            {
                return "removing a magazine";
            }
            if (operation.TryCast<Player.FirearmController.LoadCartridgeToChamber>() != null)
            {
                return "loading the chamber";
            }
            if (operation.TryCast<Player.FirearmController.DischargeOperation>() != null)
            {
                return "unloading the chamber";
            }
            if (operation.TryCast<Player.FirearmController.LoadCartridgeToCamora>() != null)
            {
                return "loading a cylinder";
            }
            if (operation.TryCast<Player.FirearmController.DischargeAmmoFromCamoraOperation>() != null)
            {
                return "unloading a cylinder";
            }
            if (operation.TryCast<Player.FirearmController.LoadAmmoToUnderbarrelWeapon>() != null)
            {
                return "loading the launcher";
            }
            if (operation.TryCast<Player.FirearmController.DischargeAmmoFromUnderbarrelWeapon>() != null)
            {
                return "unloading the launcher";
            }
            if (operation.TryCast<Player.FirearmController.FoldStockOperation>() != null)
            {
                return "folding the stock";
            }
            return null;
        }
    }
}
