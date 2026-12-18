using System;
using LastDelivery.Combat;
using LastDelivery.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastDelivery.Vehicles
{
    /// <summary>
    /// Enzo getting into a car, driving it and getting out. On foot it watches for a door within reach
    /// and offers "[F] Get in"; at the wheel it turns the Vehicle action map into
    /// <see cref="VehicleInput"/>. Getting out at speed brakes to a crawl first: Enzo doesn't dive
    /// out of moving cars.
    /// </summary>
    [RequireComponent(typeof(EnzoController))]
    [DefaultExecutionOrder(10)]
    public sealed class PlayerDriver : MonoBehaviour
    {
        [SerializeField] InputActionAsset inputActions;
        [SerializeField] float reach = 2.2f;
        [SerializeField] float exitSpeed = 2f;
        [SerializeField] float keyboardSteerRate = 3.2f;

        EnzoController enzo;
        PlayerCombat combat;
        CharacterController characterController;
        Renderer[] renderers;
        Collider[] colliders;
        bool[] colliderWasOn;
        InputAction enter, throttle, brake, steer, handbrake, horn, exit;
        float steerValue;
        float enteredAt = -10f;
        float exitedAt = -10f;
        float blockedUntil = -10f;
        bool exitRequested;
        static readonly Collider[] Overlaps = new Collider[8];

        public VehicleController Vehicle { get; private set; }
        public bool IsDriving => Vehicle != null;
        /// <summary>The car whose door Enzo is standing at, if any.</summary>
        public VehicleController Nearby { get; private set; }
        public bool ExitPending => exitRequested;
        /// <summary>What the key would do now, for the HUD (null for nothing).</summary>
        public string Prompt { get; private set; }
        public EnzoController Enzo => enzo;

        public event Action<VehicleController> Entered;
        public event Action<VehicleController> Exited;

        void Awake()
        {
            enzo = GetComponent<EnzoController>();
            combat = GetComponent<PlayerCombat>();
            characterController = GetComponent<CharacterController>();
            renderers = GetComponentsInChildren<Renderer>(true);
            colliders = GetComponentsInChildren<Collider>(true);
            if (inputActions != null)
            {
                enter = inputActions.FindAction("OnFoot/EnterVehicle", true);
                var map = inputActions.FindActionMap("Vehicle", true);
                throttle = map.FindAction("Throttle", true);
                brake = map.FindAction("Brake", true);
                steer = map.FindAction("Steer", true);
                handbrake = map.FindAction("Handbrake", true);
                horn = map.FindAction("Horn", true);
                exit = map.FindAction("ExitVehicle", true);
            }
        }

        void OnDisable()
        {
            if (Vehicle != null)
                inputActions?.FindActionMap("Vehicle")?.Disable();
        }

        void Update()
        {
            if (Vehicle == null)
                UpdateOnFoot();
            else
                UpdateDriving(Time.deltaTime);
        }

        void LateUpdate()
        {
            // Ride along in the seat. Enzo isn't parented to the car: his colliders would join its body.
            if (Vehicle != null && Vehicle.DriverSeat != null)
                transform.SetPositionAndRotation(Vehicle.DriverSeat.position, Quaternion.Euler(0f, Vehicle.transform.eulerAngles.y, 0f));
        }

        // ------------------------------------------------------------------ On foot

        void UpdateOnFoot()
        {
            Nearby = null;
            Prompt = null;
            if (enzo.State != EnzoState.Free)
                return;
            Nearby = FindDoor();
            if (Nearby == null)
                return;
            Prompt = Nearby.HasDriver ? null : "Get in";
            if (enter != null && enter.WasPressedThisFrame() && Time.time - exitedAt > 0.4f)
                TryEnter(Nearby);
        }

        VehicleController FindDoor()
        {
            VehicleController best = null;
            float bestDistance = reach;
            foreach (var v in VehicleController.All)
            {
                if (v == null || v.HasDriver)
                    continue;
                float d = Mathf.Min(DoorDistance(v.DriverDoor), DoorDistance(v.PassengerDoor));
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = v;
                }
            }
            return best;
        }

        float DoorDistance(Transform door)
        {
            if (door == null)
                return float.PositiveInfinity;
            Vector3 offset = door.position - transform.position;
            offset.y = 0f;
            return offset.magnitude;
        }

        /// <summary>Gets in and takes the wheel. Also used by tests and scripted runs.</summary>
        public bool TryEnter(VehicleController vehicle)
        {
            if (vehicle == null || Vehicle != null || enzo.State != EnzoState.Free || !vehicle.TakeWheel(this))
                return false;
            Vehicle = vehicle;
            enteredAt = Time.time;
            exitRequested = false;
            steerValue = 0f;
            Nearby = null;
            Prompt = null;
            combat?.Holster();
            if (combat != null)
                combat.enabled = false;
            enzo.enabled = false;
            characterController.enabled = false;
            SetPresent(false);
            inputActions?.FindActionMap("Vehicle")?.Enable();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            Entered?.Invoke(vehicle);
            return true;
        }

        void SetPresent(bool present)
        {
            foreach (var r in renderers)
                if (r != null)
                    r.enabled = present;
            // Put back what was on before: Enzo's ragdoll colliders stay off until he dies.
            if (!present)
            {
                colliderWasOn = new bool[colliders.Length];
                for (int i = 0; i < colliders.Length; i++)
                    colliderWasOn[i] = colliders[i] != null && colliders[i].enabled;
            }
            for (int i = 0; i < colliders.Length; i++)
            {
                var c = colliders[i];
                if (c != null && c != characterController)
                    c.enabled = present ? colliderWasOn == null || colliderWasOn[i] : false;
            }
        }

        // ------------------------------------------------------------------ Driving

        void UpdateDriving(float dt)
        {
            var v = Vehicle;
            Prompt = Time.time < blockedUntil ? "No room to get out" : null;
            var input = new VehicleInput();
            if (inputActions != null)
            {
                input.forward = throttle.ReadValue<float>();
                input.back = brake.ReadValue<float>();
                input.handbrake = handbrake.IsPressed();
                input.horn = horn.IsPressed();
                // Keys are on or off; ease the wheel over so a tap is a small correction. Sticks pass through.
                float target = Mathf.Clamp(steer.ReadValue<float>(), -1f, 1f);
                bool keyboard = steer.activeControl?.device is Keyboard;
                steerValue = keyboard ? Mathf.MoveTowards(steerValue, target, keyboardSteerRate * dt) : target;
                input.steer = steerValue;
                if (exit.WasPressedThisFrame() && Time.time - enteredAt > 0.4f)
                    exitRequested = !exitRequested || Mathf.Abs(v.ForwardSpeed) < exitSpeed;
            }

            if (exitRequested)
            {
                // Stop first, then get out.
                // In reverse the pedals swap: W is the brake.
                bool reversing = v.Gear < 0;
                input.forward = reversing ? 1f : 0f;
                input.back = reversing ? 0f : 1f;
                Prompt = "Stopping to get out";
                if (Mathf.Abs(v.ForwardSpeed) < exitSpeed && TryExit())
                    return;
            }
            v.Input = input;
        }

        /// <summary>Asks to get out: now if slow enough, otherwise after braking to a stop.</summary>
        public void RequestExit() => exitRequested = true;

        /// <summary>Gets out at the driver's door, or the passenger's if that side is blocked.</summary>
        public bool TryExit()
        {
            var v = Vehicle;
            if (v == null)
                return false;
            if (!FindExit(v, out Vector3 position))
            {
                exitRequested = false;
                blockedUntil = Time.time + 2f;
                return false;
            }
            exitRequested = false;
            inputActions?.FindActionMap("Vehicle")?.Disable();
            v.LeaveWheel(this);
            Vehicle = null;
            exitedAt = Time.time;
            SetPresent(true);
            float yaw = Quaternion.LookRotation(Vector3.ProjectOnPlane(position - v.transform.position, Vector3.up)).eulerAngles.y;
            enzo.enabled = true;
            if (combat != null)
                combat.enabled = true;
            enzo.Teleport(position, yaw);
            enzo.SetLook(v.transform.eulerAngles.y, 8f);
            Exited?.Invoke(v);
            return true;
        }

        bool FindExit(VehicleController v, out Vector3 position)
        {
            foreach (var door in new[] { v.DriverDoor, v.PassengerDoor })
            {
                if (door == null)
                    continue;
                Vector3 p = door.position;
                p.y = Mathf.Max(p.y, v.transform.position.y);
                if (Fits(p, v))
                {
                    position = p;
                    return true;
                }
            }
            position = default;
            return false;
        }

        bool Fits(Vector3 foot, VehicleController v)
        {
            float radius = characterController.radius;
            float height = characterController.height;
            Vector3 bottom = foot + Vector3.up * (radius + 0.25f);
            Vector3 top = foot + Vector3.up * (height - radius);
            int mask = (1 << Gunfire.DefaultLayer) | (1 << Gunfire.EnvironmentLayer) | (1 << VehicleController.VehiclesLayer);
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, Overlaps, mask, QueryTriggerInteraction.Ignore);
            // Brushing our own car's body is fine (the capsule may touch the running board).
            for (int i = 0; i < count; i++)
                if (Overlaps[i].attachedRigidbody != v.Body)
                    return false;
            return true;
        }
    }
}
