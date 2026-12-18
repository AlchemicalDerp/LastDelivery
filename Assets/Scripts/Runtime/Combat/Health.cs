using System;
using UnityEngine;

namespace LastDelivery.Combat
{
    [Serializable]
    public struct HealthSettings
    {
        public float max;
        [Tooltip("Seconds without damage before health starts coming back.")]
        public float regenDelay;
        public float regenPerSecond;
        [Tooltip("Health only regenerates up to this fraction of max; first aid restores the rest.")]
        [Range(0f, 1f)] public float regenCapFraction;

        public static HealthSettings Player => new HealthSettings
        {
            max = 100f, regenDelay = 4f, regenPerSecond = 9f, regenCapFraction = 0.45f,
        };

        public static HealthSettings NoRegen(float max) => new HealthSettings
        {
            max = max, regenDelay = 0f, regenPerSecond = 0f, regenCapFraction = 0f,
        };
    }

    /// <summary>
    /// Health with partial regeneration, per the design doc: after a short rest it climbs back to a
    /// cap, never above; first aid kits restore the rest.
    /// </summary>
    public sealed class Health
    {
        public HealthSettings Settings { get; }
        public float Current { get; private set; }
        public float Max => Settings.max;
        public float Fraction => Max > 0f ? Current / Max : 0f;
        public bool IsDead => Current <= 0f;
        public float RegenCap => Max * Settings.regenCapFraction;
        public float SecondsSinceDamage { get; private set; } = float.PositiveInfinity;

        public Health(HealthSettings settings)
        {
            Settings = settings;
            Current = settings.max;
        }

        /// <summary>Applies damage and returns how much was actually taken.</summary>
        public float Damage(float amount)
        {
            if (IsDead || amount <= 0f)
                return 0f;
            float taken = Mathf.Min(Current, amount);
            Current -= taken;
            SecondsSinceDamage = 0f;
            return taken;
        }

        public void Heal(float amount)
        {
            if (!IsDead)
                Current = Mathf.Min(Max, Current + Mathf.Max(0f, amount));
        }

        public void HealToFull()
        {
            if (!IsDead)
                Current = Max;
        }

        public void Tick(float deltaTime)
        {
            if (IsDead)
                return;
            SecondsSinceDamage += deltaTime;
            if (SecondsSinceDamage >= Settings.regenDelay && Current < RegenCap)
                Current = Mathf.Min(RegenCap, Current + Settings.regenPerSecond * deltaTime);
        }
    }
}
