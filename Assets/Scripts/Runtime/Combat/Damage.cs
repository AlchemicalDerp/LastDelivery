using System;
using UnityEngine;

namespace LastDelivery.Combat
{
    public enum HitZone
    {
        Body,
        Head,
        Limb,
    }

    public enum DamageKind
    {
        Bullet,
        Melee,
    }

    /// <summary>Who a character fights for. Decides who enemies shoot and who can be intimidated.</summary>
    public enum Faction
    {
        Player,
        Gang,
        Civilian,
        Police,
    }

    public struct DamageInfo
    {
        public float amount;
        public Vector3 point;
        public Vector3 direction;
        public GameObject source;
        public HitZone zone;
        public DamageKind kind;
        public float force;
    }

    /// <summary>Anything that can be hurt: Enzo, enemies, civilians.</summary>
    [DisallowMultipleComponent]
    public sealed class Damageable : MonoBehaviour
    {
        [SerializeField] Faction faction = Faction.Gang;
        [SerializeField] HealthSettings health = HealthSettings.NoRegen(100f);
        [Tooltip("Multiplies all damage taken; enemies hit the player through this.")]
        [SerializeField] float damageTakenScale = 1f;

        public Faction Faction => faction;
        public Health Health { get; private set; }
        public bool IsDead => Health.IsDead;
        /// <summary>Takes no damage; used by automated performance runs.</summary>
        public bool Invulnerable { get; set; }
        public DamageInfo LastDamage { get; private set; }

        public event Action<DamageInfo> Damaged;
        public event Action<DamageInfo> Died;

        void Awake() => Health ??= new Health(health);

        void Update() => Health.Tick(Time.deltaTime);

        public void Configure(Faction newFaction, HealthSettings settings, float takenScale)
        {
            faction = newFaction;
            health = settings;
            damageTakenScale = takenScale;
            Health = new Health(settings);
        }

        public void ApplyDamage(DamageInfo info)
        {
            Health ??= new Health(health);
            if (IsDead)
                return;
            info.amount *= damageTakenScale;
            if (Invulnerable)
                info.amount = 0f;
            info.amount = Health.Damage(info.amount);
            LastDamage = info;
            Damaged?.Invoke(info);
            if (IsDead)
                Died?.Invoke(info);
        }
    }

    /// <summary>Marks a collider as a body part of a <see cref="Damageable"/>.</summary>
    public sealed class Hitbox : MonoBehaviour
    {
        [SerializeField] Damageable owner;
        [SerializeField] HitZone zone = HitZone.Body;

        public Damageable Owner => owner;
        public HitZone Zone => zone;

        public void Set(Damageable damageable, HitZone hitZone)
        {
            owner = damageable;
            zone = hitZone;
        }

        /// <summary>The damageable and body part a collider belongs to, if any.</summary>
        public static bool Resolve(Collider collider, out Damageable damageable, out HitZone hitZone)
        {
            hitZone = HitZone.Body;
            damageable = null;
            if (collider == null)
                return false;
            if (collider.TryGetComponent(out Hitbox hitbox) && hitbox.owner != null)
            {
                damageable = hitbox.owner;
                hitZone = hitbox.zone;
                return true;
            }
            damageable = collider.GetComponentInParent<Damageable>();
            return damageable != null;
        }
    }
}
