using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static LastDelivery.EditorTools.EditorAssetUtil;

namespace LastDelivery.EditorTools
{
    /// <summary>
    /// Placeholder materials, procedural textures and primitive helpers for greybox scenes.
    /// Everything is created as assets under Assets/Art/Greybox so it's reviewable and reusable.
    /// </summary>
    public static class GreyboxKit
    {
        public const string MaterialFolder = "Assets/Art/Greybox/Materials";
        public const string TextureFolder = "Assets/Art/Greybox/Textures";

        const string LitShader = "Universal Render Pipeline/Lit";
        const string ParticleShader = "Universal Render Pipeline/Particles/Simple Lit";

        public static Material Lit(string name, Color baseColor, float smoothness, float metallic = 0f)
        {
            var material = LoadOrCreateMaterial(name, LitShader);
            material.SetColor("_BaseColor", baseColor);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            material.DisableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", Color.black);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>A lit material that also glows: lamp bulbs, lit windows, neon.</summary>
        public static Material Emissive(string name, Color baseColor, Color emission, float intensity)
        {
            var material = Lit(name, baseColor, 0.6f);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission.linear * intensity);
            // URP 17.7 re-derives _EMISSION from this flag on import (BaseShaderGUI.SetMaterialKeywords):
            // without RealtimeDirectEmission the keyword is stripped and the surface stops glowing.
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Alpha-blended, lit particle material (rain catches lamp light, as it should).</summary>
        public static Material TransparentParticle(string name, Texture2D texture, Color tint)
        {
            var material = LoadOrCreateMaterial(name, ParticleShader);
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", tint);
            material.SetFloat("_Surface", 1f); // Transparent
            material.SetFloat("_Blend", 0f);   // Alpha
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>See-through window glass (lit, alpha blended).</summary>
        public static Material Glass(string name, Color tint)
        {
            var material = LoadOrCreateMaterial(name, LitShader);
            material.SetColor("_BaseColor", tint);
            material.SetFloat("_Smoothness", 0.96f);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Surface", 1f); // Transparent
            material.SetFloat("_Blend", 0f);   // Alpha
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Additive unlit material for tracers and flashes.</summary>
        public static Material Additive(string name, Color color)
        {
            var material = LoadOrCreateMaterial(name, "Universal Render Pipeline/Particles/Unlit");
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 2f); // Additive
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.One);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>A soft round dot, for dust and blood puffs.</summary>
        public static Texture2D SoftDotTexture() => ProceduralTexture("SoftDot", 32, 32, (u, v) =>
        {
            float r = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
            return Mathf.Clamp01(1f - r * r);
        });

        static Material LoadOrCreateMaterial(string name, string shaderName)
        {
            EnsureFolder(MaterialFolder);
            string path = $"{MaterialFolder}/{name}.mat";
            var shader = Shader.Find(shaderName);
            if (shader == null)
                Fail($"[Greybox] Shader '{shaderName}' not found.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }
            return material;
        }

        /// <summary>A thin vertical streak: soft across, fading at both ends.</summary>
        public static Texture2D StreakTexture() => ProceduralTexture("RainStreak", 16, 64, (u, v) =>
        {
            float across = Mathf.Exp(-Mathf.Pow((u - 0.5f) / 0.18f, 2f));
            float along = Mathf.Sin(v * Mathf.PI);
            return across * along;
        });

        /// <summary>A thin ring, for ripples where rain hits puddles and pavement.</summary>
        public static Texture2D RippleTexture() => ProceduralTexture("RainRipple", 64, 64, (u, v) =>
        {
            float r = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
            return Mathf.Exp(-Mathf.Pow((r - 0.75f) / 0.08f, 2f)) * (r < 1f ? 1f : 0f);
        });

        /// <summary>
        /// White texture with the given alpha shape, saved as a Unity .asset (text, no LFS needed).
        /// </summary>
        static Texture2D ProceduralTexture(string name, int width, int height, System.Func<float, float, float> alpha)
        {
            EnsureFolder(TextureFolder);
            string path = $"{TextureFolder}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null)
                return existing;

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: true, linear: true)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float a = Mathf.Clamp01(alpha((x + 0.5f) / width, (y + 0.5f) / height));
                pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(updateMipmaps: true, makeNoLongerReadable: false);
            AssetDatabase.CreateAsset(texture, path);
            return texture;
        }

        public static GameObject Box(string name, Transform parent, Vector3 center, Vector3 size, Material material,
            int layer, bool collider = true, bool isStatic = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = size;
            Finish(go, material, layer, collider, isStatic);
            return go;
        }

        public static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 position,
            Vector3 scale, Material material, int layer, bool collider = true, bool isStatic = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            Finish(go, material, layer, collider, isStatic);
            return go;
        }

        static void Finish(GameObject go, Material material, int layer, bool collider, bool isStatic)
        {
            go.layer = layer;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (!collider)
                Object.DestroyImmediate(go.GetComponent<Collider>());
            if (isStatic)
                GameObjectUtility.SetStaticEditorFlags(go,
                    StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
        }
    }
}
