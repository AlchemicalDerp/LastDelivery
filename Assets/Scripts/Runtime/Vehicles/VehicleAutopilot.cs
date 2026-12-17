using UnityEngine;

namespace LastDelivery.Vehicles
{
    /// <summary>
    /// Drives a car round a list of points for automated runs and tests: pure-pursuit steering toward a
    /// point ahead on the route, and a speed target per point that it brakes for early, as a careful
    /// driver of a car with weak brakes would. Writes <see cref="VehicleController.Scripted"/>.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    [DefaultExecutionOrder(15)]
    public sealed class VehicleAutopilot : MonoBehaviour
    {
        [SerializeField] Vector3[] points;
        [SerializeField] float[] speeds;
        [SerializeField] bool loop = true;
        [SerializeField] float lookAheadBase = 5f;
        [SerializeField] float lookAheadPerSpeed = 0.45f;
        [Tooltip("Deceleration it plans on, m/s². Drum brakes, so gentle.")]
        [SerializeField] float planDeceleration = 2.8f;

        VehicleController vehicle;
        int next;

        public int NextPoint => next;
        public int Laps { get; private set; }
        public bool Finished { get; private set; }
        public float TargetSpeed { get; private set; }

        void Awake() => vehicle = GetComponent<VehicleController>();

        void OnDisable()
        {
            if (vehicle != null)
                vehicle.Scripted = null;
        }

        /// <summary>Sets the route. <paramref name="routeSpeeds"/> is m/s per point (or one value for all).</summary>
        public void SetRoute(Vector3[] routePoints, float[] routeSpeeds, bool loops)
        {
            points = routePoints;
            speeds = routeSpeeds;
            loop = loops;
            next = Closest();
            Laps = 0;
            Finished = false;
        }

        /// <summary>A circle of points, for skidpads.</summary>
        public static Vector3[] Circle(Vector3 centre, float radius, int count, bool clockwise)
        {
            var result = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                float a = (clockwise ? 1f : -1f) * i * Mathf.PI * 2f / count;
                result[i] = centre + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius;
            }
            return result;
        }

        float SpeedAt(int i) => speeds == null || speeds.Length == 0 ? 15f : speeds[Mathf.Min(i, speeds.Length - 1)];

        int Closest()
        {
            if (points == null || points.Length == 0 || vehicle == null)
                return 0;
            int best = 0;
            float bestDistance = float.PositiveInfinity;
            for (int i = 0; i < points.Length; i++)
            {
                float d = Flat(points[i] - vehicle.transform.position).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = i;
                }
            }
            return best;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        void FixedUpdate()
        {
            if (points == null || points.Length < 2 || vehicle == null)
                return;
            Vector3 position = vehicle.transform.position;
            Vector3 forward = Flat(vehicle.transform.forward).normalized;
            float speed = vehicle.ForwardSpeed;

            // Advance past points we've reached or passed.
            for (int guard = 0; guard < points.Length; guard++)
            {
                Vector3 to = Flat(points[next] - position);
                bool reached = to.magnitude < Mathf.Max(3f, Mathf.Abs(speed) * 0.35f);
                bool passed = Vector3.Dot(to, forward) < 0f && to.magnitude < 12f;
                if (!reached && !passed)
                    break;
                if (next == points.Length - 1)
                {
                    if (!loop)
                    {
                        Finished = true;
                        break;
                    }
                    Laps++;
                }
                next = (next + 1) % points.Length;
            }

            if (Finished)
            {
                vehicle.Scripted = new VehicleInput { back = Mathf.Abs(speed) > 0.3f ? 0.6f : 0f };
                return;
            }

            // Pure pursuit on a point a speed-dependent distance ahead along the route.
            float lookAhead = lookAheadBase + lookAheadPerSpeed * Mathf.Abs(speed);
            Vector3 aim = PointAhead(position, lookAhead);
            Vector3 local = vehicle.transform.InverseTransformPoint(aim);
            float alpha = Mathf.Atan2(local.x, Mathf.Max(0.1f, local.z));
            float wheelbase = vehicle.Spec.body.wheelbase;
            float delta = Mathf.Atan(2f * wheelbase * Mathf.Sin(alpha) / Mathf.Max(1f, Flat(aim - position).magnitude)) * Mathf.Rad2Deg;
            float steer = Mathf.Clamp(delta / Mathf.Max(1f, SteeringModel.MaxLock(vehicle.Spec.steering, speed)), -1f, 1f);

            // Speed: the lowest of what each point ahead allows, given the braking distance to it.
            float target = SpeedAt(next);
            float distance = Flat(points[next] - position).magnitude;
            int i = next;
            for (int k = 0; k < 6; k++)
            {
                int j = (i + 1) % points.Length;
                if (!loop && j == 0)
                    break;
                distance += Flat(points[j] - points[i]).magnitude;
                float allowed = Mathf.Sqrt(SpeedAt(j) * SpeedAt(j) + 2f * planDeceleration * distance);
                target = Mathf.Min(target, allowed);
                i = j;
                if (distance > 80f)
                    break;
            }
            TargetSpeed = target;

            float error = target - speed;
            var input = new VehicleInput { steer = steer };
            if (error > 0.5f)
                input.forward = Mathf.Clamp01(error / 3f + 0.3f);
            else if (error < -1.5f)
                input.back = Mathf.Clamp01(-error / 6f);
            vehicle.Scripted = input;
        }

        Vector3 PointAhead(Vector3 position, float distance)
        {
            Vector3 from = Flat(position);
            int i = next;
            Vector3 current = Flat(points[i]);
            float left = distance - (current - from).magnitude;
            if (left <= 0f)
                return points[i];
            for (int k = 0; k < points.Length; k++)
            {
                int j = (i + 1) % points.Length;
                if (!loop && j == 0)
                    return points[i];
                float segment = Flat(points[j] - points[i]).magnitude;
                if (segment >= left)
                    return Vector3.Lerp(points[i], points[j], left / Mathf.Max(0.01f, segment));
                left -= segment;
                i = j;
            }
            return points[i];
        }
    }
}
