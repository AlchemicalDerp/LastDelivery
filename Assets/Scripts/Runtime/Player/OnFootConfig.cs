using LastDelivery.CameraRig;
using UnityEngine;

namespace LastDelivery.Player
{
    /// <summary>Tuning for Enzo on foot. Lives under Assets/Data so it can be tuned without code.</summary>
    [CreateAssetMenu(menuName = "Last Delivery/On Foot Config", fileName = "OnFootConfig")]
    public sealed class OnFootConfig : ScriptableObject
    {
        public LocomotionSettings locomotion = LocomotionSettings.Default;
        public LookSettings look = LookSettings.Default;

        [Tooltip("Look sensitivity multiplier while aiming.")]
        [Range(0.1f, 1f)] public float aimSensitivityScale = 0.6f;

        [Tooltip("Gravity in m/s².")]
        public float gravity = 20f;
    }
}
