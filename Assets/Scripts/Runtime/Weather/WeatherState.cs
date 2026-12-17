namespace LastDelivery.Weather
{
    /// <summary>
    /// Scene-wide weather that gameplay reads: how wet the roads are. The rain controller writes it
    /// each frame; it falls back to dry when a scene has no rain. Reset on every scene load.
    /// </summary>
    public static class WeatherState
    {
        /// <summary>0 dry to 1 soaked.</summary>
        public static float Wetness { get; set; }

        public static void Reset() => Wetness = 0f;
    }
}
