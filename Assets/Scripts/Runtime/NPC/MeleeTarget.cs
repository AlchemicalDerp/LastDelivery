using UnityEngine;

namespace LastDelivery.NPC
{
    /// <summary>A character Enzo can punch, shove, grab and pin.</summary>
    public interface IMeleeTarget
    {
        Transform Root { get; }
        /// <summary>Knocked off balance: stops acting for a moment and is pushed along <paramref name="push"/>.</summary>
        void Stagger(Vector3 push, float seconds);
        /// <summary>True when Enzo could take hold of them now (civilians always, enemies only when staggered).</summary>
        bool CanBeGrabbed { get; }
        void OnGrabbed(Transform holder);
        void OnReleased(Vector3 shove);
        /// <summary>True once a held person has struggled long enough to break Enzo's hold.</summary>
        bool WantsToBreakFree { get; }
    }
}
