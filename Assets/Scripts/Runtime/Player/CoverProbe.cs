using UnityEngine;

namespace LastDelivery.Player
{
    /// <summary>A place to take cover: a point on a wall's face at foot level, and its outward normal.</summary>
    public struct CoverSpot
    {
        public Vector3 point;
        public Vector3 normal;
        public bool isLow;
        public float height;

        /// <summary>Right-hand direction along the wall for someone facing it.</summary>
        public Vector3 Right => Vector3.Cross(Vector3.up, -normal).normalized;
    }

    /// <summary>Physics checks for snap-to-cover: finding a wall, measuring its height, finding its edges.</summary>
    public static class CoverProbe
    {
        const float ProbeHeight = 0.6f;
        const float MaxMeasuredHeight = 2.2f;

        /// <summary>Looks for a vertical surface ahead of <paramref name="feet"/> along <paramref name="direction"/>.</summary>
        public static bool TryFind(Vector3 feet, Vector3 direction, float maxDistance, int mask, out CoverSpot spot)
        {
            spot = default;
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-4f)
                return false;
            direction.Normalize();
            Vector3 origin = feet + Vector3.up * ProbeHeight;
            if (!Physics.SphereCast(origin, 0.2f, direction, out RaycastHit hit, maxDistance, mask, QueryTriggerInteraction.Ignore))
                return false;
            // Use a thin ray to read the true face normal (sphere-cast normals round off at corners).
            Vector3 normal = hit.normal;
            if (Physics.Raycast(origin, direction, out RaycastHit face, maxDistance + 0.3f, mask, QueryTriggerInteraction.Ignore))
                normal = face.normal;
            normal.y = 0f;
            if (normal.sqrMagnitude < 0.5f)
                return false; // a floor, ramp or table top, not a wall
            normal.Normalize();

            Vector3 point = hit.point;
            point.y = feet.y;
            float height = MeasureHeight(point + normal * 0.3f, normal, mask);
            if (height < 0.75f)
                return false; // too low to hide behind
            spot = new CoverSpot { point = point, normal = normal, height = height };
            return true;
        }

        /// <summary>Height of the wall in front of <paramref name="standPoint"/> (at foot level), facing -normal.</summary>
        public static float MeasureHeight(Vector3 standPoint, Vector3 normal, int mask)
        {
            float height = 0f;
            for (float y = 0.4f; y <= MaxMeasuredHeight; y += 0.15f)
            {
                if (!Physics.Raycast(standPoint + Vector3.up * y, -normal, 0.7f, mask, QueryTriggerInteraction.Ignore))
                    break;
                height = y;
            }
            return height;
        }

        /// <summary>True if there's wall behind (along -normal) a point beside the current spot.</summary>
        public static bool WallAt(Vector3 feet, Vector3 normal, float reach, int mask, out RaycastHit hit) =>
            Physics.Raycast(feet + Vector3.up * ProbeHeight, -normal, out hit, reach, mask, QueryTriggerInteraction.Ignore);
    }
}
