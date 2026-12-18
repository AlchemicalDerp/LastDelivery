using LastDelivery.AI;
using LastDelivery.CameraRig;
using LastDelivery.Characters;
using LastDelivery.Combat;
using LastDelivery.Player;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using static LastDelivery.EditorTools.EditorAssetUtil;
using static LastDelivery.EditorTools.GreyboxKit;

namespace LastDelivery.EditorTools
{
    /// <summary>
    /// Builds people for test scenes: Enzo with his guns and the third-person cameras, gang enemies,
    /// and the gun models. People use the rigged model through <see cref="HumanoidKit"/> when it has
    /// been imported, and fall back to greybox capsules when it hasn't.
    /// </summary>
    public static class CharacterKit
    {
        public struct Materials
        {
            public Material coat, skin, gunMetal, gunWood, enemyCoat, heavyCoat, hat, trousers, shoes;

            public static Materials Create() => new Materials
            {
                coat = Lit("Coat", new Color(0.09f, 0.09f, 0.1f), 0.25f),
                skin = Lit("Skin", new Color(0.62f, 0.47f, 0.38f), 0.35f),
                gunMetal = Lit("GunMetal", new Color(0.07f, 0.07f, 0.08f), 0.55f, 0.8f),
                gunWood = Lit("GunWood", new Color(0.22f, 0.12f, 0.06f), 0.45f),
                enemyCoat = Lit("EnemyCoat", new Color(0.2f, 0.17f, 0.13f), 0.25f),
                heavyCoat = Lit("HeavyCoat", new Color(0.13f, 0.15f, 0.2f), 0.25f),
                hat = Lit("Hat", new Color(0.06f, 0.06f, 0.06f), 0.2f),
                trousers = Lit("Trousers", new Color(0.11f, 0.11f, 0.12f), 0.2f),
                shoes = Lit("Shoes", new Color(0.03f, 0.025f, 0.02f), 0.55f),
            };

            public HumanoidKit.Outfit Outfit(Material shirt) => new HumanoidKit.Outfit
            {
                skin = skin, shirt = shirt, trousers = trousers, shoes = shoes, hat = hat,
            };
        }

        // ------------------------------------------------------------------ Enzo

        public static EnzoController BuildEnzo(Vector3 position, float yaw, Materials m, InputActionAsset inputActions,
            OnFootConfig onFoot, WeaponDefinition[] loadout, int startDrawn, WeaponDefinition[] modelWeapons,
            out Transform cameraTarget)
        {
            int layer = ProjectSetup.PlayerLayer;
            var player = new GameObject("Enzo") { layer = layer, tag = "Player" };
            player.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

            var controller = player.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.3f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.stepOffset = 0.3f;
            controller.skinWidth = 0.04f;
            // Enemies' nav agents steer around Enzo instead of walking into him.
            var obstacle = player.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Capsule;
            obstacle.center = new Vector3(0f, 0.9f, 0f);
            obstacle.radius = 0.3f;
            obstacle.height = 1.8f;
            obstacle.carving = false;

            bool rigged = HumanoidKit.Available(out GameObject model, out RuntimeAnimatorController animator);
            Transform body = null;
            var upper = new GameObject("Upper").transform;
            upper.SetParent(player.transform, false);
            upper.gameObject.layer = layer;
            if (!rigged)
            {
                body = Primitive(PrimitiveType.Capsule, "Body", player.transform, new Vector3(0f, 0.75f, 0f),
                    new Vector3(0.6f, 0.75f, 0.6f), m.coat, layer, collider: false, isStatic: false).transform;
                GreyboxHead(upper, m, layer, collider: false);
            }

            cameraTarget = new GameObject("Camera Target").transform;
            cameraTarget.SetParent(player.transform, false);
            cameraTarget.localPosition = new Vector3(0f, 1.6f, 0f);
            cameraTarget.gameObject.layer = layer;

            var damageable = player.AddComponent<Damageable>();
            SetEnum(damageable, "faction", (int)Faction.Player);
            SetHealth(damageable, HealthSettings.Player);

            // Models for every gun Enzo might pick up, not only the ones he starts with.
            var view = BuildWeaponView(upper, new Vector3(0.22f, 1.3f, 0.32f), m, modelWeapons, layer, out Transform hand);
            // Enzo's capsule takes his hits; his bone colliders only matter once he's dead.
            if (rigged)
                HumanoidKit.Build(player.transform, model, animator, m.Outfit(m.coat), layer, damageable, view, liveParts: false);

            var enzo = player.AddComponent<EnzoController>();
            SetField(enzo, "inputActions", inputActions);
            SetField(enzo, "config", onFoot);
            SetField(enzo, "cameraTarget", cameraTarget);
            SetField(enzo, "body", body);
            SetField(enzo, "upper", upper);

            var combat = player.AddComponent<PlayerCombat>();
            SetArray(combat, "loadout", loadout);
            SetField(combat, "startDrawn", startDrawn);
            SetField(combat, "weaponView", view);
            SetField(combat, "hand", hand);
            return enzo;
        }

        // ------------------------------------------------------------------ Enemies

        public static EnemyBrain BuildEnemy(string name, Transform parent, Vector3 position, float yaw, EnemyArchetype archetype,
            Materials m, bool alerted, int seed)
        {
            int layer = ProjectSetup.CharactersLayer;
            var root = new GameObject(name) { layer = layer };
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

            var coat = archetype != null && archetype.weapon != null && archetype.weapon.fireMode == FireMode.FullAuto ? m.heavyCoat : m.enemyCoat;
            bool rigged = HumanoidKit.Available(out GameObject model, out RuntimeAnimatorController animator);
            var damageable = root.AddComponent<Damageable>();
            Transform torso = null;
            GameObject body = null;
            Transform upper;
            if (rigged)
            {
                upper = new GameObject("Upper").transform;
                upper.SetParent(root.transform, false);
                upper.gameObject.layer = layer;
            }
            else
            {
                torso = new GameObject("Torso").transform;
                torso.SetParent(root.transform, false);
                torso.gameObject.layer = layer;
                body = Primitive(PrimitiveType.Capsule, "Body", torso, new Vector3(0f, 0.75f, 0f), new Vector3(0.6f, 0.75f, 0.6f), coat, layer, collider: true, isStatic: false);
                upper = new GameObject("Upper").transform;
                upper.SetParent(torso, false);
                upper.gameObject.layer = layer;
                var head = GreyboxHead(upper, m, layer, collider: true);
                body.AddComponent<Hitbox>().Set(damageable, HitZone.Body);
                head.AddComponent<Hitbox>().Set(damageable, HitZone.Head);
            }

            var weapons = archetype != null && archetype.weapon != null ? new[] { archetype.weapon } : new WeaponDefinition[0];
            var view = BuildWeaponView(upper, new Vector3(0.22f, 1.3f, 0.32f), m, weapons, layer, out _);
            if (rigged)
                HumanoidKit.Build(root.transform, model, animator, m.Outfit(coat), layer, damageable, view, liveParts: true);

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = ProjectSetup.AgentRadius;
            agent.height = 1.8f;
            agent.baseOffset = 0f;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
            agent.enabled = false; // enabled by the brain once the nav mesh is baked

            var brain = root.AddComponent<EnemyBrain>();
            brain.Configure(archetype, torso, body != null ? body.transform : null, upper, view, alerted, seed);
            return brain;
        }

        /// <summary>The capsule people's head and hat, used when the rigged model isn't imported.</summary>
        public static GameObject GreyboxHead(Transform upper, Materials m, int layer, bool collider)
        {
            var head = Primitive(PrimitiveType.Sphere, "Head", upper, new Vector3(0f, 1.62f, 0f), Vector3.one * 0.26f, m.skin, layer, collider: collider, isStatic: false);
            Primitive(PrimitiveType.Cylinder, "Hat Brim", upper, new Vector3(0f, 1.76f, 0f), new Vector3(0.44f, 0.012f, 0.44f), m.hat, layer, collider: false, isStatic: false);
            Primitive(PrimitiveType.Cylinder, "Hat Crown", upper, new Vector3(0f, 1.83f, 0f), new Vector3(0.27f, 0.07f, 0.27f), m.hat, layer, collider: false, isStatic: false);
            return head;
        }

        // ------------------------------------------------------------------ Guns

        static WeaponView BuildWeaponView(Transform parent, Vector3 localPosition, Materials m, WeaponDefinition[] weapons,
            int layer, out Transform hand)
        {
            hand = new GameObject("Hand").transform;
            hand.SetParent(parent, false);
            hand.localPosition = localPosition;
            hand.gameObject.layer = layer;

            var gun = new GameObject("Gun").transform;
            gun.SetParent(hand, false);
            gun.gameObject.layer = layer;
            var view = gun.gameObject.AddComponent<WeaponView>();

            var models = new WeaponView.Model[weapons.Length];
            for (int i = 0; i < weapons.Length; i++)
                models[i] = BuildGunModel(gun, weapons[i], m, layer);

            var flashGo = new GameObject("Muzzle Flash");
            flashGo.transform.SetParent(gun, false);
            var flash = flashGo.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = new Color(1f, 0.75f, 0.4f);
            flash.intensity = 6f;
            flash.range = 6f;
            flash.shadows = LightShadows.None;
            flash.enabled = false;
            var flashData = flashGo.AddComponent<UniversalAdditionalLightData>();
            flashData.usePipelineSettings = true;

            var audio = gun.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.rolloffMode = AudioRolloffMode.Logarithmic;
            audio.minDistance = 3f;
            audio.maxDistance = 120f;

            view.Configure(models, flash, audio);
            return view;
        }

        /// <summary>A greybox gun pointing along local +Z, with a muzzle point at the end of the barrel.</summary>
        public static WeaponView.Model BuildGunModel(Transform parent, WeaponDefinition weapon, Materials m, int layer)
        {
            var root = new GameObject(weapon.displayName).transform;
            root.SetParent(parent, false);
            root.gameObject.layer = layer;
            float muzzleZ;
            Vector3 gripAt, supportAt;
            bool twoHanded = weapon.fireMode == FireMode.FullAuto;
            if (twoHanded)
            {
                // Held in closer than a pistol, so the left hand reaches the fore grip.
                root.localPosition = new Vector3(-0.15f, 0f, -0.18f);
                Box("Receiver", root, new Vector3(0f, 0f, 0.1f), new Vector3(0.05f, 0.07f, 0.34f), m.gunMetal, layer, collider: false, isStatic: false);
                Box("Barrel", root, new Vector3(0f, 0.01f, 0.4f), new Vector3(0.03f, 0.03f, 0.28f), m.gunMetal, layer, collider: false, isStatic: false);
                Box("Stock", root, new Vector3(0f, -0.03f, -0.22f), new Vector3(0.045f, 0.09f, 0.3f), m.gunWood, layer, collider: false, isStatic: false);
                Box("Grip", root, new Vector3(0f, -0.08f, 0.02f), new Vector3(0.04f, 0.1f, 0.04f), m.gunWood, layer, collider: false, isStatic: false);
                Box("Fore Grip", root, new Vector3(0f, -0.07f, 0.28f), new Vector3(0.04f, 0.08f, 0.04f), m.gunWood, layer, collider: false, isStatic: false);
                var drum = Primitive(PrimitiveType.Cylinder, "Drum", root, new Vector3(0f, -0.07f, 0.14f), new Vector3(0.14f, 0.025f, 0.14f), m.gunMetal, layer, collider: false, isStatic: false);
                drum.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                muzzleZ = 0.55f;
                gripAt = new Vector3(0f, -0.11f, -0.04f);
                supportAt = new Vector3(-0.01f, -0.12f, 0.25f);
            }
            else
            {
                Box("Frame", root, new Vector3(0f, 0f, 0.02f), new Vector3(0.03f, 0.05f, 0.09f), m.gunMetal, layer, collider: false, isStatic: false);
                Box("Barrel", root, new Vector3(0f, 0.012f, 0.09f), new Vector3(0.022f, 0.022f, 0.07f), m.gunMetal, layer, collider: false, isStatic: false);
                var cylinder = Primitive(PrimitiveType.Cylinder, "Cylinder", root, new Vector3(0f, 0f, 0.03f), new Vector3(0.045f, 0.022f, 0.045f), m.gunMetal, layer, collider: false, isStatic: false);
                cylinder.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var grip = Box("Grip", root, new Vector3(0f, -0.055f, -0.025f), new Vector3(0.028f, 0.08f, 0.035f), m.gunWood, layer, collider: false, isStatic: false);
                grip.transform.localRotation = Quaternion.Euler(-15f, 0f, 0f);
                muzzleZ = 0.13f;
                gripAt = new Vector3(0f, -0.085f, -0.085f);
                supportAt = new Vector3(-0.03f, -0.1f, -0.06f); // cupping the right hand when aimed
            }
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(root, false);
            muzzle.localPosition = new Vector3(0f, 0.012f, muzzleZ);
            var gripPoint = new GameObject("Grip Point").transform;
            gripPoint.SetParent(root, false);
            gripPoint.localPosition = gripAt;
            var supportPoint = new GameObject("Support Point").transform;
            supportPoint.SetParent(root, false);
            supportPoint.localPosition = supportAt;
            root.gameObject.SetActive(false);
            return new WeaponView.Model
            {
                weapon = weapon, root = root.gameObject, muzzle = muzzle,
                grip = gripPoint, support = supportPoint, twoHanded = twoHanded,
            };
        }

        // ------------------------------------------------------------------ Cameras

        public static void BuildCameras(EnzoController enzo, Transform cameraTarget, int env, float farClip = 400f)
        {
            var main = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = main.AddComponent<Camera>();
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = farClip;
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
            main.transform.position = cameraTarget.position - cameraTarget.forward * 3f;

            var rig = new GameObject("Camera Rig");
            var follow = CreateThirdPersonCamera(rig.transform, "CM Follow", cameraTarget, env, farClip,
                shoulder: new Vector3(0.5f, 0.05f, 0f), distance: 3.4f, fov: 55f, damping: new Vector3(0.1f, 0.25f, 0.3f));
            var aim = CreateThirdPersonCamera(rig.transform, "CM Aim", cameraTarget, env, farClip,
                shoulder: new Vector3(0.6f, 0f, 0f), distance: 1.5f, fov: 40f, damping: Vector3.zero);
            follow.Priority = 10;
            aim.Priority = 0;

            var cameraRig = rig.AddComponent<ThirdPersonCameraRig>();
            SetField(cameraRig, "walker", enzo);
            SetField(cameraRig, "followCamera", follow);
            SetField(cameraRig, "aimCamera", aim);
        }

        internal static CinemachineCamera CreateThirdPersonCamera(Transform parent, string name, Transform target, int env, float farClip,
            Vector3 shoulder, float distance, float fov, Vector3 damping)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var cam = go.AddComponent<CinemachineCamera>();
            cam.Target.TrackingTarget = target;
            var lens = cam.Lens;
            lens.FieldOfView = fov;
            lens.NearClipPlane = 0.1f;
            lens.FarClipPlane = farClip;
            cam.Lens = lens;

            var body = go.AddComponent<CinemachineThirdPersonFollow>();
            body.ShoulderOffset = shoulder;
            body.VerticalArmLength = 0.1f;
            body.CameraSide = 1f;
            body.CameraDistance = distance;
            body.Damping = damping;
            var avoid = body.AvoidObstacles;
            avoid.Enabled = true;
            avoid.CollisionFilter = (1 << env) | 1; // Environment and Default, never people or glass
            avoid.CameraRadius = 0.2f;
            avoid.DampingIntoCollision = 0f;
            avoid.DampingFromCollision = 0.4f;
            body.AvoidObstacles = avoid;
            return cam;
        }

        // ------------------------------------------------------------------ Serialized helpers

        static void SetEnum(Object target, string field, int value)
        {
            var so = new UnityEditor.SerializedObject(target);
            so.FindProperty(field).enumValueIndex = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetHealth(Damageable target, HealthSettings settings)
        {
            var so = new UnityEditor.SerializedObject(target);
            var h = so.FindProperty("health");
            h.FindPropertyRelative("max").floatValue = settings.max;
            h.FindPropertyRelative("regenDelay").floatValue = settings.regenDelay;
            h.FindPropertyRelative("regenPerSecond").floatValue = settings.regenPerSecond;
            h.FindPropertyRelative("regenCapFraction").floatValue = settings.regenCapFraction;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetArray(Object target, string field, Object[] values)
        {
            var so = new UnityEditor.SerializedObject(target);
            var p = so.FindProperty(field);
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
