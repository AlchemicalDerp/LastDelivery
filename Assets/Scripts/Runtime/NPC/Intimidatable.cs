using System;
using LastDelivery.UI;
using UnityEngine;

namespace LastDelivery.NPC
{
    /// <summary>Someone who can be scared into talking or paying without a shot being fired.</summary>
    public sealed class Intimidatable : MonoBehaviour
    {
        [SerializeField] FearSettings fear = FearSettings.Default;
        [SerializeField] string speakerName = "Owner";
        [SerializeField] string[] scaredLines = { "Hey, hey, easy with that thing!" };
        [SerializeField] string compliedLine = "All right! All right! I'll pay, just put it away!";
        [Tooltip("Where the HUD draws the fear meter, above the head.")]
        [SerializeField] Transform meterAnchor;

        public FearModel Fear { get; private set; }
        public bool ThreatenedThisFrame { get; private set; }
        public Transform MeterAnchor => meterAnchor != null ? meterAnchor : transform;
        public string SpeakerName => speakerName;

        public event Action Complied;

        bool spokeScared;
        bool threatPending;
        float threatMultiplier;

        void Awake() => Fear = new FearModel(fear);

        /// <summary>Called each frame Enzo has a gun on them.</summary>
        public void Threaten(float distance, bool grabbed, bool pinned)
        {
            threatPending = true;
            threatMultiplier = Fear.Multiplier(distance, grabbed, pinned);
        }

        void Update()
        {
            ThreatenedThisFrame = threatPending;
            bool gaveIn = Fear.Tick(Time.deltaTime, threatPending, threatMultiplier);
            if (threatPending && !spokeScared && Fear.Value > 0.25f && scaredLines.Length > 0)
            {
                spokeScared = true;
                Subtitles.Show(speakerName, scaredLines[UnityEngine.Random.Range(0, scaredLines.Length)], 2.5f);
            }
            if (gaveIn)
            {
                Subtitles.Show(speakerName, compliedLine, 3.5f);
                Complied?.Invoke();
            }
            threatPending = false;
        }
    }
}
