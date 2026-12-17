using UnityEngine;

namespace LastDelivery.Combat
{
    /// <summary>
    /// The visible gun in a character's hand: one greybox model per weapon, a muzzle point, a muzzle
    /// flash light and the shot sound. Shared by Enzo and the enemies.
    /// </summary>
    public sealed class WeaponView : MonoBehaviour
    {
        [System.Serializable]
        public struct Model
        {
            public WeaponDefinition weapon;
            public GameObject root;
            public Transform muzzle;
        }

        [SerializeField] Model[] models = new Model[0];
        [SerializeField] Light muzzleFlash;
        [SerializeField] AudioSource audioSource;

        Model current;
        float flashUntil;

        public Transform Muzzle => current.muzzle != null ? current.muzzle : transform;
        /// <summary>The model shown now (copied for dropped pickups), or null when holstered.</summary>
        public GameObject CurrentModel => current.root;

        public void Configure(Model[] weaponModels, Light flash, AudioSource source)
        {
            models = weaponModels;
            muzzleFlash = flash;
            audioSource = source;
        }

        /// <summary>Shows the model for <paramref name="weapon"/>, or nothing for null (holstered).</summary>
        public void Show(WeaponDefinition weapon)
        {
            current = default;
            foreach (var model in models)
            {
                bool match = weapon != null && model.weapon == weapon;
                if (model.root != null)
                    model.root.SetActive(match);
                if (match)
                    current = model;
            }
        }

        public void PlayShot(WeaponDefinition weapon, Vector3 end, bool hitSomething)
        {
            if (muzzleFlash != null)
            {
                muzzleFlash.transform.position = Muzzle.position;
                muzzleFlash.enabled = true;
                flashUntil = Time.time + 0.045f;
            }
            if (audioSource != null)
                audioSource.PlayOneShot(GunshotAudio.ClipFor(weapon), weapon.loudness);
            if (weapon.tracer && CombatEffects.Instance != null)
                CombatEffects.Instance.Tracer(Muzzle.position, end);
        }

        public void PlayPunch()
        {
            if (audioSource != null)
                audioSource.PlayOneShot(GunshotAudio.Punch(), 0.7f);
        }

        void Update()
        {
            if (muzzleFlash != null && muzzleFlash.enabled && Time.time > flashUntil)
                muzzleFlash.enabled = false;
        }

        /// <summary>Points the gun at a world position (aiming), or lets it hang at rest.</summary>
        public void PointAt(Vector3? target, Transform restParent)
        {
            if (target.HasValue)
            {
                Vector3 direction = target.Value - transform.position;
                if (direction.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            }
            else if (restParent != null)
            {
                transform.rotation = restParent.rotation * Quaternion.Euler(60f, 0f, 0f);
            }
        }
    }
}
