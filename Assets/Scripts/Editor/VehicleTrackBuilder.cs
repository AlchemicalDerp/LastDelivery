using LastDelivery.Combat;
using LastDelivery.Core;
using LastDelivery.Diagnostics;
using LastDelivery.Game;
using LastDelivery.Player;
using LastDelivery.UI;
using LastDelivery.Vehicles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using static LastDelivery.EditorTools.EditorAssetUtil;
using static LastDelivery.EditorTools.GreyboxKit;
using L = LastDelivery.Game.VehicleTrackLayout;

namespace LastDelivery.EditorTools
{
    /// <summary>
    /// Builds the Milestone 3 vehicle test track: a closed pier yard, in daylight (at night under
    /// sodium floodlights when <see cref="Daylight"/> is off).
    /// A dry lane and a hosed-down lane side by side with a brake board and 10 m lines to measure
    /// stops; Belgian block (half dry, half wet) and cobblestone strips; dry and wet skidpads to show
    /// lean and grip; a barrel slalom; a wall to crash into; a parked car to shoot; and a garage bay
    /// that bolts on parts. Enzo starts beside the escape car at the foot of the dry lane.
    /// Batch: -executeMethod LastDelivery.EditorTools.VehicleTrackBuilder.Build
    /// </summary>
    public static class VehicleTrackBuilder
    {
        public const string ScenePath = "Assets/Tests/Scenes/" + L.SceneName + ".unity";
        const string InputActionsPath = "Assets/Data/Input/LastDelivery.inputactions";

        static readonly Color Sodium = new Color(1.0f, 0.58f, 0.22f);

        struct Palette
        {
            public Material yard, dryAsphalt, wetAsphalt, belgian, wetBelgian, cobble, wetConcrete, paint, timber, stone,
                iron, sodiumBulb, bulbOff, barrel, signBoard, warehouse;
        }

        static Palette CreatePalette() => new Palette
        {
            yard = Lit("YardConcrete", new Color(0.2f, 0.19f, 0.18f), 0.35f),
            dryAsphalt = Lit("DryAsphalt", new Color(0.07f, 0.07f, 0.075f), 0.3f),
            wetAsphalt = Lit("WetAsphalt", new Color(0.05f, 0.05f, 0.055f), 0.8f),
            belgian = Lit("BelgianBlock", new Color(0.16f, 0.15f, 0.14f), 0.35f),
            wetBelgian = Lit("WetBelgianBlock", new Color(0.11f, 0.10f, 0.095f), 0.74f),
            cobble = Lit("Cobblestone", new Color(0.19f, 0.17f, 0.15f), 0.3f),
            wetConcrete = Lit("WetConcrete", new Color(0.16f, 0.155f, 0.15f), 0.62f),
            paint = Lit("LinePaint", new Color(0.8f, 0.78f, 0.7f), 0.3f),
            timber = Lit("PierTimber", new Color(0.2f, 0.14f, 0.09f), 0.25f),
            stone = Lit("Stone", new Color(0.32f, 0.30f, 0.27f), 0.3f),
            iron = Lit("CastIron", new Color(0.03f, 0.03f, 0.03f), 0.55f, 0.8f),
            sodiumBulb = Emissive("SodiumBulb", new Color(1f, 0.7f, 0.4f), Sodium, 12f),
            bulbOff = Lit("FloodBulbOff", new Color(0.62f, 0.6f, 0.55f), 0.7f),
            barrel = Lit("OilDrum", new Color(0.25f, 0.12f, 0.06f), 0.4f, 0.6f),
            signBoard = Lit("SignBoard", new Color(0.75f, 0.72f, 0.62f), 0.3f),
            warehouse = Lit("WarehouseBrick", new Color(0.2f, 0.1f, 0.08f), 0.3f),
        };

        /// <summary>The track is lit by day so the cars' handling is easy to see; false brings back the night yard.</summary>
        public static readonly bool Daylight = true;

        [MenuItem("Last Delivery/Build/Vehicle Test Track")]
        public static void Build()
        {
            VehicleData.EnsureAssets();
            CombatData.EnsureAssets();
            var sedan = VehicleData.Sedan;
            if (sedan == null)
                Fail("[Track] Sedan data missing.");
            var onFoot = AssetDatabase.LoadAssetAtPath<OnFootConfig>(ProjectSetup.OnFootConfigPath);
            if (onFoot == null)
                Fail("[Track] OnFootConfig missing; run Configure Project first.");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int env = ProjectSetup.EnvironmentLayer;
            var p = CreatePalette();
            var carMaterials = VehicleKit.Materials.Create();
            var people = CharacterKit.Materials.Create();
            if (Daylight)
                FoundationSceneBuilder.ConfigureDaylight();
            else
                FoundationSceneBuilder.ConfigureEnvironmentLighting();

            var world = new GameObject("World").transform;
            BuildYard(world, p, env);
            BuildLanes(world, p, env);
            BuildSkidpads(world, p, env);
            BuildSlalomAndWall(world, p, env);
            BuildGarage(world, p, env, out Transform garageBay);
            BuildFloodlights(world, p, env);
            BuildWarehouses(world, p, env);

            var cars = new GameObject("Cars").transform;
            var player = VehicleKit.BuildSedan(L.PlayerCarName, cars, L.PlayerCarStart, 0f, sedan, carMaterials,
                new Color(0.3f, 0.31f, 0.32f), "2N 4417", headlightShadows: !Daylight); // grey: lean shows; black at night is a silhouette
            VehicleKit.BuildSedan(L.TargetCarName, cars, L.TargetCar, L.TargetCarYaw, sedan, carMaterials,
                new Color(0.22f, 0.04f, 0.05f), "7B 2210", headlightShadows: false);

            // Load the input asset only now, and again before the systems. Creating materials, meshes
            // and data assets can reload it, and a reference taken before that saves as empty: the
            // first build of this scene left Enzo, the driver and the debug keys with no input at all.
            var inputActions = LoadInputActions();
            var revolver = CombatData.Revolver;
            var tommy = CombatData.TommyGun;
            var enzo = CharacterKit.BuildEnzo(L.EnzoStart, 90f, people, inputActions, onFoot,
                new[] { revolver, tommy }, -1, new[] { revolver, tommy }, out Transform cameraTarget);
            var driver = enzo.gameObject.AddComponent<PlayerDriver>();
            SetField(driver, "inputActions", inputActions);
            CharacterKit.BuildCameras(enzo, cameraTarget, env, farClip: 600f);
            BuildVehicleCamera(driver, inputActions, env);

            var rain = FoundationSceneBuilder.BuildRain();
            // Dry by default so the dry lane is dry; F7 brings the rain. The wet lane and the wet
            // halves are hosed down either way.
            SetField(rain, "intensity", 0f);
            var noir = FoundationSceneBuilder.BuildVolumes(Daylight);
            if (Daylight)
                foreach (var camera in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
                    camera.clearFlags = CameraClearFlags.Skybox;
            inputActions = LoadInputActions();
            BuildSystems(inputActions, enzo, driver, noir, player, garageBay);
            CheckInputWired(inputActions);

            EnsureFolder("Assets/Tests/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            BuildScenes.Apply();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Track] Built {ScenePath}.");
        }

        // ------------------------------------------------------------------ Ground

        static GameObject Slab(string name, Transform parent, float x, float z, float width, float length, Material material,
            int env, SurfaceKind kind, bool wet, float bumps = 0f, float spacing = 0.25f, float top = 0.01f)
        {
            var slab = Box(name, parent, new Vector3(x, top - 0.1f, z), new Vector3(width, 0.2f, length), material, env);
            slab.AddComponent<RoadSurface>().Configure(kind, wet, bumps, spacing);
            return slab;
        }

        static void Paint(Transform parent, string name, float x, float z, float width, float length, Material material)
        {
            var line = Box(name, parent, new Vector3(x, 0.013f, z), new Vector3(width, 0.004f, length), material, 0, collider: false);
            line.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static TextMesh Label(Transform parent, string text, Vector3 position, Quaternion rotation, float size, Color color)
        {
            var go = new GameObject($"Label ({text})");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            var mesh = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh.font = font;
            mesh.text = text;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.fontSize = 64;
            mesh.characterSize = size;
            mesh.color = color;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = font.material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return mesh;
        }

        static void BuildYard(Transform world, Palette p, int env)
        {
            var yard = new GameObject("Pier Yard").transform;
            yard.SetParent(world, false);
            var c = L.YardCenter;
            var s = L.YardSize;
            Slab("Yard Concrete", yard, c.x, c.z, s.x, s.z, p.yard, env, SurfaceKind.Concrete, wet: false, top: 0f);
            // Timber curbs round the edge of the pier.
            float x0 = c.x - s.x * 0.5f, x1 = c.x + s.x * 0.5f, z0 = c.z - s.z * 0.5f, z1 = c.z + s.z * 0.5f;
            Box("Curb (west)", yard, new Vector3(x0 + 0.2f, 0.2f, c.z), new Vector3(0.4f, 0.4f, s.z), p.timber, env);
            Box("Curb (east)", yard, new Vector3(x1 - 0.2f, 0.2f, c.z), new Vector3(0.4f, 0.4f, s.z), p.timber, env);
            Box("Curb (south)", yard, new Vector3(c.x, 0.2f, z0 + 0.2f), new Vector3(s.x, 0.4f, 0.4f), p.timber, env);
            Box("Curb (north)", yard, new Vector3(c.x, 0.2f, z1 - 0.2f), new Vector3(s.x, 0.4f, 0.4f), p.timber, env);
        }

        static void BuildLanes(Transform world, Palette p, int env)
        {
            var lanes = new GameObject("Test Lanes").transform;
            lanes.SetParent(world, false);
            float length = L.LaneHalfLength * 2f;
            Slab("Dry Lane (asphalt)", lanes, L.DryLaneX, 0f, L.LaneWidth, length, p.dryAsphalt, env, SurfaceKind.Asphalt, wet: false);
            Slab("Wet Lane (asphalt, hosed down)", lanes, L.WetLaneX, 0f, L.LaneWidth, length, p.wetAsphalt, env, SurfaceKind.Asphalt, wet: true);
            Slab("Belgian Block (dry)", lanes, L.BelgianBlockX, -L.LaneHalfLength * 0.5f, L.BelgianBlockWidth, L.LaneHalfLength, p.belgian, env,
                SurfaceKind.BelgianBlock, wet: false, bumps: 0.02f, spacing: 0.25f);
            Slab("Belgian Block (wet)", lanes, L.BelgianBlockX, L.LaneHalfLength * 0.5f, L.BelgianBlockWidth, L.LaneHalfLength, p.wetBelgian, env,
                SurfaceKind.BelgianBlock, wet: true, bumps: 0.02f, spacing: 0.25f);
            Slab("Cobblestone", lanes, L.CobbleX, 0f, L.CobbleWidth, length, p.cobble, env, SurfaceKind.Cobblestone, wet: false, bumps: 0.035f, spacing: 0.18f);

            // Brake board, then a line every 10 m across both test lanes.
            var flat = Quaternion.Euler(90f, 0f, 0f);
            foreach (float x in new[] { L.DryLaneX, L.WetLaneX })
            {
                Paint(lanes, "Start Line", x, L.LaneStartZ + 4f, L.LaneWidth, 0.3f, p.paint);
                Paint(lanes, "Brake Line", x, L.BrakeBoardZ, L.LaneWidth, 0.5f, p.paint);
                for (int i = 1; i <= 10; i++)
                {
                    float z = L.BrakeBoardZ + i * 10f;
                    Paint(lanes, $"{i * 10} m", x, z, L.LaneWidth, 0.12f, p.paint);
                    Label(lanes, $"{i * 10}", new Vector3(x - L.LaneWidth * 0.5f + 0.5f, 0.02f, z - 0.6f), flat, 0.05f, new Color(0.8f, 0.78f, 0.7f));
                }
            }
            Paint(lanes, "Dry Lane Edge", L.DryLaneX - L.LaneWidth * 0.5f + 0.1f, 0f, 0.1f, length, p.paint);
            Paint(lanes, "Wet Lane Edge", L.WetLaneX + L.LaneWidth * 0.5f - 0.1f, 0f, 0.1f, length, p.paint);

            // Brake boards stand between the lanes, and the lane names at the start.
            var board = new GameObject("Brake Board").transform;
            board.SetParent(lanes, false);
            board.localPosition = new Vector3(0f, 0f, L.BrakeBoardZ);
            Box("Post", board, new Vector3(0f, 1.2f, 0f), new Vector3(0.12f, 2.4f, 0.12f), p.timber, env);
            Box("Board", board, new Vector3(0f, 2.3f, 0f), new Vector3(1.4f, 0.6f, 0.05f), p.signBoard, env, collider: false);
            Label(board, "BRAKE", new Vector3(0f, 2.3f, -0.04f), Quaternion.identity, 0.06f, new Color(0.6f, 0.08f, 0.05f));
            Label(lanes, "DRY", new Vector3(L.DryLaneX, 0.02f, L.LaneStartZ + 8f), flat, 0.12f, new Color(0.8f, 0.78f, 0.7f));
            Label(lanes, "WET", new Vector3(L.WetLaneX, 0.02f, L.LaneStartZ + 8f), flat, 0.12f, new Color(0.8f, 0.78f, 0.7f));
            Label(lanes, "BELGIAN BLOCK", new Vector3(L.BelgianBlockX, 0.02f, L.LaneStartZ + 8f), flat, 0.07f, new Color(0.8f, 0.78f, 0.7f));
            Label(lanes, "COBBLES", new Vector3(L.CobbleX, 0.02f, L.LaneStartZ + 8f), flat, 0.08f, new Color(0.8f, 0.78f, 0.7f));
        }

        static void BuildSkidpads(Transform world, Palette p, int env)
        {
            var pads = new GameObject("Skidpads").transform;
            pads.SetParent(world, false);
            foreach (var (centre, wet) in new[] { (L.DrySkidpad, false), (L.WetSkidpad, true) })
            {
                string label = wet ? "Wet Skidpad" : "Dry Skidpad";
                Slab(label, pads, centre.x, centre.z, L.SkidpadSize, L.SkidpadSize, wet ? p.wetConcrete : p.yard, env, SurfaceKind.Concrete, wet);
                // A painted circle to follow, and marker posts inside and out.
                for (int i = 0; i < 48; i++)
                {
                    float a = i * Mathf.PI * 2f / 48f;
                    var dash = Box("Circle Dash", pads, centre + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * L.SkidpadRadius + Vector3.up * 0.013f,
                        new Vector3(0.15f, 0.004f, 1.4f), p.paint, 0, collider: false);
                    dash.transform.localRotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg + 90f, 0f);
                }
                for (int i = 0; i < 12; i++)
                {
                    float a = i * Mathf.PI * 2f / 12f;
                    foreach (float r in new[] { L.SkidpadRadius - 4f, L.SkidpadRadius + 4f })
                        Box("Marker", pads, centre + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * r + Vector3.up * 0.4f,
                            new Vector3(0.12f, 0.8f, 0.12f), p.signBoard, env, collider: false);
                }
                Label(pads, wet ? "WET PAD" : "DRY PAD", centre + new Vector3(0f, 0.02f, 0f), Quaternion.Euler(90f, 0f, 0f), 0.15f, new Color(0.8f, 0.78f, 0.7f));
            }
        }

        static void BuildSlalomAndWall(Transform world, Palette p, int env)
        {
            var root = new GameObject("Slalom and Crash Wall").transform;
            root.SetParent(world, false);
            for (int i = 0; i < L.SlalomCount; i++)
            {
                // Oil drums: knock them over if you like.
                var drum = Primitive(PrimitiveType.Cylinder, $"Drum {i + 1}", root, L.SlalomStart + new Vector3(0f, 0.45f, i * L.SlalomSpacing),
                    new Vector3(0.6f, 0.45f, 0.6f), p.barrel, 0, collider: true, isStatic: false);
                var body = drum.AddComponent<Rigidbody>();
                body.mass = 40f;
            }
            var wall = L.CrashWall;
            Box("Crash Wall", root, wall + new Vector3(0f, 1f, 0f), new Vector3(16f, 2f, 1.2f), p.stone, env);
            Box("Crash Wall Pier", root, wall + new Vector3(-8.6f, 1f, -0.6f), new Vector3(1.2f, 2f, 2.4f), p.stone, env);
            Box("Crash Wall Pier", root, wall + new Vector3(8.6f, 1f, -0.6f), new Vector3(1.2f, 2f, 2.4f), p.stone, env);
            Label(root, "CRASH WALL", wall + new Vector3(0f, 1.2f, -0.62f), Quaternion.identity, 0.08f, new Color(0.85f, 0.8f, 0.7f));
            Label(root, "SLALOM", L.SlalomStart + new Vector3(0f, 0.02f, -8f), Quaternion.Euler(90f, 0f, 0f), 0.1f, new Color(0.8f, 0.78f, 0.7f));
        }

        static void BuildGarage(Transform world, Palette p, int env, out Transform bay)
        {
            var g = L.Garage;
            var garage = new GameObject("Garage").transform;
            garage.SetParent(world, false);
            garage.localPosition = g;
            Box("Back Wall", garage, new Vector3(0f, 2.1f, -4.3f), new Vector3(7f, 4.2f, 0.3f), p.warehouse, env);
            Box("West Wall", garage, new Vector3(-3.35f, 2.1f, 0f), new Vector3(0.3f, 4.2f, 8.6f), p.warehouse, env);
            Box("East Wall", garage, new Vector3(3.35f, 2.1f, 0f), new Vector3(0.3f, 4.2f, 8.6f), p.warehouse, env);
            Box("Roof", garage, new Vector3(0f, 4.3f, 0f), new Vector3(7.2f, 0.2f, 8.8f), p.timber, env);
            Box("Sign", garage, new Vector3(0f, 4.8f, 4.3f), new Vector3(3f, 0.6f, 0.1f), p.signBoard, env, collider: false);
            Label(garage, "GARAGE", new Vector3(0f, 4.8f, 4.36f), Quaternion.Euler(0f, 180f, 0f), 0.08f, new Color(0.15f, 0.1f, 0.08f));
            var light = new GameObject("Garage Bulb").AddComponent<Light>();
            light.transform.SetParent(garage, false);
            light.transform.localPosition = new Vector3(0f, 3.9f, 0f);
            light.type = LightType.Point;
            light.range = 9f;
            light.intensity = 6f;
            light.color = new Color(1f, 0.78f, 0.52f);
            bay = garage;
        }

        static void BuildFloodlights(Transform world, Palette p, int env)
        {
            var root = new GameObject("Floodlights").transform;
            root.SetParent(world, false);
            int index = 0;
            void Pole(Vector3 position, bool shadows)
            {
                var pole = new GameObject("Floodlight").transform;
                pole.SetParent(root, false);
                pole.localPosition = position;
                Primitive(PrimitiveType.Cylinder, "Pole", pole, new Vector3(0f, 4f, 0f), new Vector3(0.22f, 4f, 0.22f), p.iron, env);
                Primitive(PrimitiveType.Sphere, "Lamp", pole, new Vector3(0f, 8.05f, 0f), new Vector3(0.5f, 0.3f, 0.5f),
                    Daylight ? p.bulbOff : p.sodiumBulb, env, collider: false);
                var light = new GameObject("Sodium Flood").AddComponent<Light>();
                light.transform.SetParent(pole, false);
                light.transform.localPosition = new Vector3(0f, 7.9f, 0f);
                light.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                light.type = LightType.Spot;
                light.spotAngle = 130f;
                light.innerSpotAngle = 80f;
                light.range = 30f;
                light.intensity = 75f;
                light.color = Sodium;
                light.shadows = shadows ? LightShadows.Hard : LightShadows.None;
                light.enabled = !Daylight; // off by day; the poles stay
                index++;
            }
            for (float z = -160f; z <= 170f; z += 55f)
            {
                Pole(new Vector3(-11f, 0f, z), index % 3 == 0);
                Pole(new Vector3(11f, 0f, z + 27f), false);
            }
            Pole(L.DrySkidpad + new Vector3(0f, 0f, 0f), true);
            Pole(L.WetSkidpad + new Vector3(0f, 0f, 0f), true);
            Pole(L.SlalomStart + new Vector3(-8f, 0f, 45f), false);
            Pole(L.CrashWall + new Vector3(-12f, 0f, -12f), false);
            Pole(L.TargetCar + new Vector3(-6f, 0f, 6f), true);
            Pole(L.Garage + new Vector3(-6f, 0f, 8f), false);
        }

        static void BuildWarehouses(Transform world, Palette p, int env)
        {
            // Silhouettes past the curbs: pier sheds to the east and west, the city beyond.
            var root = new GameObject("Pier Sheds").transform;
            root.SetParent(world, false);
            var random = new System.Random(48);
            for (float z = -190f; z < 200f; z += 60f)
            {
                foreach (float x in new[] { -128f, 108f })
                {
                    float height = 9f + (float)random.NextDouble() * 8f;
                    Box("Shed", root, new Vector3(x, height * 0.5f, z), new Vector3(30f, height, 52f), p.warehouse, env);
                }
            }
        }

        // ------------------------------------------------------------------ Camera and systems

        static InputActionAsset LoadInputActions()
        {
            var inputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            if (inputActions == null)
                Fail($"[Track] Input actions not found at {InputActionsPath}.");
            return inputActions;
        }

        /// <summary>
        /// Sets the input asset again on any component where it came out empty (its keys would do
        /// nothing), says so in the log, and fails the build if it still won't stick.
        /// </summary>
        static void CheckInputWired(InputActionAsset inputActions)
        {
            foreach (var behaviour in Object.FindObjectsByType<MonoBehaviour>())
            {
                var so = new SerializedObject(behaviour);
                var property = so.FindProperty("inputActions");
                if (property == null || property.propertyType != SerializedPropertyType.ObjectReference || property.objectReferenceValue != null)
                    continue;
                Debug.LogWarning($"[Track] {behaviour.GetType().Name} on {behaviour.name} had no input actions; set again.");
                property.objectReferenceValue = inputActions;
                so.ApplyModifiedPropertiesWithoutUndo();
                if (new SerializedObject(behaviour).FindProperty("inputActions").objectReferenceValue == null)
                    Fail($"[Track] {behaviour.GetType().Name} on {behaviour.name} has no input actions.");
            }
        }

        static void BuildVehicleCamera(PlayerDriver driver, InputActionAsset inputActions, int env)
        {
            var rig = new GameObject("Vehicle Camera Rig");
            var target = new GameObject("Vehicle Camera Target").transform;
            target.SetParent(rig.transform, false);
            var cam = CharacterKit.CreateThirdPersonCamera(rig.transform, "CM Vehicle", target, env, 600f,
                shoulder: new Vector3(0f, 0.45f, 0f), distance: 6.4f, fov: 55f, damping: new Vector3(0.2f, 0.35f, 0.3f));
            cam.Priority = 0;
            rig.AddComponent<VehicleCameraRig>().Configure(driver, inputActions, cam, target);
        }

        static void BuildSystems(InputActionAsset inputActions, EnzoController enzo, PlayerDriver driver, Rendering.NoirGradeToggle noir,
            VehicleController player, Transform garage)
        {
            var systems = new GameObject("Game Systems");
            var probe = systems.AddComponent<FrameTimeProbe>();
            var hotkeys = systems.AddComponent<DebugHotkeys>();
            SetField(hotkeys, "inputActions", inputActions);
            SetField(hotkeys, "noirGrade", noir);
            SetField(hotkeys, "frameTimeProbe", probe);

            var effects = systems.AddComponent<CombatEffects>();
            SetField(effects, "impacts", CombatRoomBuilder.BuildImpactParticles(systems.transform));
            SetField(effects, "tracerMaterial", Additive("Tracer", new Color(1f, 0.8f, 0.45f, 0.9f)));

            var combatHud = systems.AddComponent<CombatHud>();
            combatHud.Configure(enzo.GetComponent<PlayerCombat>(), null);
            SetField(combatHud, "showControls", false);
            systems.AddComponent<VehicleHud>().Configure(driver, inputActions);

            garage.gameObject.AddComponent<GarageBay>().Configure(driver, VehicleData.Parts);

            var perf = systems.AddComponent<PerfRun>();
            SetField(perf, "probe", probe);
            SetField(perf, "walker", enzo);
            SetField(perf, "car", player);
            L.Lap(out Vector3[] route, out float[] speeds);
            var so = new SerializedObject(perf);
            var routeProperty = so.FindProperty("route");
            routeProperty.arraySize = route.Length;
            for (int i = 0; i < route.Length; i++)
                routeProperty.GetArrayElementAtIndex(i).vector3Value = route[i];
            var speedProperty = so.FindProperty("routeSpeeds");
            speedProperty.arraySize = speeds.Length;
            for (int i = 0; i < speeds.Length; i++)
                speedProperty.GetArrayElementAtIndex(i).floatValue = speeds[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
