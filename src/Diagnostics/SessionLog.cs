using System;
using System.IO;

namespace Homestead
{
    // Local diagnostics must never interrupt a transfer, even when the disk is full.
    internal static class SessionLog
    {
        private static StreamWriter writer;
        private static long lastFlush;
        private static int sequence;
        private static int craftRequests, placements, failedPlacements, checks, hits;
        private static TimingSamples scans, discoveries;

        internal static double Elapsed(long start) =>
            (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000d / System.Diagnostics.Stopwatch.Frequency;

        internal static void Discovery(long start, int colliders, int candidates, string trigger, string cause)
        {
            if (!Enabled) return;
            var ms = Elapsed(start);
            discoveries.Add(ms);
            if (verbose) Write($"discovery trigger={trigger} cause={cause} colliders={colliders} candidates={candidates} elapsedMs={ms:F3}");
        }

        internal static bool Enabled => writer != null;
        private static bool verbose;
        internal static bool Detailed => Enabled && verbose;

        internal static void CraftRequest(string recipe, int available)
        {
            if (!Enabled) return;
            craftRequests++;
            Write($"craft-request recipe={recipe} available={available}");
        }

        internal static void Placement(int id, bool placed)
        {
            if (!Enabled) return;
            if (placed) placements++;
            else failedPlacements++;
            Write($"action={id} placed={placed}");
        }

        internal static void Scan(long start, string trigger, int candidates, int eligible,
            int validations, int reused, int worstChest, double worstMs)
        {
            if (!Enabled) return;
            var ms = Elapsed(start);
            scans.Add(ms);
            checks += validations;
            hits += reused;
            if (ms >= 5)
                Write($"slow-scan trigger={trigger} elapsedMs={ms:F3} candidates={candidates} available={eligible} " +
                      $"checks={validations} reused={reused} slowestChest={worstChest} validationMs={worstMs:F3}");
        }

        internal static void Open(string directory, Action<string> warn, bool detailed = false)
        {
            Close();
            verbose = detailed;
            lastFlush = System.Diagnostics.Stopwatch.GetTimestamp();
            sequence = craftRequests = placements = failedPlacements = checks = hits = 0;
            scans = new TimingSamples();
            discoveries = new TimingSamples();
            try
            {
                Directory.CreateDirectory(directory);
                var path = Path.Combine(directory, $"Homestead-{DateTime.UtcNow:yyyyMMdd-HHmmss-fffffff}Z.log");
                writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read));
            }
            catch (Exception ex)
            {
                Close();
                warn("Homestead diagnostics unavailable: " + ex.GetType().Name);
            }
        }

        internal static int Begin(string description)
        {
            if (!Enabled) return 0;
            int id = ++sequence;
            Write($"action={id} begin {description}");
            return id;
        }

        internal static void Write(string message, bool flush = false)
        {
            if (writer == null) return;
            try
            {
                // Keep game-provided names and messages within one log record.
                writer.WriteLine($"{DateTime.UtcNow:O} {message.Replace('\r', ' ').Replace('\n', ' ')}");
                // Batch bursts of records. Close drains the final buffer on normal shutdown.
                var now = System.Diagnostics.Stopwatch.GetTimestamp();
                if (!flush && now - lastFlush < System.Diagnostics.Stopwatch.Frequency) return;
                writer.Flush();
                lastFlush = now;
            }
            catch (Exception) { Close(); }
        }

        internal static void Close()
        {
            var output = writer;
            writer = null;
            if (output == null) return;
            try
            {
                var scan = scans.Summary();
                var discovery = discoveries.Summary();
                using (output)
                    output.WriteLine($"{DateTime.UtcNow:O} summary actions={sequence} craftRequests={craftRequests} " +
                        $"chestPlacements={placements} rejectedPlacements={failedPlacements} scans={scans.Count} " +
                        $"avgScanMs={scans.Average:F3} medianScanMs={scan.Median:F3} p95ScanMs={scan.P95:F3} maxScanMs={scans.Max:F3} " +
                        $"discoveries={discoveries.Count} medianDiscoveryMs={discovery.Median:F3} p95DiscoveryMs={discovery.P95:F3} " +
                        $"maxDiscoveryMs={discoveries.Max:F3} previewChecks={checks} reused={hits}");
            }
            catch (Exception) { }
            finally { scans = discoveries = null; }
        }
    }
}
