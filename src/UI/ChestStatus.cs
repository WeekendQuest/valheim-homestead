using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Homestead
{
    // Snapshot of the supply scan. Rendering never opens an inventory or requests ownership.
    internal static class ChestStatus
    {
        private const string Ready = "available";
        private static readonly Dictionary<Container, (float Distance, string State)> Entries = new();
        private static float nearest;

        internal static int Available { get; private set; }
        internal static int InRange { get; private set; }
        internal static string Summary { get; private set; }

        // Exactly at the configured limit the chest is still usable.
        internal static string Assess(Player player, Container chest, float distance) =>
            distance > Plugin.Range ? "out of range" : ContainerAccess.Refusal(player, chest);

        internal static void StartScan(HashSet<Container> nearby = null)
        {
            if (nearby != null)
                foreach (var stale in Entries.Keys.Where(c => !nearby.Contains(c)).ToArray()) Entries.Remove(stale);
            nearest = float.PositiveInfinity;
            Available = InRange = 0;
        }

        internal static void Record(Container chest, float distance, string reason)
        {
            var state = reason ?? Ready;
            if (distance <= Plugin.Range) InRange++;
            if (reason == null) Available++;
            if (distance < nearest) nearest = distance;
            if (SessionLog.Detailed && (!Entries.TryGetValue(chest, out var previous) || previous.State != state))
            {
                SessionLog.Write(FormattableString.Invariant(
                    $"chest={chest.GetHashCode()} from={previous.State ?? "discovered"} to={state} distance={distance:F3}m range={Plugin.Range}m"), buffered: true);
            }
            Entries[chest] = (distance, state);
        }

        // The immediately preceding supply scan measured the chest used for this transfer.
        internal static string TransferDistance(Container chest) =>
            Entries.TryGetValue(chest, out var entry)
                ? entry.Distance.ToString("F3", CultureInfo.InvariantCulture) + "m"
                : "unknown";

        internal static int CompareDistance(Container left, Container right) =>
            Entries[left].Distance.CompareTo(Entries[right].Distance);

        // Avoid rounding a chest just outside the boundary down to the inclusive limit.
        private static string Distance(float metres) =>
            metres > Plugin.Range && metres < Plugin.Range + 0.05f
                ? $">{Plugin.Range} m" : metres.ToString("0.0", CultureInfo.InvariantCulture) + " m";

        internal static void FinishScan()
        {
            Summary = Entries.Count == 0 ? $"No chests nearby ({Plugin.Range} m)" :
                $"Chests   {Entries.Count} nearby    {InRange} in range    {Available} available\n" +
                $"Nearest chest   {Distance(nearest)} / {Plugin.Range} m";
        }

        internal static string Hover(float distance, string reason)
        {
            var color = reason == null ? "#A8E89D" : "#FFC476";
            return $"\n<color={color}>Supply - {reason ?? Ready}</color>   {Distance(distance)} / {Plugin.Range} m\n[Ctrl+F8] Toggle exclusion";
        }

        internal static void Clear()
        {
            Entries.Clear();
            StartScan();
            Summary = null;
        }
    }
}
