using System;
using EFT;
using EFT.InventoryLogic;
using UnityEngine;

namespace QuickSearch
{
    /// <summary>
    /// The number the loot screen prints in an item's bottom-right corner, worked out the way
    /// <c>GridItemView.UpdateInfo</c> and <c>ItemView.SetItemValue</c> do it (EFT 0.16.9), so the
    /// card never shows more than the game would: weapon and magazine ammo through the game's
    /// own magazine-check and Mag Drills rules (<c>Magazine.GetAmmoCountByLevel</c>), "?" for an
    /// item the player hasn't examined, the game's colours.
    ///
    /// Order as in the game: the stack count is written first, then a type-specific value
    /// replaces it when the item has one.
    /// </summary>
    internal static class ItemValues
    {
        /// <summary>The game's ItemView.ValueFormat: count in colour, then "/max".</summary>
        private const string ValueFormat = "<color={2}>{0}</color>/{1}";

        public static string For(Item item, Player.PlayerInventoryController controller, bool examined)
        {
            try
            {
                string value = StackCount(item);
                string specific = Specific(item, controller, examined);
                return specific ?? value;
            }
            catch (Exception e)
            {
                Diagnostics.Debug("No value for " + item + ": " + e.Message);
                return string.Empty;
            }
        }

        private static string StackCount(Item item)
        {
            if (item.UnlimitedCount)
            {
                return Colour(StackColour(item), "A LOT".Localized());
            }
            return item.StackObjectsCount != 1 ? Colour(StackColour(item), item.StackObjectsCount.ToString()) : string.Empty;
        }

        /// <summary>GridItemView.GetStackColor.</summary>
        private static string StackColour(Item item)
        {
            if (item?.TryCast<Money>() != null)
            {
                return "#8db500";
            }
            return item?.TryCast<Ammo>() != null ? "#dadabc" : "#b6c1c7";
        }

        /// <summary>The type-specific value, or null when the item has none (the stack count stays).</summary>
        private static string Specific(Item item, Player.PlayerInventoryController controller, bool examined)
        {
            if (item?.TryCast<Weapon>() is Weapon weapon)
            {
                Magazine magazine = weapon.GetCurrentMagazine();
                int count = 0;
                int max = 0;
                if (magazine != null)
                {
                    count = magazine.Count;
                    max = magazine.MaxCount;
                }
                else if (weapon.ReloadMode == Weapon.EReloadMode.OnlyBarrel)
                {
                    foreach (Slot chamber in weapon.Chambers)
                    {
                        if (chamber.ContainedItem?.TryCast<Ammo>() != null)
                        {
                            count++;
                        }
                    }
                    max = weapon.Chambers.Length;
                }
                if (max == 0)
                {
                    // The game prints nothing for a gun with no magazine and no chambers to count.
                    return string.Empty;
                }
                string colour = (float)count / max < 0.15f ? "red" : "#dadabc";
                return Value(item, controller, examined, colour, count, max, null, true);
            }

            RepairableComponent[] repairables = null;
            bool armour = item.TryGetItemComponent(out ArmorComponent _) || item.TryGetItemComponent(out ArmorHolderComponent _);
            if (armour)
            {
                float durability = 0f;
                float maxDurability = 0f;
                bool any = false;
                foreach (RepairableComponent repairable in item.GetItemComponentsInChildren<RepairableComponent>())
                {
                    any = true;
                    durability += repairable.Durability;
                    maxDurability += repairable.MaxDurability;
                }
                if (any)
                {
                    return maxDurability > Mathf.Epsilon
                        ? Value(item, controller, examined, durability <= 0f ? "#ff0000" : "#ffffff", UMath.Round(durability), UMath.Round(maxDurability))
                        : null;
                }
            }
            _ = repairables;

            SideEffectComponent sideEffect = item.GetItemComponent<SideEffectComponent>();
            if (sideEffect != null && sideEffect.Value > 0f)
            {
                return Value(item, controller, examined, sideEffect.Value / sideEffect.MaxResource < 0.15f ? "red" : "#009225",
                    (int)sideEffect.Value, sideEffect.MaxResource, "#009225");
            }
            if (item?.TryCast<Magazine>() is Magazine mag)
            {
                return Value(item, controller, examined, "#dadabc", mag.Count, mag.MaxCount);
            }
            if (item?.TryCast<AmmoBox>() is AmmoBox box)
            {
                return Value(item, controller, examined, "#dadabc", box.Count, box.MaxCount);
            }
            MedKitComponent medkit = item.GetItemComponent<MedKitComponent>();
            if (medkit != null)
            {
                return Value(item, controller, examined, "#ff5335", UMath.RoundToInt(medkit.HpResource), UMath.RoundToInt(medkit.MaxHpResource));
            }
            FoodDrinkComponent food = item.GetItemComponent<FoodDrinkComponent>();
            if (food != null && food.MaxResource > 1f)
            {
                return Value(item, controller, examined, "#ff5335", UMath.RoundToInt(food.HpPercent), UMath.RoundToInt(food.MaxResource));
            }
            if (item.GetItemComponent<DogtagComponent>() != null)
            {
                // The game prints a dogtag's level as an inscription, not a value.
                return null;
            }
            ResourceComponent resource = item.GetItemComponent<ResourceComponent>();
            if (resource != null && resource.MaxResource > 0f)
            {
                return Value(item, controller, examined, "#dadabc", (int)resource.Value, resource.MaxResource);
            }
            KeyComponent key = item.GetItemComponent<KeyComponent>();
            if (key != null)
            {
                int uses = key.Template.MaximumNumberOfUsage;
                return uses > 0
                    ? Value(item, controller, examined, "#ff5335", uses - key.NumberOfUsages, uses)
                    : null;
            }
            if (item?.TryCast<RepairKit>() is RepairKit kit)
            {
                float left = kit.Resource;
                float half = kit.MaxRepairResource / 2f;
                return Value(item, controller, examined, Math.Ceiling(left) <= 0.0 ? "#ff0000" : "#ffffff",
                    left > half ? Math.Floor(left) : Math.Ceiling(left), kit.MaxRepairResource);
            }
            return null;
        }

        /// <summary>
        /// ItemView.SetItemValue with the two-value format: "?/?" for an unexamined item, and for
        /// anything holding a magazine the game's own estimate (exact only once the magazine has
        /// been checked or the skill allows).
        /// </summary>
        private static string Value(Item item, Player.PlayerInventoryController controller, bool examined,
            string colour, object current, object max, string colour2 = null, bool weaponFormat = false)
        {
            if (!examined)
            {
                current = "?";
                max = "?";
            }
            else if (controller != null)
            {
                Magazine magazine = item.GetCurrentMagazine();
                if (magazine != null && !item.UnlimitedCount)
                {
                    Profile profile = controller.Profile;
                    int skill = UMath.Max(profile.MagDrillsMastering, profile.CheckedMagazineSkillLevel(magazine.Id), magazine.CheckOverride);
                    return magazine.GetAmmoCountByLevel(Convert.ToInt32(current), Convert.ToInt32(max), skill, colour,
                        controller.CheckedMagazine(magazine), controller.IsItemEquipped(item), ValueFormat);
                }
            }
            if (weaponFormat && examined)
            {
                return string.Format(ValueFormat, current, max, colour);
            }
            return "<color=" + colour + ">" + current + "</color><color=" + (colour2 ?? colour) + ">/" + max + "</color>";
        }

        private static string Colour(string colour, string text) => "<color=" + colour + ">" + text + "</color>";
    }
}
