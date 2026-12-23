using System;
using EFT.InputSystem;
using UnityEngine;

namespace QuickSearch
{
    /// <summary>
    /// The game's own cursor for the card, through the game's own switch for it (InputManager._forceShowCursor, what its
    /// ToggleShowInGameCursorEvent sets; InputManager.Update reads it every frame). No hook: on IL2CPP
    /// PlayerOwner.ShouldLockCursor only returns a constant and shares its native body with 322 other methods, bot AI
    /// among them, and a hook there ran for every call of all of them.
    /// </summary>
    internal static class GameCursor
    {
        private static InputManager _shownOn;

        public static void Show(bool show)
        {
            try
            {
                if (!show)
                {
                    if (_shownOn != null)
                    {
                        _shownOn._forceShowCursor = false;
                    }
                    _shownOn = null;
                    return;
                }
                if (_shownOn != null)
                {
                    return;
                }
                GameObject host = InputManager._mainGameObject;
                InputManager input = host != null ? host.GetComponent<InputManager>() : null;
                if (input == null)
                {
                    Diagnostics.Error("The game's InputManager was not found: no cursor on the card.");
                    return;
                }
                if (input._forceShowCursor)
                {
                    // Already up for something of the game's: not the card's to put away.
                    return;
                }
                input._forceShowCursor = true;
                _shownOn = input;
            }
            catch (Exception e)
            {
                Diagnostics.Error("Card cursor failed: " + e);
            }
        }
    }
}
