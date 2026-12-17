using System;
using LastDelivery.CameraRig;
using UnityEngine;

namespace LastDelivery.Player
{
    [Serializable]
    public struct CoverSettings
    {
        [Tooltip("How far ahead Cover looks for a wall, in metres.")]
        public float searchDistance;
        [Tooltip("Gap between the wall and Enzo's capsule while in cover.")]
        public float wallGap;
        [Tooltip("A wall lower than this is low cover: crouch behind it and stand to shoot over it.")]
        public float lowCoverMaxHeight;
        [Tooltip("How far past each side the edge check looks.")]
        public float edgeProbe;
        [Tooltip("How far Enzo leans out past an edge of high cover to shoot.")]
        public float peekStep;
        [Tooltip("Speed of the slide into cover, in m/s.")]
        public float snapSpeed;
        [Tooltip("Seconds of pulling away from the wall before Enzo leaves cover.")]
        public float exitPullTime;

        public static CoverSettings Default => new CoverSettings
        {
            searchDistance = 2f, wallGap = 0.08f, lowCoverMaxHeight = 1.3f, edgeProbe = 0.35f,
            peekStep = 0.65f, snapSpeed = 7f, exitPullTime = 0.25f,
        };
    }

    [Serializable]
    public struct MeleeSettings
    {
        public float reach;
        public float cooldown;
        public float punchDamage;
        public float punchStagger;
        public float shoveDamage;
        public float shoveDistance;
        public float shoveStagger;
        public float heldPunchDamage;
        public float grabReach;
        [Tooltip("A wall this close behind someone you grab means they're pinned against it.")]
        public float pinWallDistance;

        public static MeleeSettings Default => new MeleeSettings
        {
            reach = 1.5f, cooldown = 0.55f, punchDamage = 20f, punchStagger = 0.7f, shoveDamage = 4f,
            shoveDistance = 2.5f, shoveStagger = 1.1f, heldPunchDamage = 22f, grabReach = 1.4f, pinWallDistance = 1.3f,
        };
    }

    /// <summary>Tuning for Enzo on foot. Lives under Assets/Data so it can be tuned without code.</summary>
    [CreateAssetMenu(menuName = "Last Delivery/On Foot Config", fileName = "OnFootConfig")]
    public sealed class OnFootConfig : ScriptableObject
    {
        public LocomotionSettings locomotion = LocomotionSettings.Default;
        public LookSettings look = LookSettings.Default;

        [Tooltip("Look sensitivity multiplier while aiming.")]
        [Range(0.1f, 1f)] public float aimSensitivityScale = 0.6f;

        [Tooltip("Gravity in m/s².")]
        public float gravity = 20f;

        [Tooltip("Capsule height while crouched, in metres (standing is 1.8).")]
        public float crouchHeight = 1.15f;

        public CoverSettings cover = CoverSettings.Default;
        public MeleeSettings melee = MeleeSettings.Default;

        [Tooltip("Furthest distance at which pointing a gun at someone intimidates them.")]
        public float intimidateRange = 12f;

        /// <summary>
        /// Fills settings added after the asset was first created (they load as zero), so an old
        /// asset picks up the defaults instead of breaking. Called by project setup.
        /// </summary>
        public bool FillMissingDefaults()
        {
            bool changed = false;
            var l = locomotion;
            var d = LocomotionSettings.Default;
            if (l.crouchSpeed <= 0f) { l.crouchSpeed = d.crouchSpeed; changed = true; }
            if (l.coverSpeed <= 0f) { l.coverSpeed = d.coverSpeed; changed = true; }
            if (l.grabSpeed <= 0f) { l.grabSpeed = d.grabSpeed; changed = true; }
            locomotion = l;
            if (crouchHeight <= 0f) { crouchHeight = 1.15f; changed = true; }
            if (cover.searchDistance <= 0f) { cover = CoverSettings.Default; changed = true; }
            if (melee.reach <= 0f) { melee = MeleeSettings.Default; changed = true; }
            if (intimidateRange <= 0f) { intimidateRange = 12f; changed = true; }
            return changed;
        }
    }
}
