using UnityEngine;

namespace LastDelivery.Combat
{
    /// <summary>
    /// Something that isn't a character but reacts to bullets: a car's engine, radiator, tyres and
    /// body. <see cref="Gunfire"/> looks for it on the hit collider's parents when there's no
    /// <see cref="Hitbox"/>.
    /// </summary>
    public interface IShootable
    {
        /// <param name="part">The collider the bullet hit, so the target can tell which part it was.</param>
        void TakeShot(in DamageInfo info, Collider part);
    }

    /// <summary>Glass and the like: breaks when a bullet passes through it.</summary>
    public interface IBreakable
    {
        bool IsBroken { get; }
        /// <returns>True if it broke now (false if it was already broken).</returns>
        bool Break(Vector3 point, Vector3 direction);
    }
}
