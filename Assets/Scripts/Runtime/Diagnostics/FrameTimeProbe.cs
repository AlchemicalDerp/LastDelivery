using LastDelivery.Core;
using UnityEngine;

namespace LastDelivery.Diagnostics
{
    /// <summary>
    /// Measures CPU frame time and, where the platform reports it, GPU frame time.
    /// F3 shows an overlay. The design doc asks for a frame-time check after every milestone,
    /// on both presets; <see cref="PerfRun"/> uses this to write those numbers to a file.
    /// </summary>
    public sealed class FrameTimeProbe : MonoBehaviour
    {
        [SerializeField] int windowFrames = 600;
        [SerializeField] bool showOverlay;

        readonly FrameTiming[] timings = new FrameTiming[1];
        GUIStyle style;

        public FrameStats Cpu { get; private set; }
        public FrameStats Gpu { get; private set; }
        public FrameStats CpuMainThread { get; private set; }

        public bool ShowOverlay
        {
            get => showOverlay;
            set => showOverlay = value;
        }

        void Awake()
        {
            Cpu = new FrameStats(windowFrames);
            Gpu = new FrameStats(windowFrames);
            CpuMainThread = new FrameStats(windowFrames);
        }

        public void ResetStats()
        {
            Cpu.Clear();
            Gpu.Clear();
            CpuMainThread.Clear();
        }

        void Update()
        {
            Cpu.Add(Time.unscaledDeltaTime * 1000f);

            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timings) > 0)
            {
                if (timings[0].gpuFrameTime > 0)
                    Gpu.Add((float)timings[0].gpuFrameTime);
                if (timings[0].cpuMainThreadFrameTime > 0)
                    CpuMainThread.Add((float)timings[0].cpuMainThreadFrameTime);
            }
        }

        void OnGUI()
        {
            if (!showOverlay)
                return;
            style ??= new GUIStyle(GUI.skin.label) { fontSize = 16, richText = true };
            float mean = Cpu.Mean;
            string gpu = Gpu.Count > 0 ? $"{Gpu.Mean:0.0} ms" : "n/a";
            string text =
                $"<b>{(mean > 0 ? 1000f / mean : 0):0} fps</b>  frame {mean:0.0} ms  p95 {Cpu.Percentile(95):0.0} ms\n" +
                $"GPU {gpu}  ·  {QualityPresets.Current}  ·  {Screen.width}x{Screen.height}";
            GUI.Label(new Rect(12, 12, 700, 60), text, style);
        }
    }
}
