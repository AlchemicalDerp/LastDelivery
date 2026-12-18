using System.Collections;
using System.Linq;
using LastDelivery.AI;
using LastDelivery.Characters;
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
            foreach (var brain in Object.FindObjectsByType<EnemyBrain>(FindObjectsInactive.Include))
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
            Assert.That(Object.FindObjectsByType<WeaponPickup>().Length, Is.GreaterThanOrEqualTo(1),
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
            // Seated, the man in front of him is across the table; stand him in the aisle to punch him.
            StandInTheAisle(target);
            yield return null;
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

        // ---------------------------------------------------------------- Bodies

        [UnityTest]
        public IEnumerator EveryoneWearsTheRiggedModel()
        {
            yield return null;
            var people = new Component[] { enzo }.Concat(EnemyBrain.All).Concat(Object.FindObjectsByType<Civilian>()).ToArray();
            Assert.That(people.Length, Is.GreaterThanOrEqualTo(4));
            foreach (var person in people)
            {
                var body = person.GetComponentInChildren<HumanoidBody>(true);
                Assert.That(body, Is.Not.Null, person.name);
                Assert.That(body.Animator.isHuman, Is.True, person.name);
                Assert.That(body.Animator.runtimeAnimatorController, Is.Not.Null, person.name);
                Assert.That(body.Bodies.Count, Is.EqualTo(11), $"{person.name}: pelvis, chest, head and eight limb pieces.");
                Assert.That(person.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Body" && t.GetComponent<MeshFilter>() != null),
                    Is.False, $"{person.name} has no capsule body left.");
            }
            foreach (var enemy in EnemyBrain.All)
            {
                var head = enemy.GetComponentsInChildren<Hitbox>().Single(h => h.Zone == HitZone.Head);
                var animator = enemy.GetComponentInChildren<HumanoidBody>().Animator;
                Assert.That(head.transform.IsChildOf(animator.GetBoneTransform(HumanBodyBones.Head)), Is.True,
                    $"{enemy.name}'s head hit box rides on the head bone.");
                Assert.That(enemy.GetComponentsInChildren<Hitbox>().Count(h => h.Zone == HitZone.Limb), Is.EqualTo(8));
            }
        }

        [UnityTest]
        public IEnumerator WalkingDrivesTheLegs()
        {
            RemoveEnemies();
            var body = enzo.GetComponentInChildren<HumanoidBody>();
            var foot = body.Animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            enzo.Teleport(new Vector3(3.2f, 0.05f, -7.6f), 0f);
            enzo.Scripted = new EnzoController.ScriptedInput { move = Vector2.up };
            yield return new WaitForSeconds(0.6f);
            var hips = body.Animator.GetBoneTransform(HumanBodyBones.Hips);
            float lowest = float.MaxValue, highest = float.MinValue, drift = 0f;
            // A whole stride or more, whatever the frame rate.
            for (float end = Time.time + 1f; Time.time < end;)
            {
                float local = enzo.transform.InverseTransformPoint(foot.position).z;
                lowest = Mathf.Min(lowest, local);
                highest = Mathf.Max(highest, local);
                Vector3 h = enzo.transform.InverseTransformPoint(hips.position);
                drift = Mathf.Max(drift, new Vector2(h.x, h.z).magnitude);
                yield return null;
            }
            Report("Running: foot swing, hips off centre (m)", highest - lowest, drift);
            Assert.That(body.Speed, Is.GreaterThan(2.5f), "Enzo is running.");
            Assert.That(body.Animator.GetFloat(HumanoidBody.SpeedId), Is.EqualTo(body.Speed).Within(0.01f));
            Assert.That(highest - lowest, Is.GreaterThan(0.3f), "The left foot swings forward and back.");
            Assert.That(drift, Is.LessThan(0.35f), "The body stays over his feet: the clips' travel isn't in the pose.");
        }

        [UnityTest]
        public IEnumerator WalkingBackwardsUsesItsOwnClip()
        {
            RemoveEnemies();
            var body = enzo.GetComponentInChildren<HumanoidBody>();
            var foot = body.Animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var hips = body.Animator.GetBoneTransform(HumanBodyBones.Hips);
            enzo.Teleport(new Vector3(3.2f, 0.05f, -2.8f), 0f);
            // Free, he turns to face where he goes; aiming, he backs away facing the aim.
            enzo.Scripted = new EnzoController.ScriptedInput { move = Vector2.down, aim = true };
            yield return new WaitForSeconds(0.6f);
            float lowest = float.MaxValue, highest = float.MinValue, drift = 0f;
            for (float end = Time.time + 1.5f; Time.time < end;)
            {
                float local = enzo.transform.InverseTransformPoint(foot.position).z;
                lowest = Mathf.Min(lowest, local);
                highest = Mathf.Max(highest, local);
                Vector3 h = enzo.transform.InverseTransformPoint(hips.position);
                drift = Mathf.Max(drift, new Vector2(h.x, h.z).magnitude);
                yield return null;
            }
            float pace = body.Animator.GetFloat(HumanoidBody.PaceId);
            Report("Backwards: speed, back, pace, foot swing, hips off centre", body.Speed, body.BackAmount, pace, highest - lowest, drift);
            Assert.That(body.Speed, Is.GreaterThan(0.5f), "Enzo is moving.");
            Assert.That(body.BackAmount, Is.GreaterThan(0.9f), "He's going backwards.");
            bool clip = body.Gaits.back > 0f;
            Assert.That(pace > 0f, Is.EqualTo(clip), clip ? "The backwards clip plays forwards." : "The walk plays in reverse.");
            Assert.That(highest - lowest, Is.GreaterThan(0.2f), "The legs move.");
            Assert.That(drift, Is.LessThan(0.35f), "The body stays over his feet.");
        }

        [UnityTest]
        public IEnumerator TheGunmansHandIsOnHisGun()
        {
            director.enabled = false;
            var gunman = EnemyBrain.All.First(e => e.name.Contains("booth, 1"));
            var body = gunman.GetComponentInChildren<HumanoidBody>();
            var view = gunman.GetComponentInChildren<WeaponView>();
            yield return new WaitForSeconds(0.6f); // the hands blend onto the gun over a sixth of a second
            Assert.That(view.Grip, Is.Not.Null);
            Assert.That(body.RightHandWeight, Is.EqualTo(1f));
            float gap = Vector3.Distance(body.Animator.GetBoneTransform(HumanBodyBones.RightHand).position, view.Grip.position);
            Report("Right wrist to grip (m)", gap);
            Assert.That(gap, Is.LessThan(0.08f), "IK puts the wrist on the grip.");
        }

        [UnityTest]
        public IEnumerator HidingLowKeepsTheHeadBelowTheCounter()
        {
            director.enabled = false;
            var gunman = EnemyBrain.All.First(e => e.name.Contains("booth, 1"));
            var body = gunman.GetComponentInChildren<HumanoidBody>();
            var head = gunman.GetComponentsInChildren<Hitbox>().Single(h => h.Zone == HitZone.Head).GetComponent<Collider>();
            // Hold the man fully crouched, as cover does, and see where his head ends up.
            Unseat(gunman);
            body.Animator.SetFloat(HumanoidBody.CrouchId, 1f);
            for (int i = 0; i < 90; i++)
            {
                body.Animator.SetFloat(HumanoidBody.CrouchId, 1f);
                body.Animator.SetFloat(HumanoidBody.SpeedId, 0f);
                yield return null;
            }
            body.enabled = false;
            body.Animator.SetFloat(HumanoidBody.CrouchId, 1f);
            for (int i = 0; i < 10; i++)
                yield return null;
            float top = head.bounds.max.y - gunman.transform.position.y;
            Report("Head top hiding low (m)", top);
            Assert.That(top, Is.LessThan(1.05f), "The diner counter is 1.05 m.");
        }

        [UnityTest]
        public IEnumerator TheDeadGoLimpAndStopBlockingBullets()
        {
            director.enabled = false;
            var gunman = EnemyBrain.All.First(e => e.name.Contains("booth, 2"));
            var body = gunman.GetComponentInChildren<HumanoidBody>();
            var hips = body.Animator.GetBoneTransform(HumanBodyBones.Hips);
            var head = body.Animator.GetBoneTransform(HumanBodyBones.Head);
            // Standing: the seated man is checked in SeatedMenSlumpWhereTheySit.
            Unseat(gunman);
            yield return new WaitForSeconds(0.3f);
            float headBefore = head.position.y;
            Assert.That(body.GetComponentsInChildren<CharacterJoint>(), Is.Empty, "Joints wait for death, so they bend around the pose he dies in.");
            gunman.Damageable.ApplyDamage(new DamageInfo
            {
                amount = 1000f, point = head.position, direction = -gunman.transform.forward, force = 5f,
            });
            yield return null;
            yield return null;
            Assert.That(body.IsLimp, Is.True);
            Assert.That(body.GetComponentsInChildren<CharacterJoint>().Length, Is.EqualTo(body.Bodies.Count - 1), "Every body but the hips hangs from another.");
            Assert.That(body.Animator.enabled, Is.False);
            Assert.That(body.Bodies.All(b => !b.isKinematic), Is.True);
            Assert.That(body.Parts.All(c => c.enabled && c.gameObject.layer == HumanoidBody.RagdollLayer), Is.True);
            yield return new WaitForSeconds(2.5f);
            Report("Dead man's head (m) before, after", headBefore, head.position.y);
            Assert.That(head.position.y, Is.LessThan(headBefore - 0.3f), "He falls.");
            Assert.That(hips.position.y, Is.LessThan(0.8f));
            foreach (var part in body.Parts)
            {
                Vector3 from = part.bounds.center + Vector3.up * 2f;
                bool blocked = Gunfire.Raycast(from, Vector3.down, 2.2f, Gunfire.ShotMask, null, out RaycastHit hit) &&
                               hit.collider.transform.IsChildOf(gunman.transform);
                Assert.That(blocked, Is.False, $"{part.name} doesn't stop a bullet.");
            }
        }

        [UnityTest]
        public IEnumerator CrouchedMenDropWhereTheyDie()
        {
            director.enabled = false;
            foreach (string which in new[] { "booth, 1", "booth, 2" })
            {
                var gunman = EnemyBrain.All.First(e => e.name.Contains(which));
                var body = gunman.GetComponentInChildren<HumanoidBody>();
                Unseat(gunman);
                body.CrouchOverride = 1f;
                yield return new WaitForSeconds(0.8f);
                var hips = body.Animator.GetBoneTransform(HumanBodyBones.Hips);
                var head = body.Animator.GetBoneTransform(HumanBodyBones.Head);
                Vector3 start = hips.position;
                gunman.Damageable.ApplyDamage(new DamageInfo
                {
                    amount = 1000f, point = head.position, direction = -gunman.transform.forward, force = 5f,
                });
                float topSpeed = 0f, rise = 0f, travel = 0f;
                float until = Time.time + 2f;
                while (Time.time < until)
                {
                    yield return new WaitForFixedUpdate();
                    if (!body.IsLimp)
                        continue;
                    foreach (var b in body.Bodies)
                        topSpeed = Mathf.Max(topSpeed, b.linearVelocity.magnitude);
                    rise = Mathf.Max(rise, hips.position.y - start.y);
                    Vector3 moved = hips.position - start;
                    travel = Mathf.Max(travel, new Vector2(moved.x, moved.z).magnitude);
                }
                Report($"Crouched death {which}: top speed (m/s), hips rise, hips travel (m)", topSpeed, rise, travel);
                Assert.That(body.IsLimp, Is.True);
                Assert.That(topSpeed, Is.LessThan(6f), $"{which}: no body part is flung.");
                Assert.That(rise, Is.LessThan(0.3f), $"{which}: he doesn't jump up when he dies.");
                Assert.That(travel, Is.LessThan(1.5f), $"{which}: he drops where he was.");
            }
        }

        /// <summary>Stops a gunman's brain and, if he's sitting in the booth, stands him at its open end.</summary>
        static void Unseat(EnemyBrain gunman)
        {
            StandInTheAisle(gunman);
            gunman.enabled = false;
        }

        /// <summary>If a gunman is sitting in the booth, stands him at its open end; his brain carries on.</summary>
        static void StandInTheAisle(EnemyBrain gunman)
        {
            if (!gunman.IsSeated)
                return;
            gunman.GetComponentInChildren<HumanoidBody>().SeatedOverride = 0f;
            gunman.transform.position = gunman.StandPoint;
        }

        [UnityTest]
        public IEnumerator TheBoothMenSitUntilTheFightStarts()
        {
            var booth = EnemyBrain.All.Where(e => e.name.Contains("booth")).ToArray();
            if (!booth.Any(e => e.IsSeated))
                Assert.Ignore("No sitting clip (Assets/ThirdParty/Mixamo/Sitting_Idle.fbx), so the booth men stand.");
            yield return new WaitForSeconds(0.6f);
            foreach (var gunman in booth)
            {
                var body = gunman.GetComponentInChildren<HumanoidBody>();
                var hips = body.Animator.GetBoneTransform(HumanBodyBones.Hips);
                float feet = Mathf.Min(body.Animator.GetBoneTransform(HumanBodyBones.LeftFoot).position.y,
                    body.Animator.GetBoneTransform(HumanBodyBones.RightFoot).position.y);
                Vector3 local = gunman.transform.InverseTransformPoint(hips.position);
                bool onSeat = Physics.Raycast(hips.position, Vector3.down, out RaycastHit hit, 1.2f, 1 << Gunfire.EnvironmentLayer, QueryTriggerInteraction.Ignore);
                Report($"Seated {gunman.name}: hips height, hips above what's under them, hips forward of his root, lowest foot (m)",
                    hips.position.y, onSeat ? hips.position.y - hit.point.y : -1f, local.z, feet);
                Assert.That(gunman.IsSeated, Is.True, gunman.name);
                Assert.That(body.SeatedAmount, Is.EqualTo(1f), gunman.name);
                Assert.That(onSeat && hit.collider.name == "Seat", Is.True, $"{gunman.name}: hips over the bench (under them: {(onSeat ? hit.collider.name : "nothing")}).");
                Assert.That(hips.position.y - hit.point.y, Is.InRange(-0.02f, 0.3f), $"{gunman.name}: sitting on it, not floating or sunk in.");
                Assert.That(feet, Is.LessThan(0.2f), $"{gunman.name}: feet on the floor.");
            }

            director.StartFight();
            yield return new WaitForSeconds(EnemyBrain.RiseTime + 0.8f);
            foreach (var gunman in booth)
            {
                var body = gunman.GetComponentInChildren<HumanoidBody>();
                var agent = gunman.GetComponent<NavMeshAgent>();
                Report($"Standing {gunman.name}: seated blend, distance from stand point (m)", body.SeatedAmount,
                    Vector3.Distance(gunman.transform.position, gunman.StandPoint));
                Assert.That(gunman.IsSeated, Is.False, $"{gunman.name} got up.");
                Assert.That(body.SeatedAmount, Is.LessThan(0.05f), gunman.name);
                Assert.That(agent.enabled && agent.isOnNavMesh, Is.True, $"{gunman.name} is back on the nav mesh.");
                Assert.That(gunman.State, Is.Not.EqualTo(EnemyState.Idle), gunman.name);
            }
        }

        [UnityTest]
        public IEnumerator SeatedMenSlumpWhereTheySit()
        {
            director.enabled = false;
            var gunman = EnemyBrain.All.First(e => e.name.Contains("booth, 1"));
            if (!gunman.IsSeated)
                Assert.Ignore("No sitting clip, so the booth men stand.");
            var body = gunman.GetComponentInChildren<HumanoidBody>();
            yield return new WaitForSeconds(0.6f);
            var hips = body.Animator.GetBoneTransform(HumanBodyBones.Hips);
            var head = body.Animator.GetBoneTransform(HumanBodyBones.Head);
            Vector3 start = hips.position;
            gunman.Damageable.ApplyDamage(new DamageInfo
            {
                amount = 1000f, point = head.position, direction = gunman.transform.forward, force = 5f,
            });
            float topSpeed = 0f, rise = 0f, travel = 0f;
            for (float until = Time.time + 2f; Time.time < until;)
            {
                yield return new WaitForFixedUpdate();
                if (!body.IsLimp)
                    continue;
                foreach (var b in body.Bodies)
                    topSpeed = Mathf.Max(topSpeed, b.linearVelocity.magnitude);
                rise = Mathf.Max(rise, hips.position.y - start.y);
                Vector3 moved = hips.position - start;
                travel = Mathf.Max(travel, new Vector2(moved.x, moved.z).magnitude);
            }
            Report("Seated death: top speed (m/s), hips rise, hips travel (m)", topSpeed, rise, travel);
            Assert.That(body.IsLimp, Is.True);
            Assert.That(topSpeed, Is.LessThan(6f), "No body part is flung.");
            Assert.That(rise, Is.LessThan(0.3f), "He doesn't jump up out of the seat.");
            Assert.That(travel, Is.LessThan(1f), "He slumps where he sat.");
        }

        [UnityTest]
        public IEnumerator EnzosRagdollWaitsForHisDeath()
        {
            var body = enzo.GetComponentInChildren<HumanoidBody>();
            yield return null;
            Assert.That(body.Parts.All(c => !c.enabled), Is.True, "His capsule takes the hits while he lives.");
            Assert.That(body.Bodies.All(b => b.isKinematic), Is.True);
            director.StartFight();
            enzo.Damageable.ApplyDamage(new DamageInfo { amount = 1000f, point = enzo.transform.position + Vector3.up * 1.4f, direction = Vector3.forward, force = 5f });
            yield return null;
            yield return null;
            Assert.That(body.IsLimp, Is.True);
            Assert.That(body.Parts.All(c => c.enabled), Is.True);
        }

        static void Report(string what, params float[] values) =>
            Debug.Log($"[Measure] {what}: {string.Join(", ", values.Select(v => v.ToString("0.000")))}");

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
