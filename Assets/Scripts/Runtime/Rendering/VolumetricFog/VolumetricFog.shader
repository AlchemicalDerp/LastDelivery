// Volumetric fog for VolumetricFogFeature.
// Pass 0 marches view rays at reduced resolution and stores in-scattered light (rgb) and
// transmittance (a). Passes 1-2 are a separable depth-aware blur. Pass 3 upsamples with depth
// weighting and composites: scene * transmittance + in-scattered light.
Shader "Hidden/LastDelivery/VolumetricFog"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

        float4 _LDFogParams0;   // density, baseHeight, heightFalloff, maxDistance
        float4 _LDFogParams1;   // anisotropy, mainLightStrength, additionalLightsStrength, noiseStrength
        float4 _LDFogParams2;   // noiseScale, stepCount, time, unused
        float4 _LDFogAlbedo;
        float4 _LDFogAmbient;
        float4 _LDFogWind;
        float4 _LDFogTexSize;   // width, height, 1/width, 1/height of the low-resolution fog buffer

        float LinearDepthAt(float2 uv)
        {
            return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
        }

        static const float kBlurWeights[5] = { 0.0545, 0.2442, 0.4026, 0.2442, 0.0545 };

        half4 BlurDepthAware(float2 uv, float2 axis)
        {
            float centerDepth = LinearDepthAt(uv);
            float tolerance = max(centerDepth * 0.05, 0.05);
            half4 sum = 0;
            float weightSum = 0;
            [unroll]
            for (int k = -2; k <= 2; k++)
            {
                float2 sampleUV = uv + axis * (k * _LDFogTexSize.zw);
                half4 value = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, sampleUV, 0);
                float weight = kBlurWeights[k + 2] * exp(-abs(LinearDepthAt(sampleUV) - centerDepth) / tolerance);
                sum += value * weight;
                weightSum += weight;
            }
            return sum / max(weightSum, 1e-4);
        }
        ENDHLSL

        Pass
        {
            Name "LD Fog Raymarch"

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment FragRaymarch

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"

            float HenyeyGreenstein(float cosTheta, float g)
            {
                float g2 = g * g;
                return (1.0 - g2) / (4.0 * PI * pow(max(1.0 + g2 - 2.0 * g * cosTheta, 1e-4), 1.5));
            }

            float Hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float ValueNoise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = Hash13(i);
                float n100 = Hash13(i + float3(1, 0, 0));
                float n010 = Hash13(i + float3(0, 1, 0));
                float n110 = Hash13(i + float3(1, 1, 0));
                float n001 = Hash13(i + float3(0, 0, 1));
                float n101 = Hash13(i + float3(1, 0, 1));
                float n011 = Hash13(i + float3(0, 1, 1));
                float n111 = Hash13(i + float3(1, 1, 1));
                return lerp(lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y),
                            lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y), f.z);
            }

            float FogDensity(float3 positionWS)
            {
                float density = _LDFogParams0.x * exp(-max(positionWS.y - _LDFogParams0.y, 0.0) * _LDFogParams0.z);
                float noiseStrength = _LDFogParams1.w;
                if (noiseStrength > 0.0)
                {
                    float3 q = (positionWS - _LDFogWind.xyz * _LDFogParams2.z) * _LDFogParams2.x;
                    float n = ValueNoise(q) * 0.65 + ValueNoise(q * 2.7 + 13.1) * 0.35;
                    // Remapped so patches thin out and thicken while the average stays near 1.
                    density *= lerp(1.0, saturate(n * 1.6 - 0.3) * 1.6, noiseStrength);
                }
                return density;
            }

            half4 FragRaymarch(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float rawDepth = SampleSceneDepth(uv);
                float3 cameraPos = _WorldSpaceCameraPos;
                float3 endPos = ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP);
                float3 toEnd = endPos - cameraPos;
                float sceneDistance = length(toEnd);
                float3 viewDir = toEnd / max(sceneDistance, 1e-4);

            #if UNITY_REVERSED_Z
                bool isSky = rawDepth <= 1e-6;
            #else
                bool isSky = rawDepth >= 1.0 - 1e-6;
            #endif
                float maxDistance = _LDFogParams0.w;
                float marchDistance = isSky ? maxDistance : min(sceneDistance, maxDistance);
                int stepCount = max((int)_LDFogParams2.y, 1);
                float stepLength = marchDistance / stepCount;
                float jitter = InterleavedGradientNoise(input.positionCS.xy, 0);

                float g = _LDFogParams1.x;
                Light mainLight = GetMainLight();
                float mainPhase = HenyeyGreenstein(dot(viewDir, mainLight.direction), g);
                float3 mainLightColor = mainLight.color * _LDFogParams1.y;

                InputData inputData = (InputData)0;
                inputData.normalizedScreenSpaceUV = uv;

                float3 scattered = 0;
                float transmittance = 1;

                [loop]
                for (int i = 0; i < stepCount; i++)
                {
                    float t = (i + jitter) * stepLength;
                    float3 positionWS = cameraPos + viewDir * t;
                    float density = FogDensity(positionWS);
                    if (density <= 1e-5)
                        continue;

                    float3 lighting = _LDFogAmbient.rgb;

                    float4 shadowCoord = TransformWorldToShadowCoord(positionWS, false);
                    half mainShadow = SampleMainLightRealtimeShadow(shadowCoord, false);
                    lighting += mainLightColor * (mainShadow * mainPhase);

                #if USE_CLUSTER_LIGHT_LOOP
                    inputData.positionWS = positionWS;
                    uint lightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light light = GetAdditionalLight(lightIndex, positionWS, half4(1, 1, 1, 1), true);
                        // Clamp the inverse-square falloff so samples right next to a bulb don't flare.
                        float attenuation = min(light.distanceAttenuation, 8.0) * light.shadowAttenuation;
                        lighting += light.color * (attenuation * HenyeyGreenstein(dot(viewDir, light.direction), g) * _LDFogParams1.z);
                    LIGHT_LOOP_END
                #endif

                    // Energy-conserving integration over the step (Hillaire 2015).
                    float stepTransmittance = exp(-density * stepLength);
                    float3 inScatter = lighting * _LDFogAlbedo.rgb * density;
                    scattered += transmittance * (inScatter - inScatter * stepTransmittance) / max(density, 1e-5);
                    transmittance *= stepTransmittance;
                    if (transmittance < 0.005)
                        break;
                }

                return half4(scattered, transmittance);
            }
            ENDHLSL
        }

        Pass
        {
            Name "LD Fog Blur Horizontal"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target { return BlurDepthAware(input.texcoord, float2(1, 0)); }
            ENDHLSL
        }

        Pass
        {
            Name "LD Fog Blur Vertical"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target { return BlurDepthAware(input.texcoord, float2(0, 1)); }
            ENDHLSL
        }

        Pass
        {
            Name "LD Fog Composite"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragComposite

            TEXTURE2D_X(_LDFogTex);

            // Blends the four nearest low-resolution texels, favouring the ones whose depth matches
            // this pixel, so fog doesn't bleed across the edges of buildings and lamp posts.
            half4 SampleFogUpsampled(float2 uv)
            {
                float2 lowPosition = uv * _LDFogTexSize.xy - 0.5;
                float2 base = floor(lowPosition);
                float2 f = lowPosition - base;
                float centerDepth = LinearDepthAt(uv);

                half4 sum = 0;
                float weightSum = 0;
                [unroll]
                for (int j = 0; j < 2; j++)
                {
                    [unroll]
                    for (int i = 0; i < 2; i++)
                    {
                        float2 texelUV = (base + float2(i, j) + 0.5) * _LDFogTexSize.zw;
                        float bilinear = (i == 0 ? 1.0 - f.x : f.x) * (j == 0 ? 1.0 - f.y : f.y);
                        float depthDifference = abs(LinearDepthAt(texelUV) - centerDepth) / max(centerDepth, 0.1);
                        float weight = bilinear / (1e-3 + depthDifference);
                        sum += SAMPLE_TEXTURE2D_X_LOD(_LDFogTex, sampler_PointClamp, texelUV, 0) * weight;
                        weightSum += weight;
                    }
                }
                return sum / max(weightSum, 1e-5);
            }

            half4 FragComposite(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                half4 scene = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv, 0);
                half4 fog = SampleFogUpsampled(uv);
                return half4(scene.rgb * fog.a + fog.rgb, scene.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
