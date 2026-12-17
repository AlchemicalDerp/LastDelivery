using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastDelivery.EditorTools
{
    /// <summary>Small helpers shared by the setup and scene-building scripts.</summary>
    public static class EditorAssetUtil
    {
        public static void EnsureFolder(string assetFolder)
        {
            if (AssetDatabase.IsValidFolder(assetFolder))
                return;
            string parent = Path.GetDirectoryName(assetFolder)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(assetFolder));
        }

        public static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
                return asset;
            EnsureFolder(Path.GetDirectoryName(path)?.Replace('\\', '/'));
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        /// <summary>Returns the profile's component of type T, adding it as a sub-asset if missing.</summary>
        public static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T existing))
                return existing;
            var component = profile.Add<T>(overrides: false);
            component.name = typeof(T).Name;
            component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(profile);
            return component;
        }

        /// <summary>Sets a serialized field by name, for components whose fields are private.</summary>
        public static void SetField(Object target, string propertyName, Object value)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(propertyName);
            if (property == null)
                throw new System.ArgumentException($"{target.GetType().Name} has no serialized field '{propertyName}'.");
            property.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetField(Object target, string propertyName, float value)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(propertyName)
                ?? throw new System.ArgumentException($"{target.GetType().Name} has no serialized field '{propertyName}'.");
            property.floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetField(Object target, string propertyName, int value)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(propertyName)
                ?? throw new System.ArgumentException($"{target.GetType().Name} has no serialized field '{propertyName}'.");
            property.intValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetField(Object target, string propertyName, bool value)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(propertyName)
                ?? throw new System.ArgumentException($"{target.GetType().Name} has no serialized field '{propertyName}'.");
            property.boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Fails a batch-mode run with a clear message, or throws in the editor.</summary>
        public static void Fail(string message)
        {
            Debug.LogError(message);
            if (Application.isBatchMode)
                EditorApplication.Exit(1);
            throw new System.InvalidOperationException(message);
        }
    }
}
