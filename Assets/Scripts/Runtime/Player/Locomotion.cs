using System;
using UnityEngine;

namespace LastDelivery.Player
{
    [Serializable]
    public struct LocomotionSettings
    {
        [Tooltip("Speed in m/s at full stick with no sprint. Keyboard always gives full input.")]
        public float runSpeed;
        [Tooltip("Speed in m/s while sprinting.")]
        public float sprintSpeed;
        [Tooltip("Speed in m/s while aiming; aiming slows Enzo to a walk.")]
        public float aimSpeed;
        [Tooltip("How fast speed builds, in m/s per second.")]
        public float acceleration;
        [Tooltip("How fast speed drops when input is released, in m/s per second.")]
        public float deceleration;
        [Tooltip("How fast the body turns toward the movement direction, in degrees per second.")]
        public float turnSpeed;

        public static LocomotionSettings Default => new LocomotionSettings
        {
            runSpeed = 3.6f,
            sprintSpeed = 6.0f,
            aimSpeed = 1.6f,
            acceleration = 12f,
            deceleration = 16f,
            turnSpeed = 600f,
        };
    }

    /// <summary>
    /// Camera-relative movement rules for Enzo on foot, kept apart from the CharacterController
    /// so they can be tested in edit mode.
    /// </summary>
    public static class Locomotion
    {
        /// <summary>World-space horizontal velocity the input asks for.</summary>
        /// <param name="input">Move input; diagonals are clamped so they aren't faster.</param>
        /// <param name="cameraYaw">Camera yaw in degrees; forward input moves away from the camera.</param>
        public static Vector3 DesiredVelocity(Vector2 input, float cameraYaw, bool sprint, bool aiming,
            in LocomotionSettings settings)
        {
            input = Vector2.ClampMagnitude(input, 1f);
            if (input.sqrMagnitude < 1e-6f)
                return Vector3.zero;

            float topSpeed = aiming ? settings.aimSpeed : sprint ? settings.sprintSpeed : settings.runSpeed;
            Vector3 direction = Quaternion.Euler(0f, cameraYaw, 0f) * new Vector3(input.x, 0f, input.y);
            return direction * topSpeed;
        }

        /// <summary>Moves the current velocity toward the desired one within the acceleration limits.</summary>
        public static Vector3 Accelerate(Vector3 current, Vector3 desired, float deltaTime, in LocomotionSettings settings)
        {
            current.y = 0f;
            desired.y = 0f;
            bool speedingUp = desired.sqrMagnitude >= current.sqrMagnitude;
            float rate = speedingUp ? settings.acceleration : settings.deceleration;
            return Vector3.MoveTowards(current, desired, rate * deltaTime);
        }

        /// <summary>
        /// The yaw the body should face: the camera's yaw while aiming, the movement direction
        /// otherwise, and no change when standing still.
        /// </summary>
        public static float FacingYaw(float currentYaw, Vector3 velocity, bool aiming, float cameraYaw,
            float deltaTime, in LocomotionSettings settings)
        {
            float target;
            if (aiming)
                target = cameraYaw;
            else if (new Vector2(velocity.x, velocity.z).sqrMagnitude > 0.01f)
                target = Mathf.Atan2(velocity.x, velocity.z) * Mathf.Rad2Deg;
            else
                return currentYaw;

            return Mathf.MoveTowardsAngle(currentYaw, target, settings.turnSpeed * deltaTime);
        }
    }
}
