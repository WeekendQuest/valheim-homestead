using System.Collections.Generic;
using UnityEngine;

namespace Homestead
{
    // The half-second cache is for display and planning only. Every transfer checks access again.
    internal static class SupplyContainers
    {
        internal static bool IsSupply(ItemDrop.ItemData item) =>
            item?.m_shared != null && item.m_stack > 0 && !item.m_cheated;

        // Both staging and reservation revalidate the live chest at the point of withdrawal.
        internal static Inventory PrepareSource(Player player, Container chest, string name, int quality)
        {
            if (!chest || ContainerAccess.CountStock(chest, name, quality) <= 0) return null;
            return ContainerAccess.TryPrepareContainerMutation(player, chest) ? chest.GetInventory() : null;
        }

        private const float RefreshSeconds = 0.5f;

        // name -> one entry per (quality, world level) held by the eligible containers.
        private static readonly Dictionary<string, List<StockEntry>> Stock =
            new Dictionary<string, List<StockEntry>>();

        private static float _stockTime = float.NegativeInfinity;
        private static int _stockHash;

        /// <summary>Raised whenever a refresh finds the stock different from the last one.</summary>
        internal static int Version { get; private set; }
        private static Player _stockPlayer;

        /// <summary>The containers taken from, nearest first. Always read fresh.</summary>
        public static List<Container> Eligible(Player player, string trigger)
        {
            if (!player) return new List<Container>();

            var origin = player.transform.position;
            var started = SessionLog.Enabled ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            var eligible = new List<Container>();
            var nearby = ChestDiscovery.Nearby(player, trigger);
            int checks = 0, hits = 0;
            double worstMs = 0;
            int worstChest = 0;
            ChestStatus.StartScan(nearby);
            foreach (var chest in nearby)
            {
                var distance = Vector3.Distance(origin, chest.transform.position);
                var reason = ChestStatus.Assess(player, chest, distance);
                if (reason == null)
                {
                    var before = SessionLog.Enabled ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                    if (ContainerAccess.HoldsUnloadableItems(chest, out bool reused)) reason = "unreadable inventory";
                    if (before != 0)
                    {
                        checks++;
                        if (reused) hits++;
                        var ms = SessionLog.Elapsed(before);
                        if (ms > worstMs) { worstMs = ms; worstChest = chest.GetHashCode(); }
                    }
                }
                ChestStatus.Record(chest, distance, reason);
                if (reason == null) eligible.Add(chest);
            }
            eligible.Sort(ChestStatus.CompareDistance);
            ChestStatus.FinishScan();
            if (SessionLog.Enabled) SessionLog.Scan(started, trigger, nearby.Count, eligible.Count, checks, hits, worstChest, worstMs);
            return eligible;
        }

        /// <summary>
        ///     The stock of <paramref name="name" /> in the eligible containers, with the filters of
        ///     <see cref="Inventory.CountItems" />: a quality below 0 counts every quality, and
        ///     <paramref name="matchWorldLevel" /> skips items below the world level. Read from a
        ///     cache refreshed at most every half second and dropped after every transfer.
        /// </summary>
        public static int Count(Player player, string name, int quality, bool matchWorldLevel, string trigger = "craft-plan")
        {
            if (!player || string.IsNullOrEmpty(name)) return 0;
            Refresh(player, trigger);
            if (!Stock.TryGetValue(name, out var entries)) return 0;

            var total = 0;
            foreach (var entry in entries)
            {
                if (quality >= 0 && entry.Quality != quality) continue;
                if (matchWorldLevel && entry.WorldLevel < Game.m_worldLevel) continue;
                total += entry.Count;
            }
            return total;
        }

        public static void Invalidate()
        {
            _stockTime = float.NegativeInfinity;
        }

        public static void Clear()
        {
            Stock.Clear();
            _stockPlayer = null;
            Invalidate();
        }

        /// <summary>
        ///     Reads the stock of the eligible containers again, unless it was read for
        ///     <paramref name="player" /> less than half a second ago and no transfer dropped it
        ///     since; <see cref="Version" /> is raised when the stock differs.
        /// </summary>
        public static void Refresh(Player player, string trigger = "craft-panel")
        {
            var now = Time.time;
            if (ReferenceEquals(_stockPlayer, player) && now - _stockTime < RefreshSeconds &&
                now >= _stockTime) return;

            Stock.Clear();
            _stockPlayer = player;
            _stockTime = now;
            var hash = 0;
            foreach (var container in Eligible(player, trigger))
            {
                var inventory = container.GetInventory();
                if (inventory == null) continue;
                foreach (var item in inventory.GetAllItems())
                {
                    if (!IsSupply(item)) continue;
                    if (!Stock.TryGetValue(item.m_shared.m_name, out var entries))
                    {
                        entries = new List<StockEntry>();
                        Stock.Add(item.m_shared.m_name, entries);
                    }

                    unchecked
                    {
                        // Count units only. Splitting a stack must never offset a unit spent.
                        hash += (item.m_shared.m_name.GetHashCode() * 397 ^ (item.m_quality * 31 + item.m_worldLevel)) *
                                item.m_stack;
                    }

                    int index = entries.Count - 1;
                    while (index >= 0 && (entries[index].Quality != item.m_quality ||
                           entries[index].WorldLevel != item.m_worldLevel)) index--;
                    if (index < 0)
                        entries.Add(new StockEntry(item.m_quality, item.m_worldLevel, item.m_stack));
                    else
                        entries[index] = new StockEntry(item.m_quality, item.m_worldLevel,
                            entries[index].Count + item.m_stack);
                }
            }

            if (hash != _stockHash)
            {
                _stockHash = hash;
                Version++;
            }
        }

        private readonly struct StockEntry
        {
            public StockEntry(int quality, int worldLevel, int count)
            {
                Quality = quality;
                WorldLevel = worldLevel;
                Count = count;
            }

            public int Quality { get; }
            public int WorldLevel { get; }
            public int Count { get; }
        }
    }
}
