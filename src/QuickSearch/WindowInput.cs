using System;
using EFT;
using EFT.InputSystem;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.Screens;
using UnityEngine;

namespace QuickSearch
{
    /// <summary>
    /// SPT 5 only. The game's item windows (inspect, containers) register with UIEventSystem when they open and leave when
    /// they close. The card closes its windows itself, before what they show is taken down, and releases one left behind.
    /// A leftover inspect window is not modal and does not by itself block the player (read from the game's code).
    /// From the first item window on, this also records every state the game refuses weapon keys and item moves for,
    /// whenever one changes: always logged until the 'everything locked after inspecting' report is explained.
    /// </summary>
    internal static class WindowInput
    {
        private const float LeftoverAfter = 2f;
        private const float KeyAnswer = 1.5f;

        private static float _next;
        private static float _heldSince = -1f;
        private static int _reports;
        private static float _keyAt = -1f;
        private static KeyCode _key;
        private static string _keyHands;
        private static string _command;
        private static bool _tracing;
        private static string _trace;
        private static int _traced;

        private static readonly KeyCode[] WeaponKeys = { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.V };

        /// <summary>Closes the game's item windows one by one, newest first. One that fails doesn't keep the rest open.</summary>
        public static void CloseItemWindows()
        {
            ItemUiContext ui = ItemUiContext.Instance;
            var windows = ui != null ? ui._windows : null;
            for (int i = windows != null ? windows.Count - 1 : -1; i >= 0; i--)
            {
                if (i >= windows.Count)
                {
                    continue;
                }
                UIInputNode window = windows[i].Window;
                try
                {
                    if (window != null)
                    {
                        window.Close();
                    }
                }
                catch (Exception e)
                {
                    Diagnostics.Warning("The game's " + Name(window) + " did not close cleanly: " + e.Message);
                }
            }
        }

        /// <summary>Gives back the input any item window still holds. Only when none should be open.</summary>
        public static void ReleaseLeftovers(string when)
        {
            try
            {
                ItemUiContext ui = ItemUiContext.Instance;
                UIEventSystem events = UIEventSystem.Instance;
                if (ui == null || events == null || events._windows == null)
                {
                    return;
                }
                var scopes = events._windows;
                for (int i = scopes.Count - 1; i >= 0; i--)
                {
                    if (i >= scopes.Count)
                    {
                        continue;
                    }
                    var scope = scopes[i];
                    InputNode owner = scope.Owner;
                    if (!IsLeftover(ui, owner))
                    {
                        continue;
                    }
                    Diagnostics.Warning("A game window still held the input " + when + " (" + Name(owner) + (scope.Modal ? ", modal" : "") + "). Released.");
                    if (owner != null)
                    {
                        // The window's own OnDisable gives the input back; the scope is disposed as well in case it doesn't.
                        owner.gameObject.SetActive(false);
                    }
                    if (scopes.Contains(scope))
                    {
                        scope.Dispose();
                    }
                }
            }
            catch (Exception e)
            {
                Diagnostics.Error("Releasing the game's window input failed: " + e);
            }
        }

        /// <summary>Every frame. In raid with no card and no screen up, an item window has no business holding the input.</summary>
        public static void Tick(Player player, bool cardOpen)
        {
            if (player == null)
            {
                return;
            }
            try
            {
                WatchKeys(player);
                float now = Time.unscaledTime;
                if (now < _next)
                {
                    return;
                }
                _next = now + 0.25f;
                Trace(player);
                if (cardOpen || !InBattle() || !AnyLeftover())
                {
                    _heldSince = -1f;
                    return;
                }
                if (_heldSince < 0f)
                {
                    _heldSince = now;
                }
                else if (now - _heldSince >= LeftoverAfter)
                {
                    _heldSince = -1f;
                    ReleaseLeftovers("with nothing open");
                }
            }
            catch (Exception e)
            {
                if (_reports++ < 5)
                {
                    Diagnostics.Error("Watching the game's window input failed: " + e);
                }
            }
        }

        private static bool InBattle()
        {
            EftScreenManager screens = EftScreenManager.Instance;
            return screens != null && screens.CheckCurrentScreen(EEftScreenType.BattleUI);
        }

        private static bool InInventory()
        {
            EftScreenManager screens = EftScreenManager.Instance;
            return screens != null && screens.CheckCurrentScreen(EEftScreenType.Inventory);
        }

        /// <summary>A command that reached the player (from the owner's TranslateCommand).</summary>
        public static void Seen(ECommand command)
        {
            if (_keyAt >= 0f && _command == null)
            {
                _command = command.ToString();
            }
        }

        private static void Trace(Player player)
        {
            if (!_tracing)
            {
                ItemUiContext ui = ItemUiContext.Instance;
                _tracing = QuickSearchController.IsActive && ui != null && ui._windows != null && ui._windows.Count > 0;
                if (!_tracing)
                {
                    return;
                }
            }
            if (_traced >= 80)
            {
                return;
            }
            string now = Describe(player);
            if (now != _trace)
            {
                _trace = now;
                _traced++;
                QuickSearchPlugin.Logger.LogInfo("Input state: " + now);
            }
        }

        private static bool AnyLeftover()
        {
            ItemUiContext ui = ItemUiContext.Instance;
            UIEventSystem events = UIEventSystem.Instance;
            if (ui == null || events == null || events._windows == null)
            {
                return false;
            }
            for (int i = 0; i < events._windows.Count; i++)
            {
                InputNode owner = events._windows[i].Owner;
                // An open window may be another mod's; only one that is gone or hidden is certainly left behind.
                if (IsLeftover(ui, owner) && (owner == null || !owner.gameObject.activeInHierarchy))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>One of the item UI's windows, or one that is gone. Message boxes and the like are left alone.</summary>
        private static bool IsLeftover(ItemUiContext ui, InputNode owner)
        {
            return owner == null || (ui._infoWindowsContainer != null && owner.transform.IsChildOf(ui._infoWindowsContainer));
        }

        // ---- a weapon key that does nothing: what the game says about it (always logged until this is confirmed fixed)

        private static void WatchKeys(Player player)
        {
            if (_keyAt < 0f)
            {
                foreach (KeyCode key in WeaponKeys)
                {
                    if (Input.GetKeyDown(key) && !InInventory())
                    {
                        _key = key;
                        _keyAt = Time.unscaledTime;
                        _keyHands = Hands(player);
                        _command = null;
                        break;
                    }
                }
                return;
            }
            if (Time.unscaledTime - _keyAt < KeyAnswer)
            {
                return;
            }
            _keyAt = -1f;
            if (_reports < 12 && Hands(player) == _keyHands)
            {
                _reports++;
                Diagnostics.Warning("Key " + _key + " changed nothing in the hands (normal if that weapon was already out); " + (_command != null ? "reached the player as " + _command : "never reached the player") + ". " + Describe(player));
            }
        }

        private static string Hands(Player player)
        {
            Player.AbstractHandsController hands = player.HandsController;
            return hands == null ? "none" : hands.GetIl2CppType().Name + " " + hands.Item?.Id;
        }

        private static string Describe(Player player)
        {
            var text = new System.Text.StringBuilder();
            text.Append("Hands ").Append(Hands(player));
            Item item = player.HandsController != null ? player.HandsController.Item : null;
            if (item != null && item.CurrentAddress != null)
            {
                var check = item.CheckAction(null);
                text.Append(check.Succeeded ? ", free" : ", refused: " + (check.Error != null ? check.Error.GetIl2CppType().Name : "?"));
            }
            Player.FirearmController weapon = player.HandsController != null ? player.HandsController.TryCast<Player.FirearmController>() : null;
            if (weapon != null)
            {
                text.Append(", ").Append(weapon.CurrentOperation?.GetIl2CppType().Name);
            }
            Player.KnifeController knife = player.HandsController != null ? player.HandsController.TryCast<Player.KnifeController>() : null;
            if (knife != null)
            {
                text.Append(", melee ").Append(knife.CurrentOperation?.GetIl2CppType().Name).Append(knife.IsInventoryOpen() ? " (animation in the looting pose)" : "");
            }
            text.Append(player.HandsController != null && player.HandsController.InCanNotBeInterruptedOperation() ? ", cannot be interrupted" : "");
            text.Append(player.StateIsSuitableForHandInput ? "" : "; state not suitable").Append(player.MovementContext.IsAnimatorInteractionOn ? "; body interacting" : "")
                .Append(player.IsInBufferZone ? "; buffer zone" : "").Append(player.IsInventoryOpened ? "; looting pose" : "");
            text.Append("; process ").Append(player.ProcessStatus.ToString()).Append("; state ").Append(player.CurrentStateName.ToString());
            text.Append("; ignore input ").Append(GamePlayerOwner._ignoreInputSource.ToString())
                .Append(GamePlayerOwner.IgnoreInputInNPCDialog ? " +dialog" : "").Append(GamePlayerOwner.IgnoreInputWithKeepResetLook ? " +look" : "");
            text.Append("; item events:");
            var active = player.InventoryController.ActiveEvents;
            for (int i = 0; i < active.Count && i < 8; i++)
            {
                text.Append(' ').Append(active[i].GetIl2CppType().Name).Append('(').Append(active[i].Item?.TemplateId.ToString()).Append(')');
            }
            text.Append("; input windows:");
            var scopes = UIEventSystem.Instance._windows;
            for (int i = 0; i < scopes.Count && i < 8; i++)
            {
                text.Append(' ').Append(Name(scopes[i].Owner)).Append(scopes[i].Modal ? "(modal)" : "");
            }
            text.Append("; UI ").Append(UIEventSystem.Instance._isEnabled ? "on" : "off").Append(" (").Append(UIEventSystem.Instance._temporaryEnabler.ToString()).Append(')');
            text.Append("; card ").Append(QuickSearchController.IsActive ? "open" : "closed").Append('.');
            return text.ToString();
        }

        private static string Name(InputNode node) => node == null ? "window that is gone" : node.GetIl2CppType().Name + (node.gameObject.activeInHierarchy ? "" : " (hidden)");
    }
}
