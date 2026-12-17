using System.Collections;
using System.Linq;
using LastDelivery.AI;
using LastDelivery.Combat;
using LastDelivery.Game;
using LastDelivery.NPC;
using LastDelivery.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LastDelivery.Tests
{
    /// <summary>Plays the diner test room in short scripted scenes: cover, shooting, the AI, first aid, intimidation.</summary>
    public class CombatDinerTests
    {
        const string SceneName = "Combat_Diner";

        EnzoController enzo;
        PlayerCombat combat;
        CombatRoomDirector director;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            yield return null;
            enzo = Object.FindAnyObjectByType<EnzoController>();
            combat = enzo.GetComponent<PlayerCombat>();
            director = Object.FindAnyObjectByType<CombatRoomDirector>();
        }

        [UnityTearDown]
        public IEnumerator ClearInput()
        {
            if (enzo != null)
                enzo.Scripted = null;
            yield return null;
        }

        /// <summary>Takes the enemies out so a test can look at one thing alone.</summary>
        static void RemoveEnemies()
        {
            foreach (var brain in Object.FindObjectsByType<EnemyBrain>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                brain.gameObject.SetActive(false);
        }

        /// <summary>Turns the view until the camera's centre ray passes through <paramref name="point"/>.</summary>
        IEnumerator AimCameraAt(Vector3 point)
        {
            for (int i = 0; i < 5; i++)
            {
                var cam = Camera.main.transform;
                Vector3 d = point - cam.position;
                float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                float pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
                enzo.SetLook(yaw, pitch);
                yield return null;
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator SceneRunsWithoutErrors()
        {
            for (int i = 0; i < 60; i++)
                yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TheNavMeshCoversTheFloorButNotTheCounter()
        {
            yield return null;
            Assert.That(NavMesh.SamplePosition(new Vector3(0f, 0f, -1.5f), out _, 0.3f, NavMesh.AllAreas), Is.True, "Dining room floor.");
            Assert.That(NavMesh.SamplePosition(new Vector3(-3f, 0f, 7f), out _, 0.4f, NavMesh.AllAreas), Is.True, "Kitchen.");
            Assert.That(NavMesh.SamplePosition(new Vector3(3.2f, 0f, -7f), out _, 0.4f, NavMesh.AllAreas), Is.True, "Sidewalk.");
            Assert.That(NavMesh.SamplePosition(new Vector3(-2.75f, 0f, 1.35f), out var hit, 0.2f, NavMesh.AllAreas) && hit.position.y < 0.5f,
                Is.False, "Inside the counter.");
        }

        [UnityTest]
        public IEnumerator WalkingInStartsTheFightAndTheyTakeCover()
        {
            enzo.Damageable.Invulnerable = true;
            Assert.That(director.Phase, Is.EqualTo(RoomPhase.Waiting));
            enzo.Teleport(new Vector3(3.2f, 0.05f, -3.5f), 0f);
            yield return null;
            yield return null;
            Assert.That(director.Phase, Is.EqualTo(RoomPhase.Fighting));

            yield return new WaitForSeconds(4f);
            var booth = EnemyBrain.All.Where(e => e.name.Contains("booth")).ToArray();
            Assert.That(booth.Length, Is.EqualTo(2));
            foreach (var e in booth)
                Assert.That(new[] { EnemyState.MovingToCover, EnemyState.InCover, EnemyState.Advancing }, Does.Contain(e.State), e.name);
            Assert.That(booth.Count(e => e.CurrentCover != null), Is.GreaterThanOrEqualTo(1), "At least one of them found cover.");
            var covers = booth.Where(e => e.CurrentCover != null).Select(e => e.CurrentCover).ToArray();
            Assert.That(covers.Distinct().Count(), Is.EqualTo(covers.Length), "They don't share a spot.");
        }

        [UnityTest]
        public IEnumerator EnemiesShootEnzoInTheOpen()
        {
            enzo.Teleport(new Vector3(1.5f, 0.05f, -1.2f), 45f);
            float start = Time.time;
            while (Time.time - start < 15f && director.DamageTaken <= 0f)
                yield return null;
            Assert.That(director.DamageTaken, Is.GreaterThan(0f), "Standing in the open, Enzo should be hit within 15 s.");
            Assert.That(enzo.Damageable.Health.Current, Is.LessThan(enzo.Damageable.Health.Max));
        }

        [UnityTest]
        public IEnumerator TheRevolverKillsAnEnemy()
        {
            enzo.Damageable.Invulnerable = true;
            director.enabled = false; // no recognition: the man stays put until shot at
            var target = EnemyBrain.All.First(e => e.name.Contains("booth, 1"));
            var head = target.GetComponentsInChildren<Hitbox>().First(h => h.Zone == HitZone.Head).GetComponent<Collider>();
            // Seven metres away, out of the idle men's notice range, with a clear line past the pillar.
            enzo.Teleport(new Vector3(-1.0f, 0.05f, -1.5f), 45f);
            var input = new EnzoController.ScriptedInput { aim = true };
            enzo.Scripted = input;
            yield return new WaitForSeconds(0.6f); // draw and settle into the aim view
            Assert.That(combat.IsDrawn, Is.True);

            for (int shot = 0; shot < 6 && !target.IsDead; shot++)
            {
                yield return AimCameraAt(head.bounds.center);
                input.firePressed = true;
                enzo.Scripted = input;
                input.firePressed = false;
                yield return new WaitForSeconds(0.45f);
            }
            Assert.That(target.IsDead, Is.True, $"Shots {combat.ShotsFired}, hits {combat.ShotsHit}.");
            Assert.That(combat.Kills, Is.GreaterThanOrEqualTo(1));
            Assert.That(Object.FindObjectsByType<WeaponPickup>(FindObjectsSortMode.None).Length, Is.GreaterThanOrEqualTo(1),
                "The dead man drops his gun.");
        }

        [UnityTest]
        public IEnumerator CoverSnapsToTheCounterAndCrouches()
        {
            RemoveEnemies();
            enzo.Teleport(new Vector3(-3f, 0.05f, 2.9f), 180f);
            yield return null;
            enzo.Scripted = new EnzoController.ScriptedInput { coverPressed = true };
            yield return new WaitForSeconds(1f);
            Assert.That(enzo.InCover, Is.True);
            Assert.That(enzo.CoverIsLow, Is.True, "The counter is low cover.");
            Assert.That(enzo.IsCrouched, Is.True);
            Assert.That(enzo.transform.position.z, Is.EqualTo(1.7f + 0.3f + 0.08f).Within(0.12f), "Snapped against the counter.");

            // Slide along it.
            float x = enzo.transform.position.x;
            enzo.Scripted = new EnzoController.ScriptedInput { move = new Vector2(1f, 0f), moveYaw = 180f };
            yield return new WaitForSeconds(0.5f);
            Assert.That(enzo.InCover, Is.True);
            Assert.That(Mathf.Abs(enzo.transform.position.x - x), Is.GreaterThan(0.4f));
            Assert.That(enzo.transform.position.z, Is.EqualTo(1.7f + 0.3f + 0.08f).Within(0.12f), "Still against it.");

            // Aiming stands up to shoot over it.
            enzo.Scripted = new EnzoController.ScriptedInput { aim = true };
            yield return new WaitForSeconds(0.8f);
            Assert.That(enzo.IsCrouched, Is.False);
            Assert.That(enzo.CanShootAimed, Is.True);

            // Pressing cover again leaves.
            enzo.Scripted = new EnzoController.ScriptedInput { coverPressed = true };
            yield return null;
            yield return null;
            Assert.That(enzo.InCover, Is.False);
        }

        [UnityTest]
        public IEnumerator HighCoverPeeksOutAtTheEdge()
        {
            RemoveEnemies();
            // Behind the right-hand pillar, facing it.
            enzo.Teleport(new Vector3(3.0f, 0.05f, 1.35f), 180f);
            yield return null;
            enzo.Scripted = new EnzoController.ScriptedInput { coverPressed = true };
            yield return new WaitForSeconds(0.8f);
            Assert.That(enzo.InCover, Is.True);
            Assert.That(enzo.CoverIsLow, Is.False, "The pillar is high cover.");
            Assert.That(enzo.CoverEdge, Is.Not.EqualTo(0), "A pillar is all edge.");
            Assert.That(enzo.CanBlindFire, Is.True);

            enzo.Scripted = new EnzoController.ScriptedInput { aim = true };
            yield return new WaitForSeconds(0.8f);
            Assert.That(enzo.IsPeeking, Is.True);
            Assert.That(enzo.CanShootAimed, Is.True);
        }

        [UnityTest]
        public IEnumerator FirstAidRestoresHealth()
        {
            RemoveEnemies();
            enzo.Damageable.ApplyDamage(new DamageInfo { amount = 70f });
            Assert.That(enzo.Damageable.Health.Current, Is.EqualTo(30f).Within(0.01f));
            enzo.Teleport(new Vector3(-7.2f, 0.05f, -1.2f), 270f);
            yield return null;
            Assert.That(combat.InteractPrompt, Is.EqualTo("Use first aid kit"));
            enzo.Scripted = new EnzoController.ScriptedInput { interactPressed = true };
            yield return null;
            yield return null;
            Assert.That(enzo.Damageable.Health.Current, Is.EqualTo(enzo.Damageable.Health.Max));
        }

        [UnityTest]
        public IEnumerator PointingAGunAtTheOwnerMakesHimPay()
        {
            RemoveEnemies();
            var owner = Object.FindAnyObjectByType<Intimidatable>();
            enzo.Teleport(new Vector3(-1.8f, 0.05f, -0.4f), 0f);
            var input = new EnzoController.ScriptedInput { aim = true };
            enzo.Scripted = input;
            yield return new WaitForSeconds(0.5f);
            float start = Time.time;
            while (Time.time - start < 8f && !owner.Fear.HasComplied)
            {
                yield return AimCameraAt(owner.transform.position + Vector3.up * 1.4f);
            }
            Assert.That(owner.Fear.HasComplied, Is.True, $"Fear only reached {owner.Fear.Value:F2}.");
            Assert.That(director.OwnerPaid, Is.True);
            Assert.That(combat.ShotsFired, Is.EqualTo(0), "Intimidation is without firing.");
        }

        [UnityTest]
        public IEnumerator GrabbingTheOwnerAndPinningHimToTheShelves()
        {
            RemoveEnemies();
            var owner = Object.FindAnyObjectByType<Civilian>();
            enzo.Teleport(new Vector3(-1.6f, 0.05f, 2.3f), 0f);
            yield return null;
            Assert.That(combat.InteractPrompt, Is.EqualTo("Grab"));
            enzo.Scripted = new EnzoController.ScriptedInput { interactPressed = true };
            yield return null;
            yield return null;
            Assert.That(enzo.State, Is.EqualTo(EnzoState.Grabbing));
            Assert.That(enzo.Held, Is.SameAs(owner));

            // Walk him back into the shelves.
            enzo.Scripted = new EnzoController.ScriptedInput { move = Vector2.up, moveYaw = 0f };
            yield return new WaitForSeconds(2f);
            Assert.That(enzo.HeldIsPinned, Is.True);

            enzo.Scripted = new EnzoController.ScriptedInput { interactPressed = true };
            yield return null;
            yield return null;
            Assert.That(enzo.State, Is.EqualTo(EnzoState.Free));
        }

        [UnityTest]
        public IEnumerator PunchingStaggersAnEnemySoHeCanBeGrabbed()
        {
            enzo.Damageable.Invulnerable = true;
            var target = EnemyBrain.All.First(e => e.name.Contains("booth, 1"));
            Vector3 front = target.transform.position + target.transform.forward * 0.9f;
            front.y = 0.05f;
            Vector3 to = target.transform.position - front;
            enzo.Teleport(front, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            yield return null;
            enzo.Scripted = new EnzoController.ScriptedInput { meleePressed = true };
            yield return null;
            yield return null;
            Assert.That(target.State, Is.EqualTo(EnemyState.Staggered));
            Assert.That(target.Damageable.Health.Current, Is.LessThan(target.Damageable.Health.Max));
            Assert.That(target.CanBeGrabbed, Is.True);
        }

        [UnityTest]
        public IEnumerator TheCarBringsTwoMore()
        {
            enzo.Damageable.Invulnerable = true;
            director.StartFight();
            director.SendReinforcements();
            yield return new WaitForSeconds(3.5f);
            Assert.That(director.ReinforcementsArrived, Is.True);
            var fromCar = EnemyBrain.All.Where(e => e.name.Contains("car")).ToArray();
            Assert.That(fromCar.Length, Is.EqualTo(2));
            foreach (var e in fromCar)
            {
                Assert.That(e.isActiveAndEnabled, Is.True);
                Assert.That(e.IsAware, Is.True, $"{e.name} arrives ready to fight.");
                Assert.That(e.GetComponent<NavMeshAgent>().isOnNavMesh, Is.True, $"{e.name} is on the nav mesh.");
            }
            Assert.That(fromCar.Any(e => e.Weapon.Definition.fireMode == FireMode.FullAuto), Is.True, "One of them has the Tommy gun.");
        }

        [UnityTest]
        public IEnumerator KillingEveryoneWinsTheRoom()
        {
            enzo.Damageable.Invulnerable = true;
            director.StartFight();
            director.SendReinforcements();
            yield return new WaitForSeconds(3.5f);
            foreach (var e in EnemyBrain.All.ToArray())
                e.Damageable.ApplyDamage(new DamageInfo { amount = 1000f, direction = Vector3.forward });
            yield return null;
            yield return null;
            Assert.That(director.Phase, Is.EqualTo(RoomPhase.Won));
        }

        [UnityTest]
        public IEnumerator EnzoDyingLosesTheRoom()
        {
            director.StartFight();
            enzo.Damageable.ApplyDamage(new DamageInfo { amount = 1000f });
            yield return null;
            yield return null;
            Assert.That(enzo.State, Is.EqualTo(EnzoState.Dead));
            Assert.That(director.Phase, Is.EqualTo(RoomPhase.Lost));
        }
    }
}
