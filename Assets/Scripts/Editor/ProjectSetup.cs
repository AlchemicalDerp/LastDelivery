using System;
using System.Linq;
using System.Reflection;
using LastDelivery.Core;
using LastDelivery.Player;
using LastDelivery.Rendering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static LastDelivery.EditorTools.EditorAssetUtil;

namespace LastDelivery.EditorTools
{
    /// <summary>
    /// Configures the project from code so every setting is reviewable in git: player settings,
    /// layers, the Normal and Low URP presets with their renderer features, quality levels, volume
    /// profiles and tuning assets. Safe to run again; it updates what exists.
    /// Batch: Unity.exe -batchmode -quit -projectPath . -executeMethod LastDelivery.EditorTools.ProjectSetup.ConfigureProject
    /// </summary>
    public static class ProjectSetup
    {
        public const string RenderingFolder = "Assets/Settings/Rendering";
        public const string NormalPipelinePath = RenderingFolder + "/URP_Normal.asset";
        public const string LowPipelinePath = RenderingFolder + "/URP_Low.asset";
        public const string NightRainProfilePath = RenderingFolder + "/Volume_NightRain.asset";
        public const string NoirGradeProfilePath = RenderingFolder + "/Volume_NoirGrade.asset";
        public const string DayProfilePath = RenderingFolder + "/Volume_Day.asset";
        public const string DaySkyPath = RenderingFolder + "/Sky_Day.mat";
        public const string FogShaderPath = "Assets/Scripts/Runtime/Rendering/VolumetricFog/VolumetricFog.shader";
        public const string OnFootConfigPath = "Assets/Data/Player/OnFootConfig.asset";

        public const int PlayerLayer = 8;
        public const int EnvironmentLayer = 9;
        public const int CharactersLayer = 10;
        public const int GlassLayer = 11;
        public const int VehiclesLayer = 12;
        /// <summary>Tyre hit boxes: shot at, never collided with.</summary>
        public const int VehiclePartsLayer = 13;
        /// <summary>Dead bodies: fall on the floor, furniture, cars and each other; never block people or bullets.</summary>
        public const int RagdollLayer = 14;
        public const long RagdollCollides = (1L << 0) | (1L << EnvironmentLayer) | (1L << VehiclesLayer) | (1L << RagdollLayer);
        /// <summary>100 Hz physics: the car's springs, bump stops and tyres want small steps.</summary>
        public const float FixedTimestep = 0.01f;
        /// <summary>Nav mesh agent radius: people squeeze between diner booths and counters.</summary>
        public const float AgentRadius = 0.3f;

        [MenuItem("Last Delivery/Setup/Configure Project")]
        public static void ConfigureProject()
        {
            ConfigurePlayerSettings();
            ConfigureLayers();

            var normal = CreateOrUpdatePipeline(NormalPipelinePath, low: false);
            var low = CreateOrUpdatePipeline(LowPipelinePath, low: true);
            ConfigureQualityLevels(normal, low);
            GraphicsSettings.defaultRenderPipeline = normal;

            CreateVolumeProfiles();
            var onFoot = LoadOrCreate<OnFootConfig>(OnFootConfigPath);
            if (onFoot.FillMissingDefaults())
                EditorUtility.SetDirty(onFoot);
            CombatData.EnsureAssets();
            VehicleData.EnsureAssets();
            HumanoidAnimator.Ensure();
            ConfigureNavigation();
            ConfigureTime();

            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Project configured: Normal and Low presets, volume profiles, data assets.");
        }

        static void ConfigurePlayerSettings()
        {
            PlayerSettings.companyName = "Last Delivery";
            PlayerSettings.productName = "Last Delivery";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.enableFrameTimingStats = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;

            // Input System only (1). 0 is the old Input Manager, 2 is both. Takes effect after an editor restart.
            var playerSettings = new SerializedObject(
                AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            playerSettings.FindProperty("activeInputHandler").intValue = 1;
            playerSettings.ApplyModifiedPropertiesWithoutUndo();

            EditorSettings.serializationMode = SerializationMode.ForceText;
            VersionControlSettings.mode = "Visible Meta Files";
        }

        static void ConfigureLayers()
        {
            var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tags.FindProperty("layers");
            layers.GetArrayElementAtIndex(PlayerLayer).stringValue = "Player";
            layers.GetArrayElementAtIndex(EnvironmentLayer).stringValue = "Environment";
            layers.GetArrayElementAtIndex(CharactersLayer).stringValue = "Characters";
            layers.GetArrayElementAtIndex(GlassLayer).stringValue = "Glass";
            layers.GetArrayElementAtIndex(VehiclesLayer).stringValue = "Vehicles";
            layers.GetArrayElementAtIndex(VehiclePartsLayer).stringValue = "VehicleParts";
            layers.GetArrayElementAtIndex(RagdollLayer).stringValue = "Ragdoll";
            tags.ApplyModifiedPropertiesWithoutUndo();

            // VehicleParts collides with nothing: raycasts still find it, the physics engine doesn't.
            var dynamics = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset")[0]);
            var matrix = dynamics.FindProperty("m_LayerCollisionMatrix");
            if (matrix != null && matrix.isArray && matrix.arraySize == 32)
            {
                for (int i = 0; i < 32; i++)
                {
                    var row = matrix.GetArrayElementAtIndex(i);
                    long bits = i == VehiclePartsLayer ? 0L : row.longValue & ~(1L << VehiclePartsLayer);
                    if (i == RagdollLayer)
                        bits = RagdollCollides;
                    else if (((RagdollCollides >> i) & 1L) != 0L)
                        bits |= 1L << RagdollLayer;
                    else
                        bits &= ~(1L << RagdollLayer);
                    row.longValue = bits & 0xFFFFFFFFL;
                }
                dynamics.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                Debug.LogWarning("[Setup] DynamicsManager layout changed; set the VehicleParts collisions by hand.");
            }
            for (int i = 0; i < 32; i++)
            {
                Physics.IgnoreLayerCollision(VehiclePartsLayer, i, true);
                Physics.IgnoreLayerCollision(RagdollLayer, i, ((RagdollCollides >> i) & 1L) == 0L);
            }
        }

        static void ConfigureTime()
        {
            // Stored as a rational (count / rate); 0.01 s is 1411200 / 141120000.
            var time = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TimeManager.asset")[0]);
            var step = time.GetIterator();
            bool found = false;
            while (step.Next(true))
            {
                if (step.name == "m_Count" && step.propertyPath.StartsWith("Fixed Timestep"))
                {
                    step.longValue = 1411200;
                    found = true;
                    break;
                }
            }
            time.ApplyModifiedPropertiesWithoutUndo();
            Time.fixedDeltaTime = FixedTimestep;
            if (!found)
                Debug.LogWarning("[Setup] TimeManager layout changed; set the fixed timestep through Time.fixedDeltaTime only.");
        }

        static void ConfigureNavigation()
        {
            var areas = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset")[0]);
            var settings = areas.FindProperty("m_Settings");
            if (settings == null || settings.arraySize == 0)
            {
                Debug.LogWarning("[Setup] NavMeshAreas has no agent settings; nav mesh radius left as is.");
                return;
            }
            var humanoid = settings.GetArrayElementAtIndex(0);
            humanoid.FindPropertyRelative("agentRadius").floatValue = AgentRadius;
            humanoid.FindPropertyRelative("agentHeight").floatValue = 1.8f;
            humanoid.FindPropertyRelative("agentClimb").floatValue = 0.3f;
            areas.ApplyModifiedPropertiesWithoutUndo();
        }

        static UniversalRenderPipelineAsset CreateOrUpdatePipeline(string path, bool low)
        {
            EnsureFolder(RenderingFolder);
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (asset == null)
            {
                // URP's own "Create > URP Asset (with Universal Renderer)" path: it fills in the
                // renderer's default resources, which a bare CreateInstance does not.
                var create = typeof(UniversalRenderPipelineAsset).GetMethod("CreateRendererAsset",
                    BindingFlags.NonPublic | BindingFlags.Static);
                if (create == null)
                    Fail("[Setup] URP's CreateRendererAsset method was not found; the URP version may have changed.");
                var rendererType = create.GetParameters()[1].ParameterType;
                var rendererData = (ScriptableRendererData)create.Invoke(null,
                    new[] { path, Enum.Parse(rendererType, "UniversalRenderer"), (object)true, "Renderer" });
                asset = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(asset, path);
            }

            var renderer = (UniversalRendererData)new SerializedObject(asset)
                .FindProperty("m_RendererDataList").GetArrayElementAtIndex(0).objectReferenceValue;

            // Pipeline settings. Normal targets 60 fps at 1080p on a mid-range PC,
            // Low targets 30 fps on integrated graphics.
            asset.supportsHDR = true;
            asset.msaaSampleCount = 1;
            asset.supportsCameraDepthTexture = true;
            asset.supportsCameraOpaqueTexture = false;
            asset.useSRPBatcher = true;
            asset.colorGradingMode = ColorGradingMode.HighDynamicRange;

            if (low)
            {
                asset.renderScale = 0.75f;
                asset.mainLightShadowmapResolution = 1024;
                asset.shadowDistance = 50f;
                asset.shadowCascadeCount = 2;
                asset.additionalLightsShadowmapResolution = 1024;
                asset.colorGradingLutSize = 16;
            }
            else
            {
                asset.renderScale = 1f;
                asset.mainLightShadowmapResolution = 2048;
                asset.shadowDistance = 120f;
                asset.shadowCascadeCount = 4;
                asset.additionalLightsShadowmapResolution = 4096;
                asset.colorGradingLutSize = 32;
            }

            var assetSettings = new SerializedObject(asset);
            // These have no public setters in URP 17.7, so they go through the serialized fields.
            assetSettings.FindProperty("m_MainLightRenderingMode").intValue = (int)LightRenderingMode.PerPixel;
            assetSettings.FindProperty("m_MainLightShadowsSupported").boolValue = true;
            assetSettings.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.PerPixel;
            assetSettings.FindProperty("m_AdditionalLightShadowsSupported").boolValue = !low;
            assetSettings.FindProperty("m_SoftShadowsSupported").boolValue = !low;
            assetSettings.FindProperty("m_ReflectionProbeBlending").boolValue = true;
            assetSettings.FindProperty("m_ReflectionProbeBoxProjection").boolValue = true;
            assetSettings.FindProperty("m_SoftShadowQuality").intValue = low ? 1 : 2; // Low : Medium

            // Upscaling. URP 6.7 picks the first supported upscaler in a priority list, and only when
            // the scaling mode is Upscaling. A new asset lists STP first; Low wants FSR 1, which is
            // cheap and runs on integrated graphics, with plain bilinear as the fallback.
            assetSettings.FindProperty("m_ScalingMode").intValue = low ? 1 : 0; // Upscaling : None
            var priority = assetSettings.FindProperty("m_UpscalerPriority");
            var upscalers = low
                ? new[] { ("amd.fsr1", "FidelityFX Super Resolution 1.0"), ("unity.auto", "Auto (Bilinear or Nearest-Neighbor)") }
                : new[] { ("unity.auto", "Auto (Bilinear or Nearest-Neighbor)") };
            priority.arraySize = upscalers.Length;
            for (int i = 0; i < upscalers.Length; i++)
            {
                var entry = priority.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("upscalerId").stringValue = upscalers[i].Item1;
                entry.FindPropertyRelative("upscalerName").stringValue = upscalers[i].Item2;
            }
            assetSettings.ApplyModifiedPropertiesWithoutUndo();

            // Renderer: Forward+ so dozens of street lights can light a pixel; depth copied after
            // opaques so the fog pass (before transparents) can read it.
            var rendererSettings = new SerializedObject(renderer);
            rendererSettings.FindProperty("m_RenderingMode").intValue = (int)RenderingMode.ForwardPlus;
            rendererSettings.FindProperty("m_CopyDepthMode").intValue = 0; // AfterOpaques
            rendererSettings.FindProperty("m_DepthPrimingMode").intValue = 0; // Disabled
            rendererSettings.ApplyModifiedPropertiesWithoutUndo();

            var fog = EnsureFeature<VolumetricFogFeature>(renderer, "LD Volumetric Fog");
            fog.Shader = AssetDatabase.LoadAssetAtPath<Shader>(FogShaderPath);
            if (fog.Shader == null)
                Fail($"[Setup] Fog shader not found at {FogShaderPath}.");
            fog.Quality.resolutionDivisor = low ? 4 : 2;
            fog.Quality.stepCount = low ? 14 : 40;
            fog.Quality.blur = true;
            EditorUtility.SetDirty(fog);

            if (low)
                RemoveFeature<ScreenSpaceReflectionRendererFeature>(renderer);
            else
                EnsureFeature<ScreenSpaceReflectionRendererFeature>(renderer, "Screen Space Reflection").afterOpaque = false;

            EditorUtility.SetDirty(renderer);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        static T EnsureFeature<T>(ScriptableRendererData renderer, string name) where T : ScriptableRendererFeature
        {
            var existing = renderer.rendererFeatures.OfType<T>().FirstOrDefault();
            if (existing != null)
                return existing;

            var feature = ScriptableObject.CreateInstance<T>();
            feature.name = name;
            AssetDatabase.AddObjectToAsset(feature, renderer);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);

            var so = new SerializedObject(renderer);
            var features = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            features.arraySize++;
            features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            so.ApplyModifiedPropertiesWithoutUndo();
            return feature;
        }

        static void RemoveFeature<T>(ScriptableRendererData renderer) where T : ScriptableRendererFeature
        {
            var so = new SerializedObject(renderer);
            var features = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            for (int i = features.arraySize - 1; i >= 0; i--)
            {
                if (features.GetArrayElementAtIndex(i).objectReferenceValue is not T feature)
                    continue;
                features.GetArrayElementAtIndex(i).objectReferenceValue = null;
                features.DeleteArrayElementAtIndex(i);
                map.DeleteArrayElementAtIndex(i);
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.RemoveObjectFromAsset(feature);
                UnityEngine.Object.DestroyImmediate(feature, allowDestroyingAssets: true);
            }
        }

        static void ConfigureQualityLevels(UniversalRenderPipelineAsset normal, UniversalRenderPipelineAsset low)
        {
            var quality = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var levels = quality.FindProperty("m_QualitySettings");
            levels.arraySize = 2;
            ConfigureLevel(levels.GetArrayElementAtIndex(0), QualityPresets.Normal, normal, lodBias: 1.5f, mipLimit: 0);
            ConfigureLevel(levels.GetArrayElementAtIndex(1), QualityPresets.Low, low, lodBias: 0.8f, mipLimit: 1);
            quality.FindProperty("m_CurrentQuality").intValue = 0;

            var perPlatform = quality.FindProperty("m_PerPlatformDefaultQuality");
            if (perPlatform != null)
                for (int i = 0; i < perPlatform.arraySize; i++)
                    perPlatform.GetArrayElementAtIndex(i).FindPropertyRelative("second").intValue = 0;

            quality.ApplyModifiedPropertiesWithoutUndo();
        }

        static void ConfigureLevel(SerializedProperty level, string name, RenderPipelineAsset pipeline, float lodBias, int mipLimit)
        {
            level.FindPropertyRelative("name").stringValue = name;
            level.FindPropertyRelative("customRenderPipeline").objectReferenceValue = pipeline;
            SetIfPresent(level, "vSyncCount", 1);
            SetIfPresent(level, "antiAliasing", 0);
            SetIfPresent(level, "realtimeReflectionProbes", 1);
            SetIfPresent(level, "globalTextureMipmapLimit", mipLimit);
            SetIfPresent(level, "anisotropicTextures", 1);
            var lod = level.FindPropertyRelative("lodBias");
            if (lod != null)
                lod.floatValue = lodBias;
        }

        static void SetIfPresent(SerializedProperty parent, string name, int value)
        {
            var property = parent.FindPropertyRelative(name);
            if (property == null)
                return;
            if (property.propertyType == SerializedPropertyType.Boolean)
                property.boolValue = value != 0;
            else
                property.intValue = value;
        }

        static void CreateVolumeProfiles()
        {
            var night = LoadOrCreate<VolumeProfile>(NightRainProfilePath);

            var tonemapping = GetOrAdd<Tonemapping>(night);
            tonemapping.mode.Override(TonemappingMode.ACES);

            var bloom = GetOrAdd<Bloom>(night);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.7f);
            bloom.scatter.Override(0.72f);

            var vignette = GetOrAdd<Vignette>(night);
            vignette.intensity.Override(0.28f);
            vignette.smoothness.Override(0.45f);

            var colour = GetOrAdd<ColorAdjustments>(night);
            colour.postExposure.Override(0.6f);
            colour.contrast.Override(12f);
            colour.saturation.Override(-12f);

            var whiteBalance = GetOrAdd<WhiteBalance>(night);
            whiteBalance.temperature.Override(-6f);

            var ssr = GetOrAdd<ScreenSpaceReflectionVolumeSettings>(night);
            ssr.mode.Override(ScreenSpaceReflectionVolumeSettings.ReflectionMode.OpaquesOnly);
            ssr.resolution.Override(ScreenSpaceReflectionVolumeSettings.Resolution.Half);
            ssr.reflectionStrength.Override(1f);
            ssr.minimumSmoothness.Override(0.35f);
            ssr.smoothnessFadeStart.Override(0.5f);
            ssr.maxRayLength.Override(60f);

            var fog = GetOrAdd<VolumetricFogVolume>(night);
            fog.density.Override(0.035f);
            fog.baseHeight.Override(0f);
            fog.heightFalloff.Override(0.05f);
            fog.maxDistance.Override(140f);
            fog.anisotropy.Override(0.65f);
            fog.albedo.Override(Color.white);
            fog.ambient.Override(new Color(0.010f, 0.013f, 0.020f));
            fog.mainLightStrength.Override(1f);
            fog.additionalLightsStrength.Override(1.2f);
            fog.noiseStrength.Override(0.45f);
            fog.noiseScale.Override(0.07f);
            fog.wind.Override(new Vector3(1.0f, 0f, 0.4f));

            EditorUtility.SetDirty(night);

            var noir = LoadOrCreate<VolumeProfile>(NoirGradeProfilePath);
            var grain = GetOrAdd<FilmGrain>(noir);
            grain.type.Override(FilmGrainLookup.Medium3);
            grain.intensity.Override(0.55f);
            grain.response.Override(0.7f);
            var noirColour = GetOrAdd<ColorAdjustments>(noir);
            noirColour.saturation.Override(-80f);
            noirColour.contrast.Override(18f);
            var noirVignette = GetOrAdd<Vignette>(noir);
            noirVignette.intensity.Override(0.4f);
            EditorUtility.SetDirty(noir);

            // Daylight (the vehicle track): no rain grade, a faint haze for depth, a little bloom
            // for chrome glints, and a slightly faded colour so it still reads as 1948.
            var day = LoadOrCreate<VolumeProfile>(DayProfilePath);
            GetOrAdd<Tonemapping>(day).mode.Override(TonemappingMode.ACES);
            var dayBloom = GetOrAdd<Bloom>(day);
            dayBloom.threshold.Override(1.2f);
            dayBloom.intensity.Override(0.25f);
            dayBloom.scatter.Override(0.6f);
            var dayVignette = GetOrAdd<Vignette>(day);
            dayVignette.intensity.Override(0.16f);
            dayVignette.smoothness.Override(0.45f);
            var dayColour = GetOrAdd<ColorAdjustments>(day);
            dayColour.postExposure.Override(0.2f);
            dayColour.contrast.Override(8f);
            dayColour.saturation.Override(-10f);
            GetOrAdd<WhiteBalance>(day).temperature.Override(4f);
            var daySsr = GetOrAdd<ScreenSpaceReflectionVolumeSettings>(day);
            daySsr.mode.Override(ScreenSpaceReflectionVolumeSettings.ReflectionMode.OpaquesOnly);
            daySsr.resolution.Override(ScreenSpaceReflectionVolumeSettings.Resolution.Half);
            daySsr.reflectionStrength.Override(1f);
            daySsr.minimumSmoothness.Override(0.35f);
            daySsr.smoothnessFadeStart.Override(0.5f);
            daySsr.maxRayLength.Override(60f);
            var haze = GetOrAdd<VolumetricFogVolume>(day);
            haze.density.Override(0.0025f);
            haze.baseHeight.Override(0f);
            haze.heightFalloff.Override(0.02f);
            haze.maxDistance.Override(300f);
            haze.anisotropy.Override(0.5f);
            haze.albedo.Override(Color.white);
            haze.ambient.Override(new Color(0.42f, 0.48f, 0.58f));
            haze.mainLightStrength.Override(0.6f);
            haze.additionalLightsStrength.Override(1f);
            haze.noiseStrength.Override(0.2f);
            haze.noiseScale.Override(0.05f);
            haze.wind.Override(new Vector3(1.0f, 0f, 0.4f));
            EditorUtility.SetDirty(day);

            var sky = AssetDatabase.LoadAssetAtPath<Material>(DaySkyPath);
            if (sky == null)
            {
                sky = new Material(Shader.Find("Skybox/Procedural"));
                AssetDatabase.CreateAsset(sky, DaySkyPath);
            }
            sky.SetFloat("_SunDisk", 2f); // high quality, and its keyword: a new material enables none
            sky.DisableKeyword("_SUNDISK_NONE");
            sky.DisableKeyword("_SUNDISK_SIMPLE");
            sky.EnableKeyword("_SUNDISK_HIGH_QUALITY");
            sky.SetFloat("_SunSize", 0.035f);
            sky.SetFloat("_SunSizeConvergence", 6f);
            sky.SetFloat("_AtmosphereThickness", 1.1f);
            sky.SetColor("_SkyTint", new Color(0.55f, 0.58f, 0.62f));
            sky.SetColor("_GroundColor", new Color(0.33f, 0.31f, 0.29f));
            sky.SetFloat("_Exposure", 1.1f);
            EditorUtility.SetDirty(sky);
        }
    }
}
