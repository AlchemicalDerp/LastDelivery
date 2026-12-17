using LastDelivery.AI;
using LastDelivery.Combat;
using UnityEditor;
using UnityEngine;
using static LastDelivery.EditorTools.EditorAssetUtil;

namespace LastDelivery.EditorTools
{
    /// <summary>
    /// Creates the Milestone 2 weapon and enemy data under Assets/Data. Values are only written when
    /// an asset is first created, so tuning done in the inspector is never overwritten.
    /// </summary>
    public static class CombatData
    {
        public const string RevolverPath = "Assets/Data/Weapons/Revolver38.asset";
        public const string TommyGunPath = "Assets/Data/Weapons/TommyGun.asset";
        public const string GunmanPath = "Assets/Data/Enemies/Gunman.asset";
        public const string HeavyPath = "Assets/Data/Enemies/Heavy.asset";

        public static WeaponDefinition Revolver => AssetDatabase.LoadAssetAtPath<WeaponDefinition>(RevolverPath);
        public static WeaponDefinition TommyGun => AssetDatabase.LoadAssetAtPath<WeaponDefinition>(TommyGunPath);
        public static EnemyArchetype Gunman => AssetDatabase.LoadAssetAtPath<EnemyArchetype>(GunmanPath);
        public static EnemyArchetype Heavy => AssetDatabase.LoadAssetAtPath<EnemyArchetype>(HeavyPath);

        public static void EnsureAssets()
        {
            var revolver = CreateIfMissing<WeaponDefinition>(RevolverPath, w =>
            {
                w.id = "revolver38";
                w.displayName = ".38 Snub-Nose";
                w.concealable = true;
                w.fireMode = FireMode.SemiAuto;
                w.roundsPerMinute = 150f; // a double-action trigger pull, not a fire-rate cap anyone hits by accident
                w.magazineSize = 6;
                w.startingReserve = 18;
                w.maxReserve = 36;
                w.damage = 34f;          // three to the body
                w.headMultiplier = 3f;   // one to the head
                w.limbMultiplier = 0.7f;
                w.falloffStart = 10f;
                w.falloffEnd = 25f;
                w.minDamageScale = 0.55f;
                w.range = 80f;
                w.impactForce = 5f;
                w.aimSpreadDeg = 0.5f;
                w.hipSpreadDeg = 2.8f;
                w.blindFireSpreadDeg = 8f;
                w.bloomPerShotDeg = 1.6f;
                w.maxBloomDeg = 5f;
                w.bloomRecoveryDegPerSec = 6f;
                w.movingSpreadMultiplier = 1.5f;
                w.recoilPitchDeg = 3.2f;
                w.recoilYawDeg = 0.8f;
                w.reloadStyle = ReloadStyle.SingleRounds;
                w.reloadTime = 0.9f;          // swing out the cylinder, eject the empties
                w.reloadPerRoundTime = 0.5f;  // six rounds by hand: 3.9 s for a full reload
                w.equipTime = 0.35f;
                w.noiseRadius = 55f;
                w.loudness = 0.85f;
                w.body = 0.45f;
                w.tracer = false;
            });

            var tommy = CreateIfMissing<WeaponDefinition>(TommyGunPath, w =>
            {
                w.id = "tommygun";
                w.displayName = "Tommy Gun";
                w.concealable = false;
                w.fireMode = FireMode.FullAuto;
                w.roundsPerMinute = 700f;
                w.magazineSize = 50; // drum
                w.startingReserve = 50;
                w.maxReserve = 100;
                w.damage = 22f;
                w.headMultiplier = 2.5f;
                w.limbMultiplier = 0.7f;
                w.falloffStart = 12f;
                w.falloffEnd = 30f;
                w.minDamageScale = 0.5f;
                w.range = 90f;
                w.impactForce = 4f;
                w.aimSpreadDeg = 1.2f;
                w.hipSpreadDeg = 3.5f;
                w.blindFireSpreadDeg = 9f;
                w.bloomPerShotDeg = 0.5f;
                w.maxBloomDeg = 6f;
                w.bloomRecoveryDegPerSec = 8f;
                w.movingSpreadMultiplier = 1.4f;
                w.recoilPitchDeg = 0.9f;
                w.recoilYawDeg = 0.6f;
                w.reloadStyle = ReloadStyle.Magazine;
                w.reloadTime = 3.6f; // swapping a drum is slow
                w.equipTime = 0.6f;
                w.noiseRadius = 80f;
                w.loudness = 1f;
                w.body = 0.8f;
                w.tracer = true;
            });

            CreateIfMissing<EnemyArchetype>(GunmanPath, e =>
            {
                e.displayName = "Gunman";
                e.weapon = revolver;
                e.health = 100f;
                e.damageToPlayerScale = 0.5f;
                e.reactionTime = 0.6f;
                e.preferredRange = 8f;
                e.spreadMultiplier = 2f;
                e.firstBurstExtraSpread = 3f;
                e.aimTime = 0.55f;
                e.burstMin = 1;
                e.burstMax = 3;
                e.hideTime = new Vector2(1.4f, 2.6f);
                e.courage = 3f;
                e.alertLines = new[] { "It's him!", "That's the one. Get him!", "Over there!" };
                e.reloadLines = new[] { "Reloading!", "Cover me, I'm empty!" };
                e.hurtLines = new[] { "I'm hit!", "Ahh, my arm!" };
                e.flankLines = new[] { "He's coming around!", "Watch the side!" };
            });

            CreateIfMissing<EnemyArchetype>(HeavyPath, e =>
            {
                e.displayName = "Heavy";
                e.weapon = tommy;
                e.health = 130f;
                e.damageToPlayerScale = 0.4f;
                e.reactionTime = 0.7f;
                e.preferredRange = 10f;
                e.spreadMultiplier = 1.6f;
                e.firstBurstExtraSpread = 4f;
                e.aimTime = 0.7f;
                e.burstMin = 5;
                e.burstMax = 9;
                e.hideTime = new Vector2(2f, 3.2f);
                e.courage = 4f;
                e.runSpeed = 3.4f;
                e.alertLines = new[] { "Keep his head down!", "In there! Go!" };
                e.reloadLines = new[] { "Changing drums!" };
                e.hurtLines = new[] { "Damn it!" };
                e.flankLines = new[] { "He's moving!" };
            });

            AssetDatabase.SaveAssets();
        }

        static T CreateIfMissing<T>(string path, System.Action<T> fill) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null)
                return existing;
            var asset = LoadOrCreate<T>(path);
            fill(asset);
            EditorUtility.SetDirty(asset);
            return asset;
        }
    }
}
