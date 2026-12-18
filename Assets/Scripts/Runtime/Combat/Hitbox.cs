using UnityEngine;

namespace LastDelivery.Combat
{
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
