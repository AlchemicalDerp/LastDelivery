using LastDelivery.Player;
using Unity.Cinemachine;
using UnityEngine;

namespace LastDelivery.CameraRig
{
    /// <summary>
    /// Switches between the over-the-shoulder follow camera and the closer aim camera, and moves both
    /// to the shoulder Enzo's cover is open on. Both are Cinemachine cameras tracking Enzo's camera
    /// target; the brain blends between them.
    /// </summary>
    public sealed class ThirdPersonCameraRig : MonoBehaviour
    {
        [SerializeField] EnzoController walker;
        [SerializeField] CinemachineCamera followCamera;
        [SerializeField] CinemachineCamera aimCamera;

        const int FollowPriority = 10;
        const int AimActivePriority = 20;
        const int AimIdlePriority = 0;

        CinemachineThirdPersonFollow followRig, aimRig;

        public bool AimViewActive => aimCamera != null && aimCamera.Priority.Value > followCamera.Priority.Value;

        void Awake()
        {
            if (followCamera != null)
                followRig = followCamera.GetComponent<CinemachineThirdPersonFollow>();
            if (aimCamera != null)
                aimRig = aimCamera.GetComponent<CinemachineThirdPersonFollow>();
        }

        void LateUpdate()
        {
            if (walker == null || followCamera == null || aimCamera == null)
                return;

            followCamera.Priority = FollowPriority;
            aimCamera.Priority = walker.IsAiming ? AimActivePriority : AimIdlePriority;
            if (followRig != null)
                followRig.CameraSide = walker.ShoulderSide;
            if (aimRig != null)
                aimRig.CameraSide = walker.ShoulderSide;
        }
    }
}
