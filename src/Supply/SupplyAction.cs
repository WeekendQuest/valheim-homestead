using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Homestead
{
    // A build borrows materials into the backpack. A craft holds them separately until payment.
    internal sealed class SupplyAction
    {
        internal SupplyAction(Player player)
        {
            Player = player;
            Inventory = player.GetInventory();
        }

        internal string Trigger { get; set; } = "build-payment";
        internal int TraceId { get; set; }
        private string output;
        private int outputQuality, before;

        internal void ObserveOutput(string name, int quality)
        {
            if (!SessionLog.Enabled) return;
            output = name;
            outputQuality = quality;
            before = SupplyTransfer.CountRaw(Inventory, name, quality);
        }

        internal void ReportOutput()
        {
            if (output == null || !SessionLog.Enabled) return;
            var after = SupplyTransfer.CountRaw(Inventory, output, outputQuality);
            SessionLog.Write($"action={TraceId} output={output} quality={outputQuality} before={before} after={after} delta={after - before}");
        }

        internal Player Player { get; }
        internal Inventory Inventory { get; }

        /// <summary>One entry per stack moved: where it came from and how many units arrived.</summary>
        internal List<SupplyLedgerEntry> Ledger { get; } = new List<SupplyLedgerEntry>();

        /// <summary>
        ///     What a craft took from the containers and holds outside the player inventory, one
        ///     entry per stack taken, with the units not charged yet. While the action is open they
        ///     count as the player inventory's own, vanilla's consumption is charged to them for what
        ///     the inventory did not supply, and the units not charged go back when the action ends.
        ///     Only a craft holds units, and its action never outlives the one
        ///     <c>InventoryGui.DoCrafting</c> call that opened it: the prefix, the vanilla body and the
        ///     finalizer run one after another on the main thread, so an action dropped without
        ///     moving anything (<see cref="SupplyTransfer.Abandon" />) never holds units.
        /// </summary>
        internal List<SupplyLedgerEntry> Held { get; } = new List<SupplyLedgerEntry>();

        /// <summary>Units removed from the player inventory while the action was open, per name.</summary>
        internal Dictionary<string, int> Debited { get; } = new Dictionary<string, int>();

        /// <summary>True when a take stopped short because the player inventory had no room.</summary>
        internal bool InventoryFull { get; set; }

        internal int Pulled(string name)
        {
            return Ledger.Where(x => x.Name == name).Sum(x => x.Units);
        }

        internal int DebitedUnits(string name)
        {
            return Debited.TryGetValue(name, out var units) ? units : 0;
        }

        /// <summary>Taken and not removed by the action again: what goes back on a normal end.</summary>
        internal int Unconsumed(string name)
        {
            var pulled = Pulled(name);
            return pulled - Mathf.Min(pulled, DebitedUnits(name));
        }
    }

    internal sealed class SupplyLedgerEntry
    {
        internal SupplyLedgerEntry(Container container, ItemDrop.ItemData template, int units,
            ItemDrop.ItemData arrival = null)
        {
            Container = container;
            Template = template;
            Arrival = arrival;
            Units = units;
        }

        internal Container Container { get; }

        /// <summary>A copy of the stack the units came from, metadata included.</summary>
        internal ItemDrop.ItemData Template { get; }

        internal ItemDrop.ItemData Arrival { get; }
        internal string Name => Template.m_shared.m_name;
        internal int Units { get; set; }
    }
}
