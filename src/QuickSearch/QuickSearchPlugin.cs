using System;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using SPTushonka.Reflection.Il2Cpp;
using UnityEngine;
using HarmonyLib;
using QuickSearch.Compat;

namespace QuickSearch
{
    /// <summary>
    /// Quick Search: hold the interact key on a loot container to search it and take items from a
    /// small panel beside the crosshair, without opening the inventory screen.
    ///
    /// Nothing about looting is simulated. The container is opened by the game's own "Search"
    /// action (animation, distance check, statistics), searched by the game's own search operation
    /// (durations, skills, discovery order), and items move through the game's own quick-move
    /// transaction. Quick Search only replaces the screen that would have shown it all. See
    /// docs/TECHNICAL.md for every integration point.
    /// </summary>
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency(CompatibilityManager.CabinetLooterGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(CompatibilityManager.JacketLooterGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(CompatibilityManager.UIFixesGuid, BepInDependency.DependencyFlags.SoftDependency)]
    public class QuickSearchPlugin : BasePlugin
    {
        public const string PluginGuid = "com.mybutthasarash.quicksearch";
        public const string PluginName = "Quick Search";

        /// <summary>Must match the csproj's Version.</summary>
        public const string PluginVersion = "1.0.1";

        internal static ManualLogSource Logger;

        private Harmony _harmony;

        public override void Load()
        {
            Logger = Log;
            Settings.Bind(Config);

            _harmony = new Harmony(PluginGuid);
            try
            {
                Patches.Apply(_harmony);
                Patches.ApplyOptional(_harmony);
                Patches.ApplyItemInput();
            }
            catch (Exception e)
            {
                Patches.DisableAll();
                Log.LogError(PluginName + " " + PluginVersion
                             + " could not apply its patches, so the game is unmodified: " + e);
                return;
            }

            // BasePlugin is not a MonoBehaviour on IL2CPP: the per-frame tick and the Unity
            // messages live on a small injected component instead.
            Il2CppInjection.RegisterAll(typeof(QuickSearchPlugin).Assembly, Log);
            AddComponent<QuickSearchRunner>();

            Log.LogInfo(PluginName + " " + PluginVersion + " loaded.");
        }

        public override bool Unload()
        {
            CursorClip.Release();
            QuickSearchController.Shutdown();
            Patches.DisableAll();
            return true;
        }
    }

    /// <summary>The plugin's Unity messages: tick once a frame, compatibility check after every plugin loaded, cursor release.</summary>
    public class QuickSearchRunner : MonoBehaviour
    {
        public QuickSearchRunner(IntPtr pointer) : base(pointer) { }

        private void Start()
        {
            // Every other plugin has finished loading by now, so their metadata and config are in.
            CompatibilityManager.Initialize();
        }

        private void Update()
        {
            FrameCost.Begin();
            ActivationInput.Tick();
            AirdropTest.Tick();
            QuickSearchController.Tick();
            FrameCost.End(QuickSearchController.IsActive);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
            {
                // Never leave the cursor trapped when the player switches away.
                CursorClip.Release();
            }
        }

        private void OnDestroy()
        {
            CursorClip.Release();
            QuickSearchController.Shutdown();
        }
    }
}
