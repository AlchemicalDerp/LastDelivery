using UnityEngine;

namespace LastDelivery.Combat
{
    public enum FireMode
    {
        SemiAuto,
        FullAuto,
    }

    public enum ReloadStyle
    {
        /// <summary>Swap a magazine or drum: one fixed delay, then the gun is topped up.</summary>
        Magazine,
        /// <summary>Load rounds one at a time (revolvers, shotguns). Firing interrupts the reload.</summary>
        SingleRounds,
    }

    /// <summary>
    /// Tuning for one weapon. Lives under Assets/Data/Weapons so weapons can be balanced without code.
    /// Names are generic or fictional: no real makers.
    /// </summary>
    [CreateAssetMenu(menuName = "Last Delivery/Weapon", fileName = "Weapon")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string id = "weapon";
        public string displayName = "Weapon";
        [Tooltip("Fits in a coat pocket; matters for police descriptions later.")]
        public bool concealable;

        [Header("Firing")]
        public FireMode fireMode = FireMode.SemiAuto;
        [Min(1f)] public float roundsPerMinute = 240f;
        [Min(1)] public int magazineSize = 6;
        [Min(0)] public int startingReserve = 24;
        [Min(0)] public int maxReserve = 60;

        [Header("Damage")]
        [Tooltip("Damage of one hit to the body at close range. Characters have 100 health.")]
        public float damage = 40f;
        public float headMultiplier = 2.5f;
        public float limbMultiplier = 0.7f;
        [Tooltip("Full damage up to this distance in metres.")]
        public float falloffStart = 12f;
        [Tooltip("Damage reaches its minimum at this distance.")]
        public float falloffEnd = 35f;
        [Range(0f, 1f)] public float minDamageScale = 0.5f;
        public float range = 120f;
        [Tooltip("Push given to loose rigidbodies and bodies when hit.")]
        public float impactForce = 6f;

        [Header("Accuracy (degrees, half-angle of the cone)")]
        public float aimSpreadDeg = 0.4f;
        public float hipSpreadDeg = 2.5f;
        public float blindFireSpreadDeg = 9f;
        [Tooltip("Spread added by each shot, recovered over time.")]
        public float bloomPerShotDeg = 1.2f;
        public float maxBloomDeg = 5f;
        public float bloomRecoveryDegPerSec = 7f;
        [Tooltip("Spread multiplier while the shooter is moving.")]
        public float movingSpreadMultiplier = 1.6f;

        [Header("Recoil (camera kick per shot)")]
        public float recoilPitchDeg = 2.5f;
        public float recoilYawDeg = 0.5f;

        [Header("Reload")]
        public ReloadStyle reloadStyle = ReloadStyle.Magazine;
        [Tooltip("Magazine: the whole reload. Single rounds: opening the gun and ejecting the empties.")]
        public float reloadTime = 2.5f;
        [Tooltip("Single rounds only: time to load each round.")]
        public float reloadPerRoundTime = 0.45f;
        public float equipTime = 0.35f;

        [Header("Sound")]
        [Tooltip("How far the shot is heard, in metres, by enemies now and by police in Milestone 5.")]
        public float noiseRadius = 60f;
        [Range(0f, 1f)] public float loudness = 0.8f;
        [Tooltip("Low thump in the placeholder gunshot: higher for big calibres.")]
        [Range(0f, 1f)] public float body = 0.5f;
        public bool tracer;

        public float SecondsPerShot => 60f / Mathf.Max(1f, roundsPerMinute);

        /// <summary>Damage of a body hit at <paramref name="distance"/> metres, after falloff.</summary>
        public float DamageAt(float distance) =>
            damage * Ballistics.FalloffScale(distance, falloffStart, falloffEnd, minDamageScale);

        public float ZoneMultiplier(HitZone zone) => zone switch
        {
            HitZone.Head => headMultiplier,
            HitZone.Limb => limbMultiplier,
            _ => 1f,
        };
    }
}
