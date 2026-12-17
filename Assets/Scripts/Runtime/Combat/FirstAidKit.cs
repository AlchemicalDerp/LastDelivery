using UnityEngine;

namespace LastDelivery.Combat
{
    /// <summary>A first aid kit on a wall or shelf: Interact next to it to heal to full, once.</summary>
    public sealed class FirstAidKit : MonoBehaviour
    {
        [SerializeField] float useRadius = 1.6f;

        public bool Used { get; private set; }

        public bool InReach(Vector3 position) =>
            !Used && (position - transform.position).sqrMagnitude <= useRadius * useRadius;

        public bool TryUse(Damageable user)
        {
            if (Used || user == null || user.IsDead || user.Health.Current >= user.Health.Max)
                return false;
            user.Health.HealToFull();
            Used = true;
            gameObject.SetActive(false);
            return true;
        }
    }
}
