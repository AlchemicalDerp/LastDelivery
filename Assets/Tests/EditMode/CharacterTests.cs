using System.Linq;
using LastDelivery.Characters;
using LastDelivery.Combat;
using LastDelivery.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace LastDelivery.Tests
{
    /// <summary>
    /// The rigged model, its clips, the people's animator, the ragdoll layer and the pace maths. The
    /// Mixamo tests are skipped on a copy without the Mixamo files (they're kept out of git).
    /// </summary>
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
            Assert.That(names, Is.EquivalentTo(new[] { "Speed", "Crouch", "Pace", "Back", "Seated" }));
            Assert.That(controller.layers[0].iKPass, Is.True);
            var state = controller.layers[0].stateMachine.defaultState;
            Assert.That(state, Is.Not.Null);
            Assert.That(state.speedParameterActive, Is.True);
            Assert.That(state.speedParameter, Is.EqualTo("Pace"));
            var top = state.motion as BlendTree;
            Assert.That(top, Is.Not.Null);
            var pick = HumanoidAnimator.Choose();
            Assert.That(pick, Is.Not.Null);
            // With a sitting clip, Seated blends between all the standing motion and sitting.
            var tree = top;
            if (pick.sit != null)
            {
                Assert.That(top.blendParameter, Is.EqualTo("Seated"));
                Assert.That(top.children[1].motion, Is.EqualTo(pick.sit));
                tree = (BlendTree)top.children[0].motion;
            }
            Assert.That(tree.blendParameter, Is.EqualTo("Crouch"));
            Assert.That(tree.children.Select(c => c.threshold).ToArray(), Is.EqualTo(new[] { 0f, HumanoidBody.CrouchPoseThreshold, 1f }));

            // The clips it plays are the ones on this machine: Mixamo's where the files are there.
            var expected = new[] { pick.idle, pick.walk, pick.run, pick.crouch, pick.crouchWalk, pick.cover, pick.lowWalk, pick.back, pick.sit }
                .Where(c => c != null).Select(c => c.name).Distinct().ToArray();
            var used = HumanoidAnimator.ClipsUnder(top).Select(c => c != null ? c.name : "(missing)").Distinct().ToArray();
            Assert.That(used, Is.EquivalentTo(expected), "Rebuild with ProjectSetup.ConfigureProject after adding or removing Mixamo files.");
            var standing = (BlendTree)tree.children[0].motion;
            if (pick.back != null)
            {
                Assert.That(standing.blendParameter, Is.EqualTo("Back"));
                Assert.That(HumanoidAnimator.ClipsUnder(standing.children[1].motion).Select(c => c.name), Contains.Item(pick.back.name));
            }
            else
            {
                Assert.That(standing.blendParameter, Is.EqualTo("Speed"));
            }
        }

        static string[] PresentMixamo()
        {
            var present = HumanoidAnimator.MixamoClips.Where(n => AssetImporter.GetAtPath(HumanoidAnimator.MixamoFolder + n + ".fbx") != null).ToArray();
            if (present.Length == 0)
                Assert.Ignore($"No Mixamo files in {HumanoidAnimator.MixamoFolder}; the generated clips are used.");
            return present;
        }

        [Test]
        public void MixamoFilesImportAsHumanoidClips()
        {
            foreach (string name in PresentMixamo())
            {
                string path = HumanoidAnimator.MixamoFolder + name + ".fbx";
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.animationType, Is.EqualTo(ModelImporterAnimationType.Human), path);
                var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
                Assert.That(avatar != null && avatar.isValid && avatar.isHuman, Is.True, $"{path} has a humanoid avatar.");
                var clip = HumanoidAnimator.Mixamo(name);
                Assert.That(clip, Is.Not.Null, path);
                Assert.That(clip.name, Is.EqualTo(name));
                Assert.That(clip.isHumanMotion, Is.True, name);
                Assert.That(clip.isLooping, Is.EqualTo(CharacterModelImporter.Loops(name)), name);
                Debug.Log($"[Measure] Mixamo {name}: {clip.length:0.000} s, average speed {clip.averageSpeed:F3}");
                if (CharacterModelImporter.Loops(name) && Mathf.Abs(clip.averageSpeed.z) > 0.2f)
                    Assert.That(Mathf.Abs(clip.averageSpeed.x), Is.LessThan(0.25f * Mathf.Abs(clip.averageSpeed.z)),
                        $"{name}: travels straight along its facing, not diagonally.");

                // The avatar has to be built from a T-pose; the file's own default pose is a step.
                Assert.That(importer.userData, Is.EqualTo(MixamoRig.Marker), $"{name}: T-posed by Configure Project.");
                var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                try
                {
                    model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    var byName = model.GetComponentsInChildren<Transform>().GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                    foreach (var bone in importer.humanDescription.skeleton)
                        if (byName.TryGetValue(bone.name, out var t) && t != model.transform)
                            t.SetLocalPositionAndRotation(bone.position, bone.rotation);
                    var bones = byName.Values.GroupBy(t => t.name.Substring(t.name.LastIndexOf(':') + 1)).ToDictionary(g => g.Key, g => g.First());
                    string dump = string.Join("; ", new[] { "Hips", "LeftArm", "LeftHand", "RightHand", "LeftFoot", "LeftToe_End" }
                        .Where(bones.ContainsKey).Select(n => $"{n} {bones[n].position:F3}"));
                    Assert.That(Mathf.Abs(bones["LeftHand"].position.y - bones["LeftArm"].position.y), Is.LessThan(0.05f), $"{name}: arms level. {dump}");
                    Assert.That(bones["LeftHand"].position.x, Is.LessThan(bones["LeftArm"].position.x - 0.4f), $"{name}: left arm out to -X. {dump}");
                    Assert.That(bones["RightHand"].position.x, Is.GreaterThan(0.4f), $"{name}: right arm out to +X. {dump}");
                    Assert.That(bones["LeftFoot"].position.y, Is.InRange(0.02f, 0.2f), $"{name}: feet on the ground. {dump}");
                    if (bones.ContainsKey("LeftToeBase"))
                        Assert.That(bones["LeftToeBase"].position.y, Is.LessThan(bones["LeftFoot"].position.y - 0.03f), $"{name}: toes down, not up. {dump}");
                    Assert.That(bones["Hips"].position.y, Is.InRange(0.85f, 1.15f), $"{name}: legs straight. {dump}");
                }
                finally
                {
                    Object.DestroyImmediate(model);
                }
            }
        }

        [Test]
        public void MixamoClipsFitTheModel()
        {
            var present = PresentMixamo();
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath));
            var animator = model.GetComponent<Animator>();
            try
            {
                Assert.That(animator != null && animator.isHuman, Is.True);
                animator.applyRootMotion = false;
                var head = model.GetComponentsInChildren<Transform>().First(t => t.name.EndsWith("HeadTop_End"));
                var leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                var rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
                foreach (string name in present.Where(n => n != "Idle_To_Running"))
                {
                    var clip = HumanoidAnimator.Mixamo(name);
                    float lowestTop = float.MaxValue, highestTop = 0f, lowestFoot = float.MaxValue, drift = 0f;
                    float footLow = float.MaxValue, footHigh = float.MinValue;
                    AnimationMode.StartAnimationMode();
                    try
                    {
                        for (int i = 0; i < 8; i++)
                        {
                            AnimationMode.BeginSampling();
                            AnimationMode.SampleAnimationClip(model, clip, clip.length * i / 8f);
                            AnimationMode.EndSampling();
                            float top = head.position.y - model.transform.position.y;
                            lowestTop = Mathf.Min(lowestTop, top);
                            highestTop = Mathf.Max(highestTop, top);
                            lowestFoot = Mathf.Min(lowestFoot, Mathf.Min(leftFoot.position.y, rightFoot.position.y) - model.transform.position.y);
                            Vector3 hips = animator.GetBoneTransform(HumanBodyBones.Hips).position - model.transform.position;
                            float stride = leftFoot.position.z - model.transform.position.z - hips.z;
                            footLow = Mathf.Min(footLow, stride);
                            footHigh = Mathf.Max(footHigh, stride);
                            drift = Mathf.Max(drift, new Vector2(hips.x, hips.z).magnitude);
                        }
                    }
                    finally
                    {
                        AnimationMode.StopAnimationMode();
                    }
                    Debug.Log($"[Measure] Mixamo {name} on the model: head top {lowestTop:0.000}-{highestTop:0.000}, lowest foot {lowestFoot:0.000}, hips off centre {drift:0.000}, foot swing {footHigh - footLow:0.000}");
                    bool moves = new Vector2(clip.averageSpeed.x, clip.averageSpeed.z).magnitude > 0.2f;
                    if (moves)
                        Assert.That(footHigh - footLow, Is.GreaterThan(0.05f), $"{name}: the clip moved the legs (if not, sampling did nothing).");
                    else
                        Assert.That(highestTop - lowestTop, Is.LessThan(0.15f), $"{name}: an idle stays put.");
                    bool crouched = name.StartsWith("Crouch"), sitting = name.StartsWith("Sitting");
                    Assert.That(highestTop, sitting ? Is.InRange(1.0f, 1.45f) : crouched ? Is.InRange(0.8f, 1.65f) : Is.InRange(1.5f, 1.9f), $"{name}: head height.");
                    Assert.That(lowestFoot, Is.InRange(-0.05f, 0.2f), $"{name}: feet on the ground.");
                    // Sampling here leaves the clip's travel in the pose; the play tests check that people walk on the spot.
                }
            }
            finally
            {
                Object.DestroyImmediate(model);
            }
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
            var g = HumanoidBody.Gait.Generated;
            Assert.That(HumanoidBody.Pace(g.walk, 0f, 0f, g), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(HumanoidBody.Pace(HumanoidBody.RunThreshold, 0f, 0f, g), Is.EqualTo(HumanoidBody.RunThreshold / g.run).Within(1e-4f));
            Assert.That(HumanoidBody.Pace(6f, 0f, 0f, g), Is.EqualTo(HumanoidBody.MaxPace), "Sprinting caps the cadence.");
            Assert.That(HumanoidBody.Pace(0f, 0f, 0f, g), Is.EqualTo(1f), "Standing still, the idle plays at its own speed.");
            Assert.That(HumanoidBody.Pace(0.25f, 0f, 0f, g), Is.EqualTo(Mathf.Lerp(1f, HumanoidBody.MinPace, 0.5f)).Within(1e-4f), "Easing into a walk.");
            Assert.That(HumanoidBody.Pace(1f, 1f, 0f, g), Is.EqualTo(1f / g.lowWalk).Within(1e-4f));

            // Mixamo's clips walk at their own speeds.
            var m = new HumanoidBody.Gait { walk = 1.83f, run = 3f, crouchWalk = 1.42f, lowWalk = 0.94f, back = 1.1f };
            Assert.That(HumanoidBody.Pace(1.5f, 0f, 0f, m), Is.EqualTo(1.5f / 1.83f).Within(1e-4f));
            Assert.That(HumanoidBody.Pace(1.1f, 0f, 1f, m), Is.EqualTo(1f).Within(1e-4f), "Walking backwards at its own speed.");
            Assert.That(HumanoidBody.Pace(1.2f, HumanoidBody.CrouchPoseThreshold, 0f, m), Is.EqualTo(1.2f / 1.42f).Within(1e-4f));
            Assert.That(HumanoidBody.Pace(0.94f, 1f, 0f, m), Is.EqualTo(1f).Within(1e-4f), "Moving low.");
        }

        [Test]
        public void TheWalkRunsBackwardsOnlyWithoutABackwardsClip()
        {
            var g = HumanoidBody.Gait.Generated;
            var m = new HumanoidBody.Gait { walk = 1.83f, run = 3f, crouchWalk = 1.42f, lowWalk = 0.94f, back = 1.1f };
            Assert.That(HumanoidBody.Reversed(1f, 0f, g), Is.True, "No backwards clip: the walk plays in reverse.");
            Assert.That(HumanoidBody.Reversed(1f, 0f, m), Is.False, "The backwards clip plays forwards.");
            Assert.That(HumanoidBody.Reversed(1f, 1f, m), Is.True, "Crouched, the crouch walk plays in reverse.");
            Assert.That(HumanoidBody.Reversed(0f, 0f, g), Is.False);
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
