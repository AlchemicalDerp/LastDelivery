using System;
using UnityEngine;

namespace LastDelivery.Combat
{
    /// <summary>How a shot is being taken; decides the spread.</summary>
    public enum ShotStance
    {
        Hip,
        Aimed,
        BlindFire,
    }

    /// <summary>
    /// The live state of one carried weapon: rounds loaded and in reserve, fire-rate cooldown,
    /// spread bloom and reload progress. Plain C# so the rules can be tested in edit mode.
    /// </summary>
    public sealed class WeaponState
    {
        public WeaponDefinition Definition { get; }
        public int Loaded { get; private set; }
        public int Reserve { get; private set; }
        public float BloomDeg { get; private set; }
        public bool IsReloading { get; private set; }
        /// <summary>Infinite reserve: used by enemies, who don't track ammo pickups.</summary>
        public bool InfiniteReserve { get; set; }

        float cooldown;
        float reloadTimer;
        float reloadTotal;
        float reloadElapsed;

        public WeaponState(WeaponDefinition definition, int loaded, int reserve)
        {
            Definition = definition ? definition : throw new ArgumentNullException(nameof(definition));
            Loaded = Mathf.Clamp(loaded, 0, definition.magazineSize);
            Reserve = Mathf.Max(0, reserve);
        }

        public static WeaponState Full(WeaponDefinition definition) =>
            new WeaponState(definition, definition.magazineSize, definition.startingReserve);

        public bool CanFire => !IsReloading && Loaded > 0 && cooldown <= 0f;
        public bool IsEmpty => Loaded == 0;
        bool HasReserve => InfiniteReserve || Reserve > 0;
        public bool CanReload => !IsReloading && Loaded < Definition.magazineSize && HasReserve;

        /// <summary>0..1 through the current reload, for the HUD.</summary>
        public float ReloadProgress => IsReloading && reloadTotal > 0f ? Mathf.Clamp01(reloadElapsed / reloadTotal) : 0f;

        /// <summary>Fires one round if possible. A single-round reload with rounds in the gun is cut short.</summary>
        public bool TryFire()
        {
            if (IsReloading && Definition.reloadStyle == ReloadStyle.SingleRounds && Loaded > 0)
                CancelReload();
            if (!CanFire)
                return false;
            Loaded--;
            cooldown = Definition.SecondsPerShot;
            BloomDeg = Mathf.Min(BloomDeg + Definition.bloomPerShotDeg, Definition.maxBloomDeg);
            return true;
        }

        public bool StartReload()
        {
            if (!CanReload)
                return false;
            IsReloading = true;
            reloadElapsed = 0f;
            if (Definition.reloadStyle == ReloadStyle.Magazine)
            {
                reloadTimer = Definition.reloadTime;
                reloadTotal = Definition.reloadTime;
            }
            else
            {
                int toLoad = Mathf.Min(Definition.magazineSize - Loaded, InfiniteReserve ? int.MaxValue : Reserve);
                reloadTimer = Definition.reloadTime + Definition.reloadPerRoundTime;
                reloadTotal = Definition.reloadTime + Definition.reloadPerRoundTime * toLoad;
            }
            return true;
        }

        public void CancelReload()
        {
            IsReloading = false;
            reloadTimer = 0f;
        }

        public void AddReserve(int rounds) =>
            Reserve = Mathf.Min(Reserve + Mathf.Max(0, rounds), Mathf.Max(Definition.maxReserve, Reserve));

        public void Tick(float deltaTime)
        {
            cooldown = Mathf.Max(0f, cooldown - deltaTime);
            BloomDeg = Mathf.Max(0f, BloomDeg - Definition.bloomRecoveryDegPerSec * deltaTime);
            if (!IsReloading)
                return;

            reloadElapsed += deltaTime;
            reloadTimer -= deltaTime;
            while (IsReloading && reloadTimer <= 0f)
            {
                if (Definition.reloadStyle == ReloadStyle.Magazine)
                {
                    int take = Mathf.Min(Definition.magazineSize - Loaded, InfiniteReserve ? int.MaxValue : Reserve);
                    Loaded += take;
                    if (!InfiniteReserve)
                        Reserve -= take;
                    IsReloading = false;
                }
                else
                {
                    Loaded++;
                    if (!InfiniteReserve)
                        Reserve--;
                    if (Loaded >= Definition.magazineSize || !HasReserve)
                        IsReloading = false;
                    else
                        reloadTimer += Definition.reloadPerRoundTime;
                }
            }
        }

        /// <summary>Current cone half-angle in degrees for a shot taken this way.</summary>
        public float SpreadDeg(ShotStance stance, bool moving)
        {
            float baseSpread = stance switch
            {
                ShotStance.Aimed => Definition.aimSpreadDeg,
                ShotStance.BlindFire => Definition.blindFireSpreadDeg,
                _ => Definition.hipSpreadDeg,
            };
            float spread = baseSpread + BloomDeg;
            return moving ? spread * Definition.movingSpreadMultiplier : spread;
        }
    }
}
