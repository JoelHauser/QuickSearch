using System;
using Comfort.Common;
using EFT;
using EFT.Airdrop;
using EFT.Communications;
using UnityEngine;

namespace QuickSearch
{
    /// <summary>
    /// Debugging: an airdrop on demand (F12), to try the card on its crate. The same call a red flare ends in,
    /// GameWorld.InitAirdrop at the drop point nearest a position, so plane, crate and loot are the game's own.
    /// </summary>
    internal static class AirdropTest
    {
        private static readonly string[] Directions = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };

        public static void Tick()
        {
            if (Settings.SpawnAirdrop == null || !Settings.SpawnAirdrop.Value)
            {
                return;
            }
            Settings.SpawnAirdrop.Value = false;
            try
            {
                Tell(Call());
            }
            catch (Exception e)
            {
                Diagnostics.Error("The test airdrop failed: " + e);
            }
        }

        private static string Call()
        {
            ClientGameWorld world = Singleton<GameWorld>.Instance?.TryCast<ClientGameWorld>();
            Player player = world != null ? world.MainPlayer : null;
            ServerAirdropManager manager = world != null && world.ClientSynchronizableObjectLogicProcessor != null
                ? world.ClientSynchronizableObjectLogicProcessor.ServerAirdropManager
                : null;
            if (player == null || manager == null || !manager._isInited)
            {
                return "No airdrop: you are not in a raid yet.";
            }
            Vector3 from = player.Transform.position;
            float nearest = float.MaxValue;
            float east = 0f;
            float north = 0f;
            foreach (AirdropPoint point in manager._airdropPoints)
            {
                if (point == null)
                {
                    continue;
                }
                // Measured as the game does (height included), so it is the point the game will pick.
                Vector3 at = point.transform.position;
                float x = at.x - from.x;
                float y = at.y - from.y;
                float z = at.z - from.z;
                float distance = x * x + y * y + z * z;
                if (distance < nearest)
                {
                    nearest = distance;
                    east = x;
                    north = z;
                }
            }
            if (nearest == float.MaxValue)
            {
                return "No airdrop: this map has no drop points.";
            }
            world.InitAirdrop(null, true, from);
            // North is not the same way on every map; this is the compass's.
            LevelSettings level = Singleton<LevelSettings>.Instance;
            double bearing = Math.Atan2(east, north) * 180.0 / Math.PI - (level != null ? level.NorthDirection : 0f);
            int turn = (int)Math.Round(bearing / 45.0);
            return "Airdrop on its way: it lands about " + (int)Math.Round(Math.Sqrt(east * east + north * north)) + " m "
                   + Directions[((turn % 8) + 8) % 8] + " of you.";
        }

        private static void Tell(string text)
        {
            QuickSearchPlugin.Logger.LogInfo(text);
            NotificationManager.DisplayMessageNotification(text, ENotificationDurationType.Long);
        }
    }
}
