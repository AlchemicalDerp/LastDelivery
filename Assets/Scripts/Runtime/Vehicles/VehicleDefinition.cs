using UnityEngine;

namespace LastDelivery.Vehicles
{
    /// <summary>
    /// One vehicle model's handling data. Makes are fictional. Tuning parts and damage are applied on
    /// top of it at runtime (<see cref="VehicleSpec"/>); the asset itself never changes in play.
    /// </summary>
    [CreateAssetMenu(menuName = "Last Delivery/Vehicle Definition", fileName = "Vehicle")]
    public sealed class VehicleDefinition : ScriptableObject
    {
        [Tooltip("Bumped by the data builder when its defaults change, so stale assets are rewritten.")]
        public int dataVersion;
        public string id = "vehicle";
        [Tooltip("Fictional make, e.g. Marlowe.")]
        public string make = "Marlowe";
        public string model = "Six";
        public int year = 1946;
        public string bodyStyle = "Four-door sedan";

        public BodySettings body = BodySettings.Default;
        public EngineSettings engine = EngineSettings.Default;
        public GearboxSettings gearbox = GearboxSettings.Default;
        public BrakeSettings brakes = BrakeSettings.Default;
        public SteeringSettings steering = SteeringSettings.Default;
        public SuspensionSettings suspension = SuspensionSettings.Default;
        public TireSettings tires = TireSettings.Default;
        public DamageSettings damage = DamageSettings.Default;

        public string DisplayName => $"{year} {make} {model}";

        public VehicleSpec ToSpec() => new VehicleSpec
        {
            body = body,
            engine = engine,
            gearbox = gearbox,
            brakes = brakes,
            steering = steering,
            suspension = suspension,
            tires = tires,
            damage = damage,
            torqueScale = 1f,
            wetGripScale = 1f,
        };
    }

    /// <summary>The settings a vehicle actually drives with: its definition plus tuning parts.</summary>
    public struct VehicleSpec
    {
        public BodySettings body;
        public EngineSettings engine;
        public GearboxSettings gearbox;
        public BrakeSettings brakes;
        public SteeringSettings steering;
        public SuspensionSettings suspension;
        public TireSettings tires;
        public DamageSettings damage;
        /// <summary>Multiplies engine torque: tuning parts raise it.</summary>
        public float torqueScale;
        /// <summary>Extra grip in the wet on top of <see cref="TireSettings.wetGrip"/> (tuning).</summary>
        public float wetGripScale;

        public static VehicleSpec Default => new VehicleSpec
        {
            body = BodySettings.Default,
            engine = EngineSettings.Default,
            gearbox = GearboxSettings.Default,
            brakes = BrakeSettings.Default,
            steering = SteeringSettings.Default,
            suspension = SuspensionSettings.Default,
            tires = TireSettings.Default,
            damage = DamageSettings.Default,
            torqueScale = 1f,
            wetGripScale = 1f,
        };
    }
}
