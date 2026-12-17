using LastDelivery.CameraRig;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastDelivery.Player
{
    /// <summary>
    /// Milestone 1 stand-in for Enzo: walks, runs and aims with a CharacterController so the
    /// camera rig can be tested. The rules live in <see cref="Locomotion"/> and
    /// <see cref="LookAngles"/>; this component only reads input and applies them.
    /// Milestone 2 replaces it with the real on-foot controller.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlaceholderWalker : MonoBehaviour
    {
        [SerializeField] InputActionAsset inputActions;
        [SerializeField] OnFootConfig config;
        [Tooltip("Rotated to the look angles each frame; the Cinemachine cameras track it.")]
        [SerializeField] Transform cameraTarget;
        [SerializeField] bool lockCursor = true;

        CharacterController controller;
        InputAction move, look, lookStick, sprint, aim, pause;
        LookAngles lookAngles;
        Vector3 horizontalVelocity;
        float verticalVelocity;
        float bodyYaw;

        /// <summary>When set, replaces player input (used by the automated performance run).</summary>
        public ScriptedInput? Scripted { get; set; }

        public bool IsAiming { get; private set; }
        public LookAngles Look => lookAngles;
        public Vector3 Velocity => horizontalVelocity;

        public struct ScriptedInput
        {
            public Vector2 move;
            public Vector2 lookDegreesPerSecond;
            public bool aim;
        }

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            // The default minimum (0.001 m) drops whole frames of movement at high frame rates:
            // the first steps out of a standstill are shorter than that, so starts feel sticky.
            controller.minMoveDistance = 0f;
            bodyYaw = transform.eulerAngles.y;
            lookAngles = new LookAngles(bodyYaw, 10f);

            if (inputActions != null)
            {
                var map = inputActions.FindActionMap("OnFoot", throwIfNotFound: true);
                move = map.FindAction("Move", true);
                look = map.FindAction("Look", true);
                lookStick = map.FindAction("LookStick", true);
                sprint = map.FindAction("Sprint", true);
                aim = map.FindAction("Aim", true);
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
            var settings = config != null ? config.locomotion : LocomotionSettings.Default;
            var lookSettings = config != null ? config.look : LookSettings.Default;
            float aimScale = config != null ? config.aimSensitivityScale : 0.6f;

            Vector2 moveInput, mouseDelta = Vector2.zero, stick = Vector2.zero;
            bool wantsSprint, wantsAim;

            if (Scripted is { } s)
            {
                moveInput = s.move;
                wantsSprint = false;
                wantsAim = s.aim;
                lookAngles = new LookAngles(
                    LookAngles.WrapYaw(lookAngles.Yaw + s.lookDegreesPerSecond.x * dt),
                    Mathf.Clamp(lookAngles.Pitch + s.lookDegreesPerSecond.y * dt, lookSettings.minPitch, lookSettings.maxPitch));
            }
            else
            {
                HandleCursor();
                moveInput = move?.ReadValue<Vector2>() ?? Vector2.zero;
                wantsSprint = sprint?.IsPressed() ?? false;
                wantsAim = aim?.IsPressed() ?? false;
                if (Cursor.lockState == CursorLockMode.Locked || !lockCursor)
                {
                    mouseDelta = look?.ReadValue<Vector2>() ?? Vector2.zero;
                    stick = lookStick?.ReadValue<Vector2>() ?? Vector2.zero;
                }
                lookAngles = lookAngles.Apply(mouseDelta, stick, dt, lookSettings, wantsAim ? aimScale : 1f);
            }

            IsAiming = wantsAim;

            Vector3 desired = Locomotion.DesiredVelocity(moveInput, lookAngles.Yaw, wantsSprint, wantsAim, settings);
            horizontalVelocity = Locomotion.Accelerate(horizontalVelocity, desired, dt, settings);
            bodyYaw = Locomotion.FacingYaw(bodyYaw, horizontalVelocity, wantsAim, lookAngles.Yaw, dt, settings);

            float gravity = config != null ? config.gravity : 20f;
            verticalVelocity = controller.isGrounded ? -2f : verticalVelocity - gravity * dt;

            controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * dt);
            transform.rotation = Quaternion.Euler(0f, bodyYaw, 0f);

            if (cameraTarget != null)
                cameraTarget.rotation = lookAngles.Rotation;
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

        /// <summary>Moves the walker to a standstill at a position, facing and looking along a yaw.</summary>
        public void Teleport(Vector3 position, float yaw)
        {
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
            if (cameraTarget != null)
                cameraTarget.rotation = lookAngles.Rotation;
        }
    }
}
