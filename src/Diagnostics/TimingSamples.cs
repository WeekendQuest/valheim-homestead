using System;
using System.Collections.Generic;

namespace Homestead
{
    // Store durations only. Sorting is deferred until shutdown.
    internal sealed class TimingSamples
    {
        private readonly List<double> samples = new();
        private double total;
        internal int Count => samples.Count;
        internal double Max { get; private set; }
        internal double Average => total / Math.Max(1, Count);

        internal void Add(double ms)
        {
            samples.Add(ms);
            total += ms;
            Max = Math.Max(Max, ms);
        }

        internal (double Median, double P95) Summary()
        {
            if (Count == 0) return (0, 0);
            samples.Sort();
            return ((samples[(Count - 1) / 2] + samples[Count / 2]) / 2,
                samples[(int)Math.Ceiling(Count * 0.95) - 1]);
        }
    }
}
