namespace Unsquare.Core.Automation
{
    /// <summary>Frame time percentiles of a perf run in milliseconds, and how many frames were slow.</summary>
    public readonly struct FrameTimeSummary
    {
        public FrameTimeSummary(int frames, float mean, float median, float p95, float p99, float max, int over33,
            int over50, int over100, float seconds)
        {
            Frames = frames;
            Mean = mean;
            Median = median;
            P95 = p95;
            P99 = p99;
            Max = max;
            Over33 = over33;
            Over50 = over50;
            Over100 = over100;
            Seconds = seconds;
        }

        public int Frames { get; }
        public float Mean { get; }
        public float Median { get; }
        public float P95 { get; }
        public float P99 { get; }
        public float Max { get; }

        /// <summary>Frames slower than 30 fps.</summary>
        public int Over33 { get; }

        public int Over50 { get; }
        public int Over100 { get; }
        public float Seconds { get; }
    }
}
