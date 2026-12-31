using System;
using System.Collections.Generic;
using UnityEngine;
using static Homestead.InventoryMoves;

namespace Homestead
{
    internal static class CraftReservations
    {
        /// <summary>
        ///     Takes up to <paramref name="amount" /> units named <paramref name="name" /> from the
        ///     eligible containers, nearest first, into the action's held set instead of the player
        ///     inventory, so a craft needs no room there for its materials. Quality and world level
        ///     are chosen as <see cref="SupplyTransfer.Pull" /> chooses them. Returns the units held.
        /// </summary>
        internal static int Hold(SupplyAction action, string name, int quality, int amount)
        {
            if (action == null || !ReferenceEquals(action, SupplyTransfer.Current) || amount <= 0 ||
                string.IsNullOrEmpty(name) || !action.Player) return 0;

            var held = 0;
            foreach (var container in SupplyContainers.Eligible(action.Player, action.Trigger))
            {
                if (held >= amount) break;
                var source = SupplyContainers.PrepareSource(action.Player, container, name, quality);
                if (source == null) continue;

                foreach (var item in new List<ItemDrop.ItemData>(source.GetAllItems()))
                {
                    if (held >= amount) break;
                    if (!CanTake(item, name, quality)) continue;

                    var template = item.Clone();
                    var chestBefore = SessionLog.Enabled ? CountExact(source, template) : 0;
                    var removed = 0;
                    try
                    {
                        Withdraw(item, template, source, Mathf.Min(amount - held, item.m_stack), ref removed);
                    }
                    finally
                    {
                        // Registered even when the removal threw: what left the container is held,
                        // so the end of the action returns it.
                        if (removed > 0)
                        {
                            action.Held.Add(new SupplyLedgerEntry(container, template, removed));
                            held += removed;
                            if (SessionLog.Enabled)
                                SessionLog.Write($"action={action.TraceId} chest={container.GetHashCode()} reserved item={name} units={removed} before={chestBefore} after={CountExact(source, template)} distance={ChestStatus.TransferDistance(container)}");
                            SupplyContainers.Invalidate();
                        }
                    }
                }
            }

            return held;
        }

        /// <summary>
        ///     The units the open action holds that <see cref="Inventory.CountItems" /> would count in
        ///     <paramref name="inventory" /> if they were there: of <paramref name="name" /> (every
        ///     name when null), of one quality or of all (below 0), and with
        ///     <paramref name="matchWorldLevel" /> only those at or above the world level. Zero for
        ///     any inventory other than the open action's player inventory.
        /// </summary>
        internal static int HeldCount(Inventory inventory, string name, int quality, bool matchWorldLevel)
        {
            var action = SupplyTransfer.Current;
            if (action == null || action.Held.Count == 0 || !ReferenceEquals(inventory, action.Inventory)) return 0;
            var total = 0;
            foreach (var entry in action.Held)
                if (entry.Units > 0 && HeldMatches(entry.Template, name, quality, matchWorldLevel))
                    total += entry.Units;
            return total;
        }

        /// <summary>
        ///     Charges up to <paramref name="units" /> units to what the open action holds: the part
        ///     of a removal by name from its player inventory that the inventory did not supply. The
        ///     units are charged as that removal would have taken them from the inventory, by its
        ///     quality and world level rule, the units taken first charged first, and never more than
        ///     are held. A charged unit is consumed: it does not go back.
        /// </summary>
        internal static void ChargeHeld(Inventory inventory, string name, int quality, bool matchWorldLevel, int units)
        {
            var action = SupplyTransfer.Current;
            if (action == null || units <= 0 || string.IsNullOrEmpty(name) ||
                !ReferenceEquals(inventory, action.Inventory)) return;
            foreach (var entry in action.Held)
            {
                if (units <= 0) break;
                if (entry.Units <= 0 || !HeldMatches(entry.Template, name, quality, matchWorldLevel)) continue;
                var charged = Mathf.Min(units, entry.Units);
                entry.Units -= charged;
                units -= charged;
                if (SessionLog.Enabled)
                    SessionLog.Write($"action={action.TraceId} reserved-payment item={name} units={charged}");
            }
        }

        // The filters of Inventory.CountItems, applied to a held entry.
        private static bool HeldMatches(ItemDrop.ItemData template, string name, int quality, bool matchWorldLevel)
        {
            return (name == null || template.m_shared.m_name == name) &&
                   (quality < 0 || template.m_quality == quality) &&
                   (!matchWorldLevel || template.m_worldLevel >= Game.m_worldLevel);
        }

        /// <summary>
        ///     Returns every unit <paramref name="action" /> holds and was not charged: to the
        ///     container it came from, else into the player inventory, else dropped at the player and
        ///     logged. Each step is measured. Called from finalizers, so a failure is logged, never
        ///     thrown.
        /// </summary>
        internal static void ReturnHeld(SupplyAction action)
        {
            if (action == null) return;
            for (var i = action.Held.Count - 1; i >= 0; i--)
            {
                var entry = action.Held[i];
                if (entry.Units <= 0) continue;
                try
                {
                    ReturnHeldEntry(action, entry);
                }
                catch (Exception e)
                {
                    Plugin.Log.LogError($"Homestead could not return every held item ({e.GetType().Name})");
                }
            }
        }
    }
}
