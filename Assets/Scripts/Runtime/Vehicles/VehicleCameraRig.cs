using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastDelivery.Vehicles
{
    /// <summary>
    /// The chase camera while Enzo drives: behind and above the car, swinging round after it with a
    /// little lag so the body's lean and pitch read against the street. The mouse or right stick
    /// orbits it; it drifts back behind the car after a couple of seconds. C looks back.
    /// </summary>
    [DefaultExecutionOrder(30)]
    public sealed class VehicleCameraRig : MonoBehaviour
    {
        [SerializeField] PlayerDriver driver;
        [SerializeField] InputActionAsset inputActions;
        [SerializeField] CinemachineCamera chaseCamera;
        [Tooltip("The point the camera tracks; this rig moves it.")]
        [SerializeField] Transform target;
        [SerializeField] float height = 1.35f;
        [SerializeField] float pitch = 9f;
        [SerializeField] float headingLag = 0.22f;
        [SerializeField] float recenterDelay = 2f;
        [SerializeField] float recenterRate = 90f;
        [SerializeField] float mouseDegreesPerPixel = 0.12f;
        [SerializeField] float stickDegreesPerSecond = 160f;
        [SerializeField] float baseFov = 55f;
        [SerializeField] float fastFov = 64f;

        const int ActivePriority = 30;
        InputAction look, lookStick, lookBehind;
        float yaw;
        float orbitYaw, orbitPitch;
        float lastOrbitInput = -10f;
        VehicleController following;

        public float OrbitYaw => orbitYaw;
        public bool Active => following != null;

        public void Configure(PlayerDriver playerDriver, InputActionAsset actions, CinemachineCamera cam, Transform trackingTarget)
        {
            driver = playerDriver;
            inputActions = actions;
            chaseCamera = cam;
            target = trackingTarget;
        }

        void Awake()
        {
            if (inputActions != null)
            {
                look = inputActions.FindAction("Vehicle/Look", true);
                lookStick = inputActions.FindAction("Vehicle/LookStick", true);
                lookBehind = inputActions.FindAction("Vehicle/LookBehind", true);
            }
            if (chaseCamera != null)
                chaseCamera.Priority = 0;
        }

        void Update()
        {
            var v = driver != null ? driver.Vehicle : null;
            if (v != following)
            {
                following = v;
                if (v != null)
                    Snap(v);
            }
            if (chaseCamera != null)
                chaseCamera.Priority = v != null ? ActivePriority : 0;
            if (v == null || target == null)
                return;

            float dt = Time.deltaTime;
            float heading = v.transform.eulerAngles.y;
            yaw = Mathf.LerpAngle(yaw, heading, 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, headingLag)));

            Vector2 delta = Vector2.zero;
            if (look != null)
                delta = look.ReadValue<Vector2>() * mouseDegreesPerPixel + lookStick.ReadValue<Vector2>() * stickDegreesPerSecond * dt;
            if (delta.sqrMagnitude > 0.0001f)
            {
                orbitYaw = Mathf.Repeat(orbitYaw + delta.x + 180f, 360f) - 180f;
                orbitPitch = Mathf.Clamp(orbitPitch - delta.y, -15f, 35f);
                lastOrbitInput = Time.time;
            }
            else if (Time.time - lastOrbitInput > recenterDelay)
            {
                orbitYaw = Mathf.MoveTowardsAngle(orbitYaw, 0f, recenterRate * dt);
                orbitPitch = Mathf.MoveTowards(orbitPitch, 0f, recenterRate * 0.5f * dt);
            }

            float behind = lookBehind != null && lookBehind.IsPressed() ? 180f : 0f;
            target.SetPositionAndRotation(v.transform.position + Vector3.up * height,
                Quaternion.Euler(pitch + orbitPitch, yaw + orbitYaw + behind, 0f));

            if (chaseCamera != null)
            {
                var lens = chaseCamera.Lens;
                lens.FieldOfView = Mathf.Lerp(baseFov, fastFov, Mathf.InverseLerp(10f, 30f, Mathf.Abs(v.ForwardSpeed)));
                chaseCamera.Lens = lens;
            }
        }

        void Snap(VehicleController v)
        {
            yaw = v.transform.eulerAngles.y;
            orbitYaw = 0f;
            orbitPitch = 0f;
            if (target != null)
                target.SetPositionAndRotation(v.transform.position + Vector3.up * height, Quaternion.Euler(pitch, yaw, 0f));
        }
    }
}
