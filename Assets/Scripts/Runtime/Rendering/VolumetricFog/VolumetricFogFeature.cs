using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace LastDelivery.Rendering
{
    /// <summary>
    /// Ray-marched volumetric fog lit by the main light (with its shadows) and by every point and
    /// spot light in the Forward+ light clusters, so street lamps and headlights throw visible cones.
    /// URP 17.7 has no supported volumetric fog, so this fills the gap.
    ///
    /// Passes: march at reduced resolution, a depth-aware blur, then a depth-aware upsample that
    /// composites the fog over the scene before transparents (so rain renders on top).
    /// Look settings come from <see cref="VolumetricFogVolume"/>; cost settings live on the renderer,
    /// so the Normal and Low presets can differ.
    /// </summary>
    [DisallowMultipleRendererFeature("LD Volumetric Fog")]
    [Tooltip("Ray-marched volumetric fog lit by the main light and Forward+ point and spot lights.")]
    public sealed class VolumetricFogFeature : ScriptableRendererFeature
    {
        [Serializable]
        public sealed class FogQuality
        {
            [Tooltip("The fog is marched at screen size divided by this.")]
            [Range(1, 4)] public int resolutionDivisor = 2;

            [Tooltip("Samples along each ray.")]
            [Range(4, 128)] public int stepCount = 40;

            [Tooltip("Depth-aware blur that hides the per-pixel sample jitter.")]
            public bool blur = true;
        }

        [SerializeField] Shader shader;
        [SerializeField] FogQuality quality = new FogQuality();
        [SerializeField] RenderPassEvent injectionPoint = RenderPassEvent.BeforeRenderingTransparents;

        Material material;
        VolumetricFogPass pass;

        public Shader Shader
        {
            get => shader;
            set => shader = value;
        }

        public FogQuality Quality => quality;

        public override void Create()
        {
            pass = new VolumetricFogPass { renderPassEvent = injectionPoint };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var stack = VolumeManager.instance.stack;
            var settings = stack?.GetComponent<VolumetricFogVolume>();
            if (settings == null || !settings.IsActive() || shader == null)
                return;

            if (material == null)
                material = CoreUtils.CreateEngineMaterial(shader);

            pass.Setup(material, quality, settings);
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(material);
            material = null;
        }

        sealed class VolumetricFogPass : ScriptableRenderPass
        {
            const int RaymarchPass = 0;
            const int BlurHorizontalPass = 1;
            const int BlurVerticalPass = 2;
            const int CompositePass = 3;

            static readonly int Params0Id = Shader.PropertyToID("_LDFogParams0");
            static readonly int Params1Id = Shader.PropertyToID("_LDFogParams1");
            static readonly int Params2Id = Shader.PropertyToID("_LDFogParams2");
            static readonly int AlbedoId = Shader.PropertyToID("_LDFogAlbedo");
            static readonly int AmbientId = Shader.PropertyToID("_LDFogAmbient");
            static readonly int WindId = Shader.PropertyToID("_LDFogWind");
            static readonly int TexSizeId = Shader.PropertyToID("_LDFogTexSize");
            static readonly int FogTexId = Shader.PropertyToID("_LDFogTex");

            static readonly Vector4 FullScale = new Vector4(1f, 1f, 0f, 0f);

            Material material;
            FogQuality quality;
            FogConstants constants;

            struct FogConstants
            {
                public Vector4 params0, params1, params2, albedo, ambient, wind, texSize;
            }

            sealed class RaymarchData
            {
                public Material material;
                public FogConstants constants;
            }

            sealed class BlurData
            {
                public Material material;
                public TextureHandle source;
                public int pass;
            }

            sealed class CompositeData
            {
                public Material material;
                public TextureHandle source;
                public TextureHandle fog;
            }

            public VolumetricFogPass()
            {
                profilingSampler = new ProfilingSampler("LD Volumetric Fog");
                requiresIntermediateTexture = true;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public void Setup(Material fogMaterial, FogQuality fogQuality, VolumetricFogVolume settings)
            {
                material = fogMaterial;
                quality = fogQuality;
                constants.params0 = new Vector4(settings.density.value, settings.baseHeight.value,
                    settings.heightFalloff.value, settings.maxDistance.value);
                constants.params1 = new Vector4(settings.anisotropy.value, settings.mainLightStrength.value,
                    settings.additionalLightsStrength.value, settings.noiseStrength.value);
                constants.params2 = new Vector4(settings.noiseScale.value, quality.stepCount,
                    Application.isPlaying ? Time.time : Time.realtimeSinceStartup, 0f);
                constants.albedo = settings.albedo.value.linear;
                constants.ambient = settings.ambient.value.linear;
                constants.wind = settings.wind.value;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                var cameraData = frameData.Get<UniversalCameraData>();

                if (cameraData.cameraType == CameraType.Preview || cameraData.cameraType == CameraType.Reflection)
                    return;
                if (resources.isActiveTargetBackBuffer || !resources.cameraDepthTexture.IsValid())
                    return;

                TextureHandle cameraColor = resources.activeColorTexture;
                TextureHandle depth = resources.cameraDepthTexture;
                TextureDesc colorDesc = renderGraph.GetTextureDesc(cameraColor);

                int divisor = Mathf.Clamp(quality.resolutionDivisor, 1, 4);
                int width = Mathf.Max(1, colorDesc.width / divisor);
                int height = Mathf.Max(1, colorDesc.height / divisor);
                constants.texSize = new Vector4(width, height, 1f / width, 1f / height);

                var fogDesc = new TextureDesc(width, height)
                {
                    name = "LD_FogScatter",
                    format = GraphicsFormat.R16G16B16A16_SFloat,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    clearBuffer = false,
                };
                TextureHandle fog = renderGraph.CreateTexture(fogDesc);

                using (var builder = renderGraph.AddRasterRenderPass<RaymarchData>("LD Fog Raymarch", out var data,
                           profilingSampler))
                {
                    data.material = material;
                    data.constants = constants;
                    builder.UseTexture(depth);
                    // Main and additional light shadow maps and the Forward+ light lists are globals.
                    builder.UseAllGlobalTextures(true);
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderAttachment(fog, 0, AccessFlags.WriteAll);
                    builder.SetRenderFunc(static (RaymarchData d, RasterGraphContext ctx) =>
                    {
                        var cmd = ctx.cmd;
                        cmd.SetGlobalVector(Params0Id, d.constants.params0);
                        cmd.SetGlobalVector(Params1Id, d.constants.params1);
                        cmd.SetGlobalVector(Params2Id, d.constants.params2);
                        cmd.SetGlobalVector(AlbedoId, d.constants.albedo);
                        cmd.SetGlobalVector(AmbientId, d.constants.ambient);
                        cmd.SetGlobalVector(WindId, d.constants.wind);
                        cmd.SetGlobalVector(TexSizeId, d.constants.texSize);
                        Blitter.BlitTexture(cmd, FullScale, d.material, RaymarchPass);
                    });
                }

                if (quality.blur)
                {
                    fogDesc.name = "LD_FogScatterBlur";
                    TextureHandle blurred = renderGraph.CreateTexture(fogDesc);
                    AddBlur(renderGraph, "LD Fog Blur H", fog, blurred, depth, BlurHorizontalPass);
                    AddBlur(renderGraph, "LD Fog Blur V", blurred, fog, depth, BlurVerticalPass);
                }

                TextureDesc compositeDesc = colorDesc;
                compositeDesc.name = "CameraColor-LDFog";
                compositeDesc.clearBuffer = false;
                TextureHandle composited = renderGraph.CreateTexture(compositeDesc);

                using (var builder = renderGraph.AddRasterRenderPass<CompositeData>("LD Fog Composite", out var data,
                           profilingSampler))
                {
                    data.material = material;
                    data.source = cameraColor;
                    data.fog = fog;
                    builder.UseTexture(cameraColor);
                    builder.UseTexture(fog);
                    builder.UseTexture(depth);
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderAttachment(composited, 0, AccessFlags.WriteAll);
                    builder.SetRenderFunc(static (CompositeData d, RasterGraphContext ctx) =>
                    {
                        ctx.cmd.SetGlobalTexture(FogTexId, d.fog);
                        Blitter.BlitTexture(ctx.cmd, d.source, FullScale, d.material, CompositePass);
                    });
                }

                resources.cameraColor = composited;
            }

            void AddBlur(RenderGraph renderGraph, string name, TextureHandle source, TextureHandle destination,
                TextureHandle depth, int shaderPass)
            {
                using var builder = renderGraph.AddRasterRenderPass<BlurData>(name, out var data, profilingSampler);
                data.material = material;
                data.source = source;
                data.pass = shaderPass;
                builder.UseTexture(source);
                builder.UseTexture(depth);
                builder.SetRenderAttachment(destination, 0, AccessFlags.WriteAll);
                builder.SetRenderFunc(static (BlurData d, RasterGraphContext ctx) =>
                    Blitter.BlitTexture(ctx.cmd, d.source, FullScale, d.material, d.pass));
            }
        }
    }
}
