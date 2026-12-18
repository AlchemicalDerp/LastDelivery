using UnityEngine;

namespace LastDelivery.Vehicles
{
    /// <summary>Torque and power from the engine's curve.</summary>
    public static class EngineModel
    {
        const float WattsPerHp = 745.7f;

        /// <summary>Full-throttle torque at an engine speed, N·m. Zero well past the governed redline.</summary>
        public static float TorqueAt(in EngineSettings e, float rpm)
        {
            var curve = e.torqueCurve;
            if (curve == null || curve.Length == 0)
                return 0f;
            if (rpm <= curve[0].x)
                return curve[0].y;
            for (int i = 1; i < curve.Length; i++)
            {
                if (rpm <= curve[i].x)
                {
                    float t = (rpm - curve[i - 1].x) / Mathf.Max(1f, curve[i].x - curve[i - 1].x);
                    return Mathf.Lerp(curve[i - 1].y, curve[i].y, t);
                }
            }
            // Past the last point the torque falls away to nothing over 400 rpm.
            var last = curve[curve.Length - 1];
            return last.y * Mathf.Clamp01(1f - (rpm - last.x) / 400f);
        }

        public static float PowerHpAt(in EngineSettings e, float rpm) =>
            TorqueAt(e, rpm) * rpm * 2f * Mathf.PI / 60f / WattsPerHp;

        /// <summary>The highest power on the curve up to the redline, and the rpm it comes at.</summary>
        public static float PeakPowerHp(in EngineSettings e, out float atRpm)
        {
            float best = 0f;
            atRpm = 0f;
            for (float rpm = e.idleRpm; rpm <= e.redlineRpm; rpm += 25f)
            {
                float hp = PowerHpAt(e, rpm);
                if (hp > best)
                {
                    best = hp;
                    atRpm = rpm;
                }
            }
            return best;
        }
    }

    /// <summary>
    /// Engine speed, gear and the drive force at the rear wheels. The three-speed box shifts itself;
    /// each change cuts drive for <see cref="GearboxSettings.shiftTime"/>, part of why these cars are
    /// slow to pick up. Reverse is chosen by the controller when stopped.
    /// </summary>
    public sealed class Gearbox
    {
        /// <summary>-1 reverse, 0 neutral, 1 and up forward gears.</summary>
        public int Gear { get; private set; } = 1;
        public float Rpm { get; private set; }
        public bool IsShifting => shiftTimer > 0f;
        /// <summary>Total drive force at the driven wheels this step, N, along the car's forward axis.</summary>
        public float DriveForce { get; private set; }
        /// <summary>True when the clutch is slipping to pull away.</summary>
        public bool ClutchSlipping { get; private set; }

        float shiftTimer;
        int pendingGear;

        public void Reset(int gear = 1)
        {
            Gear = gear;
            pendingGear = gear;
            shiftTimer = 0f;
            DriveForce = 0f;
        }

        public static float OverallRatio(in GearboxSettings g, int gear)
        {
            if (gear > 0 && g.ratios != null && gear <= g.ratios.Length)
                return g.ratios[gear - 1] * g.finalDrive;
            if (gear < 0)
                return -g.reverseRatio * g.finalDrive;
            return 0f;
        }

        /// <summary>Engine rpm the wheels would turn it at in a gear, ignoring the clutch.</summary>
        public static float RpmFromWheels(in GearboxSettings g, float wheelRadius, int gear, float wheelSpeed) =>
            Mathf.Abs(wheelSpeed / Mathf.Max(0.05f, wheelRadius) * OverallRatio(g, gear)) * 60f / (2f * Mathf.PI);

        /// <summary>Selects reverse or first. Only allowed when nearly stopped.</summary>
        public bool TrySelect(int gear, float speed)
        {
            if (Mathf.Abs(speed) > 1.0f && Mathf.Sign(gear) != Mathf.Sign(Gear))
                return false;
            Reset(gear);
            return true;
        }

        /// <param name="wheelSpeed">Forward speed of the driven wheels, m/s (negative backwards).</param>
        /// <param name="throttle">0–1.</param>
        /// <param name="powerFactor">Engine damage and misfires: 1 healthy, 0 dead.</param>
        public void Step(in VehicleSpec spec, float dt, float wheelSpeed, float throttle, bool engineRunning, float powerFactor)
        {
            var g = spec.gearbox;
            var e = spec.engine;
            float radius = spec.suspension.wheelRadius;
            throttle = Mathf.Clamp01(throttle);
            DriveForce = 0f;
            ClutchSlipping = false;

            if (!engineRunning)
            {
                Rpm = Mathf.MoveTowards(Rpm, 0f, 2500f * dt);
                return;
            }

            if (shiftTimer > 0f)
            {
                shiftTimer -= dt;
                if (shiftTimer <= 0f)
                    Gear = pendingGear;
                // Clutch in: the engine settles toward idle.
                Rpm = Mathf.MoveTowards(Rpm, e.idleRpm, 3000f * dt);
                return;
            }

            float fromWheels = RpmFromWheels(g, radius, Gear, wheelSpeed);
            if (Gear == 0)
            {
                Rpm = Mathf.Lerp(e.idleRpm, e.redlineRpm * 0.6f, throttle);
                return;
            }

            // Pulling away: the clutch slips, holding the engine up near its launch speed.
            bool pullingAway = (Gear == 1 || Gear == -1) && fromWheels < g.launchRpm;
            float rpm = Mathf.Max(fromWheels, e.idleRpm);
            if (pullingAway && throttle > 0.01f)
            {
                rpm = Mathf.Max(fromWheels, Mathf.Lerp(e.idleRpm, g.launchRpm, throttle));
                ClutchSlipping = true;
            }
            Rpm = rpm;

            float torque;
            if (throttle > 0.01f)
            {
                torque = EngineModel.TorqueAt(e, rpm) * throttle * spec.torqueScale * Mathf.Clamp01(powerFactor);
                if (rpm >= e.redlineRpm)
                    torque = 0f; // the governor cuts the fuel
            }
            else
            {
                // Closed throttle: the wheels turn the engine, which drags them back.
                torque = fromWheels > e.idleRpm * 1.1f ? -e.engineBrakeTorque * Mathf.Clamp01(fromWheels / e.redlineRpm + 0.3f) : 0f;
            }

            float ratio = OverallRatio(g, Gear);
            float force = torque * ratio * g.efficiency / radius;
            // Engine braking pushes against the direction of travel.
            if (throttle <= 0.01f)
                force = -Mathf.Sign(wheelSpeed) * Mathf.Abs(force);
            DriveForce = force;

            // Automatic shifts, forward gears only.
            int top = g.ratios?.Length ?? 1;
            if (Gear > 0)
            {
                if (Gear < top && fromWheels > g.upshiftRpm && throttle > 0.1f)
                    BeginShift(Gear + 1, g.shiftTime);
                else if (Gear > 1 && fromWheels < g.downshiftRpm)
                    BeginShift(Gear - 1, g.shiftTime * 0.6f);
            }
        }

        void BeginShift(int gear, float time)
        {
            pendingGear = gear;
            shiftTimer = Mathf.Max(0.01f, time);
        }
    }
}
