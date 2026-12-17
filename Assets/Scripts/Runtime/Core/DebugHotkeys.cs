using LastDelivery.Diagnostics;
using LastDelivery.Rendering;
using LastDelivery.Weather;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastDelivery.Core
{
    /// <summary>
    /// Development hotkeys from the input map's Debug actions: F9 cycles the quality preset,
    /// F8 toggles the noir grade, F3 toggles the frame-time overlay, F7 turns the rain on and off,
    /// F5 restarts the scene and F10 opens the next test scene. (F4, the driving telemetry, belongs to
    /// the vehicle HUD.)
    /// </summary>
    public sealed class DebugHotkeys : MonoBehaviour
    {
        [SerializeField] InputActionAsset inputActions;
        [SerializeField] NoirGradeToggle noirGrade;
        [SerializeField] FrameTimeProbe frameTimeProbe;

        InputAction cycleQuality, toggleNoir, toggleStats, toggleRain, restart, nextScene;
        float rainWhenOn = 1f;

        void Awake()
        {
            if (inputActions == null)
                return;
            var map = inputActions.FindActionMap("Debug", throwIfNotFound: true);
            cycleQuality = map.FindAction("CycleQuality", true);
            toggleNoir = map.FindAction("ToggleNoirGrade", true);
            toggleStats = map.FindAction("ToggleFrameStats", true);
            toggleRain = map.FindAction("ToggleRain", true);
            restart = map.FindAction("RestartScene", true);
            nextScene = map.FindAction("NextScene", true);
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
            if (toggleRain != null && toggleRain.WasPressedThisFrame())
                ToggleRain();
            if (restart != null && restart.WasPressedThisFrame())
                SceneBoot.Restart();
            else if (nextScene != null && nextScene.WasPressedThisFrame())
                SceneBoot.LoadNext();
        }

        void ToggleRain()
        {
            var rain = FindAnyObjectByType<RainController>();
            if (rain == null)
                return;
            if (rain.Intensity > 0.01f)
            {
                rainWhenOn = rain.Intensity;
                rain.Intensity = 0f;
            }
            else
            {
                rain.Intensity = rainWhenOn;
            }
        }
    }
}
