using UnityEngine;

namespace LastDelivery.Vehicles
{
    /// <summary>What a tyre is rolling on.</summary>
    public enum SurfaceKind
    {
        Asphalt,
        Concrete,
        /// <summary>Granite setts on the side streets near the water: rougher, slicker when wet.</summary>
        BelgianBlock,
        Cobblestone,
        Dirt,
    }

    /// <summary>The forces one tyre puts down this step.</summary>
    public struct TireForces
    {
        /// <summary>Along the wheel's heading, N.</summary>
        public float longitudinal;
        /// <summary>Across it, N.</summary>
        public float lateral;
        /// <summary>The brakes asked for more than the tyre could give: the wheel is locked.</summary>
        public bool locked;
        /// <summary>The engine asked for more than the tyre could give: the wheel is spinning.</summary>
        public bool spinning;
        /// <summary>Past the peak of the cornering curve: the tyre is sliding sideways.</summary>
        public bool sliding;
    }

    /// <summary>
    /// A simple tyre: friction from the surface and how wet it is, a cornering curve that peaks late
    /// and soft (bias-ply), and a friction circle shared between braking or drive and cornering.
    /// A locked or spinning wheel keeps little sideways grip, so a car with its brakes locked on wet
    /// stone goes straight on.
    /// </summary>
    public static class TireModel
    {
        /// <summary>Locked or spinning tyres keep this share of their sideways grip.</summary>
        public const float SideGripWhenSkidding = 0.35f;

        public static float SurfaceGrip(SurfaceKind kind) => kind switch
        {
            SurfaceKind.Asphalt => 1f,
            SurfaceKind.Concrete => 0.97f,
            SurfaceKind.BelgianBlock => 0.86f,
            SurfaceKind.Cobblestone => 0.8f,
            SurfaceKind.Dirt => 0.68f,
            _ => 1f,
        };

        /// <summary>Extra loss when wet on top of the tyre's own wet grip: wet stone polishes slick.</summary>
        public static float SurfaceWetGrip(SurfaceKind kind) => kind switch
        {
            SurfaceKind.BelgianBlock => 0.85f,
            SurfaceKind.Cobblestone => 0.82f,
            SurfaceKind.Dirt => 0.9f,
            _ => 1f,
        };

        /// <param name="wetness">0 dry to 1 soaked.</param>
        /// <param name="wetGripScale">Tuning: better tyres keep more of their grip in the wet.</param>
        public static float Friction(in TireSettings t, SurfaceKind surface, float wetness, float wetGripScale = 1f)
        {
            float wet = Mathf.Min(1f, t.wetGrip * Mathf.Max(0f, wetGripScale)) * SurfaceWetGrip(surface);
            return t.peakFriction * SurfaceGrip(surface) * Mathf.Lerp(1f, wet, Mathf.Clamp01(wetness));
        }

        /// <summary>Slip angle, radians. Below <paramref name="lowSpeed"/> it's measured against that speed so a parked car stays stable.</summary>
        public static float SlipAngle(float forwardSpeed, float sideSpeed, float lowSpeed = 3f) =>
            Mathf.Atan2(sideSpeed, Mathf.Max(Mathf.Abs(forwardSpeed), lowSpeed));

        /// <summary>
        /// Share of the available grip the tyre pushes back with at a slip angle, signed against the
        /// slip: 0 straight, -1 at the peak, falling away past it.
        /// </summary>
        public static float CorneringFraction(in TireSettings t, float slipAngle)
        {
            float c = Mathf.Max(1.05f, t.falloff);
            float peak = Mathf.Max(0.5f, t.peakSlipAngle) * Mathf.Deg2Rad;
            float b = Mathf.Tan(Mathf.PI / (2f * c)) / peak;
            return -Mathf.Sin(c * Mathf.Atan(b * slipAngle));
        }

        /// <summary>True past the peak of the cornering curve.</summary>
        public static bool IsPastPeak(in TireSettings t, float slipAngle) =>
            Mathf.Abs(slipAngle) > Mathf.Max(0.5f, t.peakSlipAngle) * Mathf.Deg2Rad * 1.15f;

        /// <summary>
        /// Shares one tyre's grip between the force asked of it along its heading (drive or brakes)
        /// and the cornering force its slip angle produces.
        /// </summary>
        /// <param name="requestedLongitudinal">Drive (positive forward) or braking force asked for, N.</param>
        /// <param name="braking">True when the request comes from the brakes rather than the engine.</param>
        public static TireForces Solve(in TireSettings t, float requestedLongitudinal, bool braking, float slipAngle,
            float normalLoad, float friction)
        {
            var result = new TireForces();
            if (normalLoad <= 0f)
                return result;
            float grip = friction * normalLoad;
            float lateralBudget;
            if (Mathf.Abs(requestedLongitudinal) > grip)
            {
                result.longitudinal = Mathf.Sign(requestedLongitudinal) * grip * t.slideFriction;
                result.locked = braking;
                result.spinning = !braking;
                lateralBudget = grip * SideGripWhenSkidding;
            }
            else
            {
                result.longitudinal = requestedLongitudinal;
                lateralBudget = Mathf.Sqrt(Mathf.Max(0f, grip * grip - requestedLongitudinal * requestedLongitudinal));
            }
            // Past the peak the curve itself falls away (to about 80% with the default shape), so
            // there's no sudden drop: the car slides progressively, not onto ice.
            float lateral = CorneringFraction(t, slipAngle) * grip;
            result.sliding = IsPastPeak(t, slipAngle);
            result.lateral = Mathf.Clamp(lateral, -lateralBudget, lateralBudget);
            return result;
        }
    }
}
