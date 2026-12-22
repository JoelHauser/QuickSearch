using BepInEx.Configuration;
using UnityEngine;

namespace QuickSearch
{
    /// <summary>
    /// The mouse pointer key, read directly. BepInEx's own KeyboardShortcut check says "not pressed"
    /// while any other key is down, so holding Ctrl for a Ctrl+click, pressing R to rotate a dragged
    /// item, or simply walking would take the cursor away.
    /// </summary>
    internal static class PointerKeys
    {
        public static bool Held()
        {
            KeyboardShortcut key = Settings.PointerKey.Value;
            return key.MainKey != KeyCode.None && Input.GetKey(key.MainKey) && Modifiers(key);
        }

        public static bool Pressed()
        {
            KeyboardShortcut key = Settings.PointerKey.Value;
            return key.MainKey != KeyCode.None && Input.GetKeyDown(key.MainKey) && Modifiers(key);
        }

        private static bool Modifiers(KeyboardShortcut key)
        {
            foreach (KeyCode modifier in key.Modifiers)
            {
                if (!Input.GetKey(modifier))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// The only Alt (Ctrl, Shift) held is the one holding the cursor up, so it is not meant as a
        /// modifier for the items. The other Alt, or a second modifier, still counts as one.
        /// </summary>
        public static bool OnlyModifierHeld()
        {
            KeyCode main = Settings.PointerKey.Value.MainKey;
            bool isModifier = false;
            foreach (KeyCode code in ModifierCodes)
            {
                if (code == main)
                {
                    isModifier = true;
                }
                else if (Input.GetKey(code))
                {
                    return false;
                }
            }
            return isModifier;
        }

        private static readonly KeyCode[] ModifierCodes =
        {
            KeyCode.LeftAlt, KeyCode.RightAlt, KeyCode.LeftControl, KeyCode.RightControl, KeyCode.LeftShift, KeyCode.RightShift
        };

        public static bool IsAlt()
        {
            KeyCode main = Settings.PointerKey.Value.MainKey;
            return main == KeyCode.LeftAlt || main == KeyCode.RightAlt;
        }
    }
}
