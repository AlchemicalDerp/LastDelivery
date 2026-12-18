using UnityEngine;

namespace LastDelivery.Vehicles
{
    /// <summary>
    /// Tyre smoke when a wheel locks, spins or slides on a dry road, and spray thrown up behind the
    /// wheels on a wet one. Both are world-space particle systems shared by the four wheels.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public sealed class VehicleEffects : MonoBehaviour
    {
        [SerializeField] ParticleSystem tyreSmoke;
        [SerializeField] ParticleSystem spray;
        [SerializeField] float smokePerSecond = 40f;
        [SerializeField] float sprayPerSecond = 60f;

        VehicleController vehicle;
        readonly float[] smokeDebt = new float[4];
        readonly float[] sprayDebt = new float[4];

        public void Configure(ParticleSystem smoke, ParticleSystem wetSpray)
        {
            tyreSmoke = smoke;
            spray = wetSpray;
        }

        void Awake() => vehicle = GetComponent<VehicleController>();

        void Update()
        {
            float dt = Time.deltaTime;
            int n = Mathf.Min(4, vehicle.WheelCount);
            float scale = Core.QualityPresets.IsLow ? 0.5f : 1f;
            for (int i = 0; i < n; i++)
            {
                var w = vehicle.GetWheel(i);
                if (!w.grounded)
                    continue;
                float speed = Mathf.Abs(w.rollingSpeed);
                bool skidding = (w.locked || w.spinning || w.sliding) && (speed > 2f || w.spinning);
                float dry = 1f - w.wetness;

                if (tyreSmoke != null && skidding && dry > 0.3f)
                {
                    smokeDebt[i] += smokePerSecond * dry * scale * dt;
                    Emit(tyreSmoke, ref smokeDebt[i], w.contact + Vector3.up * 0.15f, Vector3.up * 0.4f - vehicle.transform.forward * 0.5f);
                }
                if (spray != null && w.wetness > 0.3f && speed > 4f)
                {
                    sprayDebt[i] += sprayPerSecond * w.wetness * Mathf.Clamp01(speed / 20f) * scale * dt;
                    Vector3 back = -Mathf.Sign(w.rollingSpeed) * vehicle.transform.forward;
                    Emit(spray, ref sprayDebt[i], w.contact + back * 0.4f + Vector3.up * 0.1f, back * speed * 0.25f + Vector3.up * 1.6f);
                }
            }
        }

        static void Emit(ParticleSystem system, ref float debt, Vector3 position, Vector3 velocity)
        {
            int count = Mathf.FloorToInt(debt);
            if (count <= 0)
                return;
            debt -= count;
            var emit = new ParticleSystem.EmitParams();
            for (int k = 0; k < count; k++)
            {
                emit.position = position + Random.insideUnitSphere * 0.12f;
                emit.velocity = velocity + Random.insideUnitSphere * 0.6f;
                system.Emit(emit, 1);
            }
        }
    }
}
