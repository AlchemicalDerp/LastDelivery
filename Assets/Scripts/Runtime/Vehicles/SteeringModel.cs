using UnityEngine;

namespace LastDelivery.Vehicles
{
    /// <summary>
    /// Unassisted steering: less lock and slower wheels at speed, so a heavy car is slow to turn when
    /// it's going fast. A light counter-steer assist catches the back end when it steps out, which keeps
    /// it playable on a keyboard.
    /// </summary>
    public static class SteeringModel
    {
        /// <summary>Most road-wheel lock allowed at a speed, degrees.</summary>
        public static float MaxLock(in SteeringSettings s, float speed)
        {
            float t = Mathf.Clamp01(Mathf.Abs(speed) / Mathf.Max(1f, s.highSpeedReference));
            return Mathf.Lerp(s.maxLock, s.highSpeedLock, t);
        }

        /// <summary>
        /// Moves the road-wheel angle toward the input at the steering rate.
        /// </summary>
        /// <param name="input">-1 full left to 1 full right.</param>
        /// <param name="assist">Extra angle from <see cref="CounterSteer"/>, degrees.</param>
        public static float Step(in SteeringSettings s, float current, float input, float speed, float dt, float assist = 0f)
        {
            input = Mathf.Clamp(input, -1f, 1f);
            float target = Mathf.Clamp(input * MaxLock(s, speed) + assist, -s.maxLock, s.maxLock);
            float t = Mathf.Clamp01(Mathf.Abs(speed) / Mathf.Max(1f, s.highSpeedReference));
            bool returning = Mathf.Abs(input) < 0.01f || Mathf.Abs(target) < Mathf.Abs(current) && Mathf.Sign(target) == Mathf.Sign(current);
            float rate = (returning ? s.returnRate : s.rate) * Mathf.Lerp(1f, s.rateAtSpeed, t);
            return Mathf.MoveTowards(current, target, rate * dt);
        }

        /// <summary>
        /// Counter-steer toward the direction of travel when the car slides, degrees.
        /// </summary>
        /// <param name="driftAngle">Angle from the car's heading to its velocity, degrees, positive to the right.</param>
        public static float CounterSteer(in SteeringSettings s, float driftAngle, float speed)
        {
            if (Mathf.Abs(speed) < 5f || Mathf.Abs(driftAngle) < 3f)
                return 0f;
            float beyond = driftAngle - Mathf.Sign(driftAngle) * 3f;
            return beyond * s.counterSteerAssist;
        }
    }

    /// <summary>One corner's spring and damper.</summary>
    public static class SuspensionModel
    {
        /// <summary>Bump stops are this many times stiffer than the spring.</summary>
        public const float BumpStopStiffness = 12f;

        /// <summary>Upward force at the wheel, N. Never pulls the car down.</summary>
        /// <param name="compression">How far the spring is compressed from full droop, m.</param>
        /// <param name="compressionSpeed">Positive while compressing, m/s.</param>
        public static float Force(in SuspensionSettings s, float compression, float compressionSpeed)
        {
            if (compression <= 0f)
                return 0f;
            float damping = compressionSpeed > 0f ? s.bumpDamping : s.reboundDamping;
            float force = s.springRate * compression + damping * compressionSpeed;
            if (compression > s.travel)
                force += s.springRate * BumpStopStiffness * (compression - s.travel);
            return Mathf.Max(0f, force);
        }

        /// <summary>The anti-roll bar's push on the more compressed side (the other side gets the opposite).</summary>
        public static float AntiRoll(in SuspensionSettings s, float compressionThisSide, float compressionOtherSide) =>
            s.antiRoll * (compressionThisSide - compressionOtherSide);
    }
}
