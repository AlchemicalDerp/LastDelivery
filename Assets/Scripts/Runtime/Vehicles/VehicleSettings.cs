using System;
using UnityEngine;

namespace LastDelivery.Vehicles
{
    /// <summary>Mass, size and air resistance. 1 unit = 1 m, forces in newtons.</summary>
    [Serializable]
    public struct BodySettings
    {
        [Tooltip("Kerb weight with a driver, kg. Period sedans: 1,400–2,000.")]
        public float mass;
        [Tooltip("Centre of mass above the ground at rest, m. High on a tall 1940s body, so it leans.")]
        public float centerOfMassHeight;
        [Tooltip("Centre of mass ahead of the middle of the wheelbase, m. A heavy six up front.")]
        public float centerOfMassForward;
        [Tooltip("Drag coefficient times frontal area, m². Upright grilles and fenders: about 1.4.")]
        public float dragArea;
        [Tooltip("Rolling resistance coefficient on asphalt.")]
        public float rollingResistance;
        public float wheelbase;
        public float track;
        [Tooltip("Body length, width and height, m: used for the inertia tensor.")]
        public Vector3 size;

        public static BodySettings Default => new BodySettings
        {
            mass = 1680f,
            centerOfMassHeight = 0.66f,
            centerOfMassForward = 0.12f,
            dragArea = 1.45f,
            rollingResistance = 0.016f,
            wheelbase = 2.95f,
            track = 1.48f,
            size = new Vector3(1.9f, 1.55f, 5.1f),
        };
    }

    /// <summary>The engine's torque curve, as (rpm, N·m) points joined by straight lines.</summary>
    [Serializable]
    public struct EngineSettings
    {
        public float idleRpm;
        [Tooltip("Fuel is cut above this: there's no tachometer, but the governor holds it here.")]
        public float redlineRpm;
        [Tooltip("Points of the full-throttle torque curve, x = rpm, y = N·m, in rising rpm.")]
        public Vector2[] torqueCurve;
        [Tooltip("Torque the engine drags against when the throttle is closed, N·m.")]
        public float engineBrakeTorque;

        /// <summary>A 1946 inline six: 237 cu in (3.9 L), about 105 hp at 3,400 rpm.</summary>
        public static EngineSettings Default => new EngineSettings
        {
            idleRpm = 550f,
            redlineRpm = 3800f,
            torqueCurve = new[]
            {
                new Vector2(550f, 190f),
                new Vector2(1200f, 236f),
                new Vector2(1800f, 250f),
                new Vector2(2600f, 240f),
                new Vector2(3400f, 220f),
                new Vector2(3800f, 196f),
            },
            engineBrakeTorque = 45f,
        };
    }

    /// <summary>A three-speed column shift, changed for the player (automatic shifting, slow changes).</summary>
    [Serializable]
    public struct GearboxSettings
    {
        [Tooltip("Forward ratios, first gear first.")]
        public float[] ratios;
        public float reverseRatio;
        public float finalDrive;
        [Tooltip("Seconds with no drive while the clutch is in for a change.")]
        public float shiftTime;
        [Tooltip("Share of engine torque that reaches the rear wheels.")]
        public float efficiency;
        public float upshiftRpm;
        public float downshiftRpm;
        [Tooltip("Engine speed the clutch slips at while pulling away in first.")]
        public float launchRpm;

        public static GearboxSettings Default => new GearboxSettings
        {
            ratios = new[] { 2.82f, 1.61f, 1.0f },
            reverseRatio = 3.6f,
            finalDrive = 3.9f,
            shiftTime = 0.75f,
            efficiency = 0.85f,
            upshiftRpm = 3450f,
            downshiftRpm = 1300f,
            launchRpm = 1500f,
        };
    }

    /// <summary>Drum brakes on all four wheels. They fade as the drums heat up.</summary>
    [Serializable]
    public struct BrakeSettings
    {
        [Tooltip("Total braking force at the tyres with the pedal down and the drums cold, N.")]
        public float maxForce;
        [Range(0f, 1f)] public float frontBias;
        [Tooltip("Heat that raises the linings and drums by 1 °C, J/°C. Smaller fades sooner.")]
        public float heatCapacity;
        public float ambientTemperature;
        [Tooltip("Cooling rate at a standstill, 1/s.")]
        public float coolingAtRest;
        [Tooltip("Extra cooling per m/s of airflow, 1/s.")]
        public float coolingPerSpeed;
        [Tooltip("Above this, °C, the linings start to lose grip.")]
        public float fadeStart;
        [Tooltip("At and above this, °C, they've faded as far as they go.")]
        public float fadeEnd;
        [Tooltip("Share of braking left when fully faded.")]
        [Range(0f, 1f)] public float fadeFloor;
        [Tooltip("Rear handbrake force, N.")]
        public float handbrakeForce;

        public static BrakeSettings Default => new BrakeSettings
        {
            maxForce = 10500f,
            frontBias = 0.58f,
            heatCapacity = 4500f,
            ambientTemperature = 20f,
            coolingAtRest = 0.004f,
            coolingPerSpeed = 0.0009f,
            fadeStart = 150f,
            fadeEnd = 420f,
            fadeFloor = 0.4f,
            handbrakeForce = 6000f,
        };
    }

    /// <summary>Unassisted steering: slow ratio, heavy at speed. A light assist catches slides.</summary>
    [Serializable]
    public struct SteeringSettings
    {
        [Tooltip("Road-wheel lock at a standstill, degrees.")]
        public float maxLock;
        [Tooltip("Road-wheel lock left at the reference speed, degrees.")]
        public float highSpeedLock;
        [Tooltip("Speed the high-speed lock applies at, m/s.")]
        public float highSpeedReference;
        [Tooltip("How fast the road wheels turn at a standstill, degrees per second.")]
        public float rate;
        [Tooltip("How much slower the wheels turn at the reference speed (0–1).")]
        [Range(0f, 1f)] public float rateAtSpeed;
        [Tooltip("How fast they come back to centre, degrees per second.")]
        public float returnRate;
        [Tooltip("Automatic counter-steer as a share of the rear slide angle (0 = none).")]
        [Range(0f, 1f)] public float counterSteerAssist;

        public static SteeringSettings Default => new SteeringSettings
        {
            maxLock = 34f,
            highSpeedLock = 7f,
            highSpeedReference = 36f,
            rate = 95f,
            rateAtSpeed = 0.5f,
            returnRate = 120f,
            counterSteerAssist = 0.35f,
        };
    }

    /// <summary>Soft springs and light damping: lean, dive, squat and bounce.</summary>
    [Serializable]
    public struct SuspensionSettings
    {
        [Tooltip("Spring length from the wheel mount to the wheel centre at full droop, m.")]
        public float restLength;
        [Tooltip("Compression before the bump stop, m.")]
        public float travel;
        [Tooltip("Spring rate per wheel, N/m. About 1.2 Hz on a 1,700 kg car: soft.")]
        public float springRate;
        [Tooltip("Damping while compressing, N·s/m.")]
        public float bumpDamping;
        [Tooltip("Damping while extending, N·s/m.")]
        public float reboundDamping;
        [Tooltip("Anti-roll stiffness per axle, N/m of side-to-side difference. Most 1940s cars had little.")]
        public float antiRoll;
        public float wheelRadius;
        [Tooltip("Cornering forces act this far above the contact patch, m: a stand-in for the roll centre.")]
        public float forceHeight;

        public static SuspensionSettings Default => new SuspensionSettings
        {
            // Corner load ~420 kg on 23 kN/m: 1.2 Hz, 0.18 m of sag at rest, 0.16 m left before the stop.
            restLength = 0.5f,
            travel = 0.34f,
            springRate = 23000f,
            bumpDamping = 1600f,
            reboundDamping = 2100f,
            antiRoll = 3000f,
            wheelRadius = 0.37f,
            forceHeight = 0.18f,
        };
    }

    /// <summary>Narrow bias-ply tyres: low grip, much lower in the wet.</summary>
    [Serializable]
    public struct TireSettings
    {
        [Tooltip("Peak friction on dry asphalt.")]
        public float peakFriction;
        [Tooltip("Share of peak friction left when sliding.")]
        [Range(0f, 1f)] public float slideFriction;
        [Tooltip("Slip angle of peak cornering grip, degrees. Bias-ply tyres peak late and soft.")]
        public float peakSlipAngle;
        [Tooltip("Shape of the grip curve past the peak: higher drops off faster.")]
        public float falloff;
        [Tooltip("Grip multiplier on a fully wet road.")]
        [Range(0f, 1f)] public float wetGrip;

        public static TireSettings Default => new TireSettings
        {
            peakFriction = 0.82f,
            slideFriction = 0.78f,
            peakSlipAngle = 9f,
            falloff = 1.4f,
            wetGrip = 0.58f,
        };
    }

    /// <summary>How much punishment each part takes.</summary>
    [Serializable]
    public struct DamageSettings
    {
        public float engineHealth;
        public float radiatorHealth;
        [Tooltip("Coolant lost per second with the radiator fully shot through (share of a full system).")]
        public float coolantLeakRate;
        [Tooltip("Engine damage per second while running dry of coolant.")]
        public float overheatDamage;
        [Tooltip("A collision impulse below this, N·s, does nothing.")]
        public float impactThreshold;
        [Tooltip("Engine and radiator damage per N·s of impulse above the threshold, for hits to the front.")]
        public float frontImpactDamage;
        [Tooltip("An impulse above this, N·s, breaks the nearest window.")]
        public float glassBreakImpulse;
        [Tooltip("Grip left on a flat tyre.")]
        [Range(0f, 1f)] public float flatGrip;
        [Tooltip("How far the wheel drops on a flat, m.")]
        public float flatDrop;

        public static DamageSettings Default => new DamageSettings
        {
            engineHealth = 150f,
            radiatorHealth = 60f,
            coolantLeakRate = 0.03f,
            overheatDamage = 4f,
            impactThreshold = 2500f,
            frontImpactDamage = 0.0013f,
            glassBreakImpulse = 9000f,
            flatGrip = 0.55f,
            flatDrop = 0.08f,
        };
    }
}
