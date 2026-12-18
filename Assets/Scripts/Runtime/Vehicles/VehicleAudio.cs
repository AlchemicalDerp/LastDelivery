using UnityEngine;

namespace LastDelivery.Vehicles
{
    /// <summary>
    /// Placeholder car sounds made at runtime: a straight-six burble pitched by the revs and opened up
    /// by the throttle, a tyre squeal for skids, a two-note horn and a crunch for crashes. Real
    /// recordings replace them in Milestone 7.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public sealed class VehicleAudio : MonoBehaviour
    {
        const int SampleRate = 44100;
        /// <summary>The engine loop is made at this speed; the source's pitch scales from it.</summary>
        public const float LoopRpm = 1200f;

        static AudioClip engineClip, skidClip, hornClip, crashClip;

        VehicleController vehicle;
        float lastCrashAt = float.NegativeInfinity;
        AudioSource engine, skid, horn, crash;
        AudioLowPassFilter engineFilter;
        float skidLevel;

        public float EnginePitch => engine != null ? engine.pitch : 0f;
        public bool EnginePlaying => engine != null && engine.isPlaying;

        void Awake()
        {
            vehicle = GetComponent<VehicleController>();
            // Unity's null check, not ??: an unloaded clip compares equal to null but isn't.
            if (engineClip == null)
                engineClip = EngineLoop();
            if (skidClip == null)
                skidClip = SkidLoop();
            if (hornClip == null)
                hornClip = HornLoop();
            if (crashClip == null)
                crashClip = Crash();
            engine = Source("Engine", engineClip, true, 0.6f);
            engineFilter = engine.gameObject.AddComponent<AudioLowPassFilter>();
            skid = Source("Tyres", skidClip, true, 0f);
            horn = Source("Horn", hornClip, true, 0.8f);
            crash = Source("Crash", crashClip, false, 1f);
        }

        AudioSource Source(string label, AudioClip clip, bool loop, float volume)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.6f, label == "Engine" ? 1.6f : 0f);
            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = loop;
            source.volume = volume;
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.minDistance = 4f;
            source.maxDistance = 120f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.dopplerLevel = 0.3f;
            return source;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            bool running = vehicle.EngineRunning;
            if (running && !engine.isPlaying)
                engine.Play();
            else if (!running && engine.isPlaying)
                engine.Stop();
            if (running)
            {
                engine.pitch = Mathf.Clamp(vehicle.Rpm / LoopRpm, 0.35f, 3.6f);
                float throttle = vehicle.Throttle;
                engine.volume = 0.3f + 0.45f * throttle;
                engineFilter.cutoffFrequency = Mathf.Lerp(1400f, 6000f, throttle);
            }

            float target = 0f;
            for (int i = 0; i < vehicle.WheelCount; i++)
            {
                var w = vehicle.GetWheel(i);
                if (!w.grounded)
                    continue;
                float amount = w.locked || w.spinning ? 1f : w.sliding ? 0.7f : 0f;
                // Wet stone hisses rather than squeals.
                amount *= 1f - 0.6f * w.wetness;
                target = Mathf.Max(target, amount * Mathf.Clamp01(Mathf.Abs(w.rollingSpeed) / 6f + 0.3f));
            }
            skidLevel = Mathf.MoveTowards(skidLevel, target, dt * 6f);
            skid.volume = skidLevel * 0.5f;
            if (skidLevel > 0.01f && !skid.isPlaying)
                skid.Play();
            else if (skidLevel <= 0.01f && skid.isPlaying)
                skid.Stop();

            bool honk = vehicle.HornPressed;
            if (honk && !horn.isPlaying)
                horn.Play();
            else if (!honk && horn.isPlaying)
                horn.Stop();
        }

        void OnCollisionEnter(Collision collision)
        {
            float impulse = VehicleDamage.ImpactImpulse(collision, vehicle != null ? vehicle.Body : null);
            if (impulse < 1500f || Time.time - lastCrashAt < 0.15f)
                return;
            lastCrashAt = Time.time;
            crash.pitch = Random.Range(0.85f, 1.1f);
            crash.PlayOneShot(crashClip, Mathf.Clamp01(impulse / 20000f));
        }

        // ------------------------------------------------------------------ Synthesis

        /// <summary>One second of a six at <see cref="LoopRpm"/>: three firings a revolution, slightly uneven.</summary>
        public static AudioClip EngineLoop()
        {
            int count = SampleRate;
            var data = new float[count];
            var random = new System.Random(1946);
            float firing = LoopRpm / 60f * 3f; // 60 Hz
            int period = Mathf.RoundToInt(SampleRate / firing);
            float low = 0f;
            float pulseGain = 1f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                int phase = i % period;
                if (phase == 0)
                    pulseGain = 0.75f + (float)random.NextDouble() * 0.5f;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                low += (noise - low) * 0.15f;
                float pulse = low * Mathf.Exp(-phase / (float)SampleRate / 0.0045f) * pulseGain * 2.2f;
                // Whole-number frequencies so the loop joins cleanly.
                float tone = Mathf.Sin(2f * Mathf.PI * 60f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 30f * t) * 0.25f
                             + Mathf.Sin(2f * Mathf.PI * 120f * t) * 0.15f;
                data[i] = pulse + tone;
            }
            return Clip("Engine_Six", data);
        }

        public static AudioClip SkidLoop()
        {
            int count = SampleRate;
            var data = new float[count];
            var random = new System.Random(7);
            float band = 0f, band2 = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                band += (noise - band) * 0.25f;
                band2 += (band - band2) * 0.25f;
                float squeal = Mathf.Sin(2f * Mathf.PI * (840f * t + 3f * Mathf.Sin(2f * Mathf.PI * 7f * t)));
                data[i] = squeal * 0.45f + (band - band2) * 1.5f;
            }
            return Clip("Tyre_Skid", data);
        }

        public static AudioClip HornLoop()
        {
            int count = SampleRate;
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float a = Saw(340f * t) + Saw(425f * t);
                data[i] = Mathf.Clamp(a * 0.7f, -0.9f, 0.9f);
            }
            return Clip("Horn", data);
        }

        public static AudioClip Crash()
        {
            int count = SampleRate / 2;
            var data = new float[count];
            var random = new System.Random(11);
            float low = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                low += (noise - low) * 0.05f;
                float metal = Mathf.Sin(2f * Mathf.PI * 310f * t) * Mathf.Sin(2f * Mathf.PI * 477f * t) * Mathf.Exp(-t / 0.12f);
                data[i] = noise * Mathf.Exp(-t / 0.03f) * 0.7f + low * Mathf.Exp(-t / 0.15f) * 3f
                          + Mathf.Sin(2f * Mathf.PI * 55f * t) * Mathf.Exp(-t / 0.08f) + metal * 0.4f;
            }
            return Clip("Crash", data);
        }

        static float Saw(float cycles) => 2f * (cycles - Mathf.Floor(cycles + 0.5f));

        static AudioClip Clip(string name, float[] data)
        {
            float peak = 0f;
            foreach (float f in data)
                peak = Mathf.Max(peak, Mathf.Abs(f));
            float gain = peak > 0f ? 0.9f / peak : 1f;
            for (int i = 0; i < data.Length; i++)
                data[i] *= gain;
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
