using System;
using UnityEngine;

namespace Homestead
{
    internal static class InventoryMoves
    {
        private static int depth;
        internal static bool InProgress => depth > 0;
        internal static void Reset() => depth = 0;

        // Inventory callbacks can throw during measurement as well as during a move.
        private readonly struct Mutation : IDisposable
        {
            internal static Mutation Begin()
            {
                depth++;
                return default;
            }

            public void Dispose() => depth--;
        }

        internal static bool CanTake(ItemDrop.ItemData item, string name, int quality) =>
            SupplyContainers.IsSupply(item) && item.m_shared.m_name == name &&
            (quality < 0 || item.m_quality == quality) && item.m_worldLevel >= Game.m_worldLevel;

        internal static void ReturnHeldEntry(SupplyAction action, SupplyLedgerEntry entry)
        {
            using var mutation = Mutation.Begin();
            Inventory target = null;
            try
            {
                var container = entry.Container;
                if (container && ContainerAccess.TryPrepareContainerMutation(action.Player, container))
                    target = container.GetInventory();
            }
            catch (Exception e)
            {
                // The units then go on to the player inventory instead.
                Plugin.Log.LogError($"Homestead could not open a container to return a held item ({e.GetType().Name})");
            }

            if (target != null)
            {
                var returned = Insert(target, entry.Template, entry.Units);
                entry.Units -= returned;
                if (SessionLog.Enabled)
                    SessionLog.Write($"action={action.TraceId} craft-refund item={entry.Name} chest={entry.Container.GetHashCode()} units={returned}");
                if (returned > 0) SupplyContainers.Invalidate();
            }
            if (entry.Units > 0 && action.Inventory != null)
            {
                var recovered = Insert(action.Inventory, entry.Template, entry.Units);
                entry.Units -= recovered;
                if (SessionLog.Enabled)
                    SessionLog.Write($"action={action.TraceId} backpack-recovery item={entry.Name} units={recovered}");
            }
            if (entry.Units <= 0) return;

            var units = entry.Units;
            entry.Units = 0;
            Drop(entry.Template, units);
        }

        // Moves up to take units of item from source to target, measured on both sides. The
        // removal comes first; a copy of the stack (template, taken before anything changed) goes
        // in; whatever the insertion did not take goes back into source. inserted is the units
        // that arrived in target, and it is right even when an inventory callback throws part
        // way through: the counts are measured again, the units that left source and did not
        // reach target are put back, and the exception goes on.
        internal static void Move(ItemDrop.ItemData item, ItemDrop.ItemData template, Inventory source,
            Inventory target, int take, ref int inserted)
        {
            if (take <= 0) return;

            using var mutation = Mutation.Begin();
            var sourceBefore = CountExact(source, template);
            var targetBefore = CountExact(target, template);
            try
            {
                source.RemoveItem(item, take);
                var removed = Mathf.Max(0, sourceBefore - CountExact(source, template));
                if (removed <= 0) return;

                var copy = template.Clone();
                copy.m_stack = removed;
                target.AddItem(copy);
                inserted = Mathf.Clamp(CountExact(target, template) - targetBefore, 0, removed);

                var remainder = removed - inserted;
                if (remainder <= 0) return;
                PutBack(source, target, template, remainder);
                // PutBack may have had to use target; what is there now counts as arrived.
                inserted = Mathf.Clamp(CountExact(target, template) - targetBefore, 0, removed);
            }
            catch
            {
                var removed = Mathf.Max(0, sourceBefore - CountExact(source, template));
                inserted = Mathf.Clamp(CountExact(target, template) - targetBefore, 0, removed);
                var outstanding = removed - inserted;
                if (outstanding > 0)
                {
                    try
                    {
                        PutBack(source, target, template, outstanding);
                    }
                    catch (Exception e)
                    {
                        Plugin.Log.LogError($"Homestead could not put items back after a failed move ({e.GetType().Name})");
                    }
                    // The recovery may have had to use target; what is there now counts as arrived,
                    // so the ledger and any refund follow the final state.
                    inserted = Mathf.Clamp(CountExact(target, template) - targetBefore, 0, removed);
                }
                throw;
            }
        }

        // Removes up to take units of item from source, measured: removed is what left source
        // (template, taken before anything changed, names the kind), and it is right even when an
        // inventory callback throws part way through; the exception goes on.
        internal static void Withdraw(ItemDrop.ItemData item, ItemDrop.ItemData template, Inventory source, int take,
            ref int removed)
        {
            if (take <= 0) return;

            using var mutation = Mutation.Begin();
            var before = CountExact(source, template);
            try
            {
                source.RemoveItem(item, take);
            }
            finally
            {
                removed = Mathf.Max(0, before - CountExact(source, template));
            }
        }

        // Units that left source and did not arrive in target go back to source, where the
        // removal just freed room; failing that, into target; only when both refuse are they
        // dropped at the player, never deleted, and the drop is logged as an error with its
        // position. Each step is measured, and a throwing callback only moves on to the next.
        private static void PutBack(Inventory source, Inventory target, ItemDrop.ItemData template, int units)
        {
            units -= Insert(source, template, units);
            if (units <= 0) return;
            units -= Insert(target, template, units);
            if (units <= 0) return;
            Drop(template, units);
        }

        // Report fallback recovery without putting player coordinates in the log.
        private static void Drop(ItemDrop.ItemData template, int units)
        {
            var player = Player.m_localPlayer;
            if (SessionLog.Enabled)
                SessionLog.Write($"drop-fallback item={template.m_shared.m_name} units={units}");
            var position = player ? player.transform.position : Vector3.zero;
            if (!player || !template.m_dropPrefab)
            {
                Plugin.Log.LogError($"Homestead could not recover {units} x {template.m_shared.m_name}");
                return;
            }
            Plugin.Log.LogError($"Homestead could not return {units} x {template.m_shared.m_name} to inventory. Dropping at player.");
            var rest = template.Clone();
            rest.m_stack = units;
            ItemDrop.DropItem(rest, rest.m_stack, position + Vector3.up, Quaternion.identity);
        }

        private static int Insert(Inventory inventory, ItemDrop.ItemData template, int units)
        {
            var before = CountExact(inventory, template);
            try
            {
                var copy = template.Clone();
                copy.m_stack = units;
                inventory.AddItem(copy);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Homestead: an inventory callback failed while putting items back ({e.GetType().Name})");
            }
            return Mathf.Clamp(CountExact(inventory, template) - before, 0, units);
        }

        // The free room for item in inventory, as Inventory.AddItem fills it: the space left in
        // stacks of the same name, quality and world level, plus one empty slot's worth. AddItem
        // puts everything that does not fit an existing stack into a single empty slot.
        internal static int Capacity(Inventory inventory, ItemDrop.ItemData item)
        {
            var max = Mathf.Max(1, item.m_shared.m_maxStackSize);
            var room = 0;
            if (max > 1)
                foreach (var other in inventory.GetAllItems())
                    if (SameKind(other, item) && other.m_stack < max)
                        room += max - other.m_stack;
            if (inventory.GetEmptySlots() > 0) room += max;
            return room;
        }

        internal static int CountExact(Inventory inventory, ItemDrop.ItemData sample)
        {
            var total = 0;
            foreach (var item in inventory.GetAllItems())
                if (SameKind(item, sample))
                    total += item.m_stack;
            return total;
        }

        internal static bool SameKind(ItemDrop.ItemData item, ItemDrop.ItemData sample)
        {
            return item?.m_shared != null && item.m_shared.m_name == sample.m_shared.m_name &&
                   item.m_cheated == sample.m_cheated && item.m_quality == sample.m_quality && item.m_worldLevel == sample.m_worldLevel;
        }
    }
}
