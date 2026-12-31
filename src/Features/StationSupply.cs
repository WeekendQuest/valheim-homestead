using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Homestead
{
    internal static class StationSupply
    {
        internal static void PullOne(Player player, Component station, IEnumerable<ItemDrop> inputs,
            ref SupplyAction action, bool kiln = false)
        {
            if (!Plugin.Active || SupplyTransfer.Current != null || InventoryMoves.InProgress) return;
            // Vanilla may debit before the station owner receives the request.
            var view = station.GetComponent<ZNetView>();
            if (!view || !view.IsValid() || !view.IsOwner())
            {
                if (SessionLog.Enabled)
                    SessionLog.Write($"station={station.gameObject.name} skipped=not-local-owner");
                return;
            }
            var names = Names(inputs);
            bool selectable = !kiln && names.Length > 1;
            var selected = selectable ? StationSelection.For(station) : null;
            int remaining = 0;
            // A stale preview could hide a second valid ingredient.
            bool refresh = selectable;
            var counts = SessionLog.Detailed ? new List<string>() : null;
            var item = StationInputs.Choose(names,
                name =>
                {
                    var carried = SupplyTransfer.CountRaw(player.GetInventory(), name, -1);
                    if (carried > 0) counts?.Add($"{name}:{carried}");
                    return carried > 0;
                },
                name =>
                {
                    if (refresh) SupplyContainers.Invalidate();
                    refresh = false;
                    var stock = SupplyContainers.Count(player, name, -1, true, "station-lookup");
                    if (stock > 0) remaining = stock;
                    counts?.Add($"{name}:{stock}");
                    return stock > 0;
                }, kiln, out var reason, selected);
            var description = SessionLog.Enabled ? $"station={station.gameObject.name} source={reason}" : null;
            if (counts != null)
                description += $" requested={string.Join(",", names)} checked={string.Join(",", counts)} kiln={kiln}";
            if (item == null)
            {
                SessionLog.Write(description);
                if (reason == "ambiguous")
                    player.Message(MessageHud.MessageType.TopLeft, StationSelection.Prompt());
                if (reason == "depleted") StationSelection.Empty(player);
                return;
            }
            action = SupplyTransfer.Begin(player, description == null ? null : $"{description} item={item}", "station-payment");
            if (action != null && SupplyTransfer.Pull(action, item, -1, 1) == 1 && selectable)
                StationSelection.Remember(station, item, remaining, action);
        }

        internal static string[] Names(IEnumerable<ItemDrop> inputs) =>
            inputs.Where(i => i).Select(i => i.m_itemData.m_shared.m_name).Distinct().ToArray();
    }
}
