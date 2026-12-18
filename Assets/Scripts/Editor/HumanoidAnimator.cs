using System.Collections.Generic;
using System.Linq;
using LastDelivery.Characters;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using static LastDelivery.EditorTools.EditorAssetUtil;

namespace LastDelivery.EditorTools
{
    /// <summary>
    /// Builds the people's animator controller from the model's clips. One state, a blend on Crouch
    /// between three blends on Speed:
    ///   standing: idle, walk, run (and, on Back, idle and walking backwards);
    ///   crouched: crouch, crouch walk;  hiding low: cover, low crouch walk.
    /// The moving clips come from Mixamo files in <see cref="MixamoFolder"/> when they're there (kept
    /// out of git), otherwise from the clips generated with the model. Pace scales playback so the
    /// feet keep up with the ground. The base layer runs IK, which <see cref="HumanoidBody"/> uses for
    /// the hands and the head. Rebuilt in place, so the asset keeps its GUID and the scenes their
    /// reference.
    /// </summary>
    public static class HumanoidAnimator
    {
        public const string ControllerPath = "Assets/Data/Characters/Humanoid.controller";

        public static readonly string[] RequiredClips =
        {
            "Pose_Standing", "WalkCycle", "RunCycle", "Pose_Crouch", "CrouchWalk", "Pose_Cover",
        };

        public const string MixamoFolder = CharacterModelImporter.MixamoFolder;

        /// <summary>Mixamo files the controller uses when present, each standing in for a generated clip.</summary>
        public static readonly string[] MixamoClips =
        {
            "Idle", "Crouch_Idle", "Sitting_Idle", "Walking", "Walking_Backwards", "Crouched_Walking", "Crouched_Walking_1", "Running", "Idle_To_Running",
        };

        /// <summary>Ground speeds of the Mixamo clips, measured from their root travel, for when Unity reports none.</summary>
        static readonly Dictionary<string, float> MixamoSpeeds = new Dictionary<string, float>
        {
            { "Walking", 1.83f }, { "Walking_Backwards", 1.10f }, { "Crouched_Walking", 1.42f }, { "Crouched_Walking_1", 0.94f },
            { "Running", 3.5f },
        };

        /// <summary>The clips the controller plays, and the ground speeds they were made at.</summary>
        public sealed class Selection
        {
            public AnimationClip idle, walk, run, crouch, crouchWalk, cover, lowWalk, back;
            /// <summary>Sitting on a bench; null without the Mixamo file (no one is seated then).</summary>
            public AnimationClip sit;
            public HumanoidBody.Gait gait;
        }

        /// <summary>The clip in a Mixamo file, or null when the file isn't there.</summary>
        public static AnimationClip Mixamo(string name) =>
            AssetDatabase.LoadAllAssetsAtPath(MixamoFolder + name + ".fbx").OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));

        /// <summary>Picks the clips: Mixamo's where there are, the model's own otherwise. Null if the model is missing some.</summary>
        public static Selection Choose()
        {
            var clips = ModelClips(HumanoidKit.ModelPath);
            if (RequiredClips.Any(c => !clips.ContainsKey(c)))
                return null;
            var generated = HumanoidBody.Gait.Generated;
            var pick = new Selection
            {
                idle = Mixamo("Idle") ?? clips["Pose_Standing"],
                crouch = Mixamo("Crouch_Idle") ?? clips["Pose_Crouch"],
                // The cover pose stays ours: it keeps the head under the diner's 1.05 m counter.
                cover = clips["Pose_Cover"],
                sit = Mixamo("Sitting_Idle"),
                gait = generated,
            };
            pick.run = Either("Running", clips["RunCycle"], generated.run, out pick.gait.run);
            pick.walk = Either("Walking", clips["WalkCycle"], generated.walk, out pick.gait.walk);
            pick.crouchWalk = Either("Crouched_Walking", clips["CrouchWalk"], generated.crouchWalk, out pick.gait.crouchWalk);
            pick.lowWalk = Either("Crouched_Walking_1", clips["CrouchWalk"], generated.lowWalk, out pick.gait.lowWalk);
            pick.back = Either("Walking_Backwards", null, 0f, out pick.gait.back);
            return pick;
        }

        static AnimationClip Either(string mixamo, AnimationClip fallback, float fallbackSpeed, out float speed)
        {
            var clip = Mixamo(mixamo);
            if (clip == null)
            {
                speed = fallbackSpeed;
                return fallback;
            }
            float measured = new Vector2(clip.averageSpeed.x, clip.averageSpeed.z).magnitude;
            speed = measured > 0.2f ? measured : MixamoSpeeds[mixamo];
            return clip;
        }

        /// <summary>The ground speeds of the clips the controller plays now, for <see cref="HumanoidBody"/>.</summary>
        public static HumanoidBody.Gait CurrentGait() => Choose()?.gait ?? HumanoidBody.Gait.Generated;

        public static AnimatorController Load() => AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);

        public static Dictionary<string, AnimationClip> ModelClips(string modelPath)
        {
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>())
                if (!clip.name.StartsWith("__preview__"))
                    clips[clip.name] = clip;
            return clips;
        }

        /// <summary>Creates or rebuilds the controller; null (with a warning) if the model isn't there.</summary>
        public static AnimatorController Ensure()
        {
            var clips = ModelClips(HumanoidKit.ModelPath);
            var missing = RequiredClips.Where(c => !clips.ContainsKey(c)).ToArray();
            if (missing.Length > 0)
            {
                Debug.LogWarning($"[Characters] {HumanoidKit.ModelPath} is missing clips {string.Join(", ", missing)}; people stay greybox.");
                return null;
            }
            MixamoRig.EnsureAll();
            var pick = Choose();
            Debug.Log($"[Characters] Animator clips: idle {pick.idle.name}, crouch {pick.crouch.name}, walk {pick.walk.name} ({pick.gait.walk:F2} m/s), run {pick.run.name} ({pick.gait.run:F2}), crouch walk {pick.crouchWalk.name} " +
                $"({pick.gait.crouchWalk:F2}), low walk {pick.lowWalk.name} ({pick.gait.lowWalk:F2}), " +
                $"backwards {(pick.back != null ? $"{pick.back.name} ({pick.gait.back:F2})" : "walk reversed")}, " +
                $"sitting {(pick.sit != null ? pick.sit.name : "none (booth men stand)")}.");

            EnsureFolder("Assets/Data/Characters");
            var controller = Load() ?? AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

            foreach (var p in controller.parameters)
                controller.RemoveParameter(p);
            var machine = controller.layers[0].stateMachine;
            foreach (var s in machine.states)
                machine.RemoveState(s.state);
            foreach (var tree in AssetDatabase.LoadAllAssetsAtPath(ControllerPath).OfType<BlendTree>())
            {
                AssetDatabase.RemoveObjectFromAsset(tree);
                Object.DestroyImmediate(tree, true);
            }

            controller.AddParameter(new AnimatorControllerParameter { name = "Speed", type = AnimatorControllerParameterType.Float });
            controller.AddParameter(new AnimatorControllerParameter { name = "Crouch", type = AnimatorControllerParameterType.Float });
            controller.AddParameter(new AnimatorControllerParameter { name = "Pace", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            controller.AddParameter(new AnimatorControllerParameter { name = "Back", type = AnimatorControllerParameterType.Float });
            controller.AddParameter(new AnimatorControllerParameter { name = "Seated", type = AnimatorControllerParameterType.Float });

            var forward = Tree(controller, "Standing", "Speed");
            forward.AddChild(pick.idle, 0f);
            forward.AddChild(pick.walk, HumanoidBody.WalkThreshold);
            forward.AddChild(pick.run, HumanoidBody.RunThreshold);
            Motion stand = forward;
            if (pick.back != null)
            {
                var backing = Tree(controller, "Backing", "Speed");
                backing.AddChild(pick.idle, 0f);
                backing.AddChild(pick.back, HumanoidBody.WalkThreshold);
                var either = Tree(controller, "Standing Either Way", "Back");
                either.AddChild(forward, 0f);
                either.AddChild(backing, 1f);
                stand = either;
            }

            var crouch = Tree(controller, "Crouched", "Speed");
            crouch.AddChild(pick.crouch, 0f);
            crouch.AddChild(pick.crouchWalk, HumanoidBody.WalkThreshold);

            var low = Tree(controller, "Hiding Low", "Speed");
            low.AddChild(pick.cover, 0f);
            low.AddChild(pick.lowWalk, HumanoidBody.WalkThreshold);

            var locomotion = Tree(controller, "Locomotion", "Crouch");
            locomotion.AddChild(stand, 0f);
            locomotion.AddChild(crouch, HumanoidBody.CrouchPoseThreshold);
            locomotion.AddChild(low, 1f);
            Motion root = locomotion;
            if (pick.sit != null)
            {
                var seated = Tree(controller, "Seated Or Not", "Seated");
                seated.AddChild(locomotion, 0f);
                seated.AddChild(pick.sit, 1f);
                root = seated;
            }

            var state = machine.AddState("Locomotion");
            state.motion = root;
            state.speedParameterActive = true;
            state.speedParameter = "Pace";
            state.iKOnFeet = true;
            state.writeDefaultValues = true;
            machine.defaultState = state;

            var layers = controller.layers;
            layers[0].iKPass = true;
            controller.layers = layers;

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        /// <summary>Every clip under a blend tree, however deep.</summary>
        public static IEnumerable<AnimationClip> ClipsUnder(Motion motion)
        {
            if (motion is AnimationClip clip)
                yield return clip;
            else if (motion is BlendTree tree)
                foreach (var child in tree.children)
                    foreach (var c in ClipsUnder(child.motion))
                        yield return c;
        }

        static BlendTree Tree(AnimatorController controller, string name, string parameter)
        {
            var tree = new BlendTree
            {
                name = name,
                blendType = BlendTreeType.Simple1D,
                blendParameter = parameter,
                useAutomaticThresholds = false,
                hideFlags = HideFlags.HideInHierarchy,
            };
            AssetDatabase.AddObjectToAsset(tree, controller);
            return tree;
        }
    }
}
