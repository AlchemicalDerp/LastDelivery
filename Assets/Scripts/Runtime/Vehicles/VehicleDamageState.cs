using UnityEngine;

namespace LastDelivery.Vehicles
{
    /// <summary>
    /// The mechanical state of a damaged car: engine and radiator health, coolant, and flat tyres.
    /// A holed radiator leaks coolant and steams; run dry, the engine overheats and starts to fail,
    /// misfiring, then losing power, then stopping. Cars can be shot to a stop but don't explode.
    /// </summary>
    public sealed class VehicleDamageState
    {
        public const int WheelCount = 4;

        public float EngineHealth { get; private set; }
        public float RadiatorHealth { get; private set; }
        /// <summary>Share of a full cooling system left, 0–1.</summary>
        public float Coolant { get; private set; } = 1f;
        public bool EngineDead => EngineHealth <= 0f;

        readonly DamageSettings settings;
        readonly bool[] flat = new bool[WheelCount];

        public VehicleDamageState(DamageSettings damageSettings)
        {
            settings = damageSettings;
            EngineHealth = settings.engineHealth;
            RadiatorHealth = settings.radiatorHealth;
        }

        public float EngineFraction => settings.engineHealth > 0f ? EngineHealth / settings.engineHealth : 0f;
        public float RadiatorFraction => settings.radiatorHealth > 0f ? RadiatorHealth / settings.radiatorHealth : 0f;
        public bool IsLeaking => RadiatorFraction < 0.999f && Coolant > 0f;
        public bool IsOverheating => Coolant < 0.25f && !EngineDead;

        public bool IsFlat(int wheel) => wheel >= 0 && wheel < WheelCount && flat[wheel];
        public int FlatCount
        {
            get
            {
                int n = 0;
                foreach (bool f in flat)
                    if (f) n++;
                return n;
            }
        }

        public void DamageEngine(float amount) => EngineHealth = Mathf.Max(0f, EngineHealth - Mathf.Max(0f, amount));
        public void DamageRadiator(float amount) => RadiatorHealth = Mathf.Max(0f, RadiatorHealth - Mathf.Max(0f, amount));

        /// <summary>A bullet or a hard knock flattens a bias-ply tyre outright.</summary>
        public bool Puncture(int wheel)
        {
            if (wheel < 0 || wheel >= WheelCount || flat[wheel])
                return false;
            flat[wheel] = true;
            return true;
        }

        /// <summary>Coolant lost per second at the radiator's current state.</summary>
        public float LeakRate => settings.coolantLeakRate * (1f - RadiatorFraction);

        /// <summary>Advances leaks and overheating.</summary>
        /// <param name="engineLoad">0 idling to 1 flat out: a hot engine fails faster under load.</param>
        public void Tick(float dt, bool engineRunning, float engineLoad)
        {
            Coolant = Mathf.Max(0f, Coolant - LeakRate * dt);
            if (engineRunning && IsOverheating)
            {
                float dryness = 1f - Coolant / 0.25f;
                DamageEngine(settings.overheatDamage * (0.3f + Mathf.Clamp01(engineLoad)) * dryness * dt);
            }
        }

        /// <summary>Share of full power the engine makes: falls with damage, zero when dead.</summary>
        public float PowerFactor
        {
            get
            {
                if (EngineDead)
                    return 0f;
                float h = EngineFraction;
                return h >= 0.5f ? Mathf.Lerp(0.8f, 1f, (h - 0.5f) / 0.5f) : Mathf.Lerp(0.35f, 0.8f, h / 0.5f);
            }
        }

        /// <summary>Misfires per second: none above half health, rising as the engine fails.</summary>
        public float MisfireRate => EngineDead ? 0f : Mathf.Max(0f, 0.5f - EngineFraction) * 6f;

        /// <summary>0–1 steam from the radiator: any leak shows, more as it empties or boils.</summary>
        public float SteamAmount
        {
            get
            {
                if (EngineDead && Coolant <= 0f)
                    return 0.15f;
                float leak = IsLeaking ? 0.3f + 0.7f * (1f - RadiatorFraction) : 0f;
                return Mathf.Clamp01(leak + (IsOverheating ? 0.4f : 0f));
            }
        }

        /// <summary>0–1 dark smoke from a failing engine.</summary>
        public float SmokeAmount => EngineDead ? 0.6f : Mathf.Clamp01((0.35f - EngineFraction) / 0.35f);
    }
}
