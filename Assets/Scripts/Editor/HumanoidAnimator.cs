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
    ///   standing: idle, walk, run;  crouched: crouch, crouch walk;  hiding low: cover, crouch walk.
    /// Pace scales playback so the feet keep up with the ground. The base layer runs IK, which
    /// <see cref="HumanoidBody"/> uses for the hands and the head. Rebuilt in place, so the asset
    /// keeps its GUID and the scenes their reference.
    /// </summary>
    public static class HumanoidAnimator
    {
        public const string ControllerPath = "Assets/Data/Characters/Humanoid.controller";

        public static readonly string[] RequiredClips =
        {
            "Pose_Standing", "WalkCycle", "RunCycle", "Pose_Crouch", "CrouchWalk", "Pose_Cover",
        };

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

            var stand = Tree(controller, "Standing", "Speed");
            stand.AddChild(clips["Pose_Standing"], 0f);
            stand.AddChild(clips["WalkCycle"], HumanoidBody.WalkThreshold);
            stand.AddChild(clips["RunCycle"], HumanoidBody.RunThreshold);

            var crouch = Tree(controller, "Crouched", "Speed");
            crouch.AddChild(clips["Pose_Crouch"], 0f);
            crouch.AddChild(clips["CrouchWalk"], HumanoidBody.WalkThreshold);

            var low = Tree(controller, "Hiding Low", "Speed");
            low.AddChild(clips["Pose_Cover"], 0f);
            low.AddChild(clips["CrouchWalk"], HumanoidBody.WalkThreshold);

            var locomotion = Tree(controller, "Locomotion", "Crouch");
            locomotion.AddChild(stand, 0f);
            locomotion.AddChild(crouch, HumanoidBody.CrouchPoseThreshold);
            locomotion.AddChild(low, 1f);

            var state = machine.AddState("Locomotion");
            state.motion = locomotion;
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
