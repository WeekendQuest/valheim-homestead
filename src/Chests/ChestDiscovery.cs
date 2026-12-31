using System.Collections.Generic;
using UnityEngine;

namespace Homestead
{
    internal static class ChestDiscovery
    {
        private static readonly HashSet<ZDOID> Exclusions = new();
        private static readonly HashSet<Container> Candidates = new();
        private static readonly int PieceMask = LayerMask.GetMask("piece", "piece_nonsolid");
        private static Vector3 origin;
        private static float scannedAt = float.NegativeInfinity;

        internal static bool Supported(Container chest)
        {
            if (!chest) return false;
            var piece = chest.GetComponent<Piece>();
            return piece && piece.IsPlacedByPlayer() && (ChestName(chest.m_name) || ChestName(piece.m_name));
        }

        private static bool ChestName(string name) => name is "$piece_chestwood" or "$piece_chest"
            or "$piece_chestblackmetal" or "$piece_chestprivate" or "$piece_charredchest"
            or "$piece_chestbarrel" or "$piece_chestgrausten" or "$piece_chestwarderobe";

        internal static bool Excluded(ZNetView view) => Exclusions.Contains(view.GetZDO().m_uid);

        internal static string Toggle(Container chest)
        {
            var view = chest ? chest.GetComponent<ZNetView>() : null;
            if (!Supported(chest) || !view || !view.IsValid()) return "Point at a player-built chest";
            var id = view.GetZDO().m_uid;
            bool restored = Exclusions.Remove(id);
            if (!restored) Exclusions.Add(id);
            Reset();
            if (SessionLog.Enabled)
                SessionLog.Write($"chest={chest.GetHashCode()} excluded={!restored} exclusions={Exclusions.Count}");
            return restored ? "Chest exclusion removed" : "Chest excluded";
        }

        internal static void Reset(bool clearExclusions = false)
        {
            StationSelection.Reset();
            if (clearExclusions) Exclusions.Clear();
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
                    if (Supported(chest)) Candidates.Add(chest);
                }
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
