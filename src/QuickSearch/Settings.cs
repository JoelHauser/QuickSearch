using BepInEx.Configuration;
using UnityEngine;

namespace QuickSearch
{
    internal enum CardPlacement
    {
        BesideContainer,
        FixedOnScreen
    }

    internal enum CardSize
    {
        Small,
        Medium,
        Large,
        ExtraLarge
    }

    internal enum CardStyle
    {
        LootScreen,
        Grid,
        List
    }

    /// <summary>The F12 menu. Defaults give the intended experience straight after installing.</summary>
    internal static class Settings
    {
        private const string General = "1. General";
        private const string Interface = "2. Interface";
        private const string Interaction = "3. Interaction";
        private const string Compatibility = "4. Compatibility";
        private const string Debugging = "5. Debugging";

        // General
        public static ConfigEntry<bool> Enabled;
        public static ConfigEntry<int> HoldMilliseconds;
        public static ConfigEntry<bool> ResumeInterrupted;

        // Interface
        public static ConfigEntry<CardStyle> Style;
        public static ConfigEntry<CardPlacement> Placement;
        public static ConfigEntry<int> OffsetX;
        public static ConfigEntry<int> OffsetY;
        public static ConfigEntry<CardSize> Size;
        public static ConfigEntry<float> Opacity;
        public static ConfigEntry<int> MaxRows;
        public static ConfigEntry<bool> ShowIcons;
        public static ConfigEntry<bool> ShowQuantities;
        public static ConfigEntry<bool> ShowSizes;
        public static ConfigEntry<bool> ShowHints;
        public static ConfigEntry<bool> Transitions;

        // Interaction
        public static ConfigEntry<bool> CloseWhenEmpty;
        public static ConfigEntry<bool> CloseOnLookAway;
        public static ConfigEntry<bool> ResumeOnLookBack;
        public static ConfigEntry<bool> WrapSelection;
        public static ConfigEntry<bool> InvertScroll;
        public static ConfigEntry<bool> SelectionSound;
        public static ConfigEntry<float> TakeAllHold;
        public static ConfigEntry<KeyboardShortcut> PointerKey;
        public static ConfigEntry<bool> PointerHold;
        public static ConfigEntry<bool> HoverTooltips;

        /// <summary>The card's scale for the chosen size, on top of the game's own UI scale.</summary>
        public static float CardScale
        {
            get
            {
                switch (Size.Value)
                {
                    case CardSize.Small: return 1f;
                    case CardSize.Large: return 1.55f;
                    case CardSize.ExtraLarge: return 1.85f;
                    default: return 1.3f;
                }
            }
        }

        // Compatibility
        public static ConfigEntry<bool> UseCabinetLooter;
        public static ConfigEntry<bool> UseJacketLooter;
        public static ConfigEntry<string> CabinetLooterStatus;
        public static ConfigEntry<string> JacketLooterStatus;
        public static ConfigEntry<string> UIFixesStatus;
        public static ConfigEntry<string> OtherStatus;

        // Debugging
        public static ConfigEntry<bool> DebugLogging;
        public static ConfigEntry<bool> LogStates;
        public static ConfigEntry<bool> LogTransfers;
        public static ConfigEntry<bool> LogCompatibility;
        public static ConfigEntry<bool> SpawnAirdrop;

        public static void Bind(ConfigFile config)
        {
            int order = 1000;

            Enabled = config.Bind(General, "Enable Quick Search", true, Describe(
                "Hold the interact key on a loot container to search it without opening the inventory. "
                + "A short press still opens the normal loot screen.", order--));

            HoldMilliseconds = config.Bind(General, "Hold time (ms)", 150, Describe(
                "How long the interact key must be held to start Quick Search. A shorter press opens "
                + "the container normally.", order--, new AcceptableValueRange<int>(150, 1000)));

            ResumeInterrupted = config.Bind(General, "Continue interrupted searches", true, Describe(
                "A container whose search was stopped before every item was found carries on searching "
                + "when you Quick Search it again, at normal speed. Items already found stay found.", order--));

            Style = config.Bind(Interface, "Card style", CardStyle.LootScreen, Describe(
                "Loot screen: the loot screen's own container view, with everything it does (drag and drop, right-click menu, "
                + "ammo loading, UI Fixes keys). Grid: Quick Search's own drawing of the container's grid: items at their places and sizes, "
                + "unsearched ones as grey blocks. List: one item per line. Changes at once, even with a card open.", order--));

            Placement = config.Bind(Interface, "Card placement", CardPlacement.BesideContainer, Describe(
                "Beside container: the loot card hangs next to the container like an object in the room, on "
                + "a side with no wall in the way. Turn away and it stays behind; turn back and it is still "
                + "there. Fixed on screen: always at the same spot beside the centre of the screen.", order--));

            OffsetX = config.Bind(Interface, "Fixed position: horizontal", 150, Describe(
                "With fixed placement: distance of the card's left edge from the centre "
                + "of the screen, in UI units. Negative values put it left of the centre.", order--, new AcceptableValueRange<int>(-900, 900)));

            OffsetY = config.Bind(Interface, "Fixed position: vertical", 0, Describe(
                "With fixed placement: height of the card's centre above the centre of the screen.",
                order--, new AcceptableValueRange<int>(-500, 500)));

            Size = config.Bind(Interface, "Card size", CardSize.Medium, Describe(
                "How big the loot card is. Small is the size of the first builds; Medium is a third larger, "
                + "Large about half again, Extra large nearly twice. Changes at once.", order--));

            Opacity = config.Bind(Interface, "Background opacity", 0.3f, Describe(
                "How dark the tint behind the card is. 0 is fully clear: only the text and icons show, "
                + "with a soft shadow to keep them readable.", order--, new AcceptableValueRange<float>(0f, 1f)));

            MaxRows = config.Bind(Interface, "Visible rows", 8, Describe(
                "How many rows the panel shows before it scrolls.", order--, new AcceptableValueRange<int>(4, 16)));

            ShowIcons = config.Bind(Interface, "Show item icons", true, Describe("Show each item's icon.", order--));
            ShowQuantities = config.Bind(Interface, "Show stack sizes", true, Describe("Show how many are in a stack.", order--));
            ShowSizes = config.Bind(Interface, "Show item sizes", false, Describe("Show how many cells each item takes, such as 2x1.", order--));
            ShowHints = config.Bind(Interface, "Show control hints", true, Describe("Show the keys at the bottom of the panel.", order--));
            Transitions = config.Bind(Interface, "Smooth transitions", true, Describe(
                "Fade the card in and out, let it float gently, and slide the selection. Off: everything changes at once. "
                + "Input is never delayed either way.", order--));

            CloseWhenEmpty = config.Bind(Interaction, "Close empty containers", false, Describe(
                "Close Quick Search by itself a moment after a container is fully searched and holds nothing.", order--));

            CloseOnLookAway = config.Bind(Interaction, "Close when looking away", false, Describe(
                "Close Quick Search when you turn well away from the container. Stepping out of reach "
                + "always closes it: the same reach the game allows for opening a container.", order--));

            ResumeOnLookBack = config.Bind(Interaction, "Resume search when you look back", true, Describe(
                "Turning away from the container stops its search and brings your weapon up; the card stays "
                + "open. Turning back puts your hands back to looting and, with this on, carries on searching by "
                + "itself. Off: press interact to carry on. Walking out of reach still closes the card.", order--));

            WrapSelection = config.Bind(Interaction, "Wrap selection", false, Describe(
                "Scrolling past the last item goes back to the first.", order--));

            InvertScroll = config.Bind(Interaction, "Invert scroll direction", false, Describe(
                "Scroll up to move down the list.", order--));

            SelectionSound = config.Bind(Interaction, "Selection sound", false, Describe(
                "Play the game's quiet menu tick when the selection moves.", order--));

            TakeAllHold = config.Bind(Interaction, "Take all: hold interact (s)", 0.5f, Describe(
                "Hold the interact key this long on an open card to take every item found so far. A shorter press "
                + "takes the highlighted item. 0 turns holding off (the TAKE ALL button still works).", order--, new AcceptableValueRange<float>(0f, 2f)));

            PointerKey = config.Bind(Interaction, "Mouse pointer key", new KeyboardShortcut(KeyCode.LeftAlt), Describe(
                "Press to use the mouse on the card (press again to look around): the game's cursor appears and the mouse moves it instead of turning your "
                + "view, hovering highlights an item, left click takes it or presses TAKE ALL. Shooting is blocked while held.", order--));

            PointerHold = config.Bind(Interaction, "Mouse pointer: hold instead of toggle", false, Describe(
                "Off: press the mouse pointer key once for the cursor and again to look around. On: the cursor is up only while the key is held.", order--));

            HoverTooltips = config.Bind(Interaction, "Item tooltips on hover", true, Describe(
                "With the mouse pointer: hovering an item shows the game's own item tooltip, as on the loot screen.", order--));

            UseCabinetLooter = config.Bind(Compatibility, "Use Cabinet Looter groups", true, Describe(
                "With Cabinet Looter installed, Quick Search shows the whole filing cabinet the way that mod groups it.", order--));

            UseJacketLooter = config.Bind(Compatibility, "Use Jacket Looter groups", true, Describe(
                "With Jacket Looter installed, Quick Search shows neighbouring jackets the way that mod groups them.", order--));

            CabinetLooterStatus = Status(config, "Cabinet Looter", order--);
            JacketLooterStatus = Status(config, "Jacket Looter", order--);
            UIFixesStatus = Status(config, "UI Fixes", order--);
            OtherStatus = Status(config, "Other mods", order--);

            DebugLogging = config.Bind(Debugging, "Diagnostic logging", false, Describe(
                "Write what Quick Search does to LogOutput.log.", order--, null, advanced: true));
            LogStates = config.Bind(Debugging, "Log state changes", false, Describe(
                "Log every Quick Search state change (needs diagnostic logging).", order--, null, advanced: true));
            LogTransfers = config.Bind(Debugging, "Log item transfers", false, Describe(
                "Log every item taken and why a take failed (needs diagnostic logging).", order--, null, advanced: true));
            LogCompatibility = config.Bind(Debugging, "Log compatibility details", true, Describe(
                "Log detected mod versions and which integrations are active, once at startup.", order--, null, advanced: true));
            SpawnAirdrop = config.Bind(Debugging, "Spawn an airdrop now", false, Describe(
                "For testing, in a raid: tick it to call the game's own airdrop plane to the drop point nearest you. "
                + "It unticks itself, and a message says where the crate will land.", order--, null, advanced: true));
            // A click, not a setting: never carried over from the last run.
            SpawnAirdrop.Value = false;
        }

        private static ConfigEntry<string> Status(ConfigFile config, string mod, int order)
        {
            // Read-only, filled in at startup. Status values are never read back from the file.
            ConfigEntry<string> entry = config.Bind(Compatibility, mod + " status", "Not checked yet",
                new ConfigDescription("Detected by Quick Search at startup.", null,
                    new ConfigurationManagerAttributes { Order = order, ReadOnly = true, HideDefaultButton = true }));
            return entry;
        }

        private static ConfigDescription Describe(string text, int order, AcceptableValueBase range = null, bool advanced = false)
        {
            return new ConfigDescription(text, range, new ConfigurationManagerAttributes { Order = order, IsAdvanced = advanced });
        }
    }
}
