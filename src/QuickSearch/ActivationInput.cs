using EFT;
using EFT.Interactive;
using EFT.InventoryLogic;
using EFT.UI;
using UnityEngine;

namespace QuickSearch
{
    /// <summary>
    /// Tells a tap of the interact key from a hold, on a container's "Search" action only.
    ///
    /// The game sends the interact key as two commands, BeginInteracting on press and
    /// EndInteracting on release, whatever key the player bound to it. The interaction menu runs
    /// the selected action on BeginInteracting. For a supported container that one press is held
    /// back here instead:
    ///
    /// - released before the hold time: the held-back vanilla action runs, so the normal loot
    ///   screen opens (a tap behaves as before, only on release instead of on press);
    /// - still held at the hold time: the same vanilla action runs, with Quick Search armed to take
    ///   the place of the loot screen. Releasing afterwards does nothing: taking an item needs a
    ///   new press.
    ///
    /// Every other action (doors, switches, exits, loose loot, corpses, the container's other
    /// actions) is never touched.
    /// </summary>
    internal static class ActivationInput
    {
        private sealed class Pending
        {
            public GamePlayerOwner Owner;
            public InteractionAction Action;
            public LootableContainer Container;
            public float PressedAt;
            public bool Fired;
        }

        private static Pending _pending;

        public static bool IsPending => _pending != null;

        /// <summary>From the interaction menu, on BeginInteracting. True: the press is held back.</summary>
        public static bool TryBegin(GamePlayerOwner owner, AvailableInteractionState state)
        {
            if (!Settings.Enabled.Value || owner == null || state == null || QuickSearchController.IsActive)
            {
                return false;
            }
            InteractionAction action = state.SelectedAction;
            if (action == null || action.Disabled || action.Action == null || action.Name != "Search")
            {
                return false;
            }
            Player player = owner.Player;
            if (player == null || !player.IsYourPlayer || player.HealthController == null || !player.HealthController.IsAlive)
            {
                return false;
            }
            if (!(player.InteractableObject?.TryCast<LootableContainer>() is LootableContainer container) || !IsSupported(container))
            {
                return false;
            }

            _pending = new Pending
            {
                Owner = owner,
                Action = action,
                Container = container,
                PressedAt = Time.unscaledTime
            };
            if (Diagnostics.States)
            {
                Diagnostics.Debug("Activation pending on " + container.name + " (" + container.Id + ").");
            }
            return true;
        }

        /// <summary>From either input hook, on EndInteracting.</summary>
        public static void End()
        {
            Pending pending = _pending;
            _pending = null;
            if (pending == null || pending.Fired)
            {
                return;
            }
            // A tap: exactly what vanilla would have done on the press.
            if (Diagnostics.States)
            {
                Diagnostics.Debug("Tap: normal loot screen for " + pending.Container.name + ".");
            }
            RunVanilla(pending);
        }

        /// <summary>Every frame. Cheap when nothing is pending.</summary>
        public static void Tick()
        {
            Pending pending = _pending;
            if (pending == null || pending.Fired)
            {
                return;
            }

            Player player = pending.Owner != null ? pending.Owner.Player : null;
            if (player == null || pending.Container == null || player.InteractableObject != pending.Container
                || player.HealthController == null || !player.HealthController.IsAlive)
            {
                // Looked away or the target vanished while the key was down: nothing happens, as
                // nothing would have been selected any more.
                _pending = null;
                return;
            }

            if ((Time.unscaledTime - pending.PressedAt) * 1000f < Settings.HoldMilliseconds.Value)
            {
                return;
            }

            pending.Fired = true;
            if (Diagnostics.States)
            {
                Diagnostics.Debug("Hold reached: Quick Search armed for " + pending.Container.name + ".");
            }
            QuickSearchController.Arm(pending.Owner, pending.Container);
            RunVanilla(pending);
        }

        public static void Reset()
        {
            _pending = null;
        }

        /// <summary>
        /// A container Quick Search can show: a static loot container whose loot has been spawned,
        /// that is searchable, in the scene, and not locked.
        /// </summary>
        public static bool IsSupported(LootableContainer container)
        {
            return container != null
                   && container.isActiveAndEnabled
                   && container.DoorState == EDoorState.Shut
                   && container.ItemOwner != null
                   && container.ItemOwner.RootItem?.TryCast<SearchableItem>() != null;
        }

        private static void RunVanilla(Pending pending)
        {
            try
            {
                pending.Action.Action.Invoke();
            }
            catch (System.Exception e)
            {
                QuickSearchController.Disarm();
                Diagnostics.Error("The container's Search action failed: " + e);
            }
        }
    }
}
