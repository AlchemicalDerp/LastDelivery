using System.Collections.Generic;
using UnityEngine;

namespace LastDelivery.Combat
{
    /// <summary>
    /// Placeholder gunshots synthesised at runtime (a noise crack, a low thump and a short tail) so
    /// firing has weight before real recordings arrive in Milestone 7.
    /// </summary>
    public static class GunshotAudio
    {
        const int SampleRate = 44100;
        static readonly Dictionary<WeaponDefinition, AudioClip> Clips = new();

        public static AudioClip ClipFor(WeaponDefinition weapon)
        {
            if (weapon == null)
                return null;
            if (Clips.TryGetValue(weapon, out var clip) && clip != null)
                return clip;
            clip = Synthesize(weapon.id, weapon.body, seed: weapon.id.GetHashCode());
            Clips[weapon] = clip;
            return clip;
        }

        public static AudioClip Synthesize(string name, float body, int seed)
        {
            const float length = 0.7f;
            int count = Mathf.CeilToInt(length * SampleRate);
            var data = new float[count];
            var random = new System.Random(seed);
            float thumpFrequency = Mathf.Lerp(140f, 70f, body);
            float low = 0f;
            float peak = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                low += (noise - low) * 0.08f; // one-pole low-pass for the tail
                float crack = noise * Mathf.Exp(-t / 0.012f);
                float thump = Mathf.Sin(2f * Mathf.PI * thumpFrequency * t * (1f - t)) * Mathf.Exp(-t / (0.05f + 0.06f * body)) * (0.6f + body);
                float tail = low * Mathf.Exp(-t / 0.22f) * 1.6f;
                float sample = crack * 0.9f + thump + tail;
                data[i] = sample;
                peak = Mathf.Max(peak, Mathf.Abs(sample));
            }
            float gain = peak > 0f ? 0.95f / peak : 1f;
            for (int i = 0; i < count; i++)
                data[i] *= gain;

            var clip = AudioClip.Create($"Gunshot_{name}", count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>A short dull thud for punches and shoves.</summary>
        public static AudioClip Punch()
        {
            const string key = "punch";
            foreach (var pair in Clips)
                if (pair.Value != null && pair.Value.name == key)
                    return pair.Value;
            int count = SampleRate / 6;
            var data = new float[count];
            var random = new System.Random(7);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                data[i] = (Mathf.Sin(2f * Mathf.PI * 90f * t) * 0.8f + noise * 0.3f) * Mathf.Exp(-t / 0.03f);
            }
            var clip = AudioClip.Create(key, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
