using LastDelivery.Core;
using UnityEngine;

namespace LastDelivery.Weather
{
    /// <summary>
    /// Keeps the rain emitters around the active camera and scales them with rain intensity and the
    /// quality preset. Streaks fall from a box above and slightly ahead of the camera; splashes are
    /// spawned on the ground under it. Particles simulate in world space, so moving the emitters
    /// doesn't drag existing drops along.
    /// </summary>
    public sealed class RainController : MonoBehaviour
    {
        public static readonly int WetnessId = Shader.PropertyToID("_LD_Wetness");

        [SerializeField] ParticleSystem streaks;
        [SerializeField] ParticleSystem splashes;
        [SerializeField, Range(0f, 1f)] float intensity = 1f;

        [Header("Emission at full intensity")]
        [SerializeField] float streakRate = 9000f;
        [SerializeField] float splashRate = 1600f;
        [Tooltip("Multiplier on both rates under the Low preset.")]
        [SerializeField, Range(0.1f, 1f)] float lowPresetScale = 0.4f;

        [Header("Placement")]
        [SerializeField] float streakHeight = 12f;
        [Tooltip("How far ahead of the camera to centre the emitters, so more rain falls in view.")]
        [SerializeField] float leadDistance = 6f;
        [SerializeField] LayerMask groundMask = ~0;

        Camera cachedCamera;

        public float Intensity
        {
            get => intensity;
            set => intensity = Mathf.Clamp01(value);
        }

        /// <summary>Emission rate for a full-intensity base rate, given intensity and preset.</summary>
        public static float ScaledRate(float baseRate, float intensity, bool lowPreset, float lowPresetScale) =>
            baseRate * Mathf.Clamp01(intensity) * (lowPreset ? lowPresetScale : 1f);

        void LateUpdate()
        {
            if (cachedCamera == null || !cachedCamera.isActiveAndEnabled)
                cachedCamera = Camera.main;
            if (cachedCamera == null)
                return;

            Transform cam = cachedCamera.transform;
            Vector3 forward = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
            forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
            Vector3 centre = cam.position + forward * leadDistance;

            bool low = QualityPresets.IsLow;

            if (streaks != null)
            {
                streaks.transform.position = centre + Vector3.up * streakHeight;
                var emission = streaks.emission;
                emission.rateOverTime = ScaledRate(streakRate, intensity, low, lowPresetScale);
            }

            if (splashes != null)
            {
                float groundY = cam.position.y - 1.7f;
                if (Physics.Raycast(centre + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 30f, groundMask,
                        QueryTriggerInteraction.Ignore))
                    groundY = hit.point.y;
                splashes.transform.position = new Vector3(centre.x, groundY + 0.02f, centre.z);
                var emission = splashes.emission;
                emission.rateOverTime = ScaledRate(splashRate, intensity, low, lowPresetScale);
            }

            Shader.SetGlobalFloat(WetnessId, intensity);
            WeatherState.Wetness = intensity;
        }
    }
}
