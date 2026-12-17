using System;
using System.Collections.Generic;
using LastDelivery.Combat;
using LastDelivery.NPC;
using UnityEngine;

namespace LastDelivery.Player
{
    /// <summary>
    /// Enzo's guns and fists: drawing and switching, aimed, hip and blind fire, reloads, punches,
    /// shoves, grabs, first aid and intimidation. Runs after <see cref="EnzoController"/> each frame
    /// and acts on the input it read.
    /// </summary>
    [DefaultExecutionOrder(10)]
    [RequireComponent(typeof(EnzoController))]
    public sealed class PlayerCombat : MonoBehaviour
    {
        [Tooltip("The guns Enzo carries, in switching order.")]
        [SerializeField] WeaponDefinition[] loadout = new WeaponDefinition[0];
        [Tooltip("Index into the loadout drawn at the start, or -1 to start holstered.")]
        [SerializeField] int startDrawn = -1;
        [SerializeField] WeaponView weaponView;
        [Tooltip("Where the gun rests when not aimed (a hand placeholder).")]
        [SerializeField] Transform hand;
        [Tooltip("Camera used for aiming; defaults to the main camera.")]
        [SerializeField] Camera aimCamera;
        [SerializeField] int randomSeed = 1948;

        EnzoController enzo;
        readonly List<WeaponState> carried = new();
        int current = -1;
        int lastDrawn;
        float equipTimer;
        float meleeCooldown;
        float aimedRecently;
        System.Random random;
        FirstAidKit[] kits = Array.Empty<FirstAidKit>();
        static readonly Collider[] Nearby = new Collider[16];

        public IReadOnlyList<WeaponState> Carried => carried;
        public WeaponState Current => current >= 0 && current < carried.Count ? carried[current] : null;
        public bool IsDrawn => Current != null;
        public bool IsEquipping => equipTimer > 0f;
        public Intimidatable IntimidationTarget { get; private set; }
        /// <summary>What Interact would do now, for the HUD prompt (null for nothing).</summary>
        public string InteractPrompt { get; private set; }
        public Vector3 AimPoint { get; private set; }
        public ShotStance LastStance { get; private set; }
        /// <summary>Last pickup message for the HUD ("+6 .38 rounds") and when it happened.</summary>
        public string PickupMessage { get; private set; }
        public float PickupTime { get; private set; } = -10f;

        public int ShotsFired { get; private set; }
        public int ShotsHit { get; private set; }
        public int Kills { get; private set; }

        /// <summary>Raised for every round Enzo fires (hit or miss).</summary>
        public event Action<ShotResult> ShotLanded;
        /// <summary>Raised when a punch or shove connects.</summary>
        public event Action<IMeleeTarget> MeleeLanded;

        public EnzoController Controller => enzo;

        void Awake()
        {
            enzo = GetComponent<EnzoController>();
            random = new System.Random(randomSeed);
            foreach (var weapon in loadout)
                if (weapon != null)
                    carried.Add(WeaponState.Full(weapon));
            if (startDrawn >= 0 && startDrawn < carried.Count)
                Draw(startDrawn, instant: true);
            else
                Holster();
        }

        void Start()
        {
            if (aimCamera == null)
                aimCamera = Camera.main;
            kits = FindObjectsByType<FirstAidKit>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        }

        /// <summary>Replaces the loadout (tests and scene setup). Starts holstered.</summary>
        public void SetLoadout(params WeaponDefinition[] weapons)
        {
            loadout = weapons;
            carried.Clear();
            foreach (var weapon in weapons)
                if (weapon != null)
                    carried.Add(WeaponState.Full(weapon));
            Holster();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            meleeCooldown = Mathf.Max(0f, meleeCooldown - dt);
            equipTimer = Mathf.Max(0f, equipTimer - dt);
            foreach (var weapon in carried)
                if (weapon != Current)
                    weapon.CancelReload();
            Current?.Tick(dt);

            IntimidationTarget = null;
            InteractPrompt = null;
            if (enzo.State == EnzoState.Dead)
                return;

            var input = enzo.CurrentInput;
            UpdateAimPoint();
            HandleWeaponSwitching(input);

            if (input.reloadPressed && Current != null)
                Current.StartReload();

            if (input.meleePressed)
                Melee(input.sprint);
            CollectAmmo();
            UpdateInteract(input);

            if (Current != null && !IsEquipping)
            {
                bool trigger = Current.Definition.fireMode == FireMode.FullAuto ? input.fire : input.firePressed;
                if (trigger)
                    TryShoot(input);
                // An empty gun reloads itself when the trigger is pulled.
                if (input.firePressed && Current.IsEmpty)
                    Current.StartReload();
            }

            UpdateIntimidation(input);
            PoseWeapon(input);
        }

        // ---------------------------------------------------------------- Weapons

        void HandleWeaponSwitching(in OnFootInput input)
        {
            if (carried.Count == 0)
                return;
            if (input.holsterPressed)
            {
                if (IsDrawn)
                    Holster();
                else
                    Draw(lastDrawn);
            }
            else if (input.nextWeaponPressed)
            {
                Draw(IsDrawn ? (current + 1) % carried.Count : lastDrawn);
            }
            else if (input.previousWeaponPressed)
            {
                Draw(IsDrawn ? (current - 1 + carried.Count) % carried.Count : lastDrawn);
            }
            // Aiming with the gun away draws it.
            else if (!IsDrawn && input.aim)
            {
                Draw(lastDrawn);
            }
        }

        public void Draw(int index, bool instant = false)
        {
            if (index < 0 || index >= carried.Count)
                return;
            if (index == current)
                return;
            Current?.CancelReload();
            current = index;
            lastDrawn = index;
            equipTimer = instant ? 0f : Current.Definition.equipTime;
            enzo ??= GetComponent<EnzoController>();
            enzo.WeaponDrawn = true;
            if (weaponView != null)
                weaponView.Show(Current.Definition);
        }

        public void Holster()
        {
            Current?.CancelReload();
            current = -1;
            enzo ??= GetComponent<EnzoController>();
            enzo.WeaponDrawn = false;
            if (weaponView != null)
                weaponView.Show(null);
        }

        void UpdateAimPoint()
        {
            Vector3 chest = transform.position + Vector3.up * 1.4f;
            Vector3 origin, forward;
            if (aimCamera != null)
            {
                origin = aimCamera.transform.position;
                forward = aimCamera.transform.forward;
                // Start the ray level with Enzo so nothing between the camera and him is picked.
                float depth = Vector3.Dot(chest - origin, forward);
                origin += forward * Mathf.Max(0f, depth);
            }
            else
            {
                origin = chest;
                forward = enzo.Look.Rotation * Vector3.forward;
            }
            float range = Current != null ? Current.Definition.range : 100f;
            AimPoint = Gunfire.Raycast(origin, forward, range, Gunfire.ShotMask, transform, out RaycastHit hit)
                ? hit.point
                : origin + forward * range;
        }

        /// <summary>Gun height in front of Enzo's chest, on the side he holds the gun.</summary>
        Vector3 ShotOrigin()
        {
            if (weaponView != null && weaponView.isActiveAndEnabled)
                return weaponView.Muzzle.position;
            float height = enzo.IsCrouched ? 1.0f : 1.4f;
            return transform.position + Vector3.up * height + transform.right * 0.25f + transform.forward * 0.3f;
        }

        void TryShoot(in OnFootInput input)
        {
            var weapon = Current;
            ShotStance stance;
            Vector3 origin;
            if (enzo.IsAiming)
            {
                if (!enzo.CanShootAimed)
                    return; // in the middle of high cover: nothing to shoot over
                stance = ShotStance.Aimed;
                origin = ShotOrigin();
            }
            else if (enzo.InCover)
            {
                if (!enzo.CanBlindFire)
                    return;
                stance = ShotStance.BlindFire;
                origin = enzo.BlindFireOrigin();
            }
            else
            {
                stance = ShotStance.Hip;
                origin = ShotOrigin();
            }

            // Make sure the muzzle isn't already inside a wall (gun pushed into cover).
            Vector3 chest = transform.position + Vector3.up * (enzo.IsCrouched ? 1.0f : 1.4f);
            if (stance != ShotStance.BlindFire &&
                Gunfire.Raycast(chest, origin - chest, Vector3.Distance(chest, origin), Gunfire.SightMask, transform, out _))
                origin = chest;

            float spread = weapon.SpreadDeg(stance, enzo.IsMoving);
            if (!weapon.TryFire())
                return;
            Vector3 direction = Ballistics.Spread(AimPoint - origin, spread, random);
            var result = Gunfire.Fire(weapon.Definition, origin, direction, transform);
            LastStance = stance;
            aimedRecently = 0.6f;

            if (weaponView != null)
                weaponView.PlayShot(weapon.Definition, result.end, result.hit);
            if (result.hit && CombatEffects.Instance != null)
                CombatEffects.Instance.Impact(result.end, result.normal, result.target != null);
            float kick = stance == ShotStance.Aimed ? 1f : 0.6f;
            enzo.AddRecoil(weapon.Definition.recoilPitchDeg * kick,
                weapon.Definition.recoilYawDeg * kick * ((float)random.NextDouble() * 2f - 1f));

            ShotsFired++;
            if (result.target != null)
            {
                ShotsHit++;
                if (result.killed)
                    Kills++;
            }
            ShotLanded?.Invoke(result);
        }

        void PoseWeapon(in OnFootInput input)
        {
            if (weaponView == null || !IsDrawn)
                return;
            aimedRecently = Mathf.Max(0f, aimedRecently - Time.deltaTime);
            bool pointing = enzo.IsAiming || aimedRecently > 0f;
            weaponView.PointAt(pointing ? AimPoint : null, hand != null ? hand : transform);
        }

        // ---------------------------------------------------------------- Melee

        void Melee(bool shove)
        {
            if (meleeCooldown > 0f)
                return;
            var m = GetMeleeSettings();
            meleeCooldown = m.cooldown;

            if (enzo.Held != null)
            {
                // A punch to the person Enzo is holding: they can't dodge it.
                Hurt(enzo.Held, m.heldPunchDamage, Vector3.zero, 0f);
                return;
            }

            var target = FindMeleeTarget(m.reach);
            if (target == null)
                return;
            Vector3 push = FlatDirectionTo(target.Root.position);
            if (shove)
                Hurt(target, m.shoveDamage, push * m.shoveDistance, m.shoveStagger);
            else
                Hurt(target, m.punchDamage, push * 0.4f, m.punchStagger);
        }

        void Hurt(IMeleeTarget target, float damage, Vector3 push, float stagger)
        {
            if (target.Root.TryGetComponent(out Damageable d))
                d.ApplyDamage(new DamageInfo
                {
                    amount = damage, point = target.Root.position + Vector3.up * 1.4f, direction = transform.forward,
                    source = gameObject, zone = HitZone.Body, kind = DamageKind.Melee, force = 2f,
                });
            if (stagger > 0f)
                target.Stagger(push, stagger);
            if (weaponView != null)
                weaponView.PlayPunch();
            CombatEvents.RaiseNoise(new NoiseEvent
            {
                position = transform.position, radius = 10f, kind = NoiseKind.Fight, source = gameObject,
            });
            MeleeLanded?.Invoke(target);
        }

        /// <summary>The nearest person within reach in front of Enzo.</summary>
        IMeleeTarget FindMeleeTarget(float reach, bool grabbableOnly = false)
        {
            Vector3 center = transform.position + Vector3.up * 1f;
            int count = Physics.OverlapSphereNonAlloc(center, reach + 0.3f, Nearby, 1 << Gunfire.CharactersLayer,
                QueryTriggerInteraction.Ignore);
            IMeleeTarget best = null;
            float bestScore = float.PositiveInfinity;
            Vector3 facing = enzo.IsAiming ? Quaternion.Euler(0f, enzo.Look.Yaw, 0f) * Vector3.forward : transform.forward;
            for (int i = 0; i < count; i++)
            {
                var target = Nearby[i].GetComponentInParent<IMeleeTarget>();
                if (target == null || target.Root == transform)
                    continue;
                if (target.Root.TryGetComponent(out Damageable d) && d.IsDead)
                    continue;
                if (grabbableOnly && !target.CanBeGrabbed)
                    continue;
                Vector3 to = target.Root.position - transform.position;
                to.y = 0f;
                float distance = to.magnitude;
                if (distance > reach + 0.3f)
                    continue;
                // In front: within about 70 degrees of where Enzo faces, or touching.
                float angle = distance > 0.01f ? Vector3.Angle(facing, to) : 0f;
                if (angle > 70f && distance > 0.7f)
                    continue;
                float score = distance + angle * 0.01f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = target;
                }
            }
            return best;
        }

        Vector3 FlatDirectionTo(Vector3 point)
        {
            Vector3 to = point - transform.position;
            to.y = 0f;
            return to.sqrMagnitude > 1e-4f ? to.normalized : transform.forward;
        }

        // ---------------------------------------------------------------- Interact

        void UpdateInteract(in OnFootInput input)
        {
            var m = GetMeleeSettings();
            if (enzo.Held != null)
            {
                InteractPrompt = "Let go";
                if (input.interactPressed)
                    enzo.EndGrab(m.shoveDistance * 0.6f);
                return;
            }

            var pickup = NearestNewWeapon();
            if (pickup != null)
            {
                InteractPrompt = $"Pick up {pickup.Weapon.displayName}";
                if (input.interactPressed)
                {
                    int loaded = Mathf.Min(pickup.Rounds, pickup.Weapon.magazineSize);
                    carried.Add(new WeaponState(pickup.Weapon, loaded, pickup.Rounds - loaded));
                    pickup.MarkTaken();
                    Say($"Picked up the {pickup.Weapon.displayName}");
                    Draw(carried.Count - 1);
                }
                return;
            }

            FirstAidKit kit = null;
            foreach (var k in kits)
                if (k != null && k.InReach(transform.position))
                {
                    kit = k;
                    break;
                }
            var damageable = enzo.Damageable;
            bool hurt = damageable != null && damageable.Health.Current < damageable.Health.Max;
            if (kit != null && hurt)
            {
                InteractPrompt = "Use first aid kit";
                if (input.interactPressed)
                    kit.TryUse(damageable);
                return;
            }

            if (enzo.State == EnzoState.Dead)
                return;
            var grabbable = FindMeleeTarget(m.grabReach, grabbableOnly: true);
            if (grabbable != null)
            {
                InteractPrompt = "Grab";
                if (input.interactPressed)
                    enzo.BeginGrab(grabbable);
            }
        }

        // ---------------------------------------------------------------- Pickups

        WeaponState Carrying(WeaponDefinition weapon)
        {
            foreach (var w in carried)
                if (w.Definition == weapon)
                    return w;
            return null;
        }

        /// <summary>Walking over a gun Enzo already carries takes its rounds.</summary>
        void CollectAmmo()
        {
            var pickups = WeaponPickup.Active;
            for (int i = pickups.Count - 1; i >= 0; i--)
            {
                var pickup = pickups[i];
                if (pickup == null || pickup.Weapon == null || !pickup.InReach(transform.position))
                    continue;
                var mine = Carrying(pickup.Weapon);
                if (mine == null || mine.Reserve >= pickup.Weapon.maxReserve)
                    continue;
                int before = mine.Reserve;
                mine.AddReserve(pickup.Rounds);
                pickup.MarkTaken();
                Say($"+{mine.Reserve - before} rounds ({pickup.Weapon.displayName})");
            }
        }

        WeaponPickup NearestNewWeapon()
        {
            foreach (var pickup in WeaponPickup.Active)
                if (pickup != null && pickup.Weapon != null && pickup.InReach(transform.position) && Carrying(pickup.Weapon) == null)
                    return pickup;
            return null;
        }

        void Say(string message)
        {
            PickupMessage = message;
            PickupTime = Time.time;
        }

        // ---------------------------------------------------------------- Intimidate

        void UpdateIntimidation(in OnFootInput input)
        {
            if (!IsDrawn || !enzo.IsAiming)
                return;
            float range = enzo.Config != null ? enzo.Config.intimidateRange : 12f;
            Intimidatable target = null;
            float distance = 0f;
            if (enzo.Held != null && enzo.Held.Root.TryGetComponent(out Intimidatable held))
            {
                target = held;
                distance = 0.75f;
            }
            else if (aimCamera != null)
            {
                Vector3 origin = aimCamera.transform.position;
                Vector3 forward = aimCamera.transform.forward;
                float depth = Mathf.Max(0f, Vector3.Dot(transform.position + Vector3.up * 1.4f - origin, forward));
                origin += forward * depth;
                if (Physics.SphereCast(origin, 0.35f, forward, out RaycastHit hit, range,
                        (1 << Gunfire.CharactersLayer) | Gunfire.SightMask, QueryTriggerInteraction.Ignore))
                {
                    target = hit.collider.GetComponentInParent<Intimidatable>();
                    distance = Vector3.Distance(transform.position, hit.point);
                }
            }
            if (target == null)
                return;
            if (target.TryGetComponent(out Damageable d) && d.IsDead)
                return;
            IntimidationTarget = target;
            target.Threaten(distance, enzo.Held != null, enzo.HeldIsPinned);
        }

        MeleeSettings GetMeleeSettings() => enzo.Config != null ? enzo.Config.melee : MeleeSettings.Default;
    }
}
