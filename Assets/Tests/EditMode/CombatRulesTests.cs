using LastDelivery.AI;
using LastDelivery.Combat;
using LastDelivery.Core;
using LastDelivery.NPC;
using LastDelivery.Player;
using NUnit.Framework;
using UnityEngine;

namespace LastDelivery.Tests
{
    /// <summary>The combat rules that don't need a scene: weapons, health, fear, cover scoring.</summary>
    public class CombatRulesTests
    {
        WeaponDefinition revolver;
        WeaponDefinition tommy;

        [SetUp]
        public void CreateWeapons()
        {
            revolver = ScriptableObject.CreateInstance<WeaponDefinition>();
            revolver.fireMode = FireMode.SemiAuto;
            revolver.roundsPerMinute = 150f;
            revolver.magazineSize = 6;
            revolver.startingReserve = 18;
            revolver.maxReserve = 36;
            revolver.damage = 34f;
            revolver.headMultiplier = 3f;
            revolver.limbMultiplier = 0.7f;
            revolver.falloffStart = 10f;
            revolver.falloffEnd = 25f;
            revolver.minDamageScale = 0.55f;
            revolver.reloadStyle = ReloadStyle.SingleRounds;
            revolver.reloadTime = 0.9f;
            revolver.reloadPerRoundTime = 0.5f;
            revolver.aimSpreadDeg = 0.5f;
            revolver.hipSpreadDeg = 2.8f;
            revolver.blindFireSpreadDeg = 8f;
            revolver.bloomPerShotDeg = 1.6f;
            revolver.maxBloomDeg = 5f;
            revolver.bloomRecoveryDegPerSec = 6f;
            revolver.movingSpreadMultiplier = 1.5f;

            tommy = ScriptableObject.CreateInstance<WeaponDefinition>();
            tommy.fireMode = FireMode.FullAuto;
            tommy.roundsPerMinute = 600f;
            tommy.magazineSize = 50;
            tommy.startingReserve = 50;
            tommy.maxReserve = 100;
            tommy.reloadStyle = ReloadStyle.Magazine;
            tommy.reloadTime = 3.6f;
        }

        [TearDown]
        public void DestroyWeapons()
        {
            Object.DestroyImmediate(revolver);
            Object.DestroyImmediate(tommy);
        }

        // ---------------------------------------------------------------- Weapons

        [Test]
        public void FiringUsesARoundAndWaitsForTheTrigger()
        {
            var gun = WeaponState.Full(revolver);
            Assert.That(gun.TryFire(), Is.True);
            Assert.That(gun.Loaded, Is.EqualTo(5));
            Assert.That(gun.TryFire(), Is.False, "Too soon after the last shot.");
            gun.Tick(revolver.SecondsPerShot + 0.01f);
            Assert.That(gun.TryFire(), Is.True);
        }

        [Test]
        public void EmptyGunDoesNotFire()
        {
            var gun = new WeaponState(revolver, 0, 6);
            Assert.That(gun.IsEmpty, Is.True);
            Assert.That(gun.TryFire(), Is.False);
        }

        [Test]
        public void RevolverReloadsOneRoundAtATime()
        {
            var gun = new WeaponState(revolver, 0, 18);
            Assert.That(gun.StartReload(), Is.True);
            gun.Tick(revolver.reloadTime + revolver.reloadPerRoundTime + 0.01f);
            Assert.That(gun.Loaded, Is.EqualTo(1));
            Assert.That(gun.IsReloading, Is.True);
            for (int i = 0; i < 5; i++)
                gun.Tick(revolver.reloadPerRoundTime);
            Assert.That(gun.Loaded, Is.EqualTo(6));
            Assert.That(gun.Reserve, Is.EqualTo(12));
            Assert.That(gun.IsReloading, Is.False);
        }

        [Test]
        public void AFullRevolverReloadIsSlow()
        {
            float total = revolver.reloadTime + revolver.reloadPerRoundTime * revolver.magazineSize;
            Assert.That(total, Is.GreaterThan(3f), "The design asks for slow reloads.");
        }

        [Test]
        public void FiringInterruptsARevolverReload()
        {
            var gun = new WeaponState(revolver, 2, 18);
            gun.StartReload();
            gun.Tick(revolver.reloadTime + revolver.reloadPerRoundTime + 0.01f);
            Assert.That(gun.Loaded, Is.EqualTo(3));
            Assert.That(gun.TryFire(), Is.True);
            Assert.That(gun.IsReloading, Is.False);
            Assert.That(gun.Loaded, Is.EqualTo(2));
        }

        [Test]
        public void DrumReloadTopsUpAtTheEnd()
        {
            var gun = new WeaponState(tommy, 10, 100);
            gun.StartReload();
            gun.Tick(tommy.reloadTime - 0.1f);
            Assert.That(gun.Loaded, Is.EqualTo(10), "Nothing changes until the drum is in.");
            gun.Tick(0.2f);
            Assert.That(gun.Loaded, Is.EqualTo(50));
            Assert.That(gun.Reserve, Is.EqualTo(60));
        }

        [Test]
        public void NoReserveNoReload()
        {
            var gun = new WeaponState(tommy, 10, 0);
            Assert.That(gun.CanReload, Is.False);
            gun.InfiniteReserve = true;
            Assert.That(gun.CanReload, Is.True);
        }

        [Test]
        public void SpreadIsTightestAimedAndWidestBlind()
        {
            var gun = WeaponState.Full(revolver);
            float aimed = gun.SpreadDeg(ShotStance.Aimed, false);
            float hip = gun.SpreadDeg(ShotStance.Hip, false);
            float blind = gun.SpreadDeg(ShotStance.BlindFire, false);
            Assert.That(aimed, Is.LessThan(hip));
            Assert.That(hip, Is.LessThan(blind));
            Assert.That(gun.SpreadDeg(ShotStance.Aimed, true), Is.GreaterThan(aimed), "Moving spreads shots.");
        }

        [Test]
        public void BloomGrowsWithShotsAndRecovers()
        {
            var gun = WeaponState.Full(revolver);
            float before = gun.SpreadDeg(ShotStance.Aimed, false);
            gun.TryFire();
            Assert.That(gun.SpreadDeg(ShotStance.Aimed, false), Is.GreaterThan(before));
            gun.Tick(2f);
            Assert.That(gun.SpreadDeg(ShotStance.Aimed, false), Is.EqualTo(before).Within(1e-4f));
        }

        [Test]
        public void DamageFallsOffWithRangeButNotToNothing()
        {
            Assert.That(revolver.DamageAt(5f), Is.EqualTo(34f).Within(1e-4f));
            Assert.That(revolver.DamageAt(17.5f), Is.LessThan(34f).And.GreaterThan(34f * 0.55f));
            Assert.That(revolver.DamageAt(100f), Is.EqualTo(34f * 0.55f).Within(1e-4f));
        }

        [Test]
        public void HeadshotWithTheRevolverKills()
        {
            Assert.That(revolver.DamageAt(5f) * revolver.ZoneMultiplier(HitZone.Head), Is.GreaterThanOrEqualTo(100f));
            Assert.That(revolver.DamageAt(5f) * revolver.ZoneMultiplier(HitZone.Body) * 3f, Is.GreaterThanOrEqualTo(100f),
                "Three body shots kill.");
        }

        [Test]
        public void SpreadStaysInsideTheCone()
        {
            var random = new System.Random(3);
            for (int i = 0; i < 500; i++)
            {
                var d = Ballistics.Spread(Vector3.forward, 4f, random);
                Assert.That(Vector3.Angle(Vector3.forward, d), Is.LessThanOrEqualTo(4.001f));
                Assert.That(d.magnitude, Is.EqualTo(1f).Within(1e-4f));
            }
        }

        [Test]
        public void DistanceToSegment()
        {
            Assert.That(Ballistics.DistanceToSegment(new Vector3(0f, 1f, 5f), Vector3.zero, new Vector3(0f, 0f, 10f)),
                Is.EqualTo(1f).Within(1e-4f));
            Assert.That(Ballistics.DistanceToSegment(new Vector3(0f, 0f, -2f), Vector3.zero, new Vector3(0f, 0f, 10f)),
                Is.EqualTo(2f).Within(1e-4f), "Past the end, measure to the end point.");
        }

        // ---------------------------------------------------------------- Health

        [Test]
        public void HealthRegeneratesOnlyToTheCap()
        {
            var health = new Health(HealthSettings.Player);
            health.Damage(80f);
            Assert.That(health.Current, Is.EqualTo(20f));
            health.Tick(1f);
            Assert.That(health.Current, Is.EqualTo(20f), "No regeneration straight after a hit.");
            for (int i = 0; i < 100; i++)
                health.Tick(0.1f);
            Assert.That(health.Current, Is.EqualTo(health.RegenCap).Within(1e-3f));
            Assert.That(health.Current, Is.LessThan(health.Max));
        }

        [Test]
        public void HealthAboveTheCapDoesNotDrop()
        {
            var health = new Health(HealthSettings.Player);
            health.Damage(10f);
            for (int i = 0; i < 100; i++)
                health.Tick(0.1f);
            Assert.That(health.Current, Is.EqualTo(90f));
        }

        [Test]
        public void FirstAidRestoresTheRest()
        {
            var health = new Health(HealthSettings.Player);
            health.Damage(70f);
            health.HealToFull();
            Assert.That(health.Current, Is.EqualTo(health.Max));
        }

        [Test]
        public void TheDeadStayDead()
        {
            var health = new Health(HealthSettings.Player);
            Assert.That(health.Damage(500f), Is.EqualTo(100f), "Only the health there was is taken.");
            Assert.That(health.IsDead, Is.True);
            health.HealToFull();
            health.Tick(60f);
            Assert.That(health.Current, Is.EqualTo(0f));
        }

        // ---------------------------------------------------------------- Intimidation

        [Test]
        public void FearRisesWhileThreatenedAndFallsAfter()
        {
            var fear = new FearModel(FearSettings.Default);
            fear.Tick(1f, true, 1f);
            float raised = fear.Value;
            Assert.That(raised, Is.GreaterThan(0f));
            fear.Tick(1f, false, 1f);
            Assert.That(fear.Value, Is.LessThan(raised));
        }

        [Test]
        public void GrabbingAndPinningScareFaster()
        {
            var fear = new FearModel(FearSettings.Default);
            float far = fear.Multiplier(10f, false, false);
            float grabbed = fear.Multiplier(10f, true, false);
            float pinned = fear.Multiplier(10f, true, true);
            Assert.That(grabbed, Is.GreaterThan(far));
            Assert.That(pinned, Is.GreaterThan(grabbed));
        }

        [Test]
        public void ComplianceHappensOnceAndSticks()
        {
            var fear = new FearModel(FearSettings.Default);
            int gaveIn = 0;
            for (int i = 0; i < 200; i++)
                if (fear.Tick(0.05f, true, 1f))
                    gaveIn++;
            Assert.That(gaveIn, Is.EqualTo(1));
            Assert.That(fear.HasComplied, Is.True);
            fear.Tick(10f, false, 1f);
            Assert.That(fear.HasComplied, Is.True);
        }

        // ---------------------------------------------------------------- AI

        static CoverScoring.Inputs Inputs => new CoverScoring.Inputs
        {
            self = Vector3.zero, threat = new Vector3(0f, 0f, 10f), preferredRange = 8f, searchRadius = 16f,
        };

        [Test]
        public void UnprotectedCoverIsUnusable()
        {
            float score = CoverScoring.Score(Inputs, new Vector3(0f, 0f, 2f), Vector3.forward, protects: false, canShoot: true, 0f);
            Assert.That(float.IsPositiveInfinity(score), Is.True);
        }

        [Test]
        public void CoverFacingAwayIsUnusable()
        {
            float score = CoverScoring.Score(Inputs, new Vector3(0f, 0f, 2f), Vector3.back, true, true, 0f);
            Assert.That(float.IsPositiveInfinity(score), Is.True);
        }

        [Test]
        public void CoverRightNextToEnzoIsUnusable()
        {
            float score = CoverScoring.Score(Inputs, new Vector3(0f, 0f, 8f), Vector3.forward, true, true, 0f);
            Assert.That(float.IsPositiveInfinity(score), Is.True);
        }

        [Test]
        public void NearerCoverAtTheRightRangeWins()
        {
            float near = CoverScoring.Score(Inputs, new Vector3(0f, 0f, 2f), Vector3.forward, true, true, 0f);
            float far = CoverScoring.Score(Inputs, new Vector3(-10f, 0f, -2f), Vector3.forward, true, true, 0f);
            Assert.That(near, Is.LessThan(far));
        }

        [Test]
        public void CoverWithAShotBeatsCoverWithout()
        {
            float withShot = CoverScoring.Score(Inputs, new Vector3(0f, 0f, 2f), Vector3.forward, true, true, 0f);
            float without = CoverScoring.Score(Inputs, new Vector3(0f, 0f, 2f), Vector3.forward, true, false, 0f);
            Assert.That(withShot, Is.LessThan(without));
        }

        [Test]
        public void EnemiesSpreadOut()
        {
            Assert.That(CoverScoring.Crowding(Vector3.zero, new Vector3(0.5f, 0f, 0f)), Is.GreaterThan(0f));
            Assert.That(CoverScoring.Crowding(Vector3.zero, new Vector3(5f, 0f, 0f)), Is.EqualTo(0f));
        }

        [Test]
        public void OnlyTwoEnemiesShootAtOnce()
        {
            AttackTokens.Reset();
            object a = new object(), b = new object(), c = new object();
            Assert.That(AttackTokens.TryTake(a), Is.True);
            Assert.That(AttackTokens.TryTake(b), Is.True);
            Assert.That(AttackTokens.TryTake(c), Is.False);
            Assert.That(AttackTokens.TryTake(a), Is.True, "Holding a token already counts.");
            AttackTokens.Release(a);
            Assert.That(AttackTokens.TryTake(c), Is.True);
            AttackTokens.Reset();
        }

        // ---------------------------------------------------------------- Movement and cover

        [Test]
        public void CrouchingAndAimingAreSlow()
        {
            var s = LocomotionSettings.Default;
            Assert.That(Locomotion.TopSpeed(s, false, false, true), Is.EqualTo(s.crouchSpeed));
            Assert.That(Locomotion.TopSpeed(s, true, false, true), Is.EqualTo(s.crouchSpeed), "No sprinting while crouched.");
            Assert.That(Locomotion.TopSpeed(s, false, true, true), Is.LessThanOrEqualTo(s.aimSpeed));
        }

        [Test]
        public void InputAlongTheWallSlidesInCover()
        {
            Vector3 right = Vector3.right;
            Assert.That(CoverRules.Lateral(Vector3.right, right), Is.EqualTo(1f));
            Assert.That(CoverRules.Lateral(Vector3.left, right), Is.EqualTo(-1f));
            Assert.That(CoverRules.Lateral(new Vector3(0.1f, 0f, 1f), right), Is.EqualTo(0f), "Pushing into the wall doesn't slide.");
        }

        [Test]
        public void PullingAwayFromTheWall()
        {
            Vector3 wallNormal = Vector3.back; // the wall faces -Z: Enzo stands on that side
            Assert.That(CoverRules.PullingAway(Vector3.back, wallNormal), Is.True);
            Assert.That(CoverRules.PullingAway(Vector3.right, wallNormal), Is.False);
            Assert.That(CoverRules.PullingAway(Vector3.back * 0.1f, wallNormal), Is.False, "A light touch on the stick isn't enough.");
        }

        [Test]
        public void CoverSpotRightIsAlongTheWall()
        {
            var spot = new CoverSpot { normal = Vector3.back };
            Assert.That(Vector3.Dot(spot.Right, spot.normal), Is.EqualTo(0f).Within(1e-5f));
            Assert.That(spot.Right.y, Is.EqualTo(0f).Within(1e-5f));
        }

        [Test]
        public void OnFootConfigFillsNewSettings()
        {
            var config = ScriptableObject.CreateInstance<OnFootConfig>();
            config.cover = default;
            config.melee = default;
            config.crouchHeight = 0f;
            var l = config.locomotion;
            l.crouchSpeed = 0f;
            config.locomotion = l;
            Assert.That(config.FillMissingDefaults(), Is.True);
            Assert.That(config.cover.searchDistance, Is.GreaterThan(0f));
            Assert.That(config.melee.reach, Is.GreaterThan(0f));
            Assert.That(config.locomotion.crouchSpeed, Is.GreaterThan(0f));
            Assert.That(config.FillMissingDefaults(), Is.False, "Nothing left to fill.");
            Object.DestroyImmediate(config);
        }

        [Test]
        public void SceneArgumentIsRead()
        {
            Assert.That(SceneBoot.RequestedScene(new[] { "game.exe", "-ld-scene", "Foundation_Weather" }), Is.EqualTo("Foundation_Weather"));
            Assert.That(SceneBoot.RequestedScene(new[] { "game.exe", "-ld-perf" }), Is.Null);
        }
    }
}
