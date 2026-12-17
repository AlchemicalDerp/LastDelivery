using System.Collections.Generic;
using System.Globalization;

namespace LastDelivery.Diagnostics
{
    /// <summary>
    /// Command-line options for an automated performance run of a built player:
    /// <c>LastDelivery.exe -ld-perf -ld-quality Low -ld-seconds 30 -ld-out results.json</c>.
    /// </summary>
    public sealed class PerfRunArgs
    {
        public bool Enabled;
        public string Quality;
        public float WarmupSeconds = 5f;
        public float Seconds = 30f;
        public string OutputPath;
        public string ScreenshotPath;
        /// <summary>Extra screenshots spread evenly through the measured run (needs a screenshot path).</summary>
        public int MidRunShots;

        public static PerfRunArgs Parse(IReadOnlyList<string> args)
        {
            var result = new PerfRunArgs();
            for (int i = 0; i < args.Count; i++)
            {
                string value = i + 1 < args.Count ? args[i + 1] : null;
                switch (args[i])
                {
                    case "-ld-perf":
                        result.Enabled = true;
                        break;
                    case "-ld-quality" when value != null:
                        result.Quality = value;
                        i++;
                        break;
                    case "-ld-warmup" when TryParse(value, out float warmup):
                        result.WarmupSeconds = warmup;
                        i++;
                        break;
                    case "-ld-seconds" when TryParse(value, out float seconds):
                        result.Seconds = seconds;
                        i++;
                        break;
                    case "-ld-out" when value != null:
                        result.OutputPath = value;
                        i++;
                        break;
                    case "-ld-screenshot" when value != null:
                        result.ScreenshotPath = value;
                        i++;
                        break;
                    case "-ld-shots" when int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int shots) && shots >= 0:
                        result.MidRunShots = shots;
                        i++;
                        break;
                }
            }
            return result;
        }

        static bool TryParse(string value, out float number) =>
            float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && number >= 0f;
    }
}
