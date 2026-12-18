using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;

namespace LastDelivery.EditorTools
{
    /// <summary>
    /// Import rules for rigged people under Assets/Art/Characters: a humanoid avatar from the model,
    /// no imported materials (the builders colour clothes per role), and every take as a looping clip
    /// named after its action ("Rig|WalkCycle" becomes "WalkCycle") with the root baked in place, since
    /// the controllers move characters, not the clips. A new model dropped in the folder gets the same.
    ///
    /// Mixamo files in Assets/ThirdParty/Mixamo (animation only, "without skin") get their own avatar,
    /// so Unity can retarget them onto our model, and one clip named after the file. Their walks travel;
    /// the travel is taken out as root motion, which the animators don't apply, so they walk on the spot.
    /// Their avatars start from the first frame's pose; <see cref="MixamoRig"/> then T-poses them.
    /// </summary>
    public sealed class CharacterModelImporter : AssetPostprocessor
    {
        public const string Folder = "Assets/Art/Characters/";

        public const string MixamoFolder = "Assets/ThirdParty/Mixamo/";

        public override uint GetVersion() => 3;

        public static bool Applies(string path) =>
            path.StartsWith(Folder, StringComparison.Ordinal) && path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);

        public static bool IsMixamo(string path) =>
            path.StartsWith(MixamoFolder, StringComparison.Ordinal) && path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);

        /// <summary>Clips that play once (a start, a stop) rather than loop: Mixamo names them "X_To_Y".</summary>
        public static bool Loops(string clipName) => clipName.IndexOf("_To_", StringComparison.OrdinalIgnoreCase) < 0;

        void OnPreprocessModel()
        {
            if (IsMixamo(assetPath))
            {
                var mixamo = (ModelImporter)assetImporter;
                mixamo.useFileScale = true;
                mixamo.importCameras = false;
                mixamo.importLights = false;
                mixamo.importVisibility = false;
                mixamo.importBlendShapes = false;
                mixamo.materialImportMode = ModelImporterMaterialImportMode.None;
                // Set only when different, so the T-pose MixamoRig wrote into the avatar survives.
                if (mixamo.animationType != ModelImporterAnimationType.Human)
                    mixamo.animationType = ModelImporterAnimationType.Human;
                if (mixamo.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
                    mixamo.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mixamo.importAnimation = true;
                return;
            }
            if (!Applies(assetPath))
                return;
            var model = (ModelImporter)assetImporter;
            model.globalScale = 1f;
            model.useFileScale = true;
            model.importCameras = false;
            model.importLights = false;
            model.importVisibility = false;
            model.importBlendShapes = true;
            model.materialImportMode = ModelImporterMaterialImportMode.None;
            model.animationType = ModelImporterAnimationType.Human;
            model.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            model.optimizeGameObjects = false; // the builders hang hit boxes and hats on the bones
            model.importAnimation = true;
        }

        void OnPreprocessAnimation()
        {
            if (IsMixamo(assetPath))
            {
                MixamoClip((ModelImporter)assetImporter, Path.GetFileNameWithoutExtension(assetPath));
                return;
            }
            if (!Applies(assetPath))
                return;
            var model = (ModelImporter)assetImporter;
            var clips = new List<ModelImporterClipAnimation>();
            var seen = new HashSet<string>();
            foreach (var clip in model.defaultClipAnimations)
            {
                string name = ClipName(clip.takeName);
                if (!seen.Add(name))
                    continue;
                clip.name = name;
                clip.loopTime = true;
                clip.lockRootRotation = true;
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = true;
                clip.keepOriginalPositionY = true;
                clip.keepOriginalPositionXZ = true;
                clip.heightFromFeet = false;
                clip.mirror = false;
                clips.Add(clip);
            }
            model.clipAnimations = clips.ToArray();
        }

        static void MixamoClip(ModelImporter model, string name)
        {
            var takes = model.defaultClipAnimations;
            if (takes.Length == 0)
                return;
            var clip = takes[0];
            clip.name = name;
            clip.loopTime = Loops(name);
            clip.loopPose = clip.loopTime;
            // Turning stays in the pose, facing the way the file walks. Mixamo's crouched and backwards
            // walks turn the body 17-45 degrees off their line of travel (a sneaking stance); squaring
            // them up to the body would make the feet step diagonally.
            clip.lockRootRotation = true;
            clip.keepOriginalOrientation = true;
            clip.lockRootHeightY = true;
            clip.keepOriginalPositionY = true;
            clip.heightFromFeet = false;
            // Travel comes out of the pose so the body walks on the spot; the controllers move people.
            clip.lockRootPositionXZ = false;
            clip.keepOriginalPositionXZ = false;
            clip.mirror = false;
            model.clipAnimations = new[] { clip };
        }

        /// <summary>The action name from a take name such as "Rig|Pose_Standing".</summary>
        public static string ClipName(string takeName)
        {
            int bar = takeName.LastIndexOf('|');
            return bar >= 0 ? takeName.Substring(bar + 1) : takeName;
        }
    }
}
