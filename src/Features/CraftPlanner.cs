using System.Collections.Generic;
using UnityEngine;

namespace Homestead
{
    internal static class CraftPlanner
    {
        internal readonly struct Take
        {
            public Take(string name, int quality, int amount)
            {
                Name = name;
                Quality = quality;
                Amount = amount;
            }

            public string Name { get; }
            public int Quality { get; }
            public int Amount { get; }
        }

        /// <summary>
        ///     What a craft must take, requirement by requirement, as vanilla's requirement check
        ///     counts it: the requirements the current station uses (upgrade materials only at an
        ///     upgrading station), the amount for the quality being crafted times the craft
        ///     multiplier, and one quality holding the whole amount. For each requirement short in
        ///     the inventory, the quality the inventory holds most of that the containers can make
        ///     up. Null when a requirement cannot be made up at all, so nothing is taken.
        /// </summary>
        internal static List<Take> PlanCraft(Player player, Recipe recipe, int quality, int multiplier)
        {
            var inventory = player.GetInventory();
            var station = player.GetCurrentCraftingStation();
            var plan = new List<Take>();
            foreach (var requirement in recipe.m_resources)
            {
                if ((station != null && station.m_upgrader != requirement.m_upgraderResource) ||
                    (station == null && requirement.m_upgraderResource) || !requirement.m_resItem) continue;

                var need = requirement.GetAmount(quality) * multiplier;
                if (need <= 0) continue;
                var shared = requirement.m_resItem.m_itemData.m_shared;
                var best = 0;
                for (var q = 1; q <= shared.m_maxQuality; q++)
                    best = Mathf.Max(best, SupplyTransfer.CountRaw(inventory, shared.m_name, q));
                if (best >= need) continue;

                var chosen = -1;
                var chosenHave = -1;
                for (var q = 1; q <= shared.m_maxQuality; q++)
                {
                    var have = SupplyTransfer.CountRaw(inventory, shared.m_name, q);
                    var stock = SupplyContainers.Count(player, shared.m_name, q, true);
                    if (have + stock < need || have <= chosenHave) continue;
                    chosen = q;
                    chosenHave = have;
                }

                if (chosen < 0) return null;
                plan.Add(new Take(shared.m_name, chosen, need - chosenHave));
            }
            return plan;
        }
    }
}
