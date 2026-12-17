using UnityEngine;

namespace LastDelivery.Vehicles
{
    /// <summary>
    /// The temperature of the drums and linings, and how much braking they give at it. Every stop
    /// turns the car's motion into heat in the drums; airflow cools them slowly. Past
    /// <see cref="BrakeSettings.fadeStart"/> the linings lose grip, so repeated hard stops get longer:
    /// the main source of tension behind the wheel.
    /// </summary>
    public sealed class DrumBrakes
    {
        public float Temperature { get; set; }

        public DrumBrakes(float ambient) => Temperature = ambient;

        /// <summary>Share of full braking available at a temperature: 1 cold, down to the floor when faded.</summary>
        public static float Effectiveness(in BrakeSettings b, float temperature)
        {
            if (temperature <= b.fadeStart)
                return 1f;
            float t = Mathf.InverseLerp(b.fadeStart, Mathf.Max(b.fadeStart + 1f, b.fadeEnd), temperature);
            return Mathf.Lerp(1f, b.fadeFloor, t);
        }

        public float Effectiveness(in BrakeSettings b) => Effectiveness(b, Temperature);

        /// <summary>Braking force for a pedal position at the current temperature, N (total, all wheels).</summary>
        public float Force(in BrakeSettings b, float pedal) => Mathf.Clamp01(pedal) * b.maxForce * Effectiveness(b);

        /// <summary>Adds braking work, J, as heat.</summary>
        public void Heat(in BrakeSettings b, float energy)
        {
            if (energy > 0f)
                Temperature += energy / Mathf.Max(1f, b.heatCapacity);
        }

        /// <summary>Newton cooling toward the air temperature, faster with airflow.</summary>
        public void Cool(in BrakeSettings b, float speed, float dt)
        {
            float rate = b.coolingAtRest + b.coolingPerSpeed * Mathf.Abs(speed);
            Temperature = b.ambientTemperature + (Temperature - b.ambientTemperature) * Mathf.Exp(-rate * dt);
        }

        /// <summary>A word for the HUD.</summary>
        public static string Describe(in BrakeSettings b, float temperature)
        {
            if (temperature < b.fadeStart * 0.6f)
                return "Cool";
            if (temperature < b.fadeStart)
                return "Warm";
            return Effectiveness(b, temperature) > 0.75f ? "Hot: fading" : "Badly faded";
        }
    }
}
