using LastDelivery.Weather;
using UnityEngine;

namespace LastDelivery.Vehicles
{
    /// <summary>What a tyre finds under it at a point.</summary>
    public struct SurfaceSample
    {
        public SurfaceKind kind;
        /// <summary>0 dry to 1 soaked.</summary>
        public float wetness;
        /// <summary>Height of the bumps under this point, m (stone setts are uneven).</summary>
        public float bump;
    }

    /// <summary>
    /// Marks a ground collider with its surface: asphalt, Belgian block and so on, whether it's always
    /// wet (standing water, a hosed-down market street) and how bumpy it is. Ground without one is dry
    /// asphalt that gets wet with the rain.
    /// </summary>
    public sealed class RoadSurface : MonoBehaviour
    {
        [SerializeField] SurfaceKind kind = SurfaceKind.Asphalt;
        [Tooltip("Wet whatever the weather: standing water, a hosed-down street.")]
        [SerializeField] bool alwaysWet;
        [Tooltip("Height of the bumps, m. Belgian block: about 1.5 cm.")]
        [SerializeField] float bumpHeight;
        [Tooltip("Spacing of the bumps, m.")]
        [SerializeField] float bumpSpacing = 0.25f;

        public SurfaceKind Kind => kind;
        public bool AlwaysWet => alwaysWet;

        public void Configure(SurfaceKind surfaceKind, bool wet, float bumps, float spacing = 0.25f)
        {
            kind = surfaceKind;
            alwaysWet = wet;
            bumpHeight = bumps;
            bumpSpacing = spacing;
        }

        public static SurfaceSample Sample(Collider collider, Vector3 point)
        {
            if (collider != null && collider.TryGetComponent(out RoadSurface surface))
                return surface.SampleAt(point);
            return new SurfaceSample { kind = SurfaceKind.Asphalt, wetness = WeatherState.Wetness };
        }

        public SurfaceSample SampleAt(Vector3 point)
        {
            float bump = 0f;
            if (bumpHeight > 0f)
            {
                float s = 1f / Mathf.Max(0.05f, bumpSpacing);
                // Two octaves of noise: the stones, and the dips where they've settled.
                float n = Mathf.PerlinNoise(point.x * s + 17.3f, point.z * s + 41.1f) * 0.7f
                          + Mathf.PerlinNoise(point.x * s * 0.23f, point.z * s * 0.23f) * 0.3f;
                bump = (n - 0.5f) * 2f * bumpHeight;
            }
            return new SurfaceSample
            {
                kind = kind,
                wetness = alwaysWet ? 1f : WeatherState.Wetness,
                bump = bump,
            };
        }
    }
}
