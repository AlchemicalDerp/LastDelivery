using System;
using System.Collections.Generic;
using LastDelivery.Combat;
using UnityEngine;

namespace LastDelivery.Vehicles
{
    /// <summary>One frame of driving input, from the player, an autopilot or a test.</summary>
    public struct VehicleInput
    {
        /// <summary>Accelerator (W), 0–1. Brakes while rolling backwards.</summary>
        public float forward;
        /// <summary>Brake (S), 0–1. Held at a standstill it selects reverse and backs up.</summary>
        public float back;
        /// <summary>-1 full left to 1 full right.</summary>
        public float steer;
        public bool handbrake;
        public bool horn;
    }

    /// <summary>What one wheel is doing this physics step; for the HUD, telemetry, effects and tests.</summary>
    public struct WheelState
    {
        public bool grounded;
        /// <summary>Spring compression from full droop, m.</summary>
        public float compression;
        /// <summary>Load on the tyre, N.</summary>
        public float load;
        public float slipAngle;
        public float friction;
        public SurfaceKind surface;
        public float wetness;
        public bool locked;
        public bool spinning;
        public bool sliding;
        public Vector3 contact;
        /// <summary>Forward speed at the contact patch, m/s.</summary>
        public float rollingSpeed;
    }

    /// <summary>
    /// A heavy 1940s car on a custom raycast suspension: four springs pushing a Rigidbody, a tyre
    /// model per wheel, a rear-drive three-speed and drum brakes that fade. Lean, dive, squat and
    /// bounce aren't animated; they come out of soft springs and a high centre of mass.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [DefaultExecutionOrder(20)]
    public sealed class VehicleController : MonoBehaviour
    {
        public const int VehiclesLayer = 12;
        public const float MetersPerSecondToMph = 2.23694f;

        [Serializable]
        public sealed class Wheel
        {
            [Tooltip("Top of the spring. The ray is cast straight down the car's up axis from here.")]
            public Transform mount;
            [Tooltip("Steers and spins; the tyre mesh is its child with its axle along local X.")]
            public Transform visual;
            public bool front;
            public bool left;
        }

        [SerializeField] VehicleDefinition definition;
        [Tooltip("Front left, front right, rear left, rear right.")]
        [SerializeField] Wheel[] wheels = new Wheel[4];
        [SerializeField] Transform driverSeat;
        [Tooltip("Where Enzo stands to get in (outside the driver's door, on the left).")]
        [SerializeField] Transform driverDoor;
        [SerializeField] Transform passengerDoor;
        [Tooltip("Head and hat shown in the driver's seat while someone drives.")]
        [SerializeField] GameObject driverProxy;
        [SerializeField] Light[] headlights;
        [SerializeField] Renderer[] brakeLights;
        [SerializeField] Color brakeLightColor = new Color(1f, 0.08f, 0.04f);

        static readonly List<VehicleController> all = new List<VehicleController>();
        public static IReadOnlyList<VehicleController> All => all;

        static int GroundMask => (1 << Gunfire.DefaultLayer) | (1 << Gunfire.EnvironmentLayer) | (1 << VehiclesLayer);
        static readonly RaycastHit[] Hits = new RaycastHit[8];
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        Rigidbody rb;
        VehicleTune tune;
        VehicleDamage damage;
        readonly Gearbox gearbox = new Gearbox();
        DrumBrakes brakes;
        VehicleSpec spec;
        readonly WheelState[] state = new WheelState[4];
        readonly float[] lastCompression = new float[4];
        float stillFor;
        readonly float[] spin = new float[4];
        readonly RaycastHit[] groundHit = new RaycastHit[4];
        readonly SurfaceSample[] surface = new SurfaceSample[4];
        Vector3[] visualBase = new Vector3[4];
        Quaternion[] visualRotation = new Quaternion[4];
        bool resetSuspension = true;
        float steerAngle;
        float reverseTimer;
        float misfireTimer;
        float throttle, brake;
        Vector3 lastVelocity;
        Vector3 smoothedAcceleration;
        MaterialPropertyBlock block;
        System.Random random;

        public VehicleDefinition Definition => definition;
        public VehicleSpec Spec => spec;
        public Rigidbody Body => rb;
        public VehicleDamage Damage => damage;
        public VehicleTune Tune => tune;
        public Transform DriverSeat => driverSeat;
        public Transform DriverDoor => driverDoor;
        public Transform PassengerDoor => passengerDoor;

        /// <summary>Set each frame by whoever is driving.</summary>
        public VehicleInput Input { get; set; }
        /// <summary>When set, replaces <see cref="Input"/> (tests and automated runs).</summary>
        public VehicleInput? Scripted { get; set; }
        /// <summary>Whoever is at the wheel; null when parked.</summary>
        public object Driver { get; private set; }
        public bool HasDriver => Driver != null;
        public bool HornPressed => HasDriver && (Scripted ?? Input).horn;
        public bool EngineRunning { get; private set; }
        /// <summary>True when the counter-steer assist is on (player drivers).</summary>
        public bool SteeringAssist { get; set; } = true;

        // Telemetry
        /// <summary>Forward speed, m/s; negative backing up.</summary>
        public float ForwardSpeed { get; private set; }
        public float SpeedMph => Mathf.Abs(ForwardSpeed) * MetersPerSecondToMph;
        public int Gear => gearbox.Gear;
        public bool IsShifting => gearbox.IsShifting;
        public float Rpm => gearbox.Rpm;
        public float Throttle => throttle;
        public float Brake => brake;
        public float SteerAngle => steerAngle;
        public float BrakeTemperature => brakes?.Temperature ?? 20f;
        public float BrakeEffectiveness => brakes?.Effectiveness(spec.brakes) ?? 1f;
        /// <summary>Body roll, degrees, positive with the right side down (a left turn).</summary>
        public float BodyRoll => -Mathf.Asin(Mathf.Clamp(Vector3.Dot(Vector3.up, transform.right), -1f, 1f)) * Mathf.Rad2Deg;
        /// <summary>Body pitch, degrees, positive nose down (braking).</summary>
        public float BodyPitch => -Mathf.Asin(Mathf.Clamp(Vector3.Dot(Vector3.up, transform.forward), -1f, 1f)) * Mathf.Rad2Deg;
        /// <summary>Sideways acceleration in g, positive to the right.</summary>
        public float LateralG => Vector3.Dot(smoothedAcceleration, transform.right) / 9.81f;
        /// <summary>Acceleration along the car in g, negative braking.</summary>
        public float LongitudinalG => Vector3.Dot(smoothedAcceleration, transform.forward) / 9.81f;
        /// <summary>Angle from the heading to the direction of travel, degrees, positive to the right.</summary>
        public float DriftAngle { get; private set; }
        public WheelState GetWheel(int index) => state[index];
        public int WheelCount => wheels.Length;
        public bool AnyWheelSkidding
        {
            get
            {
                foreach (var w in state)
                    if (w.grounded && (w.locked || w.spinning || w.sliding))
                        return true;
                return false;
            }
        }

        public event Action<VehicleController> SpecChanged;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            tune = GetComponent<VehicleTune>();
            damage = GetComponent<VehicleDamage>();
            block = new MaterialPropertyBlock();
            random = new System.Random(name.GetHashCode());
            RebuildSpec();
            brakes = new DrumBrakes(spec.brakes.ambientTemperature);
            for (int i = 0; i < wheels.Length; i++)
            {
                var visual = wheels[i]?.visual;
                if (visual == null)
                    continue;
                visualBase[i] = visual.localPosition;
                visualRotation[i] = visual.localRotation;
            }
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.linearDamping = 0f;
            rb.angularDamping = 0.05f;
            if (tune != null)
                tune.Changed += RebuildSpec;
            if (driverProxy != null)
                driverProxy.SetActive(false);
            SetLights(false);
        }

        /// <summary>Wires the car up; used by the editor kit that builds it.</summary>
        public void Configure(VehicleDefinition vehicleDefinition, Wheel[] wheelSet, Transform seat, Transform door,
            Transform otherDoor, GameObject proxy, Light[] lamps, Renderer[] tailLamps)
        {
            definition = vehicleDefinition;
            wheels = wheelSet;
            driverSeat = seat;
            driverDoor = door;
            passengerDoor = otherDoor;
            driverProxy = proxy;
            headlights = lamps;
            brakeLights = tailLamps;
        }

        /// <summary>Tyre hit boxes are for bullets only. The project setting says so too; this makes sure.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void IgnorePartsLayer()
        {
            for (int i = 0; i < 32; i++)
                Physics.IgnoreLayerCollision(Gunfire.VehiclePartsLayer, i, true);
        }

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        void OnDestroy()
        {
            if (tune != null)
                tune.Changed -= RebuildSpec;
        }

        /// <summary>Recomputes the settings from the definition and installed tuning parts.</summary>
        public void RebuildSpec()
        {
            var baseSpec = definition != null ? definition.ToSpec() : VehicleSpec.Default;
            spec = TuningRules.Apply(baseSpec, tune != null ? tune.Modifiers : null);
            if (rb == null)
                rb = GetComponent<Rigidbody>();
            var body = spec.body;
            rb.mass = body.mass;
            rb.centerOfMass = new Vector3(0f, body.centerOfMassHeight, body.centerOfMassForward);
            var s = body.size;
            rb.inertiaTensor = body.mass / 12f * new Vector3(s.y * s.y + s.z * s.z, s.x * s.x + s.z * s.z, s.x * s.x + s.y * s.y);
            rb.inertiaTensorRotation = Quaternion.identity;
            SpecChanged?.Invoke(this);
        }

        // ------------------------------------------------------------------ Drivers

        /// <summary>Takes the wheel. Returns false if someone else is driving.</summary>
        public bool TakeWheel(object driver)
        {
            if (driver == null || (Driver != null && Driver != driver))
                return false;
            Driver = driver;
            EngineRunning = damage == null || !damage.State.EngineDead;
            gearbox.Reset(1);
            if (driverProxy != null)
                driverProxy.SetActive(true);
            SetLights(true);
            rb.WakeUp();
            return true;
        }

        public void LeaveWheel(object driver)
        {
            if (Driver != driver)
                return;
            Driver = null;
            Input = default;
            EngineRunning = false;
            if (driverProxy != null)
                driverProxy.SetActive(false);
            SetLights(false);
        }

        /// <summary>Places the car, level, facing a yaw, rolling forward at a speed in a suitable gear.</summary>
        public void Teleport(Vector3 position, float yaw, float speed = 0f)
        {
            if (rb == null)
                rb = GetComponent<Rigidbody>();
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            rb.position = position;
            rb.rotation = rotation;
            transform.SetPositionAndRotation(position, rotation);
            Physics.SyncTransforms();
            rb.linearVelocity = rotation * Vector3.forward * speed;
            rb.angularVelocity = Vector3.zero;
            // Telemetry reads true at once, before the next physics step (getting out checks it).
            ForwardSpeed = speed;
            stillFor = 0f;
            lastVelocity = rb.linearVelocity;
            smoothedAcceleration = Vector3.zero;
            steerAngle = 0f;
            resetSuspension = true;
            int gear = 1;
            int top = spec.gearbox.ratios?.Length ?? 1;
            while (gear < top && Gearbox.RpmFromWheels(spec.gearbox, spec.suspension.wheelRadius, gear, speed) > spec.gearbox.upshiftRpm * 0.9f)
                gear++;
            gearbox.Reset(gear);
            rb.WakeUp();
        }

        /// <summary>For tests and the test track: heats or cools the drums directly, °C.</summary>
        public void SetBrakeTemperature(float celsius)
        {
            if (brakes != null)
                brakes.Temperature = celsius;
        }

        // ------------------------------------------------------------------ Physics

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (dt <= 0f)
                return;
            var input = Scripted ?? Input;
            if (!HasDriver)
                input = new VehicleInput { handbrake = true };

            Vector3 velocity = rb.linearVelocity;
            ForwardSpeed = Vector3.Dot(velocity, transform.forward);
            // Measured at the rear axle: that's where the back stepping out shows. The centre of mass
            // carries a few degrees of angle in any ordinary turn.
            Vector3 local = transform.InverseTransformDirection(rb.GetPointVelocity(RearAxleCenter()));
            DriftAngle = local.z > 1f ? Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg : 0f;

            // Telemetry acceleration, lightly smoothed.
            Vector3 acceleration = (velocity - lastVelocity) / dt;
            lastVelocity = velocity;
            smoothedAcceleration = Vector3.Lerp(smoothedAcceleration, acceleration, 1f - Mathf.Exp(-dt / 0.12f));

            if (!HasDriver && rb.IsSleeping())
            {
                brakes.Cool(spec.brakes, 0f, dt);
                stillFor = 0f;
                return;
            }

            ResolvePedals(input, dt);
            UpdateEngine(dt);

            float assist = HasDriver && SteeringAssist ? SteeringModel.CounterSteer(spec.steering, DriftAngle, ForwardSpeed) : 0f;
            steerAngle = SteeringModel.Step(spec.steering, steerAngle, input.steer, ForwardSpeed, dt, assist);

            float powerFactor = damage != null ? damage.State.PowerFactor : 1f;
            if (misfireTimer > 0f)
                powerFactor = 0f;
            gearbox.Step(spec, dt, ForwardSpeed, throttle, EngineRunning, powerFactor);

            SampleWheels(dt);
            float brakeWork = ApplyWheelForces(input, dt);

            // Air resistance at the centre of mass.
            float rho = 1.225f;
            rb.AddForce(-0.5f * rho * spec.body.dragArea * velocity.magnitude * velocity);

            brakes.Heat(spec.brakes, brakeWork);
            brakes.Cool(spec.brakes, ForwardSpeed, dt);

            // A parked car sleeps once it has been still a moment. Not at once: something that wakes it
            // (a shot tyre, a nudge) starts from rest, and would be put straight back to sleep.
            bool still = !HasDriver && velocity.sqrMagnitude < 0.0025f && rb.angularVelocity.sqrMagnitude < 0.0025f && AllGrounded();
            stillFor = still ? stillFor + dt : 0f;
            if (stillFor > 0.5f)
                rb.Sleep();
        }

        /// <summary>Turns W and S into throttle and brake, choosing reverse when stopped.</summary>
        void ResolvePedals(in VehicleInput input, float dt)
        {
            float forward = Mathf.Clamp01(input.forward);
            float back = Mathf.Clamp01(input.back);
            bool stopped = Mathf.Abs(ForwardSpeed) < 0.6f;

            if (gearbox.Gear >= 0)
            {
                throttle = forward;
                brake = back;
                // Holding the brake at a standstill selects reverse.
                if (stopped && back > 0.3f && forward < 0.05f)
                {
                    reverseTimer += dt;
                    if (reverseTimer > 0.35f && gearbox.TrySelect(-1, ForwardSpeed))
                        reverseTimer = 0f;
                }
                else
                {
                    reverseTimer = 0f;
                }
            }
            else
            {
                throttle = back;
                brake = forward;
                if (stopped && forward > 0.05f && back < 0.05f)
                    gearbox.TrySelect(1, ForwardSpeed);
            }
        }

        void UpdateEngine(float dt)
        {
            if (damage == null)
                return;
            var d = damage.State;
            d.Tick(dt, EngineRunning, throttle);
            if (d.EngineDead && EngineRunning)
            {
                EngineRunning = false;
                damage.NotifyStalled();
            }
            if (misfireTimer > 0f)
                misfireTimer -= dt;
            else if (EngineRunning && d.MisfireRate > 0f && random.NextDouble() < d.MisfireRate * dt)
                misfireTimer = 0.12f + (float)random.NextDouble() * 0.15f;
        }

        void SampleWheels(float dt)
        {
            var susp = spec.suspension;
            Vector3 up = transform.up;
            for (int i = 0; i < wheels.Length; i++)
            {
                var w = wheels[i];
                state[i].grounded = false;
                if (w?.mount == null)
                    continue;
                float radius = WheelRadius(i);
                float reach = susp.restLength + radius;
                Vector3 origin = w.mount.position;
                if (!CastDown(origin, -up, reach + 0.05f, out RaycastHit hit))
                {
                    state[i].compression = 0f;
                    lastCompression[i] = 0f;
                    continue;
                }
                var sample = RoadSurface.Sample(hit.collider, hit.point);
                float compression = Mathf.Max(0f, reach - hit.distance + sample.bump);
                if (resetSuspension)
                    lastCompression[i] = compression;
                state[i].grounded = compression > 0f;
                state[i].compression = compression;
                state[i].surface = sample.kind;
                state[i].wetness = sample.wetness;
                state[i].contact = hit.point;
                groundHit[i] = hit;
                surface[i] = sample;
            }
            resetSuspension = false;
        }

        bool CastDown(Vector3 origin, Vector3 direction, float length, out RaycastHit nearest)
        {
            nearest = default;
            int count = Physics.RaycastNonAlloc(origin, direction, Hits, length, GroundMask, QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].rigidbody == rb)
                    continue;
                if (Hits[i].distance < best)
                {
                    best = Hits[i].distance;
                    nearest = Hits[i];
                    found = true;
                }
            }
            return found;
        }

        float ApplyWheelForces(in VehicleInput input, float dt)
        {
            var susp = spec.suspension;
            var tires = spec.tires;
            Vector3 up = transform.up;
            float cornerMass = spec.body.mass * 0.25f;
            float brakeTotal = brakes.Force(spec.brakes, brake);
            float handbrake = input.handbrake ? spec.brakes.handbrakeForce : 0f;
            float drive = gearbox.DriveForce;
            float work = 0f;
            int driven = 0;
            for (int i = 0; i < wheels.Length; i++)
                if (wheels[i] != null && !wheels[i].front && state[i].grounded)
                    driven++;

            for (int i = 0; i < wheels.Length; i++)
            {
                var w = wheels[i];
                if (w == null || !state[i].grounded)
                {
                    state[i].load = 0f;
                    state[i].locked = state[i].spinning = state[i].sliding = false;
                    SpinFreely(i, dt);
                    continue;
                }

                // Spring, damper and anti-roll bar.
                float compression = state[i].compression;
                float compressionSpeed = (compression - lastCompression[i]) / dt;
                lastCompression[i] = compression;
                float load = SuspensionModel.Force(susp, compression, compressionSpeed);
                int other = PartnerOf(i);
                if (other >= 0 && state[other].grounded)
                    load += SuspensionModel.AntiRoll(susp, compression, state[other].compression);
                load = Mathf.Max(0f, load);
                state[i].load = load;
                var hit = groundHit[i];
                rb.AddForceAtPosition(up * load, w.mount.position);

                // The tyre's frame on the ground.
                float steer = w.front ? steerAngle : 0f;
                Vector3 heading = Quaternion.AngleAxis(steer, up) * transform.forward;
                Vector3 wheelForward = Vector3.ProjectOnPlane(heading, hit.normal).normalized;
                Vector3 wheelRight = Vector3.Cross(hit.normal, wheelForward);
                Vector3 pointVelocity = rb.GetPointVelocity(hit.point);
                float vF = Vector3.Dot(pointVelocity, wheelForward);
                float vS = Vector3.Dot(pointVelocity, wheelRight);
                state[i].rollingSpeed = vF;

                float friction = TireModel.Friction(tires, surface[i].kind, surface[i].wetness, spec.wetGripScale);
                if (damage != null && damage.State.IsFlat(i))
                    friction *= spec.damage.flatGrip;
                state[i].friction = friction;

                // Along the tyre: drive (rear), brakes, rolling resistance.
                float driveShare = !w.front && driven > 0 ? drive / driven : 0f;
                float request = driveShare;
                float brakeForce = brakeTotal * (w.front ? spec.brakes.frontBias : 1f - spec.brakes.frontBias) * 0.5f;
                if (!w.front)
                    brakeForce += handbrake * 0.5f;
                bool braking = false;
                if (brakeForce > 0f)
                {
                    if (Mathf.Abs(vF) > 0.4f)
                    {
                        request -= Mathf.Sign(vF) * brakeForce;
                        braking = brakeForce >= Mathf.Abs(driveShare);
                    }
                    else
                    {
                        // Held at a standstill: stop the creep, up to the brake's force.
                        request += Mathf.Clamp(-vF * cornerMass / dt * 0.5f, -brakeForce, brakeForce);
                    }
                }
                float rolling = spec.body.rollingResistance * load * (damage != null && damage.State.IsFlat(i) ? 4f : 1f);
                if (Mathf.Abs(vF) > 0.1f)
                    request -= Mathf.Sign(vF) * rolling;

                float slip = TireModel.SlipAngle(vF, vS);
                var forces = TireModel.Solve(tires, request, braking, slip, load, friction);
                state[i].slipAngle = slip;
                state[i].locked = forces.locked && Mathf.Abs(vF) > 0.5f;
                state[i].spinning = forces.spinning;
                state[i].sliding = forces.sliding && Mathf.Abs(vF) > 3f;

                // At walking pace slip angles mean little; hold the car sideways like friction does.
                float lateral = forces.lateral;
                float blend = Mathf.Clamp01(Mathf.Abs(vF) / 3f);
                if (blend < 1f)
                {
                    float hold = Mathf.Clamp(-vS * cornerMass / dt * 0.3f, -friction * load, friction * load);
                    lateral = Mathf.Lerp(hold, lateral, blend);
                }

                rb.AddForceAtPosition(wheelForward * forces.longitudinal, hit.point);
                rb.AddForceAtPosition(wheelRight * lateral, hit.point + up * susp.forceHeight);

                // Braking work turns into heat in the drums.
                if (braking || brakeForce > 0f && Mathf.Abs(vF) > 0.4f)
                    work += Mathf.Min(brakeForce, Mathf.Abs(forces.longitudinal)) * Mathf.Abs(vF) * dt;

                // Wheel spin for the visuals.
                float radius = WheelRadius(i);
                float angular = state[i].locked ? 0f : state[i].spinning ? (vF + Mathf.Sign(drive) * 9f) / radius : vF / radius;
                spin[i] = Mathf.Repeat(spin[i] + angular * Mathf.Rad2Deg * dt, 360f);
            }
            return work;
        }

        void SpinFreely(int i, float dt)
        {
            // In the air the wheel keeps turning, slowing a little.
            state[i].rollingSpeed *= 1f - dt * 0.5f;
            spin[i] = Mathf.Repeat(spin[i] + state[i].rollingSpeed / WheelRadius(i) * Mathf.Rad2Deg * dt, 360f);
        }

        Vector3 RearAxleCenter()
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (var w in wheels)
                if (w != null && !w.front && w.mount != null)
                {
                    sum += w.mount.position;
                    n++;
                }
            return n > 0 ? sum / n : transform.position - transform.forward * spec.body.wheelbase * 0.5f;
        }

        int PartnerOf(int i) => i switch { 0 => 1, 1 => 0, 2 => 3, 3 => 2, _ => -1 };

        bool AllGrounded()
        {
            for (int i = 0; i < wheels.Length; i++)
                if (wheels[i] != null && !state[i].grounded)
                    return false;
            return true;
        }

        float WheelRadius(int i)
        {
            float r = spec.suspension.wheelRadius;
            if (damage != null && damage.State.IsFlat(i))
                r -= spec.damage.flatDrop;
            return r;
        }

        // ------------------------------------------------------------------ Visuals

        void LateUpdate()
        {
            var susp = spec.suspension;
            for (int i = 0; i < wheels.Length; i++)
            {
                var w = wheels[i];
                if (w?.visual == null || w.mount == null)
                    continue;
                // Wheel centre sits (rest - compression) below the mount; full droop in the air.
                float drop = susp.restLength - Mathf.Min(state[i].compression, susp.travel + 0.03f);
                // A flat tyre's centre is lower for its radius, so the full-size tyre mesh sinks into the
                // road by the drop: a sagging tyre, good enough for greybox.
                Vector3 mountLocal = transform.InverseTransformPoint(w.mount.position);
                w.visual.localPosition = new Vector3(visualBase[i].x, mountLocal.y - drop, visualBase[i].z);
                float steer = w.front ? steerAngle : 0f;
                w.visual.localRotation = Quaternion.Euler(0f, steer, 0f) * Quaternion.Euler(spin[i], 0f, 0f) * visualRotation[i];
            }
            UpdateBrakeLights();
        }

        void SetLights(bool on)
        {
            if (headlights != null)
                foreach (var light in headlights)
                    if (light != null)
                        light.enabled = on;
            UpdateBrakeLights();
        }

        void UpdateBrakeLights()
        {
            if (brakeLights == null || block == null)
                return;
            float level = !HasDriver ? 0f : brake > 0.05f ? 6f : 1.2f;
            foreach (var r in brakeLights)
            {
                if (r == null)
                    continue;
                r.GetPropertyBlock(block);
                block.SetColor(EmissionId, brakeLightColor.linear * level);
                r.SetPropertyBlock(block);
            }
        }
    }
}
