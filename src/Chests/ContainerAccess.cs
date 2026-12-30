using System;
using HarmonyLib;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Homestead
{
    internal static class ContainerAccess
    {
        // These members can be private in the retail game even when public in reference assemblies.
        static readonly Func<Container, long, bool> Check = AccessTools.MethodDelegate<Func<Container, long, bool>>(
            AccessTools.Method(typeof(Container), "CheckAccess", new[] { typeof(long) }));
        static readonly Func<Container, bool> Load = AccessTools.MethodDelegate<Func<Container, bool>>(
            AccessTools.Method(typeof(Container), "Load", Type.EmptyTypes));
        static readonly AccessTools.FieldRef<Container, bool> Loading =
            AccessTools.FieldRefAccess<Container, bool>("m_loading");

        // Never claim ownership. The normal open/close interaction is left to the player.
        internal static string Refusal(Player player, Container chest)
        {
            if (!player || !chest || chest.GetComponent<Piece>()?.IsPlacedByPlayer() != true ||
                chest.GetComponentInParent<Vagon>() || chest.GetComponentInParent<Ship>() ||
                chest.GetComponent<TombStone>()) return "unsupported container";
            if (chest.IsInUse()) return "in use";
            var view = chest.GetComponent<ZNetView>();
            if (!view || !view.IsValid() || view.GetZDO() == null) return "invalid network object";
            if (ChestDiscovery.Excluded(view)) return "excluded";
            if (!view.IsOwner()) return "not locally owned";
            var pos = chest.transform.position;
            if (player.GetPlayerID() == 0 || !Check(chest, player.GetPlayerID())) return "access denied";
            return PrivateArea.CheckAccess(pos, 0f, false, false) ? null : "ward denied";
        }

        private static bool CanWriteContainer(Player player, Container chest) =>
            Plugin.Active && player && chest && ChestDiscovery.Supported(chest) &&
            ChestStatus.Assess(player, chest, Vector3.Distance(player.transform.position, chest.transform.position)) == null;

        internal static bool TryPrepareContainerMutation(Player player, Container chest) =>
            CanWriteContainer(player, chest) && !HoldsUnloadableItems(chest) && CanWriteContainer(player, chest);

        private static readonly ConditionalWeakTable<Container, StockSnapshot> Snapshots = new();

        private static bool HoldsUnloadableItems(Container chest) => HoldsUnloadableItems(chest, out _, false);

        internal static bool HoldsUnloadableItems(Container chest, out bool reused, bool preview = true)
        {
            reused = false;
            if (Loading(chest)) return true;
            try
            {
                return !LoadAndValidate(chest, preview, out reused);
            }
            catch (Exception error)
            {
                // A partially loaded inventory must never be saved over the original.
                Plugin.Log.LogWarning($"Skipping chest after failed inventory load: {error.GetType().Name}");
                return true;
            }
        }

        private static bool LoadAndValidate(Container chest, bool preview, out bool reused)
        {
            reused = false;
            var saved = chest.GetComponent<ZNetView>().GetZDO().GetByteArray(ZDOVars.s_items);
            long units = 0;
            if (saved != null)
            {
                var snapshot = Snapshots.GetOrCreateValue(chest);
                reused = preview && snapshot.Matches(saved, out units);
                if (!reused)
                {
                    if (!SavedItemUnits.TryCount(saved, out units)) return false;
                    if (preview) snapshot.Remember(saved, units);
                }
            }
            Load(chest);
            var inventory = chest.GetInventory();
            return !Loading(chest) && inventory != null && SavedItemUnits.Count(inventory) == units;
        }

        internal static int CountStock(Container chest, string name, int quality) =>
            chest.GetInventory().CountItems(name, quality);
    }
}
