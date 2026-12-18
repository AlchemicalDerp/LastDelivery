using System;
using System.Collections.Generic;
using UnityEditor;

namespace LastDelivery.EditorTools
{
    /// <summary>
    /// Import rules for rigged people under Assets/Art/Characters: a humanoid avatar from the model,
    /// no imported materials (the builders colour clothes per role), and every take as a looping clip
    /// named after its action ("Rig|WalkCycle" becomes "WalkCycle") with the root baked in place, since
    /// the controllers move characters, not the clips. A new model dropped in the folder gets the same.
    /// </summary>
    public sealed class CharacterModelImporter : AssetPostprocessor
    {
        public const string Folder = "Assets/Art/Characters/";

        public override uint GetVersion() => 1;

        public static bool Applies(string path) =>
            path.StartsWith(Folder, StringComparison.Ordinal) && path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);

        void OnPreprocessModel()
        {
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

        /// <summary>The action name from a take name such as "Rig|Pose_Standing".</summary>
        public static string ClipName(string takeName)
        {
            int bar = takeName.LastIndexOf('|');
            return bar >= 0 ? takeName.Substring(bar + 1) : takeName;
        }
    }
}
