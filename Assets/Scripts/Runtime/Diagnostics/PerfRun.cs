using System;
using System.Collections;
using System.IO;
using LastDelivery.Combat;
using LastDelivery.Core;
using LastDelivery.Player;
using LastDelivery.Vehicles;
using UnityEngine;

namespace LastDelivery.Diagnostics
{
    /// <summary>
    /// Automated performance run for a built player. Started from the command line (see
    /// <see cref="PerfRunArgs"/>), it applies a quality preset, then either walks Enzo down the street
    /// with a slow camera sweep or, in a combat scene, holds him in a fight that never ends (everyone
    /// invulnerable) while he shoots, or, on the vehicle track, puts him at the wheel of a car that
    /// laps a route on autopilot. It records frame times with vsync off, saves screenshots and a
    /// JSON summary, then quits. Does nothing in a normal launch.
    /// </summary>
    public sealed class PerfRun : MonoBehaviour
    {
        [SerializeField] FrameTimeProbe probe;
        [SerializeField] EnzoController walker;
        [Tooltip("Combat scene: start the fight, make everyone invulnerable, shoot instead of walking.")]
        [SerializeField] bool combat;
        [Tooltip("Where the walker is moved before the run. Leave empty to start from its spawn.")]
        [SerializeField] Transform startPoint;
        [Tooltip("Forward input during the run (0-1). Keeps the walk inside the test street.")]
        [SerializeField] float walkInput = 0.55f;
        [Tooltip("Amplitude of the left-right camera sweep in degrees.")]
        [SerializeField] float sweepDegrees = 30f;
        [Tooltip("Combat scene: the view pitch held through the run, so recoil doesn't walk it into the ceiling.")]
        [SerializeField] float combatPitch = 4f;
        [Tooltip("Driving scene: Enzo gets into this car and it laps the route below on autopilot.")]
        [SerializeField] VehicleController car;
        [SerializeField] Vector3[] route;
        [Tooltip("m/s at each route point (one value for all).")]
        [SerializeField] float[] routeSpeeds = { 16f };

        bool Driving => car != null && route != null && route.Length >= 2;

        [Serializable]
        public struct Result
        {
            public string scene;
            public string quality;
            public string gpu;
            public string graphicsApi;
            public string cpu;
            public int width;
            public int height;
            public float seconds;
            public int frames;
            public float meanMs;
            public float p50Ms;
            public float p95Ms;
            public float p99Ms;
            public float maxMs;
            public float meanFps;
            public float onePercentLowFps;
            public float gpuMeanMs;
            public float gpuP95Ms;
            public float cpuMainThreadMeanMs;
        }

        void Start()
        {
            var args = PerfRunArgs.Parse(Environment.GetCommandLineArgs());
            if (!args.Enabled || probe == null || SceneBoot.IsSwitching)
            {
                enabled = false;
                return;
            }
            StartCoroutine(Run(args));
        }

        IEnumerator Run(PerfRunArgs args)
        {
            if (!string.IsNullOrEmpty(args.Quality) && !QualityPresets.TryApply(args.Quality))
                Debug.LogError($"[PerfRun] Unknown quality preset '{args.Quality}'.");

            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;

            if (walker != null && startPoint != null)
            {
                // Let the scene run one frame first so the walker's controller exists in physics.
                yield return null;
                walker.Teleport(startPoint.position, startPoint.eulerAngles.y);
                Debug.Log($"[PerfRun] Walker moved to start point {startPoint.position}.");
            }
            if (Driving)
                StartDriving();
            moveYaw = startPoint != null ? startPoint.eulerAngles.y : walker != null ? walker.transform.eulerAngles.y : 0f;

            if (combat)
            {
                foreach (var d in FindObjectsByType<Damageable>(FindObjectsInactive.Include))
                    d.Invulnerable = true;
                if (walker != null)
                {
                    walker.SetLook(moveYaw, combatPitch);
                    gunner = walker.GetComponent<PlayerCombat>();
                    if (gunner != null)
                        foreach (var weapon in gunner.Carried)
                            weapon.InfiniteReserve = true;
                }
                var director = FindAnyObjectByType<Game.CombatRoomDirector>();
                if (director != null)
                    director.BeginForPerfRun();
                Debug.Log("[PerfRun] Combat run: everyone invulnerable, fight started.");
            }

            float start = Time.unscaledTime;
            if (walker != null && !Driving)
                walker.Scripted = ScriptedAt(0f);

            while (Time.unscaledTime - start < args.WarmupSeconds)
            {
                if (walker != null && !Driving)
                    walker.Scripted = ScriptedAt(Time.unscaledTime - start);
                yield return null;
            }

            if (walker != null)
                Debug.Log($"[PerfRun] Warm-up done; walker at {walker.transform.position}.");
            probe.ResetStats();
            int frames = 0;
            float measureStart = Time.unscaledTime;
            var cpu = new FrameStats(Mathf.CeilToInt(args.Seconds * 1000f));
            bool shoot = !string.IsNullOrEmpty(args.ScreenshotPath) && args.MidRunShots > 0;
            int shotsTaken = 0, skipSamples = 0;
            while (Time.unscaledTime - measureStart < args.Seconds)
            {
                float elapsed = Time.unscaledTime - measureStart;
                if (shoot && shotsTaken < args.MidRunShots &&
                    elapsed >= args.Seconds * (shotsTaken + 1) / (args.MidRunShots + 1))
                {
                    shotsTaken++;
                    ScreenCapture.CaptureScreenshot(ShotPath(args.ScreenshotPath, shotsTaken));
                    skipSamples = 3; // the capture's readback stalls a frame or two; keep it out of the stats
                }
                if (walker != null && !Driving)
                    walker.Scripted = ScriptedAt(Time.unscaledTime - start);
                yield return null;
                if (skipSamples > 0)
                {
                    skipSamples--;
                    continue;
                }
                cpu.Add(Time.unscaledDeltaTime * 1000f);
                frames++;
            }

            if (walker != null)
            {
                walker.Scripted = new EnzoController.ScriptedInput();
                Debug.Log($"[PerfRun] Measured run done; walker at {walker.transform.position}.");
            }

            if (!string.IsNullOrEmpty(args.ScreenshotPath))
            {
                ScreenCapture.CaptureScreenshot(args.ScreenshotPath);
                for (int i = 0; i < 3; i++)
                    yield return null;
            }

            var result = new Result
            {
                scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name,
                quality = QualityPresets.Current,
                gpu = SystemInfo.graphicsDeviceName,
                graphicsApi = SystemInfo.graphicsDeviceType.ToString(),
                cpu = SystemInfo.processorType,
                width = Screen.width,
                height = Screen.height,
                seconds = args.Seconds,
                frames = frames,
                meanMs = cpu.Mean,
                p50Ms = cpu.Percentile(50),
                p95Ms = cpu.Percentile(95),
                p99Ms = cpu.Percentile(99),
                maxMs = cpu.Max,
                meanFps = cpu.Mean > 0 ? 1000f / cpu.Mean : 0f,
                onePercentLowFps = cpu.Percentile(99) > 0 ? 1000f / cpu.Percentile(99) : 0f,
                gpuMeanMs = probe.Gpu.Mean,
                gpuP95Ms = probe.Gpu.Percentile(95),
                cpuMainThreadMeanMs = probe.CpuMainThread.Mean,
            };

            string json = JsonUtility.ToJson(result, prettyPrint: true);
            Debug.Log($"[PerfRun] {json}");
            if (!string.IsNullOrEmpty(args.OutputPath))
            {
                string directory = Path.GetDirectoryName(Path.GetFullPath(args.OutputPath));
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);
                File.WriteAllText(args.OutputPath, json);
            }

            Application.Quit();
        }

        void StartDriving()
        {
            Vector3 heading = route[1] - route[0];
            car.Teleport(route[0] + Vector3.up * 0.3f, Quaternion.LookRotation(new Vector3(heading.x, 0f, heading.z)).eulerAngles.y);
            var driver = walker != null ? walker.GetComponent<PlayerDriver>() : null;
            if (driver == null || !driver.TryEnter(car))
                Debug.LogError("[PerfRun] Couldn't put Enzo in the car; the car drives itself.");
            var pilot = car.GetComponent<VehicleAutopilot>();
            if (pilot == null)
                pilot = car.gameObject.AddComponent<VehicleAutopilot>();
            pilot.SetRoute(route, routeSpeeds, true);
            // The worst case for the frame rate: rain, spray and wet reflections.
            var rain = FindAnyObjectByType<Weather.RainController>();
            if (rain != null)
                rain.Intensity = 1f;
            Debug.Log($"[PerfRun] Driving run: {route.Length} points, rain on.");
        }

        /// <summary>"shot.png" and 2 gives "shot-2.png".</summary>
        public static string ShotPath(string basePath, int index) =>
            Path.Combine(Path.GetDirectoryName(basePath) ?? "",
                $"{Path.GetFileNameWithoutExtension(basePath)}-{index}{Path.GetExtension(basePath)}");

        float moveYaw;
        float nextShot;
        PlayerCombat gunner;

        EnzoController.ScriptedInput ScriptedAt(float t)
        {
            // Derivative of sweepDegrees * sin(0.4 t): a slow left-right look.
            var look = new Vector2(sweepDegrees * 0.4f * Mathf.Cos(0.4f * t), 0f);
            if (!combat)
                return new EnzoController.ScriptedInput
                {
                    // Relative to the start direction, not the swaying camera, so the route stays straight.
                    move = new Vector2(0f, walkInput), moveYaw = moveYaw, lookDegreesPerSecond = look,
                };
            // Combat: sidestep slowly, aim, and fire a shot every half second in 3-second bursts,
            // reloading when empty. A player pulls the view back down after recoil; do the same by
            // steering the pitch back to where it started.
            bool press = t % 4f > 1f && t >= nextShot;
            if (press)
                nextShot = t + 0.5f;
            var weapon = gunner != null ? gunner.Current : null;
            bool reload = weapon != null && weapon.IsEmpty && !weapon.IsReloading;
            bool reloading = weapon != null && weapon.IsReloading;
            if (walker != null)
                look.y = Mathf.Clamp((combatPitch - walker.Look.Pitch) * 4f, -60f, 60f);
            return new EnzoController.ScriptedInput
            {
                move = new Vector2(0.4f * Mathf.Sin(0.5f * t), 0f), moveYaw = moveYaw, lookDegreesPerSecond = look,
                aim = true, firePressed = press && !reload && !reloading, reloadPressed = reload,
            };
        }
    }
}
