using UnityEngine;

namespace LastDelivery.Combat
{
    public static class Ballistics
    {
        /// <summary>1 up to <paramref name="start"/>, falling linearly to <paramref name="min"/> at <paramref name="end"/>.</summary>
        public static float FalloffScale(float distance, float start, float end, float min)
        {
            if (distance <= start || end <= start)
                return 1f;
            float t = Mathf.Clamp01((distance - start) / (end - start));
            return Mathf.Lerp(1f, min, t);
        }

        /// <summary>A direction inside a cone of half-angle <paramref name="spreadDeg"/> around <paramref name="forward"/>.</summary>
        /// <remarks>Uniform over the cone's disc, so most shots land near the middle but not all.</remarks>
        public static Vector3 Spread(Vector3 forward, float spreadDeg, System.Random random)
        {
            forward = forward.sqrMagnitude > 1e-8f ? forward.normalized : Vector3.forward;
            if (spreadDeg <= 0f)
                return forward;
            float angle = spreadDeg * Mathf.Sqrt((float)random.NextDouble());
            float around = (float)random.NextDouble() * 360f;
            Vector3 side = Vector3.Cross(forward, Mathf.Abs(forward.y) < 0.99f ? Vector3.up : Vector3.right).normalized;
            Vector3 tilted = Quaternion.AngleAxis(angle, side) * forward;
            return Quaternion.AngleAxis(around, forward) * tilted;
        }

        /// <summary>Shortest distance from <paramref name="point"/> to the segment a–b.</summary>
        public static float DistanceToSegment(Vector3 point, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float lengthSq = ab.sqrMagnitude;
            if (lengthSq < 1e-8f)
                return Vector3.Distance(point, a);
            float t = Mathf.Clamp01(Vector3.Dot(point - a, ab) / lengthSq);
            return Vector3.Distance(point, a + ab * t);
        }
    }
}
