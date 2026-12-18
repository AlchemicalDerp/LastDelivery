using System.Collections.Generic;
using LastDelivery.Combat;
using UnityEngine;

namespace LastDelivery.Characters
{
    /// <summary>
    /// Drives a rigged humanoid model: feeds the animator speed, crouch and direction, puts the hands
    /// on the gun and turns the head with IK, and on death turns the body into a ragdoll. Sits on the
    /// model's root, next to its Animator; the character's controller or brain (an
    /// <see cref="IBodyPose"/>) is on a parent.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HumanoidBody : MonoBehaviour
    {
        public const int RagdollLayer = 14;

        public static readonly int SpeedId = Animator.StringToHash("Speed");
        public static readonly int CrouchId = Animator.StringToHash("Crouch");
        public static readonly int PaceId = Animator.StringToHash("Pace");
        public static readonly int BackId = Animator.StringToHash("Back");
        public static readonly int SeatedId = Animator.StringToHash("Seated");
        /// <summary>How fast the body goes from sitting to standing, in blend per second.</summary>
        public const float SeatedBlendRate = 2.5f;

        // Where the animator's blend trees put the clips.
        public const float WalkThreshold = 1.6f;
        public const float RunThreshold = 3.6f;
        public const float CrouchPoseThreshold = 0.6f;
        public const float MinPace = 0.6f;
        public const float MaxPace = 1.6f;
        /// <summary>Fastest a body may be pushed out of something it starts inside when it goes limp.</summary>
        public const float RagdollDepenetration = 1f;
        /// <summary>Most speed the killing shot may give the body part it hits.</summary>
        public const float MaxDeathKick = 2.5f;

        /// <summary>Ground speeds the animator's clips were made at, in metres a second.</summary>
        [System.Serializable]
        public struct Gait
        {
            public float walk, run, crouchWalk, lowWalk;
            [Tooltip("Walking backwards clip; 0 when there isn't one (the walk plays in reverse).")]
            public float back;

            /// <summary>The clips generated with the model, all walked in place.</summary>
            public static Gait Generated => new Gait { walk = 0.85f, run = 3.0f, crouchWalk = 0.85f, lowWalk = 0.85f, back = 0f };
        }

        [System.Serializable]
        public struct JointSpec
        {
            [Tooltip("Index into Bodies of the body this one hangs from.")]
            public int parent;
            [Tooltip("Along the bone, in the bone's own space: the joint twists about it and swings away from it.")]
            public Vector3 axis;
            public float swing, twist;
        }

        [SerializeField] Animator animator;
        [SerializeField] WeaponView weaponView;
        [SerializeField] Gait gait = Gait.Generated;
        [Tooltip("Ragdoll bodies on the bones; kinematic while alive.")]
        [SerializeField] Rigidbody[] bodies = new Rigidbody[0];
        [Tooltip("How each body joins its parent, one per body; the joints are made at death.")]
        [SerializeField] JointSpec[] joints = new JointSpec[0];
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
        float back;
        float seated;
        float rightHand, leftHand, lookWeight;
        Vector3 lastLook;
        bool limp;
        bool limpPending;
        DamageInfo deathHit;

        public Animator Animator => animator;
        public bool IsLimp => limp;
        public float Speed => speed;
        public float CrouchAmount => crouch;
        public float BackAmount => back;
        /// <summary>0 standing, 1 sitting.</summary>
        public float SeatedAmount => seated;
        /// <summary>Holds the body sitting (1) or standing (0) at once, for scripted scenes and tests.</summary>
        public float? SeatedOverride { get; set; }
        public Gait Gaits => gait;
        public IReadOnlyList<Rigidbody> Bodies => bodies;
        public IReadOnlyList<Collider> Parts => parts;
        /// <summary>The hand weights IK used on the last frame, 0 to 1.</summary>
        public float RightHandWeight => rightHand;
        public float LeftHandWeight => leftHand;
        /// <summary>Holds the crouch at this amount whatever the character wants, for scripted scenes and tests.</summary>
        public float? CrouchOverride { get; set; }

        public void Configure(Animator anim, WeaponView view, Gait clipGait, Rigidbody[] ragdollBodies, JointSpec[] ragdollJoints,
            Collider[] ragdollParts, bool partsLiveWhileAlive)
        {
            animator = anim;
            weaponView = view;
            gait = clipGait;
            bodies = ragdollBodies;
            joints = ragdollJoints;
            parts = ragdollParts;
            liveParts = partsLiveWhileAlive;
        }

        /// <summary>Crouch amount for a body standing at this fraction of its full height.</summary>
        public static float CrouchFromHeight(float heightFraction) => Mathf.Clamp01((1f - heightFraction) / 0.45f);

        /// <summary>The ground speed the animator's blend plays at, before Pace.</summary>
        public static float NativeSpeed(float groundSpeed, float crouchAmount, float backAmount, in Gait g)
        {
            float forward = groundSpeed <= WalkThreshold ? g.walk
                : Mathf.Lerp(g.walk, g.run, Mathf.InverseLerp(WalkThreshold, RunThreshold, groundSpeed));
            float stand = g.back > 0f ? Mathf.Lerp(forward, g.back, backAmount) : forward;
            float low = Mathf.Lerp(g.crouchWalk, g.lowWalk, Mathf.InverseLerp(CrouchPoseThreshold, 1f, crouchAmount));
            return Mathf.Lerp(stand, low, Mathf.Clamp01(crouchAmount / CrouchPoseThreshold));
        }

        /// <summary>
        /// Playback rate that makes the clips' feet keep up with the ground at <paramref name="groundSpeed"/>,
        /// held between <see cref="MinPace"/> and <see cref="MaxPace"/>: past that the feet slide rather
        /// than the legs blur.
        /// </summary>
        public static float Pace(float groundSpeed, float crouchAmount, float backAmount, in Gait g)
        {
            float native = Mathf.Max(0.1f, NativeSpeed(groundSpeed, crouchAmount, backAmount, g));
            float moving = Mathf.Clamp(groundSpeed / native, MinPace, MaxPace);
            // Standing still, the idles play at their own speed; from half a metre a second, the feet set it.
            return Mathf.Lerp(1f, moving, Mathf.Clamp01(groundSpeed / IdlePaceSpeed));
        }

        /// <summary>Below this ground speed Pace eases back to 1 so idles breathe at their own rate.</summary>
        public const float IdlePaceSpeed = 0.5f;

        /// <summary>Whether to run the clips backwards: going backwards with no clip for it (or crouched).</summary>
        public static bool Reversed(float backAmount, float crouchAmount, in Gait g) =>
            backAmount > 0.5f && (g.back <= 0f || crouchAmount > CrouchPoseThreshold * 0.5f);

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
            {
                if (body == null)
                    continue;
                body.isKinematic = true;
                body.maxDepenetrationVelocity = RagdollDepenetration;
            }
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

            float wantCrouch = CrouchOverride ?? (pose != null && !pose.IsDead ? Mathf.Clamp01(pose.Crouch) : 0f);
            crouch = Mathf.MoveTowards(crouch, wantCrouch, 4f * dt);
            // Backwards when the feet go mostly against the facing; sideways steps use the forward clips.
            float along = speed > 0.3f ? Vector3.Dot(velocity / speed, root.forward) : 1f;
            back = Mathf.MoveTowards(back, along < -0.3f ? 1f : 0f, 5f * dt);
            animator.SetFloat(SpeedId, speed);
            animator.SetFloat(CrouchId, crouch);
            animator.SetFloat(BackId, back);
            bool wantSeat = pose != null && !pose.IsDead && pose.Seated;
            seated = SeatedOverride ?? Mathf.MoveTowards(seated, wantSeat ? 1f : 0f, SeatedBlendRate * dt);
            animator.SetFloat(SeatedId, seated);
            animator.SetFloat(PaceId, Pace(speed, crouch, back, gait) * (Reversed(back, crouch, gait) ? -1f : 1f));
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

        /// <summary>Turns the body into a ragdoll, nudged by the shot that killed it.</summary>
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
            // Joints made now take the pose he dies in as their middle. Made at build time they'd be
            // centred on the T-pose, and a crouch is far past the knee and hip limits: the joints
            // would snap the legs straight and throw the body in the air.
            for (int i = 0; i < bodies.Length && i < joints.Length; i++)
            {
                var spec = joints[i];
                if (bodies[i] == null || spec.parent < 0 || spec.parent >= bodies.Length || bodies[spec.parent] == null)
                    continue;
                var joint = bodies[i].gameObject.AddComponent<CharacterJoint>();
                joint.connectedBody = bodies[spec.parent];
                Vector3 axis = spec.axis.sqrMagnitude > 1e-6f ? spec.axis.normalized : Vector3.up;
                joint.axis = axis;
                joint.swingAxis = Vector3.Cross(axis, Mathf.Abs(axis.x) < 0.9f ? Vector3.right : Vector3.forward).normalized;
                joint.enableProjection = true;
                joint.lowTwistLimit = new SoftJointLimit { limit = -spec.twist };
                joint.highTwistLimit = new SoftJointLimit { limit = spec.twist };
                joint.swing1Limit = new SoftJointLimit { limit = spec.swing };
                joint.swing2Limit = new SoftJointLimit { limit = spec.swing };
            }
            Rigidbody nearest = null;
            float best = float.MaxValue;
            foreach (var body in bodies)
            {
                if (body == null)
                    continue;
                body.isKinematic = false;
                body.maxDepenetrationVelocity = RagdollDepenetration;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.linearVelocity = velocity;
                body.angularVelocity = Vector3.zero;
                float d = (body.worldCenterOfMass - deathHit.point).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    nearest = body;
                }
            }
            if (nearest != null && deathHit.direction.sqrMagnitude > 0.01f && deathHit.point != Vector3.zero)
            {
                float push = Mathf.Min(deathHit.force * 3f, MaxDeathKick * nearest.mass);
                nearest.AddForceAtPosition(deathHit.direction.normalized * push, deathHit.point, ForceMode.Impulse);
            }
        }
    }
}
