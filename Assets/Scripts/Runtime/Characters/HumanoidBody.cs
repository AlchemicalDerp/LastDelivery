using System.Collections.Generic;
using LastDelivery.Combat;
using UnityEngine;

namespace LastDelivery.Characters
{
    /// <summary>
    /// Drives a rigged humanoid model: feeds the animator speed and crouch, puts the hands on the gun
    /// and turns the head with IK, and on death turns the body into a ragdoll. Sits on the model's
    /// root, next to its Animator; the character's controller or brain (an <see cref="IBodyPose"/>)
    /// is on a parent.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HumanoidBody : MonoBehaviour
    {
        public const int RagdollLayer = 14;

        public static readonly int SpeedId = Animator.StringToHash("Speed");
        public static readonly int CrouchId = Animator.StringToHash("Crouch");
        public static readonly int PaceId = Animator.StringToHash("Pace");

        // Ground speeds the clips were authored at, and where the animator's blend trees put them.
        public const float WalkClipSpeed = 0.85f;
        public const float RunClipSpeed = 3.0f;
        public const float CrouchWalkClipSpeed = 0.85f;
        public const float WalkThreshold = 1.6f;
        public const float RunThreshold = 3.6f;
        public const float CrouchPoseThreshold = 0.6f;
        public const float MinPace = 0.6f;
        public const float MaxPace = 1.6f;

        [SerializeField] Animator animator;
        [SerializeField] WeaponView weaponView;
        [Tooltip("Ragdoll bodies on the bones; kinematic while alive.")]
        [SerializeField] Rigidbody[] bodies = new Rigidbody[0];
        [Tooltip("Colliders on the bones: hit boxes while alive (if Live Parts), ragdoll shapes when dead.")]
        [SerializeField] Collider[] parts = new Collider[0];
        [Tooltip("Enemies are shot through their bones; Enzo's capsule takes his hits, so his parts wait for death.")]
        [SerializeField] bool liveParts = true;

        IBodyPose pose;
        Damageable damageable;
        Transform root;
        Collider ownCapsule;
        Vector3 lastRootPosition;
        Vector3 velocity;
        float speed;
        float crouch;
        float rightHand, leftHand, lookWeight;
        Vector3 lastLook;
        bool limp;
        bool limpPending;
        DamageInfo deathHit;

        public Animator Animator => animator;
        public bool IsLimp => limp;
        public float Speed => speed;
        public float CrouchAmount => crouch;
        public IReadOnlyList<Rigidbody> Bodies => bodies;
        public IReadOnlyList<Collider> Parts => parts;
        /// <summary>The hand weights IK used on the last frame, 0 to 1.</summary>
        public float RightHandWeight => rightHand;
        public float LeftHandWeight => leftHand;

        public void Configure(Animator anim, WeaponView view, Rigidbody[] ragdollBodies, Collider[] ragdollParts, bool partsLiveWhileAlive)
        {
            animator = anim;
            weaponView = view;
            bodies = ragdollBodies;
            parts = ragdollParts;
            liveParts = partsLiveWhileAlive;
        }

        /// <summary>Crouch amount for a body standing at this fraction of its full height.</summary>
        public static float CrouchFromHeight(float heightFraction) => Mathf.Clamp01((1f - heightFraction) / 0.45f);

        /// <summary>
        /// Playback rate that makes the clips' feet keep up with the ground at <paramref name="groundSpeed"/>,
        /// held between <see cref="MinPace"/> and <see cref="MaxPace"/>: past that the feet slide rather
        /// than the legs blur.
        /// </summary>
        public static float Pace(float groundSpeed, float crouchAmount)
        {
            float standNative = groundSpeed <= WalkThreshold ? WalkClipSpeed
                : Mathf.Lerp(WalkClipSpeed, RunClipSpeed, Mathf.InverseLerp(WalkThreshold, RunThreshold, groundSpeed));
            float native = Mathf.Lerp(standNative, CrouchWalkClipSpeed, Mathf.Clamp01(crouchAmount / CrouchPoseThreshold));
            return Mathf.Clamp(groundSpeed / native, MinPace, MaxPace);
        }

        void Awake()
        {
            if (animator == null)
                animator = GetComponent<Animator>();
            pose = GetComponentInParent<IBodyPose>();
            damageable = GetComponentInParent<Damageable>();
            root = pose is Component c ? c.transform : transform.parent != null ? transform.parent : transform;
            ownCapsule = root.GetComponent<CharacterController>();
            if (damageable != null)
                damageable.Died += OnDied;
            foreach (var body in bodies)
                if (body != null)
                    body.isKinematic = true;
            foreach (var part in parts)
                if (part != null)
                    part.enabled = liveParts;
            lastRootPosition = root.position;
        }

        void OnDestroy()
        {
            if (damageable != null)
                damageable.Died -= OnDied;
        }

        void Update()
        {
            if (limp || animator == null)
                return;
            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;
            Vector3 delta = root.position - lastRootPosition;
            lastRootPosition = root.position;
            delta.y = 0f;
            Vector3 v = delta / dt;
            if (v.sqrMagnitude > 20f * 20f)
                v = Vector3.zero; // a teleport, not a step
            velocity = Vector3.Lerp(velocity, v, 1f - Mathf.Exp(-12f * dt));
            speed = velocity.magnitude;

            float wantCrouch = pose != null && !pose.IsDead ? Mathf.Clamp01(pose.Crouch) : 0f;
            crouch = Mathf.MoveTowards(crouch, wantCrouch, 4f * dt);
            // Walking backwards plays the walk backwards; sideways steps use it forwards.
            float along = speed > 0.1f ? Vector3.Dot(velocity / speed, root.forward) : 1f;
            animator.SetFloat(SpeedId, speed);
            animator.SetFloat(CrouchId, crouch);
            animator.SetFloat(PaceId, Pace(speed, crouch) * (along < -0.3f ? -1f : 1f));
        }

        void LateUpdate()
        {
            if (limpPending)
                GoLimp();
        }

        void OnAnimatorIK(int layerIndex)
        {
            if (limp || pose == null || animator == null)
                return;
            float dt = Time.deltaTime;
            bool aiming = pose.Aiming;
            Transform grip = weaponView != null ? weaponView.Grip : null;
            Transform support = weaponView != null ? weaponView.Support : null;
            bool twoHands = support != null && (aiming || weaponView.TwoHanded);
            rightHand = Mathf.MoveTowards(rightHand, grip != null ? 1f : 0f, 6f * dt);
            leftHand = Mathf.MoveTowards(leftHand, twoHands ? 1f : 0f, 6f * dt);

            Hand(AvatarIKGoal.RightHand, AvatarIKHint.RightElbow, grip, rightHand, 1f);
            Hand(AvatarIKGoal.LeftHand, AvatarIKHint.LeftElbow, support, leftHand, -1f);

            Vector3? look = pose.LookTarget;
            if (look.HasValue)
                lastLook = look.Value;
            lookWeight = Mathf.MoveTowards(lookWeight, look.HasValue ? (aiming ? 1f : 0.6f) : 0f, 3f * dt);
            animator.SetLookAtWeight(lookWeight, aiming ? 0.3f : 0.1f, 0.9f, 0f, 0.5f);
            animator.SetLookAtPosition(lastLook);
        }

        void Hand(AvatarIKGoal goal, AvatarIKHint hint, Transform target, float weight, float side)
        {
            animator.SetIKPositionWeight(goal, weight);
            animator.SetIKHintPositionWeight(hint, weight * 0.6f);
            if (weight <= 0f || target == null)
                return;
            animator.SetIKPosition(goal, target.position);
            // Elbows out and down, behind the hand.
            var shoulder = animator.GetBoneTransform(side > 0f ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
            Vector3 from = shoulder != null ? shoulder.position : root.position + Vector3.up * 1.45f;
            animator.SetIKHintPosition(hint, from + root.rotation * new Vector3(0.3f * side, -0.3f, -0.1f));
        }

        void OnDied(DamageInfo info)
        {
            deathHit = info;
            // Brains switch their colliders off when they die; wait for them, then take over.
            limpPending = true;
        }

        /// <summary>Turns the body into a ragdoll, pushed by the shot that killed it.</summary>
        public void GoLimp()
        {
            limpPending = false;
            if (limp)
                return;
            limp = true;
            if (animator != null)
                animator.enabled = false;
            foreach (var part in parts)
            {
                if (part == null)
                    continue;
                part.gameObject.layer = RagdollLayer;
                part.enabled = true;
            }
            // Ignore states reset when a collider is switched off, so set them once everything is on.
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i] == null)
                    continue;
                if (ownCapsule != null)
                    Physics.IgnoreCollision(parts[i], ownCapsule, true);
                for (int j = i + 1; j < parts.Length; j++)
                    if (parts[j] != null)
                        Physics.IgnoreCollision(parts[i], parts[j], true);
            }
            Physics.SyncTransforms();
            Rigidbody nearest = null;
            float best = float.MaxValue;
            foreach (var body in bodies)
            {
                if (body == null)
                    continue;
                body.isKinematic = false;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.linearVelocity = velocity;
                float d = (body.worldCenterOfMass - deathHit.point).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    nearest = body;
                }
            }
            if (nearest != null && deathHit.direction.sqrMagnitude > 0.01f && deathHit.point != Vector3.zero)
            {
                float push = Mathf.Clamp(deathHit.force * 6f, 10f, 60f);
                nearest.AddForceAtPosition(deathHit.direction.normalized * push, deathHit.point, ForceMode.Impulse);
            }
        }
    }
}
