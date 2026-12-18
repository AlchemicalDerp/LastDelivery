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
}
