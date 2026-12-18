using System.Collections.Generic;
using System.Linq;
using LastDelivery.Characters;
using LastDelivery.Combat;
using UnityEditor;
using UnityEngine;
using static LastDelivery.EditorTools.GreyboxKit;

namespace LastDelivery.EditorTools
{
    /// <summary>
    /// Puts the rigged model on a character: animator, clothes coloured for the role, a hat on the
    /// head bone, and a ragdoll whose colliders are also the hit zones (head, body, limbs). Any
    /// humanoid model with the same clip names can replace the current one at <see cref="ModelPath"/>.
    /// </summary>
    public static class HumanoidKit
    {
        public const string ModelPath = "Assets/Art/Characters/Male178/Male178.fbx";

        public struct Outfit
        {
            public Material skin, shirt, trousers, shoes, hat;
        }

        /// <summary>True when the model and its controller are there; otherwise the builders use capsules.</summary>
        public static bool Available(out GameObject model, out RuntimeAnimatorController controller)
        {
            model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            controller = HumanoidAnimator.Load();
            if (model != null && controller == null)
                controller = HumanoidAnimator.Ensure();
            return model != null && controller != null;
        }

        public static HumanoidBody Build(Transform character, GameObject modelAsset, RuntimeAnimatorController controller,
            Outfit outfit, int layer, Damageable damageable, WeaponView weaponView, bool liveParts)
        {
            var model = (GameObject)Object.Instantiate(modelAsset, character, false);
            model.name = "Model";
            model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            model.transform.localScale = Vector3.one;
            SetLayer(model.transform, layer);

            var animator = model.GetComponent<Animator>();
            if (animator == null)
                animator = model.AddComponent<Animator>();
            if (animator.avatar == null)
                animator.avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().FirstOrDefault();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            // Hit boxes ride on the bones, so the bones move whether or not anyone is looking.
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Material m = skin.name switch
                {
                    "Body" => outfit.skin,
                    "Vest" => outfit.shirt,
                    "Trousers" => outfit.trousers,
                    "Shoes" => outfit.shoes,
                    _ => outfit.shirt,
                };
                skin.sharedMaterials = Enumerable.Repeat(m, Mathf.Max(1, skin.sharedMaterials.Length)).ToArray();
                skin.updateWhenOffscreen = false;
            }

            var bones = new Bones(animator, model.transform);
            AddHat(character, bones, outfit.hat, layer);
            var bodies = new List<Rigidbody>();
            var joints = new List<HumanoidBody.JointSpec>();
            var parts = new List<Collider>();
            BuildRagdoll(character, bones, layer, damageable, bodies, joints, parts);

            var body = model.AddComponent<HumanoidBody>();
            body.Configure(animator, weaponView, HumanoidAnimator.CurrentGait(), bodies.ToArray(), joints.ToArray(), parts.ToArray(), liveParts);
            if (!liveParts)
                foreach (var part in parts)
                    part.enabled = false;
            return body;
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform child in t)
                SetLayer(child, layer);
        }

        /// <summary>Finds bones through the avatar, falling back to the usual rig names.</summary>
        public sealed class Bones
        {
            readonly Animator animator;
            readonly Dictionary<string, Transform> byName = new Dictionary<string, Transform>();

            public Bones(Animator animator, Transform model)
            {
                this.animator = animator;
                foreach (var t in model.GetComponentsInChildren<Transform>(true))
                {
                    string name = t.name;
                    int colon = name.LastIndexOf(':');
                    if (colon >= 0)
                        name = name.Substring(colon + 1);
                    byName.TryAdd(name, t);
                }
            }

            public Transform this[HumanBodyBones bone]
            {
                get
                {
                    Transform t = animator != null && animator.isHuman ? animator.GetBoneTransform(bone) : null;
                    if (t == null && Names.TryGetValue(bone, out string name))
                        byName.TryGetValue(name, out t);
                    return t;
                }
            }

            public Transform Named(string name) => byName.TryGetValue(name, out var t) ? t : null;

            static readonly Dictionary<HumanBodyBones, string> Names = new Dictionary<HumanBodyBones, string>
            {
                { HumanBodyBones.Hips, "Hips" }, { HumanBodyBones.Spine, "Spine" }, { HumanBodyBones.Chest, "Spine1" },
                { HumanBodyBones.UpperChest, "Spine2" }, { HumanBodyBones.Neck, "Neck" }, { HumanBodyBones.Head, "Head" },
                { HumanBodyBones.LeftUpperArm, "LeftArm" }, { HumanBodyBones.LeftLowerArm, "LeftForeArm" }, { HumanBodyBones.LeftHand, "LeftHand" },
                { HumanBodyBones.RightUpperArm, "RightArm" }, { HumanBodyBones.RightLowerArm, "RightForeArm" }, { HumanBodyBones.RightHand, "RightHand" },
                { HumanBodyBones.LeftUpperLeg, "LeftUpLeg" }, { HumanBodyBones.LeftLowerLeg, "LeftLeg" }, { HumanBodyBones.LeftFoot, "LeftFoot" },
                { HumanBodyBones.RightUpperLeg, "RightUpLeg" }, { HumanBodyBones.RightLowerLeg, "RightLeg" }, { HumanBodyBones.RightFoot, "RightFoot" },
            };
        }

        static void AddHat(Transform character, Bones bones, Material hat, int layer)
        {
            var head = bones[HumanBodyBones.Head];
            if (head == null || hat == null)
                return;
            var topEnd = bones.Named("HeadTop_End");
            Vector3 top = topEnd != null ? topEnd.position : head.position + character.up * 0.185f;
            var brim = Primitive(PrimitiveType.Cylinder, "Hat Brim", character, character.InverseTransformPoint(top - character.up * 0.05f),
                new Vector3(0.34f, 0.008f, 0.34f), hat, layer, collider: false, isStatic: false);
            var crown = Primitive(PrimitiveType.Cylinder, "Hat Crown", character, character.InverseTransformPoint(top + character.up * 0.0f),
                new Vector3(0.215f, 0.06f, 0.225f), hat, layer, collider: false, isStatic: false);
            brim.transform.SetParent(head, true);
            crown.transform.SetParent(head, true);
        }

        struct Limb
        {
            public HumanBodyBones bone, end;
            public HumanBodyBones parent;
            public float radius, mass, extend, swing, twist;
        }

        static void BuildRagdoll(Transform character, Bones bones, int layer, Damageable damageable,
            List<Rigidbody> bodies, List<HumanoidBody.JointSpec> joints, List<Collider> parts)
        {
            var rigid = new Dictionary<HumanBodyBones, Rigidbody>();
            Vector3 up = character.up;
            Quaternion upright = character.rotation;

            var hips = bones[HumanBodyBones.Hips];
            var spine = bones[HumanBodyBones.Spine];
            var neck = bones[HumanBodyBones.Neck];
            var head = bones[HumanBodyBones.Head];
            var chestBone = bones[HumanBodyBones.UpperChest] ?? bones[HumanBodyBones.Chest] ?? spine;
            if (hips == null || chestBone == null || head == null || neck == null)
            {
                Debug.LogWarning("[Characters] The model is missing core bones; no ragdoll or bone hit boxes.");
                return;
            }

            // Pelvis and chest are boxes set square to the character, head a sphere above the head bone.
            rigid[HumanBodyBones.Hips] = Body(hips, 12f, null, Vector3.zero, 0f, 0f, bodies, joints);
            parts.Add(Box(hips, "Pelvis", hips.position + up * 0.02f, upright, new Vector3(0.32f, 0.24f, 0.22f), layer, damageable, HitZone.Body));

            Vector3 chestBottom = (spine != null ? spine.position : hips.position + up * 0.1f);
            Vector3 chestCenter = (chestBottom + neck.position) * 0.5f;
            float chestHeight = Vector3.Distance(chestBottom, neck.position) + 0.04f;
            rigid[HumanBodyBones.Chest] = Body(chestBone, 18f, rigid[HumanBodyBones.Hips], up, 25f, 15f, bodies, joints);
            parts.Add(Box(chestBone, "Chest", chestCenter, upright, new Vector3(0.36f, chestHeight, 0.24f), layer, damageable, HitZone.Body));

            rigid[HumanBodyBones.Head] = Body(head, 5f, rigid[HumanBodyBones.Chest], up, 40f, 40f, bodies, joints);
            parts.Add(Sphere(head, "Head", head.position + up * 0.09f, 0.11f, layer, damageable, HitZone.Head));

            var limbs = new[]
            {
                new Limb { bone = HumanBodyBones.LeftUpperArm, end = HumanBodyBones.LeftLowerArm, parent = HumanBodyBones.Chest, radius = 0.055f, mass = 2.5f, swing = 80f, twist = 50f },
                new Limb { bone = HumanBodyBones.LeftLowerArm, end = HumanBodyBones.LeftHand, parent = HumanBodyBones.LeftUpperArm, radius = 0.045f, mass = 2f, extend = 0.1f, swing = 80f, twist = 10f },
                new Limb { bone = HumanBodyBones.RightUpperArm, end = HumanBodyBones.RightLowerArm, parent = HumanBodyBones.Chest, radius = 0.055f, mass = 2.5f, swing = 80f, twist = 50f },
                new Limb { bone = HumanBodyBones.RightLowerArm, end = HumanBodyBones.RightHand, parent = HumanBodyBones.RightUpperArm, radius = 0.045f, mass = 2f, extend = 0.1f, swing = 80f, twist = 10f },
                new Limb { bone = HumanBodyBones.LeftUpperLeg, end = HumanBodyBones.LeftLowerLeg, parent = HumanBodyBones.Hips, radius = 0.08f, mass = 8f, swing = 60f, twist = 20f },
                new Limb { bone = HumanBodyBones.LeftLowerLeg, end = HumanBodyBones.LeftFoot, parent = HumanBodyBones.LeftUpperLeg, radius = 0.055f, mass = 5f, extend = 0.06f, swing = 75f, twist = 5f },
                new Limb { bone = HumanBodyBones.RightUpperLeg, end = HumanBodyBones.RightLowerLeg, parent = HumanBodyBones.Hips, radius = 0.08f, mass = 8f, swing = 60f, twist = 20f },
                new Limb { bone = HumanBodyBones.RightLowerLeg, end = HumanBodyBones.RightFoot, parent = HumanBodyBones.RightUpperLeg, radius = 0.055f, mass = 5f, extend = 0.06f, swing = 75f, twist = 5f },
            };
            foreach (var limb in limbs)
            {
                var bone = bones[limb.bone];
                var end = bones[limb.end];
                if (bone == null || end == null || !rigid.TryGetValue(limb.parent, out var parent))
                    continue;
                Vector3 dir = end.position - bone.position;
                rigid[limb.bone] = Body(bone, limb.mass, parent, dir, limb.swing, limb.twist, bodies, joints);
                Vector3 tip = end.position + dir.normalized * limb.extend;
                parts.Add(Capsule(bone, limb.bone.ToString(), bone.position, tip, limb.radius, layer, damageable, HitZone.Limb));
            }
        }

        /// <summary>
        /// A kinematic body on the bone. Its joint is only written down here: <see cref="HumanoidBody"/>
        /// makes it when the man dies, so the joint's limits sit around the pose he died in.
        /// </summary>
        static Rigidbody Body(Transform bone, float mass, Rigidbody parent, Vector3 worldAxis, float swing, float twist,
            List<Rigidbody> bodies, List<HumanoidBody.JointSpec> joints)
        {
            var rb = bone.gameObject.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.isKinematic = true;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 0.8f;
            rb.maxDepenetrationVelocity = HumanoidBody.RagdollDepenetration;
            rb.interpolation = RigidbodyInterpolation.None;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            joints.Add(new HumanoidBody.JointSpec
            {
                parent = parent != null ? bodies.IndexOf(parent) : -1,
                axis = parent != null ? bone.InverseTransformDirection(worldAxis).normalized : Vector3.zero,
                swing = swing,
                twist = twist,
            });
            bodies.Add(rb);
            return rb;
        }

        static GameObject Part(Transform bone, string name, Vector3 position, Quaternion rotation, int layer, Damageable damageable, HitZone zone)
        {
            var go = new GameObject("Hit " + name) { layer = layer };
            go.transform.SetParent(bone, false);
            go.transform.SetPositionAndRotation(position, rotation);
            // Undo any scale on the bones so the sizes below are in metres.
            Vector3 s = go.transform.lossyScale;
            go.transform.localScale = new Vector3(1f / Mathf.Max(1e-4f, s.x), 1f / Mathf.Max(1e-4f, s.y), 1f / Mathf.Max(1e-4f, s.z));
            if (damageable != null)
                go.AddComponent<Hitbox>().Set(damageable, zone);
            return go;
        }

        static Collider Box(Transform bone, string name, Vector3 center, Quaternion rotation, Vector3 size, int layer, Damageable d, HitZone zone)
        {
            var box = Part(bone, name, center, rotation, layer, d, zone).AddComponent<BoxCollider>();
            box.size = size;
            return box;
        }

        static Collider Sphere(Transform bone, string name, Vector3 center, float radius, int layer, Damageable d, HitZone zone)
        {
            var sphere = Part(bone, name, center, bone.rotation, layer, d, zone).AddComponent<SphereCollider>();
            sphere.radius = radius;
            return sphere;
        }

        static Collider Capsule(Transform bone, string name, Vector3 from, Vector3 to, float radius, int layer, Damageable d, HitZone zone)
        {
            Vector3 dir = to - from;
            var capsule = Part(bone, name, from, Quaternion.FromToRotation(Vector3.up, dir), layer, d, zone).AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.radius = radius;
            capsule.height = dir.magnitude + radius;
            capsule.center = new Vector3(0f, dir.magnitude * 0.5f, 0f);
            return capsule;
        }
    }
}
