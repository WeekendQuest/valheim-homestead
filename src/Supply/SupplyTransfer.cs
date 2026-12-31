using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Homestead.InventoryMoves;

namespace Homestead
{
    // Owns the active action, backpack staging, debit tracking and final settlement.
    internal static class SupplyTransfer
    {
        private static SupplyAction _current;

        /// <summary>The open action, if any. One is open at a time.</summary>
        internal static SupplyAction Current => _current;

        /// <summary>Opens an action, or returns null while another one is open.</summary>
        internal static SupplyAction Begin(Player player, string description = "transfer", string trigger = "build-payment")
        {
            if (!player || _current != null) return null;
            _current = new SupplyAction(player) { TraceId = SessionLog.Begin(description), Trigger = trigger };
            return _current;
        }

        /// <summary>
        ///     Closes <paramref name="action" />. What a craft holds and was not charged goes back
        ///     first, after a normal end and after an exception alike, since it is in no inventory
        ///     (see <see cref="CraftReservations.ReturnHeld" />). After a normal end, whatever it took into the player
        ///     inventory and did not use goes back to the containers it came from; what cannot go
        ///     back stays in the player inventory. After an exception those items do not move: they
        ///     stay in the player inventory, so they are neither lost nor duplicated.
        /// </summary>
        internal static void End(SupplyAction action, bool completedNormally)
        {
            if (action == null || !ReferenceEquals(action, _current)) return;
            _current = null;
            try
            {
                Settle(action, completedNormally);
                action.ReportOutput();
            }
            finally
            {
                // Keep completed transactions visible to live log readers with a single flush.
                if (SessionLog.Enabled)
                    SessionLog.Write($"action={action.TraceId} end exception={!completedNormally} full={action.InventoryFull}", flush: true);
            }
        }

        private static void Settle(SupplyAction action, bool completedNormally)
        {
            CraftReservations.ReturnHeld(action);
            if (!completedNormally || action.Ledger.Count == 0) return;

            foreach (var name in action.Ledger.Select(x => x.Name).Distinct().ToList())
            {
                var remaining = action.Unconsumed(name);
                for (var i = action.Ledger.Count - 1; i >= 0 && remaining > 0; i--)
                {
                    var entry = action.Ledger[i];
                    if (entry.Name != name || entry.Units <= 0) continue;
                    var returned = 0;
                    try
                    {
                        Return(action, entry, Mathf.Min(remaining, entry.Units), ref returned);
                    }
                    catch (Exception e)
                    {
                        // Called from finalizers: a failed return is logged, never rethrown. What
                        // did not go back stays in the player inventory.
                        Plugin.Log.LogError($"Homestead could not return every item it took ({e.GetType().Name})");
                    }
                    finally
                    {
                        entry.Units -= returned;
                        remaining -= returned;
                        if (SessionLog.Enabled)
                            SessionLog.Write($"action={action.TraceId} inventory-refund item={name} chest={entry.Container.GetHashCode()} returned={returned} outstanding={remaining}");
                    }
                }
            }
        }

        /// <summary>Drops an open action without moving anything (module off, new session).</summary>
        internal static void Abandon()
        {
            _current = null;
            InventoryMoves.Reset();
        }

        /// <summary>
        ///     Takes up to <paramref name="amount" /> units named <paramref name="name" /> from the
        ///     eligible containers, nearest first, into the player inventory. A quality below 0 takes
        ///     any quality. Only items at or above the world level are taken, as the vanilla
        ///     requirement checks count only those. Returns the units that arrived.
        /// </summary>
        internal static int Pull(SupplyAction action, string name, int quality, int amount)
        {
            if (action == null || !ReferenceEquals(action, _current) || amount <= 0 ||
                string.IsNullOrEmpty(name) || !action.Player || action.Inventory == null) return 0;

            var arrived = 0;
            foreach (var container in SupplyContainers.Eligible(action.Player, action.Trigger))
            {
                if (arrived >= amount) break;
                var source = SupplyContainers.PrepareSource(action.Player, container, name, quality);
                if (source == null) continue;

                foreach (var item in new List<ItemDrop.ItemData>(source.GetAllItems()))
                {
                    if (arrived >= amount) break;
                    if (!CanTake(item, name, quality)) continue;

                    var wanted = Mathf.Min(amount - arrived, item.m_stack);
                    var room = Capacity(action.Inventory, item);
                    if (room < wanted) action.InventoryFull = true;
                    if (room <= 0) continue;

                    var take = Mathf.Min(wanted, room);
                    var template = item.Clone();
                    var chestBefore = SessionLog.Enabled ? CountExact(source, template) : 0;
                    // AddItem can clone the instance. Identify a unique arrival by excluding
                    // everything already in the backpack before this specific transfer.
                    var existing = template.m_shared.m_maxStackSize == 1
                        ? action.Inventory.GetAllItems().ToArray() : null;
                    var moved = 0;
                    try
                    {
                        Move(item, template, source, action.Inventory, take, ref moved);
                    }
                    finally
                    {
                        // Registered even when the move threw: what arrived is in the ledger, so a
                        // normal end can still return it, and an exceptional end leaves it where
                        // it is, accounted for.
                        if (moved > 0)
                        {
                            var arrival = existing == null ? null : action.Inventory.GetAllItems()
                                .FirstOrDefault(x => SameKind(x, template) && !existing.Contains(x));
                            action.Ledger.Add(new SupplyLedgerEntry(container, template, moved, arrival));
                            arrived += moved;
                            if (SessionLog.Enabled)
                                SessionLog.Write($"action={action.TraceId} chest={container.GetHashCode()} to-backpack item={name} units={moved} before={chestBefore} after={CountExact(source, template)} distance={ChestStatus.TransferDistance(container)}");
                            SupplyContainers.Invalidate();
                        }
                    }
                    if (moved < take) action.InventoryFull = true;
                }
            }

            return arrived;
        }

        /// <summary>
        ///     The units of <paramref name="name" /> in <paramref name="inventory" /> at or above the
        ///     world level, of one quality or of all (quality below 0). Counted directly, so the
        ///     requirement counting patch never adds container stock to it.
        /// </summary>
        internal static int CountRaw(Inventory inventory, string name, int quality)
        {
            if (inventory == null) return 0;
            var total = 0;
            foreach (var item in inventory.GetAllItems())
            {
                if (item?.m_shared == null || item.m_shared.m_name != name) continue;
                if (quality >= 0 && item.m_quality != quality) continue;
                if (item.m_worldLevel < Game.m_worldLevel) continue;
                total += item.m_stack;
            }
            return total;
        }

        /// <summary>
        ///     Shows why an action could not be fully supplied: a full inventory, or missing items.
        /// </summary>
        internal static void ShowShortage(SupplyAction action)
        {
            if (action?.Player == null || !action.Player) return;
            if (action.InventoryFull)
                action.Player.Message(MessageHud.MessageType.Center,
                    "Inventory full");
            else
                action.Player.Message(MessageHud.MessageType.Center,
                    "Missing materials");
        }

        // Moves up to amount units of the entry's kind from the player inventory back to the
        // container it came from. returned counts what arrived there, also when a move throws.
        private static void Return(SupplyAction action, SupplyLedgerEntry entry, int amount, ref int returned)
        {
            var container = entry.Container;
            if (!container || amount <= 0) return;
            if (!ContainerAccess.TryPrepareContainerMutation(action.Player, container)) return;
            var target = container.GetInventory();
            if (target == null) return;

            try
            {
                foreach (var item in new List<ItemDrop.ItemData>(action.Inventory.GetAllItems()))
                {
                    if (returned >= amount) break;
                    if (!SameKind(item, entry.Template)) continue;
                    if (entry.Template.m_shared.m_maxStackSize == 1 &&
                        !ReferenceEquals(item, entry.Arrival)) continue;
                    if (action.Player.IsItemEquiped(item)) continue;
                    var room = Capacity(target, item);
                    if (room <= 0) break;
                    var take = Mathf.Min(amount - returned, Mathf.Min(item.m_stack, room));
                    var moved = 0;
                    try
                    {
                        Move(item, item.Clone(), action.Inventory, target, take, ref moved);
                    }
                    finally
                    {
                        returned += moved;
                    }
                }
            }
            finally
            {
                if (returned > 0) SupplyContainers.Invalidate();
            }
        }

        /// <summary>
        ///     Records a removal from the open action's player inventory. Called by the consumption
        ///     patches with the count of <paramref name="name" /> before and after the removal.
        ///     Returns the units the removal took from the inventory.
        /// </summary>
        internal static int RecordDebit(Inventory inventory, string name, int before)
        {
            var action = _current;
            if (action == null || before < 0 || !ReferenceEquals(inventory, action.Inventory)) return 0;
            var removed = before - CountAll(inventory, name);
            if (removed <= 0) return 0;
            if (SessionLog.Enabled)
                SessionLog.Write($"action={action.TraceId} backpack-payment item={name} units={removed}");
            action.Debited[name] = action.DebitedUnits(name) + removed;
            return removed;
        }

        /// <summary>
        ///     The count of <paramref name="name" /> to measure a removal against, or -1 when the
        ///     removal is not the open action's to record. With <paramref name="countHeld" />, a name
        ///     the action holds is measured too, so that the part of the removal the inventory did
        ///     not supply can be charged to the held units.
        /// </summary>
        internal static int DebitBaseline(Inventory inventory, string name, bool countHeld = false)
        {
            var action = _current;
            if (action == null || InventoryMoves.InProgress || string.IsNullOrEmpty(name) ||
                !ReferenceEquals(inventory, action.Inventory)) return -1;
            if (action.Ledger.All(x => x.Name != name) && !(countHeld && action.Held.Any(x => x.Name == name)))
                return -1;
            return CountAll(inventory, name);
        }

        private static int CountAll(Inventory inventory, string name)
        {
            var total = 0;
            foreach (var item in inventory.GetAllItems())
                if (item?.m_shared != null && item.m_shared.m_name == name)
                    total += item.m_stack;
            return total;
        }
    }
}
