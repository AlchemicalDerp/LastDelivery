using LastDelivery.CameraRig;
using LastDelivery.Core;
using LastDelivery.Diagnostics;
using LastDelivery.Player;
using LastDelivery.Rendering;
using LastDelivery.Weather;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static LastDelivery.EditorTools.EditorAssetUtil;
using static LastDelivery.EditorTools.GreyboxKit;

namespace LastDelivery.EditorTools
{
    /// <summary>
    /// Builds the Milestone 1 test scene: a greybox street at night in the rain, 120 m long, with
    /// sodium street lamps, lit windows, a neon sign, puddles and a parked car with its headlights on,
    /// plus the walker, the camera rig, rain, volumes and diagnostics.
    /// It's a look-and-performance test bed, not a real place; the real district comes from map data
    /// in Milestone 4.
    /// Batch: -executeMethod LastDelivery.EditorTools.FoundationSceneBuilder.Build
    /// </summary>
    public static class FoundationSceneBuilder
    {
        public const string ScenePath = "Assets/Tests/Scenes/Foundation_Weather.unity";
        const string InputActionsPath = "Assets/Data/Input/LastDelivery.inputactions";

        const float RoadHalfWidth = 5f;
        const float SidewalkWidth = 3f;
        const float SidewalkTop = 0.15f;
        const float StreetHalfLength = 60f;
        const float FacadeX = RoadHalfWidth + SidewalkWidth;

        static readonly Color Sodium = new Color(1.0f, 0.58f, 0.22f);
        static readonly Color Incandescent = new Color(1.0f, 0.78f, 0.52f);
        static readonly Color Moonlight = new Color(0.58f, 0.68f, 1.0f);

        struct Palette
        {
            public Material road, sidewalk, cobble, puddle, brick, darkBrick, stone, iron, glassDark, glassLit,
                shopLit, sodiumBulb, neon, carBody, headlight, coat, awning, tyre;
        }

        [MenuItem("Last Delivery/Build/Foundation Test Scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int env = ProjectSetup.EnvironmentLayer;
            var palette = CreatePalette();

            ConfigureEnvironmentLighting();

            var world = new GameObject("World").transform;
            BuildStreet(world, palette, env);
            BuildBuildings(world, palette, env);
            BuildLamps(world, palette, env);
            BuildCar(world, palette, env, new Vector3(-2.4f, 0f, 14f), facingYaw: 180f);
            BuildPuddles(world, palette, env);
            BuildReflectionProbe(world);

            var inputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            if (inputActions == null)
                Fail($"[Scene] Input actions not found at {InputActionsPath}.");
            var onFoot = AssetDatabase.LoadAssetAtPath<OnFootConfig>(ProjectSetup.OnFootConfigPath);
            if (onFoot == null)
                Fail("[Scene] OnFootConfig missing; run Configure Project first.");

            var walker = BuildPlayer(palette, inputActions, onFoot, out Transform cameraTarget);
            BuildCameras(walker, cameraTarget, env);
            BuildRain();
            var noir = BuildVolumes();
            BuildSystems(inputActions, walker, noir);

            EnsureFolder("Assets/Tests/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log($"[Scene] Built {ScenePath}.");
        }

        static Palette CreatePalette() => new Palette
        {
            road = Lit("WetAsphalt", new Color(0.05f, 0.05f, 0.055f), 0.8f),
            sidewalk = Lit("WetConcrete", new Color(0.16f, 0.155f, 0.15f), 0.62f),
            cobble = Lit("WetBelgianBlock", new Color(0.11f, 0.10f, 0.095f), 0.74f),
            puddle = Lit("Puddle", new Color(0.02f, 0.02f, 0.025f), 0.97f),
            brick = Lit("Brick", new Color(0.25f, 0.11f, 0.08f), 0.35f),
            darkBrick = Lit("BrickDark", new Color(0.15f, 0.085f, 0.07f), 0.35f),
            stone = Lit("Stone", new Color(0.32f, 0.30f, 0.27f), 0.3f),
            iron = Lit("CastIron", new Color(0.03f, 0.03f, 0.03f), 0.55f, 0.8f),
            glassDark = Lit("WindowDark", new Color(0.02f, 0.025f, 0.03f), 0.95f),
            glassLit = Emissive("WindowLit", new Color(0.9f, 0.7f, 0.4f), Incandescent, 0.9f),
            shopLit = Emissive("ShopWindowLit", new Color(0.9f, 0.75f, 0.5f), Incandescent, 1.0f),
            sodiumBulb = Emissive("SodiumBulb", new Color(1f, 0.7f, 0.4f), Sodium, 12f),
            neon = Emissive("NeonRed", new Color(0.6f, 0.05f, 0.05f), new Color(1f, 0.08f, 0.06f), 8f),
            carBody = Lit("CarBlackPaint", new Color(0.015f, 0.015f, 0.018f), 0.88f, 0.5f),
            headlight = Emissive("Headlight", Color.white, new Color(1f, 0.9f, 0.72f), 10f),
            coat = Lit("Overcoat", new Color(0.12f, 0.11f, 0.10f), 0.25f),
            awning = Lit("AwningGreen", new Color(0.05f, 0.12f, 0.07f), 0.45f),
            tyre = Lit("Tyre", new Color(0.02f, 0.02f, 0.02f), 0.3f),
        };

        static void ConfigureEnvironmentLighting()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.055f, 0.07f, 0.11f);
            RenderSettings.ambientEquatorColor = new Color(0.045f, 0.042f, 0.04f);
            RenderSettings.ambientGroundColor = new Color(0.022f, 0.02f, 0.018f);
            RenderSettings.fog = false;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;

            var moon = new GameObject("Moon").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = Moonlight;
            moon.intensity = 0.35f;
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.8f;
            moon.transform.rotation = Quaternion.Euler(38f, -35f, 0f);
            RenderSettings.sun = moon;
        }

        static void BuildStreet(Transform world, Palette p, int env)
        {
            var street = new GameObject("Street").transform;
            street.SetParent(world, false);
            float length = StreetHalfLength * 2f + 12f;

            Box("Road", street, new Vector3(0f, -0.05f, 0f), new Vector3(RoadHalfWidth * 2f, 0.1f, length), p.road, env);
            float sidewalkCenterX = RoadHalfWidth + SidewalkWidth * 0.5f;
            float sidewalkY = (SidewalkTop - 0.1f) * 0.5f;
            float sidewalkHeight = SidewalkTop + 0.1f;
            Box("Sidewalk West", street, new Vector3(-sidewalkCenterX, sidewalkY, 0f),
                new Vector3(SidewalkWidth, sidewalkHeight, length), p.sidewalk, env);

            // East side is split by a cobbled side street at z = -4..4.
            float segment = (length * 0.5f) - 4f;
            Box("Sidewalk East North", street, new Vector3(sidewalkCenterX, sidewalkY, 4f + segment * 0.5f),
                new Vector3(SidewalkWidth, sidewalkHeight, segment), p.sidewalk, env);
            Box("Sidewalk East South", street, new Vector3(sidewalkCenterX, sidewalkY, -4f - segment * 0.5f),
                new Vector3(SidewalkWidth, sidewalkHeight, segment), p.sidewalk, env);
            Box("Side Street (Belgian block)", street, new Vector3(RoadHalfWidth + 20f, -0.04f, 0f),
                new Vector3(40f, 0.1f, 8f), p.cobble, env);
        }

        static void BuildBuildings(Transform world, Palette p, int env)
        {
            var root = new GameObject("Buildings").transform;
            root.SetParent(world, false);
            var random = new System.Random(1948);

            foreach (int side in new[] { -1, 1 })
            {
                float z = -StreetHalfLength - 6f;
                while (z < StreetHalfLength + 6f)
                {
                    float width = 7f + (float)random.NextDouble() * 7f;
                    if (side > 0 && z + width > -5f && z < 5f)
                    {
                        z = 5f; // leave the side street open
                        continue;
                    }
                    BuildBuilding(root, p, env, random, side, z, width);
                    z += width;
                }
            }

            // Buildings across both ends of the street and the end of the side street, so the view
            // never runs out into empty space.
            BuildBlock(root, "North End", new Vector3(0f, 0f, StreetHalfLength + 14f), new Vector3(40f, 16f, 12f), p.darkBrick, env);
            BuildBlock(root, "South End (Pier Shed)", new Vector3(0f, 0f, -StreetHalfLength - 14f), new Vector3(40f, 9f, 12f), p.stone, env);
            BuildBlock(root, "Side Street End", new Vector3(RoadHalfWidth + 46f, 0f, 0f), new Vector3(12f, 12f, 30f), p.brick, env);
            BuildBlock(root, "Side Street North", new Vector3(RoadHalfWidth + 24f, 0f, 12f), new Vector3(36f, 14f, 16f), p.darkBrick, env);
            BuildBlock(root, "Side Street South", new Vector3(RoadHalfWidth + 24f, 0f, -12f), new Vector3(36f, 11f, 16f), p.brick, env);
        }

        static void BuildBlock(Transform root, string name, Vector3 baseCenter, Vector3 size, Material material, int env)
        {
            Box(name, root, baseCenter + Vector3.up * size.y * 0.5f, size, material, env);
        }

        static void BuildBuilding(Transform root, Palette p, int env, System.Random random, int side, float zStart, float width)
        {
            int stories = 3 + random.Next(4);
            const float storyHeight = 3.3f;
            const float depth = 14f;
            float height = stories * storyHeight + 0.8f;
            Material wall = (random.Next(3)) switch { 0 => p.brick, 1 => p.darkBrick, _ => p.stone };

            var building = new GameObject($"Building {(side < 0 ? "W" : "E")} {zStart:0}").transform;
            building.SetParent(root, false);
            float facade = side * FacadeX;
            float zCenter = zStart + width * 0.5f;

            Box("Mass", building, new Vector3(facade + side * depth * 0.5f, height * 0.5f, zCenter),
                new Vector3(depth, height, width - 0.15f), wall, env);
            Box("Cornice", building, new Vector3(facade + side * 0.15f, height + 0.15f, zCenter),
                new Vector3(0.6f, 0.3f, width), p.stone, env);

            // Ground floor: a shop front, lit in about a third of them.
            bool shopLit = random.NextDouble() < 0.35;
            float shopWidth = width * 0.7f;
            Box("Shop Window", building, new Vector3(facade - side * 0.03f, 1.6f, zCenter),
                new Vector3(0.06f, 2.4f, shopWidth), shopLit ? p.shopLit : p.glassDark, env, collider: false);
            if (shopLit)
            {
                var shopLight = new GameObject("Shop Light").AddComponent<Light>();
                shopLight.transform.SetParent(building, false);
                shopLight.transform.localPosition = new Vector3(facade + side * 1.2f, 2.4f, zCenter);
                shopLight.type = LightType.Point;
                shopLight.color = Incandescent;
                shopLight.intensity = 4f;
                shopLight.range = 7f;
                shopLight.shadows = LightShadows.None;
            }
            if (random.NextDouble() < 0.4)
            {
                var awning = Box("Awning", building, new Vector3(facade - side * 0.9f, 3.1f, zCenter),
                    new Vector3(1.8f, 0.08f, shopWidth + 0.4f), p.awning, env, collider: false);
                awning.transform.localRotation = Quaternion.Euler(0f, 0f, side * 14f);
            }

            // Upper floors: windows every ~2.2 m, a few lit.
            int columns = Mathf.Max(1, Mathf.FloorToInt((width - 1f) / 2.2f));
            float spacing = (width - 1f) / columns;
            for (int story = 1; story < stories; story++)
            {
                float y = story * storyHeight + 1.5f;
                for (int c = 0; c < columns; c++)
                {
                    float z = zStart + 0.5f + spacing * (c + 0.5f);
                    bool lit = random.NextDouble() < 0.18;
                    Box("Window", building, new Vector3(facade - side * 0.03f, y, z),
                        new Vector3(0.06f, 1.7f, 1.05f), lit ? p.glassLit : p.glassDark, env, collider: false);
                }
            }

            // Fire escapes on some brick tenements: a landing per floor.
            if (wall != p.stone && random.NextDouble() < 0.35)
            {
                for (int story = 1; story < stories; story++)
                {
                    float y = story * storyHeight + 0.05f;
                    Box("Fire Escape Landing", building, new Vector3(facade - side * 0.7f, y, zCenter),
                        new Vector3(1.3f, 0.06f, Mathf.Min(4f, width - 1f)), p.iron, env, collider: false);
                    Box("Fire Escape Rail", building, new Vector3(facade - side * 1.33f, y + 0.5f, zCenter),
                        new Vector3(0.04f, 0.9f, Mathf.Min(4f, width - 1f)), p.iron, env, collider: false);
                }
            }

            // A neon sign over one shop.
            if (shopLit && random.NextDouble() < 0.3)
            {
                Box("Neon Sign", building, new Vector3(facade - side * 0.25f, 3.9f, zCenter),
                    new Vector3(0.12f, 0.5f, 2.4f), p.neon, env, collider: false);
                var neonLight = new GameObject("Neon Light").AddComponent<Light>();
                neonLight.transform.SetParent(building, false);
                neonLight.transform.localPosition = new Vector3(facade - side * 0.8f, 3.9f, zCenter);
                neonLight.type = LightType.Point;
                neonLight.color = new Color(1f, 0.12f, 0.08f);
                neonLight.intensity = 3f;
                neonLight.range = 7f;
            }
        }

        static void BuildLamps(Transform world, Palette p, int env)
        {
            var root = new GameObject("Street Lamps").transform;
            root.SetParent(world, false);
            int index = 0;
            for (float z = -StreetHalfLength + 4f; z <= StreetHalfLength; z += 18f)
            {
                foreach (int side in new[] { -1, 1 })
                {
                    float zLamp = side < 0 ? z : z + 9f;
                    if (side > 0 && Mathf.Abs(zLamp) < 5f)
                        zLamp += 6f;
                    BuildLamp(root, p, env, new Vector3(side * (RoadHalfWidth + 0.5f), SidewalkTop, zLamp), side,
                        castShadows: index % 2 == 0);
                    index++;
                }
            }
        }

        static void BuildLamp(Transform root, Palette p, int env, Vector3 basePosition, int side, bool castShadows)
        {
            var lamp = new GameObject("Lamp Post").transform;
            lamp.SetParent(root, false);
            lamp.localPosition = basePosition;

            Primitive(PrimitiveType.Cylinder, "Post", lamp, new Vector3(0f, 2.3f, 0f), new Vector3(0.16f, 2.3f, 0.16f), p.iron, env);
            Box("Arm", lamp, new Vector3(-side * 0.55f, 4.55f, 0f), new Vector3(1.1f, 0.08f, 0.08f), p.iron, env, collider: false);
            Primitive(PrimitiveType.Cylinder, "Hood", lamp, new Vector3(-side * 1.05f, 4.5f, 0f), new Vector3(0.5f, 0.06f, 0.5f), p.iron, env, collider: false);
            Primitive(PrimitiveType.Sphere, "Bulb", lamp, new Vector3(-side * 1.05f, 4.36f, 0f), new Vector3(0.22f, 0.22f, 0.22f), p.sodiumBulb, env, collider: false);

            var light = new GameObject("Sodium Light").AddComponent<Light>();
            light.transform.SetParent(lamp, false);
            light.transform.localPosition = new Vector3(-side * 1.05f, 4.25f, 0f);
            light.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            light.type = LightType.Spot;
            light.spotAngle = 125f;
            light.innerSpotAngle = 70f;
            light.range = 16f;
            light.intensity = 22f;
            light.color = Sodium;
            light.shadows = castShadows ? LightShadows.Hard : LightShadows.None;
        }

        static void BuildCar(Transform world, Palette p, int env, Vector3 position, float facingYaw)
        {
            var car = new GameObject("Parked Sedan (greybox)").transform;
            car.SetParent(world, false);
            car.localPosition = position;
            car.localRotation = Quaternion.Euler(0f, facingYaw, 0f);

            Box("Body", car, new Vector3(0f, 0.72f, 0f), new Vector3(1.9f, 0.8f, 5.0f), p.carBody, env, isStatic: false);
            Box("Cabin", car, new Vector3(0f, 1.42f, -0.3f), new Vector3(1.7f, 0.65f, 2.4f), p.carBody, env, isStatic: false);
            Box("Hood Bulge", car, new Vector3(0f, 1.14f, 1.5f), new Vector3(1.0f, 0.12f, 1.8f), p.carBody, env, collider: false, isStatic: false);
            foreach (var wheel in new[] { new Vector3(-0.85f, 0.38f, 1.6f), new Vector3(0.85f, 0.38f, 1.6f),
                         new Vector3(-0.85f, 0.38f, -1.6f), new Vector3(0.85f, 0.38f, -1.6f) })
            {
                var tyre = Primitive(PrimitiveType.Cylinder, "Wheel", car, wheel, new Vector3(0.76f, 0.12f, 0.76f), p.tyre, env, collider: false, isStatic: false);
                tyre.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }

            foreach (float x in new[] { -0.62f, 0.62f })
            {
                Primitive(PrimitiveType.Sphere, "Headlamp", car, new Vector3(x, 0.95f, 2.5f), new Vector3(0.24f, 0.24f, 0.12f), p.headlight, env, collider: false, isStatic: false);
                var beam = new GameObject("Headlight Beam").AddComponent<Light>();
                beam.transform.SetParent(car, false);
                beam.transform.localPosition = new Vector3(x, 0.95f, 2.62f);
                beam.transform.localRotation = Quaternion.Euler(6f, 0f, 0f);
                beam.type = LightType.Spot;
                beam.spotAngle = 48f;
                beam.innerSpotAngle = 22f;
                beam.range = 35f;
                beam.intensity = 30f;
                beam.color = new Color(1f, 0.88f, 0.7f);
                beam.shadows = LightShadows.Soft;
            }
        }

        static void BuildPuddles(Transform world, Palette p, int env)
        {
            var root = new GameObject("Puddles").transform;
            root.SetParent(world, false);
            var random = new System.Random(311);
            for (int i = 0; i < 18; i++)
            {
                bool onSidewalk = i % 3 == 0;
                float x = onSidewalk
                    ? (random.Next(2) == 0 ? -1 : 1) * (RoadHalfWidth + 0.6f + (float)random.NextDouble() * 2f)
                    : -RoadHalfWidth + 0.8f + (float)random.NextDouble() * (RoadHalfWidth * 2f - 1.6f);
                float z = -StreetHalfLength + 4f + (float)random.NextDouble() * (StreetHalfLength * 2f - 8f);
                float y = onSidewalk ? SidewalkTop + 0.004f : 0.004f;
                var size = new Vector3(0.8f + (float)random.NextDouble() * 2.2f, 0.008f, 0.8f + (float)random.NextDouble() * 3f);
                var puddle = Box("Puddle", root, new Vector3(x, y, z), size, p.puddle, env, collider: false);
                puddle.transform.localRotation = Quaternion.Euler(0f, (float)random.NextDouble() * 180f, 0f);
            }
        }

        static void BuildReflectionProbe(Transform world)
        {
            var probe = new GameObject("Street Reflection Probe").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(world, false);
            probe.transform.localPosition = new Vector3(0f, 5f, 0f);
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            probe.size = new Vector3(RoadHalfWidth * 2f + SidewalkWidth * 2f + 4f, 16f, StreetHalfLength * 2f + 20f);
            probe.boxProjection = true;
            probe.resolution = 256;
            probe.hdr = true;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = new Color(0.012f, 0.016f, 0.028f);
        }

        static PlaceholderWalker BuildPlayer(Palette p, InputActionAsset inputActions, OnFootConfig onFoot, out Transform cameraTarget)
        {
            int layer = ProjectSetup.PlayerLayer;
            var player = new GameObject("Enzo (placeholder)") { layer = layer, tag = "Player" };
            player.transform.position = new Vector3(-RoadHalfWidth - 1.5f, SidewalkTop + 0.05f, -StreetHalfLength + 12f);

            var controller = player.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.3f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.stepOffset = 0.3f;

            Primitive(PrimitiveType.Capsule, "Body", player.transform, new Vector3(0f, 0.9f, 0f), new Vector3(0.6f, 0.9f, 0.6f), p.coat, layer, collider: false, isStatic: false);
            Primitive(PrimitiveType.Cylinder, "Hat Brim", player.transform, new Vector3(0f, 1.79f, 0f), new Vector3(0.48f, 0.012f, 0.48f), p.coat, layer, collider: false, isStatic: false);
            Primitive(PrimitiveType.Cylinder, "Hat Crown", player.transform, new Vector3(0f, 1.88f, 0f), new Vector3(0.3f, 0.08f, 0.3f), p.coat, layer, collider: false, isStatic: false);

            cameraTarget = new GameObject("Camera Target").transform;
            cameraTarget.SetParent(player.transform, false);
            cameraTarget.localPosition = new Vector3(0f, 1.6f, 0f);
            cameraTarget.gameObject.layer = layer;

            var walker = player.AddComponent<PlaceholderWalker>();
            SetField(walker, "inputActions", inputActions);
            SetField(walker, "config", onFoot);
            SetField(walker, "cameraTarget", cameraTarget);
            return walker;
        }

        static void BuildCameras(PlaceholderWalker walker, Transform cameraTarget, int env)
        {
            var main = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = main.AddComponent<Camera>();
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 400f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.012f, 0.016f, 0.028f);
            camera.allowHDR = true;
            main.AddComponent<AudioListener>();
            var cameraData = main.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cameraData.antialiasingQuality = AntialiasingQuality.High;
            var brain = main.AddComponent<CinemachineBrain>();
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.25f);
            main.transform.position = cameraTarget.position - Vector3.forward * 3f;

            var rig = new GameObject("Camera Rig");
            var follow = CreateThirdPersonCamera(rig.transform, "CM Follow", cameraTarget, env,
                shoulder: new Vector3(0.5f, 0.05f, 0f), distance: 3.4f, fov: 55f, damping: new Vector3(0.1f, 0.25f, 0.3f));
            var aim = CreateThirdPersonCamera(rig.transform, "CM Aim", cameraTarget, env,
                shoulder: new Vector3(0.6f, 0f, 0f), distance: 1.5f, fov: 40f, damping: Vector3.zero);
            follow.Priority = 10;
            aim.Priority = 0;

            var cameraRig = rig.AddComponent<ThirdPersonCameraRig>();
            SetField(cameraRig, "walker", walker);
            SetField(cameraRig, "followCamera", follow);
            SetField(cameraRig, "aimCamera", aim);
        }

        static CinemachineCamera CreateThirdPersonCamera(Transform parent, string name, Transform target, int env,
            Vector3 shoulder, float distance, float fov, Vector3 damping)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var cam = go.AddComponent<CinemachineCamera>();
            cam.Target.TrackingTarget = target;
            var lens = cam.Lens;
            lens.FieldOfView = fov;
            lens.NearClipPlane = 0.1f;
            lens.FarClipPlane = 400f;
            cam.Lens = lens;

            var body = go.AddComponent<CinemachineThirdPersonFollow>();
            body.ShoulderOffset = shoulder;
            body.VerticalArmLength = 0.1f;
            body.CameraSide = 1f;
            body.CameraDistance = distance;
            body.Damping = damping;
            var avoid = body.AvoidObstacles;
            avoid.Enabled = true;
            avoid.CollisionFilter = (1 << env) | 1; // Environment and Default, never the player
            avoid.CameraRadius = 0.2f;
            avoid.DampingIntoCollision = 0f;
            avoid.DampingFromCollision = 0.4f;
            body.AvoidObstacles = avoid;
            return cam;
        }

        static void BuildRain()
        {
            var rain = new GameObject("Rain");
            var controller = rain.AddComponent<RainController>();

            var streaks = CreateParticles(rain.transform, "Streaks",
                TransparentParticle("RainStreak", StreakTexture(), new Color(0.72f, 0.78f, 0.9f, 0.35f)));
            var main = streaks.main;
            main.loop = true;
            main.duration = 5f;
            main.startLifetime = 1.4f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.02f);
            main.maxParticles = 15000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = true;
            var emission = streaks.emission;
            emission.rateOverTime = 9000f;
            var shape = streaks.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36f, 0.5f, 36f);
            var velocity = streaks.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            velocity.y = new ParticleSystem.MinMaxCurve(-13f, -11f);
            velocity.z = new ParticleSystem.MinMaxCurve(0.1f, 0.3f);
            var streakRenderer = streaks.GetComponent<ParticleSystemRenderer>();
            streakRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            streakRenderer.velocityScale = 0.035f;
            streakRenderer.lengthScale = 1f;

            var splashes = CreateParticles(rain.transform, "Ripples",
                TransparentParticle("RainRipple", RippleTexture(), new Color(0.8f, 0.85f, 0.95f, 0.5f)));
            var splashMain = splashes.main;
            splashMain.loop = true;
            splashMain.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.32f);
            splashMain.startSpeed = 0f;
            splashMain.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            splashMain.maxParticles = 3000;
            splashMain.simulationSpace = ParticleSystemSimulationSpace.World;
            var splashEmission = splashes.emission;
            splashEmission.rateOverTime = 1600f;
            var splashShape = splashes.shape;
            splashShape.shapeType = ParticleSystemShapeType.Box;
            splashShape.scale = new Vector3(24f, 0f, 24f);
            var size = splashes.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.3f, 1f, 1f));
            var colour = splashes.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
            splashes.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;

            SetField(controller, "streaks", streaks);
            SetField(controller, "splashes", splashes);
            var groundMask = new SerializedObject(controller);
            groundMask.FindProperty("groundMask").intValue = 1 << ProjectSetup.EnvironmentLayer;
            groundMask.ApplyModifiedPropertiesWithoutUndo();
        }

        static ParticleSystem CreateParticles(Transform parent, string name, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }

        static NoirGradeToggle BuildVolumes()
        {
            var global = new GameObject("Global Volume (Night Rain)").AddComponent<Volume>();
            global.isGlobal = true;
            global.priority = 0;
            global.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProjectSetup.NightRainProfilePath);

            var noirGo = new GameObject("Noir Grade Volume (F8)");
            var noir = noirGo.AddComponent<Volume>();
            noir.isGlobal = true;
            noir.priority = 10;
            noir.weight = 0f;
            noir.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProjectSetup.NoirGradeProfilePath);
            if (global.sharedProfile == null || noir.sharedProfile == null)
                Fail("[Scene] Volume profiles missing; run Configure Project first.");
            return noirGo.AddComponent<NoirGradeToggle>();
        }

        static void BuildSystems(InputActionAsset inputActions, PlaceholderWalker walker, NoirGradeToggle noir)
        {
            var systems = new GameObject("Game Systems");
            var probe = systems.AddComponent<FrameTimeProbe>();
            var hotkeys = systems.AddComponent<DebugHotkeys>();
            SetField(hotkeys, "inputActions", inputActions);
            SetField(hotkeys, "noirGrade", noir);
            SetField(hotkeys, "frameTimeProbe", probe);
            var perf = systems.AddComponent<PerfRun>();
            SetField(perf, "probe", probe);
            SetField(perf, "walker", walker);

            // The timed walk goes up the middle of the street (east lane, clear of the parked car),
            // looking down the road: the most lights, fog depth and reflections in view.
            var start = new GameObject("Perf Run Start").transform;
            start.SetParent(systems.transform, false);
            start.position = new Vector3(1.5f, 0.05f, -StreetHalfLength + 12f);
            SetField(perf, "startPoint", start);
        }
    }
}
