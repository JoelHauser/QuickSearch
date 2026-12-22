using System;
using System.Collections.Generic;
using System.Text;
using Comfort.Common;
using EFT;
using EFT.InputSystem;
using EFT.Settings;
using EFT.Settings.Control;

namespace QuickSearch
{
    /// <summary>
    /// The control hints, written with the player's own bindings from the game's control settings,
    /// so a rebound interact or inventory key shows as what it is. Read once per opening.
    /// </summary>
    internal static class KeyLabels
    {
        /// <param name="tabCloses">The inventory key closes this card (it came back from the inventory).</param>
        public static string Hints(bool tabCloses)
        {
            if (!Settings.ShowHints.Value)
            {
                return null;
            }
            Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<KeyGroup> bindings = null;
            try
            {
                bindings = Singleton<SettingsManager>.Instance?.Control.Settings.GetAllKeyBindings();
            }
            catch (Exception e)
            {
                Diagnostics.Debug("Could not read the key bindings: " + e.Message);
            }

            var text = new StringBuilder(160);
            string interact = Key(bindings, EGameKey.Interact, "F");
            Append(text, interact, "Take");
            if (Settings.TakeAllHold.Value > 0f)
            {
                Append(text, "Hold " + interact, "Take all");
            }
            // The wheel is read as the game's Next/Previous commands, whatever is bound to them;
            // shown as "Wheel" since that is what nearly everyone has there.
            Append(text, "Wheel", "Select");
            string pointer = PointerKeyName();
            if (pointer != null)
            {
                Append(text, pointer, "Mouse");
            }
            string inventory = Key(bindings, EGameKey.Inventory, "Tab");
            string escape = Key(bindings, EGameKey.Escape, "Esc");
            if (tabCloses)
            {
                Append(text, inventory + "/" + escape, "Close");
            }
            else
            {
                Append(text, inventory, "Inventory");
                Append(text, escape, "Close");
            }
            return text.ToString();
        }

        private static string PointerKeyName()
        {
            BepInEx.Configuration.KeyboardShortcut key = Settings.PointerKey.Value;
            if (key.MainKey == UnityEngine.KeyCode.None)
            {
                return null;
            }
            string name = key.ToString();
            return name.Replace("LeftAlt", "Alt").Replace("RightAlt", "Alt").Replace("LeftControl", "Ctrl").Replace("LeftShift", "Shift");
        }

        /// <summary>The interact key's name, for "F TO SEARCH".</summary>
        public static string InteractKey()
        {
            Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<KeyGroup> bindings = null;
            try
            {
                bindings = Singleton<SettingsManager>.Instance?.Control.Settings.GetAllKeyBindings();
            }
            catch (Exception)
            {
                // Fall back to the default name below.
            }
            return Key(bindings, EGameKey.Interact, "F").ToUpperInvariant();
        }

        private static void Append(StringBuilder text, string key, string action)
        {
            if (text.Length > 0)
            {
                text.Append("   ");
            }
            // Non-breaking spaces inside a pair: the hints wrap between pairs, never inside one.
            text.Append("<color=#D9D6CB>").Append(key.Replace(' ', '\u00A0')).Append("</color>\u00A0").Append(action.Replace(' ', '\u00A0'));
        }

        private static string Key(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<KeyGroup> bindings, EGameKey key, string fallback)
        {
            if (bindings == null)
            {
                return fallback;
            }
            try
            {
                KeyGroup group = null;
                foreach (KeyGroup candidate in bindings)
                {
                    if (candidate != null && candidate.keyName == key)
                    {
                        group = candidate;
                        break;
                    }
                }
                if (group?.variants == null)
                {
                    return fallback;
                }
                foreach (InputSource variant in group.variants)
                {
                    if (variant == null || variant.IsEmpty || variant.keyCode == null || variant.keyCode.Count == 0)
                    {
                        continue;
                    }
                    var parts = new StringBuilder();
                    foreach (UnityEngine.KeyCode code in variant.keyCode)
                    {
                        if (parts.Length > 0)
                        {
                            parts.Append('+');
                        }
                        parts.Append(Shorten(KeyTools.GetKeyNameAlias(code)));
                    }
                    return parts.ToString();
                }
            }
            catch (Exception e)
            {
                Diagnostics.Debug("Could not name the key for " + key + ": " + e.Message);
            }
            return fallback;
        }

        private static string Shorten(string name)
        {
            switch (name)
            {
                case "Escape": return "Esc";
                case "Return": return "Enter";
                default: return name;
            }
        }
    }
}
