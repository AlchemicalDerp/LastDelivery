using LastDelivery.Characters;
using LastDelivery.Combat;
using UnityEngine;

namespace LastDelivery.NPC
{
    /// <summary>
    /// A bystander with no weapon (for now, the diner owner). Ducks when shooting starts, can be
    /// shoved, grabbed and pinned, and can be intimidated if it also has an <see cref="Intimidatable"/>.
    /// </summary>
    [RequireComponent(typeof(Damageable))]
    public sealed class Civilian : MonoBehaviour, IMeleeTarget, IBodyPose
    {
        [SerializeField] Transform body;
        [SerializeField] float cowerHeightScale = 0.6f;

        Damageable damageable;
        Vector3 bodyScale;
        Vector3 bodyLocal;
        bool cowering;
        float staggerUntil;
        Vector3 staggerVelocity;
        Transform holder;

        public Transform Root => transform;
        public bool CanBeGrabbed => !damageable.IsDead && holder == null;
        public bool IsCowering => cowering;
        // A frightened bystander doesn't fight the hold.
        public bool WantsToBreakFree => false;

        float IBodyPose.Crouch => cowering && holder == null ? 1f : 0f;
        bool IBodyPose.Aiming => false;
        Vector3? IBodyPose.LookTarget => null;
        bool IBodyPose.IsDead => damageable != null && damageable.IsDead;
        bool IBodyPose.Seated => false;

        void Awake()
        {
            damageable = GetComponent<Damageable>();
            if (body != null)
            {
                bodyScale = body.localScale;
                bodyLocal = body.localPosition;
            }
            damageable.Died += _ => FallDown();
        }

        void OnEnable() => CombatEvents.Noise += OnNoise;
        void OnDisable() => CombatEvents.Noise -= OnNoise;

        void OnNoise(NoiseEvent noise)
        {
            if (noise.kind == NoiseKind.Gunshot && (noise.position - transform.position).sqrMagnitude < noise.radius * noise.radius)
                cowering = true;
        }

        void Update()
        {
            if (damageable.IsDead)
                return;
            if (Time.time < staggerUntil && holder == null)
            {
                Vector3 step = staggerVelocity * Time.deltaTime;
                // Stop at walls rather than sliding through them (no physics body on bystanders yet).
                if (step.sqrMagnitude > 1e-8f && !Physics.Raycast(transform.position + Vector3.up * 0.9f, step.normalized,
                        step.magnitude + 0.35f, Gunfire.SightMask, QueryTriggerInteraction.Ignore))
                    transform.position += step;
                staggerVelocity = Vector3.Lerp(staggerVelocity, Vector3.zero, 6f * Time.deltaTime);
            }
            if (body != null)
            {
                float target = cowering && holder == null ? cowerHeightScale : 1f;
                var scale = bodyScale;
                scale.y = Mathf.Lerp(body.localScale.y, bodyScale.y * target, 8f * Time.deltaTime);
                body.localScale = scale;
                body.localPosition = bodyLocal * (scale.y / bodyScale.y);
            }
        }

        public void Stagger(Vector3 push, float seconds)
        {
            staggerUntil = Time.time + seconds;
            staggerVelocity = push / Mathf.Max(0.1f, seconds) * 1.5f;
        }

        public void OnGrabbed(Transform by) => holder = by;

        public void OnReleased(Vector3 shove)
        {
            holder = null;
            Stagger(shove, 0.6f);
        }

        void FallDown()
        {
            if (body != null)
                body.localRotation = Quaternion.Euler(85f, 0f, 0f);
        }
    }
}
