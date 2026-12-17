using LastDelivery.Combat;
using UnityEngine;

namespace LastDelivery.AI
{
    /// <summary>
    /// Tuning for one kind of enemy (a gang gunman, a heavy with the Tommy gun). Lives under
    /// Assets/Data/Enemies so fights can be balanced without code.
    /// </summary>
    [CreateAssetMenu(menuName = "Last Delivery/Enemy Archetype", fileName = "Enemy")]
    public sealed class EnemyArchetype : ScriptableObject
    {
        [Header("Identity")]
        public string displayName = "Gunman";
        public WeaponDefinition weapon;

        [Header("Toughness")]
        public float health = 100f;
        [Tooltip("Scales the damage this enemy's bullets do to Enzo. Lower is kinder.")]
        public float damageToPlayerScale = 0.45f;

        [Header("Senses")]
        public float sightRange = 30f;
        [Tooltip("Half-angle of the view cone, in degrees.")]
        public float sightHalfAngle = 70f;
        [Tooltip("Seconds between noticing Enzo and doing something about it.")]
        public float reactionTime = 0.6f;

        [Header("Movement")]
        public float runSpeed = 3.8f;
        public float walkSpeed = 1.8f;
        [Tooltip("Preferred fighting distance in metres; cover near this range scores best.")]
        public float preferredRange = 9f;
        [Tooltip("How far this enemy will run to reach cover.")]
        public float coverSearchRadius = 16f;

        [Header("Shooting")]
        [Tooltip("Multiplies the weapon's spread for this shooter.")]
        public float spreadMultiplier = 2.2f;
        [Tooltip("Extra spread (degrees) for the first burst after Enzo appears: a warning, not a kill.")]
        public float firstBurstExtraSpread = 3f;
        [Tooltip("Seconds of visible aiming before the first shot of a burst.")]
        public float aimTime = 0.55f;
        public int burstMin = 1;
        public int burstMax = 3;
        [Tooltip("Seconds hidden between bursts (random between x and y).")]
        public Vector2 hideTime = new Vector2(1.2f, 2.4f);

        [Header("Nerve")]
        [Tooltip("Near misses needed to keep this enemy pinned down.")]
        public float courage = 3f;
        public float suppressionDecayPerSec = 1.2f;
        [Tooltip("Seconds a held enemy struggles before breaking free (doubled when pinned).")]
        public float breakFreeTime = 3f;

        [Header("Barks")]
        public string[] alertLines = { "It's him!", "There he is!" };
        public string[] reloadLines = { "Reloading!" };
        public string[] hurtLines = { "I'm hit!" };
        public string[] flankLines = { "He's moving!" };
    }
}
