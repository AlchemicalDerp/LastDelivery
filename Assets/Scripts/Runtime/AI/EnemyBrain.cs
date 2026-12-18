using System.Collections.Generic;
using LastDelivery.Characters;
using LastDelivery.Combat;
using LastDelivery.NPC;
using LastDelivery.Player;
using LastDelivery.UI;
using UnityEngine;
using UnityEngine.AI;

namespace LastDelivery.AI
{
    public enum EnemyState
    {
        /// <summary>Not yet aware of Enzo (eating in a booth, waiting in a car).</summary>
        Idle,
        /// <summary>Has noticed Enzo; reacting.</summary>
        Alerted,
        MovingToCover,
        InCover,
        /// <summary>No usable cover: pushing toward Enzo and shooting from the open.</summary>
        Advancing,
        Staggered,
        Grabbed,
        Dead,
    }

    /// <summary>The shoot-and-hide cycle, run from cover or from the open.</summary>
    public enum FirePhase
    {
        Hidden,
        Exposing,
        Aiming,
        Firing,
        Returning,
    }

    /// <summary>
    /// A gang gunman: notices Enzo, runs to cover that faces him, pops up to fire short bursts when
    /// it holds an attack token, ducks when shots come close, moves when flanked, and can be
    /// punched, shoved, grabbed and pinned like anyone else.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(Damageable))]
    public sealed class EnemyBrain : MonoBehaviour, IMeleeTarget, IBodyPose
    {
        [SerializeField] EnemyArchetype archetype;
        [Tooltip("Pivot at the feet holding the whole body; tipped over on death.")]
        [SerializeField] Transform torso;
        [Tooltip("The body capsule, squashed to crouch.")]
        [SerializeField] Transform body;
        [Tooltip("Head, hat and gun: lowered when crouching.")]
        [SerializeField] Transform upper;
        [SerializeField] WeaponView weaponView;
        [Tooltip("Start the fight already aware of Enzo (reinforcements).")]
        [SerializeField] bool startAlerted;
        [Tooltip("Starts sitting where it is placed (a booth bench); stands up when it becomes aware.")]
        [SerializeField] bool seatedAtStart;
        [Tooltip("Where it steps out to when it stands up: a spot on the nav mesh by the seat.")]
        [SerializeField] Vector3 standPoint;
        [Tooltip("Within this range an idle enemy notices Enzo even while busy.")]
        [SerializeField] float idleNoticeRange = 6f;
        [SerializeField] int randomSeed;

        static readonly List<EnemyBrain> AllBrains = new();
        public static IReadOnlyList<EnemyBrain> All => AllBrains;

        NavMeshAgent agent;
        Damageable damageable;
        WeaponState weapon;
        System.Random random;

        Transform target;
        CharacterController targetController;
        Damageable targetDamageable;
        Vector3 lastKnownTargetPosition;
        float timeSinceSeen = float.PositiveInfinity;
        bool hasClearShot;
        Vector3 clearShotPoint;
        float perceptionTimer;

        float stateTimer;
        float phaseTimer;
        int burstLeft;
        bool firstBurst = true;
        float shotTimer;
        int failedExposures;
        float coverCheckTimer;
        float rechooseCooldown;
        CoverPoint cover;
        float suppression;
        float postureTarget = 1f;
        float posture = 1f;
        Vector3 bodyScale = Vector3.one;
        Vector3 bodyLocal;
        Vector3 upperLocal;
        const float StandingHeight = 1.8f;
        float staggerUntil;
        Vector3 staggerVelocity;
        Transform holder;
        float heldTime;
        bool aimingVisible;
        bool seated;
        float riseTimer;
        Vector3 riseFrom;
        /// <summary>Seconds to get up from a seat and step out to <see cref="StandPoint"/>.</summary>
        public const float RiseTime = 0.7f;

        public EnemyArchetype Archetype => archetype;
        public EnemyState State { get; private set; } = EnemyState.Idle;
        public FirePhase Phase { get; private set; } = FirePhase.Hidden;
        public CoverPoint CurrentCover => cover;
        public WeaponState Weapon => weapon;
        public float Suppression => suppression;
        /// <summary>Whether Enzo was in view at the last look (ten times a second).</summary>
        public bool CanSeeTarget { get; private set; }
        public bool IsDead => State == EnemyState.Dead;
        public bool IsAware => State != EnemyState.Idle;
        public Damageable Damageable => damageable;
        /// <summary>Sitting, or still getting up.</summary>
        public bool IsSeated => seated || riseTimer > 0f;
        public Vector3 StandPoint => standPoint;

        public Transform Root => transform;
        public bool CanBeGrabbed => State == EnemyState.Staggered && holder == null;

        float IBodyPose.Crouch => HumanoidBody.CrouchFromHeight(posture);
        bool IBodyPose.Aiming => aimingVisible;
        Vector3? IBodyPose.LookTarget => aimingVisible ? clearShotPoint
            : IsAware && TargetAlive ? TargetPoint(0.9f) : (Vector3?)null;
        bool IBodyPose.IsDead => IsDead;
        bool IBodyPose.Seated => seated;
        public bool WantsToBreakFree
        {
            get
            {
                if (holder == null || archetype == null)
                    return false;
                bool pinned = holder.TryGetComponent(out EnzoController enzo) && enzo.HeldIsPinned;
                return heldTime > archetype.breakFreeTime * (pinned ? 2f : 1f);
            }
        }

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            damageable = GetComponent<Damageable>();
            random = new System.Random(randomSeed != 0 ? randomSeed : name.GetHashCode() ^ transform.position.GetHashCode());
            if (archetype != null)
            {
                damageable.Configure(Faction.Gang, HealthSettings.NoRegen(archetype.health), 1f);
                if (archetype.weapon != null)
                {
                    weapon = WeaponState.Full(archetype.weapon);
                    weapon.InfiniteReserve = true;
                }
            }
            if (body != null)
            {
                bodyScale = body.localScale;
                bodyLocal = body.localPosition;
            }
            if (upper != null)
                upperLocal = upper.localPosition;
            damageable.Damaged += OnDamaged;
            damageable.Died += OnDied;
        }

        public void Configure(EnemyArchetype type, Transform torsoPivot, Transform bodyPart, Transform upperPart,
            WeaponView view, bool alerted, int seed)
        {
            archetype = type;
            torso = torsoPivot;
            body = bodyPart;
            upper = upperPart;
            weaponView = view;
            startAlerted = alerted;
            randomSeed = seed;
        }

        /// <summary>Sits the enemy where it stands; it gets up and steps to <paramref name="stepOutTo"/> when alerted.</summary>
        public void Seat(Vector3 stepOutTo)
        {
            seatedAtStart = true;
            standPoint = stepOutTo;
        }

        void OnEnable()
        {
            AllBrains.Add(this);
            CombatEvents.Noise += OnNoise;
            CombatEvents.ShotFired += OnShot;
        }

        void OnDisable()
        {
            AllBrains.Remove(this);
            CombatEvents.Noise -= OnNoise;
            CombatEvents.ShotFired -= OnShot;
            AttackTokens.Release(this);
            ReleaseCover();
        }

        void Start()
        {
            var enzo = FindAnyObjectByType<EnzoController>();
            if (enzo != null)
                SetTarget(enzo.transform);
            // Agents start disabled so they don't look for a nav mesh before it is baked. A seated
            // enemy keeps it off until it stands: the seat isn't on the nav mesh, and the agent would
            // snap him out of the booth.
            seated = seatedAtStart && !startAlerted;
            if (!seated)
            {
                agent.enabled = true;
                if (agent.isOnNavMesh)
                    agent.Warp(transform.position);
            }
            agent.speed = archetype != null ? archetype.runSpeed : 3.8f;
            agent.angularSpeed = 540f;
            agent.acceleration = 14f;
            agent.stoppingDistance = 0.1f;
            agent.autoBraking = true;
            if (weaponView != null && archetype != null)
                weaponView.Show(archetype.weapon);
            if (startAlerted)
                Alert(target != null ? target.position : transform.position + transform.forward * 10f, bark: false);
        }

        public void SetTarget(Transform t)
        {
            target = t;
            targetController = t != null ? t.GetComponent<CharacterController>() : null;
            targetDamageable = t != null ? t.GetComponent<Damageable>() : null;
        }

        /// <summary>Makes this enemy aware of a threat at <paramref name="threatPosition"/>.</summary>
        public void Alert(Vector3 threatPosition, bool bark = true)
        {
            lastKnownTargetPosition = threatPosition;
            if (State != EnemyState.Idle)
                return;
            State = EnemyState.Alerted;
            stateTimer = archetype != null ? archetype.reactionTime * (0.8f + 0.4f * Rand()) : 0.5f;
            postureTarget = 1f;
            if (bark && archetype != null)
                Barks.TrySay(archetype.displayName, archetype.alertLines, Time.time);
        }

        void Update()
        {
            if (State == EnemyState.Dead)
            {
                UpdatePosture(Time.deltaTime);
                return;
            }
            float dt = Time.deltaTime;
            weapon?.Tick(dt);
            rechooseCooldown -= dt;
            if (archetype != null)
                suppression = Mathf.Max(0f, suppression - archetype.suppressionDecayPerSec * dt);
            Perceive(dt);

            // However he became aware (seen, shot at, the fight starting), a seated man gets up first.
            if (seated && State != EnemyState.Idle)
            {
                seated = false;
                riseTimer = RiseTime;
                riseFrom = transform.position;
            }
            if (riseTimer > 0f)
            {
                riseTimer -= dt;
                transform.position = Vector3.Lerp(standPoint, riseFrom, Mathf.Max(0f, riseTimer) / RiseTime);
                FaceTowards(lastKnownTargetPosition, dt);
                if (riseTimer <= 0f)
                {
                    agent.enabled = true;
                    if (agent.isOnNavMesh)
                        agent.Warp(standPoint);
                }
                UpdatePosture(dt);
                if (weaponView != null)
                    weaponView.PointAt(null, transform);
                return;
            }

            switch (State)
            {
                case EnemyState.Idle:
                    postureTarget = 0.75f; // seated
                    break;
                case EnemyState.Alerted:
                    FaceTowards(lastKnownTargetPosition, dt);
                    stateTimer -= dt;
                    if (stateTimer <= 0f)
                        ChooseCover();
                    break;
                case EnemyState.MovingToCover:
                    UpdateMovingToCover(dt);
                    break;
                case EnemyState.InCover:
                    UpdateInCover(dt);
                    break;
                case EnemyState.Advancing:
                    UpdateAdvancing(dt);
                    break;
                case EnemyState.Staggered:
                    UpdateStaggered(dt);
                    break;
                case EnemyState.Grabbed:
                    heldTime += dt;
                    postureTarget = 1f;
                    break;
            }

            UpdatePosture(dt);
            if (weaponView != null)
                weaponView.PointAt(aimingVisible ? clearShotPoint : null, transform);
        }

        // ---------------------------------------------------------------- Senses

        Vector3 Eye => transform.position + Vector3.up * (0.6f + 1.0f * posture);

        bool TargetAlive => target != null && (targetDamageable == null || !targetDamageable.IsDead);

        Vector3 TargetPoint(float heightFraction)
        {
            if (targetController != null)
            {
                var b = targetController.bounds;
                return new Vector3(b.center.x, b.min.y + b.size.y * heightFraction, b.center.z);
            }
            return target.position + Vector3.up * (1.8f * heightFraction);
        }

        void Perceive(float dt)
        {
            timeSinceSeen += dt;
            perceptionTimer -= dt;
            if (perceptionTimer > 0f)
                return;
            perceptionTimer = 0.1f;
            CanSeeTarget = false;
            hasClearShot = false;
            if (!TargetAlive)
                return;

            Vector3 eye = Eye;
            Vector3 chest = TargetPoint(0.72f);
            Vector3 head = TargetPoint(0.93f);
            Vector3 toTarget = chest - eye;
            float range = archetype != null ? archetype.sightRange : 30f;
            float halfAngle = archetype != null ? archetype.sightHalfAngle : 70f;
            bool inRange = toTarget.sqrMagnitude <= range * range;
            Vector3 flat = new Vector3(toTarget.x, 0f, toTarget.z);
            bool inCone = State != EnemyState.Idle || Vector3.Angle(transform.forward, flat) <= halfAngle;
            if (inRange && inCone && (!Physics.Linecast(eye, head, Gunfire.SightMask, QueryTriggerInteraction.Ignore) ||
                                      !Physics.Linecast(eye, chest, Gunfire.SightMask, QueryTriggerInteraction.Ignore)))
            {
                CanSeeTarget = true;
                timeSinceSeen = 0f;
                lastKnownTargetPosition = target.position;
                if (State == EnemyState.Idle && toTarget.magnitude <= idleNoticeRange)
                    Alert(target.position);
            }

            // A clear shot: the first thing a bullet would hit is Enzo (not a wall, not a friend).
            Vector3 origin = MuzzleOrHand();
            if (ClearLine(origin, chest))
            {
                hasClearShot = true;
                clearShotPoint = chest;
            }
            else if (ClearLine(origin, head))
            {
                hasClearShot = true;
                clearShotPoint = head;
            }
        }

        bool ClearLine(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 0.01f)
                return true;
            if (!Gunfire.Raycast(from, d / length, length + 0.5f, Gunfire.ShotMask, transform, out RaycastHit hit))
                return false;
            return hit.collider.transform.IsChildOf(target);
        }

        Vector3 MuzzleOrHand() => weaponView != null ? weaponView.Muzzle.position : Eye;

        void OnNoise(NoiseEvent noise)
        {
            if (State == EnemyState.Dead || noise.source == gameObject)
                return;
            if ((noise.position - transform.position).sqrMagnitude > noise.radius * noise.radius)
                return;
            bool fromTarget = target != null && noise.source != null && noise.source.transform == target;
            if (fromTarget || noise.kind == NoiseKind.Gunshot)
                Alert(fromTarget ? noise.position : target != null ? target.position : noise.position);
        }

        void OnShot(ShotEvent shot)
        {
            if (State == EnemyState.Dead || shot.shooter == gameObject || shot.hit == damageable)
                return;
            if (target == null || shot.shooter == null || shot.shooter.transform != target)
                return;
            // A round passing close by keeps this enemy's head down.
            float miss = Ballistics.DistanceToSegment(Eye, shot.origin, shot.end);
            if (miss < 1.6f)
            {
                suppression += miss < 0.6f ? 1.5f : 1f;
                Alert(shot.origin);
            }
        }

        void OnDamaged(DamageInfo info)
        {
            if (State == EnemyState.Dead)
                return;
            suppression += 2f;
            if (info.source != null)
                Alert(info.source.transform.position);
            if (archetype != null && Rand() < 0.5f)
                Barks.TrySay(archetype.displayName, archetype.hurtLines, Time.time);
        }

        // ---------------------------------------------------------------- Cover

        void ChooseCover()
        {
            ReleaseCover();
            rechooseCooldown = 1.5f;
            Vector3 threat = target != null ? target.position : lastKnownTargetPosition;
            Vector3 threatEye = threat + Vector3.up * 1.5f;
            var inputs = new CoverScoring.Inputs
            {
                self = transform.position, threat = threat,
                preferredRange = archetype != null ? archetype.preferredRange : 9f,
                searchRadius = archetype != null ? archetype.coverSearchRadius : 16f,
            };
            CoverPoint best = null;
            float bestScore = float.PositiveInfinity;
            foreach (var point in CoverPoint.Active)
            {
                if (!point.IsFreeFor(this))
                    continue;
                bool protects = Protects(point, threatEye);
                bool canShoot = !Physics.Linecast(point.PeekPosition + Vector3.up * 1.45f, threat + Vector3.up * 1.2f,
                    Gunfire.SightMask, QueryTriggerInteraction.Ignore);
                float crowding = 0f;
                foreach (var other in AllBrains)
                {
                    if (other == this || other.IsDead)
                        continue;
                    Vector3 theirs = other.cover != null ? other.cover.Position : other.transform.position;
                    crowding += CoverScoring.Crowding(point.Position, theirs);
                }
                float score = CoverScoring.Score(inputs, point.Position, point.Forward, protects, canShoot, crowding);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = point;
                }
            }

            if (best != null && best.TryClaim(this) && SetDestination(best.Position))
            {
                cover = best;
                State = EnemyState.MovingToCover;
                stateTimer = 8f;
                agent.speed = archetype != null ? archetype.runSpeed : 3.8f;
                ResetFireCycle(shortWait: true);
                return;
            }
            ReleaseCover();
            State = EnemyState.Advancing;
            stateTimer = 0f;
            ResetFireCycle(shortWait: true);
        }

        static bool Protects(CoverPoint point, Vector3 threatEye) =>
            Physics.Linecast(threatEye, point.Position + Vector3.up * (point.IsLow ? 0.8f : 1.4f), Gunfire.SightMask,
                QueryTriggerInteraction.Ignore);

        void ReleaseCover()
        {
            if (cover != null)
                cover.Release(this);
            cover = null;
        }

        void UpdateMovingToCover(float dt)
        {
            postureTarget = 1f;
            aimingVisible = false;
            stateTimer -= dt;
            if (cover == null || stateTimer <= 0f)
            {
                ChooseCover();
                return;
            }
            if (Arrived())
            {
                State = EnemyState.InCover;
                coverCheckTimer = 0.5f;
                failedExposures = 0;
                agent.updateRotation = false;
            }
        }

        void UpdateInCover(float dt)
        {
            if (cover == null)
            {
                ChooseCover();
                return;
            }

            // Flanked: Enzo can see the hiding spot now.
            coverCheckTimer -= dt;
            if (coverCheckTimer <= 0f && Phase == FirePhase.Hidden)
            {
                coverCheckTimer = 0.5f;
                if (TargetAlive && rechooseCooldown <= 0f && !Protects(cover, target.position + Vector3.up * 1.5f))
                {
                    if (archetype != null)
                        Barks.TrySay(archetype.displayName, archetype.flankLines, Time.time);
                    AttackTokens.Release(this);
                    ChooseCover();
                    return;
                }
            }

            Vector3 facePoint = TargetAlive ? target.position : lastKnownTargetPosition;
            FaceTowards(Phase == FirePhase.Hidden ? cover.Position + cover.Forward : facePoint, dt);
            RunFireCycle(dt, inCover: true);
        }

        void UpdateAdvancing(float dt)
        {
            postureTarget = 1f;
            if (rechooseCooldown <= 0f && Phase == FirePhase.Hidden)
            {
                ChooseCover();
                if (State != EnemyState.Advancing)
                    return;
            }
            float range = archetype != null ? archetype.preferredRange : 9f;
            bool inPosition = hasClearShot && Vector3.Distance(transform.position, lastKnownTargetPosition) <= range + 2f;
            if (!inPosition && Phase == FirePhase.Hidden)
            {
                agent.updateRotation = true;
                agent.speed = archetype != null ? archetype.walkSpeed * 1.5f : 2.5f;
                SetDestination(lastKnownTargetPosition);
                aimingVisible = false;
                return;
            }
            Stop();
            agent.updateRotation = false;
            FaceTowards(TargetAlive ? target.position : lastKnownTargetPosition, dt);
            RunFireCycle(dt, inCover: false);
        }

        // ---------------------------------------------------------------- Shooting

        void ResetFireCycle(bool shortWait)
        {
            if (Phase != FirePhase.Hidden)
                AttackTokens.Release(this);
            Phase = FirePhase.Hidden;
            phaseTimer = shortWait ? 0.3f + 0.4f * Rand() : HideTime();
            aimingVisible = false;
        }

        float HideTime()
        {
            Vector2 range = archetype != null ? archetype.hideTime : new Vector2(1.2f, 2.4f);
            return Mathf.Lerp(range.x, range.y, Rand());
        }

        void RunFireCycle(float dt, bool inCover)
        {
            phaseTimer -= dt;
            bool low = inCover && cover.IsLow;
            switch (Phase)
            {
                case FirePhase.Hidden:
                    aimingVisible = false;
                    postureTarget = low ? 0.55f : 1f;
                    if (inCover && !cover.IsLow)
                        HoldPosition(cover.Position);
                    if (weapon != null && weapon.Loaded <= Mathf.Max(1, weapon.Definition.magazineSize / 3) && weapon.StartReload()
                        && archetype != null && Rand() < 0.5f)
                        Barks.TrySay(archetype.displayName, archetype.reloadLines, Time.time);
                    if (phaseTimer > 0f || weapon == null || weapon.IsReloading || !TargetAlive)
                        break;
                    float courage = archetype != null ? archetype.courage : 3f;
                    if (suppression >= courage)
                    {
                        phaseTimer = 0.5f; // pinned down
                        break;
                    }
                    if (!AttackTokens.TryTake(this))
                    {
                        phaseTimer = 0.4f + 0.4f * Rand();
                        break;
                    }
                    Phase = FirePhase.Exposing;
                    phaseTimer = inCover ? 0.35f : 0f;
                    break;

                case FirePhase.Exposing:
                    postureTarget = 1f;
                    if (inCover && !cover.IsLow)
                        HoldPosition(cover.PeekPosition);
                    if (phaseTimer > 0f)
                        break;
                    if (!hasClearShot)
                    {
                        // Wait a moment for a line on Enzo; give up and maybe move if there isn't one.
                        if (phaseTimer < -0.7f)
                        {
                            failedExposures++;
                            Phase = FirePhase.Returning;
                            phaseTimer = 0.2f;
                            if (failedExposures >= 2 && rechooseCooldown <= 0f)
                            {
                                AttackTokens.Release(this);
                                ChooseCover();
                            }
                        }
                        break;
                    }
                    failedExposures = 0;
                    Phase = FirePhase.Aiming;
                    phaseTimer = archetype != null ? archetype.aimTime : 0.55f;
                    aimingVisible = true;
                    break;

                case FirePhase.Aiming:
                    postureTarget = 1f;
                    aimingVisible = true;
                    if (inCover && !cover.IsLow)
                        HoldPosition(cover.PeekPosition);
                    if (phaseTimer > 0f)
                        break;
                    Phase = FirePhase.Firing;
                    int min = archetype != null ? archetype.burstMin : 1;
                    int max = archetype != null ? archetype.burstMax : 3;
                    burstLeft = min + (int)(Rand() * (max - min + 1));
                    shotTimer = 0f;
                    break;

                case FirePhase.Firing:
                    aimingVisible = true;
                    if (inCover && !cover.IsLow)
                        HoldPosition(cover.PeekPosition);
                    shotTimer -= dt;
                    float courageLimit = archetype != null ? archetype.courage * 1.5f : 4.5f;
                    if (burstLeft <= 0 || weapon.IsEmpty || !TargetAlive || suppression >= courageLimit)
                    {
                        firstBurst = false;
                        Phase = FirePhase.Returning;
                        phaseTimer = 0.25f;
                        break;
                    }
                    if (shotTimer <= 0f && hasClearShot && weapon.CanFire)
                    {
                        Shoot();
                        burstLeft--;
                        // Semi-automatics are fired with a beat between shots; full autos run at their rate.
                        shotTimer = weapon.Definition.fireMode == FireMode.FullAuto
                            ? weapon.Definition.SecondsPerShot
                            : Mathf.Max(weapon.Definition.SecondsPerShot, 0.45f + 0.25f * Rand());
                    }
                    else if (!hasClearShot && shotTimer < -0.6f)
                    {
                        burstLeft = 0;
                    }
                    break;

                case FirePhase.Returning:
                    aimingVisible = false;
                    AttackTokens.Release(this);
                    if (inCover && !cover.IsLow)
                        HoldPosition(cover.Position);
                    if (phaseTimer > 0f)
                        break;
                    Phase = FirePhase.Hidden;
                    phaseTimer = HideTime();
                    break;
            }
        }

        void Shoot()
        {
            var def = weapon.Definition;
            if (!weapon.TryFire())
                return;
            Vector3 origin = MuzzleOrHand();
            float spread = weapon.SpreadDeg(ShotStance.Aimed, agent.enabled && agent.velocity.sqrMagnitude > 0.3f);
            if (archetype != null)
            {
                spread *= archetype.spreadMultiplier;
                if (firstBurst)
                    spread += archetype.firstBurstExtraSpread;
            }
            if (targetController != null && targetController.velocity.sqrMagnitude > 9f)
                spread += 1f; // a running target is harder to hit
            Vector3 direction = Ballistics.Spread(clearShotPoint - origin, spread, random);
            var result = Gunfire.Fire(def, origin, direction, transform, archetype != null ? archetype.damageToPlayerScale : 0.45f);
            if (weaponView != null)
                weaponView.PlayShot(def, result.end, result.hit);
            if (result.hit && CombatEffects.Instance != null)
                CombatEffects.Instance.Impact(result.end, result.normal, result.target != null);
        }

        // ---------------------------------------------------------------- Melee target

        public void Stagger(Vector3 push, float seconds)
        {
            if (State == EnemyState.Dead || State == EnemyState.Grabbed)
                return;
            AttackTokens.Release(this);
            State = EnemyState.Staggered;
            Phase = FirePhase.Hidden;
            aimingVisible = false;
            weapon?.CancelReload();
            staggerUntil = Time.time + seconds;
            staggerVelocity = push / Mathf.Max(0.15f, seconds) * 1.5f;
            Stop();
        }

        void UpdateStaggered(float dt)
        {
            postureTarget = 0.85f;
            if (agent.enabled && agent.isOnNavMesh)
                agent.Move(staggerVelocity * dt);
            staggerVelocity = Vector3.Lerp(staggerVelocity, Vector3.zero, 6f * dt);
            if (Time.time >= staggerUntil)
            {
                State = EnemyState.Alerted;
                stateTimer = 0.2f;
            }
        }

        public void OnGrabbed(Transform by)
        {
            holder = by;
            heldTime = 0f;
            State = EnemyState.Grabbed;
            aimingVisible = false;
            AttackTokens.Release(this);
            ReleaseCover();
            agent.enabled = false;
        }

        public void OnReleased(Vector3 shove)
        {
            holder = null;
            if (State == EnemyState.Dead)
                return;
            agent.enabled = true;
            if (agent.isOnNavMesh)
                agent.Warp(transform.position);
            State = EnemyState.Alerted;
            Stagger(shove, 0.8f);
        }

        // ---------------------------------------------------------------- Death

        void OnDied(DamageInfo info)
        {
            State = EnemyState.Dead;
            aimingVisible = false;
            AttackTokens.Release(this);
            ReleaseCover();
            if (agent.enabled)
                agent.enabled = false;
            fallAxis = Vector3.Cross(Vector3.up, info.direction.sqrMagnitude > 0.01f ? info.direction : -transform.forward);
            if (fallAxis.sqrMagnitude < 0.01f)
                fallAxis = transform.right;
            fallAxis.Normalize();
            foreach (var c in GetComponentsInChildren<Collider>())
                c.enabled = false;
            if (weaponView != null && weapon != null)
            {
                GameObject model = weaponView.CurrentModel;
                WeaponPickup.Drop(weapon.Definition, Mathf.Max(weapon.Loaded, weapon.Definition.magazineSize / 2),
                    transform.position + transform.right * 0.4f, model);
                weaponView.Show(null);
            }
        }

        Vector3 fallAxis;
        float fallAngle;

        // ---------------------------------------------------------------- Body

        void UpdatePosture(float dt)
        {
            if (State == EnemyState.Dead)
            {
                if (torso == null)
                    return;
                fallAngle = Mathf.MoveTowards(fallAngle, 88f, 300f * dt);
                torso.rotation = Quaternion.AngleAxis(fallAngle, fallAxis) * transform.rotation;
                return;
            }
            posture = Mathf.MoveTowards(posture, postureTarget, 4f * dt);
            if (body != null)
            {
                body.localScale = new Vector3(bodyScale.x, bodyScale.y * posture, bodyScale.z);
                body.localPosition = new Vector3(bodyLocal.x, bodyLocal.y * posture, bodyLocal.z);
            }
            if (upper != null)
                upper.localPosition = upperLocal - Vector3.up * (StandingHeight * (1f - posture));
        }

        void FaceTowards(Vector3 point, float dt)
        {
            Vector3 to = point - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.01f)
                return;
            if (agent.enabled)
                agent.updateRotation = false;
            Quaternion want = Quaternion.LookRotation(to, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 420f * dt);
        }

        bool SetDestination(Vector3 point)
        {
            if (!agent.enabled || !agent.isOnNavMesh)
                return false;
            agent.isStopped = false;
            agent.updateRotation = true;
            return agent.SetDestination(point);
        }

        void HoldPosition(Vector3 point)
        {
            if (!agent.enabled || !agent.isOnNavMesh)
                return;
            if ((agent.destination - point).sqrMagnitude > 0.01f)
            {
                agent.isStopped = false;
                agent.speed = archetype != null ? archetype.walkSpeed * 1.4f : 2.5f;
                agent.SetDestination(point);
            }
        }

        void Stop()
        {
            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }
        }

        bool Arrived()
        {
            if (!agent.enabled || !agent.isOnNavMesh)
                return true;
            return !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.25f;
        }

        float Rand() => (float)random.NextDouble();

        /// <summary>For tests and the director: puts the enemy straight into the fight.</summary>
        public void ForceAlert(Vector3 threat)
        {
            Alert(threat, bark: false);
            stateTimer = 0f;
        }
    }
}
