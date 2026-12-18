using LastDelivery.CameraRig;
using LastDelivery.Characters;
using LastDelivery.Combat;
using LastDelivery.NPC;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastDelivery.Player
{
    /// <summary>One frame of on-foot input, from the player or from a script.</summary>
    public struct OnFootInput
    {
        public Vector2 move;
        public bool sprint;
        public bool aim;
        public bool fire;
        public bool firePressed;
        public bool reloadPressed;
        public bool meleePressed;
        public bool interactPressed;
        public bool coverPressed;
        public bool crouchPressed;
        public bool nextWeaponPressed;
        public bool previousWeaponPressed;
        public bool holsterPressed;
    }

    public enum EnzoState
    {
        Free,
        Cover,
        Grabbing,
        Dead,
    }

    /// <summary>
    /// Enzo on foot: running, crouching, snap-to-cover with peeking, holding someone, and the look
    /// angles the cameras follow. Shooting and melee live in <see cref="PlayerCombat"/>, which reads
    /// this frame's input from here.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class EnzoController : MonoBehaviour, IBodyPose
    {
        [SerializeField] InputActionAsset inputActions;
        [SerializeField] OnFootConfig config;
        [Tooltip("Rotated to the look angles each frame; the Cinemachine cameras track it.")]
        [SerializeField] Transform cameraTarget;
        [Tooltip("The visible body, squashed when crouching (placeholder until animation).")]
        [SerializeField] Transform body;
        [Tooltip("Head, hat and gun: lowered when crouching.")]
        [SerializeField] Transform upper;
        [SerializeField] bool lockCursor = true;

        CharacterController controller;
        Damageable damageable;
        InputAction move, look, lookStick, sprint, aim, fire, reload, melee, interact, cover, crouch, next, previous, holster, pause;
        LookAngles lookAngles;
        Vector3 horizontalVelocity;
        float verticalVelocity;
        float bodyYaw;
        float recoilDebt;

        float standHeight;
        float currentHeight;
        Vector3 bodyScale;
        Vector3 bodyLocal;
        Vector3 upperLocal;
        float cameraTargetY;
        bool crouchToggled;

        // Cover
        CoverSpot coverSpot;
        float coverPull;
        float peekOffset;
        int edgeSide;
        float heightCheckTimer;
        bool snapping;

        // Grab
        IMeleeTarget held;
        Collider[] heldColliders = new Collider[0];

        /// <summary>When set, replaces player input (automated runs and tests). One-shot presses are consumed.</summary>
        public ScriptedInput? Scripted { get; set; }

        public struct ScriptedInput
        {
            public Vector2 move;
            public Vector2 lookDegreesPerSecond;
            /// <summary>When set, <see cref="move"/> is relative to this yaw instead of the camera.</summary>
            public float? moveYaw;
            public bool sprint;
            public bool aim;
            public bool fire;
            public bool firePressed;
            public bool reloadPressed;
            public bool meleePressed;
            public bool interactPressed;
            public bool coverPressed;
            public bool crouchPressed;
            public bool nextWeaponPressed;
            public bool holsterPressed;
        }

        public OnFootInput CurrentInput { get; private set; }
        public EnzoState State { get; private set; } = EnzoState.Free;
        public bool IsAiming { get; private set; }
        public bool IsCrouched => currentHeight < standHeight - 0.2f;
        public bool IsSprinting { get; private set; }
        public LookAngles Look => lookAngles;
        public Vector3 Velocity => horizontalVelocity;
        public bool IsMoving => horizontalVelocity.sqrMagnitude > 0.25f;
        public bool InCover => State == EnzoState.Cover;
        public bool CoverIsLow => InCover && coverSpot.isLow;
        public CoverSpot Cover => coverSpot;
        /// <summary>-1 at the left edge of cover, 1 at the right, 0 in the middle.</summary>
        public int CoverEdge => InCover ? edgeSide : 0;
        public bool IsPeeking => InCover && Mathf.Abs(peekOffset) > 0.3f;
        /// <summary>Over the right shoulder (1) or the left (0); the camera rig blends to it.</summary>
        public float ShoulderSide { get; private set; } = 1f;
        public IMeleeTarget Held => held;
        public bool HeldIsPinned { get; private set; }
        public Damageable Damageable => damageable;
        public OnFootConfig Config => config;
        public Transform CameraTarget => cameraTarget;
        /// <summary>Set by <see cref="PlayerCombat"/>; aiming needs a gun out.</summary>
        public bool WeaponDrawn { get; set; }

        /// <summary>True when a shot from Enzo's gun would clear his cover (or he isn't in any).</summary>
        public bool CanShootAimed => !InCover || coverSpot.isLow || IsPeeking;

        /// <summary>True when firing without aiming is blind fire over or around cover.</summary>
        public bool CanBlindFire => InCover && !IsAiming && (coverSpot.isLow || edgeSide != 0);

        float IBodyPose.Crouch => HumanoidBody.CrouchFromHeight(currentHeight / standHeight);
        bool IBodyPose.Aiming => IsAiming;
        // The head follows the view: where the camera looks, ten metres out.
        Vector3? IBodyPose.LookTarget => cameraTarget != null && State != EnzoState.Dead
            ? cameraTarget.position + lookAngles.Rotation * Vector3.forward * 10f
            : (Vector3?)null;
        bool IBodyPose.IsDead => State == EnzoState.Dead;
        bool IBodyPose.Seated => false;

        float Radius => controller.radius;
        static int CoverMask => (1 << Gunfire.DefaultLayer) | (1 << Gunfire.EnvironmentLayer) | (1 << Gunfire.VehiclesLayer);

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            damageable = GetComponent<Damageable>();
            // The default minimum (0.001 m) drops whole frames of movement at high frame rates.
            controller.minMoveDistance = 0f;
            standHeight = controller.height;
            currentHeight = standHeight;
            if (body != null)
            {
                bodyScale = body.localScale;
                bodyLocal = body.localPosition;
            }
            if (cameraTarget != null)
                cameraTargetY = cameraTarget.localPosition.y;
            if (upper != null)
                upperLocal = upper.localPosition;
            bodyYaw = transform.eulerAngles.y;
            lookAngles = new LookAngles(bodyYaw, 10f);
            if (damageable != null)
                damageable.Died += _ => Die();

            if (inputActions != null)
            {
                var map = inputActions.FindActionMap("OnFoot", throwIfNotFound: true);
                move = map.FindAction("Move", true);
                look = map.FindAction("Look", true);
                lookStick = map.FindAction("LookStick", true);
                sprint = map.FindAction("Sprint", true);
                aim = map.FindAction("Aim", true);
                fire = map.FindAction("Fire", true);
                reload = map.FindAction("Reload", true);
                melee = map.FindAction("Melee", true);
                interact = map.FindAction("Interact", true);
                cover = map.FindAction("Cover", true);
                crouch = map.FindAction("Crouch", true);
                next = map.FindAction("NextWeapon", true);
                previous = map.FindAction("PreviousWeapon", true);
                holster = map.FindAction("Holster", true);
                pause = inputActions.FindAction("UI/Pause", true);
            }
        }

        void OnEnable()
        {
            inputActions?.FindActionMap("OnFoot")?.Enable();
            pause?.Enable();
            SetCursorLocked(lockCursor);
        }

        void OnDisable()
        {
            inputActions?.FindActionMap("OnFoot")?.Disable();
            SetCursorLocked(false);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;
            var settings = config != null ? config.locomotion : LocomotionSettings.Default;
            var lookSettings = config != null ? config.look : LookSettings.Default;
            float aimScale = config != null ? config.aimSensitivityScale : 0.6f;

            float moveYaw = ReadInput(dt, lookSettings, aimScale, out OnFootInput input);
            if (State == EnzoState.Dead)
                input = default;
            CurrentInput = input;
            RecoverRecoil(dt);

            IsAiming = input.aim && WeaponDrawn && State != EnzoState.Dead;
            IsSprinting = input.sprint && !IsAiming && !input.fire && State == EnzoState.Free && input.move.sqrMagnitude > 0.01f;

            switch (State)
            {
                case EnzoState.Free:
                    UpdateFree(input, moveYaw, settings, dt);
                    break;
                case EnzoState.Cover:
                    UpdateCover(input, moveYaw, settings, dt);
                    break;
                case EnzoState.Grabbing:
                    UpdateGrabbing(input, moveYaw, settings, dt);
                    break;
                case EnzoState.Dead:
                    horizontalVelocity = Vector3.zero;
                    break;
            }

            float gravity = config != null ? config.gravity : 20f;
            verticalVelocity = controller.isGrounded ? -2f : verticalVelocity - gravity * dt;
            if (State != EnzoState.Dead)
                controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * dt);
            transform.rotation = Quaternion.Euler(0f, bodyYaw, 0f);

            if (State == EnzoState.Grabbing)
                PlaceHeld();

            UpdateHeight(dt);
            if (cameraTarget != null)
                cameraTarget.rotation = lookAngles.Rotation;
        }

        float ReadInput(float dt, in LookSettings lookSettings, float aimScale, out OnFootInput input)
        {
            input = default;
            if (Scripted is { } s)
            {
                input.move = s.move;
                input.sprint = s.sprint;
                input.aim = s.aim;
                input.fire = s.fire || s.firePressed;
                input.firePressed = s.firePressed;
                input.reloadPressed = s.reloadPressed;
                input.meleePressed = s.meleePressed;
                input.interactPressed = s.interactPressed;
                input.coverPressed = s.coverPressed;
                input.crouchPressed = s.crouchPressed;
                input.nextWeaponPressed = s.nextWeaponPressed;
                input.holsterPressed = s.holsterPressed;
                lookAngles = new LookAngles(
                    LookAngles.WrapYaw(lookAngles.Yaw + s.lookDegreesPerSecond.x * dt),
                    Mathf.Clamp(lookAngles.Pitch + s.lookDegreesPerSecond.y * dt, lookSettings.minPitch, lookSettings.maxPitch));
                // Presses last one frame.
                s.firePressed = s.reloadPressed = s.meleePressed = s.interactPressed = false;
                s.coverPressed = s.crouchPressed = s.nextWeaponPressed = s.holsterPressed = false;
                Scripted = s;
                return s.moveYaw ?? lookAngles.Yaw;
            }

            HandleCursor();
            bool focused = Cursor.lockState == CursorLockMode.Locked || !lockCursor;
            input.move = move?.ReadValue<Vector2>() ?? Vector2.zero;
            input.sprint = sprint?.IsPressed() ?? false;
            input.aim = aim?.IsPressed() ?? false;
            // The click that re-locks the cursor shouldn't also fire.
            input.fire = focused && (fire?.IsPressed() ?? false);
            input.firePressed = focused && (fire?.WasPressedThisFrame() ?? false);
            input.reloadPressed = reload?.WasPressedThisFrame() ?? false;
            input.meleePressed = melee?.WasPressedThisFrame() ?? false;
            input.interactPressed = interact?.WasPressedThisFrame() ?? false;
            input.coverPressed = cover?.WasPressedThisFrame() ?? false;
            input.crouchPressed = crouch?.WasPressedThisFrame() ?? false;
            input.nextWeaponPressed = next?.WasPressedThisFrame() ?? false;
            input.previousWeaponPressed = previous?.WasPressedThisFrame() ?? false;
            input.holsterPressed = holster?.WasPressedThisFrame() ?? false;

            Vector2 mouseDelta = Vector2.zero, stick = Vector2.zero;
            if (focused)
            {
                mouseDelta = look?.ReadValue<Vector2>() ?? Vector2.zero;
                stick = lookStick?.ReadValue<Vector2>() ?? Vector2.zero;
            }
            lookAngles = lookAngles.Apply(mouseDelta, stick, dt, lookSettings, input.aim && WeaponDrawn ? aimScale : 1f);
            return lookAngles.Yaw;
        }

        // ---------------------------------------------------------------- Free

        void UpdateFree(in OnFootInput input, float moveYaw, in LocomotionSettings settings, float dt)
        {
            if (input.crouchPressed)
                crouchToggled = !crouchToggled;
            if (IsSprinting)
                crouchToggled = false;

            if (input.coverPressed && TryEnterCover(input, moveYaw))
                return;

            float topSpeed = Locomotion.TopSpeed(settings, IsSprinting, IsAiming, crouchToggled);
            Vector3 desired = Locomotion.DesiredVelocity(input.move, moveYaw, topSpeed);
            horizontalVelocity = Locomotion.Accelerate(horizontalVelocity, desired, dt, settings);
            bodyYaw = Locomotion.FacingYaw(bodyYaw, horizontalVelocity, IsAiming || input.fire, lookAngles.Yaw, dt, settings);
            ShoulderSide = Mathf.MoveTowards(ShoulderSide, 1f, dt * 3f);
        }

        // ---------------------------------------------------------------- Cover

        bool TryEnterCover(in OnFootInput input, float moveYaw)
        {
            var coverSettings = GetCoverSettings();
            Vector3 direction = input.move.sqrMagnitude > 0.04f
                ? Locomotion.WorldDirection(input.move, moveYaw)
                : Quaternion.Euler(0f, lookAngles.Yaw, 0f) * Vector3.forward;
            if (!CoverProbe.TryFind(transform.position, direction, coverSettings.searchDistance, CoverMask, out var spot))
                return false;
            spot.isLow = spot.height <= coverSettings.lowCoverMaxHeight;
            coverSpot = spot;
            State = EnzoState.Cover;
            coverPull = 0f;
            peekOffset = 0f;
            edgeSide = 0;
            snapping = true;
            horizontalVelocity = Vector3.zero;
            heightCheckTimer = 0.2f;
            return true;
        }

        public void ExitCover()
        {
            if (State != EnzoState.Cover)
                return;
            State = EnzoState.Free;
            snapping = false;
            horizontalVelocity = Vector3.zero;
            if (Mathf.Abs(peekOffset) > 0.01f)
            {
                // Step back from the peek so leaving cover doesn't leave Enzo hanging past the edge.
                peekOffset = 0f;
            }
        }

        void UpdateCover(in OnFootInput input, float moveYaw, in LocomotionSettings settings, float dt)
        {
            var c = GetCoverSettings();
            Vector3 n = coverSpot.normal;
            Vector3 right = coverSpot.Right;
            float standOff = Radius + c.wallGap;
            Vector3 position = transform.position;
            Vector3 anchor = position - right * peekOffset;

            if (input.coverPressed || input.sprint && input.move.sqrMagnitude > 0.04f)
            {
                ExitCover();
                // The press that left cover must not snap straight back into it.
                OnFootInput leaving = input;
                leaving.coverPressed = false;
                UpdateFree(leaving, moveYaw, settings, dt);
                return;
            }

            // Follow the wall: refresh its normal and distance straight behind the anchor.
            if (CoverProbe.WallAt(anchor, n, standOff + 0.6f, CoverMask, out RaycastHit wall))
            {
                Vector3 newNormal = wall.normal;
                newNormal.y = 0f;
                if (newNormal.sqrMagnitude > 0.5f && Vector3.Angle(newNormal.normalized, n) < 35f)
                {
                    n = newNormal.normalized;
                    coverSpot.normal = n;
                    right = coverSpot.Right;
                }
                coverSpot.point = new Vector3(wall.point.x, position.y, wall.point.z);
            }
            else if (!snapping)
            {
                ExitCover(); // the wall is gone (it was knocked over, or we slid off its end)
                return;
            }

            heightCheckTimer -= dt;
            if (heightCheckTimer <= 0f)
            {
                heightCheckTimer = 0.2f;
                float h = CoverProbe.MeasureHeight(anchor + n * 0.05f, n, CoverMask);
                if (h >= 0.75f)
                {
                    coverSpot.height = h;
                    coverSpot.isLow = h <= c.lowCoverMaxHeight;
                }
            }

            // Edges: is there still wall a little to each side?
            bool wallLeft = CoverProbe.WallAt(anchor - right * c.edgeProbe, n, standOff + 0.6f, CoverMask, out _);
            bool wallRight = CoverProbe.WallAt(anchor + right * c.edgeProbe, n, standOff + 0.6f, CoverMask, out _);
            edgeSide = !wallRight ? 1 : !wallLeft ? -1 : 0;

            Vector3 inputWorld = Locomotion.WorldDirection(Vector2.ClampMagnitude(input.move, 1f), moveYaw);
            float lateral = CoverRules.Lateral(inputWorld, right);
            if (lateral > 0f && !wallRight || lateral < 0f && !wallLeft)
                lateral = 0f;
            if (IsAiming)
                lateral = 0f; // aiming from cover holds position

            // Pulling away from the wall for a moment leaves cover.
            if (CoverRules.PullingAway(inputWorld, n))
            {
                coverPull += dt;
                if (coverPull >= c.exitPullTime)
                {
                    ExitCover();
                    UpdateFree(input, moveYaw, settings, dt);
                    return;
                }
            }
            else
            {
                coverPull = 0f;
            }

            // Peek out past a high wall's edge while aiming.
            float peekTarget = IsAiming && !coverSpot.isLow && edgeSide != 0 ? edgeSide * c.peekStep : 0f;
            float newPeek = Mathf.MoveTowards(peekOffset, peekTarget, c.snapSpeed * dt);
            Vector3 peekMove = right * (newPeek - peekOffset);
            peekOffset = newPeek;

            // Hold the gap to the wall (and slide in on entry).
            float distance = Vector3.Dot(position - coverSpot.point, n);
            float gapError = standOff - distance;
            float pull = Mathf.Clamp(gapError / dt, -c.snapSpeed, c.snapSpeed);
            if (snapping && Mathf.Abs(gapError) < 0.03f)
                snapping = false;

            Vector3 velocity = right * (lateral * settings.coverSpeed) + n * pull;
            horizontalVelocity = velocity + peekMove / dt;

            // Low cover: crouched unless aiming over it. High cover: stand.
            crouchToggled = coverSpot.isLow && !IsAiming;

            // Face along the wall, or where we aim.
            float targetYaw;
            if (IsAiming || input.fire)
                targetYaw = lookAngles.Yaw;
            else
            {
                Vector3 along = lateral < 0f ? -right : right;
                if (Mathf.Abs(lateral) < 0.01f)
                    along = edgeSide < 0 ? -right : right;
                targetYaw = Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg;
            }
            bodyYaw = Mathf.MoveTowardsAngle(bodyYaw, targetYaw, settings.turnSpeed * dt);

            // Camera over the shoulder on the open side. Wall-right is the camera's right when the
            // camera looks at the wall's back side (the usual case), and its left otherwise.
            int open = edgeSide != 0 ? edgeSide : Mathf.Abs(lateral) > 0.1f ? (int)Mathf.Sign(lateral) : 0;
            float side = ShoulderSide;
            if (open != 0)
            {
                bool cameraAgrees = Vector3.Dot(Quaternion.Euler(0f, lookAngles.Yaw, 0f) * Vector3.right, right) >= 0f;
                side = (open > 0) == cameraAgrees ? 1f : 0f;
            }
            ShoulderSide = Mathf.MoveTowards(ShoulderSide, side, dt * 3f);
        }

        /// <summary>Where a blind-fired shot leaves from: over the top of low cover or around the edge.</summary>
        public Vector3 BlindFireOrigin()
        {
            Vector3 n = coverSpot.normal;
            Vector3 position = transform.position;
            if (coverSpot.isLow || edgeSide == 0)
                return position + Vector3.up * (coverSpot.height + 0.15f) - n * (Radius + 0.1f);
            return position + coverSpot.Right * (edgeSide * (Radius + GetCoverSettings().edgeProbe + 0.2f)) + Vector3.up * 1.4f;
        }

        // ---------------------------------------------------------------- Grab

        /// <summary>Takes hold of someone in front of Enzo. Their colliders stop blocking him while held.</summary>
        public bool BeginGrab(IMeleeTarget target)
        {
            if (target == null || !target.CanBeGrabbed || State == EnzoState.Dead)
                return false;
            if (State == EnzoState.Cover)
                ExitCover();
            held = target;
            heldColliders = target.Root.GetComponentsInChildren<Collider>();
            foreach (var c in heldColliders)
                if (c != null)
                    Physics.IgnoreCollision(controller, c, true);
            target.OnGrabbed(transform);
            State = EnzoState.Grabbing;
            crouchToggled = false;
            Vector3 toTarget = target.Root.position - transform.position;
            if (toTarget.sqrMagnitude > 0.01f)
                bodyYaw = Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg;
            return true;
        }

        /// <summary>Lets go, with a shove of <paramref name="shoveDistance"/> metres.</summary>
        public void EndGrab(float shoveDistance)
        {
            if (held == null)
            {
                if (State == EnzoState.Grabbing)
                    State = EnzoState.Free;
                return;
            }
            var target = held;
            held = null;
            HeldIsPinned = false;
            foreach (var c in heldColliders)
                if (c != null)
                    Physics.IgnoreCollision(controller, c, false);
            heldColliders = new Collider[0];
            if (State == EnzoState.Grabbing)
                State = EnzoState.Free;
            target.OnReleased(transform.forward * shoveDistance);
        }

        void UpdateGrabbing(in OnFootInput input, float moveYaw, in LocomotionSettings settings, float dt)
        {
            if (held == null || held.Root == null || !held.Root.gameObject.activeInHierarchy ||
                held.Root.TryGetComponent(out Damageable d) && d.IsDead)
            {
                EndGrab(0f);
                return;
            }
            if (held.WantsToBreakFree)
            {
                EndGrab(0.5f);
                return;
            }
            Vector3 desired = Locomotion.DesiredVelocity(input.move, moveYaw, settings.grabSpeed);
            if (HeldIsPinned)
            {
                // They're against the wall: Enzo can't push them through it.
                float into = Vector3.Dot(desired, transform.forward);
                if (into > 0f)
                    desired -= transform.forward * into;
            }
            horizontalVelocity = Locomotion.Accelerate(horizontalVelocity, desired, dt, settings);
            bodyYaw = Mathf.MoveTowardsAngle(bodyYaw, lookAngles.Yaw, settings.turnSpeed * 0.5f * dt);
        }

        void PlaceHeld()
        {
            if (held == null)
                return;
            var melee = GetMeleeSettings();
            Vector3 forward = transform.forward;
            Vector3 chest = transform.position + Vector3.up * 1.1f;
            float holdDistance = 0.75f;
            float targetRadius = 0.3f;
            HeldIsPinned = false;
            if (Physics.Raycast(chest, forward, out RaycastHit wall, holdDistance + melee.pinWallDistance, CoverMask,
                    QueryTriggerInteraction.Ignore))
            {
                HeldIsPinned = wall.distance <= holdDistance + targetRadius + 0.12f;
                holdDistance = Mathf.Min(holdDistance, wall.distance - targetRadius);
            }
            Vector3 root = held.Root.position;
            Vector3 target = transform.position + forward * Mathf.Max(0.45f, holdDistance);
            target.y = root.y;
            held.Root.SetPositionAndRotation(target, Quaternion.LookRotation(-forward, Vector3.up));
        }

        // ---------------------------------------------------------------- Shared

        void UpdateHeight(float dt)
        {
            float crouchHeight = config != null ? config.crouchHeight : 1.15f;
            bool crouched = State != EnzoState.Dead && crouchToggled;
            float target = crouched ? crouchHeight : standHeight;
            currentHeight = Mathf.MoveTowards(currentHeight, target, dt * 5f);
            controller.height = currentHeight;
            controller.center = new Vector3(0f, currentHeight * 0.5f, 0f);
            float scale = currentHeight / standHeight;
            if (body != null && State != EnzoState.Dead)
            {
                body.localScale = new Vector3(bodyScale.x, bodyScale.y * scale, bodyScale.z);
                body.localPosition = new Vector3(bodyLocal.x, bodyLocal.y * scale, bodyLocal.z);
            }
            if (upper != null)
                upper.localPosition = upperLocal - Vector3.up * (standHeight - currentHeight);
            if (cameraTarget != null)
            {
                var p = cameraTarget.localPosition;
                p.y = cameraTargetY - (standHeight - currentHeight) * 0.85f;
                cameraTarget.localPosition = p;
            }
        }

        /// <summary>Kicks the view up (and a little sideways) for a shot; half of it settles back.</summary>
        public void AddRecoil(float pitchDeg, float yawDeg)
        {
            var lookSettings = config != null ? config.look : LookSettings.Default;
            lookAngles = new LookAngles(LookAngles.WrapYaw(lookAngles.Yaw + yawDeg),
                Mathf.Clamp(lookAngles.Pitch - pitchDeg, lookSettings.minPitch, lookSettings.maxPitch));
            recoilDebt += pitchDeg * 0.5f;
        }

        void RecoverRecoil(float dt)
        {
            if (recoilDebt <= 0f)
                return;
            float step = Mathf.Min(recoilDebt, 14f * dt);
            recoilDebt -= step;
            var lookSettings = config != null ? config.look : LookSettings.Default;
            lookAngles = new LookAngles(lookAngles.Yaw, Mathf.Clamp(lookAngles.Pitch + step, lookSettings.minPitch, lookSettings.maxPitch));
        }

        void Die()
        {
            if (held != null)
                EndGrab(0f);
            State = EnzoState.Dead;
            IsAiming = false;
            if (body != null)
                body.localRotation = Quaternion.Euler(80f, 0f, 0f);
        }

        void HandleCursor()
        {
            if (!lockCursor)
                return;
            if (pause != null && pause.WasPressedThisFrame())
                SetCursorLocked(false);
            else if (Cursor.lockState != CursorLockMode.Locked && Mouse.current != null &&
                     Mouse.current.leftButton.wasPressedThisFrame)
                SetCursorLocked(true);
        }

        static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        CoverSettings GetCoverSettings() => config != null ? config.cover : CoverSettings.Default;
        MeleeSettings GetMeleeSettings() => config != null ? config.melee : MeleeSettings.Default;

        /// <summary>Moves Enzo to a standstill at a position, facing and looking along a yaw.</summary>
        public void Teleport(Vector3 position, float yaw)
        {
            if (State == EnzoState.Cover)
                ExitCover();
            if (held != null)
                EndGrab(0f);
            // A CharacterController overwrites transform moves while enabled.
            controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            // Auto Sync Transforms is off, so push the new pose to physics before the controller
            // comes back; otherwise its first Move can start from the old position.
            Physics.SyncTransforms();
            controller.enabled = true;
            horizontalVelocity = Vector3.zero;
            verticalVelocity = 0f;
            bodyYaw = yaw;
            SetLook(yaw, lookAngles.Pitch);
        }

        /// <summary>Points the view at a yaw and pitch, for scripted starts and tests.</summary>
        public void SetLook(float yaw, float pitch)
        {
            lookAngles = new LookAngles(LookAngles.WrapYaw(yaw), pitch);
            recoilDebt = 0f;
            if (cameraTarget != null)
                cameraTarget.rotation = lookAngles.Rotation;
        }
    }

    /// <summary>Small rules for moving in cover, kept apart so they can be tested in edit mode.</summary>
    public static class CoverRules
    {
        /// <summary>Signed amount of the input along the wall (-1 left .. 1 right).</summary>
        public static float Lateral(Vector3 inputWorld, Vector3 right)
        {
            float lateral = Vector3.Dot(inputWorld, right);
            return Mathf.Abs(lateral) < 0.2f ? 0f : Mathf.Clamp(lateral, -1f, 1f);
        }

        /// <summary>True when the input points mostly away from the wall.</summary>
        public static bool PullingAway(Vector3 inputWorld, Vector3 wallNormal) =>
            inputWorld.sqrMagnitude > 0.25f && Vector3.Dot(inputWorld.normalized, wallNormal) > 0.7f;
    }
}
