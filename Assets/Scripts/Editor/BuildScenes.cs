using System.Collections.Generic;
using UnityEditor;

namespace LastDelivery.EditorTools
{
    /// <summary>The scenes in a player build, in order. The first one opens on launch; F10 steps through the rest.</summary>
    public static class BuildScenes
    {
        public static readonly string[] Order =
        {
            VehicleTrackBuilder.ScenePath,
            CombatRoomBuilder.ScenePath,
            FoundationSceneBuilder.ScenePath,
        };

        public static void Apply()
        {
            var scenes = new List<EditorBuildSettingsScene>();
            foreach (var path in Order)
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
                    scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
