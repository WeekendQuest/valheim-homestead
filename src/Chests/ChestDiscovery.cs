using System.Collections.Generic;
using UnityEngine;

namespace Homestead
{
    internal static class ChestDiscovery
    {
        private static readonly HashSet<Container> Candidates = new();
        private static readonly int PieceMask = LayerMask.GetMask("piece", "piece_nonsolid");
        private static readonly List<Vagon> Carts =
            HarmonyLib.AccessTools.Field(typeof(Vagon), "m_instances")?.GetValue(null) as List<Vagon> ?? new();
        private static Vector3 origin;
        private static float scannedAt = float.NegativeInfinity;

        internal static string Toggle(Container chest)
        {
            if (!StorageSource.TryResolve(chest, out var view)) return "Point at a player-built chest or cargo hold";
            bool excluded = StorageSource.ToggleExclusion(view);
            Reset();
            if (SessionLog.Enabled)
                SessionLog.Write($"chest={chest.GetHashCode()} excluded={excluded}");
            return excluded ? "Storage excluded" : "Storage exclusion removed";
        }

        internal static void Reset(bool clearExclusions = false)
        {
            StationSelection.Reset();
            if (clearExclusions) StorageSource.ClearExclusions();
            scannedAt = float.NegativeInfinity;
            Candidates.Clear();
            ChestStatus.Clear();
            SupplyContainers.Clear();
        }

        // Padding covers movement between searches. Eligibility always uses the exact player distance.
        internal static HashSet<Container> Nearby(Player player, string trigger)
        {
            var position = player.transform.position;
            var age = Time.time - scannedAt;
            var moved = (position - origin).sqrMagnitude;
            if (DiscoveryPolicy.SearchDue(age, moved))
            {
                var start = SessionLog.Enabled ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                Candidates.Clear();
                var hits = Physics.OverlapSphere(position, Plugin.Range + DiscoveryPolicy.Padding, PieceMask, QueryTriggerInteraction.Collide);
                foreach (var hit in hits)
                {
                    var chest = hit.GetComponentInParent<Container>();
                    if (StorageSource.TryResolve(chest, out _)) Candidates.Add(chest);
                }
                StorageSource.AddCargo(Candidates, position, Plugin.Range + DiscoveryPolicy.Padding,
                    Carts, Ship.Instances);
                origin = position;
                scannedAt = Time.time;
                if (SessionLog.Enabled)
                {
                    var cause = float.IsInfinity(age) ? "cold" : age >= 3f ? "expiry" : "movement";
                    SessionLog.Discovery(start, hits.Length, Candidates.Count, trigger, cause);
                }
            }
            Candidates.RemoveWhere(c => !c);
            return Candidates;
        }
    }
}
