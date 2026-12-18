using UnityEngine;

namespace LastDelivery.Vehicles
{
    /// <summary>
    /// One garage upgrade from the late-1940s hot-rod scene: a milled head, dual carburetors, lowering
    /// blocks, harder linings. Data only; <see cref="VehicleTune"/> installs it.
    /// </summary>
    [CreateAssetMenu(menuName = "Last Delivery/Tuning Part", fileName = "TuningPart")]
    public sealed class TuningPart : ScriptableObject
    {
        public int dataVersion;
        public string id = "part";
        public string displayName = "Part";
        public TuningCategory category;
        [TextArea] public string description;
        [Tooltip("Cash price in dollars, for the money system later.")]
        public int price;
        public TuningModifiers modifiers = TuningModifiers.None;
    }
}
