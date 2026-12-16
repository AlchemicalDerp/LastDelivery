using LastDelivery.Player;
using Unity.Cinemachine;
using UnityEngine;

namespace LastDelivery.CameraRig
{
    /// <summary>
    /// Switches between the over-the-shoulder follow camera and the closer aim camera.
    /// Both are Cinemachine cameras tracking the walker's camera target; the brain blends between them.
    /// </summary>
    public sealed class ThirdPersonCameraRig : MonoBehaviour
    {
        [SerializeField] PlaceholderWalker walker;
        [SerializeField] CinemachineCamera followCamera;
        [SerializeField] CinemachineCamera aimCamera;

        const int FollowPriority = 10;
        const int AimActivePriority = 20;
        const int AimIdlePriority = 0;

        public bool AimViewActive => aimCamera != null && aimCamera.Priority.Value > followCamera.Priority.Value;

        void LateUpdate()
        {
            if (walker == null || followCamera == null || aimCamera == null)
                return;

            followCamera.Priority = FollowPriority;
            aimCamera.Priority = walker.IsAiming ? AimActivePriority : AimIdlePriority;
        }
    }
}
