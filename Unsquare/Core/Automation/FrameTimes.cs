using System;

namespace Unsquare.Core.Automation
{
    /// <summary>
    /// Frame times collected one per frame for perf runs, summarised as percentiles; polling the bridge every few
    /// frames would miss the spikes that matter.
    /// </summary>
    public sealed class FrameTimes
    {
        private readonly float[] _milliseconds;

        public FrameTimes(int capacity)
        {
            if (capacity < 1)
                throw new ArgumentException("Collect at least one frame.", nameof(capacity));
            _milliseconds = new float[capacity];
        }

        public int Count { get; private set; }
        public bool IsFull => Count == _milliseconds.Length;

        /// <summary>Adds one frame; frames beyond the capacity are ignored.</summary>
        public void Add(float milliseconds)
        {
            if (!IsFull)
                _milliseconds[Count++] = milliseconds;
        }

        public FrameTimeSummary Summarize()
        {
            if (Count == 0)
                return default;
            var sorted = new float[Count];
            Array.Copy(_milliseconds, sorted, Count);
            Array.Sort(sorted);
            double total = 0;
            int over33 = 0, over50 = 0, over100 = 0;
            foreach (var ms in sorted)
            {
                total += ms;
                over33 += ms > 33.4f ? 1 : 0;
                over50 += ms > 50f ? 1 : 0;
                over100 += ms > 100f ? 1 : 0;
            }
            return new FrameTimeSummary(Count, (float)(total / Count), Percentile(sorted, 0.5f),
                Percentile(sorted, 0.95f), Percentile(sorted, 0.99f), sorted[Count - 1], over33, over50, over100,
                (float)(total / 1000.0));
        }

        // Nearest rank: the smallest sample with at least p of all samples at or below it.
        private static float Percentile(float[] sorted, float p)
        {
            var rank = (int)Math.Ceiling(p * sorted.Length) - 1;
            return sorted[Math.Max(0, Math.Min(sorted.Length - 1, rank))];
        }
    }
}
