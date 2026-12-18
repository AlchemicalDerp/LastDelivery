using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LastDelivery.Rendering
{
    /// <summary>
    /// Volume settings for <see cref="VolumetricFogFeature"/>: how thick the fog is, how it thins
    /// with height, and how strongly it catches the moon and the street lights. Blend it per area
    /// with local volumes, like any other volume override.
    /// </summary>
    [Serializable, VolumeComponentMenu("Last Delivery/Volumetric Fog")]
    [SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    public sealed class VolumetricFogVolume : VolumeComponent
    {
        [Tooltip("Extinction per metre at street level. 0 turns the fog off; 0.03 gives roughly 100 m visibility.")]
        public ClampedFloatParameter density = new ClampedFloatParameter(0f, 0f, 0.3f);

        [Tooltip("World height (m) below which the fog is at full density.")]
        public FloatParameter baseHeight = new FloatParameter(0f);

        [Tooltip("How fast density falls off above the base height, per metre.")]
        public MinFloatParameter heightFalloff = new MinFloatParameter(0.06f, 0f);

        [Tooltip("Fog is computed up to this distance (m); beyond it, only what's already been accumulated shows.")]
        public MinFloatParameter maxDistance = new MinFloatParameter(120f, 5f);

        [Tooltip("Forward scattering. Higher values make halos around lights you look toward.")]
        public ClampedFloatParameter anisotropy = new ClampedFloatParameter(0.6f, -0.9f, 0.95f);

        [Tooltip("Tint of light scattered by the fog.")]
        public ColorParameter albedo = new ColorParameter(Color.white, false, false, true);

        [Tooltip("Light the fog gives off with no lamp nearby (sky and city glow).")]
        public ColorParameter ambient = new ColorParameter(new Color(0.012f, 0.015f, 0.022f), true, false, true);

        [Tooltip("Multiplier for the main directional light (the moon).")]
        public MinFloatParameter mainLightStrength = new MinFloatParameter(1f, 0f);

        [Tooltip("Multiplier for street lamps, headlights and other point and spot lights.")]
        public MinFloatParameter additionalLightsStrength = new MinFloatParameter(1f, 0f);

        [Tooltip("How patchy the fog is. 0 is perfectly even.")]
        public ClampedFloatParameter noiseStrength = new ClampedFloatParameter(0.5f, 0f, 1f);

        [Tooltip("Size of fog patches: noise frequency per metre.")]
        public MinFloatParameter noiseScale = new MinFloatParameter(0.08f, 0f);

        [Tooltip("Drift of the fog patches in m/s.")]
        public Vector3Parameter wind = new Vector3Parameter(new Vector3(1.2f, 0f, 0.5f));

        public bool IsActive() => active && density.value > 0f;
    }
}
