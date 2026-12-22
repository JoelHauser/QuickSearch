using EFT;
using EFT.InputSystem;

namespace QuickSearch
{
    /// <summary>
    /// A melee swing (KnifeController.Kick) ends only on an event of its animation; it ignores the looting pose being put
    /// on or taken off, and the game's fast-forward does nothing to it. A swing that overlaps the pose can therefore hang,
    /// and the next weapon change waits for it for ever: every item and weapon key locked. So no swing starts in or out
    /// of the pose, a pose change made during one reaches the animator anyway, and HandsWatch ends one that still hangs.
    /// </summary>
    internal static class MeleeGuard
    {
        private static readonly string[] PoseStates = { "OPEN INVENTORY", "IN INVENTORY", "CLOSE INVENTORY" };

        public static Player.KnifeController Swinging(Player player)
        {
            Player.KnifeController knife = Knife(player);
            return knife != null && knife.CurrentOperation?.TryCast<Player.KnifeController.Kick>() != null ? knife : null;
        }

        /// <summary>An attack that must not reach the melee weapon now.</summary>
        public static bool Blocks(Player player, ECommand command)
        {
            if (command != ECommand.ToggleShooting && command != ECommand.ToggleAlternativeShooting
                && command != ECommand.PressAlternativeShooting)
            {
                return false;
            }
            Player.KnifeController knife = Knife(player);
            if (knife == null)
            {
                return false;
            }
            if (player.IsInventoryOpened)
            {
                return true;
            }
            foreach (string state in PoseStates)
            {
                if (knife.FirearmsAnimator.CurrentStateNameIs(1, state))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Puts the hands in or out of the looting pose, also in the middle of a swing.</summary>
        public static void SetPose(Player player, bool looting)
        {
            player.SetInventoryOpened(looting);
            Player.KnifeController knife = Swinging(player);
            if (knife != null)
            {
                knife.FirearmsAnimator.SetInventory(looting);
            }
        }

        /// <summary>Ends a hung swing as its animation would have: on to the weapon change that waits, or to idle.</summary>
        public static void End(Player player, Player.KnifeController knife)
        {
            knife.OnFireEnd();
            knife.FirearmsAnimator.SetInventory(player.IsInventoryOpened);
        }

        private static Player.KnifeController Knife(Player player)
        {
            return player != null && player.HandsController != null ? player.HandsController.TryCast<Player.KnifeController>() : null;
        }
    }
}
