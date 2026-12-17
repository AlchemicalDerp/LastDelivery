using UnityEngine;

namespace LastDelivery.Combat
{
    public struct ShotResult
    {
        public bool hit;
        public Vector3 end;
        public Vector3 normal;
        public Collider collider;
        public Damageable target;
        public HitZone zone;
        public float damage;
        public bool killed;
    }

    /// <summary>Hitscan shots. Bullets in 1948 are fast enough that travel time doesn't matter indoors.</summary>
    public static class Gunfire
    {
        public const int DefaultLayer = 0;
        public const int PlayerLayer = 8;
        public const int EnvironmentLayer = 9;
        public const int CharactersLayer = 10;
        /// <summary>Window glass: blocks walking and the nav mesh, not bullets or sight (no shattering yet).</summary>
        public const int GlassLayer = 11;

        /// <summary>What a bullet can hit.</summary>
        public static int ShotMask => (1 << DefaultLayer) | (1 << PlayerLayer) | (1 << EnvironmentLayer) | (1 << CharactersLayer);
        /// <summary>What blocks sight: solid scenery only, not people or glass.</summary>
        public static int SightMask => (1 << DefaultLayer) | (1 << EnvironmentLayer);

        static readonly RaycastHit[] Hits = new RaycastHit[32];

        /// <summary>Nearest hit along a ray, skipping colliders that belong to <paramref name="ignore"/>.</summary>
        public static bool Raycast(Vector3 origin, Vector3 direction, float range, int mask, Transform ignore,
            out RaycastHit nearest)
        {
            nearest = default;
            int count = Physics.RaycastNonAlloc(origin, direction, Hits, range, mask, QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var hit = Hits[i];
                if (ignore != null && hit.collider.transform.IsChildOf(ignore))
                    continue;
                if (hit.distance < best)
                {
                    best = hit.distance;
                    nearest = hit;
                    found = true;
                }
            }
            return found;
        }

        /// <summary>Fires one round and applies its damage.</summary>
        /// <param name="shooter">The shooting character's root; its own colliders are skipped.</param>
        public static ShotResult Fire(WeaponDefinition weapon, Vector3 origin, Vector3 direction, Transform shooter,
            float damageScale = 1f)
        {
            direction.Normalize();
            var result = new ShotResult { end = origin + direction * weapon.range };
            if (Raycast(origin, direction, weapon.range, ShotMask, shooter, out RaycastHit hit))
            {
                result.hit = true;
                result.end = hit.point;
                result.normal = hit.normal;
                result.collider = hit.collider;

                if (Hitbox.Resolve(hit.collider, out Damageable target, out HitZone zone) && !target.IsDead)
                {
                    result.target = target;
                    result.zone = zone;
                    result.damage = weapon.DamageAt(hit.distance) * weapon.ZoneMultiplier(zone) * damageScale;
                    target.ApplyDamage(new DamageInfo
                    {
                        amount = result.damage,
                        point = hit.point,
                        direction = direction,
                        source = shooter != null ? shooter.gameObject : null,
                        zone = zone,
                        kind = DamageKind.Bullet,
                        force = weapon.impactForce,
                    });
                    result.killed = target.IsDead;
                }
                if (hit.rigidbody != null && !hit.rigidbody.isKinematic)
                    hit.rigidbody.AddForceAtPosition(direction * weapon.impactForce, hit.point, ForceMode.Impulse);
            }

            CombatEvents.RaiseShot(new ShotEvent
            {
                origin = origin, end = result.end, shooter = shooter != null ? shooter.gameObject : null,
                hit = result.target,
            });
            CombatEvents.RaiseNoise(new NoiseEvent
            {
                position = origin, radius = weapon.noiseRadius, kind = NoiseKind.Gunshot,
                source = shooter != null ? shooter.gameObject : null,
            });
            return result;
        }
    }
}
