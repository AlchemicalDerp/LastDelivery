using System.Linq;
using LastDelivery.Core;
using LastDelivery.Rendering;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LastDelivery.Tests
{
    /// <summary>Guards the settings Milestone 1 depends on, so a stray editor change shows up as a failing test.</summary>
    public class ProjectConfigTests
    {
        const string InputActionsPath = "Assets/Data/Input/LastDelivery.inputactions";

        [Test]
        public void ColorSpaceIsLinear() => Assert.That(PlayerSettings.colorSpace, Is.EqualTo(ColorSpace.Linear));

        [Test]
        public void AssetsSerializeAsText() =>
            Assert.That(EditorSettings.serializationMode, Is.EqualTo(SerializationMode.ForceText));

        [Test]
        public void MetaFilesAreVisible() => Assert.That(VersionControlSettings.mode, Is.EqualTo("Visible Meta Files"));

        [Test]
        public void InputSystemIsTheActiveInputHandler()
        {
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            Assert.That(settings.FindProperty("activeInputHandler").intValue, Is.EqualTo(1));
        }

        [Test]
        public void ExactlyTheTwoPresetsExistWithTheirOwnPipelines()
        {
            Assert.That(QualitySettings.names, Is.EqualTo(new[] { QualityPresets.Normal, QualityPresets.Low }));
            var normal = PipelineFor(QualityPresets.Normal);
            var low = PipelineFor(QualityPresets.Low);
            Assert.That(normal, Is.Not.Null);
            Assert.That(low, Is.Not.Null);
            Assert.That(low, Is.Not.SameAs(normal));
            Assert.That(low.renderScale, Is.LessThan(normal.renderScale));
            Assert.That(low.supportsAdditionalLightShadows, Is.False);
        }

        [Test]
        public void LowUpscalesWithFsr1AndNormalRendersNative()
        {
            var low = new SerializedObject(PipelineFor(QualityPresets.Low));
            Assert.That(low.FindProperty("m_ScalingMode").intValue, Is.EqualTo(1), "Low should upscale.");
            var lowPriority = low.FindProperty("m_UpscalerPriority");
            Assert.That(lowPriority.GetArrayElementAtIndex(0).FindPropertyRelative("upscalerId").stringValue, Is.EqualTo("amd.fsr1"));

            var normal = new SerializedObject(PipelineFor(QualityPresets.Normal));
            Assert.That(normal.FindProperty("m_ScalingMode").intValue, Is.EqualTo(0), "Normal renders at native resolution.");
        }

        [Test]
        public void BothPresetsUseForwardPlusWithFog()
        {
            foreach (string preset in new[] { QualityPresets.Normal, QualityPresets.Low })
            {
                var renderer = RendererFor(preset);
                var mode = new SerializedObject(renderer).FindProperty("m_RenderingMode").intValue;
                Assert.That(mode, Is.EqualTo((int)RenderingMode.ForwardPlus), preset);
                var fog = renderer.rendererFeatures.OfType<VolumetricFogFeature>().SingleOrDefault();
                Assert.That(fog, Is.Not.Null, $"{preset} is missing the fog feature.");
                Assert.That(fog.Shader, Is.Not.Null, $"{preset} fog feature has no shader.");
            }
        }

        [Test]
        public void OnlyNormalHasScreenSpaceReflections()
        {
            Assert.That(RendererFor(QualityPresets.Normal).rendererFeatures.OfType<ScreenSpaceReflectionRendererFeature>().Count(), Is.EqualTo(1));
            Assert.That(RendererFor(QualityPresets.Low).rendererFeatures.OfType<ScreenSpaceReflectionRendererFeature>().Count(), Is.Zero);
        }

        [Test]
        public void LowFogIsCheaperThanNormal()
        {
            var normal = RendererFor(QualityPresets.Normal).rendererFeatures.OfType<VolumetricFogFeature>().Single().Quality;
            var low = RendererFor(QualityPresets.Low).rendererFeatures.OfType<VolumetricFogFeature>().Single().Quality;
            Assert.That(low.resolutionDivisor, Is.GreaterThan(normal.resolutionDivisor));
            Assert.That(low.stepCount, Is.LessThan(normal.stepCount));
        }

        [Test]
        public void InputMapHasEveryActionBoundForKeyboardAndGamepad()
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            Assert.That(asset, Is.Not.Null);
            foreach (string mapName in new[] { "OnFoot", "Vehicle" })
            {
                var map = asset.FindActionMap(mapName, throwIfNotFound: true);
                foreach (var action in map.actions)
                {
                    // Look and LookStick are split by device on purpose; each covers one scheme.
                    if (action.name is "Look" or "LookStick")
                        continue;
                    var groups = action.bindings.Select(b => b.groups ?? "").ToArray();
                    Assert.That(groups.Any(g => g.Contains("Keyboard&Mouse")), $"{mapName}/{action.name} has no keyboard binding.");
                    Assert.That(groups.Any(g => g.Contains("Gamepad")), $"{mapName}/{action.name} has no gamepad binding.");
                }
            }
        }

        [TestCase("WindowLit")]
        [TestCase("ShopWindowLit")]
        [TestCase("SodiumBulb")]
        [TestCase("NeonRed")]
        [TestCase("Headlight")]
        public void EmissiveGreyboxMaterialsGlow(string name)
        {
            // Guards the URP 17.7 behaviour that silently stripped _EMISSION from these.
            var material = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Art/Greybox/Materials/{name}.mat");
            Assert.That(material, Is.Not.Null, $"{name}.mat is missing; build the foundation scene first.");
            Assert.That(material.IsKeywordEnabled("_EMISSION"), Is.True, $"{name} does not emit.");
            Assert.That(material.GetColor("_EmissionColor").maxColorComponent, Is.GreaterThan(0.5f));
        }

        [Test]
        public void CombatLayersAreNamed()
        {
            Assert.That(LayerMask.LayerToName(10), Is.EqualTo("Characters"));
            Assert.That(LayerMask.LayerToName(11), Is.EqualTo("Glass"));
            Assert.That(LayerMask.NameToLayer("Characters"), Is.EqualTo(LastDelivery.Combat.Gunfire.CharactersLayer));
        }

        [Test]
        public void GlassStopsNeitherBulletsNorEyes()
        {
            int glass = 1 << LastDelivery.Combat.Gunfire.GlassLayer;
            Assert.That(LastDelivery.Combat.Gunfire.ShotMask & glass, Is.EqualTo(0));
            Assert.That(LastDelivery.Combat.Gunfire.SightMask & glass, Is.EqualTo(0));
        }

        [TestCase("Assets/Data/Weapons/Revolver38.asset")]
        [TestCase("Assets/Data/Weapons/TommyGun.asset")]
        [TestCase("Assets/Data/Enemies/Gunman.asset")]
        [TestCase("Assets/Data/Enemies/Heavy.asset")]
        public void CombatDataExists(string path) =>
            Assert.That(AssetDatabase.LoadMainAssetAtPath(path), Is.Not.Null, $"{path} is missing; run Configure Project.");

        [Test]
        public void TheRevolverIsConcealableAndTheTommyGunIsNot()
        {
            var revolver = AssetDatabase.LoadAssetAtPath<LastDelivery.Combat.WeaponDefinition>("Assets/Data/Weapons/Revolver38.asset");
            var tommy = AssetDatabase.LoadAssetAtPath<LastDelivery.Combat.WeaponDefinition>("Assets/Data/Weapons/TommyGun.asset");
            Assert.That(revolver.concealable, Is.True);
            Assert.That(tommy.concealable, Is.False);
            Assert.That(tommy.fireMode, Is.EqualTo(LastDelivery.Combat.FireMode.FullAuto));
        }

        [Test]
        public void TheTrackOpensFirstAndTheEarlierScenesAreStillBuilt()
        {
            var scenes = EditorBuildSettings.scenes.Select(s => s.path).ToArray();
            Assert.That(scenes, Is.EqualTo(new[]
            {
                "Assets/Tests/Scenes/Vehicle_Track.unity",
                "Assets/Tests/Scenes/Combat_Diner.unity",
                "Assets/Tests/Scenes/Foundation_Weather.unity",
            }));
        }

        [Test]
        public void EveryInputReferenceInTheBuiltScenesIsSet()
        {
            // The play tests drive by script, so an unwired input asset passes them; only the keys die.
            foreach (var scene in EditorBuildSettings.scenes)
            {
                var text = System.IO.File.ReadAllText(scene.path);
                Assert.That(text, Does.Not.Contain("inputActions: {fileID: 0}"),
                    $"{scene.path}: a component has no input actions, so its keys do nothing.");
            }
        }

        [Test]
        public void VehicleLayersExistAndPartsCollideWithNothing()
        {
            Assert.That(LayerMask.LayerToName(LastDelivery.Combat.Gunfire.VehiclesLayer), Is.EqualTo("Vehicles"));
            Assert.That(LayerMask.LayerToName(LastDelivery.Combat.Gunfire.VehiclePartsLayer), Is.EqualTo("VehicleParts"));
            for (int i = 0; i < 32; i++)
                Assert.That(Physics.GetIgnoreLayerCollision(LastDelivery.Combat.Gunfire.VehiclePartsLayer, i), Is.True, $"VehicleParts against layer {i}");
            Assert.That(Physics.GetIgnoreLayerCollision(LastDelivery.Combat.Gunfire.VehiclesLayer, LastDelivery.Combat.Gunfire.EnvironmentLayer), Is.False);
        }

        [Test]
        public void PhysicsRunsAt100Hz() => Assert.That(Time.fixedDeltaTime, Is.EqualTo(0.01f).Within(1e-5f));

        [Test]
        public void TheSedanAndTheGaragePartsExist()
        {
            var sedan = AssetDatabase.LoadAssetAtPath<LastDelivery.Vehicles.VehicleDefinition>("Assets/Data/Vehicles/Sedan.asset");
            Assert.That(sedan, Is.Not.Null);
            Assert.That(sedan.year, Is.InRange(1935, 1948), "A car Enzo could own in 1948.");
            var parts = AssetDatabase.FindAssets("t:TuningPart", new[] { "Assets/Data/Vehicles/Tuning" });
            Assert.That(parts.Length, Is.EqualTo(8));
        }

        [Test]
        public void DebugMapHasTelemetryAndRain()
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            var map = asset.FindActionMap("Debug", throwIfNotFound: true);
            Assert.That(map.FindAction("ToggleTelemetry"), Is.Not.Null);
            Assert.That(map.FindAction("ToggleRain"), Is.Not.Null);
        }

        [Test]
        public void DebugMapHasRestartAndNextScene()
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            var map = asset.FindActionMap("Debug", throwIfNotFound: true);
            Assert.That(map.FindAction("RestartScene"), Is.Not.Null);
            Assert.That(map.FindAction("NextScene"), Is.Not.Null);
        }

        [Test]
        public void EveryComponentLivesInAFileOfItsOwnName()
        {
            // Unity can only save a MonoBehaviour or ScriptableObject in a scene or asset when its
            // class is in a file with the same name; otherwise it loads as a missing script.
            var scripted = AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets/Scripts" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(script => script != null && script.GetClass() != null)
                .Select(script => script.GetClass())
                .ToHashSet();
            var runtime = typeof(LastDelivery.Combat.Damageable).Assembly;
            var missing = runtime.GetTypes()
                .Where(t => !t.IsAbstract && (typeof(MonoBehaviour).IsAssignableFrom(t) || typeof(ScriptableObject).IsAssignableFrom(t)))
                .Where(t => !scripted.Contains(t))
                .Select(t => t.FullName)
                .ToArray();
            Assert.That(missing, Is.Empty, "These types are not in a file named after them.");
        }

        static UniversalRenderPipelineAsset PipelineFor(string preset)
        {
            int index = System.Array.IndexOf(QualitySettings.names, preset);
            Assert.That(index, Is.GreaterThanOrEqualTo(0), $"No quality level named {preset}.");
            return QualitySettings.GetRenderPipelineAssetAt(index) as UniversalRenderPipelineAsset;
        }

        static UniversalRendererData RendererFor(string preset)
        {
            var pipeline = PipelineFor(preset);
            return (UniversalRendererData)new SerializedObject(pipeline)
                .FindProperty("m_RendererDataList").GetArrayElementAtIndex(0).objectReferenceValue;
        }
    }
}
