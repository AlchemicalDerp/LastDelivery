using System;
using UnityEngine;

namespace LastDelivery.NPC
{
    [Serializable]
    public struct FearSettings
    {
        [Tooltip("Fear gained per second while a gun is pointed at them (0..1 scale).")]
        public float risePerSecond;
        [Tooltip("Fear lost per second once the gun is lowered.")]
        public float decayPerSecond;
        [Tooltip("Multiplier while Enzo has them grabbed; doubled again when pinned against a wall.")]
        public float grabbedMultiplier;
        [Tooltip("Multiplier when the gun is within this distance.")]
        public float closeDistance;
        public float closeMultiplier;

        public static FearSettings Default => new FearSettings
        {
            risePerSecond = 0.28f, decayPerSecond = 0.12f, grabbedMultiplier = 2f, closeDistance = 3f, closeMultiplier = 1.5f,
        };
    }

    /// <summary>
    /// Intimidation as a meter: pointing a gun (without firing) raises it, lowering the gun lets it
    /// fall, grabbing and pinning speed it up. At 1 the person gives in, and stays that way.
    /// </summary>
    public sealed class FearModel
    {
        public FearSettings Settings { get; }
        public float Value { get; private set; }
        public bool HasComplied { get; private set; }

        public FearModel(FearSettings settings) => Settings = settings;

        /// <summary>The rate multiplier for this frame's threat.</summary>
        public float Multiplier(float distance, bool grabbed, bool pinned)
        {
            float m = 1f;
            if (distance <= Settings.closeDistance)
                m *= Settings.closeMultiplier;
            if (grabbed)
                m *= Settings.grabbedMultiplier * (pinned ? 2f : 1f);
            return m;
        }

        /// <summary>Advances the meter; returns true on the frame they give in.</summary>
        public bool Tick(float deltaTime, bool threatened, float multiplier)
        {
            if (HasComplied)
                return false;
            Value = threatened
                ? Mathf.Min(1f, Value + Settings.risePerSecond * multiplier * deltaTime)
                : Mathf.Max(0f, Value - Settings.decayPerSecond * deltaTime);
            if (Value >= 1f)
            {
                HasComplied = true;
                return true;
            }
            return false;
        }
    }
}
