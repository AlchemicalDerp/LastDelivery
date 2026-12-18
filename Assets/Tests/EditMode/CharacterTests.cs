using System.Linq;
using LastDelivery.Characters;
using LastDelivery.Combat;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace LastDelivery.Tests
{
    /// <summary>The rigged model, its clips, the people's animator, the ragdoll layer and the pace maths.</summary>
    public class CharacterTests
    {
        const string ModelPath = "Assets/Art/Characters/Male178/Male178.fbx";
        const string ControllerPath = "Assets/Data/Characters/Humanoid.controller";
        static readonly string[] Clips =
        {
            "Pose_Standing", "WalkCycle", "RunCycle", "Pose_Crouch", "CrouchWalk", "Pose_Cover",
        };

        [Test]
        public void TheModelImportsAsAHumanoid()
        {
            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            Assert.That(importer, Is.Not.Null, ModelPath);
            Assert.That(importer.animationType, Is.EqualTo(ModelImporterAnimationType.Human));
            var avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().FirstOrDefault();
            Assert.That(avatar, Is.Not.Null);
            Assert.That(avatar.isValid, Is.True);
            Assert.That(avatar.isHuman, Is.True);
        }

        [Test]
        public void TheClipsAreThereAndLoop()
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
            foreach (string name in Clips)
            {
                Assert.That(clips.ContainsKey(name), Is.True, $"{name} in {string.Join(", ", clips.Keys)}");
                Assert.That(clips[name].isLooping, Is.True, name);
                Assert.That(clips[name].isHumanMotion, Is.True, name);
            }
        }

        [Test]
        public void TheModelStandsAbout178TallFacingForward()
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var model = Object.Instantiate(asset);
            try
            {
                var bones = model.GetComponentsInChildren<Transform>().GroupBy(t => t.name.Substring(t.name.LastIndexOf(':') + 1))
                    .ToDictionary(g => g.Key, g => g.First());
                float top = bones["HeadTop_End"].position.y;
                string dump = string.Join("; ", new[] { "Hips", "Head", "HeadTop_End", "LeftFoot", "LeftToeBase", "LeftArm", "LeftHand" }
                    .Where(bones.ContainsKey).Select(n => $"{n} {bones[n].position:F3}"));
                Assert.That(top, Is.InRange(1.7f, 1.9f), "Top of the head. " + dump);
                // Unity builds the avatar from the default pose, so it has to be the T-pose.
                Assert.That(Mathf.Abs(bones["LeftHand"].position.y - bones["LeftArm"].position.y), Is.LessThan(0.1f),
                    "Arms level in the default pose (a T-pose). " + dump);
                Assert.That(bones["LeftFoot"].position.y, Is.LessThan(0.2f), "Feet on the ground.");
                Assert.That(bones["LeftToeBase"].position.z, Is.GreaterThan(bones["LeftFoot"].position.z), "Toes point along +Z.");
                Assert.That(bones["LeftFoot"].position.x, Is.LessThan(0f), "His left foot is on his left (-X).");
                Assert.That(bones["Hips"].lossyScale.x, Is.EqualTo(1f).Within(0.01f), "Bones are in metres.");
            }
            finally
            {
                Object.DestroyImmediate(model);
            }
        }

        [Test]
        public void TheAnimatorBlendsStandCrouchAndCoverWithIK()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            Assert.That(controller, Is.Not.Null, ControllerPath);
            var names = controller.parameters.Select(p => p.name).ToArray();
            Assert.That(names, Is.EquivalentTo(new[] { "Speed", "Crouch", "Pace" }));
            Assert.That(controller.layers[0].iKPass, Is.True);
            var state = controller.layers[0].stateMachine.defaultState;
            Assert.That(state, Is.Not.Null);
            Assert.That(state.speedParameterActive, Is.True);
            Assert.That(state.speedParameter, Is.EqualTo("Pace"));
            var tree = state.motion as BlendTree;
            Assert.That(tree, Is.Not.Null);
            Assert.That(tree.blendParameter, Is.EqualTo("Crouch"));
            Assert.That(tree.children.Select(c => c.threshold).ToArray(), Is.EqualTo(new[] { 0f, HumanoidBody.CrouchPoseThreshold, 1f }));
            var used = tree.children.SelectMany(c => ((BlendTree)c.motion).children).Select(c => c.motion.name).Distinct().ToArray();
            Assert.That(used, Is.EquivalentTo(Clips));
        }

        [Test]
        public void TheDeadFallOnFloorsAndCarsButNotOnPeople()
        {
            int ragdoll = HumanoidBody.RagdollLayer;
            Assert.That(ragdoll, Is.EqualTo(Gunfire.RagdollLayer));
            Assert.That(LayerMask.LayerToName(ragdoll), Is.EqualTo("Ragdoll"));
            Assert.That(Physics.GetIgnoreLayerCollision(ragdoll, Gunfire.DefaultLayer), Is.False);
            Assert.That(Physics.GetIgnoreLayerCollision(ragdoll, Gunfire.EnvironmentLayer), Is.False);
            Assert.That(Physics.GetIgnoreLayerCollision(ragdoll, Gunfire.VehiclesLayer), Is.False);
            Assert.That(Physics.GetIgnoreLayerCollision(ragdoll, ragdoll), Is.False);
            Assert.That(Physics.GetIgnoreLayerCollision(ragdoll, Gunfire.PlayerLayer), Is.True);
            Assert.That(Physics.GetIgnoreLayerCollision(ragdoll, Gunfire.CharactersLayer), Is.True);
            Assert.That(Physics.GetIgnoreLayerCollision(ragdoll, Gunfire.VehiclePartsLayer), Is.True);
            Assert.That(Gunfire.ShotMask & (1 << ragdoll), Is.Zero, "Bullets pass through the dead.");
            Assert.That(Gunfire.SightMask & (1 << ragdoll), Is.Zero, "So does sight.");
        }

        [Test]
        public void PaceKeepsTheFeetWithTheGround()
        {
            Assert.That(HumanoidBody.Pace(HumanoidBody.WalkClipSpeed, 0f), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(HumanoidBody.Pace(HumanoidBody.RunThreshold, 0f), Is.EqualTo(HumanoidBody.RunThreshold / HumanoidBody.RunClipSpeed).Within(1e-4f));
            Assert.That(HumanoidBody.Pace(6f, 0f), Is.EqualTo(HumanoidBody.MaxPace), "Sprinting caps the cadence.");
            Assert.That(HumanoidBody.Pace(0f, 0f), Is.EqualTo(HumanoidBody.MinPace), "Standing still never freezes the clip.");
            Assert.That(HumanoidBody.Pace(1f, 1f), Is.EqualTo(1f / HumanoidBody.CrouchWalkClipSpeed).Within(1e-4f));
        }

        [Test]
        public void CrouchFollowsHeight()
        {
            Assert.That(HumanoidBody.CrouchFromHeight(1f), Is.EqualTo(0f));
            Assert.That(HumanoidBody.CrouchFromHeight(0.55f), Is.EqualTo(1f).Within(1e-4f), "Enemies hiding low.");
            Assert.That(HumanoidBody.CrouchFromHeight(1.15f / 1.8f), Is.InRange(0.7f, 0.9f), "Enzo crouched: between crouch and cover.");
            Assert.That(HumanoidBody.CrouchFromHeight(0.2f), Is.EqualTo(1f));
        }
    }
}
