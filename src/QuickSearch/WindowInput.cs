using System;
using EFT;
using EFT.InputSystem;
using EFT.UI;
using EFT.UI.Screens;
using UnityEngine;

namespace QuickSearch
{
    /// <summary>
    /// SPT 5 only. The game's item windows (inspect, containers) register with UIEventSystem when they open and leave when
    /// they close. The card closes its windows itself, before what they show is taken down, and releases one left behind.
    /// A leftover inspect window is not modal and does not by itself block the player (read from the game's code).
    /// </summary>
    internal static class WindowInput
    {
        private const float LeftoverAfter = 2f;

        private static float _next;
        private static float _heldSince = -1f;
        private static int _reports;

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
                float now = Time.unscaledTime;
                if (now < _next)
                {
                    return;
                }
                _next = now + 0.5f;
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

        private static string Name(InputNode node) => node == null ? "window that is gone" : node.GetIl2CppType().Name + (node.gameObject.activeInHierarchy ? "" : " (hidden)");
    }
}
