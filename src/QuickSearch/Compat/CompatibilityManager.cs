using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Bootstrap;

namespace QuickSearch.Compat
{
    /// <summary>
    /// Finds the mods Quick Search works with, from BepInEx's registered plugin metadata (GUID and
    /// version), never from file names. Nothing here is a hard dependency: a mod that is absent,
    /// or present in a shape this build was not written against, leaves Quick Search on its
    /// standard behaviour.
    /// </summary>
    internal static class CompatibilityManager
    {
        public const string CabinetLooterGuid = "com.mybutthasarash.cabinetlooter";
        public const string JacketLooterGuid = "com.mybutthasarash.jacketlooter";
        public const string UIFixesGuid = "com.tyfon.uifixes";
        public const string FikaGuid = "com.fika.core";

        public static LooterGroupAdapter CabinetLooter { get; private set; }
        public static LooterGroupAdapter JacketLooter { get; private set; }

        private static readonly List<string> Others = new List<string>();

        public static void Initialize()
        {
            CabinetLooter = LooterGroupAdapter.TryCreate(
                CabinetLooterGuid, "Cabinet Looter", "CabinetLooter.CabinetSession",
                "FILING CABINET", LooterGroupAdapter.Kind.Cabinet);
            JacketLooter = LooterGroupAdapter.TryCreate(
                JacketLooterGuid, "Jacket Looter", "JacketLooter.JacketSession",
                "JACKETS", LooterGroupAdapter.Kind.Jacket);

            Settings.CabinetLooterStatus.Value = Describe(CabinetLooterGuid, CabinetLooter);
            Settings.JacketLooterStatus.Value = Describe(JacketLooterGuid, JacketLooter);

            // UI Fixes needs no adapter: Quick Search takes items through the same game call that
            // Ctrl+click uses (ItemManipulator.QuickFindAppropriatePlace), which UI Fixes already
            // patches, so its stacking and quick-move rules apply on their own.
            Settings.UIFixesStatus.Value = TryGet(UIFixesGuid, out PluginInfo uiFixes)
                ? "Detected " + uiFixes.Metadata.Version + ": its quick-move rules apply"
                : "Not installed";

            Others.Clear();
            if (TryGet(FikaGuid, out PluginInfo fika))
            {
                Others.Add("Fika " + fika.Metadata.Version + " (not tested with Quick Search)");
            }
            Settings.OtherStatus.Value = Others.Count > 0 ? string.Join("; ", Others.ToArray()) : "None detected";

            if (Settings.LogCompatibility.Value)
            {
                QuickSearchPlugin.Logger.LogInfo("Compatibility: Cabinet Looter: " + Settings.CabinetLooterStatus.Value
                                              + ". Jacket Looter: " + Settings.JacketLooterStatus.Value
                                              + ". UI Fixes: " + Settings.UIFixesStatus.Value
                                              + ". Other: " + Settings.OtherStatus.Value + ".");
            }
        }

        public static bool TryGet(string guid, out PluginInfo info)
        {
            return BepInEx.Unity.IL2CPP.IL2CPPChainloader.Instance.Plugins.TryGetValue(guid, out info) && info != null;
        }

        private static string Describe(string guid, LooterGroupAdapter adapter)
        {
            if (!TryGet(guid, out PluginInfo info))
            {
                return "Not installed";
            }
            return adapter != null
                ? "Detected " + info.Metadata.Version + ": groups shown in Quick Search"
                : "Detected " + info.Metadata.Version + ": this version is not supported, containers show one at a time";
        }

        /// <summary>The group the installed looter mods have prepared for this container, or null.</summary>
        public static ContainerGroup GroupFor(EFT.InventoryLogic.SearchableItem opened)
        {
            try
            {
                if (CabinetLooter != null && Settings.UseCabinetLooter.Value)
                {
                    ContainerGroup group = CabinetLooter.ReadPending(opened);
                    if (group != null)
                    {
                        return group;
                    }
                }
                if (JacketLooter != null && Settings.UseJacketLooter.Value)
                {
                    ContainerGroup group = JacketLooter.ReadPending(opened);
                    if (group != null)
                    {
                        return group;
                    }
                }
            }
            catch (Exception e)
            {
                Diagnostics.Error("Could not read a looter mod's group; showing the container alone: " + e);
            }
            return null;
        }
    }
}
