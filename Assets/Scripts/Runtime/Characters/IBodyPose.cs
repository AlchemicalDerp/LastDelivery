using UnityEngine;

namespace LastDelivery.Characters
{
    /// <summary>
    /// What an animated body needs from whatever drives it (Enzo's controller, an enemy's brain, a
    /// bystander). The body works out its own speed from how the character moves.
    /// </summary>
    public interface IBodyPose
    {
        /// <summary>0 standing, about 0.6 a crouch, 1 hunched down behind low cover.</summary>
        float Crouch { get; }
        /// <summary>Holding the gun up at a target: both hands on it, head on the target.</summary>
        bool Aiming { get; }
        /// <summary>Where the head turns, or null to look ahead.</summary>
        Vector3? LookTarget { get; }
        bool IsDead { get; }
        /// <summary>Sitting down (on a booth bench); the body plays the seated clip if it has one.</summary>
        bool Seated { get; }
    }
}
