using System.Collections.Generic;
using UnityEngine;

namespace LastDelivery.AI
{
    /// <summary>
    /// A spot where enemies can take cover, placed by the scene builder behind counters, booths and
    /// cars. Forward points from the spot over the cover toward where the danger is expected.
    /// </summary>
    public sealed class CoverPoint : MonoBehaviour
    {
        [Tooltip("Low cover (crouch behind, stand to shoot) or high (step out to shoot).")]
        [SerializeField] bool isLow = true;
        [Tooltip("Local offset an enemy steps to when shooting from high cover.")]
        [SerializeField] Vector3 peekOffset = new Vector3(0.7f, 0f, 0f);

        static readonly List<CoverPoint> All = new();
        public static IReadOnlyList<CoverPoint> Active => All;

        public bool IsLow => isLow;
        public Object Occupant { get; private set; }
        public Vector3 Position => transform.position;
        public Vector3 Forward => transform.forward;
        public Vector3 PeekPosition => isLow ? transform.position : transform.TransformPoint(peekOffset);

        public void Configure(bool low, Vector3 peek)
        {
            isLow = low;
            peekOffset = peek;
        }

        void OnEnable() => All.Add(this);
        void OnDisable()
        {
            All.Remove(this);
            Occupant = null;
        }

        public bool IsFreeFor(Object claimant) => Occupant == null || Occupant == claimant;

        public bool TryClaim(Object claimant)
        {
            if (!IsFreeFor(claimant))
                return false;
            Occupant = claimant;
            return true;
        }

        public void Release(Object claimant)
        {
            if (Occupant == claimant)
                Occupant = null;
        }

        /// <summary>Eye height when hidden here.</summary>
        public float HiddenEyeHeight => isLow ? 0.85f : 1.6f;

        void OnDrawGizmos()
        {
            Gizmos.color = isLow ? new Color(0.2f, 0.8f, 0.3f) : new Color(0.2f, 0.5f, 1f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.2f, 0.25f);
            Gizmos.DrawLine(transform.position + Vector3.up * 0.2f, transform.position + Vector3.up * 0.2f + transform.forward * 0.8f);
            if (!isLow)
                Gizmos.DrawWireCube(PeekPosition + Vector3.up * 0.9f, new Vector3(0.3f, 1.8f, 0.3f));
        }
    }

    /// <summary>Scores cover against a threat. Static and physics-light so it can be tested.</summary>
    public static class CoverScoring
    {
        public struct Inputs
        {
            public Vector3 self;
            public Vector3 threat;
            public float preferredRange;
            public float searchRadius;
        }

        /// <summary>
        /// Lower is better; <see cref="float.PositiveInfinity"/> when unusable. <paramref name="protects"/>
        /// says whether the threat can't see the hidden spot; <paramref name="canShoot"/> whether the
        /// firing spot sees the threat.
        /// </summary>
        public static float Score(in Inputs inputs, Vector3 coverPosition, Vector3 coverForward, bool protects,
            bool canShoot, float crowding)
        {
            float travel = Vector3.Distance(inputs.self, coverPosition);
            if (travel > inputs.searchRadius)
                return float.PositiveInfinity;
            Vector3 toThreat = inputs.threat - coverPosition;
            toThreat.y = 0f;
            float range = toThreat.magnitude;
            if (range < 3.5f)
                return float.PositiveInfinity; // too close to Enzo to be cover at all
            float facing = range > 0.01f ? Vector3.Dot(coverForward, toThreat / range) : 0f;
            if (facing < 0.3f || !protects)
                return float.PositiveInfinity;

            float score = travel * 1.0f;
            score += Mathf.Abs(range - inputs.preferredRange) * 0.6f;
            score += (1f - facing) * 4f;
            if (!canShoot)
                score += 6f;
            score += crowding;
            return score;
        }

        /// <summary>Penalty for crowding: enemies shouldn't stack behind the same booth.</summary>
        public static float Crowding(Vector3 coverPosition, Vector3 otherPosition) =>
            Mathf.Max(0f, 2.5f - Vector3.Distance(coverPosition, otherPosition)) * 3f;
    }
}
