using System.Text;
using LastDelivery.Weather;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastDelivery.Vehicles
{
    /// <summary>
    /// Placeholder driving HUD in IMGUI: speedometer, gear, a tachometer bar, brake heat, what's broken,
    /// and the get-in prompt on foot. F4 opens the telemetry the test track is judged by: body roll
    /// and pitch, g, drum temperature and effectiveness, each tyre's grip, and a log of hard stops.
    /// The period dashboard replaces it in Milestone 7.
    /// </summary>
    [DefaultExecutionOrder(40)]
    public sealed class VehicleHud : MonoBehaviour
    {
        [SerializeField] PlayerDriver driver;
        [SerializeField] InputActionAsset inputActions;
        [SerializeField] bool showControls = true;
        [SerializeField] bool showTelemetry;

        static readonly string[] WheelNames = { "FL", "FR", "RL", "RR" };
        static readonly string[] WheelLongNames = { "front left", "front right", "rear left", "rear right" };

        InputAction toggleTelemetry;
        readonly BrakeTestLog stops = new BrakeTestLog();
        readonly StringBuilder text = new StringBuilder(1024);
        VehicleController watched;
        GUIStyle label, small, big, mono;
        float lastScale = -1f;
        float maxLateralG, maxRoll, maxPitch;

        public BrakeTestLog Stops => stops;
        public bool ShowTelemetry { get => showTelemetry; set => showTelemetry = value; }
        public float MaxLateralG => maxLateralG;
        public float MaxRoll => maxRoll;
        /// <summary>The car the telemetry follows: the one being driven, else the last one driven.</summary>
        public VehicleController Watched => watched;

        public void Configure(PlayerDriver playerDriver, InputActionAsset actions)
        {
            driver = playerDriver;
            inputActions = actions;
        }

        void Awake()
        {
            if (inputActions != null)
                toggleTelemetry = inputActions.FindAction("Debug/ToggleTelemetry", true);
        }

        void Update()
        {
            if (toggleTelemetry != null && toggleTelemetry.WasPressedThisFrame())
                showTelemetry = !showTelemetry;
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
                showControls = !showControls;
            if (driver != null && driver.Vehicle != null && driver.Vehicle != watched)
            {
                watched = driver.Vehicle;
                ResetPeaks();
            }
            if (watched == null && VehicleController.All.Count > 0)
                watched = VehicleController.All[0];
        }

        /// <summary>Follow a particular car (automated runs, tests).</summary>
        public void Watch(VehicleController vehicle)
        {
            watched = vehicle;
            ResetPeaks();
        }

        public void ResetPeaks()
        {
            maxLateralG = maxRoll = maxPitch = 0f;
            stops.Clear();
        }

        void FixedUpdate()
        {
            var v = watched;
            if (v == null)
                return;
            maxLateralG = Mathf.Max(maxLateralG, Mathf.Abs(v.LateralG));
            maxRoll = Mathf.Max(maxRoll, Mathf.Abs(v.BodyRoll));
            maxPitch = Mathf.Max(maxPitch, Mathf.Abs(v.BodyPitch));
            float wet = 0f;
            bool locked = false;
            var surface = SurfaceKind.Asphalt;
            for (int i = 0; i < v.WheelCount; i++)
            {
                var w = v.GetWheel(i);
                wet = Mathf.Max(wet, w.wetness);
                locked |= w.locked;
                if (i == 0)
                    surface = w.surface;
            }
            stops.Step(v.transform.position, v.ForwardSpeed, v.Brake, v.BrakeTemperature, wet, surface, locked);
        }

        // ------------------------------------------------------------------ Drawing

        void Styles(float scale)
        {
            if (Mathf.Approximately(scale, lastScale))
                return;
            lastScale = scale;
            label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(20 * scale), fontStyle = FontStyle.Bold };
            label.normal.textColor = new Color(0.92f, 0.88f, 0.8f);
            small = new GUIStyle(label) { fontSize = Mathf.RoundToInt(14 * scale), fontStyle = FontStyle.Normal };
            big = new GUIStyle(label) { fontSize = Mathf.RoundToInt(44 * scale), alignment = TextAnchor.LowerRight };
            mono = new GUIStyle(small) { font = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Courier New", "DejaVu Sans Mono" }, Mathf.RoundToInt(14 * scale)) };
        }

        void OnGUI()
        {
            float s = Screen.height / 1080f;
            Styles(s);
            if (driver != null && !driver.IsDriving && !string.IsNullOrEmpty(driver.Prompt))
                GUI.Label(new Rect(Screen.width * 0.5f + 40 * s, Screen.height * 0.5f + 40 * s, 400 * s, 26 * s),
                    $"[F] {driver.Prompt}", label);
            if (driver != null && driver.Vehicle != null)
                DrawDashboard(driver.Vehicle, s);
            if (showTelemetry && watched != null)
                DrawTelemetry(watched, s);
            if (showControls)
                DrawControls(s);
        }

        void DrawDashboard(VehicleController v, float s)
        {
            float right = Screen.width - 40 * s;
            float bottom = Screen.height - 40 * s;
            GUI.Label(new Rect(right - 300 * s, bottom - 60 * s, 300 * s, 56 * s), $"{v.SpeedMph:0} mph", big);
            string gear = v.Gear < 0 ? "R" : v.Gear == 0 ? "N" : v.Gear.ToString();
            GUI.Label(new Rect(right - 300 * s, bottom - 92 * s, 300 * s, 28 * s), $"Gear {gear}{(v.IsShifting ? "  shifting" : "")}", label);

            // Tachometer.
            var tach = new Rect(right - 300 * s, bottom - 104 * s, 300 * s, 8 * s);
            Fill(tach, new Color(0f, 0f, 0f, 0.6f));
            float redline = v.Spec.engine.redlineRpm;
            float rpmFraction = Mathf.Clamp01(v.Rpm / (redline * 1.05f));
            Fill(new Rect(tach.x, tach.y, tach.width * rpmFraction, tach.height),
                v.Rpm > redline * 0.95f ? new Color(0.85f, 0.2f, 0.1f) : new Color(0.85f, 0.8f, 0.7f));

            // Brakes.
            var bar = new Rect(right - 300 * s, bottom - 142 * s, 300 * s, 8 * s);
            Fill(bar, new Color(0f, 0f, 0f, 0.6f));
            var b = v.Spec.brakes;
            float heat = Mathf.InverseLerp(b.ambientTemperature, b.fadeEnd, v.BrakeTemperature);
            Color heatColor = Color.Lerp(new Color(0.55f, 0.6f, 0.65f), new Color(0.9f, 0.25f, 0.08f), heat);
            Fill(new Rect(bar.x, bar.y, bar.width * heat, bar.height), heatColor);
            Fill(new Rect(bar.x + bar.width * Mathf.InverseLerp(b.ambientTemperature, b.fadeEnd, b.fadeStart) - 1f,
                bar.y - 3 * s, 2f, bar.height + 6 * s), new Color(1f, 1f, 1f, 0.7f));
            GUI.Label(new Rect(bar.x, bar.y - 24 * s, 300 * s, 22 * s), "Brakes: " + DrumBrakes.Describe(b, v.BrakeTemperature), small);

            // What's wrong with it.
            text.Clear();
            if (v.Damage != null)
            {
                var d = v.Damage.State;
                if (d.EngineDead)
                    text.AppendLine("Engine dead");
                else if (d.EngineFraction < 0.35f)
                    text.AppendLine("Engine failing");
                else if (d.EngineFraction < 0.7f)
                    text.AppendLine("Engine missing");
                if (d.IsOverheating)
                    text.AppendLine("Overheating");
                else if (d.IsLeaking)
                    text.AppendLine("Radiator leaking");
                for (int i = 0; i < 4; i++)
                    if (d.IsFlat(i))
                        text.AppendLine($"Flat tire, {WheelLongNames[i]}");
            }
            if (!string.IsNullOrEmpty(driver.Prompt))
                text.AppendLine(driver.Prompt);
            if (text.Length > 0)
                GUI.Label(new Rect(right - 300 * s, bottom - 260 * s, 300 * s, 110 * s), text.ToString(), small);
        }

        void DrawTelemetry(VehicleController v, float s)
        {
            text.Clear();
            text.AppendLine(v.Definition != null ? v.Definition.DisplayName : v.name);
            text.AppendFormat("Speed {0,5:0.0} mph   gear {1}   {2,4:0} rpm\n", v.SpeedMph, v.Gear, v.Rpm);
            text.AppendFormat("Throttle {0:0.00}  brake {1:0.00}  steer {2,5:0.0}°\n", v.Throttle, v.Brake, v.SteerAngle);
            text.AppendFormat("Roll {0,5:0.0}°  (max {1:0.0})   pitch {2,5:0.0}° (max {3:0.0})\n", v.BodyRoll, maxRoll, v.BodyPitch, maxPitch);
            text.AppendFormat("Lateral {0,5:0.00} g (max {1:0.00})  long {2,5:0.00} g\n", v.LateralG, maxLateralG, v.LongitudinalG);
            text.AppendFormat("Rear drift {0,5:0.0}°\n", v.DriftAngle);
            text.AppendFormat("Drums {0,4:0} °C   effectiveness {1:0%}\n", v.BrakeTemperature, v.BrakeEffectiveness);
            text.AppendFormat("Rain {0:0%}\n", WeatherState.Wetness);
            for (int i = 0; i < v.WheelCount; i++)
            {
                var w = v.GetWheel(i);
                if (!w.grounded)
                {
                    text.AppendFormat("{0}  in the air\n", WheelNames[i]);
                    continue;
                }
                string flags = w.locked ? " LOCKED" : w.spinning ? " SPIN" : w.sliding ? " SLIDE" : "";
                text.AppendFormat("{0}  μ {1:0.00}  {2,-12} wet {3:0.0}  load {4,5:0} N  slip {5,5:0.0}°{6}\n",
                    WheelNames[i], w.friction, w.surface, w.wetness, w.load, w.slipAngle * Mathf.Rad2Deg, flags);
            }
            text.AppendLine();
            text.AppendLine("Hard stops (firm brake above 15 mph to a standstill):");
            if (stops.Records.Count == 0)
                text.AppendLine("  none yet");
            for (int i = stops.Records.Count - 1; i >= 0; i--)
            {
                var r = stops.Records[i];
                text.AppendFormat("  {0,4:0} mph  {1,5:0.0} m  drums {2,3:0}→{3,3:0} °C  {4}{5}\n", r.startMph, r.distance,
                    r.startTemperature, r.endTemperature, r.wetness > 0.5f ? "wet " : "dry ", r.surface);
            }
            var box = new Rect(20 * s, 80 * s, 640 * s, 560 * s);
            Fill(box, new Color(0f, 0f, 0f, 0.55f));
            GUI.Label(new Rect(box.x + 10 * s, box.y + 8 * s, box.width - 20 * s, box.height - 16 * s), text.ToString(), mono);
        }

        void DrawControls(float s)
        {
            string controls = driver != null && driver.IsDriving
                ? "W accelerate   S brake / reverse   A D steer   Space handbrake   H horn\nC look back   mouse look   F get out   F4 telemetry   F7 rain   F1 hide"
                : "F get in   WASD walk   F4 telemetry   F7 rain   F5 restart   F1 hide";
            GUI.Label(new Rect(40 * s, Screen.height - 60 * s, 1000 * s, 50 * s), controls, small);
        }

        static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
