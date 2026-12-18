using System.Collections.Generic;
using LastDelivery.AI;
using LastDelivery.Combat;
using LastDelivery.Core;
using LastDelivery.Diagnostics;
using LastDelivery.Game;
using LastDelivery.NPC;
using LastDelivery.Player;
using LastDelivery.Rendering;
using LastDelivery.UI;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static LastDelivery.EditorTools.EditorAssetUtil;
using static LastDelivery.EditorTools.GreyboxKit;

namespace LastDelivery.EditorTools
{
    /// <summary>
    /// Builds the Milestone 2 combat test room, mirroring mission beat 5: a diner at night with a
    /// counter, booths, pillars and a kitchen door. Two men wait in the back booth; two more arrive
    /// by car. Enzo starts on the sidewalk outside with his .38 holstered.
    /// Batch: -executeMethod LastDelivery.EditorTools.CombatRoomBuilder.Build
    /// </summary>
    public static class CombatRoomBuilder
    {
        public const string ScenePath = "Assets/Tests/Scenes/Combat_Diner.unity";
        const string InputActionsPath = "Assets/Data/Input/LastDelivery.inputactions";

        // The dining room spans x -8..8, z -5.5..5.5; the kitchen is behind it (z 5.5..9.5).
        const float HalfWidth = 8f;
        const float FrontZ = -5.5f;
        const float BackZ = 5.5f;
        const float KitchenBackZ = 9.5f;
        const float KitchenRightX = 1f;
        const float WallHeight = 3.4f;
        const float Thick = 0.25f;
        const float SillHeight = 0.9f;
        const float WindowTop = 2.6f;
        const float DoorMinX = 2.5f, DoorMaxX = 3.9f, DoorHeight = 2.3f;
        const float KitchenDoorMinX = -3.6f, KitchenDoorMaxX = -2.4f;
        const float CurbZ = -9f;
        const float RoadY = -0.12f;
        const float CarLaneZ = -12f;

        static readonly Color Incandescent = new Color(1.0f, 0.78f, 0.52f);
        static readonly Color Sodium = new Color(1.0f, 0.58f, 0.22f);

        struct Palette
        {
            public Material floor, wall, wainscot, ceiling, counterFront, counterTop, chrome, vinyl, tableTop, wood,
                steel, glass, fixture, neon, sidewalk, road, brick, carBody, headlight, tyre, firstAid, ownerApron;
        }

        static Palette CreatePalette() => new Palette
        {
            floor = Lit("DinerFloor", new Color(0.42f, 0.4f, 0.37f), 0.62f),
            wall = Lit("DinerWall", new Color(0.55f, 0.5f, 0.4f), 0.3f),
            wainscot = Lit("DinerWainscot", new Color(0.1f, 0.2f, 0.15f), 0.45f),
            ceiling = Lit("DinerCeiling", new Color(0.45f, 0.42f, 0.36f), 0.2f),
            counterFront = Lit("CounterFront", new Color(0.3f, 0.06f, 0.05f), 0.5f),
            counterTop = Lit("CounterTop", new Color(0.8f, 0.78f, 0.72f), 0.7f),
            chrome = Lit("Chrome", new Color(0.7f, 0.7f, 0.72f), 0.85f, 1f),
            vinyl = Lit("BoothVinyl", new Color(0.45f, 0.06f, 0.05f), 0.55f),
            tableTop = Lit("TableTop", new Color(0.72f, 0.7f, 0.64f), 0.6f),
            wood = Lit("DarkWood", new Color(0.18f, 0.1f, 0.06f), 0.4f),
            steel = Lit("KitchenSteel", new Color(0.5f, 0.5f, 0.52f), 0.6f, 0.9f),
            glass = Glass("WindowGlass", new Color(0.55f, 0.65f, 0.7f, 0.16f)),
            fixture = Emissive("CeilingFixture", new Color(1f, 0.9f, 0.75f), Incandescent, 6f),
            neon = Emissive("NeonRed", new Color(0.6f, 0.05f, 0.05f), new Color(1f, 0.08f, 0.06f), 8f),
            sidewalk = Lit("WetConcrete", new Color(0.16f, 0.155f, 0.15f), 0.62f),
            road = Lit("WetAsphalt", new Color(0.05f, 0.05f, 0.055f), 0.8f),
            brick = Lit("Brick", new Color(0.25f, 0.11f, 0.08f), 0.35f),
            carBody = Lit("CarBlackPaint", new Color(0.015f, 0.015f, 0.018f), 0.88f, 0.5f),
            headlight = Emissive("Headlight", Color.white, new Color(1f, 0.9f, 0.72f), 10f),
            tyre = Lit("Tyre", new Color(0.02f, 0.02f, 0.02f), 0.3f),
            firstAid = Lit("FirstAidTin", new Color(0.75f, 0.72f, 0.66f), 0.5f),
            ownerApron = Lit("Apron", new Color(0.8f, 0.8f, 0.76f), 0.3f),
        };

        [MenuItem("Last Delivery/Build/Combat Test Room (Diner)")]
        public static void Build()
        {
            CombatData.EnsureAssets();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int env = ProjectSetup.EnvironmentLayer;
            var p = CreatePalette();
            var people = CharacterKit.Materials.Create();

            FoundationSceneBuilder.ConfigureEnvironmentLighting();

            var world = new GameObject("World").transform;
            BuildShell(world, p, env);
            BuildFrontWall(world, p, env);
            BuildKitchen(world, p, env);
            BuildCounter(world, p, env);
            BuildBooths(world, p, env);
            BuildFurniture(world, p, env);
            BuildStreet(world, p, env);
            BuildLights(world, p, env);
            var car = BuildCar(world, p, env);
            BuildCoverPoints(world);
            var kitsRoot = BuildFirstAid(world, p);
            BuildNavMesh(world);

            var inputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            if (inputActions == null)
                Fail($"[Diner] Input actions not found at {InputActionsPath}.");
            var onFoot = AssetDatabase.LoadAssetAtPath<OnFootConfig>(ProjectSetup.OnFootConfigPath);
            if (onFoot == null)
                Fail("[Diner] OnFootConfig missing; run Configure Project first.");
            var revolver = CombatData.Revolver;
            var tommy = CombatData.TommyGun;
            if (revolver == null || tommy == null || CombatData.Gunman == null || CombatData.Heavy == null)
                Fail("[Diner] Weapon or enemy data missing.");

            var enzo = CharacterKit.BuildEnzo(new Vector3(3.2f, 0.05f, -7.6f), 0f, people, inputActions, onFoot,
                new[] { revolver }, -1, new[] { revolver, tommy }, out Transform cameraTarget);
            CharacterKit.BuildCameras(enzo, cameraTarget, env, farClip: 150f);

            var enemies = new GameObject("Enemies").transform;
            // The back booth. With a sitting clip they sit facing each other at its aisle end and step
            // out to its open end when the fight starts; without one they stand there talking.
            var standAt = new[] { new Vector3(4.6f, 0f, 3.8f), new Vector3(4.7f, 0f, 4.9f) };
            bool sit = HumanoidAnimator.Choose()?.sit != null;
            var first = new[]
            {
                sit ? CharacterKit.BuildEnemy("Gunman (booth, 1)", enemies, BackBoothSeat(-1), 0f, CombatData.Gunman, people, false, 11)
                    : CharacterKit.BuildEnemy("Gunman (booth, 1)", enemies, standAt[0], 220f, CombatData.Gunman, people, false, 11),
                sit ? CharacterKit.BuildEnemy("Gunman (booth, 2)", enemies, BackBoothSeat(1), 180f, CombatData.Gunman, people, false, 12)
                    : CharacterKit.BuildEnemy("Gunman (booth, 2)", enemies, standAt[1], 250f, CombatData.Gunman, people, false, 12),
            };
            if (sit)
                for (int i = 0; i < first.Length; i++)
                    first[i].Seat(standAt[i]);
            // The car: they wait inactive on the sidewalk where the car will stop.
            var second = new[]
            {
                CharacterKit.BuildEnemy("Heavy (car)", enemies, new Vector3(5.6f, 0f, -10.2f), 0f, CombatData.Heavy, people, true, 21),
                CharacterKit.BuildEnemy("Gunman (car)", enemies, new Vector3(7.6f, 0f, -10.2f), 0f, CombatData.Gunman, people, true, 22),
            };
            foreach (var e in second)
                e.gameObject.SetActive(false);

            var owner = BuildOwner(world, p, people);

            var noir = FoundationSceneBuilder.BuildVolumes();
            BuildSystems(inputActions, enzo, noir, first, second, car, owner);

            EnsureFolder("Assets/Tests/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            BuildScenes.Apply();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Diner] Built {ScenePath}");
        }

        // ------------------------------------------------------------------ Room

        static void BuildShell(Transform world, Palette p, int env)
        {
            var shell = new GameObject("Diner Shell").transform;
            shell.SetParent(world, false);
            float depth = BackZ - FrontZ;
            Box("Floor", shell, new Vector3(0f, -0.1f, 0f), new Vector3(HalfWidth * 2f, 0.2f, depth), p.floor, env);
            Box("Ceiling", shell, new Vector3(0f, WallHeight + 0.1f, (KitchenBackZ + FrontZ) * 0.5f),
                new Vector3(HalfWidth * 2f + Thick * 2f, 0.2f, KitchenBackZ - FrontZ + Thick), p.ceiling, env);
            // Side walls run the length of the dining room and kitchen on the left.
            Box("Left Wall", shell, new Vector3(-HalfWidth - Thick * 0.5f, WallHeight * 0.5f, (KitchenBackZ + FrontZ) * 0.5f),
                new Vector3(Thick, WallHeight, KitchenBackZ - FrontZ), p.wall, env);
            Box("Right Wall", shell, new Vector3(HalfWidth + Thick * 0.5f, WallHeight * 0.5f, 0f),
                new Vector3(Thick, WallHeight, depth), p.wall, env);
            Box("Left Wainscot", shell, new Vector3(-HalfWidth + 0.01f, 0.5f, 0f), new Vector3(0.03f, 1f, depth), p.wainscot, env, collider: false);
            Box("Right Wainscot", shell, new Vector3(HalfWidth - 0.01f, 0.5f, 0f), new Vector3(0.03f, 1f, depth), p.wainscot, env, collider: false);

            // Back wall with the kitchen door.
            WallX("Back Wall (left)", shell, -HalfWidth, KitchenDoorMinX, BackZ, p.wall, env);
            WallX("Back Wall (right)", shell, KitchenDoorMaxX, HalfWidth, BackZ, p.wall, env);
            Box("Kitchen Door Lintel", shell, new Vector3((KitchenDoorMinX + KitchenDoorMaxX) * 0.5f, (DoorHeight + WallHeight) * 0.5f, BackZ + Thick * 0.5f),
                new Vector3(KitchenDoorMaxX - KitchenDoorMinX, WallHeight - DoorHeight, Thick), p.wall, env);
        }

        static void WallX(string name, Transform parent, float x0, float x1, float z, Material material, int env, float y0 = 0f, float y1 = WallHeight)
        {
            Box(name, parent, new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, z + Thick * 0.5f * Mathf.Sign(z)),
                new Vector3(x1 - x0, y1 - y0, Thick), material, env);
        }

        static void BuildFrontWall(Transform world, Palette p, int env)
        {
            var front = new GameObject("Front Wall").transform;
            front.SetParent(world, false);
            int glassLayer = ProjectSetup.GlassLayer;

            // Solid below the windows and above them; the door is a gap.
            WallX("Sill (left)", front, -HalfWidth, DoorMinX, FrontZ, p.brick, env, 0f, SillHeight);
            WallX("Sill (right)", front, DoorMaxX, HalfWidth, FrontZ, p.brick, env, 0f, SillHeight);
            WallX("Header (left)", front, -HalfWidth, DoorMinX, FrontZ, p.brick, env, WindowTop, WallHeight);
            WallX("Header (right)", front, DoorMaxX, HalfWidth, FrontZ, p.brick, env, WindowTop, WallHeight);
            WallX("Door Lintel", front, DoorMinX, DoorMaxX, FrontZ, p.brick, env, DoorHeight, WallHeight);

            // Windows: glass panes between mullions. Glass stops people, not bullets or eyes.
            float z = FrontZ - Thick * 0.5f;
            foreach (var (x0, x1) in new[] { (-HalfWidth, DoorMinX), (DoorMaxX, HalfWidth) })
            {
                int panes = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 2.2f));
                float width = (x1 - x0) / panes;
                for (int i = 0; i < panes; i++)
                {
                    float a = x0 + i * width;
                    Box("Mullion", front, new Vector3(a, (SillHeight + WindowTop) * 0.5f, z), new Vector3(0.12f, WindowTop - SillHeight, Thick), p.wood, env);
                    Box("Window Glass", front, new Vector3(a + width * 0.5f, (SillHeight + WindowTop) * 0.5f, z),
                        new Vector3(width, WindowTop - SillHeight, 0.03f), p.glass, glassLayer);
                }
                Box("Mullion", front, new Vector3(x1, (SillHeight + WindowTop) * 0.5f, z), new Vector3(0.12f, WindowTop - SillHeight, Thick), p.wood, env);
            }

            // The sign over the door.
            Box("Sign Board", front, new Vector3((DoorMinX + DoorMaxX) * 0.5f - 1.5f, WallHeight + 0.5f, FrontZ - 0.4f),
                new Vector3(5f, 0.9f, 0.12f), p.wood, env, collider: false);
            Box("Neon (DINER)", front, new Vector3((DoorMinX + DoorMaxX) * 0.5f - 1.5f, WallHeight + 0.5f, FrontZ - 0.48f),
                new Vector3(4.2f, 0.35f, 0.04f), p.neon, env, collider: false);
        }

        static void BuildKitchen(Transform world, Palette p, int env)
        {
            var kitchen = new GameObject("Kitchen").transform;
            kitchen.SetParent(world, false);
            float depth = KitchenBackZ - BackZ;
            float midZ = (KitchenBackZ + BackZ) * 0.5f;
            Box("Kitchen Floor", kitchen, new Vector3((-HalfWidth + KitchenRightX) * 0.5f, -0.1f, midZ),
                new Vector3(KitchenRightX + HalfWidth, 0.2f, depth + Thick * 2f), p.floor, env);
            WallX("Kitchen Back Wall", kitchen, -HalfWidth, KitchenRightX, KitchenBackZ, p.wall, env);
            Box("Kitchen Side Wall", kitchen, new Vector3(KitchenRightX + Thick * 0.5f, WallHeight * 0.5f, midZ),
                new Vector3(Thick, WallHeight, depth + Thick * 2f), p.wall, env);
            Box("Prep Table", kitchen, new Vector3(-3.5f, 0.475f, 7.5f), new Vector3(3f, 0.95f, 0.7f), p.steel, env);
            Box("Stove", kitchen, new Vector3(-6.8f, 0.5f, 9.0f), new Vector3(2f, 1f, 0.8f), p.steel, env);
            Box("Shelving", kitchen, new Vector3(-0.2f, 1f, 8.9f), new Vector3(1.6f, 2f, 0.6f), p.steel, env);
        }

        static void BuildCounter(Transform world, Palette p, int env)
        {
            var counter = new GameObject("Counter").transform;
            counter.SetParent(world, false);
            const float height = 1.05f;
            // Main run along the room, open at the left wall so there's a way round behind it.
            Box("Counter", counter, new Vector3(-2.75f, height * 0.5f, 1.35f), new Vector3(8.5f, height, 0.7f), p.counterFront, env);
            Box("Counter Top", counter, new Vector3(-2.75f, height + 0.02f, 1.3f), new Vector3(8.6f, 0.04f, 0.85f), p.counterTop, env, collider: false);
            // Return toward the back wall, open at the end.
            Box("Counter Return", counter, new Vector3(1.15f, height * 0.5f, 2.6f), new Vector3(0.7f, height, 1.8f), p.counterFront, env);
            Box("Counter Return Top", counter, new Vector3(1.15f, height + 0.02f, 2.6f), new Vector3(0.85f, 0.04f, 1.9f), p.counterTop, env, collider: false);
            // Back bar: high shelves either side of the kitchen door.
            Box("Back Bar (left)", counter, new Vector3(-5.9f, 0.95f, 5.15f), new Vector3(4.2f, 1.9f, 0.5f), p.wood, env);
            Box("Back Bar (right)", counter, new Vector3(-1.0f, 0.95f, 5.15f), new Vector3(2.6f, 1.9f, 0.5f), p.wood, env);
            for (int i = 0; i < 6; i++)
            {
                float x = -6.2f + i * 1.25f;
                Primitive(PrimitiveType.Cylinder, "Stool", counter, new Vector3(x, 0.38f, 0.55f), new Vector3(0.38f, 0.38f, 0.38f), p.chrome, env);
                Primitive(PrimitiveType.Cylinder, "Stool Seat", counter, new Vector3(x, 0.78f, 0.55f), new Vector3(0.42f, 0.03f, 0.42f), p.vinyl, env, collider: false);
            }
        }

        public static readonly Vector3 BackBoothCenter = new Vector3(6.65f, 0f, 4.3f);
        /// <summary>How far in from the booth's aisle end the seated men sit, and in from the seat's middle toward the table.</summary>
        public const float SeatInset = 0.7f, SeatForward = 0.1f;

        /// <summary>Where a man sits on the back booth's bench on <paramref name="side"/> (-1 the door side, 1 the far side), facing the table.</summary>
        public static Vector3 BackBoothSeat(float side) =>
            BackBoothCenter + new Vector3(-1.3f + SeatInset, 0f, side * (0.75f - SeatForward));

        static void BuildBooths(Transform world, Palette p, int env)
        {
            var booths = new GameObject("Booths").transform;
            booths.SetParent(world, false);
            // Along the right wall: seat backs face the front door, so they're cover against it.
            foreach (float z in new[] { -2.6f, 0.9f, BackBoothCenter.z })
                Booth(booths, p, env, new Vector3(6.65f, 0f, z), alongX: false, length: 2.6f);
            // Along the front windows: seat backs face the door's side of the room.
            foreach (float x in new[] { -6.2f, -2.8f })
                Booth(booths, p, env, new Vector3(x, 0f, -4.25f), alongX: true, length: 2.3f);
        }

        /// <summary>Two high-backed benches facing each other across a table.</summary>
        static void Booth(Transform parent, Palette p, int env, Vector3 center, bool alongX, float length)
        {
            var booth = new GameObject("Booth").transform;
            booth.SetParent(parent, false);
            booth.localPosition = center;
            booth.localRotation = Quaternion.Euler(0f, alongX ? 90f : 0f, 0f);
            // Local frame: benches along local X (length), facing each other along local Z.
            foreach (float side in new[] { -1f, 1f })
            {
                Box("Seat", booth, new Vector3(0f, 0.22f, side * 0.75f), new Vector3(length, 0.45f, 0.5f), p.vinyl, env);
                Box("Seat Back", booth, new Vector3(0f, 0.6f, side * 1.0f), new Vector3(length, 1.2f, 0.16f), p.vinyl, env);
            }
            Box("Table", booth, new Vector3(0.1f, 0.74f, 0f), new Vector3(length - 0.6f, 0.05f, 0.75f), p.tableTop, env);
            Box("Table Leg", booth, new Vector3(0.1f, 0.36f, 0f), new Vector3(0.1f, 0.72f, 0.1f), p.chrome, env, collider: false);
        }

        static void BuildFurniture(Transform world, Palette p, int env)
        {
            var furniture = new GameObject("Furniture").transform;
            furniture.SetParent(world, false);
            Box("Pillar (left)", furniture, new Vector3(-2.6f, WallHeight * 0.5f, -1.0f), new Vector3(0.5f, WallHeight, 0.5f), p.wall, env);
            Box("Pillar (right)", furniture, new Vector3(3.0f, WallHeight * 0.5f, 0.4f), new Vector3(0.5f, WallHeight, 0.5f), p.wall, env);
            Box("Cashier Stand", furniture, new Vector3(1.0f, 0.575f, -3.1f), new Vector3(1.5f, 1.15f, 0.6f), p.counterFront, env);
            Box("Cash Register", furniture, new Vector3(0.8f, 1.3f, -3.1f), new Vector3(0.4f, 0.3f, 0.35f), p.chrome, env, collider: false);
            Box("Jukebox", furniture, new Vector3(7.3f, 0.8f, -4.9f), new Vector3(0.9f, 1.6f, 0.6f), p.wood, env);
            Box("Jukebox Glow", furniture, new Vector3(7.3f, 1.2f, -4.58f), new Vector3(0.6f, 0.4f, 0.02f), p.fixture, env, collider: false);
        }

        static void BuildStreet(Transform world, Palette p, int env)
        {
            var street = new GameObject("Street").transform;
            street.SetParent(world, false);
            // Runs under the front wall so the doorway has a floor.
            Box("Sidewalk", street, new Vector3(0f, -0.1f, (FrontZ + CurbZ) * 0.5f), new Vector3(60f, 0.2f, FrontZ - CurbZ), p.sidewalk, env);
            Box("Road", street, new Vector3(0f, RoadY - 0.1f, CurbZ - 5f), new Vector3(60f, 0.2f, 10f), p.road, env);
            // The buildings either side of the diner.
            Box("Building (left)", street, new Vector3(-HalfWidth - 6f - Thick, 6f, 2f), new Vector3(12f, 12f, 15f), p.brick, env);
            Box("Building (right)", street, new Vector3(HalfWidth + 6f + Thick, 6f, 2f), new Vector3(12f, 12f, 15f), p.brick, env);
            Box("Diner Upper Floors", street, new Vector3(0f, WallHeight + 4.2f, 2f), new Vector3(HalfWidth * 2f + Thick * 2f, 8f, 15f), p.brick, env);
            // The far side of the street.
            Box("Opposite Buildings", street, new Vector3(0f, 6f, CurbZ - 14f), new Vector3(60f, 12f, 4f), p.brick, env);
        }

        static void BuildLights(Transform world, Palette p, int env)
        {
            var lights = new GameObject("Lights").transform;
            lights.SetParent(world, false);
            var positions = new[]
            {
                new Vector3(-5f, 0f, -2.5f), new Vector3(0f, 0f, -2.5f), new Vector3(5f, 0f, -2.5f),
                new Vector3(-5f, 0f, 3f), new Vector3(0f, 0f, 3f), new Vector3(5.5f, 0f, 2.5f),
            };
            for (int i = 0; i < positions.Length; i++)
            {
                Vector3 at = positions[i] + Vector3.up * (WallHeight - 0.25f);
                Primitive(PrimitiveType.Sphere, "Fixture", lights, at + Vector3.up * 0.1f, new Vector3(0.35f, 0.2f, 0.35f), p.fixture, env, collider: false);
                // Two of the six cast shadows: enough for the room to read, cheap on the Low preset.
                Point(lights, "Ceiling Light", at, Incandescent, 5f, 7.5f, i == 1 || i == 5);
            }
            Point(lights, "Kitchen Light", new Vector3(-3.5f, WallHeight - 0.3f, 7.5f), new Color(0.85f, 0.92f, 1f), 4f, 7f, false);
            Point(lights, "Neon Glow", new Vector3(1.7f, WallHeight + 0.4f, FrontZ - 0.9f), new Color(1f, 0.1f, 0.08f), 3f, 6f, false);

            var lamp = new GameObject("Street Lamp Light").AddComponent<Light>();
            lamp.transform.SetParent(lights, false);
            lamp.transform.SetPositionAndRotation(new Vector3(-4f, 4.4f, CurbZ + 0.6f), Quaternion.Euler(90f, 0f, 0f));
            lamp.type = LightType.Spot;
            lamp.spotAngle = 125f;
            lamp.innerSpotAngle = 70f;
            lamp.range = 14f;
            lamp.intensity = 20f;
            lamp.color = Sodium;
            lamp.shadows = LightShadows.Hard;
            Primitive(PrimitiveType.Cylinder, "Lamp Post", lights, new Vector3(-4f, 2.2f, CurbZ + 0.3f), new Vector3(0.16f, 2.2f, 0.16f), p.steel, env);

            var probe = new GameObject("Reflection Probe").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(lights, false);
            probe.transform.position = new Vector3(0f, 1.7f, 0f);
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            probe.size = new Vector3(HalfWidth * 2f, WallHeight, BackZ - FrontZ);
            probe.boxProjection = true;
            probe.resolution = 128;
            probe.hdr = true;
        }

        static void Point(Transform parent, string name, Vector3 position, Color color, float intensity, float range, bool shadows)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.position = position;
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        }

        static Transform BuildCar(Transform world, Palette p, int env)
        {
            var car = new GameObject("Gang Car (greybox)").transform;
            car.SetParent(world, false);
            car.position = new Vector3(28f, RoadY, CarLaneZ);
            car.rotation = Quaternion.Euler(0f, -90f, 0f);

            Box("Body", car, new Vector3(0f, 0.72f, 0f), new Vector3(1.9f, 0.8f, 5.0f), p.carBody, env, isStatic: false);
            Box("Cabin", car, new Vector3(0f, 1.42f, -0.3f), new Vector3(1.7f, 0.65f, 2.4f), p.carBody, env, isStatic: false);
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
                beam.range = 25f;
                beam.intensity = 30f;
                beam.color = new Color(1f, 0.88f, 0.7f);
                beam.shadows = LightShadows.None;
            }
            // Off while the car is away; switched on when it stops so the men walk around it.
            var obstacle = car.gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = new Vector3(0f, 0.8f, 0f);
            obstacle.size = new Vector3(1.9f, 1.6f, 5f);
            obstacle.carving = true;
            obstacle.enabled = false;
            return car;
        }

        // ------------------------------------------------------------------ Gameplay

        static void BuildCoverPoints(Transform world)
        {
            var root = new GameObject("Cover Points").transform;
            root.SetParent(world, false);
            var toFront = Vector3.back;
            // Behind the counter, facing the room.
            foreach (float x in new[] { -6.2f, -4.2f, -2.2f, -0.3f })
                Cover(root, new Vector3(x, 0f, 2.15f), toFront, true);
            Cover(root, new Vector3(0.4f, 0f, 2.9f), Vector3.right, true);
            // Between the right-hand booths, behind the seat backs.
            foreach (float z in new[] { -0.85f, 2.6f })
            {
                Cover(root, new Vector3(5.9f, 0f, z), toFront, true);
                Cover(root, new Vector3(7.4f, 0f, z), toFront, true);
            }
            // Between the window booths, facing the door side.
            Cover(root, new Vector3(-4.5f, 0f, -4.6f), Vector3.right, true);
            // Behind the pillars: step out either side.
            Cover(root, new Vector3(3.0f, 0f, 1.05f), toFront, false, new Vector3(0.7f, 0f, 0f));
            Cover(root, new Vector3(-2.6f, 0f, -0.35f), toFront, false, new Vector3(-0.7f, 0f, 0f));
            Cover(root, new Vector3(-2.6f, 0f, -1.65f), Vector3.forward, false, new Vector3(0.7f, 0f, 0f));
            // Beside the kitchen door, and behind the prep table.
            Cover(root, new Vector3(-4.3f, 0f, 6.0f), toFront, false, new Vector3(-1.0f, 0f, 0f));
            Cover(root, new Vector3(-1.7f, 0f, 6.0f), toFront, false, new Vector3(1.0f, 0f, 0f));
            Cover(root, new Vector3(-3.5f, 0f, 8.2f), toFront, true);
            // Cashier stand: cover from either side.
            Cover(root, new Vector3(1.0f, 0f, -2.5f), toFront, true);
            Cover(root, new Vector3(1.0f, 0f, -3.7f), Vector3.forward, true);
            // Outside: under the windows, and behind the car once it has stopped.
            foreach (float x in new[] { -6.5f, -3f, 0.5f, 5.5f, 7.2f })
                Cover(root, new Vector3(x, 0f, FrontZ - Thick - 0.55f), Vector3.forward, true);
            foreach (float x in new[] { 5f, 8f })
                Cover(root, new Vector3(x, RoadY, CarLaneZ - 1.5f), Vector3.forward, true);
        }

        static void Cover(Transform parent, Vector3 position, Vector3 forward, bool low, Vector3? peek = null)
        {
            var go = new GameObject(low ? "Cover (low)" : "Cover (high)");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, Vector3.up));
            var point = go.AddComponent<CoverPoint>();
            point.Configure(low, peek ?? new Vector3(0.7f, 0f, 0f));
        }

        static Transform BuildFirstAid(Transform world, Palette p)
        {
            var root = new GameObject("First Aid").transform;
            root.SetParent(world, false);
            foreach (var (position, wallYaw) in new[] { (new Vector3(-7.55f, 0f, -1.2f), 90f), (new Vector3(-7.55f, 0f, 7.2f), 90f) })
            {
                var kit = new GameObject("First Aid Kit").transform;
                kit.SetParent(root, false);
                kit.SetPositionAndRotation(position, Quaternion.Euler(0f, wallYaw, 0f));
                kit.gameObject.AddComponent<FirstAidKit>();
                Box("Tin", kit, new Vector3(0f, 1.3f, -0.3f), new Vector3(0.4f, 0.3f, 0.12f), p.firstAid, 0, collider: false, isStatic: false);
                Box("Cross (v)", kit, new Vector3(0f, 1.3f, -0.37f), new Vector3(0.06f, 0.2f, 0.02f), p.neon, 0, collider: false, isStatic: false);
                Box("Cross (h)", kit, new Vector3(0f, 1.3f, -0.37f), new Vector3(0.2f, 0.06f, 0.02f), p.neon, 0, collider: false, isStatic: false);
            }
            return root;
        }

        static Intimidatable BuildOwner(Transform world, Palette p, CharacterKit.Materials people)
        {
            int layer = ProjectSetup.CharactersLayer;
            var owner = new GameObject("Owner (civilian)") { layer = layer };
            owner.transform.SetParent(world, false);
            owner.transform.SetPositionAndRotation(new Vector3(-1.6f, 0f, 3.2f), Quaternion.Euler(0f, 180f, 0f));
            var damageable = owner.AddComponent<Damageable>();
            var so = new SerializedObject(damageable);
            so.FindProperty("faction").enumValueIndex = (int)Faction.Civilian;
            so.ApplyModifiedPropertiesWithoutUndo();
            var civilian = owner.AddComponent<Civilian>();
            if (HumanoidKit.Available(out GameObject model, out RuntimeAnimatorController animator))
            {
                var outfit = people.Outfit(p.ownerApron);
                outfit.hat = null; // works bareheaded
                HumanoidKit.Build(owner.transform, model, animator, outfit, layer, damageable, null, liveParts: true);
            }
            else
            {
                var body = Primitive(PrimitiveType.Capsule, "Body", owner.transform, new Vector3(0f, 0.85f, 0f), new Vector3(0.62f, 0.85f, 0.62f), p.ownerApron, layer, collider: true, isStatic: false);
                var head = Primitive(PrimitiveType.Sphere, "Head", owner.transform, new Vector3(0f, 1.62f, 0f), Vector3.one * 0.26f, people.skin, layer, collider: true, isStatic: false);
                body.AddComponent<Hitbox>().Set(damageable, HitZone.Body);
                head.AddComponent<Hitbox>().Set(damageable, HitZone.Head);
                SetField(civilian, "body", body.transform);
            }
            var intimidatable = owner.AddComponent<Intimidatable>();
            var anchor = new GameObject("Meter Anchor").transform;
            anchor.SetParent(owner.transform, false);
            anchor.localPosition = new Vector3(0f, 2.1f, 0f);
            SetField(intimidatable, "meterAnchor", anchor);
            var lines = new SerializedObject(intimidatable);
            var scared = lines.FindProperty("scaredLines");
            var texts = new[] { "Hey, hey! Easy with that thing!", "I don't want no trouble, mister!" };
            scared.arraySize = texts.Length;
            for (int i = 0; i < texts.Length; i++)
                scared.GetArrayElementAtIndex(i).stringValue = texts[i];
            lines.ApplyModifiedPropertiesWithoutUndo();
            return intimidatable;
        }

        static void BuildNavMesh(Transform world)
        {
            var surface = world.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            // Scenery and glass shape the nav mesh; people and the moving car don't.
            surface.layerMask = (1 << ProjectSetup.EnvironmentLayer) | (1 << ProjectSetup.GlassLayer) | 1;
            surface.agentTypeID = 0;
            world.gameObject.AddComponent<RuntimeNavMesh>();
        }

        static void BuildSystems(InputActionAsset inputActions, EnzoController enzo, NoirGradeToggle noir,
            EnemyBrain[] first, EnemyBrain[] second, Transform car, Intimidatable owner)
        {
            var systems = new GameObject("Game Systems");
            var probe = systems.AddComponent<FrameTimeProbe>();
            var hotkeys = systems.AddComponent<DebugHotkeys>();
            SetField(hotkeys, "inputActions", inputActions);
            SetField(hotkeys, "noirGrade", noir);
            SetField(hotkeys, "frameTimeProbe", probe);

            var effects = systems.AddComponent<CombatEffects>();
            SetField(effects, "impacts", BuildImpactParticles(systems.transform));
            SetField(effects, "tracerMaterial", Additive("Tracer", new Color(1f, 0.8f, 0.45f, 0.9f)));

            var director = systems.AddComponent<CombatRoomDirector>();
            var zone = new Bounds(new Vector3(0f, 1.5f, (FrontZ + BackZ) * 0.5f + 0.5f), new Vector3(HalfWidth * 2f, 3f, BackZ - FrontZ - 1f));
            director.Configure(inputActions, enzo, first, second, zone, car, new Vector3(6.5f, RoadY, CarLaneZ), owner);

            var hud = systems.AddComponent<CombatHud>();
            hud.Configure(enzo.GetComponent<PlayerCombat>(), director);

            var perf = systems.AddComponent<PerfRun>();
            SetField(perf, "probe", probe);
            SetField(perf, "walker", enzo);
            SetField(perf, "combat", true);
            SetField(perf, "sweepDegrees", 25f);
            // Just inside the door, looking down the room at the booths and the counter.
            var start = new GameObject("Perf Run Start").transform;
            start.SetParent(systems.transform, false);
            start.SetPositionAndRotation(new Vector3(2.0f, 0.05f, -2.0f), Quaternion.Euler(0f, 20f, 0f));
            SetField(perf, "startPoint", start);
        }

        internal static ParticleSystem BuildImpactParticles(Transform parent)
        {
            var go = new GameObject("Impact Particles");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600;
            main.gravityModifier = 0.6f;
            main.startLifetime = 0.5f;
            main.startSpeed = 0f;
            main.playOnAwake = true;
            main.loop = true;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;
            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.4f));
            var colorOverLife = ps.colorOverLifetime;
            colorOverLife.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            colorOverLife.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = TransparentParticle("ImpactPuff", SoftDotTexture(), Color.white);
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }
    }
}
