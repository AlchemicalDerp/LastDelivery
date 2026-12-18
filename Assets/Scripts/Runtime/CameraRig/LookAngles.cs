using System;
using UnityEngine;

namespace LastDelivery.CameraRig
{
    /// <summary>Tuning for turning the view with a mouse or a stick.</summary>
    [Serializable]
    public struct LookSettings
    {
        [Tooltip("Degrees turned per pixel of mouse movement.")]
        public float mouseDegreesPerPixel;
        [Tooltip("Degrees per second at full stick deflection, left and right.")]
        public float stickYawSpeed;
        [Tooltip("Degrees per second at full stick deflection, up and down.")]
        public float stickPitchSpeed;
        [Tooltip("Lowest pitch in degrees (looking up is negative).")]
        public float minPitch;
        [Tooltip("Highest pitch in degrees (looking down is positive).")]
        public float maxPitch;
        public bool invertY;

        public static LookSettings Default => new LookSettings
        {
            mouseDegreesPerPixel = 0.08f,
            stickYawSpeed = 200f,
            stickPitchSpeed = 130f,
            minPitch = -60f,
            maxPitch = 70f,
            invertY = false,
        };
    }

    /// <summary>
    /// Yaw and pitch of the player's view. Plain data so the turning rules can be tested
    /// without a scene: mouse delta is per frame, stick deflection is per second.
    /// </summary>
    [Serializable]
    public struct LookAngles
    {
        public float Yaw;
        public float Pitch;

        public LookAngles(float yaw, float pitch)
        {
            Yaw = yaw;
            Pitch = pitch;
        }

        public Quaternion Rotation => Quaternion.Euler(Pitch, Yaw, 0f);

        /// <param name="mouseDelta">Mouse movement this frame, in pixels.</param>
        /// <param name="stick">Stick deflection, -1 to 1 on each axis.</param>
        /// <param name="deltaTime">Frame time in seconds; scales the stick only.</param>
        /// <param name="sensitivityScale">Extra multiplier, for example a lower value while aiming.</param>
        public LookAngles Apply(Vector2 mouseDelta, Vector2 stick, float deltaTime, in LookSettings settings,
            float sensitivityScale = 1f)
        {
            float ySign = settings.invertY ? 1f : -1f;
            float yaw = Yaw
                + mouseDelta.x * settings.mouseDegreesPerPixel * sensitivityScale
                + stick.x * settings.stickYawSpeed * sensitivityScale * deltaTime;
            float pitch = Pitch
                + ySign * mouseDelta.y * settings.mouseDegreesPerPixel * sensitivityScale
                + ySign * stick.y * settings.stickPitchSpeed * sensitivityScale * deltaTime;

            return new LookAngles(WrapYaw(yaw), Mathf.Clamp(pitch, settings.minPitch, settings.maxPitch));
        }

        /// <summary>Keeps yaw in [0, 360) so it never drifts toward float precision limits.</summary>
        public static float WrapYaw(float yaw)
        {
            yaw %= 360f;
            return yaw < 0f ? yaw + 360f : yaw;
        }
    }
}
