namespace LastDelivery.UI
{
    /// <summary>Short combat shouts as subtitles, rate-limited so a fight doesn't become a wall of text.</summary>
    public static class Barks
    {
        static float nextAllowed;

        public static bool TrySay(string speaker, string[] lines, float now, float cooldown = 1.6f)
        {
            if (lines == null || lines.Length == 0 || now < nextAllowed)
                return false;
            nextAllowed = now + cooldown;
            Subtitles.Show(speaker, lines[UnityEngine.Random.Range(0, lines.Length)], 1.8f);
            return true;
        }

        public static void Reset() => nextAllowed = 0f;
    }
}
