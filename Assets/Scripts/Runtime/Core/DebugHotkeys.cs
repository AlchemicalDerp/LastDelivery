using LastDelivery.Diagnostics;
using LastDelivery.Rendering;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastDelivery.Core
{
    /// <summary>
    /// Development hotkeys from the input map's Debug actions: F9 cycles the quality preset,
    /// F8 toggles the noir grade, F3 toggles the frame-time overlay.
    /// </summary>
    public sealed class DebugHotkeys : MonoBehaviour
    {
        [SerializeField] InputActionAsset inputActions;
        [SerializeField] NoirGradeToggle noirGrade;
        [SerializeField] FrameTimeProbe frameTimeProbe;

        InputAction cycleQuality, toggleNoir, toggleStats;

        void Awake()
        {
            if (inputActions == null)
                return;
            var map = inputActions.FindActionMap("Debug", throwIfNotFound: true);
            cycleQuality = map.FindAction("CycleQuality", true);
            toggleNoir = map.FindAction("ToggleNoirGrade", true);
            toggleStats = map.FindAction("ToggleFrameStats", true);
        }

        void OnEnable() => inputActions?.FindActionMap("Debug")?.Enable();
        void OnDisable() => inputActions?.FindActionMap("Debug")?.Disable();

        void Update()
        {
            if (cycleQuality != null && cycleQuality.WasPressedThisFrame())
                QualityPresets.TryApply(QualityPresets.Next(QualityPresets.Current));
            if (toggleNoir != null && toggleNoir.WasPressedThisFrame() && noirGrade != null)
                noirGrade.Enabled = !noirGrade.Enabled;
            if (toggleStats != null && toggleStats.WasPressedThisFrame() && frameTimeProbe != null)
                frameTimeProbe.ShowOverlay = !frameTimeProbe.ShowOverlay;
        }
    }
}
