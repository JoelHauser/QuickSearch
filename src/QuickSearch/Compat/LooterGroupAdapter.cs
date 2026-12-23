using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using EFT.Interactive;
using EFT.InventoryLogic;

namespace QuickSearch.Compat
{
    /// <summary>
    /// Reads the group Cabinet Looter or Jacket Looter has prepared for the container being opened.
    ///
    /// Both mods work the group out in their prefix on InteractionContextHelper.OnContainerOpen,
    /// which runs before the loot screen would show, and keep it in a static <c>_pending</c>
    /// session until their loot panel appears (CabinetSession / JacketSession, read from their
    /// source, Cabinet Looter 1.0.4 and Jacket Looter 1.0.0). Quick Search reads that session and
    /// changes nothing in it, so:
    ///
    /// - the grouping, the order, the cluster and radius settings are entirely the mod's own;
    /// - pressing Tab opens the real loot screen, the mod finds its pending session still there and
    ///   shows its own grouped panel exactly as it would have.
    ///
    /// These are private members, so the shape is checked once at startup; a mod version that has
    /// moved them is reported in F12 as unsupported and its containers show one at a time. A small
    /// public API in both mods would replace this; see docs/INTEROP-API.md.
    /// </summary>
    internal sealed class LooterGroupAdapter
    {
        public enum Kind
        {
            Cabinet,
            Jacket
        }

        private const BindingFlags StaticAny = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        private const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private readonly string _name;
        private readonly string _title;
        private readonly Kind _kind;
        private readonly ConfigFile _config;

        private FieldInfo _pending;
        private FieldInfo _display;
        private FieldInfo _searchOrder;
        private FieldInfo _entryContainer;
        private FieldInfo _entryItem;
        private FieldInfo _entryOpened;
        private FieldInfo _entryIndex;
        private FieldInfo _entryCabinet;

        private LooterGroupAdapter(string name, string title, Kind kind, ConfigFile config)
        {
            _name = name;
            _title = title;
            _kind = kind;
            _config = config;
        }

        public static LooterGroupAdapter TryCreate(string guid, string name, string sessionTypeName, string title, Kind kind)
        {
            if (!CompatibilityManager.TryGet(guid, out PluginInfo info) || info.Instance == null)
            {
                return null;
            }
            try
            {
                Type session = info.Instance.GetType().Assembly.GetType(sessionTypeName, false);
                var adapter = new LooterGroupAdapter(name, title, kind, ((BepInEx.Unity.IL2CPP.BasePlugin)info.Instance).Config);
                if (session == null || !adapter.Resolve(session))
                {
                    QuickSearchPlugin.Logger.LogWarning(name + " " + info.Metadata.Version
                                                     + " is installed, but not in a shape this Quick Search knows; its containers show one at a time.");
                    return null;
                }
                return adapter;
            }
            catch (Exception e)
            {
                QuickSearchPlugin.Logger.LogWarning("Could not set up " + name + " support: " + e.Message);
                return null;
            }
        }

        private bool Resolve(Type session)
        {
            _pending = session.GetField("_pending", StaticAny);
            _display = session.GetField("_display", InstanceAny);
            _searchOrder = session.GetField("_searchOrder", InstanceAny);
            Type entry = session.GetNestedType("Entry", BindingFlags.NonPublic | BindingFlags.Public);
            if (_pending == null || _display == null || _searchOrder == null || entry == null)
            {
                return false;
            }
            _entryContainer = entry.GetField("Container", InstanceAny);
            _entryItem = entry.GetField("Item", InstanceAny);
            _entryOpened = entry.GetField("IsOpened", InstanceAny);
            _entryIndex = entry.GetField(_kind == Kind.Cabinet ? "DrawerIndex" : "Index", InstanceAny);
            _entryCabinet = _kind == Kind.Cabinet ? entry.GetField("CabinetIndex", InstanceAny) : null;
            return _entryContainer != null && _entryContainer.FieldType == typeof(LootableContainer)
                   && _entryItem != null && typeof(SearchableItem).IsAssignableFrom(_entryItem.FieldType)
                   && _entryOpened != null && _entryOpened.FieldType == typeof(bool)
                   && _entryIndex != null && _entryIndex.FieldType == typeof(int)
                   && (_kind != Kind.Cabinet || (_entryCabinet != null && _entryCabinet.FieldType == typeof(int)));
        }

        /// <summary>The prepared group whose opened container is <paramref name="opened"/>, or null.</summary>
        public ContainerGroup ReadPending(SearchableItem opened)
        {
            object session = _pending.GetValue(null);
            if (session == null)
            {
                return null;
            }
            if (!(_display.GetValue(session) is IList display) || !(_searchOrder.GetValue(session) is IList order) || display.Count < 2)
            {
                return null;
            }

            var byEntry = new Dictionary<object, ContainerSection>();
            var group = new ContainerGroup { Title = _title, Source = _name };
            int cabinets = 0;
            foreach (object entry in display)
            {
                if (_entryCabinet != null)
                {
                    cabinets = Math.Max(cabinets, (int)_entryCabinet.GetValue(entry) + 1);
                }
            }

            bool openedFound = false;
            foreach (object entry in display)
            {
                var section = new ContainerSection
                {
                    Container = _entryContainer.GetValue(entry) as LootableContainer,
                    Item = _entryItem.GetValue(entry) as SearchableItem,
                    IsOpened = (bool)_entryOpened.GetValue(entry)
                };
                if (section.Container == null || section.Item == null)
                {
                    return null;
                }
                int index = (int)_entryIndex.GetValue(entry) + 1;
                if (_kind == Kind.Cabinet)
                {
                    int cabinet = (int)_entryCabinet.GetValue(entry) + 1;
                    section.Line = cabinet - 1;
                    section.LineLabel = cabinets > 1 ? "CABINET " + cabinet : null;
                    section.ShortLabel = "DRAWER " + index;
                    section.Label = cabinets > 1 ? "CABINET " + cabinet + "  ·  DRAWER " + index : "DRAWER " + index;
                }
                else
                {
                    section.Label = "JACKET " + index;
                }
                if (section.IsOpened)
                {
                    openedFound = section.Item == opened;
                }
                group.Display.Add(section);
                byEntry[entry] = section;
            }
            if (!openedFound)
            {
                // A session left over from some other container; not ours.
                return null;
            }

            foreach (object entry in order)
            {
                if (byEntry.TryGetValue(entry, out ContainerSection section))
                {
                    group.SearchOrder.Add(section);
                }
            }
            if (group.SearchOrder.Count != group.Display.Count)
            {
                return null;
            }

            string noun = _kind == Kind.Cabinet ? "drawer" : "jacket";
            group.AutoSearch = ReadBool("1. General", "Search every " + noun + " automatically", true);
            group.ResumePartial = ReadBool("1. General", "Resume half-searched " + noun + "s", true);
            group.SlideOpen = _kind == Kind.Cabinet && ReadBool("1. General", "Slide drawers open as they are searched", true);
            return group;
        }

        private bool ReadBool(string section, string key, bool fallback)
        {
            if (_config != null && _config.TryGetEntry(new ConfigDefinition(section, key), out ConfigEntry<bool> entry))
            {
                return entry.Value;
            }
            return fallback;
        }
    }
}
