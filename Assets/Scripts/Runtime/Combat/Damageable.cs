using System;
using UnityEngine;

namespace LastDelivery.Combat
{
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
}
