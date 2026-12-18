using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LastDelivery.EditorTools
{
    /// <summary>
    /// Gives each Mixamo file's avatar a T-pose. Animation-only Mixamo files have no bind pose, so
    /// Unity builds their avatar from the first frame of the animation (a step, arms down), and the
    /// clips then retarget badly. This does by script what the avatar window's "Enforce T-Pose" does:
    /// it poses a copy of the skeleton (spine and legs straight, arms and fingers out to the sides,
    /// feet on the ground), writes that pose into the importer's human description and reimports.
    /// Files already done are marked in the importer's user data and skipped.
    /// </summary>
    public static class MixamoRig
    {
        public const string Marker = "LastDelivery:TPose:1";

        /// <summary>Puts every Mixamo file present into a T-pose; returns how many it reimported.</summary>
        public static int EnsureAll()
        {
            int done = 0;
            foreach (string name in HumanoidAnimator.MixamoClips)
            {
                string path = HumanoidAnimator.MixamoFolder + name + ".fbx";
                if (File.Exists(path) && Ensure(path))
                    done++;
            }
            return done;
        }

        /// <summary>T-poses one file's avatar if it isn't already; true if it reimported.</summary>
        public static bool Ensure(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null || importer.animationType != ModelImporterAnimationType.Human)
                return false;
            if (importer.userData == Marker)
                return false;
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var description = importer.humanDescription;
            if (asset == null || description.human == null || description.human.Length == 0)
            {
                Debug.LogWarning($"[Characters] {path} has no humanoid bone map; its avatar keeps the first frame's pose.");
                return false;
            }

            var copy = Object.Instantiate(asset);
            try
            {
                copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var byName = new Dictionary<string, Transform>();
                foreach (var t in copy.GetComponentsInChildren<Transform>(true))
                    byName.TryAdd(t.name, t);
                var bones = new Dictionary<string, Transform>();
                foreach (var hb in description.human)
                    if (byName.TryGetValue(hb.boneName, out var t))
                        bones[hb.humanName] = t;
                if (!Pose(bones, out string why))
                {
                    Debug.LogWarning($"[Characters] Couldn't T-pose {path}: {why}.");
                    return false;
                }

                var skeleton = new List<SkeletonBone>();
                foreach (var t in copy.GetComponentsInChildren<Transform>(true))
                {
                    skeleton.Add(new SkeletonBone
                    {
                        name = t == copy.transform ? asset.name : t.name,
                        position = t.localPosition,
                        rotation = t.localRotation,
                        scale = t.localScale,
                    });
                }
                description.skeleton = skeleton.ToArray();
                importer.humanDescription = description;
                importer.userData = Marker;
                importer.SaveAndReimport();
                Debug.Log($"[Characters] T-posed the avatar of {path}.");
                return true;
            }
            finally
            {
                Object.DestroyImmediate(copy);
            }
        }

        /// <summary>
        /// Poses a humanoid skeleton facing +Z: hips square, spine, neck and legs straight, arms,
        /// hands and fingers straight out to the sides, then lowered so the feet are on the ground.
        /// </summary>
        public static bool Pose(Dictionary<string, Transform> bones, out string why)
        {
            why = null;
            Transform B(string n) => bones.TryGetValue(n, out var t) ? t : null;
            var hips = B("Hips");
            var leftLeg = B("LeftUpperLeg");
            var rightLeg = B("RightUpperLeg");
            var spine = B("Spine");
            if (hips == null || leftLeg == null || rightLeg == null || spine == null)
            {
                why = "missing hips, spine or legs";
                return false;
            }

            // Hips: left-to-right along +X, spine up +Y.
            Vector3 right = (rightLeg.position - leftLeg.position).normalized;
            Vector3 up = Vector3.ProjectOnPlane(spine.position - hips.position, right).normalized;
            if (right.sqrMagnitude < 0.5f || up.sqrMagnitude < 0.5f)
            {
                why = "hips have no width or spine";
                return false;
            }
            Quaternion now = Quaternion.LookRotation(Vector3.Cross(right, up), up);
            hips.rotation = Quaternion.Inverse(now) * hips.rotation;

            // Each bone points at the next along its chain.
            void Aim(string bone, string next, Vector3 direction)
            {
                var a = B(bone);
                var b = B(next);
                if (a == null || b == null)
                    return;
                Vector3 d = b.position - a.position;
                if (d.sqrMagnitude < 1e-8f)
                    return;
                a.rotation = Quaternion.FromToRotation(d, direction) * a.rotation;
            }

            string[] trunk = { "Spine", "Chest", "UpperChest", "Neck", "Head" };
            var present = trunk.Where(n => B(n) != null).ToArray();
            for (int i = 0; i + 1 < present.Length; i++)
                Aim(present[i], present[i + 1], Vector3.up);

            foreach (var (side, x) in new[] { ("Left", -1f), ("Right", 1f) })
            {
                Vector3 outward = new Vector3(x, 0f, 0f);
                Aim(side + "Shoulder", side + "UpperArm", outward);
                Aim(side + "UpperArm", side + "LowerArm", outward);
                Aim(side + "LowerArm", side + "Hand", outward);
                Aim(side + "Hand", side + " Middle Proximal", outward);
                foreach (string finger in new[] { "Index", "Middle", "Ring", "Little" })
                {
                    Aim($"{side} {finger} Proximal", $"{side} {finger} Intermediate", outward);
                    Aim($"{side} {finger} Intermediate", $"{side} {finger} Distal", outward);
                }
                Aim(side + "UpperLeg", side + "LowerLeg", Vector3.down);
                Aim(side + "LowerLeg", side + "Foot", Vector3.down);
                // Feet: toes straight ahead, keeping how far they point down.
                var foot = B(side + "Foot");
                var toes = B(side + "Toes");
                if (foot != null && toes != null)
                {
                    Vector3 d = toes.position - foot.position;
                    Vector3 flat = new Vector3(0f, d.y, new Vector2(d.x, d.z).magnitude);
                    if (flat.sqrMagnitude > 1e-8f)
                        foot.rotation = Quaternion.FromToRotation(d, flat) * foot.rotation;
                }
            }

            // Stand it on the ground, centred over the origin.
            float lowest = float.MaxValue;
            foreach (string side in new[] { "Left", "Right" })
            {
                var foot = B(side + "Foot");
                if (foot == null)
                    continue;
                foreach (var t in foot.GetComponentsInChildren<Transform>(true))
                    lowest = Mathf.Min(lowest, t.position.y);
            }
            if (lowest < float.MaxValue)
                hips.position -= new Vector3(hips.position.x, lowest, hips.position.z);
            return true;
        }
    }
}
