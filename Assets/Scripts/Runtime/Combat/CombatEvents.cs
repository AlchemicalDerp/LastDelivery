using System;
using UnityEngine;

namespace LastDelivery.Combat
{
    public enum NoiseKind
    {
        Gunshot,
        Fight,
        Shout,
    }

    public struct NoiseEvent
    {
        public Vector3 position;
        public float radius;
        public NoiseKind kind;
        public GameObject source;
    }

    public struct ShotEvent
    {
        public Vector3 origin;
        public Vector3 end;
        public GameObject shooter;
        public Damageable hit;
    }

    /// <summary>
    /// Scene-wide combat news: noises (heard by enemies now and by patrolmen in Milestone 5) and shots
    /// (used for near-miss suppression and the HUD's hit marker).
    /// </summary>
    public static class CombatEvents
    {
        public static event Action<NoiseEvent> Noise;
        public static event Action<ShotEvent> ShotFired;

        public static void RaiseNoise(NoiseEvent noise) => Noise?.Invoke(noise);
        public static void RaiseShot(ShotEvent shot) => ShotFired?.Invoke(shot);

        /// <summary>Drops every listener; called on scene load so a reload never keeps stale ones.</summary>
        public static void Reset()
        {
            Noise = null;
            ShotFired = null;
        }
    }
}
