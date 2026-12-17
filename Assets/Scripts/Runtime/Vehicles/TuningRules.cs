using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastDelivery.Vehicles
{
    public enum TuningCategory
    {
        Engine,
        Suspension,
        Brakes,
        Tires,
    }

    /// <summary>What a tuning part changes. Scales multiply, additions add; the defaults change nothing.</summary>
    [Serializable]
    public struct TuningModifiers
    {
        [Tooltip("Multiplies engine torque (and so power) at every rpm.")]
        public float torqueScale;
        [Tooltip("Raises the governed redline and the shift point, rpm.")]
        public float redlineAdd;
        public float brakeForceScale;
        [Tooltip("Bigger drums soak up more heat before they fade.")]
        public float brakeHeatCapacityScale;
        [Tooltip("Harder linings start to fade at a higher temperature, °C.")]
        public float fadeStartAdd;
        public float springScale;
        public float damperScale;
        public float antiRollScale;
        [Tooltip("Negative lowers the car (and its centre of mass), m.")]
        public float rideHeightAdd;
        public float gripScale;
        public float wetGripScale;
        public float massAdd;

        public static TuningModifiers None => new TuningModifiers
        {
            torqueScale = 1f,
            brakeForceScale = 1f,
            brakeHeatCapacityScale = 1f,
            springScale = 1f,
            damperScale = 1f,
            antiRollScale = 1f,
            gripScale = 1f,
            wetGripScale = 1f,
        };
    }

    /// <summary>Applies tuning parts to a vehicle's settings. Order doesn't matter.</summary>
    public static class TuningRules
    {
        public static VehicleSpec Apply(VehicleSpec spec, IEnumerable<TuningModifiers> parts)
        {
            if (spec.torqueScale <= 0f)
                spec.torqueScale = 1f;
            if (spec.wetGripScale <= 0f)
                spec.wetGripScale = 1f;
            if (parts == null)
                return spec;
            foreach (var m in parts)
            {
                spec.torqueScale *= Positive(m.torqueScale);
                spec.engine.redlineRpm += m.redlineAdd;
                spec.gearbox.upshiftRpm += m.redlineAdd;

                spec.brakes.maxForce *= Positive(m.brakeForceScale);
                spec.brakes.heatCapacity *= Positive(m.brakeHeatCapacityScale);
                spec.brakes.fadeStart += m.fadeStartAdd;
                spec.brakes.fadeEnd += m.fadeStartAdd;

                spec.suspension.springRate *= Positive(m.springScale);
                spec.suspension.bumpDamping *= Positive(m.damperScale);
                spec.suspension.reboundDamping *= Positive(m.damperScale);
                spec.suspension.antiRoll *= Positive(m.antiRollScale);
                // Lowering shortens the springs and drops the body (and its centre of mass) with them.
                spec.suspension.restLength = Mathf.Max(0.2f, spec.suspension.restLength + m.rideHeightAdd);
                spec.body.centerOfMassHeight = Mathf.Max(0.3f, spec.body.centerOfMassHeight + m.rideHeightAdd);

                spec.tires.peakFriction *= Positive(m.gripScale);
                spec.wetGripScale *= Positive(m.wetGripScale);
                spec.body.mass += m.massAdd;
            }
            return spec;
        }

        /// <summary>Unset (zero) scales mean "no change".</summary>
        static float Positive(float scale) => scale > 0f ? scale : 1f;
    }
}
