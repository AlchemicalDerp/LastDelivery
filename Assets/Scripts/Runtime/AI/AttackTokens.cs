using System.Collections.Generic;

namespace LastDelivery.AI
{
    /// <summary>
    /// Only a few enemies shoot at Enzo at once; the rest keep their heads down or move. Keeps a
    /// four-man fight hard but readable.
    /// </summary>
    public static class AttackTokens
    {
        public static int Max { get; set; } = 2;
        static readonly HashSet<object> Holders = new();

        public static int InUse => Holders.Count;

        public static bool Holds(object who) => Holders.Contains(who);

        public static bool TryTake(object who)
        {
            if (Holders.Contains(who))
                return true;
            if (Holders.Count >= Max)
                return false;
            Holders.Add(who);
            return true;
        }

        public static void Release(object who) => Holders.Remove(who);

        public static void Reset()
        {
            Holders.Clear();
            Max = 2;
        }
    }
}
