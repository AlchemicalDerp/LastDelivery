using UnityEngine;
using UnityEngine.Rendering;

namespace LastDelivery.Rendering
{
    /// <summary>
    /// The optional film-grain, black-and-white-leaning grade from the design doc. It is a separate
    /// volume whose weight is 0 (off) or 1 (on). Off by default.
    /// </summary>
    [RequireComponent(typeof(Volume))]
    public sealed class NoirGradeToggle : MonoBehaviour
    {
        [SerializeField] bool enabledByDefault;

        Volume volume;

        public bool Enabled
        {
            get => volume != null && volume.weight > 0.5f;
            set
            {
                if (volume == null)
                    volume = GetComponent<Volume>();
                volume.weight = value ? 1f : 0f;
            }
        }

        void Awake()
        {
            volume = GetComponent<Volume>();
            Enabled = enabledByDefault;
        }
    }
}
