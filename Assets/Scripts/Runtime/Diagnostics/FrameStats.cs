using System;

namespace LastDelivery.Diagnostics
{
    /// <summary>
    /// A rolling window of frame times in milliseconds, with mean and percentiles.
    /// Plain class so the maths is tested in edit mode.
    /// </summary>
    public sealed class FrameStats
    {
        readonly float[] samples;
        float[] sortScratch;
        int next;

        public FrameStats(int capacity)
        {
            if (capacity <= 0)
                throw new ArgumentOutOfRangeException(nameof(capacity));
            samples = new float[capacity];
        }

        public int Capacity => samples.Length;
        public int Count { get; private set; }

        public void Add(float milliseconds)
        {
            samples[next] = milliseconds;
            next = (next + 1) % samples.Length;
            if (Count < samples.Length)
                Count++;
        }

        public void Clear()
        {
            Count = 0;
            next = 0;
        }

        public float Mean
        {
            get
            {
                if (Count == 0)
                    return 0f;
                double sum = 0;
                for (int i = 0; i < Count; i++)
                    sum += samples[i];
                return (float)(sum / Count);
            }
        }

        public float Max
        {
            get
            {
                float max = 0f;
                for (int i = 0; i < Count; i++)
                    if (samples[i] > max)
                        max = samples[i];
                return max;
            }
        }

        /// <summary>Nearest-rank percentile, <paramref name="percent"/> from 0 to 100.</summary>
        public float Percentile(float percent)
        {
            if (Count == 0)
                return 0f;
            if (sortScratch == null || sortScratch.Length != samples.Length)
                sortScratch = new float[samples.Length];
            Array.Copy(samples, sortScratch, Count);
            Array.Sort(sortScratch, 0, Count);
            float clamped = Math.Max(0f, Math.Min(100f, percent));
            int rank = (int)Math.Ceiling(clamped / 100f * Count);
            return sortScratch[Math.Max(0, Math.Min(Count - 1, rank - 1))];
        }
    }
}
