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
        public static string Hints()
        {
            if (!Settings.ShowHints.Value)
            {
                return null;
            }
            KeyGroup[] bindings = null;
            try
            {
                bindings = Singleton<SettingsManager>.Instance?.Control.Settings.GetAllKeyBindings();
            }
            catch (Exception e)
            {
                Diagnostics.Debug("Could not read the key bindings: " + e.Message);
            }

            var text = new StringBuilder(160);
            Append(text, Key(bindings, EGameKey.Interact, "F"), "Take");
            // The wheel is read as the game's Next/Previous commands, whatever is bound to them;
            // shown as "Wheel" since that is what nearly everyone has there.
            Append(text, "Wheel", "Select");
            Append(text, Key(bindings, EGameKey.Inventory, "Tab"), "Inventory");
            Append(text, Key(bindings, EGameKey.Escape, "Esc"), "Close");
            return text.ToString();
        }

        /// <summary>The interact key's name, for "F TO SEARCH".</summary>
        public static string InteractKey()
        {
            KeyGroup[] bindings = null;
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
            text.Append("<color=#D9D6CB>").Append(key).Append("</color> ").Append(action);
        }

        private static string Key(IReadOnlyList<KeyGroup> bindings, EGameKey key, string fallback)
        {
            if (bindings == null)
            {
                return fallback;
            }
            try
            {
                KeyGroup group = ControlSettingsGroup.GetKeyGroup(bindings, key);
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
